using UnityEngine;

namespace BombayBlues.Experiences
{
    public enum CircuitTyre { Soft, Hard, Rain }

    // Why a car can't go on.
    public enum CircuitEnd { None, Engine, Wheel, Tyres, Brakes, Fuel }

    // What can come off a car, in the order of CircuitCar.Lost's bits.
    public enum CircuitPart { FrontWing, RearWing, PodLeft, PodRight, WheelFrontLeft, WheelFrontRight, WheelBackLeft, WheelBackRight }

    // What wears, heats, bends and burns. Everything here changes how the car drives, and CircuitStage shows all of it.
    // The rules are the same for you and your rivals. Temperatures in degrees C.
    public sealed partial class CircuitCar
    {
        // How each tyre grips in the dry, how much water costs it, and how far it lasts at racing speed (m, dry and wet).
        static readonly (float grip, float water, float dry, float wet)[] s_Tyres = { (1.035f, 0.56f, 13000f, 20000f), (1f, 0.56f, 24000f, 30000f), (0.93f, 0.36f, 6500f, 26000f) };
        public const float Tank = 60f;                    // kg, about 22 km of racing
        const float k_Air = 28f, k_BurnEvery = 0.0029f;   // kg for each metre at full power

        public CircuitTyre Tyre = CircuitTyre.Hard;
        public float Fuel = Tank;
        public float FrontWing = 1f, RearWing = 1f, Engine = 1f;      // 1 new .. 0 gone
        public float Hot = 95f, Fire;                                 // the engine: 100 is right, above 122 it suffers; fire 0..1
        public readonly float[] Radiator = { 1f, 1f };                // one in each side
        public int Lost { get; private set; }                         // bits by CircuitPart
        public bool Out { get; private set; }                         // this car has retired
        public bool Gone;                                             // out, and taken off the circuit by the marshals
        public bool Limiter;                                          // the pit lane's speed limit

        public bool Has(CircuitPart part) => (Lost & 1 << (int)part) == 0;
        void Lose(CircuitPart part) => Lost |= 1 << (int)part;
        public float Smoke => Mathf.Max(Mathf.InverseLerp(120f, 142f, Hot) * (Engine > 0.02f ? 1f : 0.6f), Engine < 0.4f ? 0.35f : 0f);

        // The car as one number, for the row under your view.
        public float Health
        {
            get
            {
                var whole = 0.18f * FrontWing + 0.18f * RearWing + 0.22f * Engine + 0.07f * (Radiator[0] + Radiator[1]) + 0.08f * (1f - Fire);
                foreach (var wheel in Wheels)
                    whole += wheel.Lost ? 0f : 0.03f * wheel.Arm + 0.01f * wheel.Pads + (wheel.Burst ? 0f : 0.01f);
                return Mathf.Clamp01(whole);
            }
        }

        // The tyre that is worst off, 1 new .. 0 finished.
        public float Rubber
        {
            get
            {
                var least = 1f;
                foreach (var wheel in Wheels)
                    least = Mathf.Min(least, wheel.Burst || wheel.Lost ? 0f : 1f - wheel.Wear);
                return Mathf.Max(least, 0f);
            }
        }

        // Nobody can race in this. One burst tyre is not enough: with that you may limp to the pits.
        public CircuitEnd Unfit
        {
            get
            {
                if (Engine <= 0.02f || Fire >= 1f)
                    return CircuitEnd.Engine;
                int burst = 0, stops = 0;
                foreach (var wheel in Wheels)
                {
                    if (wheel.Lost)
                        return CircuitEnd.Wheel;
                    burst += wheel.Burst ? 1 : 0;
                    stops += wheel.Pads > 0f ? 1 : 0;
                }
                return burst > 1 ? CircuitEnd.Tyres : stops == 0 ? CircuitEnd.Brakes : Fuel <= 0f ? CircuitEnd.Fuel : CircuitEnd.None;
            }
        }

