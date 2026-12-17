using System;
using System.Collections.Generic;
using UnityEngine;

namespace BombayBlues.Calm
{
    /// <summary>
    /// One visit to a Calm world: choose a rhythm and a length, breathe, and the garden grows when
    /// you finish. The scene drives it each frame and draws State; it holds no Unity objects, so it
    /// is fully testable.
    /// </summary>
    public class CalmVisit
    {
        public CalmPackData Data { get; }
        public GardenState Garden { get; }
        public BreathSession Session { get; private set; }
        readonly GardenStore store;
        readonly Func<DateTime> localNow;

        /// <summary>Raised when a breath phase starts (sound cue; the first inhale is raised by Start).</summary>
        public event Action<BreathPhase> PhaseStarted;
        /// <summary>Raised when a session ends; the bool says whether the garden grew.</summary>
        public event Action<bool> SessionFinished;

        public CalmVisit(CalmPackData data, string saveDirectory, Func<DateTime> localNow = null)
        {
            var problems = data.Problems();
            if (problems.Count > 0) throw new ArgumentException("Calm data is invalid: " + string.Join("; ", problems));
            Data = data;
            store = new GardenStore(saveDirectory);
            Garden = store.Load();
            this.localNow = localNow ?? (() => DateTime.Now);
        }

        public void Start(BreathPattern pattern, float minutes)
        {
            Session = new BreathSession(pattern, minutes);
            PhaseStarted?.Invoke(BreathPhase.Inhale);
        }

        public void Tick(float unscaledDeltaSeconds)
        {
            if (Session == null || Session.Finished) return;
            foreach (var phase in Session.Advance(unscaledDeltaSeconds)) PhaseStarted?.Invoke(phase);
            if (Session.Finished) Complete(Session.Elapsed);
        }

        /// <summary>
        /// Ends the session early (the user leaves). Time already breathed still counts, so a
        /// session over a minute still grows the garden: leaving is never punished.
        /// </summary>
        public void Stop()
        {
            if (Session == null || Session.Finished) return;
            var elapsed = Session.Elapsed;
            Session = null;
            Complete(elapsed);
        }

        void Complete(float seconds)
        {
            bool grew = Garden.RecordSession(seconds, localNow(), Data.gardenStages);
            store.Save(Garden);
            SessionFinished?.Invoke(grew);
        }
    }
}
