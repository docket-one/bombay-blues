using System;
using UnityEngine;

namespace BombayBlues.Experiences
{
    // The bodies a round is made from: they stand hidden, and every player gets a copy.
    public sealed class HunterCast : MonoBehaviour
    {
        // The four of Night Shift come after the seven that players can be.
        public static readonly string[] Monsters = { "Grinner", "Tinker", "Crusher", "Hook", "Climber", "Whisper", "Bellows" }, Night = { "Bhalu", "Usher", "Chhota", "Screamer" };

        public static readonly (string name, Color fur, Color tips)[] Furs =
        {
            ("Amber", new(0.80f, 0.45f, 0.02f), new(1f, 0.74f, 0.22f)), ("Blue", new(0.04f, 0.22f, 0.80f), new(0.20f, 0.55f, 1f)), ("Lime", new(0.20f, 0.55f, 0.03f), new(0.55f, 0.95f, 0.18f)), ("Pink", new(0.72f, 0.12f, 0.36f), new(1f, 0.42f, 0.66f)),
            ("Teal", new(0.02f, 0.42f, 0.40f), new(0.18f, 0.85f, 0.78f)), ("Plum", new(0.26f, 0.06f, 0.48f), new(0.58f, 0.30f, 0.92f)), ("Red", new(0.62f, 0.03f, 0.03f), new(1f, 0.26f, 0.18f)), ("Snow", new(0.62f, 0.62f, 0.60f), new(0.96f, 0.96f, 0.94f)),
            ("Sand", new(0.50f, 0.36f, 0.20f), new(0.86f, 0.70f, 0.46f)), ("Mint", new(0.24f, 0.62f, 0.42f), new(0.66f, 0.98f, 0.76f)), ("Rust", new(0.36f, 0.11f, 0.03f), new(0.72f, 0.30f, 0.12f)), ("Coal", new(0.09f, 0.09f, 0.11f), new(0.30f, 0.32f, 0.38f)), ("Rose", new(0.78f, 0.42f, 0.42f), new(1f, 0.74f, 0.72f)),
        };

        [SerializeField] HunterBody m_Monkey;
        [SerializeField] HunterBody[] m_Monsters;
        [SerializeField] GameObject m_Ears;

        public HunterBody Monkey(int fur, Transform parent)
        {
            var body = Instantiate(m_Monkey, parent);
            body.name = "Monkey";
            body.gameObject.SetActive(true);
            body.Ready();
            Plain(body, fur);
            return body;
        }

        public static void Plain(HunterBody body, int fur)
        {
            var (_, dark, light) = Furs[fur % Furs.Length];
            body.Dye(dark, light);
            body.Paint(new Color(0.94f, 0.94f, 0.9f), 0f);
        }

        // A caught one, back for the other side.
        public static void Sooty(HunterBody body)
        {
            body.Dye(new Color(0.012f, 0.010f, 0.010f), new Color(0.11f, 0.06f, 0.05f));
            body.Paint(new Color(1f, 0.30f, 0.05f), 2.2f);
        }

