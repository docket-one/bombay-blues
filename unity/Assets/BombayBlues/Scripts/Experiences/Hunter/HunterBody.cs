using System;
using UnityEngine;

namespace BombayBlues.Experiences
{
    // A monkey or a monster made flesh. It is told where the chest, the look and the two hands are; everything between
    // them is worked out here each frame: one solid torso that swings from the shoulders, elbows that lag and stretch, hands that lie flat
    // on what they touch, fingers that splay, curl and peel, and a face. Joints sit side by side under one root, each
    // placed by itself, so any of them can stretch without skewing the next.
    public sealed class HunterBody : MonoBehaviour
    {
        // A hand as whoever drives the body gives it.
        public struct Palm
        {
            // The middle of the palm, which way the back of the hand faces, which way the fingers point.
            public Vector3 At, Up, Point;
            // Lies on something.
            public bool Down;
            // 0 open, 1 a fist. Each finger's own, if known (hand tracking), adds to it.
            public float Grip;
            public Vector3 Fingers;
            // Your own, seen by a camera: it follows at once, and the fingers do what yours do.
            public bool Yours;
        }

        public enum Carries { Nothing, InFist, ForHand, OnArm }

        static readonly string[] s_Torso = { "Hips", "Belly", "Waist", "Chest", "Neck", "Head", "Crown" };
        static readonly int s_Lag = Shader.PropertyToID("_Lag"), s_Pupil = Shader.PropertyToID("_Pupil"), s_Own = Shader.PropertyToID("_Own"), s_Fade = Shader.PropertyToID("_Fade"),
            s_Cells = Shader.PropertyToID("_Cells"), s_Wound = Shader.PropertyToID("_Wound"), s_Deep = Shader.PropertyToID("_Deep"), s_Feel = Shader.PropertyToID("_Feel"), s_EyeAt = Shader.PropertyToID("_EyeAt");

        [SerializeField] SkinnedMeshRenderer[] m_Levels;
        [SerializeField] Transform[] m_Joints;
        [SerializeField] string[] m_Names;
        [SerializeField] Vector3[] m_Rest;
        [SerializeField] int m_FingerCount = 2;
        [Tooltip("How much bigger than a monkey.")]
        [SerializeField] float m_Size = 1f;
        [SerializeField] bool m_Heavy;
        [Tooltip("The torso's underside above the floor when both arms are straight down.")]
        [SerializeField] float m_Under;
        [Tooltip("What the right arm carries: nothing, something held in the fist, something in place of the hand.")]
        [SerializeField] Carries m_Carries;
        [SerializeField] Transform m_Wheel;
        [SerializeField] Vector3 m_Axle;

        public HunterFace Face;
        [NonSerialized] public Vector3 Chest, Speed, Up = Vector3.up;
        // The way out of the wall it is pushing off, so elbows stay out of it.
        [NonSerialized] public Vector3 Wall;
        [NonSerialized] public Quaternion Look = Quaternion.identity;
        [NonSerialized] public float Facing;
        // Degrees the shoulders turn past the way it faces, after the hand that reaches.
        [NonSerialized] public float Swivel;
        public readonly Palm[] Hands = new Palm[2];
        // Your own body, seen from inside: no head in the way.
        [NonSerialized] public bool Own;
        // Arms not shown while it is your own: the camera doesn't see that hand.
        public readonly bool[] Unseen = new bool[2];
        // Pulled at by the feet or a hand: 1 = its own length.
        [NonSerialized] public float Stretch = 1f;
        // How hard the tool works, 0..1: a blade turns by it.
        [NonSerialized] public float Work;
        // Which pieces of the body are still there, a bit each: see Cell.
        [NonSerialized] public int Cells = Whole;
        // Nearly unseen: 0 solid, 1 gone.
        [NonSerialized] public float Fade;
        // Somebody pulls the head away from the shoulders, metres.
        [NonSerialized] public Vector3 Neck;

        // Left halves are the even bits, right ones the odd.
        public const int Head = 3, Trunk = 12, Hips = 48, ArmL = 64 + 256, ArmR = 128 + 512, ForeL = 256, ForeR = 512, Lefts = 0b0101010101, Rights = 0b1010101010, Whole = 1023;
        public static int Limb(int side) => side == 0 ? ArmL : ArmR;

        // Marks on the skin: where at rest and how wide; how deep (below nought: blood that is somebody else's), and a bruise.
        public const int Marks = 12;
        readonly Vector4[] m_Wound = new Vector4[Marks], m_Deep = new Vector4[Marks];
        int m_Marks;

        struct Arm
        {
            public int Clav, Up, Up2, Fore, Fore2, Hand, Finger, Thumb;
            public float Upper, Lower;
            public Vector3 Heel;
            public HunterSpring Elbow;
            // Where the elbow would point, and where it points now.
            public Vector3 Pole, Out;
            public HunterDial[] Curl;
            public HunterDial Splay;
            public Quaternion Turn;
            public bool Was;
            public float Late;
        }

