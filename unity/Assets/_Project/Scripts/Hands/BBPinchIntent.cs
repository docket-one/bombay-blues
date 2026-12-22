using UnityEngine;

namespace BombayBlues.Hands
{
    // One recognizer per tracked hand. Distances are measured in mean palm spans,
    // independently in image space and in the fitted hand model.
    public sealed class BBPinchIntent
    {
        public const float StaleSeconds = .19f;
        public bool IsPinched { get; private set; }
        public bool Released { get; private set; }
        public bool Closing { get; private set; }
        public bool Usable { get; private set; }
        public float Closure { get; private set; }
        public float StartedAt { get; private set; } = float.NegativeInfinity;
        public float AimAt { get; private set; }

        bool armed, haveFacing;
        float openSpan, lastFacing, lastSample, uncertaintySince = -1f;
        int lastResult = -1, closes, opens;

        public void Hold() => Released = false;

        // The Kotlin detector owns both edges. Keep its state separate from
        // the editor/non-Android recognizer, including cancellation on loss.
        public void VisionState(int state, float now)
        {
            Released = IsPinched && state != 2;
            if (state == 2 && !IsPinched) StartedAt = now;
            if (state != 0 && !Closing && !IsPinched) AimAt = now - .075f;
            Usable = true;
            IsPinched = state == 2;
            Closing = state == 1;
            Closure = .5f * state;
        }

        public void Reset()
        {
            Usable = IsPinched = Released = Closing = armed = haveFacing = false;
            openSpan = Closure = 0;
            StartedAt = float.NegativeInfinity;
            closes = opens = 0;
            uncertaintySince = -1;
            lastResult = -1;
        }

        public void Observe(int result, float now, float sampleTime, float metric, float image,
            float presence, bool fits, float edge, float facing)
        {
            Released = false;
            float age = now - sampleTime;
            if (!(Mathf.Abs(facing) <= 1.001f && age >= -.005f && age <= StaleSeconds && presence >= .5f &&
                metric >= 0 && metric < 8 && image >= 0 && image < 8 && edge >= 0))
            {
                Reset();
                return;
            }
            if (uncertaintySince >= 0 && now - uncertaintySince > .12f)
            {
                Reset();
                lastResult = result;
                return;
            }
            if (result == lastResult) return;
            if (lastResult >= 0 && (sampleTime < lastSample || sampleTime - lastSample > StaleSeconds))
                Reset();
            float previous = lastSample;
            lastSample = sampleTime;
            lastResult = result;

            // A sign reversal of projected palm area means the palm turned over
            // or the tracker changed hands. Both require a fresh open pose.
            bool flip = haveFacing && Mathf.Abs(facing) > .16f && lastFacing * facing < 0;
            if (Mathf.Abs(facing) > .16f) { lastFacing = facing; haveFacing = true; }
            if (flip)
            {
                Reset();
                lastResult = result;
                return;
            }
            Usable = true;
            bool reliable = fits && edge >= .015f && Mathf.Abs(facing) >= .10f;
            float gap = fits ? .62f * metric + .38f * image : image;
            Closure = Mathf.InverseLerp(1.38f, .43f, gap);
            if (IsPinched)
            {
                // An uncertain sequence can cancel but never commit a held action.
                if (!reliable || presence < .56f)
                {
                    opens = 0;
                    if (uncertaintySince < 0) uncertaintySince = now;
                    return;
                }
                uncertaintySince = -1;
                bool opened = metric > 1.03f && image > .83f;
                opens = opened ? opens + 1 : 0;
                if (opens < 2 && !(metric > 1.28f && image > 1.18f && presence >= .85f)) return;
                openSpan = metric;
                Released = true;
                IsPinched = Closing = false;
                armed = true;
                opens = 0;
                return;
            }

            if (!reliable)
            {
                armed = Closing = false;
                closes = 0;
                return;
            }
            if (metric >= 1.03f && image >= .83f && presence >= .6f)
            {
                openSpan = !armed || Closing ? metric : Mathf.Max(metric, openSpan * .95f);
                armed = true;
                Closing = false;
                closes = 0;
                return;
            }
            if (!armed) return;
            if (!Closing && gap < 1f)
            {
                Closing = true;
                AimAt = Mathf.Max(previous, sampleTime - .09f);
            }
            if (Closing && sampleTime - AimAt > .16f) AimAt = sampleTime - .09f;
            // Monocular depth often separates touching tips. Two confident
            // image contacts can confirm a close if the model also contracted
            // substantially relative to this hand's preceding open pose.
            bool contact = presence >= .87f && image <= .28f && metric <= 1.15f &&
                metric <= .70f * openSpan && Mathf.Abs(facing) >= .25f;
            bool near = contact || (presence >= .65f && metric <= .82f && image <= .80f);
            closes = near ? closes+1 : 0;
            bool decisive = presence >= .85f && metric <= .59f && image <= .48f;
            if (!decisive && closes < 2) return;
            StartedAt = now;
            IsPinched = true;
            armed = Closing = false;
            closes = 0;
        }

        // Measured in spans of the smaller projected palm.
        public static bool Overlap(float separation) => separation < .80f;

        // Signed projected area, independent of camera resolution or hand size.
        public static float Facing(Vector2 wrist, Vector2 index, Vector2 little)
        {
            var a = index - wrist;
            var b = little - wrist;
            return (a.x*b.y-a.y*b.x)/Mathf.Max(1f,a.sqrMagnitude+b.sqrMagnitude)*2;
        }
    }
}
