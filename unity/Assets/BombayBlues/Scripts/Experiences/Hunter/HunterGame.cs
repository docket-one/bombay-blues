using System;
using System.Collections.Generic;
using BombayBlues.Input;
using BombayBlues.Platform;
using BombayBlues.UI;
using CardboardXR.Demos;
using CardboardXR.Interaction;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;
using Cue = BombayBlues.Experiences.HunterMatch.Cue;
using Phase = BombayBlues.Experiences.HunterMatch.Phase;

namespace BombayBlues.Experiences
{
    // Hunter Inbound as you play it: your eyes are in your body's head, and you go where it goes. The building stands still
    // and you are carried through it, because everything in it is solid. Rules: HunterMatch. Controls: HunterHands.
    public sealed partial class HunterGame : Demo, IDeskGame
    {
        enum Mode { Trailer, Menu, You, Settings, Controls, Playing, Paused, Done }

        const string k_Seen = "bb.hunter.trailer", k_Edges = "bb.hunter.edges", k_Turning = "bb.hunter.turning", k_Calm = "bb.hunter.calm", k_Rivals = "bb.hunter.rivals", k_Subtitles = "bb.hunter.subtitles",
            k_Monkeys = "bb.hunter.monkeys", k_Monsters = "bb.hunter.monsters", k_Mic = "bb.hunter.mic";
        // Beginners start here: 5.3 m/s for everybody, instead of 9.6.
        const float k_Slowly = 0.55f;

        [SerializeField] Transform m_World;
        [SerializeField] HunterPlace[] m_Places;
        [SerializeField] HunterCast m_Cast;
        [SerializeField] HunterSound m_Sound;
        [SerializeField] VideoClip m_Trailer;
        [SerializeField] Material m_Shade;
        [SerializeField] Renderer m_Vignette;
        [SerializeField] HunterMic m_Mic;
        [SerializeField] Shader m_OverText, m_OverShape;

        readonly HunterHands m_Hands = new();
        CoreServices m_Core;
        HunterSave m_Save;
        HunterMatch m_Match;
        Mode m_Mode, m_Behind;
        Transform m_Rig, m_HeadWas;
        Vector3 m_Eye;
        float m_Yaw, m_Dark, m_Fear, m_Chased, m_Ended, m_Narrow, m_Turning_, m_Heard;
        bool m_Learning, m_Counted, m_WasBusy, m_Arrive;
        MaterialPropertyBlock m_Block;

        public HunterMatch Match => m_Match;
        public bool Choosing => m_Mode is not (Mode.Playing or Mode.Trailer);
        bool IDeskGame.OwnKeys => true;
        bool IDeskGame.Drives => false;
        bool IDeskGame.Turns => true;

        static int Set(string key, int usual, int most) => Mathf.Clamp(PlayerPrefs.GetInt(key, usual), 0, most);
        static int Edges => Set(k_Edges, 1, 2);
        static bool Smooth => Set(k_Turning, 0, 1) == 1;
        static bool Calm => Set(k_Calm, 1, 1) == 1;
        static int Rivals => Set(k_Rivals, 1, 2);
        static bool Subtitles => Set(k_Subtitles, 1, 1) == 1;
        static int Monkeys => Mathf.Clamp(PlayerPrefs.GetInt(k_Monkeys, 5), 3, 10);
        static int Monsters => Set(k_Monsters, 0, 3);
        static bool Mic => Set(k_Mic, 0, 1) == 1;

        HunterPlace Place => m_Places[Night ? (m_Save.Night - 1) / HunterMatch.Each : m_Save.Place];
        bool Night => (HunterMode)m_Save.Mode == HunterMode.NightShift && !m_Learning;

        // ---- Arriving and leaving ----