        // How much of a new car's grip is left, for a driver to judge by.
        public float Able
        {
            get
            {
                var grip = 0f;
                foreach (var wheel in Wheels)
                    grip += wheel.Lost ? 0.1f : wheel.Burst ? 0.12f : 0.25f * Held(wheel);
                var (g, water, _, _) = s_Tyres[(int)Tyre];
                var wet = Mathf.Lerp(g, (1f - water) / (1f - 0.36f), Wet);
                return grip * wet * Mathf.Lerp(0.72f, 1f, (FrontWing + RearWing) / 2f);
            }
        }

        // Cold and hot tyres grip less, worn ones too, and at the very end much less.
        static float Held(in Wheel w) => (1f - 0.09f * w.Wear - 0.20f * Mathf.InverseLerp(0.75f, 1f, w.Wear))
            * (1f - 0.08f * Mathf.InverseLerp(70f, 35f, w.Heat) - 0.22f * Mathf.InverseLerp(125f, 175f, w.Heat));

        // Brakes fade when they glow.
        static float Bites(in Wheel w) => w.Lost || w.Pads <= 0f ? 0f : (1f - 0.55f * Mathf.InverseLerp(950f, 1250f, w.Disc)) * Mathf.Lerp(0.55f, 1f, w.Pads * 2f);

        // The engine's share of its power: none without fuel, less when hot or hurt, and dead when well alight.
        float Pulls => Fuel <= 0f || Out ? 0f : Mathf.Lerp(0.55f, 1f, Engine) * (Engine <= 0.02f ? 0f : 1f) * (1f - 0.45f * Mathf.InverseLerp(122f, 145f, Hot)) * (1f - Mathf.InverseLerp(0.35f, 0.75f, Fire));

        public bool Runs => Pulls > 0f;

        // New rubber, a full tank, straight arms: as it left the garage.
        public void Fresh(CircuitTyre tyre, float fuel)
        {
            (FrontWing, RearWing, Engine, Radiator[0], Radiator[1], Hot, Fire, Lost, Out, Gone, Fuel) = (1f, 1f, 1f, 1f, 1f, 95f, 0f, 0, false, false, fuel);
            (m_Baked, m_Since) = (0f, 9f);
            System.Array.Clear(m_Took, 0, m_Took.Length);
            Shod(tyre);
            for (var i = 0; i < 4; i++)
                (Wheels[i].Arm, Wheels[i].Pads, Wheels[i].Disc, Wheels[i].Toe) = (1f, 1f, 300f, 0f);
        }

        // Four new wheels. They come out of their blankets warm.
        public void Shod(CircuitTyre tyre)
        {
            Tyre = tyre;
            for (var i = 0; i < 4; i++)
                (Wheels[i].Wear, Wheels[i].Heat, Wheels[i].Burst, Wheels[i].Lost, Lost) = (0f, 82f, false, false, Lost & ~(1 << (int)CircuitPart.WheelFrontLeft + i));
        }

        // What the crew can put right, one thing at a time.
        public void Mend(bool wing, bool brakes, bool arms, bool engine)
        {
            if (wing)
                (FrontWing, RearWing, Lost) = (1f, 1f, Lost & ~3);
            for (var i = 0; i < 4; i++)
            {
                if (brakes)
                    (Wheels[i].Pads, Wheels[i].Disc) = (1f, 200f);
                if (arms)
                    (Wheels[i].Arm, Wheels[i].Toe) = (1f, 0f);
            }
            if (engine)
                (m_Baked, Fire, Hot, Radiator[0], Radiator[1], Engine, Lost) = (0f, 0f, 95f, 1f, 1f, Mathf.Max(Engine, 0.75f), Lost & ~12);
        }

        public void Retire() => Out = true;

        // The marshals have been: no flames, and it stays where it is.
        public void Douse() => (Fire, m_Baked, Hot) = (0f, 0f, 95f);

        // Finished rubber lasts a while yet, slipping; then it bursts. How long the engine may stand over 145 degrees (s).
        const float k_Thin = 1.15f, k_Bakes = 20f;
        float m_Baked;
        public float Baked => m_Baked / k_Bakes;          // 0 .. 1: it catches fire

