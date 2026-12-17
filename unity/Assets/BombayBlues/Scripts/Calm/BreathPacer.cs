using System;
using System.Collections.Generic;
using UnityEngine;

namespace BombayBlues.Calm
{
    public enum BreathPhase { Inhale, HoldIn, Exhale, HoldOut }

    /// <summary>
    /// One breathing rhythm, in seconds per phase. Packs carry these as data (CalmPackData);
    /// the presets below ship in the app.
    /// </summary>
    [Serializable]
    public class BreathPattern
    {
        public string id;
        public string name;
        public float inhale = 4f;
        public float holdIn;
        public float exhale = 4f;
        public float holdOut;

        public const float MinBreath = 2f, MaxPhase = 12f, MinCycle = 4f, MaxCycle = 30f;

        public BreathPattern() { }
        public BreathPattern(string id, string name, float inhale, float holdIn, float exhale, float holdOut)
        {
            this.id = id; this.name = name; this.inhale = inhale; this.holdIn = holdIn; this.exhale = exhale; this.holdOut = holdOut;
        }

        public float Cycle => inhale + holdIn + exhale + holdOut;

        public float Duration(BreathPhase p)
        {
            switch (p)
            {
                case BreathPhase.Inhale: return inhale;
                case BreathPhase.HoldIn: return holdIn;
                case BreathPhase.Exhale: return exhale;
                default: return holdOut;
            }
        }

        /// <summary>Why this pattern is unsafe or unusable, or null. Comfort first: no rushed breaths, no long breath-holds.</summary>
        public string Problem()
        {
            if (string.IsNullOrEmpty(id)) return "pattern has no id";
            if (inhale < MinBreath || exhale < MinBreath) return id + ": breathing in and out must each take at least " + MinBreath + " s";
            if (inhale > MaxPhase || holdIn > MaxPhase || exhale > MaxPhase || holdOut > MaxPhase) return id + ": no phase may exceed " + MaxPhase + " s";
            if (holdIn < 0 || holdOut < 0) return id + ": holds can't be negative";
            if (Cycle < MinCycle || Cycle > MaxCycle) return id + ": one breath must last " + MinCycle + "–" + MaxCycle + " s";
            return null;
        }

        /// <summary>Box breathing: in 4, hold 4, out 4, hold 4.</summary>
        public static BreathPattern Box => new BreathPattern("box", "Box", 4, 4, 4, 4);
        /// <summary>Slow, even breathing at about 5.5 breaths a minute.</summary>
        public static BreathPattern Even => new BreathPattern("even", "Even", 5.5f, 0, 5.5f, 0);
        /// <summary>Longer out-breath: in 4, out 6.</summary>
        public static BreathPattern Unwind => new BreathPattern("unwind", "Unwind", 4, 0, 6, 0);

        public static IReadOnlyList<BreathPattern> Presets => new[] { Even, Unwind, Box };
    }

    /// <summary>Where the breath is at a given moment. Pure function of elapsed time, so pausing is just not advancing time.</summary>
    public struct BreathState
    {
        public BreathPhase Phase;
        /// <summary>0..1 through the current phase.</summary>
        public float PhaseProgress;
        /// <summary>0 = empty lungs, 1 = full. Eased so the orb starts and ends each breath softly.</summary>
        public float Fullness;
        public int Cycle;
        public float SecondsLeftInPhase;

        public static BreathState At(BreathPattern p, float elapsed)
        {
            if (elapsed < 0) elapsed = 0;
            var s = new BreathState { Cycle = (int)(elapsed / p.Cycle) };
            float t = elapsed - s.Cycle * p.Cycle;

            foreach (BreathPhase phase in new[] { BreathPhase.Inhale, BreathPhase.HoldIn, BreathPhase.Exhale, BreathPhase.HoldOut })
            {
                float d = p.Duration(phase);
                if (d <= 0) continue;
                if (t < d)
                {
                    s.Phase = phase;
                    s.PhaseProgress = t / d;
                    s.SecondsLeftInPhase = d - t;
                    break;
                }
                t -= d;
            }

            float eased = Smooth(s.PhaseProgress);
            switch (s.Phase)
            {
                case BreathPhase.Inhale: s.Fullness = eased; break;
                case BreathPhase.HoldIn: s.Fullness = 1f; break;
                case BreathPhase.Exhale: s.Fullness = 1f - eased; break;
                default: s.Fullness = 0f; break;
            }
            return s;
        }

        // Cosine ease: velocity is zero at both ends, like a real breath.
        static float Smooth(float x) => 0.5f - 0.5f * Mathf.Cos(Mathf.Clamp01(x) * Mathf.PI);
    }

    /// <summary>
    /// A timed breathing session. It ends at the end of a whole breath once the chosen time has
    /// passed, never mid-breath. Call Advance each frame with unscaled delta time; it returns the
    /// phases that started, for sound cues.
    /// </summary>
    public class BreathSession
    {
        public BreathPattern Pattern { get; }
        public float TargetSeconds { get; }
        public float Elapsed { get; private set; }
        public bool Paused { get; private set; }
        public bool Finished { get; private set; }
        public BreathState State => BreathState.At(Pattern, Elapsed);

        /// <summary>Total length: the target rounded up to whole breaths.</summary>
        public float PlannedSeconds { get; }

        // Phases with a length, in order, and where each one ends within a breath.
        readonly List<BreathPhase> phases = new List<BreathPhase>();
        readonly List<float> phaseEnds = new List<float>();
        long boundariesPassed;

        public BreathSession(BreathPattern pattern, float minutes)
        {
            if (pattern == null) throw new ArgumentNullException(nameof(pattern));
            var problem = pattern.Problem();
            if (problem != null) throw new ArgumentException(problem);
            if (minutes <= 0 || minutes > 60) throw new ArgumentException("minutes must be 0–60");
            Pattern = pattern;
            TargetSeconds = minutes * 60f;
            PlannedSeconds = Mathf.Ceil(TargetSeconds / pattern.Cycle) * pattern.Cycle;

            float acc = 0;
            foreach (BreathPhase phase in new[] { BreathPhase.Inhale, BreathPhase.HoldIn, BreathPhase.Exhale, BreathPhase.HoldOut })
            {
                float d = pattern.Duration(phase);
                if (d <= 0) continue;
                acc += d;
                phases.Add(phase);
                phaseEnds.Add(acc);
            }
        }

        public void Pause() => Paused = true;
        public void Resume() => Paused = false;

        /// <summary>When boundary n falls: counted, not accumulated, so float drift never skips or repeats a cue.</summary>
        float BoundaryTime(long n)
        {
            int m = phaseEnds.Count;
            return (n / m) * Pattern.Cycle + phaseEnds[(int)(n % m)];
        }

        /// <summary>Moves time on. Returns the phases that started in this step, in order (a long frame never skips a cue).</summary>
        public List<BreathPhase> Advance(float deltaSeconds)
        {
            var started = new List<BreathPhase>();
            if (Paused || Finished || deltaSeconds <= 0) return started;

            float end = Mathf.Min(Elapsed + deltaSeconds, PlannedSeconds);
            while (true)
            {
                float t = BoundaryTime(boundariesPassed);
                if (t > end || t >= PlannedSeconds - 1e-4f) break;
                started.Add(phases[(int)((boundariesPassed + 1) % phases.Count)]);
                boundariesPassed++;
            }
            Elapsed = end;
            if (Elapsed >= PlannedSeconds - 1e-4f) { Elapsed = PlannedSeconds; Finished = true; }
            return started;
        }
    }
}