        public HunterBody Monster(string kind, Transform parent)
        {
            var body = Instantiate(m_Monsters[Mathf.Max(0, Array.IndexOf(Monsters, kind))], parent);
            body.name = kind;
            body.gameObject.SetActive(true);
            body.Ready();
            // Each its own face, colours and build, and something on its head (HunterBodies.Equip). Arms stay as long as
            // they were: whatever they do to somebody was made for that.
            switch (kind)
            {
                case "Tinker":
                    body.Shape(1f, 0.97f, 0.90f);
                    body.Dye(new Color(0.060f, 0.055f, 0.050f), new Color(0.26f, 0.23f, 0.20f), 0.030f);
                    body.Paint(new Color(0.45f, 1f, 0.30f), 1.7f, new Color(0.20f, 0.20f, 0.19f));
                    body.Face.Born((HunterFace.Part.Sneer, 0.55f), (HunterFace.Part.Skew, 0.45f), (HunterFace.Part.Squeeze, 0.35f));
                    break;
                case "Crusher":
                    body.Shape(1f, 0.94f, 1.22f);
                    body.Dye(new Color(0.11f, 0.055f, 0.030f), new Color(0.34f, 0.19f, 0.11f));
                    body.Paint(new Color(1f, 0.08f, 0.03f), 2.0f, new Color(0.34f, 0.19f, 0.14f));
                    body.Face.Born((HunterFace.Part.BrowDown, 0.8f), (HunterFace.Part.Frown, 0.6f), (HunterFace.Part.Wide, 0.45f));
                    break;
                case "Hook":
                    body.Shape(1f, 1f, 1.04f);
                    body.Dye(new Color(0.012f, 0.055f, 0.060f), new Color(0.08f, 0.26f, 0.25f));
                    body.Paint(new Color(0.20f, 0.85f, 1f), 1.6f, new Color(0.36f, 0.44f, 0.38f));
                    body.Face.Born((HunterFace.Part.Skew, -0.75f), (HunterFace.Part.Frown, 0.35f), (HunterFace.Part.Worry, 0.45f));
                    break;
                case "Climber":
                    body.Shape(1f, 0.92f, 0.82f);
                    body.Dye(new Color(0.20f, 0.085f, 0.012f), new Color(0.55f, 0.29f, 0.07f), 0.034f);
                    body.Paint(new Color(1f, 0.82f, 0.15f), 1.8f, new Color(0.24f, 0.13f, 0.08f));
                    body.Face.Born((HunterFace.Part.BrowUp, 0.8f), (HunterFace.Part.Round, 0.4f), (HunterFace.Part.Squeeze, 0.3f));
                    break;
                case "Whisper":
                    body.Shape(1f, 1.06f, 0.80f);
                    body.Dye(new Color(0.10f, 0.11f, 0.13f), new Color(0.30f, 0.32f, 0.36f), 0.012f);
                    body.Paint(new Color(0.85f, 0.92f, 1f), 0.8f, new Color(0.60f, 0.62f, 0.62f));
                    body.Face.Born((HunterFace.Part.Worry, 0.9f), (HunterFace.Part.Round, 0.65f), (HunterFace.Part.Smile, -0.5f));
                    break;
                case "Bellows":
                    body.Shape(1f, 1.10f, 1.12f);
                    body.Dye(new Color(0.075f, 0.010f, 0.050f), new Color(0.32f, 0.06f, 0.20f));
                    body.Paint(new Color(1f, 0.55f, 0.75f), 1.8f, new Color(0.46f, 0.20f, 0.20f));
                    body.Face.Born((HunterFace.Part.Puff, 0.95f), (HunterFace.Part.Wide, 0.5f), (HunterFace.Part.BrowUp, 0.35f));
                    break;
                case "Screamer":
                    body.Shape(1.5f, 1.25f, 0.72f);
                    body.Dye(new Color(0.42f, 0.40f, 0.38f), new Color(0.75f, 0.72f, 0.68f));
                    body.Paint(new Color(0.9f, 0.9f, 0.85f), 1.4f, new Color(0.80f, 0.76f, 0.70f));
                    break;
                case "Bhalu":
                    body.Shape(1f, 1.12f, 1.38f);
                    body.Grow(1.38f);
                    body.Dye(new Color(0.16f, 0.070f, 0.022f), new Color(0.42f, 0.22f, 0.09f));
                    body.Paint(new Color(0.12f, 0.05f, 0.02f), 0.1f, new Color(0.62f, 0.42f, 0.22f));
                    var ears = Instantiate(m_Ears, body.Joint("Head"), false);
                    ears.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                    ears.SetActive(true);
                    break;
                case "Chhota":
                    body.Shape(1f, 1.35f, 1f);
                    body.Grow(0.4f);
                    break;
                case "Usher":
                    body.Dye(new Color(0.50f, 0.50f, 0.47f), new Color(0.78f, 0.78f, 0.74f), 0f);
                    body.Paint(new Color(0.74f, 0.74f, 0.70f), 0f, new Color(0.72f, 0.72f, 0.68f));
                    break;
            }
            return body;
        }
    }
}