        public override void OnDemoEnter(CoreServices core)
        {
            m_Core = core;
            m_Save = HunterSave.Load();
            HunterBlood.Shown = HunterBlood.Shown;
            // Your head hangs in a frame that the game carries: whatever moves your head goes on moving it inside that.
            m_Rig = new GameObject("Hunter frame").transform;
            SceneManager.MoveGameObjectToScene(m_Rig.gameObject, core.Head.gameObject.scene);
            m_HeadWas = core.Head.parent;
            core.Head.SetParent(m_Rig, false);
            m_Vignette.transform.SetParent(m_Rig, false);
            m_Hands.Listen();
            Obey();
            BuildMenu();
            BuildHud();
            Go(Place);
            Stand();
#if UNITY_STANDALONE
            // On a PC, "Hunter Inbound.exe" -as Grinner -place 2: straight into a hunt as that monster, in that building.
            var asked = Environment.GetCommandLineArgs();
            string Asked(string name) => Array.IndexOf(asked, name) is var i && i >= 0 && i + 1 < asked.Length ? asked[i + 1] : null;
            if (Array.IndexOf(HunterCast.Monsters, Asked("-as")) >= 0)
            {
                (m_Save.Mode, m_Save.Side, m_Save.Kind) = ((int)HunterMode.Hunt, (int)HunterSide.Monster, Asked("-as"));
                m_Save.Place = int.TryParse(Asked("-place"), out var which) ? Mathf.Clamp(which, 0, m_Places.Length - 1) : m_Save.Place;
                Go(Place);
                Play();
                return;
            }
#endif
#if DEVELOPMENT_BUILD
            if (CardboardXR.Hands.HandFootage.Replays)
            {
                Play();
                return;
            }
#endif
            if (m_Trailer != null && PlayerPrefs.GetInt(k_Seen, 0) == 0)
                PlayTrailer();
            else
                Show(Mode.Menu);
        }

        public override void OnDemoExit(CoreServices core)
        {
            Keep();
            StopTrailer();
            m_Match?.End();
            m_Match = null;
            m_Hands.Deaf();
            BBHandEvents.InGame = CardboardXR.Stereo.PowerBudget.HandsFirst = false;
            m_Sound.Silence();
            Shader.SetGlobalFloat("_BBEnvDim", 0f);
            Shader.SetGlobalVector("_HunterView", Vector4.zero);
            Shader.SetGlobalFloat("_HunterGlass", 0f);
            if (m_Rig != null)
            {
                core.Head.SetParent(m_HeadWas, false);
                if (core.HandTracker != null)
                    core.HandTracker.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                m_Vignette.transform.SetParent(transform, false);
                foreach (var canvas in new[] { m_Menu, m_Hud, m_Screen })
                    canvas.SetParent(transform, false);
                Destroy(m_Rig.gameObject);
            }
            m_Core = null;
        }

        void OnApplicationPause(bool paused)
        {
            if (!paused || m_Core == null)
                return;
            Keep();
            if (m_Mode == Mode.Playing)
                Show(Mode.Paused);
        }

        void Obey()
        {
            m_Hands.Smooth = Smooth;
            m_Mic.On = Mic;
        }

        void Go(HunterPlace place)
        {
            if (place.gameObject.activeSelf)
                return;
            foreach (var other in m_Places)
                other.gameObject.SetActive(false);
            place.gameObject.SetActive(true);
            m_Sound.Air(place.Air);
            HunterBlood.Now?.Clear();
        }

        // What you earned so far, whether or not the round is over; once.
        void Keep()
        {
            if (m_Match?.You is not { } you || m_Counted || m_Learning || m_Match.Rule.Mode == HunterMode.FreePlay)
                return;
            m_Counted = true;
            m_Save.Points += Mathf.RoundToInt(you.Points);
            (m_Save.Catches, m_Save.Escapes, m_Save.Rounds) = (m_Save.Catches + you.Catches, m_Save.Escapes + you.Escapes, m_Save.Rounds + 1);
            m_Save.Waited = you.Chosen ? 0 : m_Save.Waited + 1;
            if (m_Match.Now == Phase.Over && m_Match.Won)
            {
                m_Save.Won++;
                if (m_Match.Rule.Mode == HunterMode.NightShift)
                    m_Save.GotOut(m_Match.Rule.Night);
            }
            m_Save.Keep();
        }

        // ---- A round ----