        // rubbed: what each tyre lost by sliding this frame (J); stopped: what each brake took (J).
        void Suffer(float seconds, System.Span<float> rubbed, System.Span<float> stopped)
        {
            var breeze = Mathf.Clamp(Speed, 0f, 90f);
            if ((m_Since += seconds) > k_Apart)
                System.Array.Clear(m_Took, 0, m_Took.Length);
            var (_, _, dry, wet) = s_Tyres[(int)Tyre];
            for (var i = 0; i < 4; i++)
            {
                ref var w = ref Wheels[i];
                if (w.Lost)
                    continue;
                var ran = Mathf.Abs(w.Spin) * k_Wheel * seconds;
                // Rubber warms by sliding and by being squeezed round, and cools in the air and in the wet.
                w.Heat += (rubbed[i] * 0.55f + ran * w.Load * 0.021f) / 9000f - (w.Heat - k_Air) * (0.004f + breeze * 0.00022f) * (1f + 0.9f * Wet) * seconds;
                w.Heat = Mathf.Min(w.Heat, 260f);
                var hard = (rubbed[i] / 5200f + ran * 0.42f * w.Load / 3200f) / Mathf.Lerp(dry, wet, Wet);
                w.Wear += hard * (1f + 3.5f * Mathf.InverseLerp(125f, 180f, w.Heat)) * (w.On is CircuitGround.Road ? 1f : 1.5f) + (w.Burst ? 0f : Mathf.InverseLerp(185f, 250f, w.Heat) * seconds * 0.05f);
                if (w.Wear >= k_Thin && !w.Burst && w.Load > 1500f && Speed > 12f)
                    Pop(i);
                w.Wear = Mathf.Min(w.Wear, k_Thin);
                // The discs: carbon that glows.
                w.Disc += stopped[i] / 1000f - (w.Disc - k_Air) * (0.010f + breeze * 0.0016f + Mathf.InverseLerp(700f, 1300f, w.Disc) * 0.05f) * (1f + 0.3f * Wet) * seconds;
                w.Disc = Mathf.Clamp(w.Disc, k_Air, 1500f);
                if (w.Disc > 1200f && w.Pads > 0f)
                    w.Pads = Mathf.Max(0f, w.Pads - (w.Disc - 1200f) / 300f * seconds * 0.45f);
            }
            // Revving on the spot is no work.
            var work = Throttle * Mathf.Clamp01(Revs) * (Pulls > 0f ? 1f : 0f) * Mathf.Lerp(0.15f, 1f, Speed / 12f);
            Fuel = Mathf.Max(0f, Fuel - (work * 82f * k_BurnEvery + 0.004f) * seconds);
            // Whole, it stays under 125 at any speed: a slow car must not cook itself.
            var cooling = (0.055f + breeze * 0.00045f) * (0.12f + 0.44f * (Radiator[0] + Radiator[1]));
            Hot += ((2.0f + 4.2f * work) * (Engine > 0.02f && !Out ? 1f : 0f) + Fire * 9f - (Hot - k_Air) * cooling) * seconds;
            Hot = Mathf.Clamp(Hot, 60f, 175f);
            if (Hot > 135f)
                Engine = Mathf.Max(0f, Engine - (Hot - 135f) * 0.0006f * seconds);
            m_Baked = Mathf.Clamp(m_Baked + (Hot > 145f ? seconds : -seconds), 0f, k_Bakes);
            if (m_Baked >= k_Bakes && Fire <= 0f && Fuel > 0f)
                Fire = 0.01f;
            if (Fire > 0f)
            {
                Fire = Mathf.Min(1f, Fire + seconds * 0.035f);
                Engine = Mathf.Max(0f, Engine - seconds * 0.035f * Fire);
                if (Fire > 0.3f)
                    RearWing = Mathf.Max(0f, RearWing - seconds * 0.025f);
            }
        }

        // A tyre lets go: bang.
        public void Pop(int wheel)
        {
            Wheels[wheel].Burst = true;
            Popped = wheel;
        }