        readonly int[] m_Torso = new int[7];
        readonly HunterSpring[] m_Spine = new HunterSpring[7];
        readonly Quaternion[] m_SpineTurn = new Quaternion[7];
        readonly Arm[] m_Arms = new Arm[2];
        int m_Jaw;
        readonly int[] m_Eyes = new int[2], m_Lids = new int[4];
        HunterDial m_Squash, m_Twist, m_Nod;
        float m_Turning;
        HunterSpring m_Lag;
        Quaternion m_HeadTurn = Quaternion.identity;
        MaterialPropertyBlock m_Block;
        float m_Breath;
        bool m_Ready;

        public float Size => m_Size;
        public bool Heavy => m_Heavy;
        public Vector3 HeadAt => m_Spine[5].At + m_HeadTurn * Vector3.up * (0.14f * m_Size);
        public Quaternion HeadTurn => m_HeadTurn;
        public Quaternion TorsoTurn => m_SpineTurn[3];
        public float Reach => m_Arms[0].Upper + m_Arms[0].Lower;
        // How high the chest rides when standing on both hands.
        public float Stand => m_Rest[Find("Chest")].y;
        // And when the torso rests on the floor.
        public float Sit => Stand - m_Under * m_Grown;
        // The working end of its right arm: a blade's middle, a hammer's face, the ends of the nails.
        public Vector3 Tip => m_Wheel != null ? m_Wheel.position : m_Joints[m_Arms[1].Hand].position + m_Joints[m_Arms[1].Hand].forward * ((m_Carries == Carries.ForHand ? 0.12f : 0.22f) * m_Size);
        // Where a piece came away: neck, shoulder, elbow, waist.
        public Vector3 End(int cells) => (cells & Trunk) != 0 || (cells & Hips) != 0 ? m_Spine[1].At : (cells & Head) != 0 ? m_Spine[4].At : (cells & (64 | 128)) != 0 ? Shoulder((cells & Lefts) != 0 ? 0 : 1) : m_Joints[m_Arms[(cells & Lefts) != 0 ? 0 : 1].Fore].localPosition;
        public Carries Tool => m_Carries;
        public Vector3 Shoulder(int side) => m_Spine[3].At + m_SpineTurn[3] * (m_Rest[m_Arms[side].Up] - m_Rest[m_Torso[3]]);
        public Vector3 EyesAt => m_Spine[5].At + m_HeadTurn * ((m_Rest[m_Eyes[0]] + m_Rest[m_Eyes[1]]) * 0.5f - m_Rest[m_Torso[5]]);
        public Transform Joint(string joint) => m_Joints[Find(joint)];
        public SkinnedMeshRenderer[] Levels => m_Levels;

        int Find(string joint) => Array.IndexOf(m_Names, joint);

        public void Ready()
        {
            if (m_Ready)
                return;
            m_Ready = true;
            Face ??= new HunterFace(GetHashCode());
            Face.Fierce = m_Heavy;
            m_Worn = GetComponentsInChildren<MeshRenderer>(true);
            for (var i = 0; i < 7; i++)
                m_Torso[i] = Find(s_Torso[i]);
            m_Jaw = Find("Jaw");
            for (var side = 0; side < 2; side++)
            {
                var s = side == 0 ? "L" : "R";
                m_Eyes[side] = Find("Eye" + s);
                (m_Lids[side * 2], m_Lids[side * 2 + 1]) = (Find("LidUp" + s), Find("LidLow" + s));
                var arm = new Arm { Clav = Find("Clav" + s), Up = Find("Up" + s), Up2 = Find("Up2" + s), Fore = Find("Fore" + s), Fore2 = Find("Fore2" + s), Hand = Find("Hand" + s), Finger = Find("F0a" + s), Thumb = Find("Ta" + s), Curl = new HunterDial[5], Turn = Quaternion.identity };
                arm.Upper = Vector3.Distance(m_Rest[arm.Up], m_Rest[arm.Fore]);
                arm.Lower = Vector3.Distance(m_Rest[arm.Fore], m_Rest[arm.Hand]);
                // From the middle of the palm on the ground back up to the wrist.
                arm.Heel = new Vector3(0f, m_Rest[arm.Hand].y, -0.7f * (m_Rest[arm.Finger].z - m_Rest[arm.Hand].z));
                m_Arms[side] = arm;
            }
            m_Block = new MaterialPropertyBlock();
            m_Made = m_Rest;
            m_Rest0 = (Vector3[])m_Rest.Clone();
            m_Size0 = m_Size;
            Place();
        }

        // As sculpted, which is where marks on the skin are measured; and as shaped since.
        Vector3[] m_Made, m_Rest0;
        float m_Size0, m_Grown = 1f;

