using UnityEngine;

namespace BombayBlues.Input
{
    // The ghost hand of the hand lessons (design.md 8, step 9): XR Hands' hand model drawn like your own
    // hand (BombayBlues/Hand) but fainter, posed from a few numbers so a lesson can loop a gesture beside
    // your own hand: how far each finger curls, where the thumb tip goes, and where the hand is and how it
    // is turned. It works from the bones' rest positions, not their axes, so it doesn't depend on how the
    // model's bones are oriented.
    public class BBGhostHand : MonoBehaviour
    {
        // A hand shape. Curls run from 0 (straight) to 1 (a fist). The thumb tip moves from its rest
        // toward the index fingertip (Pinch) and toward the middle finger's middle joint (Tuck).
        public struct Shape
        {
            public float Index, Middle, Ring, Little, Pinch, Tuck;

            public static Shape Open => default;
            public static Shape Relaxed => new() { Index = 0.12f, Middle = 0.16f, Ring = 0.2f, Little = 0.24f };
            public static Shape Pinched => new() { Index = 0.38f, Middle = 0.2f, Ring = 0.24f, Little = 0.28f, Pinch = 1f };
            public static Shape Grip => new() { Index = 0.15f, Middle = 1f, Ring = 1f, Little = 1f, Tuck = 0.45f };
            public static Shape Fist => new() { Index = 1f, Middle = 1f, Ring = 1f, Little = 1f, Tuck = 1f };
            public static Shape ThumbUp => new() { Index = 1f, Middle = 1f, Ring = 1f, Little = 1f };

            public static Shape Lerp(Shape a, Shape b, float t) => new()
            {
                Index = Mathf.Lerp(a.Index, b.Index, t),
                Middle = Mathf.Lerp(a.Middle, b.Middle, t),
                Ring = Mathf.Lerp(a.Ring, b.Ring, t),
                Little = Mathf.Lerp(a.Little, b.Little, t),
                Pinch = Mathf.Lerp(a.Pinch, b.Pinch, t),
                Tuck = Mathf.Lerp(a.Tuck, b.Tuck, t),
            };
        }

        // Each finger joint's full curl, in degrees: knuckle, middle joint, last joint.
        static readonly float[] k_Curl = { 72f, 95f, 68f };
        static readonly string[] k_Fingers = { "Index", "Middle", "Ring", "Little" };
        static readonly string[] k_Joints = { "Proximal", "Intermediate", "Distal" };
        const int k_ThumbIterations = 10;

        static readonly int k_WristPos = Shader.PropertyToID("_WristPos");
        static readonly int k_WristDir = Shader.PropertyToID("_WristDir");
        static readonly int k_Pinch = Shader.PropertyToID("_Pinch");
        static readonly int k_Alpha = Shader.PropertyToID("_Alpha");

        [SerializeField] Renderer m_Renderer;
        [Tooltip("How visible the ghost is, against 1 for your own hand.")]
        [SerializeField, Range(0f, 1f)] float m_Alpha = 0.6f;

        Transform m_Wrist;
        Transform m_MiddleKnuckle;
        readonly Transform[,] m_FingerBones = new Transform[4, 3];
        readonly Quaternion[,] m_FingerRest = new Quaternion[4, 3];
        readonly Vector3[,] m_FingerAxes = new Vector3[4, 3];
        Transform[] m_ThumbBones;
        Quaternion[] m_ThumbRest;
        Transform m_ThumbTip;
        Transform m_IndexTip;
        Transform m_MiddleMiddle;
        // In this object's space, at rest: the palm centre, and the hand's frame (forward along the fingers,
        // up out of the back of the hand).
        Vector3 m_PalmLocal;
        Quaternion m_FrameLocal;
        Vector3 m_PalmwardLocal;
        MaterialPropertyBlock m_Block;
        bool m_Ready;
        float m_Shown;
        float m_PinchShown;

        // Shown or hidden; it fades over 150 ms like your own hand.
        public bool Shown { get; set; } = true;

        void Awake() => Prepare();

