using System;
using UnityEngine;

namespace BombayBlues.Experiences
{
    // A monkey or a monster made flesh. It is told where the chest, the look and the two hands are; everything between
    // them is worked out here each frame: a back that swings on springs, elbows that lag and stretch, hands that lie flat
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
        }

        static readonly string[] s_Torso = { "Hips", "Belly", "Waist", "Chest", "Neck", "Head", "Crown" };
        static readonly int s_Lag = Shader.PropertyToID("_Lag"), s_Pupil = Shader.PropertyToID("_Pupil"), s_Own = Shader.PropertyToID("_Own");

        [SerializeField] SkinnedMeshRenderer[] m_Levels;
        [SerializeField] Transform[] m_Joints;
        [SerializeField] string[] m_Names;
        [SerializeField] Vector3[] m_Rest;
        [SerializeField] int m_FingerCount = 2;
        [Tooltip("How much bigger than a monkey.")]
        [SerializeField] float m_Size = 1f;
        [SerializeField] bool m_Heavy;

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
        // Pulled at by the feet or a hand: 1 = its own length.
        [NonSerialized] public float Stretch = 1f;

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
        HunterSpring m_Lag;
        Quaternion m_HeadTurn = Quaternion.identity;
        MaterialPropertyBlock m_Block;
        float m_Breath;
        bool m_Ready;

        public float Size => m_Size;
        public bool Heavy => m_Heavy;
        public float Reach => m_Arms[0].Upper + m_Arms[0].Lower;
        // How high the chest rides when standing on both hands.
        public float Stand => m_Rest[Find("Chest")].y;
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
            Place();
        }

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
            m_Joints[joint].localScale = scale;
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
            var chest = Chest + Speed * (back * whole);
            // Loose, like something hung from two arms (founder, 25 December: "it is stiff in one piece"). From inside your own
            // body the head stays steady, for comfort.
            m_Twist.Follow(Mathf.DeltaAngle(0f, Facing - m_Twist.At) + m_Twist.At, 2.4f * pace, 0.34f, dt);
            var facing = Quaternion.Euler(0f, Facing, 0f);
            var lean = Quaternion.FromToRotation(Vector3.up, Up) * facing;
            m_SpineTurn[3] = lean * Quaternion.Euler(0f, Swivel, 0f);
            (m_Spine[3].At, m_Spine[3].Speed) = (chest, Speed);
            // Pressed flat while the arms throw it up, drawn long while it floats.
            m_Squash.Follow(Mathf.Clamp(m_Heave * -0.0075f / Mathf.Sqrt(m_Size), -0.17f, 0.14f), 3.4f * pace, 0.32f, dt);
            var tall = Mathf.Clamp(1f + m_Squash.At, 0.55f, 1.5f) * Stretch;
            // The body follows after the chest (founder, 25 December): dragged behind while it moves, further while it speeds
            // up, swinging on past when it stops. Late and a little loose, so it never moves as one piece.
            var pulled = Vector3.ProjectOnPlane(Speed, Vector3.up) * 0.085f + Vector3.ProjectOnPlane(m_Pull, Vector3.up) * 0.022f;
            m_Trail.Follow(Vector3.ClampMagnitude(pulled / Mathf.Sqrt(m_Size), 0.95f), Vector3.zero, 1.7f * pace, 0.42f, dt);
            // The shoulders roll from hand to hand; the hips hear of it late and swing past.
            m_Roll.Follow(Up, Vector3.zero, 2.1f * pace, 0.36f, dt);
            // Down the back: each joint hangs from the one above, later and looser the lower it is.
            var hang = Quaternion.FromToRotation(Vector3.up, m_Roll.At) * Quaternion.Euler(0f, m_Twist.At - 0.5f * Swivel, 0f);
            for (var i = 2; i >= 0; i--)
            {
                // More with every joint, so the back curves instead of tipping.
                var after = Quaternion.FromToRotation(Vector3.up, Vector3.up + m_Trail.At * ((3 - i) / 3f)) * hang;
                var bend = Quaternion.Slerp(m_SpineTurn[i + 1], after, 0.7f);
                var rest = m_Rest[m_Torso[i]] - m_Rest[m_Torso[i + 1]];
                Link(ref m_Spine[i], m_Spine[i + 1], bend * rest * tall, (3.7f - 0.65f * (2 - i)) * pace, m_Heavy ? 0.46f : 0.36f, dt, 0.17f);
                m_SpineTurn[i] = Aim(-rest, Vector3.forward, m_Spine[i + 1].At - m_Spine[i].At, bend * Vector3.forward);
            }
            // Up the neck: the head leads, and bobs a little late.
            for (var i = 4; i < 6; i++)
            {
                var rest = m_Rest[m_Torso[i]] - m_Rest[m_Torso[i - 1]];
                var bend = i == 4 ? lean : Quaternion.Slerp(lean, Look, 0.35f);
                Link(ref m_Spine[i], m_Spine[i - 1], bend * rest * Mathf.Lerp(1f, tall, Own ? 0.3f : 0.7f), (Own ? 8.5f : 4.6f) * pace, Own ? 0.6f : 0.36f, dt, Own ? 0.12f : 0.22f);
                m_SpineTurn[i] = bend;
            }
            // Screaming throws the head back and shakes it; a loud word makes it nod.
            var scream = Face.Scream;
            var shake = new Vector3(Mathf.Sin(m_Breath * 97f), Mathf.Sin(m_Breath * 61f), Mathf.Sin(m_Breath * 79f)) * (1.6f * scream);
            m_Nod.Follow(Own ? 0f : Mathf.Clamp(m_Heave * 0.55f, -11f, 15f), 3.0f * pace, 0.30f, dt);
            var look = Look * Quaternion.Euler(-15f * scream - 2.5f * Face[HunterFace.Part.Jaw] + shake.x + m_Nod.At, shake.y, shake.z);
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
        // How far the lower body hangs behind, as a slope; and which way is up for the hips.
        HunterSpring m_Trail, m_Roll;

        static void Link(ref HunterSpring joint, in HunterSpring from, Vector3 offset, float hertz, float damping, float dt, float slack)
        {
            joint.Follow(from.At + offset, from.Speed, hertz, damping, dt);
            // Skin gives a little; bone doesn't give much.
            var way = joint.At - from.At;
            float length = way.magnitude, full = offset.magnitude;
            var held = Mathf.Clamp(length, full * (1f - slack), full * (1f + slack));
            if (length > 1e-5f && !Mathf.Approximately(length, held))
            {
                way /= length;
                joint.At = from.At + way * held;
                joint.Speed -= way * Vector3.Dot(joint.Speed - from.Speed, way);
            }
        }

        Vector3 Wrist(in Arm arm, int side, Quaternion turn) => Hands[side].At + turn * arm.Heel;

        void Bend(ref Arm arm, int side, float dt, float pace)
        {
            ref var hand = ref Hands[side];
            var goal = Quaternion.LookRotation(hand.Point, hand.Up);
            // A palm on the ground is held by it; a free one trails.
            arm.Turn = Quaternion.Slerp(arm.Turn, goal, 1f - Mathf.Exp(-(hand.Down ? 30f : 10f) * pace * dt));
            if (hand.Down && !arm.Was)
            {
                arm.Splay.Speed += 13f;
                m_Squash.Speed -= 0.8f * Mathf.Clamp01(Speed.magnitude / 8f);
                for (var i = 0; i < arm.Curl.Length; i++)
                    arm.Curl[i].Speed -= 9f + 2f * i;
            }
            arm.Was = hand.Down;
            arm.Splay.Follow(hand.Down ? 0.35f : hand.Grip > 0.4f ? -0.4f : 0f, 6f * pace, 0.4f, dt);
            for (var i = 0; i < arm.Curl.Length; i++)
            {
                var own = i == 4 ? hand.Fingers.x : i == 0 ? hand.Fingers.y : hand.Fingers.z;
                var curl = hand.Down ? 0f : Mathf.Max(hand.Grip, 0.34f + 0.05f * i);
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

        // Elbows point back and out, a little up when leaning on them.
        Vector3 Pole(int side) => m_SpineTurn[3] * new Vector3(side == 0 ? -0.62f : 0.62f, 0.12f, -0.9f);

        void Pose(float dt)
        {
            m_Breath += dt * (Face.Now is HunterFace.Mood.Scared or HunterFace.Mood.Held ? 3.1f : 1.1f) * Mathf.Pow(m_Size, -0.5f);
            var breath = 1f + 0.06f * Face.Scream + 0.022f * Mathf.Sin(m_Breath * 2f * Mathf.PI * 0.45f);
            var wide = 1f / Mathf.Sqrt(Mathf.Clamp(1f + m_Squash.At, 0.55f, 1.5f) * Mathf.Lerp(1f, Stretch, 0.7f));
            for (var i = 0; i < 5; i++)
                Put(m_Torso[i], m_Spine[i].At, m_SpineTurn[i], new Vector3(wide, 1f, wide) * (i is 2 or 3 ? breath : 1f));
            var head = Own ? 0.001f : 1f;
            var headAt = m_Spine[5].At;
            Vector3 OnHead(int joint) => headAt + m_HeadTurn * ((m_Rest[joint] - m_Rest[m_Torso[5]]) * head);
            Put(m_Torso[5], headAt, m_HeadTurn, Vector3.one * head);
            Put(m_Torso[6], OnHead(m_Torso[6]), m_HeadTurn, Vector3.one * head);
            Put(m_Jaw, OnHead(m_Jaw), m_HeadTurn * Quaternion.Euler(Mathf.Clamp(Face[HunterFace.Part.Jaw], -0.05f, 1.25f) * (m_Heavy ? 40f : 34f), 0f, 0f), Vector3.one * head);
            var bulge = Mathf.Clamp(Face[HunterFace.Part.Bulge], 0.8f, 1.9f);
            for (var side = 0; side < 2; side++)
            {
                var out_ = m_HeadTurn * new Vector3(side == 0 ? -0.10f : 0.10f, 0.10f, 1f) * ((bulge - 1f) * 0.034f * m_Size * head);
                var look = Face.Eye(side);
                var eye = OnHead(m_Eyes[side]) + out_;
                Put(m_Eyes[side], eye, m_HeadTurn * Quaternion.Euler(-look.y, look.x, 0f), Vector3.one * (bulge * head));
                float up = Mathf.Lerp(-8f, 58f, Mathf.InverseLerp(0f, 1f, Face[HunterFace.Part.LidUp])) - Mathf.Max(0f, -Face[HunterFace.Part.LidUp]) * 42f;
                Put(m_Lids[side * 2], eye, m_HeadTurn * Quaternion.Euler(up - look.y * 0.3f, 0f, (side == 0 ? 1f : -1f) * (Face[HunterFace.Part.BrowDown] * 16f - Face[HunterFace.Part.BrowUp] * 6f)), Vector3.one * (bulge * head));
                Put(m_Lids[side * 2 + 1], eye, m_HeadTurn * Quaternion.Euler(Mathf.Lerp(52f, -30f, Face[HunterFace.Part.LidLow]), 0f, 0f), Vector3.one * (bulge * head));
                PoseArm(ref m_Arms[side], side);
            }
            for (var level = 0; level < m_Levels.Length; level++)
            {
                if (level < 2 && m_Levels[level].enabled)
                    for (var i = 0; i < 6; i++)
                        m_Levels[level].SetBlendShapeWeight(i, Mathf.Clamp(Face[(HunterFace.Part)((int)HunterFace.Part.Smile + i)], -0.3f, 1.6f) * 100f);
            }
            m_Block.SetVector(s_Lag, m_Lag.At);
            m_Block.SetFloat(s_Pupil, Face[HunterFace.Part.Pupil]);
            m_Block.SetFloat(s_Own, Own ? 1f : 0f);
            foreach (var level in m_Levels)
            {
                if (!level.enabled)
                    continue;
                level.SetPropertyBlock(m_Block);
                level.localBounds = new Bounds(Chest, Vector3.one * (3.2f * m_Size));
            }
        }

        // Its own colours: each player's choice.
        public void Dye(Color fur, Color tips)
        {
            foreach (var level in m_Levels)
            {
                var coat = level.sharedMaterials;
                for (var i = 0; i < coat.Length; i++)
                {
                    coat[i] = new Material(coat[i]);
                    coat[i].SetColor("_Fur", fur);
                    coat[i].SetColor("_Tips", tips);
                }
                level.sharedMaterials = coat;
            }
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
            // Fingers, each from the palm outward.
            for (var finger = 0; finger < m_FingerCount; finger++)
            {
                var first = arm.Finger + finger * 4;
                var middle = (m_FingerCount - 1) * 0.5f;
                var turn = arm.Turn * Quaternion.Euler(0f, (side == 0 ? -1f : 1f) * (finger - middle) / Mathf.Max(middle, 0.5f) * arm.Splay.At * 12f, 0f);
                Finger(first, 4, wrist + arm.Turn * (m_Rest[first] - m_Rest[arm.Hand]), turn, arm.Curl[finger == 0 ? 0 : Mathf.Min(finger, 3)].At, 58f);
            }
            Finger(arm.Thumb, 3, wrist + arm.Turn * (m_Rest[arm.Thumb] - m_Rest[arm.Hand]), arm.Turn * Quaternion.Euler(0f, (side == 0 ? 1f : -1f) * arm.Splay.At * 10f, 0f), arm.Curl[4].At, 46f);
        }

        void Finger(int first, int count, Vector3 at, Quaternion turn, float curl, float most)
        {
            for (var i = 0; i < count; i++)
            {
                if (i < count - 1)
                {
                    var way = m_Rest[first + i + 1] - m_Rest[first + i];
                    way.y = 0f;
                    turn *= Quaternion.AngleAxis(curl * most * (i == 0 ? 0.75f : 1f), Vector3.Cross(Vector3.up, way).normalized);
                }
                Put(first + i, at, turn, Vector3.one);
                if (i < count - 1)
                    at += turn * (m_Rest[first + i + 1] - m_Rest[first + i]);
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