        void Play(bool learn = false)
        {
            (m_Learning, m_Lesson) = (learn, 0);
            Clear();
            Go(learn ? m_Places[0] : Place);
            var mode = learn ? HunterMode.FreePlay : (HunterMode)m_Save.Mode;
            m_Match = new HunterMatch(learn ? m_Places[0] : Place, m_Cast, m_World, new HunterMatch.Rules
            {
                Mode = mode, You = (HunterSide)m_Save.Side, Kind = m_Save.Kind, Power = (HunterPower)m_Save.Power, Fur = m_Save.Fur, Waited = m_Save.Waited, Night = m_Save.Night,
                Monkeys = learn ? 1 : mode == HunterMode.FreePlay ? Mathf.Min(Monkeys, 6) : Monkeys, Monsters = Monsters, Clever = Rivals * 0.5f, Speed = Calm || learn ? k_Slowly : 1f,
            }, Environment.TickCount);
            m_Match.Heard += OnHeard;
            m_Match.Said += text => Say(text, 3f);
            (m_Counted, m_Ended, m_WasBusy, m_Arrive, m_Chased, m_Fear) = (false, 0f, false, true, 0f, 0f);
            foreach (var actor in m_Actors)
                actor.Body.gameObject.SetActive(false);
            Show(Mode.Playing);
            if (learn)
                Teach();
            else if (mode == HunterMode.NightShift)
                Say($"Night {m_Save.Night}. Find {m_Match.Need} {Place.Pieces}", 4f);
        }

        void Clear()
        {
            m_Match?.End();
            m_Match = null;
            m_Sound.Quiet();
        }

        void OnHeard(Cue cue, Vector3 at, float force, HunterPlayer by)
        {
            m_Sound.Play(cue, at, force, by, m_Core.Head.position);
            Subtitle(cue, at, by);
            // Coming for you, it is felt.
            if (cue == Cue.Thump && by?.You != true && force > 0.4f && Vector3.Distance(at, m_Core.Head.position) < 9f)
                Haptics.Tick();
            if (m_Learning && by?.You == true)
                Did(cue);
        }

        void Update()
        {
            if (m_Core == null)
                return;
            var dt = Mathf.Min(Time.deltaTime, 0.05f);
            var system = GazePointer.SystemInputActive;
            if (!system)
                Press();
            if (m_Core == null)
                return;
            if (m_Mode == Mode.Playing)
            {
                if (system)
                    Show(Mode.Paused);
                else
                    Round(dt);
            }
            if (m_Core == null)
                return;
            if (m_Match == null)
                Idle(dt);
            Watch(dt, m_Mode == Mode.Playing);
            Paint();
            Hud(dt);
            m_Sound.Mix(m_Mode == Mode.Playing ? m_Fear : 0f, m_Mode == Mode.Trailer ? 0f : m_Mode == Mode.Playing ? 0.55f : 0.8f, m_Mode != Mode.Playing, system, m_Core.Head.position, dt);
        }

        void Round(float dt)
        {
            var ask = m_Hands.Read(m_Core.Head, m_Rig, m_Match, dt);
            if (m_Hands.Pause)
            {
                Show(Mode.Paused);
                return;
            }
            m_Higher -= dt;
            if (m_Hands.Low >= 3 && m_Higher <= 0f)
            {
                Say("Hold your hand a little higher", 2.4f);
                m_Higher = 25f;
                m_Hands.Told();
            }
            m_Yaw += m_Hands.Turned;
            m_Turning_ = Mathf.Max(0f, m_Turning_ - dt * 3f);
            if (m_Hands.Turned != 0f)
                m_Turning_ = Smooth ? 0.5f : 0.8f;
            Speak(dt);
            m_Match.Step(dt, ask);
            var you = m_Match.You;
            Afraid(you, dt);
            m_Sound.Music(m_Chased > 0f ? HunterSound.Song.Tense : HunterSound.Song.Calm);
            if (m_Learning)
                Learn(dt);
            if (m_Match == null)
                return;         // learned, and back at the menu
            if (m_Match.Now != Phase.Over)
                return;
            // A breath to see how it ended.
            if (m_Ended == 0f)
            {
                Say(m_Match.Won ? "You won" : m_Match.MonkeysWon ? "The monkeys got away" : m_Match.Rule.Mode == HunterMode.NightShift ? "Nobody got out" : "Nobody is left", 3f);
                m_Sound.Tell(m_Match.Won ? "win" : "lose");
            }
            m_Ended += dt;
            if (m_Ended < 2.6f)
                return;
            m_Before = m_Save.Points;
            Keep();
            m_Sound.Music(m_Match.Won ? HunterSound.Song.Won : HunterSound.Song.Menu);
            Show(Mode.Done);
        }

        int m_Before;
        // Seconds until it may be said again.
        float m_Higher;

