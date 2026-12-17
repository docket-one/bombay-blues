using System.Collections.Generic;
using BombayBlues.UI;
using CardboardXR.Demos;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CardboardXR.ButtonBeat
{
    public sealed class ButtonBeatGame : Demo
    {
        readonly Transform[] pads = new Transform[3];
        readonly TMP_Text[] laneText = new TMP_Text[3];
        readonly Transform[] meters = new Transform[3];
        readonly Material[] padMats = new Material[3];
        readonly Color[] active = { BBTheme.GameTeal, BBTheme.Primary, BBTheme.GameCoral };
        readonly List<Material> ownedMaterials = new List<Material>();
        Transform stage;
        Transform head;
        TMP_Text status, details;
        AudioSource tap;
        AudioClip tone;
        RhythmRound round;
        double start;
        int toneCursor;
        bool quiet;
        int mode;
        string matchBestKey;
        string ModeName => mode == 0 ? "FLOW" : mode == 1 ? "PULSE" : "DAILY JAM";
        const uint Seed = 2026;
        int missLast;
        string last = "";
        float feedbackUntil;

        public override void OnDemoEnter(CoreServices core)
        {
            head = core.Head;
            stage = new GameObject("Stationary studio stage").transform;
            stage.SetParent(transform, false);
            stage.position = head.position;
            var f = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (f.sqrMagnitude > .01f) stage.rotation = Quaternion.LookRotation(f, Vector3.up);
            BuildRoom();
            tap = stage.gameObject.AddComponent<AudioSource>();
            tap.spatialBlend = 0; tap.volume = .16f;
            float[] wave = new float[2400];
            for (int i = 0; i < wave.Length; i++)
            {
                float t = i / 24000f;
                wave[i] = Mathf.Sin(t * 440f * Mathf.PI * 2f) * Mathf.Sin(Mathf.PI * i / wave.Length) * Mathf.Exp(-t * 24f);
            }
            tone = AudioClip.Create("Original studio metronome", wave.Length, 1, 24000, false);
            tone.SetData(wave, 0);
            Menu();
        }

        public override void OnDemoExit(CoreServices core)
        {
            if (tap != null) tap.Stop();
            if (tone != null) Destroy(tone);
            if (stage != null) Destroy(stage.gameObject);
            foreach (var material in ownedMaterials) Destroy(material);
            ownedMaterials.Clear();
            head = null;
            round = null;
        }

        void OnApplicationPause(bool paused)
        {
            if (!paused || head == null || round == null || round.Finished) return;
            tap.Stop();
            round = null;
            Menu();
        }

        void Update()
        {
            if (head == null) return;
            var p = Gamepad.current;
            var k = Keyboard.current;
            bool modePressed = (p?.dpad.up.wasPressedThisFrame ?? false) || (k?.tabKey.wasPressedThisFrame ?? false);
            bool mute = (p?.dpad.down.wasPressedThisFrame ?? false) || (k?.mKey.wasPressedThisFrame ?? false);
            bool abort = (p?.selectButton.wasPressedThisFrame ?? false) || (k?.escapeKey.wasPressedThisFrame ?? false);
            bool startPress = (p?.startButton.wasPressedThisFrame ?? false) || (k?.enterKey.wasPressedThisFrame ?? false);
            bool viewerTap = (Touchscreen.current?.primaryTouch.press.wasPressedThisFrame ?? false)
                || (Mouse.current?.leftButton.wasPressedThisFrame ?? false);
            int lane = (p?.buttonWest.wasPressedThisFrame ?? false) || (k?.aKey.wasPressedThisFrame ?? false) ? 0 :
                (p?.buttonSouth.wasPressedThisFrame ?? false) || (k?.sKey.wasPressedThisFrame ?? false) ? 1 :
                (p?.buttonEast.wasPressedThisFrame ?? false) || (k?.dKey.wasPressedThisFrame ?? false) ? 2 :
                viewerTap ? GazeLane() : -1;
            if (abort && round != null) { round = null; tap.Stop(); Menu(); return; }
            if (mute) { quiet = !quiet; if (quiet) tap.Stop(); }
            if (round == null || round.Finished)
            {
                if (modePressed || lane == 0)
                {
                    mode = (mode + 1) % 3;
                    round = null;
                }
                if (lane == 2) quiet = !quiet;
                if (startPress || lane == 1) StartRound();
                else Menu();
                return;
            }
            double now = AudioSettings.dspTime - start;
            round.Advance(now);
            if (lane >= 0)
            {
                var result = round.Press(now, lane);
                if (result != Judgment.None) SetFeedback(result.ToString().ToUpperInvariant());
            }
            if (missLast != round.Misses) { missLast = round.Misses; SetFeedback("MISS"); }
            while (toneCursor < round.Notes.Length && now >= round.Notes[toneCursor].At)
            {
                if (!quiet && now - round.Notes[toneCursor].At < .085)
                {
                    tap.pitch = .86f + round.Notes[toneCursor].Lane * .14f;
                    tap.PlayOneShot(tone);
                }
                toneCursor++;
            }
            if (round.Finished)
            {
                if (round.Score > PlayerPrefs.GetInt(matchBestKey,0))
                {
                    PlayerPrefs.SetInt(matchBestKey,round.Score);
                    PlayerPrefs.Save();
                }
                Menu();
                return;
            }
            var next = round.Notes[round.Cursor];
            int instruction = (int)Mathf.Ceil((float)(round.Notes[0].At - now));
            status.text = instruction > 0 && round.Cursor == 0 ? "READY  " + instruction :
                (Time.unscaledTime < feedbackUntil ? last + "   |   " : "") + "SCORE " + round.Score + "   COMBO " + round.Combo;
            details.text = "HIT " + round.Hits + "  /  MISS " + round.Misses + "   |   " + (quiet ? "VISUAL ONLY" : "SOUND ON");
            DrawLanes(next.Lane, Mathf.Clamp01(1f - (float)(next.At - now) / .55f));
        }

        void SetFeedback(string value) { last = value; feedbackUntil = Time.unscaledTime + .55f; }
        void StartRound()
        {
            laneText[0].text = "West";
            laneText[1].text = "South";
            laneText[2].text = "East";
            var date = System.DateTime.Today;
            matchBestKey = "bb.buttonbeat." + ModeName.ToLowerInvariant().Replace(" ","-") + ".best";
            round = mode == 2 ? RhythmRound.DailyJam(date) : new RhythmRound(Seed, mode == 1);
            start = AudioSettings.dspTime;
            toneCursor = missLast = 0;
            last = "";
            feedbackUntil = 0;
        }
        int GazeLane()
        {
            int found = -1;
            float best = .986f;
            for (int i = 0; i < 3; i++)
            {
                float dot = Vector3.Dot(head.forward, (pads[i].position - head.position).normalized);
                if (dot > best) { found = i; best = dot; }
            }
            return found;
        }
        void Menu()
        {
            status.text = round == null ? "SOLO STUDIO   /   " + ModeName + (mode == 2 ? " · 2 MIN" : "") :
                round.Score + " POINTS   /   BEST " + PlayerPrefs.GetInt(matchBestKey,0) + "   /   " + round.Hits + " HIT";
            details.text = "Look and tap, or press Start on your gamepad.";
            laneText[0].text = "Mode";
            laneText[1].text = round == null ? "Play" : "Replay";
            laneText[2].text = quiet ? "Sound off" : "Sound on";
            DrawLanes(GazeLane(), .4f);
        }
        void DrawLanes(int lane, float progress)
        {
            for (int i = 0; i < 3; i++)
            {
                padMats[i].color = i == lane ? Color.Lerp(BBTheme.SurfaceContainerHigh, active[i], .36f + .64f * progress) : BBTheme.SurfaceContainerHigh;
                meters[i].localScale = new Vector3(i == lane ? .06f + .50f * progress : .035f, .022f, .01f);
            }
        }
        Material Mat(Color color)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            var material = new Material(shader) { color = color };
            ownedMaterials.Add(material);
            return material;
        }
        Transform Box(string label, Vector3 pos, Vector3 size, Material mat)
        {
            var o = GameObject.CreatePrimitive(PrimitiveType.Cube);
            o.name = label; o.transform.SetParent(stage,false); o.transform.localPosition = pos; o.transform.localScale = size;
            var co = o.GetComponent<Collider>(); if (co != null) co.enabled = false;
            o.GetComponent<Renderer>().sharedMaterial = mat;
            return o.transform;
        }
        TMP_Text Label(string name, Vector3 pos, Vector2 meters, BBTheme.Type style, Color color,
            float maxSize, string value = "")
        {
            float scale = BBTheme.DpToMeters(1f, pos.z);
            var bounds = meters / scale;
            var canvas = BB.Canvas(name + " canvas", stage, bounds, pos.z);
            canvas.localPosition = pos;
            var label = BB.Text(name, canvas, value, style, Vector2.zero, bounds, color);
            label.enableAutoSizing = true;
            label.fontSizeMin = 16f;
            label.fontSizeMax = maxSize;
            label.overflowMode = TextOverflowModes.Ellipsis;
            return label;
        }
        void BuildRoom()
        {
            var floor = Mat(BBTheme.SkyNavy); var dark = Mat(BBTheme.SurfaceContainerHigh);
            var amber = Mat(BBTheme.AccentText); var sea = Mat(BBTheme.Sea); var ink = Mat(BBTheme.Surface);
            Box("Black smoked floor", new Vector3(0,-1.12f,0), new Vector3(20,.1f,20), floor);
            Box("Black smoked ceiling", new Vector3(0,2.7f,0), new Vector3(19,.12f,19), floor);
            for (int i = 0; i < 12; i++)
            {
                float ang = i * Mathf.PI / 6;
                var loc = new Vector3(Mathf.Sin(ang),0,Mathf.Cos(ang));
                var panel = Box("Acoustic panel", loc * 7f + Vector3.up*.8f, new Vector3(3.63f,3.72f,.08f), i%2==0 ? dark : sea);
                panel.localRotation = Quaternion.Euler(0, i*30, 0);
                var strip = Box("Marine Drive trim",loc*6.94f+Vector3.up*2.15f,new Vector3(2.7f,.026f,.03f),amber);
                strip.localRotation = panel.localRotation;
            }
            Box("Smoked glass mixing desk",new Vector3(0,-.52f,2.7f),new Vector3(2.9f,.62f,.36f),ink);
            Box("Gold desk rim",new Vector3(0,-.21f,2.49f),new Vector3(2.86f,.023f,.027f),amber);
            Box("Smoked glass HUD",new Vector3(0,.53f,3.06f),new Vector3(3.20f,1.14f,.05f),ink);
            Label("Title", new Vector3(0,.85f,2.99f), new Vector2(2.65f,.25f), BBTheme.Type.LargeTitle, BBTheme.AccentText, 37f, "Button Beat");
            status=Label("Game status", new Vector3(0,.51f,2.99f), new Vector2(2.7f,.23f), BBTheme.Type.Title2, BBTheme.OnSurface, 28f);
            details=Label("Controls and comfort", new Vector3(0,.22f,2.99f), new Vector2(2.7f,.19f), BBTheme.Type.Body, BBTheme.OnSurfaceVariant, 22f);
            for (int i=0;i<3;i++)
            {
                float x=(i-1)*.83f;
                padMats[i]=Mat(BBTheme.SurfaceContainerHigh);
                pads[i]=Box("Lane " + i,new Vector3(x,-.19f,2.36f),new Vector3(.64f,.25f,.13f),padMats[i]);
                meters[i]=Box("Beat progress",new Vector3(x,-.34f,2.27f),new Vector3(.45f,.02f,.01f),Mat(active[i]));
                laneText[i] = Label("Lane " + (i+1) + " label", new Vector3(x,-.19f,2.27f), new Vector2(.54f,.18f), BBTheme.Type.Headline, BBTheme.OnSurface, 24f);
            }
        }
    }
}