        // Bigger or smaller than it was made, everywhere at once.
        public void Grow(float times)
        {
            Ready();
            m_Grown = times;
            m_Size = m_Size0 * times;
            m_Rest = Array.ConvertAll(m_Rest0, p => p * times);
            for (var side = 0; side < 2; side++)
            {
                ref var arm = ref m_Arms[side];
                arm.Upper = Vector3.Distance(m_Rest[arm.Up], m_Rest[arm.Fore]);
                arm.Lower = Vector3.Distance(m_Rest[arm.Fore], m_Rest[arm.Hand]);
                arm.Heel = new Vector3(0f, m_Rest[arm.Hand].y, -0.7f * (m_Rest[arm.Finger].z - m_Rest[arm.Hand].z));
            }
        }

        // Other bodies from the same bones: longer arms, another head, a wider or thinner torso.
        public void Shape(float arms, float head, float wide)
        {
            Ready();
            (m_HeadSize, m_Wide) = (head, wide);
            var lift = 0f;
            for (var side = 0; side < 2; side++)
            {
                var arm = m_Arms[side];
                var from = m_Rest0[arm.Up];
                var by = (m_Rest0[arm.Hand] - from) * (arms - 1f);
                foreach (var joint in new[] { arm.Up2, arm.Fore, arm.Fore2 })
                    m_Rest0[joint] = from + (m_Rest0[joint] - from) * arms;
                m_Rest0[arm.Hand] += by;
                for (var i = 0; i < m_FingerCount * 4; i++)
                    m_Rest0[arm.Finger + i] += by;
                for (var i = 0; i < 3; i++)
                    m_Rest0[arm.Thumb + i] += by;
                lift = -by.y;
            }
            for (var i = 0; i < m_Rest0.Length; i++)
                m_Rest0[i].y += lift;
            m_Under += lift;
            Grow(m_Grown);
        }

        float m_HeadSize = 1f, m_Wide = 1f;
        MeshRenderer[] m_Worn;
        (bool, bool, bool) m_Bare;

        // Worn on or held by this arm.
        bool On(MeshRenderer worn, int side)
        {
            var arm = m_Arms[side];
            foreach (var joint in new[] { arm.Up, arm.Up2, arm.Fore, arm.Fore2, arm.Hand })
                if (worn.transform.IsChildOf(m_Joints[joint]))
                    return true;
            return false;
        }


        // Flattened between two things: the whole body scaled about a place. One: as it was.
        public void Press(Vector3 about, Vector3 scale)
        {
            transform.localScale = scale;
            transform.localPosition = about - Vector3.Scale(scale, about);
        }

        // Where a place in the room is on the body when it rests, by the nearest joint that is still there.
        public Vector3 OnSkin(Vector3 at)
        {
            var best = 0;
            var near = float.MaxValue;
            for (var i = 0; i < m_Joints.Length; i++)
            {
                var far = (m_Joints[i].localPosition - at).sqrMagnitude;
                if (far < near && m_Joints[i].localScale.x > 0.1f * m_Grown)
                    (best, near) = (i, far);
            }
            return m_Made[best] + Quaternion.Inverse(m_Joints[best].localRotation) * (at - m_Joints[best].localPosition) / m_Grown;
        }

        // deep: 0.2 a bruise, 0.5 a cut, 1 to the bone, below nought only a stain.
        public void Mark(Vector3 rest, float wide, float deep)
        {
            var i = m_Marks++ % Marks;
            m_Wound[i] = new Vector4(rest.x, rest.y, rest.z, wide * m_Size0);
            // The last number: how far the blood has run, 0..1.
            m_Deep[i] = new Vector4(deep > 0.3f || deep < 0f ? 1f : 0f, Mathf.Max(0f, deep), deep is > 0f and <= 0.3f ? 1f : 0f, 0f);
        }

        public void Mark(string joint, Vector3 off, float wide, float deep) => Mark(m_Made[Find(joint)] + off * m_Size0, wide, deep);

        public void Clean() => (m_Marks, m_Cleaned) = (0, true);
        bool m_Cleaned;

        // Puts every joint where it would rest, with no springs left moving.
        public void Place()
        {
            var turn = Quaternion.Euler(0f, Facing, 0f);
            for (var i = 0; i < 7; i++)
            {
                m_SpineTurn[i] = turn;
                m_Spine[i] = new HunterSpring { At = Chest + turn * (m_Rest[m_Torso[i]] - m_Rest[m_Torso[3]]), Speed = Speed };
            }
            m_HeadTurn = Look;
            m_Twist = new HunterDial { At = Facing };
            m_Lag = new HunterSpring { Speed = Speed };
            (m_Trail, m_Pull, m_LastSpeed, m_Heave, m_Nod) = (default, Vector3.zero, Speed, 0f, default);
            m_Roll = new HunterSpring { At = Up };
            for (var side = 0; side < 2; side++)
            {
                m_Arms[side].Elbow = new HunterSpring { At = Shoulder(side), Speed = Speed };
                m_Arms[side].Turn = turn;
                m_Arms[side].Pole = m_Arms[side].Out = Pole(side).normalized;
            }
        }

        // Landed, or was hit: it flattens and bounces back.
        public void Thump(float force)
        {
            m_Squash.Speed -= 7f * force;
            Face.Jolt(Mathf.Clamp01(force));
        }