        // How near it is, for your heart and the music.
        void Afraid(HunterPlayer you, float dt)
        {
            var near = 99f;
            foreach (var other in m_Match.Players)
                if (other != you && (you.Hunts ? other.Prey : other.IsBeast) && !other.Life.Dead)
                    near = Mathf.Min(near, Vector3.Distance(other.At, you.At));
            var fear = m_Match.Now != Phase.Play || you.Ghost || you.Safe ? 0f : you.Mover.Now == HunterMover.State.Held ? 1f : Mathf.Clamp01((15f - near) / 12f);
            if (you.Hunts)
                fear *= 0.5f;
            m_Fear = Mathf.MoveTowards(m_Fear, fear, dt * (fear > m_Fear ? 2f : 0.4f));
            // The chase goes on a little after it has lost you.
            m_Chased = m_Fear > (you.Hunts ? 0.28f : 0.5f) ? 5f : m_Chased - dt;
        }

        // Your own voice, if you let it: your mouth moves with it, and what hunts you hears it too.
        void Speak(float dt)
        {
            var you = m_Match.You;
            if (!m_Mic.On || you.Ghost)
                return;
            m_Mic.Monster = you.IsBeast;
            var mouth = m_Mic.Voice.Now;
            you.Mover.Body.Face.Mouth = mouth;
            m_Heard -= dt;
            if (mouth.Loud < 0.35f || m_Heard > 0f || you.Hunts)
                return;
            m_Heard = 0.5f;
            m_Match.Hear(you.At, Mathf.Lerp(6f, 20f, mouth.Loud), you);
        }

        // ---- Your eyes ----

        void Face(float yaw) => m_Yaw = yaw - m_Core.Head.localEulerAngles.y;

        // Somebody who looks at a menu looks at the menu, wherever their body faced.
        float Level => m_Core.Head.localEulerAngles.y;

        void Watch(float dt, bool moving)
        {
            var goal = m_Match == null ? m_Standing : m_Eye;
            var speed = 0f;
            if (m_Match != null)
            {
                var you = m_Match.You;
                var life = you.Life;
                if (!life.Dead)
                    life.SeenFrom(you.Mover.Body.EyesAt + Vector3.up * 0.02f);
                goal = life.Dead ? life.View(you.Mover.Yaw) : you.Mover.Body.EyesAt + Vector3.up * 0.02f;
                speed = you.Mover.Speed.magnitude;
                life.Colour();
                // Taken: you see who by. It is a cut, not a swing, and dark for a blink.
                if (you.Busy && !m_WasBusy && Taker(you) is { } by)
                {
                    var toward = Mathf.Atan2(by.At.x - you.At.x, by.At.z - you.At.z) * Mathf.Rad2Deg;
                    if (Mathf.Abs(Mathf.DeltaAngle(m_Yaw + Level, toward)) > 35f)
                    {
                        Face(toward);
                        m_Turning_ = 1f;
                    }
                }
                m_WasBusy = you.Busy;
                if (you.Safe)
                    goal = m_Eye;
            }
            else
                Shader.SetGlobalVector("_HunterView", Vector4.zero);
            var jumped = (goal - m_Eye).magnitude > 2.4f;
            if (jumped || m_Arrive)
            {
                m_Eye = goal;
                Face(m_Match == null ? 0f : m_Match.You.Mover.Yaw);
                (m_Arrive, m_Turning_) = (false, 1f);
            }
            else if (m_Match != null && (m_Match.You.Mover.Now is HunterMover.State.Posed or HunterMover.State.Held or HunterMover.State.Tumble || m_Match.You.Life.Dead))
                m_Eye = Vector3.Lerp(m_Eye, goal, 1f - Mathf.Exp(-9f * dt));
            else
            {
                // Level going, up and down softened: the bounce is felt, not suffered.
                var y = Mathf.Lerp(m_Eye.y, goal.y, 1f - Mathf.Exp(-(Edges switch { 0 => 26f, 1 => 15f, _ => 9f }) * dt));
                m_Eye = new Vector3(goal.x, Mathf.Clamp(y, goal.y - 0.45f, goal.y + 0.45f), goal.z);
            }
            m_Rig.SetPositionAndRotation(m_Eye, Quaternion.Euler(0f, m_Yaw, 0f));
            if (m_Core.HandTracker != null)
                m_Core.HandTracker.transform.SetPositionAndRotation(m_Eye, Quaternion.Euler(0f, m_Yaw, 0f));

            var narrow = !moving || Edges == 0 ? 0f : Mathf.InverseLerp(2.5f, 9f, speed) * (Edges == 1 ? 0.55f : 0.95f);
            m_Narrow = Mathf.MoveTowards(m_Narrow, Mathf.Max(narrow, moving ? m_Turning_ * (Edges == 0 ? 0.4f : 0.9f) : 0f), dt * 3.5f);
            m_Block ??= new MaterialPropertyBlock();
            m_Block.SetFloat("_Strength", m_Narrow);
            m_Vignette.SetPropertyBlock(m_Block);
            m_Dark = m_Match == null ? 0f : m_Match.Dark;
            Shader.SetGlobalFloat("_BBEnvDim", m_Dark);
        }