        public int Popped = -1;         // the tyre that has just burst, until CircuitDust has shown it

        // A wheel torn off its arms.
        public void Tear(int wheel)
        {
            Wheels[wheel].Lost = true;
            Wheels[wheel].Arm = 0f;
            Lose(CircuitPart.WheelFrontLeft + wheel);
        }

        // One crash is one crash: while it bounces about, each part takes its hardest blow and not their sum.
        const float k_Apart = 1f;
        readonly float[] m_Took = new float[8];           // by CircuitPart
        float m_Since = 9f;

        // Straight into something, in m/s: paint only, an ordinary bad crash (130 km/h), and what tears a car open at once.
        // Measured: of the drivers who miss a corner and brake late, one in ten hits the wall at 130.
        public const float Brush = 5f, Bad = 36.1f, Bursts = 50f, Burns = 55.6f, Tears = 58.3f;

        // How fast damage adds up. The founder played it at 1 and asked for twice that. What one extreme hit does at once stays.
        const float k_Rate = 2f;

        float Take(CircuitPart part, float much)
        {
            ref var took = ref m_Took[(int)part];
            var more = Mathf.Max(0f, much - took);
            took = Mathf.Max(took, much);
            return more;
        }

        // into: how hard (m/s), at this place on the car (metres right of and ahead of its middle), pushed towards sign.
        void Break(float into, float right, float ahead, float pushed)
        {
            if (into <= Brush)
                return;
            m_Since = 0f;
            // Before the rate: 1 for a bad crash, 0.56 at 90 km/h, 0.2 at 50.
            var much = k_Rate * Mathf.Pow((into - Brush) / (Bad - Brush), 1.3f);
            if (ahead > 1.6f)
            {
                FrontWing = into > Bursts ? 0f : Mathf.Max(0f, FrontWing - Take(CircuitPart.FrontWing, much * 0.27f));
                if (FrontWing < 0.12f)
                    Lose(CircuitPart.FrontWing);
            }
            else if (ahead < -1.7f)
            {
                var more = Take(CircuitPart.RearWing, much * 0.24f);
                RearWing = into > Bursts ? 0f : Mathf.Max(0f, RearWing - more);
                Engine = Mathf.Max(Mathf.Min(Engine, 0.3f), Engine - more * 0.25f);
                if (RearWing < 0.12f)
                    Lose(CircuitPart.RearWing);
                // Hard enough splits a fuel line.
                if (into > Burns && Fire <= 0f && Fuel > 0f)
                    Fire = 0.01f;
            }
            if (Mathf.Abs(ahead) < 1.9f)
            {
                var side = right < 0f ? 0 : 1;
                Radiator[side] = Mathf.Max(0f, Radiator[side] - Take(CircuitPart.PodLeft + side, much * 0.14f));
                if (Radiator[side] < 0.25f)
                    Lose(CircuitPart.PodLeft + side);
            }
            // The wheel nearest takes most of it, unless the nose met it squarely.
            var wheel = (ahead > 0f ? 0 : 2) + (right < 0f ? 0 : 1);
            var share = Mathf.Abs(right) < 0.35f ? 0.25f : Mathf.Abs(ahead) is > 0.6f and < 3.4f ? 1f : 0.5f;
            ref var w = ref Wheels[wheel];
            if (w.Lost)
                return;
            var bent = Take(CircuitPart.WheelFrontLeft + wheel, much * share * 0.17f);
            w.Arm = Mathf.Max(0f, w.Arm - bent);
            if (bent > 0f)
                w.Toe = (pushed == 0f ? 1f : Mathf.Sign(pushed)) * (1f - w.Arm) * 0.10f;
            if (into > Bad)
                w.Pads = Mathf.Max(0f, w.Pads - bent);
            if (!w.Burst && share > 0.4f && (into > Bursts || w.Arm < 0.25f && into > 15f))
                Pop(wheel);
            if (w.Arm <= 0f || share > 0.4f && into > Tears)
                Tear(wheel);
        }
    }
}