        // Turns whatever ran along `rest`, with `restSide` beside it, to run along `now`.
        static Quaternion Aim(Vector3 rest, Vector3 restSide, Vector3 now, Vector3 side) =>
            Quaternion.LookRotation(now, side) * Quaternion.Inverse(Quaternion.LookRotation(rest, restSide));

        void Put(int joint, Vector3 at, Quaternion turn, Vector3 scale)
        {
            m_Joints[joint].SetLocalPositionAndRotation(at, turn);
            m_Joints[joint].localScale = scale * m_Grown;
        }

        // After whoever drives it has set the chest, the look and the hands.
        public void Step(float dt)
        {
            Ready();
            if (dt <= 0f)
                return;
            Face.Step(dt);
            var parts = Mathf.Clamp(Mathf.CeilToInt(dt / 0.009f), 1, 5);
            for (var i = 0; i < parts; i++)
                Swing(dt / parts, (i + 1f) / parts - 1f, dt);
            Pose(dt);
        }

        void Swing(float dt, float back, float whole)
        {
            // Smaller things swing faster.
            var pace = Mathf.Pow(m_Size, -0.45f);
            // Fear shakes all of it, not only the face.
            var chest = Chest + Speed * (back * whole) + (Own ? Vector3.zero : new Vector3(Mathf.Sin(m_Breath * 23f), 0.4f * Mathf.Sin(m_Breath * 31f), Mathf.Sin(m_Breath * 27f)) * (0.011f * m_Size * Face.Shiver));
            // One solid piece (founder, 25 December: "ensure the body is stiff"): nothing in the back bends. The bounce is in how
            // the whole of it moves: thrown up by the arms, swung from the shoulders, tipped from hand to hand.
            m_Twist.Follow(Mathf.DeltaAngle(0f, Facing - m_Twist.At) + m_Twist.At, 4.5f * pace, 0.55f, dt);
            // A little shorter as the arms throw it up, a little longer as it floats.
            m_Squash.Follow(Mathf.Clamp(m_Heave * -0.002f / Mathf.Sqrt(m_Size), -0.04f, 0.04f), 4.2f * pace, 0.45f, dt);
            var tall = Mathf.Clamp(1f + m_Squash.At, 0.55f, 1.5f) * Stretch;
            // Its low end hangs back while it runs, further while it speeds up, and swings on past when it stops.
            var pulled = Vector3.ProjectOnPlane(Speed, Vector3.up) * 0.020f + Vector3.ProjectOnPlane(m_Pull, Vector3.up) * 0.009f;
            m_Trail.Follow(Vector3.ClampMagnitude(pulled / Mathf.Sqrt(m_Size), 0.38f) * (Own ? 0.3f : 1f), Vector3.zero, 2.4f * pace, 0.45f, dt);
            m_Roll.Follow(Up, Vector3.zero, 4.5f * pace, 0.45f, dt);
            var block = Quaternion.FromToRotation(Vector3.up, m_Roll.At.normalized + m_Trail.At) * Quaternion.Euler(0f, m_Twist.At + 0.6f * Swivel, 0f);
            for (var i = 0; i < 6; i++)
            {
                m_SpineTurn[i] = i < 4 ? block : Quaternion.Slerp(block, m_HeadTurn, i == 4 ? 0.3f : 0.5f);
                (m_Spine[i].At, m_Spine[i].Speed) = (chest + block * (m_Rest[m_Torso[i]] - m_Rest[m_Torso[3]]) * tall + Neck * (i < 4 ? 0f : i == 4 ? 0.42f : 1f), Speed);
            }
            // Screaming throws the head back and shakes it; a loud word makes it nod.
            var scream = Face.Scream;
            var shake = new Vector3(Mathf.Sin(m_Breath * 97f), Mathf.Sin(m_Breath * 61f), Mathf.Sin(m_Breath * 79f)) * (1.6f * scream);
            m_Nod.Follow(Own ? 0f : Mathf.Clamp(m_Heave * 0.35f, -7f, 9f), 3.4f * pace, 0.38f, dt);
            var look = Look * Quaternion.Euler(-15f * scream - 2.5f * Face[HunterFace.Part.Jaw] + shake.x + m_Nod.At, shake.y, shake.z) * (Own ? Quaternion.identity : Quaternion.Euler(Face.Nod));
            m_HeadTurn = Quaternion.Slerp(m_HeadTurn, look, 1f - Mathf.Exp(-22f * pace * dt));
            m_Lag.Follow(Vector3.zero, Vector3.zero, 3f, 0.4f, dt);
            m_Lag.At = Vector3.ClampMagnitude(m_Lag.At - (Speed - m_LastSpeed) * 0.10f, 1f);
            m_Pull = Vector3.Lerp(m_Pull, Vector3.ClampMagnitude((Speed - m_LastSpeed) / dt, 30f), 1f - Mathf.Exp(-12f * dt));
            m_Heave = Mathf.Lerp(m_Heave, Mathf.Clamp((Speed.y - m_LastSpeed.y) / dt, -30f, 40f), 1f - Mathf.Exp(-28f * dt));
            m_LastSpeed = Speed;
            for (var side = 0; side < 2; side++)
                Bend(ref m_Arms[side], side, dt, pace);
        }