        HunterPlayer Taker(HunterPlayer you)
        {
            HunterPlayer best = null;
            foreach (var other in m_Match.Players)
                if (other != you && other.Busy && (best == null || (other.At - you.At).sqrMagnitude < (best.At - you.At).sqrMagnitude))
                    best = other;
            return best;
        }

        // ---- What is drawn that isn't a body ----

        readonly List<Transform> m_Shades = new();

        void Paint()
        {
            var ping = m_Match?.Ping ?? default;
            Shader.SetGlobalVector("_HunterPing", new Vector4(ping.At.x, ping.At.y, ping.At.z, ping.Far));
            Shader.SetGlobalFloat("_HunterGlass", ping.Glass);
            HunterBlood.Now?.Draw(m_Core.Head.position);
            var used = 0;
            if (m_Match == null)
                foreach (var actor in m_Actors)
                    Dress(actor, false, ref used);
            else
                foreach (var player in m_Match.Players)
                {
                    if (player.Monkey.Body.gameObject.activeSelf)
                        Dress(player.Monkey, player.You && player.Mover == player.Monkey, ref used, player.Ghost);
                    if (player.Beast != null && player.Beast != player.Monkey && player.Beast.Body.gameObject.activeSelf)
                        Dress(player.Beast, player.You && player.IsBeast, ref used);
                }
            for (var i = used; i < m_Shades.Count; i++)
                m_Shades[i].gameObject.SetActive(false);
        }

        void Dress(HunterMover mover, bool own, ref int used, bool ghost = false)
        {
            var body = mover.Body;
            body.Own = own && !mover.Life.Dead;
            var far = Vector3.Distance(body.Chest, m_Eye) / body.Size;
            body.Detail(own || far < 5f ? 0 : far < 13f ? 1 : 2);
            if (ghost || body.Cells == 0 || far > 22f)
                return;
            for (var j = 0; j < 3; j++)
            {
                var from = j == 0 ? body.Chest : body.Hands[j - 1].At + Vector3.up * 0.1f;
                if (!Physics.Raycast(from, Vector3.down, out var floor, 4f, HunterMover.Solid, QueryTriggerInteraction.Ignore))
                    continue;
                if (used == m_Shades.Count)
                {
                    var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Destroy(quad.GetComponent<Collider>());
                    quad.name = "Shade";
                    quad.transform.SetParent(m_World, false);
                    var drawn = quad.GetComponent<MeshRenderer>();
                    (drawn.sharedMaterial, drawn.shadowCastingMode, drawn.receiveShadows) = (m_Shade, UnityEngine.Rendering.ShadowCastingMode.Off, false);
                    m_Shades.Add(quad.transform);
                }
                var shade = m_Shades[used++];
                shade.gameObject.SetActive(true);
                var high = floor.distance / body.Size;
                shade.SetPositionAndRotation(floor.point + floor.normal * 0.012f, Quaternion.LookRotation(-floor.normal, Vector3.forward));
                shade.localScale = Vector3.one * ((j == 0 ? 1f : 0.42f) * body.Size * (1f + high * 0.35f) * Mathf.Clamp01(j == 0 ? 1.4f - high * 0.32f : 1.15f - high * 1.7f));
            }
        }

        // ---- Behind the menu: you and what you would be, in the building you chose ----

        readonly List<HunterMover> m_Actors = new();
        Vector3 m_Standing;
        string m_Acting;

