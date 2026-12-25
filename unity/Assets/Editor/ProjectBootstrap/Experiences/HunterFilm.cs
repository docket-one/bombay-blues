using System;
using System.Collections.Generic;
using System.IO;
using BombayBlues.Experiences;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace ProjectBootstrap
{
    // Films the monkey and the monster doing everything they can, in a plain yard, to judge how they move.
    //   Unity -batchmode -projectPath unity -executeMethod ProjectBootstrap.HunterFilm.Run -film <folder> [-clips run,climb]
    [InitializeOnLoad]
    internal static class HunterFilm
    {
        const string k_Armed = "Bombay.HunterFilm", k_Yard = HunterBodies.Folder + "/Yard.unity";
        const float k_Rate = 30f;
        static readonly (string name, float time)[] s_All = { ("run", 9f), ("wall", 6.5f), ("wallrun", 5f), ("throw", 7f), ("monster", 9f), ("face", 12f), ("own", 6f), ("talk", 11.6f), ("growl", 11.6f), ("rest", 6f), ("tools", 9f), ("strike", 6f), ("regal", 8f), ("regalwall", 5.5f), ("regalown", 8f) };

        static string s_Folder, s_Clips;
        static HunterBody s_Monkey;
        static readonly Dictionary<string, HunterBody> s_Monsters = new();
        static Camera s_Camera;
        static RenderTexture s_Target;
        static Texture2D s_Image;
        static int s_LastFrame, s_Clip = -1, s_Shot;
        static float s_Time;
        static double s_Cost;
        static int s_Steps;
        static readonly List<HunterMover> s_Cast = new();
        static readonly List<GameObject> s_Props = new();
        static readonly List<Transform> s_Shades = new();
        static Material s_Room, s_Shade;
        static Vector3 s_Eye, s_Aim;
        static HunterMover.State s_Was;
        static readonly Vector3 s_Regal = new(0, 0, 100);
        // From the street doors, through the hall and its aisle, onto the stage.
        static readonly Vector3[] s_Route = { new(1.5f, 0, -11), new(5.6f, 0, -2.5f), new(5.6f, 0, 2.5f), new(4.1f, 0, 11), new(4.1f, 0, 31), new(4.6f, 1.1f, 37), new(9.4f, 1.1f, 41) };
        static readonly int[] s_Leg = new int[2];

        // The way to the next corner of the route.
        static Vector3 Along(int who, Vector3 at)
        {
            var leg = s_Leg[who];
            if (leg >= s_Route.Length)
                return Vector3.zero;
            var to = Vector3.ProjectOnPlane(s_Route[leg] + s_Regal - at, Vector3.up);
            if (to.magnitude < 1.4f)
                s_Leg[who]++;
            return to.normalized;
        }

        static HunterFilm() => EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || SessionState.GetString(k_Armed, "") == "")
                return;
            (s_Folder, s_Clips) = (SessionState.GetString(k_Armed, ""), SessionState.GetString(k_Armed + ".Clips", ""));
            SessionState.SetString(k_Armed, "");
            Time.captureDeltaTime = 1f / k_Rate;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Application.runInBackground = true;
            Physics.simulationMode = SimulationMode.Script;
            EditorSceneManager.LoadSceneInPlayMode(k_Yard, new LoadSceneParameters(LoadSceneMode.Single));
            EditorApplication.update += Step;
        };

        public static void Run()
        {
            var arguments = Environment.GetCommandLineArgs();
            var folder = arguments[Array.IndexOf(arguments, "-film") + 1];
            var clips = Array.IndexOf(arguments, "-clips");
            SessionState.SetString(k_Armed, folder);
            SessionState.SetString(k_Armed + ".Clips", clips < 0 ? "" : arguments[clips + 1]);
            StereoBuilder.EnsureFolder(HunterBodies.Folder);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Yard();
            if (clips > 0 && arguments[clips + 1].Contains("regal"))
                HunterMaps.Regal().transform.position = s_Regal;
            EditorSceneManager.SaveScene(scene, k_Yard);
            AssetDatabase.SaveAssets();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorApplication.isPlaying = true;
        }

        static void Box(NatureKit.Shaper shaper, Vector3 at, Vector3 size, Color color)
        {
            foreach (var n in new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
            {
                Vector3 u = n.y != 0f ? Vector3.right : Vector3.up, v = Vector3.Cross(n, u);
                var first = shaper.Points.Count;
                for (var i = 0; i < 4; i++)
                    shaper.Add(at + Vector3.Scale(n + u * (i is 1 or 2 ? 1 : -1) + v * (i > 1 ? 1 : -1), size * 0.5f), n, color);
                shaper.Triangle(first, first + 1, first + 2);
                shaper.Triangle(first, first + 2, first + 3);
            }
        }

        static void Yard()
        {
            var room = NatureKit.Material("Room", "BombayBlues/Hunter Room", HunterBodies.Folder);
            room.SetTexture("_Strands", HunterBodies.Strands());
            NatureKit.Material("Shade", "BombayBlues/Hunter Shade", HunterBodies.Folder);
            var shaper = new NatureKit.Shaper();
            void Block(Vector3 at, Vector3 size, Color color)
            {
                Box(shaper, at, size, color);
                var solid = new GameObject("Solid") { layer = HunterMover.Layer };
                solid.transform.position = at;
                solid.AddComponent<BoxCollider>().size = size;
            }
            Color wall = new(0.62f, 0.44f, 0.16f), floor = new(0.34f, 0.17f, 0.10f), trim = new(0.16f, 0.28f, 0.26f);
            Block(new Vector3(0, -0.5f, 0), new Vector3(60, 1, 60), floor);
            Block(new Vector3(0, 3, 16), new Vector3(60, 6, 1), wall);
            Block(new Vector3(-14, 3, 0), new Vector3(1, 6, 40), wall);
            Block(new Vector3(9, 1.6f, 6), new Vector3(8, 3.2f, 6), wall);
            Block(new Vector3(9, 3.23f, 6), new Vector3(8.1f, 0.06f, 6.1f), trim);
            Block(new Vector3(-6, 0.2f, 9), new Vector3(3, 0.4f, 2), trim);
            Block(new Vector3(-6, 0.45f, 10.5f), new Vector3(3, 0.9f, 1), trim);
            NatureKit.Place("Yard", null, shaper.Mesh(), room, HunterBodies.Folder);
            HunterBodies.Make("monkey", null, new Color(0.03f, 0.42f, 0.04f), new Color(0.20f, 0.85f, 0.16f));
            var bare = HunterBodies.Make("monster", null, new Color(0.085f, 0.060f, 0.058f), new Color(0.50f, 0.36f, 0.30f));
            for (var i = 1; i < HunterBodies.Monsters.Length; i++)
                HunterBodies.Equip(bare, HunterBodies.Monsters[i]);
        }

        static void Step()
        {
            if (Time.frameCount == s_LastFrame)
                return;
            s_LastFrame = Time.frameCount;
            EditorApplication.QueuePlayerLoopUpdate();
            try
            {
                Play();
            }
            catch (Exception exception)
            {
                Debug.LogError($"[Hunter] {exception}");
                EditorApplication.update -= Step;
                EditorApplication.Exit(1);
            }
        }

        static void Enter()
        {
            foreach (var body in Object.FindObjectsByType<HunterBody>(FindObjectsSortMode.None))
            {
                if (body.Heavy) s_Monsters[body.name] = body; else s_Monkey = body;
                body.gameObject.SetActive(false);
            }
            s_Room = GameObject.Find("Yard").GetComponent<MeshRenderer>().sharedMaterial;
            s_Shade = AssetDatabase.LoadAssetAtPath<Material>(HunterBodies.Folder + "/Shade.mat");
            s_Camera = new GameObject("Camera").AddComponent<Camera>();
            s_Camera.enabled = false;
            (s_Camera.nearClipPlane, s_Camera.farClipPlane) = (0.05f, 200f);
            (s_Camera.clearFlags, s_Camera.backgroundColor) = (CameraClearFlags.SolidColor, new Color(0.62f, 0.70f, 0.76f));
            s_Target = new RenderTexture(960, 640, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            s_Camera.targetTexture = s_Target;
            s_Image = new Texture2D(960, 640, TextureFormat.RGB24, false);
        }

        static HunterMover Actor(bool monster, Vector3 at, float yaw, Color? fur = null, string tool = "Grinner")
        {
            var body = Object.Instantiate(monster ? s_Monsters[tool] : s_Monkey);
            body.gameObject.SetActive(true);
            // Drawn by hand between frames: without this the skin is one picture behind the tool it holds.
            foreach (var skin in body.Levels)
                skin.forceMatrixRecalculationPerRender = true;
            if (fur is { } color)
                body.Dye(color, Color.Lerp(color, Color.white, 0.35f) * 1.3f);
            var mover = new HunterMover(body, at, yaw);
            mover.Near = (by, look) =>
            {
                foreach (var other in s_Cast)
                    if (other != by && !other.Body.Heavy && Vector3.Distance(other.At, by.At) < by.Body.Reach * 1.5f)
                        return other;
                return null;
            };
            mover.Under = (by, where) =>
            {
                foreach (var other in s_Cast)
                    if (other != by && Vector3.Distance(other.At, where) < 1.1f)
                        return other;
                return null;
            };
            if (!monster)
                mover.Near = null;
            s_Cast.Add(mover);
            s_Props.Add(body.gameObject);
            for (var i = 0; i < 3; i++)
            {
                var shade = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Object.DestroyImmediate(shade.GetComponent<Collider>());
                shade.GetComponent<MeshRenderer>().sharedMaterial = s_Shade;
                s_Shades.Add(shade.transform);
                s_Props.Add(shade);
            }
            return mover;
        }

        static Rigidbody Crate(Vector3 at, float size, float mass)
        {
            var shaper = new NatureKit.Shaper();
            Box(shaper, Vector3.zero, Vector3.one * size, new Color(0.45f, 0.25f, 0.09f));
            var go = new GameObject("Crate") { layer = HunterMover.Layer };
            go.AddComponent<MeshFilter>().sharedMesh = shaper.Mesh();
            go.AddComponent<MeshRenderer>().sharedMaterial = s_Room;
            go.AddComponent<BoxCollider>().size = Vector3.one * size;
            go.transform.position = at;
            var solid = go.AddComponent<Rigidbody>();
            solid.mass = mass;
            solid.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            s_Props.Add(go);
            return solid;
        }

        static Rigidbody s_Crate;
        static bool s_Hit;

        static void Set(string clip)
        {
            foreach (var prop in s_Props)
                Object.DestroyImmediate(prop);
            s_Props.Clear();
            s_Cast.Clear();
            s_Shades.Clear();
            (s_Eye, s_Hit) = (Vector3.zero, false);
            (s_Leg[0], s_Leg[1]) = (0, 0);
            foreach (var light in Object.FindObjectsByType<HunterLight>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                light.enabled = clip.StartsWith("regal");
            if (!clip.StartsWith("regal"))
            {
                Shader.SetGlobalMatrix("_HunterFrom", Matrix4x4.identity);
                Shader.SetGlobalVector("_HunterSun", new Vector4(0.45f, 0.72f, -0.52f, 0.85f));
                Shader.SetGlobalVector("_HunterHaze", new Vector4(0.42f, 0.44f, 0.46f, 0.004f));
            }
            switch (clip)
            {
                case "run": Actor(false, new Vector3(-4, 0, -4), 0f); break;
                case "wall": Actor(false, new Vector3(9, 0, -4), 0f, new Color(0.75f, 0.28f, 0.02f)); break;
                case "wallrun": Actor(false, new Vector3(-12.6f, 0, -12), 0f, new Color(0.04f, 0.16f, 0.75f)); break;
                case "throw":
                    Actor(false, new Vector3(-3, 0, 0), 90f);
                    Actor(false, new Vector3(2.5f, 0, 0), -90f, new Color(0.70f, 0.10f, 0.35f));
                    s_Crate = Crate(new Vector3(-2.1f, 0.2f, 0.1f), 0.36f, 9f);
                    break;
                case "monster":
                    Actor(true, new Vector3(-7, 0, -6), 45f);
                    Actor(false, new Vector3(0, 0, 0), 225f, new Color(0.80f, 0.45f, 0.02f));
                    break;
                case "face": Actor(false, new Vector3(-0.8f, 0, 0), 180f); Actor(true, new Vector3(1.5f, 0, 1.2f), 180f); break;
                case "talk": Actor(false, Vector3.zero, 180f, new Color(0.75f, 0.28f, 0.02f)); break;
                case "growl": Actor(true, Vector3.zero, 180f); break;
                case "own": Actor(false, new Vector3(-6, 0, -13), 0f); break;
                case "rest":
                    Actor(false, new Vector3(-0.9f, 0, 0), 180f);
                    Actor(true, new Vector3(1.4f, 0, 1.0f), 180f);
                    break;
                case "tools":
                    for (var i = 0; i < 7; i++)
                        Actor(true, new Vector3((i - 3) * 2.7f, 0, -1f), 180f, null, HunterBodies.Monsters[i]);
                    break;
                case "strike":
                    Actor(true, new Vector3(-3.4f, 0, 0), 90f, null, "Crusher");
                    Actor(false, new Vector3(1.2f, 0, 0), -90f, new Color(0.80f, 0.45f, 0.02f));
                    break;
                case "regal":
                    Actor(false, s_Regal + new Vector3(0, 0, -13), 0f, new Color(0.80f, 0.45f, 0.02f));
                    Actor(true, s_Regal + new Vector3(-3f, 0, -14.5f), 0f, null, "Tinker");
                    break;
                case "regalwall": Actor(false, s_Regal + new Vector3(12.9f, 0, 14), 0f, new Color(0.04f, 0.16f, 0.75f)); break;
                case "regalown": Actor(false, s_Regal + new Vector3(0, 0, -13), 0f, new Color(0.80f, 0.45f, 0.02f)); break;
            }
        }

        static HunterVoice s_Voice;
        static float[] s_Speech;
        static string s_Speaking;
        static int s_Said;

        // <folder>/../voice/<clip>.wav: 16 bit, one channel, 16,000 a second, a plain 44 byte header.
        static void Speak(string clip, float t)
        {
            if (s_Speaking != clip)
            {
                (s_Speaking, s_Said, s_Voice) = (clip, 0, new HunterVoice());
                var file = Path.Combine(s_Folder, "../voice/" + clip + ".wav");
                var bytes = File.Exists(file) ? File.ReadAllBytes(file) : new byte[44];
                s_Speech = new float[(bytes.Length - 44) / 2];
                for (var i = 0; i < s_Speech.Length; i++)
                    s_Speech[i] = BitConverter.ToInt16(bytes, 44 + i * 2) / 32768f;
            }
            if (s_Said == 0)
            {
                // The sound of the film: the same recording as the others in the game would hear it.
                var made = (float[])s_Speech.Clone();
                var changer = new HunterVoiceChanger(clip == "growl");
                for (var i = 0; i < made.Length; i += 256)
                    changer.Change(made, i, Mathf.Min(256, made.Length - i));
                var file = Path.Combine(s_Folder, "../voice/" + clip + ".wav");
                if (File.Exists(file))
                {
                    var bytes = File.ReadAllBytes(file);
                    for (var i = 0; i < made.Length; i++)
                        BitConverter.GetBytes((short)(Mathf.Clamp(made[i], -1f, 1f) * 32767f)).CopyTo(bytes, 44 + i * 2);
                    File.WriteAllBytes(Path.Combine(s_Folder, clip + ".wav"), bytes);
                }
            }
            var until = Mathf.Min(s_Speech.Length, (int)(t * HunterVoice.Rate));
            if (until > s_Said)
                s_Voice.Hear(s_Speech, s_Said, until - s_Said);
            else
                s_Voice.Quiet();
            s_Said = until;
        }

        static Vector3 Toward(Vector3 from, Vector3 to) => Vector3.ProjectOnPlane(to - from, Vector3.up).normalized;

        // Who does what, when.
        static HunterMover.Wish Act(string clip, int who, HunterMover me, float t)
        {
            var wish = new HunterMover.Wish { Look = Quaternion.Euler(0f, me.Yaw, 0f) * Vector3.forward };
            void Go(Vector3 way, bool sprint = true) => (wish.Way, wish.Look, wish.Sprint) = (way, way.sqrMagnitude > 0.01f ? way.normalized : wish.Look, sprint);
            var face = me.Body.Face;
            switch (clip)
            {
                case "run":
                    if (t < 1.2f) wish.Look = Quaternion.Euler(8f * Mathf.Sin(t * 5f), 40f * Mathf.Sin(t * 3f), 0f) * Vector3.forward;
                    else if (t < 3.2f) Go(Quaternion.Euler(0f, (t - 1.2f) * 75f, 0f) * Vector3.forward, false);
                    else if (t < 5.6f) Go(Quaternion.Euler(0f, 150f - (t - 3.2f) * 120f, 0f) * Vector3.forward);
                    else if (t < 6.4f) Go(Vector3.back);
                    else if (t < 7.4f) { Go(Vector3.right); wish.Jump = t is > 6.75f and < 7.0f; }
                    face.Now = t > 7.8f ? HunterFace.Mood.Happy : HunterFace.Mood.Calm;
                    break;
                case "wall":
                    if (t < 3.6f) Go(Vector3.forward);
                    else if (t < 4.3f) wish.Look = Vector3.back;
                    else if (t < 5.4f) { Go(Vector3.back); wish.Jump = t is > 4.75f and < 5.0f; }
                    face.Now = HunterFace.Mood.Alert;
                    break;
                case "wallrun":
                    if (t < 4.2f) Go(new Vector3(-0.22f, 0, 1f));
                    wish.Jump = t is > 0.85f and < 1.05f or > 2.35f and < 2.5f;
                    if (t > 2.4f && t < 4f) Go(new Vector3(0.5f, 0, 1f));
                    break;
                case "throw":
                    if (who == 0)
                    {
                        wish.Look = Toward(me.At, s_Cast[1].At);
                        wish.Grab = t is > 0.8f and < 1f;
                        wish.Throw = t is > 2.2f and < 2.4f;
                        face.Now = t > 2.6f ? HunterFace.Mood.Happy : HunterFace.Mood.Angry;
                        if (t > 4.2f && t < 5.6f) wish.Jump = Mathf.Repeat(t, 0.7f) < 0.2f;
                    }
                    else
                    {
                        wish.Look = Toward(me.At, s_Cast[0].At);
                        face.Now = me.Now == HunterMover.State.Tumble ? HunterFace.Mood.Hurt : t < 2.3f ? HunterFace.Mood.Calm : t < 5f ? HunterFace.Mood.Dizzy : HunterFace.Mood.Angry;
                    }
                    break;
                case "monster":
                    if (who == 0)
                    {
                        var prey = s_Cast[1];
                        if (t < 1f) wish.Look = Toward(me.At, prey.At);
                        else if (me.Victim == null && t < 5f)
                        {
                            Go(Toward(me.At, prey.At));
                            wish.Grab = Vector3.Distance(me.At, prey.At) < me.Body.Reach * 1.35f && Mathf.Repeat(t, 0.2f) < 0.1f;
                        }
                        else if (t < 6.4f) { Go(new Vector3(1f, 0, 0.2f), false); }
                        else { wish.Look = new Vector3(0.6f, 0.15f, -0.8f).normalized; wish.Throw = t is > 6.9f and < 7.1f; }
                        face.Now = me.Victim != null ? HunterFace.Mood.Happy : HunterFace.Mood.Angry;
                    }
                    else
                    {
                        var from = s_Cast[0].At;
                        face.Now = me.Now == HunterMover.State.Held ? HunterFace.Mood.Held : me.Now == HunterMover.State.Tumble ? HunterFace.Mood.Hurt : HunterFace.Mood.Scared;
                        face.Voice = me.Now == HunterMover.State.Held ? 0.6f + 0.4f * Mathf.Sin(t * 14f) : 0f;
                        if (t < 1.4f) wish.Look = Toward(me.At, from);
                        else if (t < 2.8f) Go(Quaternion.Euler(0f, 35f, 0f) * -Toward(me.At, from));
                    }
                    break;
                case "face":
                    face.Now = (HunterFace.Mood)Mathf.Min(8, (int)(t / 0.9f));
                    if (t > 8.1f)
                    {
                        face.Now = who == 0 ? HunterFace.Mood.Happy : HunterFace.Mood.Sly;
                        face.Voice = Mathf.Max(0f, Mathf.Sin(t * 19f + who)) * (0.4f + 0.6f * Mathf.PerlinNoise(t * 2.3f, who));
                    }
                    wish.Look = Quaternion.Euler(6f * Mathf.Sin(t * 1.7f), 180f + 12f * Mathf.Sin(t * 1.1f + who), 0f) * Vector3.forward;
                    break;
                case "talk":
                case "growl":
                    // A real recording through the same listener the microphone uses.
                    face.Now = t < 1.5f ? HunterFace.Mood.Alert : HunterFace.Mood.Calm;
                    Speak(clip, t);
                    face.Mouth = s_Voice.Now;
                    wish.Look = Quaternion.Euler(5f * Mathf.Sin(t * 2.3f), 180f + 14f * Mathf.Sin(t * 1.3f), 0f) * Vector3.forward;
                    break;
                case "own":
                    me.Body.Own = true;
                    wish.Look = Quaternion.Euler(24f, 0f, 0f) * Vector3.forward;
                    if (t > 1f && t < 5f) (wish.Way, wish.Sprint) = (Quaternion.Euler(0f, 20f * Mathf.Sin(t * 2f), 0f) * Vector3.forward, true);
                    wish.Jump = t is > 3f and < 3.3f;
                    break;
                case "rest":
                    // Arms up: down it sits. Arms down: up it comes.
                    wish.Raise = t > (who == 0 ? 0.7f : 1.0f) && t < 2.6f || t > 3.8f && t < 5.2f;
                    face.Now = wish.Raise ? HunterFace.Mood.Happy : HunterFace.Mood.Calm;
                    break;
                case "tools":
                    wish.Strike = t > 1f + who * 0.95f && t < 1.3f + who * 0.95f;
                    face.Now = wish.Strike ? HunterFace.Mood.Angry : HunterFace.Mood.Sly;
                    break;
                case "strike":
                    wish.Look = Toward(me.At, s_Cast[1 - who].At);
                    if (who == 0)
                    {
                        if (t > 0.6f && t < 1.5f && Vector3.Distance(me.At, s_Cast[1].At) > 2.3f) Go(wish.Look);
                        wish.Strike = t is > 1.0f and < 1.2f or > 3.6f and < 3.8f;
                    }
                    face.Now = who == 0 ? HunterFace.Mood.Angry : me.Now == HunterMover.State.Tumble ? HunterFace.Mood.Hurt : t < 1.8f ? HunterFace.Mood.Scared : HunterFace.Mood.Dizzy;
                    break;
                case "regal":
                case "regalown":
                    me.Body.Own = clip == "regalown";
                    if (t > (who == 0 ? 0.6f : 1.1f)) Go(Along(who, me.At));
                    // Up onto the stage.
                    wish.Jump = me.At.z - s_Regal.z is > 32.6f and < 34f;
                    face.Now = who == 0 ? HunterFace.Mood.Scared : HunterFace.Mood.Angry;
                    face.Voice = who == 1 ? 0f : 0.5f + 0.5f * Mathf.Sin(t * 13f);
                    break;
                case "regalwall":
                    if (t < 4.6f) Go(new Vector3(0.24f, 0, 1f));
                    wish.Jump = t is > 0.8f and < 1f or > 2.4f and < 2.6f;
                    face.Now = HunterFace.Mood.Alert;
                    break;
            }
            return wish;
        }

        static void Play()
        {
            if (s_Camera == null)
            {
                if (Object.FindAnyObjectByType<HunterBody>() != null)
                    Enter();
                return;
            }
            if (s_Clip < 0 || s_Time >= s_All[s_Clip].time)
            {
                foreach (var one in s_Cast)
                    if (s_All[s_Clip].name.StartsWith("regal"))
                        Debug.Log($"[Hunter] {s_All[s_Clip].name}: {(one.Body.Heavy ? "the monster" : "the monkey")} ended at {one.At - s_Regal}");
                do s_Clip++;
                while (s_Clip < s_All.Length && s_Clips != "" && Array.IndexOf(s_Clips.Split(','), s_All[s_Clip].name) < 0);
                if (s_Clip >= s_All.Length)
                {
                    foreach (var (key, (worst, when)) in s_Jerk)
                        if (worst > 0.05f)
                            Debug.Log($"[Hunter] jerk {worst * 100f:F0} cm: {key} at {when:F2}");
                    foreach (var (key, step) in s_Steady)
                        if (step.Item3 > 0.5f)
                            Debug.Log($"[Hunter] flat out {key}: {step.Item4 / step.Item3:F1} m/s, {step.Item2 / step.Item3:F1} steps a second, {step.Item4 / Mathf.Max(1, step.Item2):F2} m each");
                    Debug.Log($"[Hunter] running, the hips are {s_Hips / Mathf.Max(1, s_HipsCount) * 100f:F1} cm ahead of the chest");
                    if (s_Loose.Count > 20)
                    {
                        // Leaving out the wildest tenth, so one odd moment doesn't count.
                        float Swing(int axis)
                        {
                            var all = s_Loose.ConvertAll(one => one[axis]);
                            all.Sort();
                            return (all[all.Count * 95 / 100] - all[all.Count * 5 / 100]) * 100f;
                        }
                        Debug.Log($"[Hunter] running, the chest bounces {Swing(0):F1} cm, the body stretches {Swing(1):F1} cm, the hips swing {Swing(2):F1} cm across and {Swing(3):F1} cm along");
                    }
                    Debug.Log($"[Hunter] a planted hand slid at most {s_Slid * 100f:F1} cm, {s_SlidAt}");
                    Debug.Log($"[Hunter] a body and its physics: {s_Cost / Mathf.Max(1, s_Steps):F3} ms each frame here");
                    EditorApplication.update -= Step;
                    EditorApplication.Exit(0);
                    return;
                }
                (s_Time, s_Shot) = (0f, 0);
                Directory.CreateDirectory($"{s_Folder}/{s_All[s_Clip].name}");
                Set(s_All[s_Clip].name);
            }
            var clip = s_All[s_Clip].name;
            const float dt = 1f / k_Rate;
            // Two steps to a picture, as the phone's 60 a second.
            for (var half = 0; half < 2; half++)
            {
                s_Time += dt * 0.5f;
                var clock = System.Diagnostics.Stopwatch.StartNew();
                for (var i = 0; i < s_Cast.Count; i++)
                {
                    var me = s_Cast[i];
                    me.Step(Act(clip, i, me, s_Time), dt * 0.5f);
                    me.Body.Step(dt * 0.5f);
                    if (!float.IsFinite(me.At.sqrMagnitude + me.Speed.sqrMagnitude + me.Body.EyesAt.sqrMagnitude + me.Body.Hands[0].At.sqrMagnitude + me.Body.Hands[1].At.sqrMagnitude))
                        throw new Exception($"{clip} {s_Time:F2}: {i} is nowhere: {me.Now} {me.At} {me.Speed} {me.Body.Up} {me.Body.Hands[0].At} {me.Body.Hands[1].At}");
                    Measure(clip, i, me);
                    if (me.Now != s_Was && i == 0)
                        Debug.Log($"[Hunter] {clip} {s_Time:F2}: {s_Was = me.Now} at {me.At} going {me.Speed.magnitude:F1}");
                }
                s_Cost += clock.Elapsed.TotalMilliseconds;
                s_Steps += s_Cast.Count;
                Physics.Simulate(dt * 0.5f);
                if (clip == "throw" && !s_Hit && s_Crate.linearVelocity.magnitude > 4f && Vector3.Distance(s_Crate.position, s_Cast[1].At) < 0.55f)
                {
                    s_Hit = true;
                    s_Cast[1].Struck(s_Crate.linearVelocity * s_Crate.mass, s_Crate.position);
                    s_Crate.linearVelocity *= -0.15f;
                }
            }
            Shoot(clip);
        }

        // The worst single jerk of the head, elbows and hands, and how far a hand that lies still slid.
        static readonly Dictionary<string, (float worst, float when)> s_Jerk = new();
        static readonly Dictionary<string, (Vector3 one, Vector3 two, bool down)> s_Track = new();
        static float s_Slid;
        static string s_SlidAt;

        // How far the hips are ahead of the chest while running: below nought is behind, as it should be.
        static float s_Hips;
        static int s_HipsCount;
        // While running: how high the chest is, how long the body, how far the hips are to the side and ahead.
        static readonly List<Vector4> s_Loose = new();
        // Flat out: hands put down, seconds, metres.
        static readonly Dictionary<string, (int, int, float, float)> s_Steady = new();

        static void Measure(string clip, int who, HunterMover me)
        {
            var flat = Vector3.ProjectOnPlane(me.Speed, Vector3.up);
            if (me.Now == HunterMover.State.Ground && flat.magnitude > 5f)
            {
                s_Hips += Vector3.Dot(me.Body.Joint("Hips").position - me.Body.Joint("Chest").position, flat.normalized) / me.Body.Size;
                s_HipsCount++;
                Vector3 chest = me.Body.Joint("Chest").position, hang = me.Body.Joint("Hips").position - chest;
                var side = Vector3.Cross(Vector3.up, flat.normalized);
                s_Loose.Add(new Vector4(chest.y, hang.magnitude, Vector3.Dot(hang, side), Vector3.Dot(hang, flat.normalized)) / me.Body.Size);
                var step = s_Steady.GetValueOrDefault(clip + who, (me.Steps, 0, 0f, 0f));
                if (flat.magnitude > me.Top * 0.93f) step = (me.Steps, step.Item2 + me.Steps - step.Item1, step.Item3 + 0.5f / k_Rate, step.Item4 + flat.magnitude * 0.5f / k_Rate);
                else step.Item1 = me.Steps;
                s_Steady[clip + who] = step;
            }
            foreach (var joint in new[] { "Head", "Hips", "ForeL", "ForeR", "HandL", "HandR" })
            {
                var at = me.Body.Joint(joint).localPosition;
                var key = clip + who + joint;
                var down = joint.StartsWith("Hand") && me.Body.Hands[joint == "HandL" ? 0 : 1].Down;
                if (s_Track.TryGetValue(key, out var was) && s_Time > 0.2f)
                {
                    var jerk = (at - 2f * was.one + was.two).magnitude / me.Body.Size;
                    if (jerk > s_Jerk.GetValueOrDefault(clip + " " + who + " " + joint).worst)
                        s_Jerk[clip + " " + who + " " + joint] = (jerk, s_Time);
                    if (down && was.down)
                        {
                        var slid = (me.Body.Hands[joint == "HandL" ? 0 : 1].At - s_Palm.GetValueOrDefault(key)).magnitude;
                        if (slid > s_Slid)
                            (s_Slid, s_SlidAt) = (slid, $"{key} at {s_Time:F2}");
                    }
                }
                if (joint.StartsWith("Hand"))
                    s_Palm[key] = me.Body.Hands[joint == "HandL" ? 0 : 1].At;
                s_Track[key] = (at, was.one, down);
            }
        }

        static readonly Dictionary<string, Vector3> s_Palm = new();

        static void Shoot(string clip)
        {
            for (var i = 0; i < s_Cast.Count; i++)
                for (var j = 0; j < 3; j++)
                {
                    var body = s_Cast[i].Body;
                    var from = j == 0 ? body.Chest : body.Hands[j - 1].At + Vector3.up * 0.1f;
                    var size = (j == 0 ? 1.0f : 0.42f) * body.Size;
                    var shade = s_Shades[i * 3 + j];
                    var hit = Physics.Raycast(from, Vector3.down, out var floor, 4f, HunterMover.Solid);
                    shade.gameObject.SetActive(hit);
                    if (hit)
                    {
                        var high = floor.distance / body.Size;
                        shade.SetPositionAndRotation(floor.point + floor.normal * 0.012f, Quaternion.LookRotation(-floor.normal, Vector3.forward));
                        shade.localScale = Vector3.one * (size * (1f + high * 0.35f)) * Mathf.Clamp01(1.4f - high * 0.32f);
                    }
                }
            var lead = s_Cast[clip == "throw" ? 1 : 0];
            if (clip.EndsWith("own"))
            {
                var look = clip == "own" ? Quaternion.Euler(24f, 0f, 0f) : Quaternion.Euler(8f, lead.Yaw, 0f);
                s_Camera.transform.SetPositionAndRotation(lead.Body.EyesAt + Vector3.up * 0.02f, look);
                s_Camera.fieldOfView = 92f;
            }
            else
            {
                var (offset, aim, view) = clip switch
                {
                    "run" => (new Vector3(2.1f, 0.7f, -1.9f), lead.At, 44f),
                    "wall" => (s_Time > 2.6f ? new Vector3(-3.4f, 1.0f, 0.6f) : new Vector3(-2.4f, 0.8f, -2.6f), lead.At, 46f),
                    "wallrun" => (new Vector3(3.0f, 0.7f, 1.6f), lead.At, 46f),
                    "throw" => (new Vector3(0.2f, 1.1f, -4.6f), new Vector3(0.1f, 0.6f, 0f), 58f),
                    "monster" => (new Vector3(4.2f, 1.4f, -4.4f), lead.At + Vector3.right * 0.6f, 54f),
                    "regal" => (s_Time < 2.6f ? new Vector3(-1.2f, 1.5f, 4.4f) : new Vector3(-0.3f, 1.7f, -5.2f), lead.At + Vector3.up * 0.4f, 62f),
                    "regalwall" => (new Vector3(-3.6f, 1.2f, -2.4f), lead.At, 60f),
                    "rest" => (new Vector3(0.1f, 0.6f, -4.3f), new Vector3(0.35f, 0.75f, 0.6f), 42f),
                    "tools" => (new Vector3(0f, 1.0f, -4.6f), new Vector3((Mathf.Clamp((s_Time - 1.2f) / 0.95f, 0f, 6f) - 3f) * 2.7f, 1.0f, -1f), 48f),
                    "strike" => (new Vector3(0.6f, 1.2f, -6.2f), new Vector3(0.4f, 0.8f, 0f), 50f),
                    "talk" => (new Vector3(-0.35f, 0.35f, -1.55f), new Vector3(0f, 0.78f, 0f), 38f),
                    "growl" => (new Vector3(-0.7f, 0.2f, -2.9f), new Vector3(0f, 1.95f, 0f), 40f),
                    _ => (new Vector3(0.1f, 0.6f, -4.1f), new Vector3(0.45f, 1.45f, 0.6f), 44f),
                };
                if (s_Time < 0.05f)
                    (s_Eye, s_Aim) = (aim + offset, aim);
                s_Aim = Vector3.Lerp(s_Aim, aim, 0.22f);
                s_Eye = Vector3.Lerp(s_Eye, aim + offset, 0.14f);
                // Never inside a wall.
                if (Physics.SphereCast(s_Aim, 0.15f, s_Eye - s_Aim, out var block, Vector3.Distance(s_Eye, s_Aim), HunterMover.Solid) && block.rigidbody == null)
                    s_Eye = s_Aim + (s_Eye - s_Aim).normalized * Mathf.Max(0.9f, block.distance);
                s_Camera.transform.SetPositionAndRotation(s_Eye, Quaternion.LookRotation(s_Aim - s_Eye));
                s_Camera.fieldOfView = view;
            }
            s_Camera.Render();
            RenderTexture.active = s_Target;
            s_Image.ReadPixels(new Rect(0, 0, 960, 640), 0, 0);
            RenderTexture.active = null;
            File.WriteAllBytes($"{s_Folder}/{clip}/{s_Shot++:D4}.jpg", s_Image.EncodeToJPG(90));
        }
    }
}
