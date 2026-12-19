using System.Collections;
using System.Collections.Generic;
using BombayBlues.UI;
using CardboardXR.Demos;
using CardboardXR.Hands;
using CardboardXR.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace BombayBlues.Experiences
{
    // Skyline Pop (Bible V3, Arcade's hero): balloons rise over Marine Drive at dusk; pop as many as you
    // can in 60 seconds. Touch one with a fingertip when it floats within reach, or point and pinch at
    // one further off (the hand cursor; look and tap without hands). Pops in quick succession build a
    // combo up to x5; a gold balloon is worth five. Each pop bursts into confetti of its colour with a
    // snap and a score that floats up. Best score kept on the phone.
    //   Ready    a card: how to play, Play;
    //   Playing  score, time and combo on a strip above the view;
    //   Paused   when the app pauses or you leave and come back (the clock stops);
    //   Results  score, best (and "New best"), Play again.
    // Logs [SkylinePop].
    public class SkylinePop : Demo
    {
        const float k_RoundSeconds = 60f;
        const float k_ComboWindow = 1.3f;
        const int k_MaxCombo = 5;
        const float k_TouchRadius = 0.07f;
        const string k_BestKey = "skylinepop.best";
        static readonly Color[] k_Colors =
        {
            new(0.95f, 0.42f, 0.36f), new(0.25f, 0.72f, 0.69f), new(0.95f, 0.66f, 0.24f),
            new(0.55f, 0.42f, 0.85f), new(0.35f, 0.62f, 0.92f), new(0.92f, 0.45f, 0.65f),
        };
        static readonly Color k_Gold = new(1f, 0.78f, 0.3f);

        [SerializeField] Shader m_BalloonShader;
        [SerializeField] Material m_StringMaterial;
        [SerializeField] Material m_ConfettiMaterial;

        enum State { Ready, Playing, Paused, Results }

        CoreServices m_Core;
        State m_State;
        Vector3 m_Center;
        float m_Yaw;
        float m_TimeLeft;
        float m_RoundAge;
        bool m_Practice;
        int m_LastGamepad = -1;
        internal bool BalloonsPaused => m_State == State.Paused;
        int m_Score;
        int m_Combo;
        float m_LastPop = -10f;
        float m_NextSpawn;
        int m_Popped;
        int m_Spawned;
        Mesh m_BalloonMesh;
        Material[] m_Materials;
        Material m_GoldMaterial;
        readonly List<Balloon> m_Balloons = new();
        AudioClip m_PopClip;
        AudioClip m_GoldClip;
        readonly AudioSource[] m_Voices = new AudioSource[6];
        int m_NextVoice;

        RectTransform m_Card;
        TMP_Text m_CardTitle;
        TMP_Text m_CardBody;
        BBButton m_CardButton;
        BBButton m_PracticeButton;
        RectTransform m_Hud;
        TMP_Text m_ScoreText;
        TMP_Text m_TimeText;
        TMP_Text m_ComboText;

        public override void OnDemoEnter(CoreServices core)
        {
            m_Core = core;
            m_Center = core.Head.position;
            m_Yaw = core.Head.eulerAngles.y;
            m_BalloonMesh = BalloonMesh();
            m_Materials = new Material[k_Colors.Length];
            for (var i = 0; i < k_Colors.Length; i++)
                m_Materials[i] = BalloonMaterial(k_Colors[i], 0f);
            m_GoldMaterial = BalloonMaterial(k_Gold, 0.25f);
            m_PopClip = PopClip(1f, "Pop");
            m_GoldClip = PopClip(1.6f, "Gold Pop");
            for (var i = 0; i < m_Voices.Length; i++)
            {
                var voice = new GameObject("Voice").AddComponent<AudioSource>();
                voice.transform.SetParent(transform, false);
                voice.spatialBlend = 0.8f;
                voice.playOnAwake = false;
                m_Voices[i] = voice;
            }
            BuildCard();
            BuildHud();
            ShowReady();
        }

        public override void OnDemoExit(CoreServices core)
        {
            StopAllCoroutines();
            foreach (var balloon in m_Balloons)
                if (balloon != null)
                    Destroy(balloon.gameObject);
            m_Balloons.Clear();
        }

        void OnApplicationPause(bool paused)
        {
            if (paused)
                PauseRound();
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused)
                PauseRound();
        }

        void PauseRound()
        {
            if (m_State != State.Playing)
                return;
            m_State = State.Paused;
            m_CardTitle.text = "Paused";
            m_CardBody.text = m_Practice ? $"Practice • {m_Score} points" :
                $"{m_Score} points • {Mathf.CeilToInt(m_TimeLeft)} seconds remaining";
            m_CardButton.Text = "Resume";
            m_PracticeButton.Text = "Finish";
            m_PracticeButton.gameObject.SetActive(m_Practice);
            BBFade.Show(m_Card.gameObject);
        }

        void Primary()
        {
            if (m_State == State.Paused)
            {
                m_State = State.Playing;
                BBFade.Hide(m_Card.gameObject);
            }
            else if (m_State == State.Ready || m_State == State.Results)
                StartRound(m_State == State.Results && m_Practice);
        }

        void PracticeAction()
        {
            if (m_State == State.Paused && m_Practice)
            {
                EndRound();
                return;
            }
            StartRound(!(m_State == State.Results && m_Practice));
        }

        void GoHome() => m_Core.Demos.ExitToLobby();

        void ReadGamepad()
        {
#if ENABLE_INPUT_SYSTEM
            var pad = UnityEngine.InputSystem.Gamepad.current;
            if (m_LastGamepad != -1 && (pad == null || pad.deviceId != m_LastGamepad))
            {
                m_LastGamepad = -1;
                PauseRound();
            }
            if (pad == null || !Application.isFocused)
                return;
            if (pad.startButton.wasPressedThisFrame)
            {
                m_LastGamepad = pad.deviceId;
                if (m_State == State.Playing) PauseRound();
                else if (m_State == State.Paused) Primary();
                return;
            }
            if (pad.buttonEast.wasPressedThisFrame)
            {
                if (m_State == State.Playing) PauseRound();
                else GoHome();
                return;
            }
            if (pad.buttonSouth.wasPressedThisFrame)
            {
                m_LastGamepad = pad.deviceId;
                m_Core.Gaze.TryControllerClick();
            }
#endif
        }

        // The card: ahead, a little below eye level.
        void BuildCard()
        {
            var size = new Vector2(420f, 260f);
            m_Card = BB.Canvas("Card", transform, size, 1.8f, BBTheme.SurfaceContainer, BBTheme.k_ShapePanel);
            m_Card.gameObject.AddComponent<GazeCanvas>();
            m_CardTitle = BB.Text("Title", m_Card, "", BBTheme.Type.Title1, new Vector2(0f, 76f), new Vector2(size.x - 48f, 44f));
            m_CardBody = BB.Text("Body", m_Card, "", BBTheme.Type.Body, new Vector2(0f, 6f), new Vector2(size.x - 56f, 84f),
                BBTheme.OnSurfaceVariant);
            m_CardButton = BB.Button("Play", m_Card, "Play", BBButton.Variant.Filled,
                new Vector2(0f, -84f), Primary, "play", 132f);
            m_PracticeButton = BB.Button("Practice", m_Card, "Practice", BBButton.Variant.Tonal,
                new Vector2(-132f, -84f), PracticeAction, "", 117f);
            BB.Button("Home", m_Card, "Home", BBButton.Variant.Tonal,
                new Vector2(132f, -84f), GoHome, "home", 116f);
            Place(m_Card, m_Center, m_Yaw, -4f, 1.8f);
            m_Card.gameObject.SetActive(false);
        }

        void BuildHud()
        {
            var size = new Vector2(420f, 64f);
            m_Hud = BB.Canvas("Score", transform, size, 2.2f, BBTheme.SecondaryContainer, BBTheme.k_ShapeFull);
            m_Hud.gameObject.AddComponent<GazeCanvas>();
            m_ScoreText = BB.Text("Score", m_Hud, "0", BBTheme.Type.Title1, new Vector2(-120f, 0f), new Vector2(150f, 44f));
            m_ComboText = BB.Text("Combo", m_Hud, "", BBTheme.Type.Headline, new Vector2(10f, 0f), new Vector2(100f, 30f), BBTheme.AccentText);
            BB.Icon("Timer", m_Hud, "timer", 22f, new Vector2(61f, 0f), BBTheme.OnSurfaceVariant);
            m_TimeText = BB.Text("Time", m_Hud, "60", BBTheme.Type.Title2, new Vector2(111f, 0f), new Vector2(70f, 32f));
            BB.IconButton("Pause", m_Hud, "pause", BBButton.Variant.Tonal,
                new Vector2(175f, 0f), PauseRound, 44f);
            Place(m_Hud, m_Center, m_Yaw, 26f, 2.2f);
            m_Hud.gameObject.SetActive(false);
        }

        void ShowReady()
        {
            m_State = State.Ready;
            m_CardTitle.text = "Skyline Pop";
            m_CardBody.text = "Look at a balloon, then tap the viewer or press A. Hands are optional. Quick pops build a combo.";
            m_CardButton.Text = "Play 60s";
            m_PracticeButton.gameObject.SetActive(true);
            BBFade.Show(m_Card.gameObject);
        }

        void StartRound(bool practice)
        {
            if (m_State != State.Ready && m_State != State.Results)
                return;
            foreach (var balloon in m_Balloons)
                if (balloon != null)
                    Destroy(balloon.gameObject);
            m_Balloons.Clear();
            m_Practice = practice;
            m_RoundAge = 0f;
            m_LastPop = -10f;
            BBFade.Hide(m_Card.gameObject);
            m_State = State.Playing;
            m_TimeLeft = k_RoundSeconds;
            m_Score = 0;
            m_Combo = 0;
            m_Popped = 0;
            m_Spawned = 0;
            m_NextSpawn = 0.95f;
            m_ScoreText.text = "0";
            m_TimeText.text = practice ? "FREE" : "60";
            m_ComboText.text = "";
            BBFade.Show(m_Hud.gameObject);
            Spawn();
            BBSound.Play(BBSound.Event.CountdownGo, m_Hud.position);
            Debug.Log("[SkylinePop] Round started");
        }

        void EndRound()
        {
            m_State = State.Results;
            foreach (var balloon in m_Balloons)
                if (balloon != null)
                    balloon.FlyAway();
            if (m_Practice)
            {
                BBFade.Hide(m_Hud.gameObject);
                m_CardTitle.text = "Practice complete";
                m_CardBody.text = $"{m_Popped} balloons popped • {m_Score} points. Your timed best is unchanged.";
                m_CardButton.Text = "Practice again";
                m_PracticeButton.Text = "Play 60s";
                m_PracticeButton.gameObject.SetActive(true);
                BBFade.Show(m_Card.gameObject);
                return;
            }
            var best = PlayerPrefs.GetInt(k_BestKey, 0);
            var newBest = m_Score > best;
            if (newBest)
            {
                PlayerPrefs.SetInt(k_BestKey, m_Score);
                PlayerPrefs.Save();
            }
            BBFade.Hide(m_Hud.gameObject);
            m_CardTitle.text = newBest ? $"New best: {m_Score}" : $"{m_Score} points";
            m_CardBody.text = newBest
                ? $"You popped {m_Popped} of {m_Spawned} balloons. That beats your best of {best}."
                : $"You popped {m_Popped} of {m_Spawned} balloons. Your best is {best}.";
            m_CardButton.Text = "Play again";
            m_PracticeButton.Text = "Practice";
            m_PracticeButton.gameObject.SetActive(true);
            BBFade.Show(m_Card.gameObject);
            BBSound.Play(newBest ? BBSound.Event.Success : BBSound.Event.Notification, m_Card.position);
            Debug.Log($"[SkylinePop] Round over: {m_Score} points, {m_Popped}/{m_Spawned} popped, best {Mathf.Max(best, m_Score)}");
        }

        void Update()
        {
            if (m_Core == null)
                return;
            if (CardboardXR.Interaction.GazePointer.SystemInputActive) return;
            ReadGamepad();
            if (m_State != State.Playing || !Application.isFocused)
                return;
            var delta = Mathf.Min(Time.deltaTime, 0.1f);
            m_RoundAge += delta;
            if (!m_Practice)
            {
                m_TimeLeft -= delta;
                m_TimeText.text = Mathf.CeilToInt(Mathf.Max(0f, m_TimeLeft)).ToString();
            }
            if (!m_Practice && m_TimeLeft <= 0f)
            {
                EndRound();
                return;
            }
            if (m_Combo > 1 && m_RoundAge - m_LastPop > k_ComboWindow)
            {
                m_Combo = 0;
                m_ComboText.text = "";
            }
            // Faster as the round goes on: from one every 0.8 s to one every 0.35 s.
            m_NextSpawn -= delta;
            if (m_NextSpawn <= 0f)
            {
                Spawn();
                var progress = 1f - m_TimeLeft / k_RoundSeconds;
                m_NextSpawn = m_Practice ? 1.25f : Mathf.Lerp(0.8f, 0.35f, progress) * Random.Range(0.7f, 1.3f);
            }
            TouchPops();
        }

        // A fingertip of either hand inside a balloon pops it.
        void TouchPops()
        {
            var tracker = m_Core.HandTracker;
            if (tracker == null || !tracker.isActiveAndEnabled)
                return;
            foreach (var hand in tracker.Hands)
            {
                if (!hand.IsTracking)
                    continue;
                var tip = hand.Joints[HandGeometry.IndexTip];
                for (var i = m_Balloons.Count - 1; i >= 0; i--)
                {
                    var balloon = m_Balloons[i];
                    if (balloon != null && !balloon.Popped && Vector3.Distance(tip, balloon.Centre) < balloon.Radius + k_TouchRadius)
                        Pop(balloon, touched: true);
                }
            }
        }

        void Spawn()
        {
            // The first targets form a readable sweep inside the seated viewer's forward view.
            int opening = m_Spawned++;
            bool guided = opening < 3;
            bool near = !guided && Random.value < 0.33f;
            float distance = guided ? 2.1f + opening * .32f : near ? Random.Range(.5f,.7f) : Random.Range(1.6f,4.2f);
            float offset = guided ? (opening == 0 ? 0f : opening == 1 ? -17f : 17f) : Random.Range(near ? -30f : -48f, near ? 30f : 48f);
            float yaw = m_Yaw + offset;
            float drop = distance * Mathf.Tan((guided ? 11f : near ? 19f : 23f) * Mathf.Deg2Rad);
            var start = m_Center + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * distance + Vector3.down * drop;
            var gold = !guided && Random.value < 0.06f;
            var go = new GameObject(gold ? "Gold Balloon" : "Balloon");
            go.transform.SetParent(transform, false);
            go.transform.position = start;
            var balloon = go.AddComponent<Balloon>();
            var scale = near ? 0.16f : Random.Range(0.26f, 0.34f);
            balloon.Initialize(this, m_BalloonMesh, gold ? m_GoldMaterial : m_Materials[Random.Range(0, m_Materials.Length)],
                gold ? k_Gold : default, m_StringMaterial, scale, near ? Random.Range(0.18f, 0.28f) : Random.Range(0.35f, 0.7f), gold);
            m_Balloons.Add(balloon);
        }

        internal void Forget(Balloon balloon) => m_Balloons.Remove(balloon);

        internal void Pop(Balloon balloon, bool touched)
        {
            if (balloon.Popped || m_State != State.Playing)
                return;
            m_Combo = m_RoundAge - m_LastPop <= k_ComboWindow ? Mathf.Min(k_MaxCombo, m_Combo + 1) : 1;
            m_LastPop = m_RoundAge;
            var points = (balloon.Gold ? 50 : 10) * m_Combo;
            m_Score += points;
            m_Popped++;
            m_ScoreText.text = m_Score.ToString();
            m_ComboText.text = m_Combo > 1 ? $"x{m_Combo}" : "";
            var voice = m_Voices[m_NextVoice++ % m_Voices.Length];
            voice.transform.position = balloon.Centre;
            voice.pitch = Random.Range(0.92f, 1.1f) + (m_Combo - 1) * 0.04f;
            voice.PlayOneShot(balloon.Gold ? m_GoldClip : m_PopClip, 0.9f);
            Burst(balloon.Centre, balloon.Colour, balloon.Gold ? 60 : 32);
            StartCoroutine(FloatingScore(balloon.Centre, points));
            balloon.Burst();
            Debug.Log($"[SkylinePop] Pop {(touched ? "by touch" : "by pinch")}: +{points} (x{m_Combo})");
        }

        // Confetti of the balloon's colour, flung out and falling.
        void Burst(Vector3 at, Color colour, int count)
        {
            var go = new GameObject("Confetti");
            go.transform.SetParent(transform, false);
            go.transform.position = at;
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.duration = 0.1f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.03f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(colour, Color.Lerp(colour, Color.white, 0.5f));
            main.gravityModifier = 0.35f;
            main.stopAction = ParticleSystemStopAction.Destroy;
            main.maxParticles = count;
            var emission = system.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.05f;
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = m_ConfettiMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            system.Play();
        }

        IEnumerator FloatingScore(Vector3 at, int points)
        {
            var canvas = BB.Canvas("Points", transform, new Vector2(120f, 48f), Vector3.Distance(m_Center, at));
            var text = BB.Text("Points", canvas, $"+{points}", BBTheme.Type.Title2, Vector2.zero, new Vector2(120f, 48f), BBTheme.AccentText);
            var direction = (at - m_Center).normalized;
            for (var t = 0f; t < 0.9f; t += Time.deltaTime)
            {
                canvas.SetPositionAndRotation(at + Vector3.up * (0.12f + t * 0.25f), Quaternion.LookRotation(direction, Vector3.up));
                text.alpha = 1f - t / 0.9f;
                yield return null;
            }
            Destroy(canvas.gameObject);
        }

        static void Place(Transform target, Vector3 center, float yaw, float pitch, float distance)
        {
            var direction = Quaternion.Euler(-pitch, yaw, 0f) * Vector3.forward;
            target.SetPositionAndRotation(center + direction * distance, Quaternion.LookRotation(direction, Vector3.up));
        }

        Material BalloonMaterial(Color colour, float glow)
        {
            var material = new Material(m_BalloonShader) { name = "Balloon" };
            material.SetColor("_Color", colour);
            material.SetFloat("_Glow", glow);
            return material;
        }

        // A balloon: a sphere drawn out into a teardrop, narrow at the knot.
        static Mesh BalloonMesh()
        {
            const int rings = 18;
            const int segments = 24;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            for (var r = 0; r <= rings; r++)
            {
                var v = r / (float)rings;
                var theta = v * Mathf.PI;
                var y = Mathf.Cos(theta);
                var radius = Mathf.Sin(theta);
                // Lower half tapers toward the knot and stretches down.
                if (y < 0f)
                {
                    radius *= 1f - 0.35f * -y * -y;
                    y *= 1.25f;
                }
                for (var s = 0; s <= segments; s++)
                {
                    var phi = s / (float)segments * Mathf.PI * 2f;
                    var p = new Vector3(Mathf.Cos(phi) * radius, y, Mathf.Sin(phi) * radius);
                    vertices.Add(p);
                    normals.Add(p.normalized);
                    if (r == rings || s == segments)
                        continue;
                    var a = r * (segments + 1) + s;
                    var b = a + segments + 1;
                    triangles.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b });
                }
            }
            var mesh = new Mesh { name = "Balloon" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // A pop, made in code: a sharp crack of noise with a low thump under it, 120 ms.
        static AudioClip PopClip(float brightness, string name)
        {
            var rate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 48000;
            var length = (int)(rate * 0.12f);
            var data = new float[length];
            var random = new System.Random(7);
            var low = 0f;
            for (var i = 0; i < length; i++)
            {
                var t = i / (float)rate;
                var noise = (float)random.NextDouble() * 2f - 1f;
                low += (noise - low) * Mathf.Clamp01(0.25f * brightness);
                var crack = (noise - low * 0.5f) * Mathf.Exp(-t * 90f);
                var thump = Mathf.Sin(2f * Mathf.PI * 140f * t) * Mathf.Exp(-t * 35f) * 0.6f;
                var sparkle = brightness > 1f ? Mathf.Sin(2f * Mathf.PI * 1760f * t) * Mathf.Exp(-t * 18f) * 0.25f : 0f;
                data[i] = (crack * 0.8f + thump + sparkle) * 0.8f;
            }
            var clip = AudioClip.Create(name, length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }

    // One balloon: rises with a gentle sway, its string trailing; popped by touch or by a pinch on it
    // (the gaze pointer's press reaches its collider). Gone when it rises out of sight.
    public class Balloon : MonoBehaviour, IPointerDownHandler
    {
        SkylinePop m_Game;
        Transform m_Body;
        LineRenderer m_String;
        float m_Speed;
        float m_Phase;
        float m_Scale;
        bool m_FlyingAway;

        public bool Popped { get; private set; }
        public bool Gold { get; private set; }
        public Color Colour { get; private set; }
        public Vector3 Centre => m_Body.position;
        public float Radius => m_Scale;

        public void Initialize(SkylinePop game, Mesh mesh, Material material, Color colour, Material stringMaterial, float scale,
            float speed, bool gold)
        {
            m_Game = game;
            m_Speed = speed;
            m_Scale = scale;
            Gold = gold;
            Colour = gold ? colour : material.GetColor("_Color");
            m_Phase = Random.value * 10f;
            var body = new GameObject("Body");
            body.transform.SetParent(transform, false);
            body.transform.localScale = Vector3.one * scale;
            body.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = body.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // A generous collider, so a pinch near the edge still counts.
            var collider = body.AddComponent<SphereCollider>();
            collider.radius = 1.25f;
            m_Body = body.transform;
            m_String = gameObject.AddComponent<LineRenderer>();
            m_String.sharedMaterial = stringMaterial;
            m_String.positionCount = 4;
            m_String.widthMultiplier = 0.004f;
            m_String.useWorldSpace = true;
            m_String.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            m_String.startColor = m_String.endColor = new Color(1f, 1f, 1f, 0.6f);
        }

        public void OnPointerDown(PointerEventData eventData) => m_Game.Pop(this, touched: false);

        public void FlyAway()
        {
            m_FlyingAway = true;
            m_Speed *= 3f;
        }

        public void Burst()
        {
            Popped = true;
            Destroy(gameObject);
        }

        void OnDestroy() => m_Game?.Forget(this);

        void Update()
        {
            var t = Time.time + m_Phase;
            if (m_Game != null && m_Game.BalloonsPaused)
                return;
            transform.position += Vector3.up * (m_Speed * Time.deltaTime);
            m_Body.localPosition = new Vector3(Mathf.Sin(t * 0.9f) * 0.05f, 0f, Mathf.Cos(t * 0.7f) * 0.03f);
            m_Body.localRotation = Quaternion.Euler(Mathf.Sin(t * 0.8f) * 6f, 0f, Mathf.Cos(t * 0.6f) * 6f);
            var knot = m_Body.position + m_Body.up * (-1.25f * m_Scale);
            var length = m_Scale * 4f;
            for (var i = 0; i < 4; i++)
            {
                var f = i / 3f;
                var sway = new Vector3(Mathf.Sin(t * 1.3f + f * 2f), 0f, Mathf.Cos(t * 1.1f + f * 2f)) * (0.03f * f);
                m_String.SetPosition(i, knot + Vector3.down * (length * f) + sway);
            }
            if (transform.position.y > 4.5f || (m_FlyingAway && transform.position.y > 3f))
                Destroy(gameObject);
        }
    }
}