        Vector3 m_LastSpeed, m_Pull;
        // How hard it is being thrown up (above nought) or dropped.
        float m_Heave;
        // How far the low end hangs behind, as a slope; and which way is up for the torso.
        HunterSpring m_Trail, m_Roll;

        Vector3 Wrist(in Arm arm, int side, Quaternion turn) => Hands[side].At + turn * arm.Heel;

        void Bend(ref Arm arm, int side, float dt, float pace)
        {
            ref var hand = ref Hands[side];
            var goal = Quaternion.LookRotation(hand.Point, hand.Up);
            // A palm on the ground is held by it; a free one trails.
            arm.Turn = Quaternion.Slerp(arm.Turn, goal, 1f - Mathf.Exp(-(hand.Down || hand.Yours ? 30f : 10f) * pace * dt));
            if (hand.Down && !arm.Was)
            {
                arm.Splay.Speed += 13f;
                for (var i = 0; i < arm.Curl.Length; i++)
                    arm.Curl[i].Speed -= 9f + 2f * i;
            }
            arm.Was = hand.Down;
            arm.Splay.Follow(hand.Down ? 0.35f : hand.Grip > 0.4f ? -0.4f : 0f, 6f * pace, 0.4f, dt);
            for (var i = 0; i < arm.Curl.Length; i++)
            {
                var own = i == 4 ? hand.Fingers.x : i == 0 ? hand.Fingers.y : hand.Fingers.z;
                var curl = side == 1 && m_Carries == Carries.InFist ? 1f : hand.Down ? 0f : hand.Yours ? hand.Grip : Mathf.Max(hand.Grip, 0.34f + 0.05f * i);
                arm.Curl[i].Follow(Mathf.Max(curl, own), (7.4f - 0.8f * i) * pace, hand.Grip > 0.4f ? 0.75f : 0.45f, dt);
            }

            Vector3 shoulder = Shoulder(side), wrist = Wrist(arm, side, arm.Turn), to = wrist - shoulder;
            var far = Mathf.Max(to.magnitude, 0.02f);
            var stretch = Mathf.Max(1f, far / ((arm.Upper + arm.Lower) * 0.985f));
            float a = arm.Upper * stretch, b = arm.Lower * stretch;
            far = Mathf.Max(far, Mathf.Abs(a - b) * 1.05f);
            var along = to.normalized;
            var x = Mathf.Clamp((a * a - b * b + far * far) / (2f * far), -a, a);
            // Turned, never flipped, however fast the hand passes the shoulder; and kept out of a wall.
            arm.Pole = Vector3.Slerp(arm.Pole, (Pole(side) + Wall * 1.6f).normalized, 1f - Mathf.Exp(-12f * pace * dt));
            var flat = Vector3.ProjectOnPlane(arm.Pole, along);
            var pole = Vector3.Slerp(arm.Out, flat.normalized, 1f - Mathf.Exp(-(4f + 40f * flat.magnitude) * dt));
            pole = arm.Out = Vector3.ProjectOnPlane(pole, along).normalized;
            var elbow = shoulder + along * x + pole * Mathf.Sqrt(Mathf.Max(0f, a * a - x * x));
            arm.Elbow.Follow(elbow, Speed * (hand.Down ? 0.5f : 1f), 7.6f * pace, 0.36f, dt);
            // Never so late that the arm folds wrongly.
            var off = arm.Elbow.At - elbow;
            arm.Elbow.At = elbow + Vector3.ClampMagnitude(off, 0.13f * m_Size);
        }

        // Elbows point back and out, a little up when leaning on them. Seen from inside they hang, or they would fold up before your eyes.
        Vector3 Pole(int side) => Own ? Quaternion.LookRotation(Vector3.ProjectOnPlane(m_SpineTurn[3] * Vector3.forward, Vector3.up) + m_SpineTurn[3] * Vector3.forward * 1e-3f) * new Vector3(side == 0 ? -0.8f : 0.8f, -0.9f, -0.2f) : m_SpineTurn[3] * new Vector3(side == 0 ? -0.62f : 0.62f, 0.12f, -0.9f);