        void Stand()
        {
            m_Standing = HunterPlace.Floor(Place.Gather + Vector3.back * 3.3f) + Vector3.up * 1.25f;
            var kind = Night ? HunterMatch.Who(m_Save.Night)[0] : m_Save.Kind;
            if (m_Actors.Count == 0 || m_Acting != kind)
            {
                foreach (var actor in m_Actors)
                    Destroy(actor.Body.gameObject);
                m_Actors.Clear();
                foreach (var body in new[] { m_Cast.Monkey(m_Save.Fur, m_World), m_Cast.Monster(kind, m_World) })
                {
                    var mover = new HunterMover(body, m_Standing, 180f);
                    new HunterLife(mover).Directed = true;
                    m_Actors.Add(mover);
                }
                m_Acting = kind;
            }
            HunterCast.Plain(m_Actors[0].Body, m_Save.Fur);
            var floor = m_Standing + Vector3.down * 1.25f;
            m_Actors[0].Put(HunterPlace.Floor(floor + new Vector3(-1.75f, 0f, 1.9f)), 150f);
            m_Actors[1].Put(HunterPlace.Floor(floor + new Vector3(2.25f, 0f, 2.9f)), 210f);
            foreach (var actor in m_Actors)
                actor.Body.gameObject.SetActive(true);
            m_Actors[0].Body.Face.Now = HunterFace.Mood.Happy;
            m_Actors[1].Body.Face.Now = HunterFace.Mood.Hungry;
        }

        void Idle(float dt)
        {
            var eyes = m_Core.Head.position;
            for (var i = 0; i < m_Actors.Count; i++)
            {
                var actor = m_Actors[i];
                actor.Step(new HunterMover.Wish { Look = (eyes - actor.Body.EyesAt).normalized }, dt);
                actor.Body.Step(dt);
            }
            Place.Step(dt, false);
        }

        // ---- The opening trailer: a film on a screen in the building ----

        VideoPlayer m_Player;
        RenderTexture m_Film;

        void PlayTrailer()
        {
            if (m_Trailer == null)
                return;
            Show(Mode.Trailer);
            m_Player = gameObject.AddComponent<VideoPlayer>();
            m_Film = new RenderTexture(1280, 720, 0) { name = "Hunter trailer" };
            (m_Player.clip, m_Player.renderMode, m_Player.targetTexture, m_Player.audioOutputMode, m_Player.isLooping) = (m_Trailer, VideoRenderMode.RenderTexture, m_Film, VideoAudioOutputMode.Direct, false);
            m_Player.loopPointReached += _ => EndTrailer();
            m_Screen.GetComponentInChildren<RawImage>().texture = m_Film;
            m_Player.Play();
        }

        void EndTrailer()
        {
            if (m_Mode != Mode.Trailer)
                return;
            PlayerPrefs.SetInt(k_Seen, 1);
            StopTrailer();
            Show(Mode.Menu);
        }

        void StopTrailer()
        {
            if (m_Player != null)
                Destroy(m_Player);
            m_Player = null;
            if (m_Film == null)
                return;
            m_Film.Release();
            Destroy(m_Film);
            m_Film = null;
        }

        // ---- Presses on menus ----

        void Press()
        {
            var (pad, keys, press) = (Gamepad.current, Keyboard.current, Pointer.current?.press);
            if (m_Mode == Mode.Trailer)
            {
                var feed = BBGestures.Instance != null ? BBGestures.Instance.Feed : null;
                var any = pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame || pad.startButton.wasPressedThisFrame) || press?.wasPressedThisFrame == true || keys?.anyKey.wasPressedThisFrame == true
                    || feed != null && (feed.IsPinchingHand(0) || feed.IsPinchingHand(1));
                if (any && m_Player != null && m_Player.time > 0.4)
                    EndTrailer();
                return;
            }
            if (m_Mode == Mode.Playing)
                return;
            if (pad?.startButton.wasPressedThisFrame == true || keys?.escapeKey.wasPressedThisFrame == true || keys?.enterKey.wasPressedThisFrame == true)
                m_First?.Invoke();
            else if (pad?.buttonSouth.wasPressedThisFrame == true && !GazePointer.IsInteractive(m_Core.Gaze.Target))
                m_First?.Invoke();
            else if (pad?.buttonEast.wasPressedThisFrame == true)
                m_Back?.Invoke();
        }
    }
}
