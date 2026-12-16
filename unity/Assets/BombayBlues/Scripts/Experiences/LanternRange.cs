using System.Collections;
using System.Collections.Generic;
using BombayBlues.Input;
using BombayBlues.UI;
using CardboardXR.Demos;
using CardboardXR.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace BombayBlues.Experiences
{
    // Lantern Range (design.md 6, "First prop game"): paper sky lanterns drift up from the bay at dusk;
    // pick up the blaster from its stand (a grip), aim with the hand's cursor ray and squeeze the fist to
    // fire a warm bolt of light. 60-second rounds, combos up to x5, gold lanterns worth five, best score
    // kept on the phone. Let go and the blaster drops, then floats back to its stand after 2 s. Without
    // hands, look at a lantern and tap: the shot comes from the head.
    //   Ready    a card: how to play, Play;
    //   Playing  score, time and combo on a strip above the view;
    //   Results  score, best (and "New best"), Play again.
    // Logs [LanternRange].
    public class LanternRange : Demo
    {
        const float k_RoundSeconds = 60f;
        const float k_ComboWindow = 1.3f;
        const int k_MaxCombo = 5;
        const float k_ShotInterval = 0.25f;
        const float k_BoltSpeed = 60f;
        const float k_ReturnDelay = 2f;
        const float k_ReturnSeconds = 0.6f;
        // How forgiving a shot is: lanterns within this radius of the ray are hit.
        const float k_AimRadius = 0.18f;
        const string k_BestKey = "lanternrange.best";
        static readonly Color[] k_Colors =
        {
            new(0.95f, 0.42f, 0.36f), new(0.25f, 0.72f, 0.69f), new(0.95f, 0.66f, 0.24f),
            new(0.55f, 0.42f, 0.85f), new(0.35f, 0.62f, 0.92f), new(0.92f, 0.45f, 0.65f),
        };
        static readonly Color k_Gold = new(1f, 0.78f, 0.3f);
        static readonly Color k_Bolt = new(1f, 0.86f, 0.62f);

        [SerializeField] Shader m_LanternShader;
        [SerializeField] Material m_SparkMaterial;
        [SerializeField] Material m_BoltMaterial;
        [Tooltip("The blaster, built by LanternRangeSetup; this places it on its stand.")]
        [SerializeField] BBGrabbable m_Blaster;
        [SerializeField] Transform m_Muzzle;
        [SerializeField] Renderer m_BlasterGlow;
        [SerializeField] Transform m_Stand;

        enum State { Ready, Playing, Results }

        CoreServices m_Core;
        BBHandCursor m_Cursor;
        State m_State;
        Vector3 m_Center;
        float m_Yaw;
        float m_TimeLeft;
        int m_Score;
        int m_Combo;
        float m_LastHit = -10f;
        float m_NextSpawn;
        float m_LastShot = -10f;
        int m_Hits;
        int m_Shots;
        int m_Spawned;
        Mesh m_LanternMesh;
        Material[] m_Materials;
        Material m_GoldMaterial;
        readonly List<Lantern> m_Lanterns = new();
        AudioClip m_HitClip;
        AudioClip m_GoldClip;
        AudioClip m_ShotClip;
        readonly AudioSource[] m_Voices = new AudioSource[6];
        int m_NextVoice;
        LineRenderer m_Sight;
        Pose m_StandPose;
        Coroutine m_Returning;
        MaterialPropertyBlock m_GlowBlock;

        RectTransform m_Card;
        TMP_Text m_CardTitle;
        TMP_Text m_CardBody;
        BBButton m_CardButton;
        RectTransform m_Hud;
        TMP_Text m_ScoreText;
        TMP_Text m_TimeText;
        TMP_Text m_ComboText;

        public override void OnDemoEnter(CoreServices core)
        {
            m_Core = core;
            m_Cursor = FindAnyObjectByType<BBHandCursor>();
            m_Center = core.Head.position;
            m_Yaw = core.Head.eulerAngles.y;
            m_LanternMesh = LanternMesh();
            m_Materials = new Material[k_Colors.Length];
            for (var i = 0; i < k_Colors.Length; i++)
                m_Materials[i] = LanternMaterial(k_Colors[i], 0.55f);
            m_GoldMaterial = LanternMaterial(k_Gold, 0.9f);
            m_HitClip = HitClip(1f, "Phut");
            m_GoldClip = HitClip(1.6f, "Gold Phut");
            m_ShotClip = ShotClip();
            for (var i = 0; i < m_Voices.Length; i++)
            {
                var voice = new GameObject("Voice").AddComponent<AudioSource>();
                voice.transform.SetParent(transform, false);
                voice.spatialBlend = 0.8f;
                voice.playOnAwake = false;
                m_Voices[i] = voice;
            }
            m_GlowBlock = new MaterialPropertyBlock();
            PlaceStand();
            BuildSight();
            m_Blaster.Grabbed += OnGrabbed;
            m_Blaster.Released += OnReleased;
            m_Blaster.Triggered += OnTriggered;
            BuildCard();
            BuildHud();
            ShowReady();
        }

        public override void OnDemoExit(CoreServices core)
        {
            StopAllCoroutines();
            m_Blaster.Grabbed -= OnGrabbed;
            m_Blaster.Released -= OnReleased;
            m_Blaster.Triggered -= OnTriggered;
            foreach (var lantern in m_Lanterns)
                if (lantern != null)
                    Destroy(lantern.gameObject);
            m_Lanterns.Clear();
        }

        // The stand: at chest height, a little to the right and within easy reach.
        void PlaceStand()
        {
            var turn = Quaternion.Euler(0f, m_Yaw, 0f);
            m_StandPose = new Pose(m_Center + turn * new Vector3(0.14f, -0.38f, 0.36f), turn);
            m_Stand.SetPositionAndRotation(m_StandPose.position + Vector3.down * 0.06f, turn);
            PutOnStand();
        }

        Pose BlasterRest => new(m_StandPose.position, m_StandPose.rotation * Quaternion.Euler(0f, -12f, 0f));

        void PutOnStand()
        {
            var body = m_Blaster.Body;
            body.isKinematic = true;
            var rest = BlasterRest;
            m_Blaster.transform.SetPositionAndRotation(rest.position, rest.rotation);
            SetGlow(1f);
        }

        void SetGlow(float amount)
        {
            m_GlowBlock.SetFloat("_Glow", amount);
            m_BlasterGlow.SetPropertyBlock(m_GlowBlock);
        }

        void OnGrabbed(int hand)
        {
            if (m_Returning != null)
            {
                StopCoroutine(m_Returning);
                m_Returning = null;
            }
            SetGlow(0.35f);
            Debug.Log($"[LanternRange] Blaster taken by hand {hand + 1}");
        }

        void OnReleased(int hand, Vector3 velocity)
        {
            var body = m_Blaster.Body;
            body.isKinematic = false;
            body.linearVelocity = velocity;
            m_Sight.enabled = false;
            m_Returning = StartCoroutine(ReturnToStand());
        }

        IEnumerator ReturnToStand()
        {
            yield return new WaitForSeconds(k_ReturnDelay);
            var body = m_Blaster.Body;
            body.isKinematic = true;
            var from = new Pose(m_Blaster.transform.position, m_Blaster.transform.rotation);
            var rest = BlasterRest;
            for (var t = 0f; t < 1f; t += Time.deltaTime / k_ReturnSeconds)
            {
                var eased = BBEase.EaseInOut(t);
                m_Blaster.transform.SetPositionAndRotation(Vector3.Lerp(from.position, rest.position, eased),
                    Quaternion.Slerp(from.rotation, rest.rotation, eased));
                yield return null;
            }
            PutOnStand();
            BBSound.Play(BBSound.Event.Select, rest.position);
            m_Returning = null;
        }

        void OnTriggered(int hand)
        {
            if (Time.time - m_LastShot < k_ShotInterval)
                return;
            Fire(AimRay(hand), fromHand: true);
        }

        // The holding hand's cursor ray (design.md 6: aim follows the ray, not the wrist), else the barrel.
        Ray AimRay(int hand)
        {
            if (m_Cursor != null && m_Cursor.TryGetAim(hand, out var ray))
                return ray;
            return new Ray(m_Muzzle.position, m_Muzzle.forward);
        }

        void LateUpdate()
        {
            // Held, the barrel lines up with the aim (after BBGrabber has moved it to the grip).
            if (!m_Blaster.IsHeld)
                return;
            var ray = AimRay(m_Blaster.Hand);
            // design.md 6: a 5 degree kick, easing back over 120 ms.
            var kick = 5f * Mathf.Clamp01(1f - (Time.time - m_LastShot) / 0.12f);
            m_Blaster.transform.rotation = Quaternion.LookRotation(ray.direction, Vector3.up) * Quaternion.Euler(-kick, 0f, 0f);
            UpdateSight(ray);
        }

        void BuildSight()
        {
            m_Sight = new GameObject("Sight").AddComponent<LineRenderer>();
            m_Sight.transform.SetParent(transform, false);
            m_Sight.sharedMaterial = m_BoltMaterial;
            m_Sight.loop = true;
            m_Sight.positionCount = 24;
            m_Sight.useWorldSpace = true;
            m_Sight.widthMultiplier = 0.01f;
            m_Sight.startColor = m_Sight.endColor = new Color(k_Bolt.r, k_Bolt.g, k_Bolt.b, 0.8f);
            m_Sight.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            m_Sight.enabled = false;
        }

        // A small ring where the ray lands: on the lantern it would hit, or 8 m out.
        void UpdateSight(Ray ray)
        {
            var distance = Target(ray) is { } lantern ? Vector3.Distance(ray.origin, lantern.Centre) : 8f;
            var centre = ray.origin + ray.direction * distance;
            var radius = distance * Mathf.Tan(0.9f * Mathf.Deg2Rad);
            var basis = Quaternion.LookRotation(ray.direction, Vector3.up);
            for (var i = 0; i < m_Sight.positionCount; i++)
            {
                var a = i / (float)m_Sight.positionCount * Mathf.PI * 2f;
                m_Sight.SetPosition(i, centre + basis * new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * radius);
            }
            m_Sight.widthMultiplier = radius * 0.18f;
            m_Sight.enabled = true;
        }

        // The nearest lantern along the ray, within k_AimRadius of it.
        Lantern Target(Ray ray)
        {
            Lantern best = null;
            var bestAlong = float.MaxValue;
            foreach (var lantern in m_Lanterns)
            {
                if (lantern == null || lantern.Hit)
                    continue;
                var toLantern = lantern.Centre - ray.origin;
                var along = Vector3.Dot(toLantern, ray.direction);
                if (along <= 0f || along > bestAlong)
                    continue;
                var off = (toLantern - ray.direction * along).magnitude;
                if (off <= lantern.Radius + k_AimRadius * Mathf.Max(1f, along / 6f))
                {
                    best = lantern;
                    bestAlong = along;
                }
            }
            return best;
        }

        // A shot: a bolt of light along the ray; what it hits bursts when the bolt gets there.
        void Fire(Ray ray, bool fromHand)
        {
            m_LastShot = Time.time;
            m_Shots++;
            var start = fromHand ? m_Muzzle.position : ray.origin + ray.direction * 0.3f;
            var target = Target(ray);
            var end = target != null ? target.Centre : ray.origin + ray.direction * 30f;
            var voice = m_Voices[m_NextVoice++ % m_Voices.Length];
            voice.transform.position = start;
            voice.pitch = Random.Range(0.95f, 1.05f);
            voice.PlayOneShot(m_ShotClip, 0.6f);
            StartCoroutine(Bolt(start, end, target));
        }

        IEnumerator Bolt(Vector3 from, Vector3 to, Lantern target)
        {
            var line = new GameObject("Bolt").AddComponent<LineRenderer>();
            line.transform.SetParent(transform, false);
            line.sharedMaterial = m_BoltMaterial;
            line.positionCount = 2;
            line.useWorldSpace = true;
            line.widthCurve = new AnimationCurve(new Keyframe(0f, 0.006f), new Keyframe(1f, 0.018f));
            line.startColor = new Color(k_Bolt.r, k_Bolt.g, k_Bolt.b, 0f);
            line.endColor = k_Bolt;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var length = Vector3.Distance(from, to);
            var direction = (to - from).normalized;
            for (var travelled = 0f; travelled < length; travelled += k_BoltSpeed * Time.deltaTime)
            {
                var head = from + direction * travelled;
                line.SetPosition(0, head - direction * Mathf.Min(0.8f, travelled));
                line.SetPosition(1, head);
                yield return null;
            }
            Destroy(line.gameObject);
            if (target != null && !target.Hit)
                HitLantern(target);
        }

        void Update()
        {
            if (m_State != State.Playing)
                return;
            m_TimeLeft -= Time.deltaTime;
            m_TimeText.text = Mathf.CeilToInt(Mathf.Max(0f, m_TimeLeft)).ToString();
            if (m_TimeLeft <= 0f)
            {
                EndRound();
                return;
            }
            if (m_Combo > 1 && Time.time - m_LastHit > k_ComboWindow)
            {
                m_Combo = 0;
                m_ComboText.text = "";
            }
            // Faster as the round goes on: from one every 1.1 s to one every 0.5 s.
            m_NextSpawn -= Time.deltaTime;
            if (m_NextSpawn <= 0f)
            {
                Spawn();
                var progress = 1f - m_TimeLeft / k_RoundSeconds;
                m_NextSpawn = Mathf.Lerp(1.1f, 0.5f, progress) * Random.Range(0.7f, 1.3f);
            }
        }

        void Spawn()
        {
            m_Spawned++;
            var distance = Random.Range(4f, 14f);
            var yaw = m_Yaw + Random.Range(-50f, 50f);
            var start = m_Center + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * distance + Vector3.down * Random.Range(2.5f, 4f);
            var gold = Random.value < 0.07f;
            var go = new GameObject(gold ? "Gold Lantern" : "Lantern");
            go.transform.SetParent(transform, false);
            go.transform.position = start;
            var lantern = go.AddComponent<Lantern>();
            var colour = gold ? k_Gold : k_Colors[Random.Range(0, k_Colors.Length)];
            // Further lanterns are larger, so each is about as easy to hit.
            var scale = Mathf.Lerp(0.22f, 0.5f, Mathf.InverseLerp(4f, 14f, distance));
            lantern.Initialize(this, m_LanternMesh, gold ? m_GoldMaterial : m_Materials[System.Array.IndexOf(k_Colors, colour)],
                colour, scale, Random.Range(0.35f, 0.65f), gold);
            m_Lanterns.Add(lantern);
        }

        internal void Forget(Lantern lantern) => m_Lanterns.Remove(lantern);

        // A look-and-tap (or a pinch on it): a shot from the head, for playing without a blaster.
        internal void TappedAt(Lantern lantern)
        {
            if (m_State != State.Playing || lantern.Hit || Time.time - m_LastShot < k_ShotInterval)
                return;
            var head = m_Core.Head.position;
            Fire(new Ray(head, (lantern.Centre - head).normalized), fromHand: false);
        }

        void HitLantern(Lantern lantern)
        {
            if (m_State != State.Playing)
                return;
            m_Combo = Time.time - m_LastHit <= k_ComboWindow ? Mathf.Min(k_MaxCombo, m_Combo + 1) : 1;
            m_LastHit = Time.time;
            var points = (lantern.Gold ? 50 : 10) * m_Combo;
            m_Score += points;
            m_Hits++;
            m_ScoreText.text = m_Score.ToString();
            m_ComboText.text = m_Combo > 1 ? $"x{m_Combo}" : "";
            var voice = m_Voices[m_NextVoice++ % m_Voices.Length];
            voice.transform.position = lantern.Centre;
            voice.pitch = Random.Range(0.92f, 1.1f) + (m_Combo - 1) * 0.04f;
            voice.PlayOneShot(lantern.Gold ? m_GoldClip : m_HitClip, 0.9f);
            BBSparks.Burst(transform, lantern.Centre, lantern.Colour, lantern.Gold ? 70 : 40, m_SparkMaterial);
            StartCoroutine(FloatingScore(lantern.Centre, points));
            lantern.Burst();
            Debug.Log($"[LanternRange] Hit: +{points} (x{m_Combo})");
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
            m_CardButton = BB.Button("Play", m_Card, "Play", BBButton.Variant.Filled, new Vector2(0f, -84f), StartRound, "play", 180f);
            Place(m_Card, m_Center, m_Yaw, -4f, 1.8f);
            m_Card.gameObject.SetActive(false);
        }

        void BuildHud()
        {
            var size = new Vector2(420f, 64f);
            m_Hud = BB.Canvas("Score", transform, size, 2.2f, BBTheme.SecondaryContainer, BBTheme.k_ShapeFull);
            m_ScoreText = BB.Text("Score", m_Hud, "0", BBTheme.Type.Title1, new Vector2(-120f, 0f), new Vector2(150f, 44f));
            m_ComboText = BB.Text("Combo", m_Hud, "", BBTheme.Type.Headline, new Vector2(10f, 0f), new Vector2(100f, 30f), BBTheme.AccentText);
            BB.Icon("Timer", m_Hud, "timer", 22f, new Vector2(110f, 0f), BBTheme.OnSurfaceVariant);
            m_TimeText = BB.Text("Time", m_Hud, "60", BBTheme.Type.Title2, new Vector2(160f, 0f), new Vector2(60f, 32f));
            Place(m_Hud, m_Center, m_Yaw, 26f, 2.2f);
            m_Hud.gameObject.SetActive(false);
        }

        void ShowReady()
        {
            m_State = State.Ready;
            m_CardTitle.text = "Lantern Range";
            m_CardBody.text = "Close your hand around the blaster below you, aim with your hand and squeeze to fire. No hands? Look at a lantern and tap.";
            m_CardButton.Text = "Play";
            BBFade.Show(m_Card.gameObject);
        }

        void StartRound()
        {
            BBFade.Hide(m_Card.gameObject);
            m_State = State.Playing;
            m_TimeLeft = k_RoundSeconds;
            m_Score = 0;
            m_Combo = 0;
            m_Hits = 0;
            m_Shots = 0;
            m_Spawned = 0;
            m_NextSpawn = 0.4f;
            m_ScoreText.text = "0";
            m_ComboText.text = "";
            BBFade.Show(m_Hud.gameObject);
            BBSound.Play(BBSound.Event.CountdownGo, m_Hud.position);
            Debug.Log("[LanternRange] Round started");
        }

        void EndRound()
        {
            m_State = State.Results;
            foreach (var lantern in m_Lanterns)
                if (lantern != null)
                    lantern.FlyAway();
            var best = PlayerPrefs.GetInt(k_BestKey, 0);
            var newBest = m_Score > best;
            if (newBest)
            {
                PlayerPrefs.SetInt(k_BestKey, m_Score);
                PlayerPrefs.Save();
            }
            BBFade.Hide(m_Hud.gameObject);
            var accuracy = m_Shots > 0 ? Mathf.RoundToInt(100f * m_Hits / m_Shots) : 0;
            m_CardTitle.text = newBest ? $"New best: {m_Score}" : $"{m_Score} points";
            m_CardBody.text = newBest
                ? $"{m_Hits} lanterns lit up, {accuracy}% of your shots. That beats your best of {best}."
                : $"{m_Hits} lanterns lit up, {accuracy}% of your shots. Your best is {best}.";
            m_CardButton.Text = "Play again";
            BBFade.Show(m_Card.gameObject);
            BBSound.Play(newBest ? BBSound.Event.Success : BBSound.Event.Notification, m_Card.position);
            Debug.Log($"[LanternRange] Round over: {m_Score} points, {m_Hits} hits of {m_Shots} shots, {m_Spawned} lanterns, best {Mathf.Max(best, m_Score)}");
        }

        // Sparks of the lantern's colour, flung out and falling, fading as they go.
        IEnumerator FloatingScore(Vector3 at, int points)
        {
            var distance = Vector3.Distance(m_Center, at);
            var canvas = BB.Canvas("Points", transform, new Vector2(120f, 48f), distance);
            var text = BB.Text("Points", canvas, $"+{points}", BBTheme.Type.Title2, Vector2.zero, new Vector2(120f, 48f), BBTheme.AccentText);
            var direction = (at - m_Center).normalized;
            for (var t = 0f; t < 0.9f; t += Time.deltaTime)
            {
                canvas.SetPositionAndRotation(at + Vector3.up * (0.3f + t * 0.5f), Quaternion.LookRotation(direction, Vector3.up));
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

        Material LanternMaterial(Color colour, float glow)
        {
            var material = new Material(m_LanternShader) { name = "Lantern" };
            material.SetColor("_Color", colour);
            material.SetFloat("_Glow", glow);
            return material;
        }

        // A sky lantern: an eight-sided paper body, wider at the top, open at the bottom.
        static Mesh LanternMesh()
        {
            const int sides = 8;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            // Rings from the bottom up: radius, height.
            var rings = new[] { new Vector2(0.62f, -1f), new Vector2(0.82f, -0.3f), new Vector2(0.92f, 0.45f), new Vector2(0.7f, 1f), new Vector2(0f, 1.08f) };
            for (var r = 0; r < rings.Length - 1; r++)
            {
                for (var s = 0; s < sides; s++)
                {
                    var a0 = s / (float)sides * Mathf.PI * 2f;
                    var a1 = (s + 1) / (float)sides * Mathf.PI * 2f;
                    var p0 = new Vector3(Mathf.Cos(a0) * rings[r].x, rings[r].y, Mathf.Sin(a0) * rings[r].x);
                    var p1 = new Vector3(Mathf.Cos(a1) * rings[r].x, rings[r].y, Mathf.Sin(a1) * rings[r].x);
                    var p2 = new Vector3(Mathf.Cos(a1) * rings[r + 1].x, rings[r + 1].y, Mathf.Sin(a1) * rings[r + 1].x);
                    var p3 = new Vector3(Mathf.Cos(a0) * rings[r + 1].x, rings[r + 1].y, Mathf.Sin(a0) * rings[r + 1].x);
                    // Flat facets: each panel has its own normal, so the paper reads as panels.
                    var normal = Vector3.Cross(p2 - p0, p1 - p0).normalized;
                    var i = vertices.Count;
                    vertices.AddRange(new[] { p0, p1, p2, p3 });
                    normals.AddRange(new[] { normal, normal, normal, normal });
                    triangles.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
                }
            }
            var mesh = new Mesh { name = "Lantern" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        // A paper lantern bursting, made in code: a soft "phut" of filtered noise with a low pop under it.
        static AudioClip HitClip(float brightness, string name)
        {
            var rate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 48000;
            var length = (int)(rate * 0.18f);
            var data = new float[length];
            var random = new System.Random(11);
            var low = 0f;
            for (var i = 0; i < length; i++)
            {
                var t = i / (float)rate;
                var noise = (float)random.NextDouble() * 2f - 1f;
                low += (noise - low) * 0.12f;
                var puff = low * Mathf.Exp(-t * 28f) * 2.2f;
                var pop = Mathf.Sin(2f * Mathf.PI * (180f - t * 300f) * t) * Mathf.Exp(-t * 30f) * 0.5f;
                var chime = brightness > 1f ? Mathf.Sin(2f * Mathf.PI * 1320f * t) * Mathf.Exp(-t * 12f) * 0.22f : 0f;
                data[i] = (puff + pop + chime) * 0.75f;
            }
            var clip = AudioClip.Create(name, length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // A shot, made in code: a short falling tone with a breath of noise, 140 ms.
        static AudioClip ShotClip()
        {
            var rate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 48000;
            var length = (int)(rate * 0.14f);
            var data = new float[length];
            var random = new System.Random(5);
            var phase = 0f;
            for (var i = 0; i < length; i++)
            {
                var t = i / (float)rate;
                phase += 2f * Mathf.PI * Mathf.Lerp(1400f, 380f, t / 0.14f) / rate;
                var tone = Mathf.Sin(phase) * Mathf.Exp(-t * 22f);
                var breath = ((float)random.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 60f) * 0.3f;
                data[i] = (tone * 0.55f + breath) * 0.7f;
            }
            var clip = AudioClip.Create("Shot", length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }

    // One sky lantern: rises slowly with a gentle sway and a flicker; a shot (or a look-and-tap on it)
    // bursts it. Gone when it rises out of sight.
    public class Lantern : MonoBehaviour, IPointerDownHandler
    {
        LanternRange m_Game;
        Transform m_Body;
        Renderer m_Renderer;
        MaterialPropertyBlock m_Block;
        float m_Speed;
        float m_Phase;
        float m_Scale;
        float m_Glow;
        bool m_FlyingAway;

        public bool Hit { get; private set; }
        public bool Gold { get; private set; }
        public Color Colour { get; private set; }
        public Vector3 Centre => m_Body.position;
        public float Radius => m_Scale;

        public void Initialize(LanternRange game, Mesh mesh, Material material, Color colour, float scale, float speed, bool gold)
        {
            m_Game = game;
            m_Speed = speed;
            m_Scale = scale;
            Gold = gold;
            Colour = colour;
            m_Glow = material.GetFloat("_Glow");
            m_Phase = Random.value * 10f;
            var body = new GameObject("Body");
            body.transform.SetParent(transform, false);
            body.transform.localScale = Vector3.one * scale;
            body.AddComponent<MeshFilter>().sharedMesh = mesh;
            m_Renderer = body.AddComponent<MeshRenderer>();
            m_Renderer.sharedMaterial = material;
            m_Renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            m_Block = new MaterialPropertyBlock();
            // A generous collider, so a look-and-tap near the edge still counts.
            var collider = body.AddComponent<SphereCollider>();
            collider.radius = 1.3f;
            m_Body = body.transform;
        }

        public void OnPointerDown(PointerEventData eventData) => m_Game.TappedAt(this);

        public void FlyAway()
        {
            m_FlyingAway = true;
            m_Speed *= 3f;
        }

        public void Burst()
        {
            Hit = true;
            Destroy(gameObject);
        }

        void OnDestroy() => m_Game?.Forget(this);

        void Update()
        {
            var t = Time.time + m_Phase;
            transform.position += Vector3.up * (m_Speed * Time.deltaTime);
            m_Body.localPosition = new Vector3(Mathf.Sin(t * 0.5f) * 0.12f, 0f, Mathf.Cos(t * 0.4f) * 0.08f);
            m_Body.localRotation = Quaternion.Euler(Mathf.Sin(t * 0.6f) * 4f, t * 12f, Mathf.Cos(t * 0.5f) * 4f);
            // The flame inside flickers.
            m_Block.SetFloat("_Glow", m_Glow * (0.85f + 0.15f * Mathf.PerlinNoise(t * 3f, m_Phase)));
            m_Renderer.SetPropertyBlock(m_Block);
            if (transform.position.y > 9f || (m_FlyingAway && transform.position.y > 5f))
                Destroy(gameObject);
        }
    }
}