        void Pose(float dt)
        {
            m_Breath += dt * (1.1f + 2.6f * Face.Shiver) * Mathf.Pow(m_Size, -0.5f);
            var breath = 1f + 0.06f * Face.Scream + 0.022f * Mathf.Sin(m_Breath * 2f * Mathf.PI * 0.45f);
            var wide = 1f / Mathf.Sqrt(Mathf.Clamp(1f + m_Squash.At, 0.55f, 1.5f) * Mathf.Lerp(1f, Stretch, 0.7f));
            for (var i = 0; i < 5; i++)
                Put(m_Torso[i], m_Spine[i].At, m_SpineTurn[i], new Vector3(wide * m_Wide, 1f, wide * m_Wide) * (i is 2 or 3 ? breath : i == 4 ? 1f / Mathf.Sqrt(1f + Neck.magnitude / (0.10f * m_Size)) : 1f));
            var head = Own ? 0.001f : m_HeadSize;
            PoseHead(m_Joints, m_Spine[5].At, m_HeadTurn, head);
            for (var side = 0; side < 2; side++)
                PoseArm(ref m_Arms[side], side);
            if (m_Wheel != null)
                m_Wheel.localRotation = Quaternion.AngleAxis(m_Turning = Mathf.Repeat(m_Turning + dt * Mathf.Lerp(140f, 1700f, Work), 360f), m_Axle);
            for (var level = 0; level < m_Levels.Length; level++)
            {
                if (level < 2 && m_Levels[level].enabled)
                    PoseSkin(m_Levels[level]);
            }
            if (m_Cleaned)
                Array.Clear(m_Wound, 0, Marks);
            m_Cleaned = false;
            for (var i = 0; i < Marks; i++)
                m_Deep[i].w = Mathf.MoveTowards(m_Deep[i].w, 1f, dt * 0.55f);
            var (hideL, hideR) = (Own && Unseen[0], Own && Unseen[1]);
            Dress(m_Block, Cells & ~((hideL ? ArmL : 0) | (hideR ? ArmR : 0)));
            m_Block.SetVector(s_Lag, m_Lag.At);
            m_Block.SetFloat(s_Own, Own ? 1f : 0f);
            m_Block.SetFloat(s_Fade, Fade);
            // What it wears and holds can't fade, so it goes with the last of the body.
            var bare = (Fade > 0.6f, hideL, hideR);
            if (bare != m_Bare)
            {
                m_Bare = bare;
                foreach (var worn in m_Worn)
                    worn.enabled = !(bare.Item1 || hideL && On(worn, 0) || hideR && On(worn, 1));
            }
            foreach (var level in m_Levels)
            {
                if (!level.enabled)
                    continue;
                level.SetPropertyBlock(m_Block);
                level.localBounds = new Bounds(Chest, Vector3.one * (3.2f * m_Size));
            }
        }

        // What the skin shows: which pieces are there, marks, tears, red eyes. For the body and for any piece off it.
        public void Dress(MaterialPropertyBlock block, int cells)
        {
            block.SetFloat(s_Cells, cells);
            block.SetVectorArray(s_Wound, m_Wound);
            block.SetVectorArray(s_Deep, m_Deep);
            block.SetFloat(s_Pupil, Face[HunterFace.Part.Pupil]);
            block.SetVector(s_Feel, new Vector4(Face.Tears, Face.Red, m_Size0, 0f));
            block.SetVector(s_EyeAt, m_Made[m_Eyes[1]]);
        }

        public void PoseSkin(SkinnedMeshRenderer skin)
        {
            for (var i = 0; i < HunterFace.Shapes; i++)
                skin.SetBlendShapeWeight(i, Mathf.Clamp(Face.Shape(i), -0.8f, 1.6f) * 100f);
        }

        // The head with its jaw, eyes and lids; `joints` are the body's own, or a lost head's.
        public void PoseHead(Transform[] joints, Vector3 at, Quaternion turn, float size)
        {
            Vector3 OnHead(int joint) => at + turn * ((m_Rest[joint] - m_Rest[m_Torso[5]]) * size);
            void Set(int joint, Vector3 place, Quaternion way, float scale)
            {
                joints[joint].SetLocalPositionAndRotation(place, way);
                joints[joint].localScale = Vector3.one * (scale * m_Grown);
            }
            Set(m_Torso[5], at, turn, size);
            Set(m_Torso[6], OnHead(m_Torso[6]), turn, size);
            Set(m_Jaw, OnHead(m_Jaw), turn * Quaternion.Euler(Mathf.Clamp(Face[HunterFace.Part.Jaw], -0.05f, 1.35f) * (m_Heavy ? 40f : 34f), 0f, 0f), size);
            var bulge = Mathf.Clamp(Face[HunterFace.Part.Bulge], 0.8f, 2.1f);
            for (var side = 0; side < 2; side++)
            {
                var out_ = turn * new Vector3(side == 0 ? -0.10f : 0.10f, 0.10f, 1f) * ((bulge - 1f) * 0.034f * m_Size * size);
                var look = Face.Eye(side);
                var eye = OnHead(m_Eyes[side]) + out_;
                Set(m_Eyes[side], eye, turn * Quaternion.Euler(-look.y, look.x, 0f), bulge * size);
                var lid = Face.Lid(side);
                float up = Mathf.Lerp(-8f, 58f, Mathf.InverseLerp(0f, 1f, lid)) - Mathf.Min(86f, Mathf.Max(0f, -lid) * 60f);
                var tilt = Face[HunterFace.Part.BrowDown] * 16f - Face[HunterFace.Part.BrowUp] * 6f - Face[HunterFace.Part.Worry] * 15f;
                Set(m_Lids[side * 2], eye, turn * Quaternion.Euler(up - look.y * 0.3f, 0f, (side == 0 ? -1f : 1f) * tilt), bulge * size);
                Set(m_Lids[side * 2 + 1], eye, turn * Quaternion.Euler(Mathf.Lerp(52f, -30f, Mathf.Max(Face[HunterFace.Part.LidLow], Face.Swollen[side] * 0.6f)), 0f, 0f), bulge * size);
            }
        }

