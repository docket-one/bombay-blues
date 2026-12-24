using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace BombayBlues.Experiences
{
    // Turns an ordinary video into something that fills the Dome, while it plays: nothing is re-encoded and
    // the file is never changed. This works out how; the BombayBlues/Dome Screen shader draws it.
    public static class DomeVideo
    {
        // Fill: the whole film in front and its colours flowing out over the rest. Wrap: the film stretched
        // round the whole dome. Screen: a big flat screen in the dark. Half and Full: 180 and 360 degree films.
        public enum Layout { Fill, Wrap, Screen, Half, Full }
        public static readonly string[] Names = { "Fill", "Wrap", "Screen", "180", "360" };

        public readonly struct Fit
        {
            // Degrees: half the film's width and height on the dome, and how high its middle is.
            public readonly float HalfWide, HalfHigh, Up;
            // How far its colours reach past its edges: 0 not at all.
            public readonly float Spread;
            public Fit(float wide, float high, float up, float spread) => (HalfWide, HalfHigh, Up, Spread) = (wide, high, up, spread);
        }

        // From the file's name and shape. A 3D film's left picture is used for both eyes.
        public static (Layout layout, Rect part) Guess(string name, int width, int height)
        {
            var words = new HashSet<string>(Regex.Split((name ?? "").ToLowerInvariant(), "[^a-z0-9]+"));
            var beside = words.Contains("sbs") || words.Contains("lr") || words.Contains("3dh");
            var above = words.Contains("tb") || words.Contains("ou") || words.Contains("3dv");
            var part = beside ? new Rect(0f, 0f, 0.5f, 1f) : above ? new Rect(0f, 0.5f, 1f, 0.5f) : new Rect(0f, 0f, 1f, 1f);
            if (words.Contains("360") || words.Contains("vr360"))
                return (Layout.Full, part);
            if (words.Contains("180") || words.Contains("vr180"))
                // VR180 is two square halves side by side, whether or not the name says so.
                return (Layout.Half, !above && width >= height * 1.9f ? new Rect(0f, 0f, 0.5f, 1f) : part);
            // Only 360 films are exactly twice as wide as high and this big.
            return !beside && !above && width == height * 2 && width >= 3840 ? (Layout.Full, part) : (Layout.Fill, part);
        }

        public static Fit For(Layout layout, float aspect)
        {
            aspect = Mathf.Clamp(aspect, 0.3f, 4f);
            switch (layout)
            {
                case Layout.Wrap:
                    return new Fit(112f, 48f, 41f, 0.6f);
                case Layout.Screen:
                {
                    var high = Mathf.Min(17f, 32f / aspect);
                    return new Fit(high * aspect, high, 22f, 0f);
                }
                case Layout.Half:
                    return new Fit(90f, 90f, 0f, 0.35f);
                case Layout.Full:
                    return new Fit(180f, 90f, 0f, 0f);
                default:
                {
                    // As big as fits between the stage and overhead without turning your head much.
                    var high = Mathf.Min(37f, 62f / aspect);
                    return new Fit(high * aspect, high, high - 3f, 1f);
                }
            }
        }

        // Black bars. Feed it small pictures of the film now and then (rows from the bottom); it remembers the
        // brightest each spot has been, so a dark scene isn't mistaken for a bar.
        public sealed class Bars
        {
            readonly int m_Wide, m_High;
            readonly float[] m_Seen;
            public int Looks { get; private set; }
            public Bars(int wide, int high) => (m_Wide, m_High, m_Seen) = (wide, high, new float[wide * high]);

            public void Look(IReadOnlyList<Color32> picture)
            {
                Looks++;
                for (var i = 0; i < m_Seen.Length; i++)
                    m_Seen[i] = Mathf.Max(m_Seen[i], Mathf.Max(picture[i].r, Mathf.Max(picture[i].g, picture[i].b)) / 255f);
            }

            // The part of the frame with a picture in it. Bars come in equal pairs; anything else is the film.
            public Rect Picture()
            {
                var whole = new Rect(0f, 0f, 1f, 1f);
                bool Dark(int from, int step, int count)
                {
                    for (var i = 0; i < count; i++)
                        if (m_Seen[from + i * step] > 0.075f)
                            return false;
                    return true;
                }
                int Depth(Func<int, bool> dark, int most)
                {
                    var n = 0;
                    while (n < most && dark(n))
                        n++;
                    return n;
                }
                int low = Depth(y => Dark(y * m_Wide, 1, m_Wide), m_High / 2), high = Depth(y => Dark((m_High - 1 - y) * m_Wide, 1, m_Wide), m_High / 2);
                int left = Depth(x => Dark(x, m_Wide, m_High), m_Wide / 2), right = Depth(x => Dark(m_Wide - 1 - x, m_Wide, m_High), m_Wide / 2);
                // Nothing but black so far.
                if (low >= m_High / 2 || left >= m_Wide / 2)
                    return whole;
                float y = Mathf.Abs(low - high) <= 1 ? Mathf.Max(low, high) / (float)m_High : 0f, x = Mathf.Abs(left - right) <= 1 ? Mathf.Max(left, right) / (float)m_Wide : 0f;
                return new Rect(x, y, 1f - 2f * x, 1f - 2f * y);
            }
        }
    }
}