        void Prepare()
        {
            if (m_Ready)
                return;
            var bones = GetComponentsInChildren<Transform>(true);
            Transform Find(string suffix)
            {
                foreach (var bone in bones)
                    if (bone.name.EndsWith("_" + suffix))
                        return bone;
                throw new System.InvalidOperationException($"The ghost hand has no *_{suffix} bone");
            }
            m_Wrist = Find("Wrist");
            m_MiddleKnuckle = Find("MiddleProximal");
            var right = m_Wrist.name.StartsWith("R_");
            Vector3 Local(Transform bone) => transform.InverseTransformPoint(bone.position);
            var wrist = Local(m_Wrist);
            var index = Local(Find("IndexProximal"));
            var little = Local(Find("LittleProximal"));
            var middle = Local(m_MiddleKnuckle);
            // Fingers along +Z with the palm down: a right hand's index is on the left, so index x little
            // points up out of the back of the hand; a left hand's is mirrored.
            var back = Vector3.Cross(index - wrist, little - wrist).normalized * (right ? 1f : -1f);
            var along = (middle - wrist).normalized;
            m_FrameLocal = Quaternion.LookRotation(along, back);
            m_PalmwardLocal = -back;
            m_PalmLocal = (wrist + index + little + middle + Local(Find("RingProximal"))) / 5f;

            var palmward = transform.TransformDirection(m_PalmwardLocal);
            for (var f = 0; f < k_Fingers.Length; f++)
            {
                var tip = Find(k_Fingers[f] + "Tip");
                for (var j = 0; j < k_Joints.Length; j++)
                {
                    var bone = Find(k_Fingers[f] + k_Joints[j]);
                    m_FingerBones[f, j] = bone;
                    m_FingerRest[f, j] = bone.localRotation;
                    var next = j + 1 < k_Joints.Length ? Find(k_Fingers[f] + k_Joints[j + 1]) : tip;
                    var axisWorld = Vector3.Cross(next.position - bone.position, palmward).normalized;
                    var axis = Quaternion.Inverse(bone.rotation) * axisWorld;
                    // Whichever way turns the tip toward the palm.
                    var before = tip.position;
                    bone.localRotation = m_FingerRest[f, j] * Quaternion.AngleAxis(20f, axis);
                    var moved = tip.position - before;
                    bone.localRotation = m_FingerRest[f, j];
                    m_FingerAxes[f, j] = Vector3.Dot(moved, palmward) >= 0f ? axis : -axis;
                }
            }
            m_ThumbBones = new[] { Find("ThumbMetacarpal"), Find("ThumbProximal"), Find("ThumbDistal") };
            m_ThumbRest = new Quaternion[m_ThumbBones.Length];
            for (var i = 0; i < m_ThumbBones.Length; i++)
                m_ThumbRest[i] = m_ThumbBones[i].localRotation;
            m_ThumbTip = Find("ThumbTip");
            m_IndexTip = Find("IndexTip");
            m_MiddleMiddle = Find("MiddleIntermediate");
            m_Block = new MaterialPropertyBlock();
            m_Ready = true;
        }

        // Places the palm centre at position, turned so the fingers point along rotation's forward and
        // the back of the hand faces its up.
        public void Place(Vector3 position, Quaternion rotation)
        {
            Prepare();
            var root = rotation * Quaternion.Inverse(m_FrameLocal);
            transform.SetPositionAndRotation(position - root * Vector3.Scale(m_PalmLocal, transform.lossyScale), root);
        }

        public void Pose(Shape shape)
        {
            Prepare();
            m_PinchShown = shape.Pinch;
            var curls = new[] { shape.Index, shape.Middle, shape.Ring, shape.Little };
            for (var f = 0; f < curls.Length; f++)
            {
                for (var j = 0; j < k_Joints.Length; j++)
                    m_FingerBones[f, j].localRotation = m_FingerRest[f, j] * Quaternion.AngleAxis(k_Curl[j] * curls[f], m_FingerAxes[f, j]);
            }

            for (var i = 0; i < m_ThumbBones.Length; i++)
                m_ThumbBones[i].localRotation = m_ThumbRest[i];
            if (shape.Pinch <= 0f && shape.Tuck <= 0f)
                return;
            var palmward = transform.TransformDirection(m_PalmwardLocal);
            var rest = m_ThumbTip.position;
            var tuck = m_MiddleMiddle.position + palmward * 0.012f;
            var target = rest + (m_IndexTip.position - rest) * shape.Pinch + (tuck - rest) * shape.Tuck;
            // Cyclic coordinate descent: each joint, tip first, turns the thumb tip toward the target.
            for (var n = 0; n < k_ThumbIterations; n++)
            {
                for (var i = m_ThumbBones.Length - 1; i >= 0; i--)
                {
                    var bone = m_ThumbBones[i];
                    var turn = Quaternion.FromToRotation(m_ThumbTip.position - bone.position, target - bone.position);
                    bone.rotation = turn * bone.rotation;
                }
            }
        }

        void LateUpdate()
        {
            if (m_Renderer == null)
                return;
            m_Shown = Mathf.MoveTowards(m_Shown, Shown ? 1f : 0f, Time.unscaledDeltaTime / 0.15f);
            m_Renderer.enabled = m_Shown > 0f;
            if (!m_Renderer.enabled)
                return;
            m_Renderer.GetPropertyBlock(m_Block);
            m_Block.SetVector(k_WristPos, m_Wrist.position);
            m_Block.SetVector(k_WristDir, m_MiddleKnuckle.position - m_Wrist.position);
            m_Block.SetFloat(k_Pinch, m_PinchShown);
            m_Block.SetFloat(k_Alpha, m_Shown * m_Alpha);
            m_Renderer.SetPropertyBlock(m_Block);
        }
    }
}