        // A piece that has come off, as it lay at that moment. Its face, if it has one, goes on as long as the owner's does.
        public HunterPiece Part(int cells)
        {
            Pose(0f);
            var go = new GameObject("Piece");
            go.transform.SetParent(transform.parent, false);
            var bones = new Transform[m_Joints.Length];
            for (var i = 0; i < bones.Length; i++)
            {
                bones[i] = new GameObject(m_Names[i]).transform;
                bones[i].SetParent(go.transform, false);
                bones[i].SetLocalPositionAndRotation(m_Joints[i].localPosition, m_Joints[i].localRotation);
                bones[i].localScale = m_Joints[i].localScale;
            }
            // Its own middle, so it can be thrown and spin.
            Vector3 a, b;
            if ((cells & Head) != 0 && (cells & Trunk) == 0) (a, b) = (m_Spine[5].At, m_Spine[5].At + m_HeadTurn * Vector3.up * (0.16f * m_Size));
            else if ((cells & (Trunk | Hips)) != 0) (a, b) = ((cells & Hips) != 0 ? m_Spine[0].At : m_Spine[2].At, (cells & Trunk) != 0 ? m_Spine[3].At : m_Spine[1].At);
            else
            {
                var arm = m_Arms[(cells & Lefts) != 0 ? 0 : 1];
                (a, b) = ((cells & (64 | 128)) != 0 ? m_Joints[arm.Up].localPosition : m_Joints[arm.Fore].localPosition, (cells & (256 | 512)) != 0 ? m_Joints[arm.Hand].localPosition : m_Joints[arm.Fore].localPosition);
            }
            var middle = (a + b) / 2f;
            foreach (var bone in bones)
                bone.localPosition -= middle;
            go.transform.localPosition = middle;
            var skins = new SkinnedMeshRenderer[1];
            foreach (var level in m_Levels)
            {
                if (!level.enabled)
                    continue;
                var skin = skins[0] = new GameObject("Skin").AddComponent<SkinnedMeshRenderer>();
                skin.transform.SetParent(go.transform, false);
                (skin.sharedMesh, skin.bones, skin.rootBone, skin.sharedMaterials, skin.quality) = (level.sharedMesh, bones, go.transform, level.sharedMaterials, level.quality);
                (skin.shadowCastingMode, skin.receiveShadows, skin.forceMatrixRecalculationPerRender) = (UnityEngine.Rendering.ShadowCastingMode.Off, false, level.forceMatrixRecalculationPerRender);
                skin.localBounds = new Bounds(Vector3.zero, Vector3.one * (2.2f * m_Size));
            }
            var piece = go.AddComponent<HunterPiece>();
            piece.Begin(this, cells, bones, skins[0], a - middle, b - middle, (cells & (Head | Trunk | Hips)) != 0 ? 0.13f * m_Size : 0.055f * m_Size, m_Spine[5].At - middle, m_HeadTurn);
            return piece;
        }

        public Color Fur { get; private set; } = new(0.03f, 0.42f, 0.04f);

        // Eyes of another colour, alight or not; bare skin of another colour.
        public void Paint(Color eyes, float glow, Color? skin = null)
        {
            Coats();
            foreach (var level in m_Levels)
                foreach (var coat in level.sharedMaterials)
                {
                    coat.SetColor("_Iris", eyes);
                    coat.SetFloat("_Glow", glow);
                    if (skin is { } color)
                        coat.SetColor("_Bare", color);
                }
        }

        // Its own colours: each player's choice. And how long the hair is, metres; none at all is marble.
        public void Dye(Color fur, Color tips, float? hair = null)
        {
            Coats();
            Fur = fur;
            foreach (var level in m_Levels)
                foreach (var coat in level.sharedMaterials)
                {
                    coat.SetColor("_Fur", fur);
                    coat.SetColor("_Tips", tips);
                    if (hair is { } far)
                    {
                        coat.SetFloat("_Long", far);
                        coat.SetFloat("_Stone", far <= 0f ? 1f : 0f);
                    }
                }
        }

        // From now on nobody else's change with them.
        void Coats()
        {
            if (m_Coated)
                return;
            m_Coated = true;
            foreach (var level in m_Levels)
                level.sharedMaterials = Array.ConvertAll(level.sharedMaterials, coat => new Material(coat));
        }

        bool m_Coated;

        void OnDestroy()
        {
            if (m_Coated)
                foreach (var level in m_Levels)
                    foreach (var coat in level.sharedMaterials)
                        if (Application.isPlaying) Destroy(coat); else DestroyImmediate(coat);
        }

