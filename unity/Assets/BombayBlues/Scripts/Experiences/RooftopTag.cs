using System.Collections;
using BombayBlues.UI;
using CardboardXR.Demos;
using CardboardXR.Interaction;
using CardboardXR.Stereo;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace BombayBlues.Experiences
{
    // Player position changes only while opaque. Head pose and rotation always remain the user's.
    public sealed class RooftopTag : Demo
    {
        const float Gap = 2.65f, EyeAboveRoof = 1.45f;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly Color Concrete = new Color(.19f,.23f,.31f);
        static readonly Color Rail = new Color(.33f,.39f,.48f);
        static readonly Color Reachable = new Color(.23f,.77f,.71f);
        static readonly Color Selected = new Color(.97f,.65f,.2f);
        static readonly Color Inactive = new Color(.31f,.37f,.42f);
        static readonly Color Runner = new Color(.99f,.32f,.48f);

        [SerializeField] Material m_SolidMaterial;
        [SerializeField] Material m_RoofMaterial;
        [SerializeField] bool m_HideAndSeek;
        readonly RooftopHideRound hide = new RooftopHideRound();
        int hideLayout = -1;
        bool paused, menuOpen, endurance, usedPad;
        int menuIndex;
        BBButton modeButton, homeButton;
        RectTransform playHud;
        TMP_Text playStatus, playHint;
        const string ResumeText = "Resume";
        int Stage => m_HideAndSeek ? hide.Stage : round.Stage;
        string BestKey => m_HideAndSeek ? "bb.rooftop.seek.endurance.v1" : "bb.rooftop.tag.endurance.v1";
        int Player => m_HideAndSeek ? hide.Player : round.Player;
        int Score => m_HideAndSeek ? hide.Found : round.Tags;
        bool Active => m_HideAndSeek ? hide.Active : round.Active;
        bool Won => m_HideAndSeek ? hide.Won : round.Won;
        float TimeLeft => m_HideAndSeek ? hide.TimeLeft : round.TimeLeft;
        bool CanHop(int cell) => m_HideAndSeek ? hide.CanHop(cell) : round.CanHop(cell);
        readonly RooftopTagRound round = new RooftopTagRound();
        readonly MeshRenderer[] markers = new MeshRenderer[RooftopTagRound.Cells];
        MaterialPropertyBlock blockCache;
        MaterialPropertyBlock block => blockCache ??= new MaterialPropertyBlock();
        CoreServices core;
        Transform arena, runner; Mesh landingMark;
        ScreenFade blink;
        RectTransform panel;
        BBButton replay;
        TMP_Text headline, guidance, map;
        Quaternion axes;
        Vector3 origin;
        bool inTransit, closing, focused = true, started;
        int padTarget = -1, lastPick = -2, lastPlayer = -1, lastRunner = -1, lastTags = -1, lastTime = -1;
        bool lastActive;
        string lastCue;

        public override void OnDemoEnter(CoreServices services)
        {
            core = services;
            axes = Quaternion.Euler(0f, core.Head.eulerAngles.y, 0f);
            origin = core.Head.position - Vector3.up * EyeAboveRoof;
            var source = core.Head.Find("Screen Fade");
            if (source != null && source.TryGetComponent(out ScreenFade sourceFade))
            {
                blink = Instantiate(sourceFade, core.Head, false);
                blink.name = "Rooftop blink";
                blink.Alpha = 0f;
                foreach (var c in blink.GetComponentsInChildren<Collider>()) c.enabled = false;
            }
            BuildArena();
            BuildPanel();
            UpdateMenu();
            PlaceArena();
            Paint(-1);
            if (blink == null || m_SolidMaterial == null)
            {
                headline.text = "Practice unavailable";
                guidance.text = "The comfort fade or rooftop materials are missing.";
                replay.Interactable = false;
            }
            Debug.Log("[RooftopTag] Offline practice opened");
        }

        static Vector3 Cell(int n) => new Vector3((n % 3 - 1) * Gap, 0f, (n / 3 - 1) * Gap);

        void BuildArena()
        {
            arena = new GameObject("Nine roofs").transform;
            arena.SetParent(transform, false);
            if (m_SolidMaterial == null) return;
            landingMark = BuildLandingMark();
            for (int i = 0; i < markers.Length; i++)
            {
                var p = Cell(i);
                var skin = i % 3 == 1 ? new Color(.28f,.27f,.30f) : new Color(.23f,.28f,.33f);
                float height = 5.25f + .35f * (i % 3);
                Shape(PrimitiveType.Cube, "Apartment block", arena, p + Vector3.down * (height*.5f+.09f), new Vector3(2.14f,height,2.14f),skin,m_RoofMaterial);
                Shape(PrimitiveType.Cube, "Roof rim", arena, p + Vector3.down * .11f, new Vector3(2.25f,.22f,2.25f), new Color(.39f,.43f,.50f), m_RoofMaterial);
                Shape(PrimitiveType.Cube, "Rear rail", arena, p + new Vector3(0,.19f,1.04f), new Vector3(2.08f,.38f,.11f), new Color(.43f,.29f,.27f), m_RoofMaterial);
                Shape(PrimitiveType.Cube, "Vent", arena, p + new Vector3(.77f,.17f,-.70f), new Vector3(.30f,.34f,.30f), Concrete);
                var pad = new GameObject("Landing mark " + (i+1));
                pad.transform.SetParent(arena,false);
                pad.transform.localPosition = p + Vector3.up*.014f;
                pad.AddComponent<MeshFilter>().sharedMesh = landingMark;
                var marker = pad.AddComponent<MeshRenderer>();
                marker.sharedMaterial = m_SolidMaterial;
                marker.shadowCastingMode = ShadowCastingMode.Off;
                marker.receiveShadows = false;
                Tint(marker,Inactive);
                var hit = pad.AddComponent<BoxCollider>();
                hit.center = Vector3.up*.046f;
                hit.size = new Vector3(1.30f,.28f,1.30f);
                var button = marker.gameObject.AddComponent<Ledge>();
                button.Game = this;
                button.Cell = i;
                markers[i] = marker;
            }
            RooftopDressing.Build(arena, m_SolidMaterial, Gap, m_HideAndSeek);
            runner = new GameObject("Practice runner").transform;
            runner.SetParent(arena, false);
            Shape(PrimitiveType.Capsule,"Runner coat",runner,new Vector3(0f,.61f,0f),new Vector3(.45f,.54f,.45f),Runner);
            var ink = new Color(.18f,.16f,.26f);
            for (int side = -1; side <= 1; side += 2)
            {
                var sleeve = Shape(PrimitiveType.Capsule,"Runner sleeve",runner,new Vector3(side*.23f,.70f,.035f),new Vector3(.15f,.31f,.16f),Runner);
                sleeve.transform.localRotation = Quaternion.Euler(side*18f,0f,side*22f);
                Shape(PrimitiveType.Capsule,"Runner trouser",runner,new Vector3(side*.105f,.28f,0f),new Vector3(.17f,.27f,.18f),ink);
                Shape(PrimitiveType.Cube,"Runner shoe",runner,new Vector3(side*.107f,.07f,.06f),new Vector3(.19f,.10f,.27f),Selected);
            }
            Shape(PrimitiveType.Sphere,"Runner head",runner,new Vector3(0f,1.085f,0f),new Vector3(.35f,.39f,.35f),new Color(.70f,.46f,.36f));
            Shape(PrimitiveType.Sphere,"Runner cap",runner,new Vector3(0f,1.20f,0f),new Vector3(.38f,.23f,.38f),Selected);
            Shape(PrimitiveType.Cube,"Runner cap brim",runner,new Vector3(0f,1.16f,.14f),new Vector3(.27f,.046f,.23f),Selected);
        }

        // Low-profile route paint. Its shared mesh doesn't collide with the player or add visual parallax.
        static Mesh BuildLandingMark()
        {
            const int segments = 32;
            var v = new Vector3[(segments+1)*2];
            var tris = new int[segments*6];
            for (int i=0; i<=segments; i++)
            {
                float angle = 2f*Mathf.PI*i/segments;
                var direction = new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                v[2*i] = direction*.37f;
                v[2*i+1] = direction*.29f;
                if(i==segments) continue;
                int t=i*6, o=2*i;
                tris[t]=o;tris[t+1]=o+1;tris[t+2]=o+2;
                tris[t+3]=o+2;tris[t+4]=o+1;tris[t+5]=o+3;
            }
            var mesh = new Mesh { name = "Painted roof landing ring", vertices = v, triangles = tris };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        MeshRenderer Shape(PrimitiveType kind, string label, Transform parent, Vector3 p, Vector3 scale, Color color, Material surface = null)
        {
            var go = GameObject.CreatePrimitive(kind);
            go.name = label;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = p;
            go.transform.localScale = scale;
            if (go.TryGetComponent(out Collider collider))
            {
                collider.enabled = false;
                if (Application.isPlaying) Destroy(collider);
                else DestroyImmediate(collider);
            }
            var mesh = go.GetComponent<MeshRenderer>();
            mesh.sharedMaterial = surface != null ? surface : m_SolidMaterial;
            mesh.shadowCastingMode = ShadowCastingMode.Off;
            mesh.receiveShadows = false;
            Tint(mesh, color);
            return mesh;
        }

        void Tint(MeshRenderer mesh, Color color)
        {
            if (mesh == null) return;
            block.SetColor(BaseColor,color);
            mesh.SetPropertyBlock(block);
        }

        void BuildPanel()
        {
            panel = BB.Canvas("Rooftop control card", transform, new Vector2(550,225), 2.05f, BBTheme.Surface);
            panel.gameObject.AddComponent<GazeCanvas>();
            // The floating card stays above ledges; it never rides the head or tracks gaze.
            panel.SetPositionAndRotation(origin + Vector3.up * (EyeAboveRoof + .45f) + axes * (Vector3.forward * 2.05f), axes);
            headline = BB.Text("Round",panel,m_HideAndSeek ? "ROOFTOP HIDE & SEEK" : "ROOFTOP TAG",BBTheme.Type.Headline,new Vector2(0,73),new Vector2(500,34),BBTheme.AccentText);
            guidance = BB.Text("Controls",panel,"Gamepad: stick or D-pad, then A. Or look at a ledge and tap.",BBTheme.Type.Body,new Vector2(0,34),new Vector2(500,38),BBTheme.OnSurface);
            map = BB.Text("Runner direction",panel,"Local practice · No online players",BBTheme.Type.Body,new Vector2(0,-5),new Vector2(500,30),BBTheme.OnSurfaceVariant);
            replay = BB.Button("Primary action",panel,"Start",BBButton.Variant.Filled,new Vector2(-170,-70),Primary,width:154f);
            modeButton = BB.Button("Mode or restart",panel,"Classic",BBButton.Variant.Outlined,new Vector2(0,-70),SelectMode,width:154f);
            homeButton = BB.Button("Go Home",panel,"Home",BBButton.Variant.Outlined,new Vector2(170,-70),Leave,"home",154f);
            playHud = BB.Canvas("Compact play HUD",transform,new Vector2(330,118),2.05f);
            playHud.gameObject.AddComponent<GazeCanvas>();
            playHud.SetPositionAndRotation(origin + Vector3.up * (EyeAboveRoof + .63f) + axes * (Vector3.forward * 2.05f), axes);
            var statusPill = BB.Surface("Score pill",playHud,new Vector2(0,38),new Vector2(294,48),BBTheme.Surface,BBTheme.k_ShapeFull).rectTransform;
            playStatus = BB.Text("Score",statusPill,"",BBTheme.Type.Headline,Vector2.zero,new Vector2(286,46),BBTheme.OnSurface);
            playHint = BB.Text("Momentary hint",playHud,"",BBTheme.Type.Callout,new Vector2(0,-4),new Vector2(325,30),BBTheme.OnSurface);
            BB.Button("Pause round",playHud,"Pause",BBButton.Variant.Text,new Vector2(0,-43),Pause,width:114f);
        }

        void PlaceArena()
        {
            arena.SetPositionAndRotation(origin - axes * Cell(Player), axes);
            if (runner != null)
            {
                runner.localPosition = Cell(round.Bot);
                runner.gameObject.SetActive(!m_HideAndSeek && Active);
            }
        }

        void Primary()
        {
            if (menuOpen) Resume();
            else StartRound();
        }

        void SelectMode()
        {
            if (menuOpen) { StartRound(restart:true); return; }
            if (Active) return;
            endurance = !endurance;
            UpdateMenu();
            lastTags = -1;
            Paint(-1);
        }

        void Pause() => OpenPause("Your timer is stopped.");

        void OpenPause(string reason)
        {
            if (core == null || closing || !Active || menuOpen) return;
            menuOpen = true;
            padTarget = -1;
            menuIndex = 0;
            UpdateMenu(reason);
        }

        void Resume()
        {
            if (!menuOpen || !focused || paused || closing) return;
            menuOpen = false;
            usedPad = false;
            UpdateMenu();
            lastTags = -1;
            Paint(-1);
        }

        void UpdateMenu(string reason = null)
        {
            if (panel == null || playHud == null) return;
            bool playing = Active && !menuOpen;
            if (panel.gameObject.activeSelf == playing) panel.gameObject.SetActive(!playing);
            if (playHud.gameObject.activeSelf != playing) playHud.gameObject.SetActive(playing);
            replay.Text = menuOpen ? ResumeText : started ? "Try again" : "Start";
            modeButton.Text = menuOpen ? "Restart" : endurance ? "Endurance" : "Classic";
            replay.Interactable = !inTransit && blink != null && m_SolidMaterial != null;
            modeButton.Interactable = !inTransit && blink != null && m_SolidMaterial != null;
            replay.Selected = menuIndex == 0;
            modeButton.Selected = menuIndex == 1;
            homeButton.Selected = menuIndex == 2;
            if (menuOpen)
            {
                headline.text = "Paused";
                guidance.text = reason ?? "Your timer is stopped.";
                map.text = "Resume when you are ready.";
            }
            else if (!Active)
                guidance.text = endurance ? "Chain rounds. Every success adds time." : "Aim at a ledge and tap, or use the stick and A.";
        }

        void StartRound(bool restart = false)
        {
            if (core == null || inTransit || closing || (!focused || paused) || blink == null || m_SolidMaterial == null || (Active && !restart)) return;
            StartCoroutine(ResetBehindFade());
        }

        IEnumerator ResetBehindFade()
        {
            inTransit = true;
            yield return blink.FadeTo(1f,.10f);
            if (m_HideAndSeek) { hideLayout=(hideLayout+1)%RooftopHideRound.LayoutCount; hide.Start(hideLayout,endurance); }
            else round.Start(endurance);
            menuOpen = false;
            started = true;
            padTarget = -1;
            PlaceArena();
            UpdateMenu();
            Paint(-1);
            yield return blink.FadeTo(0f,.14f);
            inTransit = false;
            UpdateMenu();
        }

        void TryHop(int cell)
        {
            if (core == null || blink == null || inTransit || closing || (!focused || paused) || menuOpen || !CanHop(cell)) return;
            StartCoroutine(HopBehindFade(cell));
        }

        IEnumerator HopBehindFade(int cell)
        {
            inTransit = true;
            yield return blink.FadeTo(1f,.10f);
            if (m_HideAndSeek ? hide.Hop(cell) : round.Hop(cell))
            {
                padTarget = -1;
                PlaceArena();
                if (!Active) UpdateMenu();
                Paint(-1);
            }
            yield return blink.FadeTo(0f,.14f);
            inTransit = false;
        }

        void Update()
        {
            if (core == null || closing || inTransit || (!focused || paused) || m_SolidMaterial == null || blink == null) return;
            if (CardboardXR.Interaction.GazePointer.SystemInputActive) return;
            var pad = Gamepad.current;
            var keyboard = Keyboard.current;
            int gaze = GazeLedge();
            bool confirm = (pad != null && pad.buttonSouth.wasPressedThisFrame) || (keyboard != null && keyboard.enterKey.wasPressedThisFrame);
            bool back = (pad != null && (pad.buttonEast.wasPressedThisFrame || pad.startButton.wasPressedThisFrame)) ||
                (keyboard != null && keyboard.escapeKey.wasPressedThisFrame);
            if (Active && !menuOpen && usedPad && pad == null)
            {
                OpenPause("Gamepad disconnected. Reconnect or use the viewer button.");
                return;
            }
            if (back)
            {
                if (menuOpen) Resume();
                else if (Active) Pause();
                else Leave();
                return;
            }
            if (menuOpen || !Active)
            {
                int dir = 0;
                if ((pad != null && (pad.dpad.right.wasPressedThisFrame || pad.dpad.down.wasPressedThisFrame)) ||
                    (keyboard != null && keyboard.rightArrowKey.wasPressedThisFrame)) dir=1;
                if ((pad != null && (pad.dpad.left.wasPressedThisFrame || pad.dpad.up.wasPressedThisFrame)) ||
                    (keyboard != null && keyboard.leftArrowKey.wasPressedThisFrame)) dir=-1;
                if (dir != 0) { menuIndex=(menuIndex+dir+3)%3; UpdateMenu(); }
                if (pad != null && pad.buttonWest.wasPressedThisFrame && !Active) SelectMode();
                if (confirm)
                {
                    if (pad != null && pad.buttonSouth.wasPressedThisFrame) usedPad=true;
                    if (menuIndex==1) SelectMode();
                    else if (menuIndex==2) Leave();
                    else Primary();
                }
                return;
            }
            int movement = Direction(pad,keyboard);
            if (movement != -2) padTarget = movement;
            int pick = CanHop(padTarget) ? padTarget : gaze;
            if (confirm && CanHop(pick))
            {
                if (pad != null && pad.buttonSouth.wasPressedThisFrame) usedPad=true;
                TryHop(pick);
                return;
            }
            int oldBot = round.Bot;
            bool wasActive = Active;
            float delta = Mathf.Min(Time.unscaledDeltaTime,.15f);
            if (m_HideAndSeek) hide.Tick(delta); else round.Tick(delta);
            if (oldBot != round.Bot || wasActive != Active) PlaceArena();
            if (wasActive && !Active) UpdateMenu();
            Paint(pick);
        }

        int GazeLedge()
        {
            var target = core.Gaze != null ? core.Gaze.Target : null;
            if (target != null && target.TryGetComponent(out Ledge ledge) && ledge.Game == this && CanHop(ledge.Cell))
                return ledge.Cell;
            return -1;
        }

        int Direction(Gamepad pad, Keyboard kb)
        {
            Vector2 direction = pad != null ? pad.dpad.ReadValue() : Vector2.zero;
            if (pad != null && direction.sqrMagnitude < .20f) direction = pad.leftStick.ReadValue();
            if (direction.sqrMagnitude < .30f && kb != null)
                direction = new Vector2((kb.rightArrowKey.isPressed?1:0)-(kb.leftArrowKey.isPressed?1:0),
                    (kb.upArrowKey.isPressed?1:0)-(kb.downArrowKey.isPressed?1:0));
            if (direction.sqrMagnitude < .30f) return -2; // no direction update
            var heading = Quaternion.Euler(0, core.Head.eulerAngles.y, 0);
            var gameDirection = Quaternion.Inverse(axes) * (heading * new Vector3(direction.x,0,direction.y));
            return Mathf.Abs(gameDirection.x) > Mathf.Abs(gameDirection.z) ?
                RooftopTagRound.Step(Player, gameDirection.x > 0 ? 1 : -1, 0) :
                RooftopTagRound.Step(Player, 0, gameDirection.z > 0 ? 1 : -1);
        }

        void Paint(int pick)
        {
            int time = Mathf.CeilToInt(TimeLeft);
            string cue = !m_HideAndSeek && Active ? RunnerCue() : "";
            if (pick == lastPick && Player == lastPlayer && round.Bot == lastRunner &&
                Score == lastTags && time == lastTime && Active == lastActive && cue == lastCue) return;
            for (int i=0;i<markers.Length;i++) Tint(markers[i], CanHop(i) ? (i==pick?Selected:Reachable) : m_HideAndSeek && hide.WasFoundAt(i) ? Selected : Inactive);
            if (Active)
            {
                string clock = (time / 60) + ":" + (time % 60).ToString("00");
                string count = (m_HideAndSeek ? "Found " : "Tags ") + Score;
                playStatus.text = endurance ? count + "  ·  Stage " + Stage + "  ·  " + clock :
                    count + " / " + RooftopTagRound.Goal + "  ·  " + clock;
                playHint.text = m_HideAndSeek ? (hide.LastMoveFound ? "Found one" : hide.Nearby ? "Hider nearby" : "Try another roof") : cue;
            }
            else if (started)
            {
                headline.text = Won ? (m_HideAndSeek ? "Found all three!" : "All three tags!") : "Time up";
                if (endurance)
                {
                    int best = Mathf.Max(Score, PlayerPrefs.GetInt(BestKey,0));
                    PlayerPrefs.SetInt(BestKey,best);
                    map.text = "Score " + Score + "  ·  Personal best " + best;
                }
                else map.text = "Local practice: " + Score + (m_HideAndSeek ? " found" : " tags");
            }
            lastPick=pick; lastPlayer=Player; lastRunner=round.Bot;
            lastTags=Score; lastTime=time; lastActive=Active; lastCue=cue;
        }

        string RunnerCue()
        {
            var toRunner = axes * (Cell(round.Bot) - Cell(Player));
            var heading = core == null ? axes : Quaternion.Euler(0,core.Head.eulerAngles.y,0);
            var local = Quaternion.Inverse(heading) * toRunner;
            var angle = Mathf.Atan2(local.x,local.z) * Mathf.Rad2Deg;
            if (Mathf.Abs(angle) <= 45f) return "Pink runner ahead";
            if (Mathf.Abs(angle) >= 135f) return "Pink runner behind you";
            return angle > 0f ? "Pink runner to your right" : "Pink runner to your left";
        }

#if UNITY_EDITOR
        // Render the same geometry and UI as play, not a concept backdrop. This never simulates a device or counts as input proof.
        public void PrepareEditorVisualState(string state)
        {
            axes = Quaternion.identity;
            origin = Vector3.down * EyeAboveRoof;
            BuildArena();
            BuildPanel();
            PlaceArena();
            if (state != "Ready")
            {
                if (m_HideAndSeek) hide.Start(0); else round.Start();
                if (m_HideAndSeek) hide.Hop(1);
                else { round.Hop(1); round.Hop(0); }
                started = true;
                menuOpen = state == "Pause";
                PlaceArena();
            }
            UpdateMenu();
            // The controls' appearance is visual evidence only. No input hooks run in this editor capture.
            replay.Interactable = true;
            modeButton.Interactable = true;
            homeButton.Interactable = true;
            Paint(-1);
            Canvas.ForceUpdateCanvases();
        }
#endif

        void Leave()
        {
            if (core == null || closing) return;
            closing = true;
            core.Demos.ExitToLobby();
        }

        void OnApplicationFocus(bool value)
        {
            focused = value;
            if (!value) OpenPause("Session interrupted. Resume when ready.");
        }

        void OnApplicationPause(bool value)
        {
            paused = value;
            if (value) OpenPause("Session paused. Resume when ready.");
        }

        public override void OnDemoExit(CoreServices services) => StopPreview();
        void OnDestroy() => StopPreview();

        void StopPreview()
        {
            StopAllCoroutines();
            if (blink != null)
            {
                blink.Alpha = 0f;
                Destroy(blink.gameObject);
            }
            blink = null;
            if(landingMark != null)
            {
                if(Application.isPlaying) Destroy(landingMark);
                else DestroyImmediate(landingMark);
                landingMark = null;
            }
            core = null;
        }

        sealed class Ledge : MonoBehaviour, IPointerClickHandler
        {
            public RooftopTag Game;
            public int Cell;
            public void OnPointerClick(PointerEventData data) => Game?.TryHop(Cell);
        }
    }
}
