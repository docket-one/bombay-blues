using UnityEngine;

namespace CardboardXR.Hands
{
    // Operates only on the sampled model inputs. Preserve the camera projection,
    // pixel positions and black padding. No previous camera frames are retained.
    public sealed class LowLightInput
    {
        // Another cut-out of the same picture: the same light, and nothing learned from it.
        public void Again(float[] rgb, int side)
        {
            var (strength, before) = (Strength, last);
            Process(rgb, side, last + 0.001);
            (Strength, last) = (strength, before);
        }

        readonly int[] histogram = new int[32];
        readonly float[] scratch;
        public float Strength { get; private set; }
        double last = double.NegativeInfinity;

        public LowLightInput(int side) => scratch = new float[side * side * 3];

        public void Process(float[] rgb, int side, double seconds)
        {
            System.Array.Clear(histogram, 0, histogram.Length);
            int samples = 0;
            for (int y = 1; y < side; y += 4)
            for (int x = 1; x < side; x += 4)
            {
                int i = (y * side + x) * 3;
                float value = (rgb[i] + 2f * rgb[i+1] + rgb[i+2]) * .25f;
                if (value <= 0) continue;
                histogram[Mathf.Clamp((int)(value * 32), 0, 31)]++;
                samples++;
            }
            // Measure each crop separately so a lamp behind the hand cannot
            // disable processing of a dim palm. Ease exposure to avoid flicker.
            int bin = 0, count = 0;
            while (bin < 31 && (count += histogram[bin]) < samples * .65f) bin++;
            float amount = samples == 0 ? 0 : Mathf.InverseLerp(.38f,.11f,(bin+.5f)/32f);
            double gap = seconds - last;
            Strength = gap <= 0 || gap > .4 ? amount :
                Mathf.Lerp(Strength,amount,1f-Mathf.Exp(-8f*(float)gap));
            last = seconds;
            if (Strength < .02f || samples == 0 || amount == 0) return;

            // A spatial cross filter only blends similar neighbours. No temporal
            // averaging of pixels, so a moving finger leaves no ghost image.
            int row = side * 3, length = row * side;
            System.Array.Copy(rgb,scratch,length);
            float mix = .15f * Strength;
            for (int i = 0; i < length; i += 3)
            {
                float luma = (scratch[i]+2f*scratch[i+1]+scratch[i+2])*.25f;
                if (luma <= 0) continue;
                float gain = 1f + Strength * 1.25f * (1f-luma) * (1f-luma);
                int column = i % row;
                bool inside = i >= row && i < length-row && column >= 3 && column < row-3;
                for (int c=i;c<i+3;c++)
                {
                    float value = scratch[c];
                    if (inside)
                    {
                        float average = (scratch[c-3]+scratch[c+3]+scratch[c-row]+scratch[c+row])*.25f;
                        float delta = average-value;
                        if (Mathf.Abs(delta)<.065f) value += 4f*mix*delta;
                    }
                    rgb[c]=Mathf.Clamp01(value*gain);
                }
            }
            System.Array.Clear(scratch,0,length);
        }
    }

    public sealed class PalmStabilizer
    {
        Vector3 centre, previousVelocity;
        bool ready;
        public Vector3 Velocity { get; private set; }
        public void Reset()
        {
            ready=false;
            Velocity=previousVelocity=Vector3.zero;
        }

        // Translate all landmarks together so pinch distances and articulation
        // are unchanged. Millimetre noise is damped more in dim light.
        public void Apply(Vector3[] joints, float dt, float darkness, float confidence)
        {
            Vector3 measured=HandSkeleton.PalmPosition(joints);
            if (!ready || dt<=0 || dt>.2f || (measured-centre).sqrMagnitude>.04f)
            {
                Reset();
                centre=measured;
                ready=true;
                return;
            }
            float uncertainty=Mathf.Max(Mathf.Clamp01(darkness),Mathf.InverseLerp(.92f,.55f,confidence));
            Vector3 delta=measured-centre;
            float move=Mathf.InverseLerp(.003f,.018f,delta.magnitude);
            float follow=Mathf.Lerp(1f-Mathf.Exp(-dt*Mathf.Lerp(15f,7f,uncertainty)),1f,move);
            Vector3 step=delta*follow;
            centre+=step;
            Vector3 correction=centre-measured;
            for(int i=0;i<joints.Length;i++) joints[i]+=correction;

            // Require successive motion in the same direction before extrapolating.
            // A single bad estimate, reversal or sudden stop gets no forward lead.
            Vector3 velocity=step/dt;
            float agreement=Mathf.Clamp01(Vector3.Dot(previousVelocity.normalized,velocity.normalized));
            float speed=Mathf.Min(previousVelocity.magnitude,velocity.magnitude);
            float reliable=Mathf.InverseLerp(.035f,.20f,speed)*agreement;
            Velocity=Vector3.ClampMagnitude(Vector3.Lerp(previousVelocity,velocity,.65f),.7f)
                *reliable*Mathf.Lerp(1f,.55f,uncertainty);
            previousVelocity=velocity;
        }
    }
}