        // 0 near, 1 across a room, 2 far. How many joints move doesn't change: only what is drawn.
        public void Detail(int level)
        {
            for (var i = 0; i < m_Levels.Length; i++)
                m_Levels[i].enabled = i == level;
        }

        void PoseArm(ref Arm arm, int side)
        {
            var hand = Hands[side];
            Vector3 shoulder = Shoulder(side), elbow = arm.Elbow.At, wrist = Wrist(arm, side, arm.Turn);
            // The shoulder goes a little way with the hand.
            var reach = wrist - shoulder;
            shoulder += reach.normalized * (Mathf.Clamp01(reach.magnitude / Reach - 0.75f) * 0.16f * m_Size);
            var pole = Pole(side);
            Vector3 restSide = m_Rest[arm.Up], restPole = new(side == 0 ? -0.62f : 0.62f, 0.12f, -0.9f);
            var upper = Aim(m_Rest[arm.Fore] - m_Rest[arm.Up], restPole, elbow - shoulder, pole);
            var lower = Aim(m_Rest[arm.Hand] - m_Rest[arm.Fore], restPole, wrist - elbow, pole);
            // The forearm takes the hand's twist, more of it nearer the wrist.
            var axis = (wrist - elbow).normalized;
            var twist = Twist(arm.Turn * Quaternion.Inverse(lower), axis);
            float a = Vector3.Distance(shoulder, elbow) / arm.Upper, b = Vector3.Distance(elbow, wrist) / arm.Lower;
            Vector3 thinA = Vector3.one / Mathf.Sqrt(Mathf.Clamp(a, 0.7f, 2.2f)), thinB = Vector3.one / Mathf.Sqrt(Mathf.Clamp(b, 0.7f, 2.2f));
            var clavAt = m_Spine[3].At + m_SpineTurn[3] * (m_Rest[arm.Clav] - m_Rest[m_Torso[3]]);
            Put(arm.Clav, clavAt, Quaternion.Slerp(m_SpineTurn[3], Aim(restSide - m_Rest[arm.Clav], Vector3.up, shoulder - clavAt, m_SpineTurn[3] * Vector3.up), 0.6f), Vector3.one);
            Put(arm.Up, shoulder, upper, thinA);
            Put(arm.Up2, shoulder + upper * ((m_Rest[arm.Up2] - m_Rest[arm.Up]) * a), Quaternion.Slerp(upper, lower, 0.16f), thinA);
            Put(arm.Fore, elbow, Quaternion.AngleAxis(twist * 0.2f, axis) * Quaternion.Slerp(upper, lower, 0.7f), thinB);
            Put(arm.Fore2, elbow + lower * ((m_Rest[arm.Fore2] - m_Rest[arm.Fore]) * b), Quaternion.AngleAxis(twist * 0.55f, axis) * lower, thinB);
            Put(arm.Hand, wrist, arm.Turn, Vector3.one);
            // Fingers, each from the palm outward; none where a tool sits in their place.
            var whole = side == 1 && m_Carries == Carries.ForHand ? 0.02f : 1f;
            for (var finger = 0; finger < m_FingerCount; finger++)
            {
                var first = arm.Finger + finger * 4;
                var middle = (m_FingerCount - 1) * 0.5f;
                var turn = arm.Turn * Quaternion.Euler(0f, (side == 0 ? -1f : 1f) * (finger - middle) / Mathf.Max(middle, 0.5f) * arm.Splay.At * 12f, 0f);
                Finger(first, 4, wrist + arm.Turn * (m_Rest[first] - m_Rest[arm.Hand]) * whole, turn, arm.Curl[finger == 0 ? 0 : Mathf.Min(finger, 3)].At, 58f, whole);
            }
            Finger(arm.Thumb, 3, wrist + arm.Turn * (m_Rest[arm.Thumb] - m_Rest[arm.Hand]) * whole, arm.Turn * Quaternion.Euler(0f, (side == 0 ? 1f : -1f) * arm.Splay.At * 10f, 0f), arm.Curl[4].At, 46f, whole);
        }

        void Finger(int first, int count, Vector3 at, Quaternion turn, float curl, float most, float size)
        {
            for (var i = 0; i < count; i++)
            {
                if (i < count - 1)
                {
                    var way = m_Rest[first + i + 1] - m_Rest[first + i];
                    way.y = 0f;
                    turn *= Quaternion.AngleAxis(curl * most * (i == 0 ? 0.75f : 1f), Vector3.Cross(Vector3.up, way).normalized);
                }
                Put(first + i, at, turn, Vector3.one * size);
                if (i < count - 1)
                    at += turn * (m_Rest[first + i + 1] - m_Rest[first + i]) * size;
            }
        }

        // Degrees of a turn that are about one axis.
        static float Twist(Quaternion turn, Vector3 axis)
        {
            var along = Vector3.Dot(new Vector3(turn.x, turn.y, turn.z), axis);
            var angle = 2f * Mathf.Atan2(along, turn.w) * Mathf.Rad2Deg;
            return Mathf.Clamp(Mathf.DeltaAngle(0f, angle), -150f, 150f);
        }
    }
}
