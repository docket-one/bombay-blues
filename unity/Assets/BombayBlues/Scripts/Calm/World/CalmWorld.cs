using System;
using System.Collections.Generic;
using BombayBlues.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BombayBlues.Calm
{
    /// <summary>
    /// What you see and hear in a Calm world (docs/marketplace/calm.md): the title card, the start
    /// panel, the breathing light with its caption and tones, the End pill, and the end card with the
    /// garden growing. Lives in the pack's scene; CalmDemo calls Begin with the head and a way to make
    /// panels pointable. All timing goes through Tick, so tests drive it without a player loop.
    /// </summary>
    public class CalmWorld : MonoBehaviour
    {
        public enum Stage { Idle, Arriving, Choosing, Breathing, Finished }

        const float TitleDelay = 0.6f, TitleSeconds = 4f;
        const float TitleDistance = 2.2f, TitlePitch = 10f;
        const float PanelDistance = 1.4f, PanelPitch = -18f;
        const float CardDistance = 1.4f, CardPitch = -12f;
        const float PillDistance = 1.3f, PillPitch = -32f;
        const float OrbPitch = -4f;
        static readonly Vector2 PanelSize = new Vector2(700f, 400f);
        static readonly Vector2 CardSize = new Vector2(640f, 250f);
        const float RowLabelWidth = 130f, SegmentWidth = 128f, Pad = 32f;

        [SerializeField] CalmPackData m_Data;
        [SerializeField] GardenView m_Garden;
        [SerializeField] string m_Title = "Calm";
        [SerializeField] string m_Tagline = "";

        public CalmVisit Visit { get; private set; }
        public Stage Current { get; private set; }
        public CalmPrefs Prefs { get; private set; }
        /// <summary>Breathe in brightness only, at one size (the shell sets this from its Reduce motion setting).</summary>
        public bool ReduceMotion { get; set; }
        public float OrbDiameter { get; private set; }
        public string Caption => caption != null ? caption.text : null;
        public string ResultHeadline { get; private set; }
        public string ResultLine { get; private set; }
        public RectTransform Panel => panel;
        public RectTransform EndCard => endCard;
        public RectTransform Pill => pill;
        public int PatternIndex => patternIndex;
        public int MinutesIndex => minutesIndex;
        /// <summary>The user chose Done: the shell may take them home, or leave them in the place.</summary>
        public event Action Done;

        string saveDirectory;
        Func<DateTime> localNow = () => DateTime.Now;
        Action<Canvas> makePointable;
        Vector3 center;
        float yaw, clock, breathed;
        int patternIndex, minutesIndex;
        RectTransform title, panel, orb, endCard, pill;
        Image core, halo;
        TMP_Text caption, timeLeft, gardenLine, cardHeadline, cardLine;
        BBButton[] patternButtons, minuteButtons, toneButtons;
        BBButton pillButton;
        AudioSource voice;
        AudioClip inhale, exhale;
        float dpPerMeter;

        /// <summary>For scene builders and tests.</summary>
        public void Configure(CalmPackData data, GardenView garden, string titleText, string tagline)
        {
            m_Data = data; m_Garden = garden; m_Title = titleText; m_Tagline = tagline;
        }

        /// <summary>Starts the visit: the title card, then the start panel. Panels face the way the head looks now.</summary>
        public void Begin(Transform head, string saveDir, Action<Canvas> pointable = null, Func<DateTime> clockNow = null)
        {
            if (m_Data == null) throw new InvalidOperationException("CalmWorld needs its CalmPackData");
            saveDirectory = saveDir;
            makePointable = pointable;
            if (clockNow != null) localNow = clockNow;
            Visit = new CalmVisit(m_Data, saveDirectory, localNow);
            Visit.PhaseStarted += OnPhase;
            Visit.SessionFinished += OnFinished;
            Prefs = CalmPrefs.Load(saveDirectory);
            patternIndex = Mathf.Max(0, IndexOfPattern(Prefs.pattern));
            minutesIndex = Mathf.Max(0, m_Data.minutes.IndexOf(Prefs.minutes));
            if (m_Data.minutes.IndexOf(Prefs.minutes) < 0) minutesIndex = Mathf.Min(1, m_Data.minutes.Count - 1);

            center = head != null ? head.position : Vector3.zero;
            yaw = head != null ? head.eulerAngles.y : 0f;
            BuildTitle();
            BuildPanel();
            BuildOrb();
            BuildPill();
            BuildEndCard();
            BuildVoice();
            if (m_Garden != null) { m_Garden.ReduceMotion = ReduceMotion; m_Garden.Show(Mathf.Min(Visit.Garden.stage, m_Data.gardenStages)); }

            clock = 0f;
            Current = Stage.Arriving;
            Debug.Log("[Calm] " + m_Title + ": garden step " + Visit.Garden.stage + " of " + m_Data.gardenStages);
        }

        /// <summary>The user leaves the scene: a session in progress still counts (leaving is never punished).</summary>
        public void Leave()
        {
            bool wasBreathing = Current == Stage.Breathing;
            Current = Stage.Idle; // first, so the end card doesn't open as the scene closes
            if (wasBreathing) { breathed = Visit.Session?.Elapsed ?? breathed; Visit.Stop(); }
        }

        // ---------- Actions (the panels' buttons; tests call them too) ----------

        public void ChoosePattern(int i) { patternIndex = Mathf.Clamp(i, 0, m_Data.Patterns.Count - 1); Select(patternButtons, patternIndex); }
        public void ChooseMinutes(int i) { minutesIndex = Mathf.Clamp(i, 0, m_Data.minutes.Count - 1); Select(minuteButtons, minutesIndex); }
        public void SetTones(bool on) { Prefs.tones = on; Select(toneButtons, on ? 0 : 1); }

        /// <summary>Skips the title card (a tap while it shows).</summary>
        public void SkipTitle() { if (Current == Stage.Arriving) ShowPanel(); }

        public void BeginSession()
        {
            if (Current != Stage.Choosing && Current != Stage.Finished) return;
            var pattern = m_Data.Patterns[patternIndex];
            Prefs.pattern = pattern.id;
            Prefs.minutes = m_Data.minutes[minutesIndex];
            Prefs.Save(saveDirectory);
            Fade.Hide(panel.gameObject);
            Fade.Hide(endCard.gameObject);
            breathed = 0f;
            Current = Stage.Breathing;
            SetPill(CalmText.End, EndSession);
            Fade.Show(orb.gameObject);
            Fade.Show(pill.gameObject);
            Visit.Start(pattern, Prefs.minutes);
            UpdateOrb();
        }

        /// <summary>The End pill: finish now. Time breathed still counts.</summary>
        public void EndSession()
        {
            if (Current != Stage.Breathing) return;
            breathed = Visit.Session?.Elapsed ?? breathed;
            Visit.Stop();
        }

        public void Again() => BeginSession();

        public void Finish()
        {
            if (Current != Stage.Finished) return;
            Fade.Hide(endCard.gameObject);
            SetPill(CalmText.Again, ShowPanel);
            Fade.Show(pill.gameObject);
            Done?.Invoke();
        }

        // ---------- Time ----------

        bool background;
        public void OnApplicationPause(bool paused)
        {
            background = paused;
            if (voice == null) return;
            if (paused) voice.Pause(); else voice.UnPause();
        }

        void Update()
        {
            if (Current == Stage.Idle) return;
            ReduceMotion = BBFade.ReduceMotion;
            Tick(Time.unscaledDeltaTime);
        }

        public void Tick(float dt)
        {
            if (background) return;
            clock += dt;
            switch (Current)
            {
                case Stage.Arriving:
                    if (clock >= TitleDelay && !title.gameObject.activeSelf) Fade.Show(title.gameObject);
                    if (clock >= TitleDelay + TitleSeconds) ShowPanel();
                    break;
                case Stage.Breathing:
                    Visit.Tick(dt);
                    if (Current == Stage.Breathing) { breathed = Visit.Session.Elapsed; UpdateOrb(); }
                    break;
            }
        }

        void ShowPanel()
        {
            Fade.Hide(title.gameObject);
            Fade.Hide(endCard.gameObject);
            Fade.Hide(pill.gameObject);
            gardenLine.text = CalmText.GardenLine(Visit.Garden, m_Data.gardenStages, localNow());
            Fade.Show(panel.gameObject);
            Current = Stage.Choosing;
        }

        void OnPhase(BreathPhase phase)
        {
            if (!Prefs.tones || voice == null) return;
            if (phase == BreathPhase.Inhale) voice.PlayOneShot(inhale);
            else if (phase == BreathPhase.Exhale) voice.PlayOneShot(exhale);
        }

        void OnFinished(bool grew)
        {
            if (Visit.Session != null && Visit.Session.Finished) breathed = Visit.Session.Elapsed; // ran to the end
            ResultHeadline = CalmText.Breathed(breathed);
            ResultLine = CalmText.GardenResult(grew, breathed, Visit.Garden, m_Data.gardenStages);
            Debug.Log("[Calm] session " + Mathf.RoundToInt(breathed) + " s, grew " + grew);
            if (Current == Stage.Idle) return; // left the scene: saved, nothing to show
            Current = Stage.Finished;
            cardHeadline.text = ResultHeadline;
            cardLine.text = ResultLine;
            Fade.Hide(orb.gameObject);
            Fade.Hide(pill.gameObject);
            Fade.Show(endCard.gameObject);
            if (grew)
            {
                if (m_Garden != null && Visit.Garden.stage <= m_Garden.StepCount) m_Garden.Grow(Visit.Garden.stage);
                BBSound.Play(BBSound.Event.Success);
            }
        }

        void UpdateOrb()
        {
            var session = Visit.Session;
            if (session == null) return;
            var s = session.State;
            OrbDiameter = OrbMotion.Diameter(s.Fullness, ReduceMotion);
            float coreDp = OrbDiameter * dpPerMeter;
            core.rectTransform.sizeDelta = new Vector2(coreDp, coreDp);
            halo.rectTransform.sizeDelta = new Vector2(coreDp, coreDp) * OrbMotion.HaloScale;
            var warm = Color.Lerp(BBTheme.Primary, new Color(1f, 0.93f, 0.8f), 0.45f * s.Fullness);
            warm.a = OrbMotion.Brightness(s.Fullness, ReduceMotion);
            core.color = warm;
            var glow = BBTheme.Primary;
            glow.a = OrbMotion.HaloAlpha(s.Fullness);
            halo.color = glow;
            caption.text = CalmText.Caption(s.Phase);
            float inCycle = session.Pattern.Cycle > 0 ? (session.Elapsed % session.Pattern.Cycle) / session.Pattern.Cycle : 0f;
            caption.alpha = OrbMotion.CaptionAlpha(s.Cycle, inCycle);
            timeLeft.text = CalmText.TimeLeft(session.PlannedSeconds - session.Elapsed);
        }

        // ---------- Building ----------

        RectTransform MakeCanvas(string name, Vector2 size, float distance, float pitch, Color? surface = null, float radius = BBTheme.k_ShapePanel, bool pointable = false)
        {
            var rect = BB.Canvas(name, transform, size, distance, surface, radius);
            var direction = Quaternion.Euler(-pitch, yaw, 0f) * Vector3.forward;
            rect.SetPositionAndRotation(center + direction * distance, Quaternion.LookRotation(direction, Vector3.up));
            if (pointable) makePointable?.Invoke(rect.GetComponent<Canvas>());
            rect.gameObject.SetActive(false);
            return rect;
        }

        void BuildTitle()
        {
            title = MakeCanvas("Title", new Vector2(560f, 130f), TitleDistance, TitlePitch, BBTheme.Surface);
            BB.Text("Title", title, m_Title, BBTheme.Type.LargeTitle, new Vector2(0f, 20f), new Vector2(560f, 60f));
            BB.Text("Tagline", title, m_Tagline, BBTheme.Type.Headline, new Vector2(0f, -36f), new Vector2(510f, 30f), BBTheme.AccentText);
        }

        void BuildPanel()
        {
            panel = MakeCanvas("Calm panel", PanelSize, PanelDistance, PanelPitch, BBTheme.Surface, pointable: true);
            float top = PanelSize.y / 2f - Pad;
            BB.Text("Heading", panel, m_Title, BBTheme.Type.Title2, new Vector2(0f, top - 18f), new Vector2(PanelSize.x - 2f * Pad, 36f));

            var names = new List<string>();
            foreach (var p in m_Data.Patterns) names.Add(p.name);
            var minutes = new List<string>();
            foreach (var m in m_Data.minutes) minutes.Add(CalmText.Minutes(m));

            float y = top - 36f - 24f - BB.k_ButtonHeight / 2f;
            patternButtons = Row("Rhythm", CalmText.Rhythm, names.ToArray(), y, ChoosePattern);
            y -= BB.k_ButtonHeight + 12f;
            minuteButtons = Row("Length", CalmText.Length, minutes.ToArray(), y, ChooseMinutes);
            y -= BB.k_ButtonHeight + 12f;
            toneButtons = Row("Tones", CalmText.Tones, new[] { CalmText.On, CalmText.Off }, y, i => SetTones(i == 0));
            Select(patternButtons, patternIndex);
            Select(minuteButtons, minutesIndex);
            Select(toneButtons, Prefs.tones ? 0 : 1);

            float bottom = -PanelSize.y / 2f + Pad + BB.k_ButtonHeight / 2f;
            gardenLine = BB.Text("Garden", panel, "", BBTheme.Type.Callout, new Vector2(-90f, bottom), new Vector2(PanelSize.x - 2f * Pad - 200f, 48f),
                BBTheme.OnSurfaceVariant, TextAlignmentOptions.Left);
            float w = BB.ButtonWidth(CalmText.Begin, null) + 24f;
            BB.Button("Begin", panel, CalmText.Begin, BBButton.Variant.Filled, new Vector2(PanelSize.x / 2f - Pad - w / 2f, bottom), BeginSession, width: w);
        }

        BBButton[] Row(string name, string label, string[] options, float y, Action<int> pick)
        {
            float left = -PanelSize.x / 2f + Pad;
            BB.Text(name + " label", panel, label, BBTheme.Type.Callout, new Vector2(left + RowLabelWidth / 2f, y), new Vector2(RowLabelWidth, 28f),
                BBTheme.OnSurfaceVariant, TextAlignmentOptions.Left);
            float rowWidth = options.Length * (SegmentWidth + 4f) - 4f;
            return BB.Segments(name, panel, options, new Vector2(left + RowLabelWidth + rowWidth / 2f, y), SegmentWidth, pick);
        }

        static void Select(BBButton[] buttons, int index)
        {
            if (buttons == null) return;
            for (int i = 0; i < buttons.Length; i++) buttons[i].Selected = i == index;
        }

        void BuildOrb()
        {
            dpPerMeter = 1f / BBTheme.DpToMeters(1f, OrbMotion.Distance);
            float haloDp = OrbMotion.MaxDiameter * OrbMotion.HaloScale * dpPerMeter;
            var size = new Vector2(haloDp + 40f, haloDp + 200f);
            orb = MakeCanvas("Breathing light", size, OrbMotion.Distance, OrbPitch);
            halo = Light("Halo", Glow.Halo);
            core = Light("Core", Glow.Core);
            float below = -OrbMotion.MaxDiameter * dpPerMeter / 2f - 70f;
            caption = BB.Text("Caption", orb, "", BBTheme.Type.Title1, new Vector2(0f, below), new Vector2(size.x, 56f));
            timeLeft = BB.Text("Time left", orb, "", BBTheme.Type.Caption, new Vector2(0f, below - 44f), new Vector2(size.x, 24f), BBTheme.OnSurfaceVariant);
            OrbDiameter = OrbMotion.Diameter(0f, ReduceMotion);
        }

        Image Light(string name, Sprite sprite)
        {
            var rect = BB.Group(name, orb, Vector2.zero, Vector2.one * 10f);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        void BuildPill()
        {
            pill = MakeCanvas("Calm pill", new Vector2(200f, 72f), PillDistance, PillPitch, BBTheme.SecondaryContainer, BBTheme.k_ShapeFull, pointable: true);
            pillButton = BB.Button("Pill", pill, CalmText.End, BBButton.Variant.Tonal, Vector2.zero, null, width: 168f);
        }

        void SetPill(string label, Action action)
        {
            pillButton.Text = label;
            pillButton.Button.onClick.RemoveAllListeners();
            pillButton.Button.onClick.AddListener(() => action());
        }

        void BuildEndCard()
        {
            endCard = MakeCanvas("Calm end", CardSize, CardDistance, CardPitch, BBTheme.Surface, pointable: true);
            float top = CardSize.y / 2f - Pad;
            cardHeadline = BB.Text("Headline", endCard, "", BBTheme.Type.Title2, new Vector2(0f, top - 20f), new Vector2(CardSize.x - 2f * Pad, 40f));
            cardLine = BB.Text("Line", endCard, "", BBTheme.Type.Body, new Vector2(0f, top - 72f), new Vector2(CardSize.x - 2f * Pad, 48f), BBTheme.OnSurfaceVariant);
            float y = -CardSize.y / 2f + Pad + BB.k_ButtonHeight / 2f;
            float wDone = BB.ButtonWidth(CalmText.Done, null) + 24f, wAgain = BB.ButtonWidth(CalmText.Again, null) + 24f;
            float right = CardSize.x / 2f - Pad;
            BB.Button("Done", endCard, CalmText.Done, BBButton.Variant.Filled, new Vector2(right - wDone / 2f, y), Finish, width: wDone);
            BB.Button("Again", endCard, CalmText.Again, BBButton.Variant.Tonal, new Vector2(right - wDone - BBTheme.k_TargetGap - wAgain / 2f, y), Again, width: wAgain);
        }

        void BuildVoice()
        {
            voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 0f; // about you, not a place in the world
            inhale = BreathTones.Inhale();
            exhale = BreathTones.Exhale();
        }

        int IndexOfPattern(string id)
        {
            var list = m_Data.Patterns;
            for (int i = 0; i < list.Count; i++) if (list[i].id == id) return i;
            return -1;
        }

        void OnDestroy()
        {
            if (Current == Stage.Breathing) Leave();
            if (Visit != null) { Visit.PhaseStarted -= OnPhase; Visit.SessionFinished -= OnFinished; }
            if (inhale != null) Discard(inhale);
            if (exhale != null) Discard(exhale);
        }

        static void Discard(UnityEngine.Object o)
        {
            if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }

        /// <summary>BBFade in play; a plain switch in the Editor, where BBFade isn't awake (tests and scene previews).</summary>
        static class Fade
        {
            public static void Show(GameObject g) { if (Application.isPlaying) BBFade.Show(g); else g.SetActive(true); }
            public static void Hide(GameObject g) { if (Application.isPlaying) BBFade.Hide(g); else g.SetActive(false); }
        }

        /// <summary>The light's two soft discs, made once from code (no art file).</summary>
        static class Glow
        {
            static Sprite core, halo;
            public static Sprite Core => core != null ? core : core = Make("Calm core", 128, r => r < 0.78f ? 1f : Mathf.SmoothStep(1f, 0f, (r - 0.78f) / 0.22f));
            public static Sprite Halo => halo != null ? halo : halo = Make("Calm halo", 128, r => Mathf.Exp(-r * r * 5f) * Mathf.SmoothStep(1f, 0f, r));

            static Sprite Make(string name, int size, Func<float, float> alpha)
            {
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp };
                var pixels = new Color32[size * size];
                float c = (size - 1) / 2f;
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float r = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                        pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(r >= 1f ? 0f : alpha(r)) * 255f));
                    }
                tex.SetPixels32(pixels);
                tex.Apply(false, true);
                return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            }
        }
    }
}
