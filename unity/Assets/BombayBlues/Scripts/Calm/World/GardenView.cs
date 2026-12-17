using System.Collections.Generic;
using BombayBlues.UI;
using UnityEngine;

namespace BombayBlues.Calm
{
    /// <summary>
    /// The garden in a Calm pack's scene: an ordered list of pieces the pack author placed. Stage n
    /// shows the first n. A new step grows in from nothing to its size (design.md 1.3: things grow
    /// from where they come from), or simply appears with Reduce motion.
    /// </summary>
    public class GardenView : MonoBehaviour
    {
        public const float GrowSeconds = 1.2f;

        [Tooltip("Garden pieces in the order they appear, one per step. The pack's CalmPackData.gardenStages should match.")]
        [SerializeField] List<Transform> m_Steps = new List<Transform>();

        readonly Dictionary<Transform, Vector3> sizes = new Dictionary<Transform, Vector3>();
        Transform growing;
        float growT;

        public int StepCount => m_Steps.Count;
        public IReadOnlyList<Transform> Steps => m_Steps;
        public bool ReduceMotion { get; set; }

        /// <summary>For scene builders: sets the pieces in order.</summary>
        public void SetSteps(IEnumerable<Transform> steps)
        {
            m_Steps = new List<Transform>(steps);
            sizes.Clear();
        }

        Vector3 SizeOf(Transform t)
        {
            if (!sizes.TryGetValue(t, out var s)) sizes[t] = s = t.localScale;
            return s;
        }

        /// <summary>Shows the first <paramref name="stage"/> pieces at once.</summary>
        public void Show(int stage)
        {
            FinishGrowing();
            for (int i = 0; i < m_Steps.Count; i++)
            {
                var t = m_Steps[i];
                if (t == null) continue;
                SizeOf(t);
                t.gameObject.SetActive(i < stage);
            }
        }

        /// <summary>Grows the piece for <paramref name="stage"/> (1-based) in; everything before it is shown.</summary>
        public void Grow(int stage)
        {
            Show(stage - 1);
            int i = stage - 1;
            if (i < 0 || i >= m_Steps.Count || m_Steps[i] == null) return;
            var t = m_Steps[i];
            var size = SizeOf(t);
            t.gameObject.SetActive(true);
            if (ReduceMotion) { t.localScale = size; return; }
            growing = t;
            growT = 0f;
            t.localScale = size * 0.001f;
        }

        public bool IsGrowing => growing != null;

        /// <summary>Moves the growth on (Update calls it with unscaled time; tests call it directly).</summary>
        public void Tick(float dt)
        {
            if (growing == null) return;
            growT += dt / GrowSeconds;
            growing.localScale = SizeOf(growing) * Mathf.Max(0.001f, Overshoot(Mathf.Clamp01(growT)));
            if (growT >= 1f) FinishGrowing();
        }

        void FinishGrowing()
        {
            if (growing == null) return;
            growing.localScale = SizeOf(growing);
            growing = null;
        }

        void Update() => Tick(Time.unscaledDeltaTime);

        /// <summary>Eases out with a small settle past the end (about 4%), like a spring coming to rest.</summary>
        public static float Overshoot(float t)
        {
            float e = BBEase.EaseOut(t);
            return e + Mathf.Sin(t * Mathf.PI) * 0.04f * t;
        }
    }
}
