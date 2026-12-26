using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
        static readonly (string name, float time)[] s_All = { ("run", 9f), ("wall", 6.5f), ("wallrun", 5f), ("throw", 7f), ("monster", 9f), ("face", 12f), ("own", 6f), ("handown", 7f), ("talk", 11.6f), ("growl", 11.6f), ("rest", 6f), ("tools", 9f), ("strike", 6f), ("moods", 15.6f), ("roars", 15.6f), ("fear", 11f), ("parts", 3f), ("wounds", 5f), ("regal", 8f), ("regalwall", 5.5f), ("regalown", 8f) };
        // d1 to d28: the ways to go, each as long as it lasts. dead: the seventh, seen by the one it happens to. toys: the thirteenth, with the blood off.
        static readonly (string name, float time)[] s_Clipped = s_All.Concat(Enumerable.Range(1, 28).Select(i => ("d" + i, 20f))).Append(("dead", 20f)).Append(("toys", 20f)).ToArray();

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
        static readonly List<HunterLife> s_Lives = new();
        static readonly List<HunterPiece> s_Pieces = new();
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

        static void Yard()
        {
            var room = HunterBodies.Paint("Room", "BombayBlues/Hunter Room");
            room.SetTexture("_Strands", HunterBodies.Strands());
            HunterBodies.Paint("Shade", "BombayBlues/Hunter Shade");
            HunterBlood.Make(HunterBodies.Paint("Blood", "BombayBlues/Hunter Blood"), null);
            var shaper = new NatureKit.Shaper();
            void Block(Vector3 at, Vector3 size, Color color)
            {
                HunterProps.Box(shaper, at, size, color);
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
            // A flooded cellar, far off.
            Color stone = new(0.20f, 0.21f, 0.18f), moss = new(0.13f, 0.17f, 0.11f);
            Block(new Vector3(0, -4f, -60), new Vector3(12, 1, 12), moss);
            foreach (var x in new[] { -5.5f, 5.5f })
                Block(new Vector3(x, -0.5f, -60), new Vector3(1, 8, 12), stone);
            Block(new Vector3(0, -0.5f, -54.5f), new Vector3(12, 8, 1), stone);
            for (var i = 0; i < 5; i++)
                Block(new Vector3(-4f + 2f * i, 0.3f, -55.1f), new Vector3(0.5f, 6.4f, 0.4f), moss);
            HunterProps.Water(null, 10f, 10f).transform.position = new Vector3(0, -0.2f, -60);
            HunterProps.Put("Yard", null, HunterProps.Keep("Yard", shaper), Vector3.zero, room);
            HunterBodies.Make("monkey", null, new Color(0.03f, 0.42f, 0.04f), new Color(0.20f, 0.85f, 0.16f));
            var bare = HunterBodies.Make("monster", null, new Color(0.085f, 0.060f, 0.058f), new Color(0.50f, 0.36f, 0.30f));
            for (var i = 1; i < HunterBodies.Monsters.Length; i++)
                HunterBodies.Equip(bare, HunterBodies.Monsters[i]);
            // The things of the deaths, out of sight till they are wanted.
            var store = new GameObject("Store").transform;
            store.position = new Vector3(0, -40, 0);
            HunterProps.Shark(store);
            HunterProps.Door(store);
            HunterProps.Shutter(store);
            HunterProps.Make("Stick", store);
            HunterProps.Make("Ears", store);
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
            s_Lives.Add(new HunterLife(mover) { Directed = true });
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
            HunterProps.Box(shaper, Vector3.zero, Vector3.one * size, new Color(0.45f, 0.25f, 0.09f));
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
        static HunterDeaths s_Death;
        static float s_After;
        static Vector3 s_From, s_To;
        static float s_Wide;
        static bool s_Hit;

        static void Set(string clip)
        {
            foreach (var prop in s_Props)
                Object.DestroyImmediate(prop);
            s_Props.Clear();
            s_Cast.Clear();
            s_Lives.Clear();
            s_Pieces.Clear();
            if (s_Death != null)
                foreach (var piece in s_Death.Pieces)
                    Object.DestroyImmediate(piece.gameObject);
            (s_Death, s_After) = (null, 0f);
            HunterBlood.Now.Clear();
            HunterBlood.Shown = clip != "toys";
            Shader.SetGlobalVector("_HunterView", Vector4.zero);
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
            if (clip is "dead" or "toys" || clip[0] == 'd' && int.TryParse(clip[1..], out _))
            {
                Stage(clip == "dead" ? HunterDeath.Hammered : clip == "toys" ? HunterDeath.ArmByArm : (HunterDeath)int.Parse(clip[1..]));
                return;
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
                case "handown":
                case "own": Actor(false, new Vector3(-6, 0, -13), 0f); break;
                case "rest":
                    Actor(false, new Vector3(-0.9f, 0, 0), 180f);
                    Actor(true, new Vector3(1.4f, 0, 1.0f), 180f);
                    break;
                case "moods": Actor(false, Vector3.zero, 180f, new Color(0.80f, 0.45f, 0.02f)); break;
                case "roars": Actor(true, Vector3.zero, 180f); break;
                case "parts":
                    var cells = new[] { HunterBody.Whole, HunterBody.Whole & ~HunterBody.ArmR, HunterBody.Whole & ~HunterBody.Head, HunterBody.Whole & ~(HunterBody.ArmL | HunterBody.ForeR), HunterBody.Lefts, HunterBody.Whole & ~HunterBody.Hips, HunterBody.Hips | HunterBody.Head };
                    for (var i = 0; i < cells.Length; i++)
                    {
                        var one = Actor(false, new Vector3((i - 3) * 1.05f, 0, 0), i is 2 or 4 ? 215f : 180f, new Color(0.03f, 0.42f, 0.04f));
                        one.Body.Cells = cells[i];
                        if (i == 2) { s_Pieces.Add(one.Body.Part(HunterBody.Head)); s_Pieces[0].Solid.linearVelocity = new Vector3(0.2f, 1f, -2.5f); one.Body.Face.Now = HunterFace.Mood.Dead; }
                    }
                    break;
                case "wounds":
                    Actor(false, new Vector3(-1.2f, 0, 0), 180f, new Color(0.03f, 0.42f, 0.04f));
                    Actor(false, new Vector3(0f, 0, 0), 180f, new Color(0.80f, 0.45f, 0.02f));
                    Actor(true, new Vector3(2.0f, 0, 1.2f), 180f, null, "Crusher");
                    var (first, second) = (s_Lives[0], s_Lives[1]);
                    first.Hurt(HunterLife.Punch, first.Mover.Body.EyesAt + new Vector3(0.1f, 0f, -0.1f), Vector3.forward, 0.2f, HunterDeath.Punched);
                    first.Hurt(HunterLife.Punch * 0.5f, first.Mover.At + new Vector3(0f, -0.1f, -0.15f), Vector3.forward, 0.2f, HunterDeath.Punched);
                    second.Hurt(0.6f, second.Mover.At + new Vector3(-0.05f, 0.02f, -0.15f), Vector3.forward, 1.05f, HunterDeath.Stabbed);
                    second.Hurt(0.1f, second.Mover.At + new Vector3(0.25f, 0.0f, -0.05f), Vector3.forward, 0.5f, HunterDeath.Stabbed);
                    s_Lives[2].Stained(1f);
                    break;
                case "fear":
                    Actor(false, new Vector3(-0.5f, 0, 0), 150f, new Color(0.80f, 0.45f, 0.02f));
                    Actor(false, new Vector3(-1.5f, 0, 0.5f), 150f, new Color(0.04f, 0.30f, 0.80f));
                    Actor(true, new Vector3(15f, 0, -8f), 270f);
                    foreach (var life in s_Lives)
                        life.Directed = false;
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

        static Transform Thing(string name, Vector3 at, float yaw)
        {
            var thing = Object.Instantiate(GameObject.Find("Store").transform.Find(name));
            thing.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            s_Props.Add(thing.gameObject);
            return thing;
        }

        // Everybody and everything for one of the deaths, and where to watch it from.
        static void Stage(HunterDeath kind)
        {
            Color amber = new(0.80f, 0.45f, 0.02f), blue = new(0.04f, 0.22f, 0.80f), lime = new(0.20f, 0.55f, 0.03f), pink = new(0.72f, 0.12f, 0.36f);
            var fur = new[] { amber, blue, lime, pink }[(int)kind % 4];
            var stage = new HunterDeaths.Stage { Rise = (at, yaw) => Actor(true, at, yaw) };
            HunterMover Killer(string name, float far = 1.35f, float x = 0f) { stage.Of = Actor(false, new Vector3(x + far, 0, 0), -90f, fur); return stage.By = Actor(true, new Vector3(x, 0, 0), 90f, null, name); }
            (s_From, s_To, s_Wide) = (new Vector3(-0.35f, 1.45f, 3.5f), new Vector3(0.80f, 1.08f, 0f), 46f);
            // Watched from its left, the side without a tool, with the light behind the camera.
            Shader.SetGlobalVector("_HunterSun", new Vector4(-0.40f, 0.72f, 0.56f, 0.85f));
            // Or from its right.
            void Right(float x)
            {
                (s_From, s_To) = (new Vector3(x, 1.4f, -3.5f), new Vector3(0.85f, 1.15f, 0f));
                Shader.SetGlobalVector("_HunterSun", new Vector4(0.40f, 0.72f, -0.56f, 0.85f));
            }
            switch (kind)
            {
                case HunterDeath.Punched:
                    Killer("Grinner");
                    (s_From, s_To) = (new Vector3(0.5f, 1.3f, 3.7f), new Vector3(1.45f, 0.9f, 0f));
                    break;
                case HunterDeath.Slammed: Killer("Hook"); s_From = new Vector3(0.1f, 1.7f, 4.3f); break;
                case HunterDeath.HeadBitten: Killer("Bellows"); break;
                case HunterDeath.Stabbed: Killer("Tinker"); Right(1.9f); break;
                case HunterDeath.HeadSawn or HunterDeath.SawnInHalf or HunterDeath.SawInside or HunterDeath.ArmByArm: Killer("Tinker"); break;
                case HunterDeath.Hammered: Killer("Crusher"); break;
                case HunterDeath.ThrownAtWall:
                    stage.Of = Actor(false, new Vector3(1.35f, 0, 12f), -90f, fur);
                    stage.By = Actor(true, new Vector3(0, 0, 12f), 90f, null, "Hook");
                    (stage.Wall, stage.WallOut) = (new Vector3(0.6f, 1.6f, 15.5f), Vector3.back);
                    (s_From, s_To, s_Wide) = (new Vector3(4.6f, 1.7f, 10.9f), new Vector3(0.5f, 1.15f, 13.9f), 52f);
                    break;
                case HunterDeath.SlicedInAir: Killer("Whisper"); (s_From, s_To, s_Wide) = (new Vector3(-0.3f, 1.6f, 4.3f), new Vector3(0.9f, 1.45f, 0f), 50f); break;
                case HunterDeath.Skewered: Killer("Climber"); Right(1.5f); break;
                case HunterDeath.Infected: Killer("Bellows"); (s_From, s_To) = (new Vector3(0f, 1.5f, 4.5f), new Vector3(0.6f, 1.05f, 0f)); break;
                case HunterDeath.Shapeshifter:
                    stage.Of = Actor(false, new Vector3(1.15f, 0, 0), -90f, fur);
                    stage.Other = Actor(false, Vector3.zero, 90f, pink);
                    (s_From, s_To) = (new Vector3(1.5f, 1.15f, 3.0f), new Vector3(0.5f, 0.95f, 0f));
                    break;
                case HunterDeath.IntoAnother:
                    Killer("Crusher");
                    stage.Other = Actor(false, new Vector3(2.15f, 0, -0.35f), -80f, amber);
                    s_To = new Vector3(1.0f, 1.0f, 0f);
                    break;
                case HunterDeath.ManyAtOnce:
                    Killer("Grinner");
                    stage.Other = Actor(true, new Vector3(2.7f, 0, 0), -90f);
                    Right(1.35f);
                    (s_From, s_To) = (new Vector3(1.35f, 1.4f, -4.1f), new Vector3(1.35f, 1.1f, 0f));
                    break;
                case HunterDeath.Shark:
                    stage.Of = Actor(false, new Vector3(0, -0.4f, -60f), 180f, fur);
                    stage.Beast = Thing("Shark", new Vector3(0, -9f, -60f), 0f).GetComponent<HunterBeast>();
                    (stage.Thing, stage.Water) = (GameObject.Find("Water").transform, -0.2f);
                    (s_From, s_To, s_Wide) = (new Vector3(0.7f, 0.95f, -63.0f), new Vector3(0, 0.10f, -60f), 50f);
                    Shader.SetGlobalVector("_HunterSun", new Vector4(0.35f, 0.80f, -0.48f, 0.45f));
                    Shader.SetGlobalVector("_HunterHaze", new Vector4(0.05f, 0.09f, 0.09f, 0.03f));
                    break;
                case HunterDeath.Screamer:
                    var tall = Killer("Grinner", 1.9f);
                    tall.Body.Shape(1.5f, 1.25f, 0.72f);
                    tall.Body.Dye(new Color(0.42f, 0.40f, 0.38f), new Color(0.75f, 0.72f, 0.68f));
                    tall.Body.Paint(new Color(0.9f, 0.9f, 0.85f), 1.4f, new Color(0.80f, 0.76f, 0.70f));
                    tall.Put(Vector3.zero, 90f);
                    (s_From, s_To, s_Wide) = (new Vector3(2.9f, 1.15f, 3.3f), new Vector3(1.0f, 1.0f, 0f), 52f);
                    break;
                case HunterDeath.Bear:
                    var bear = Killer("Grinner", 1.75f, -0.4f);
                    bear.Body.Shape(1f, 1.12f, 1.38f);
                    bear.Body.Grow(1.38f);
                    bear.Body.Dye(new Color(0.16f, 0.070f, 0.022f), new Color(0.42f, 0.22f, 0.09f));
                    bear.Body.Paint(new Color(0.12f, 0.05f, 0.02f), 0.1f, new Color(0.62f, 0.42f, 0.22f));
                    bear.Put(new Vector3(-0.4f, 0, 0), 90f);
                    var ears = Thing("Ears", Vector3.zero, 0f);
                    ears.SetParent(bear.Body.Joint("Head"), false);
                    ears.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                    (s_From, s_To, s_Wide) = (new Vector3(2.9f, 1.6f, 4.0f), new Vector3(0.35f, 1.35f, 0f), 50f);
                    break;
                case HunterDeath.LittleOne:
                    var little = Killer("Grinner", 1.25f);
                    little.Body.Shape(1f, 1.35f, 1f);
                    little.Body.Grow(0.4f);
                    little.Put(Vector3.zero, 90f);
                    (s_From, s_To, s_Wide) = (new Vector3(0.3f, 0.95f, 2.7f), new Vector3(1.1f, 0.5f, 0f), 42f);
                    break;
                case HunterDeath.Dynamite:
                    stage.Of = Actor(false, new Vector3(1.0f, 0, 0), -90f, fur);
                    stage.Other = Actor(false, Vector3.zero, 90f, lime);
                    stage.Thing = Thing("Stick", new Vector3(0.5f, 0.7f, 0f), 0f);
                    (s_From, s_To) = (new Vector3(-0.1f, 1.1f, 3.6f), new Vector3(0.0f, 0.85f, 0f));
                    break;
                case HunterDeath.Statue:
                    var stone = Killer("Grinner", 4.6f, -2.6f);
                    stone.Body.Dye(new Color(0.50f, 0.50f, 0.47f), new Color(0.78f, 0.78f, 0.74f), 0f);
                    stone.Body.Paint(new Color(0.74f, 0.74f, 0.70f), 0f, new Color(0.72f, 0.72f, 0.68f));
                    (s_From, s_To, s_Wide) = (new Vector3(0.5f, 1.35f, 4.4f), new Vector3(-0.2f, 1.0f, 0f), 56f);
                    break;
                case HunterDeath.FallingDoor:
                    stage.Of = Actor(false, new Vector3(3.6f, 0, 6f), -90f, fur);
                    stage.Thing = Thing("Door", new Vector3(4.75f, 0, 6f), -90f);
                    (s_From, s_To, s_Wide) = (new Vector3(0.9f, 1.25f, 3.2f), new Vector3(3.6f, 0.95f, 6f), 50f);
                    break;
                case HunterDeath.Shutter:
                    Killer("Grinner");
                    stage.Thing = Thing("Shutter", new Vector3(2.75f, 2.45f, 0f), 90f);
                    Thing("Frame", new Vector3(2.75f, 0, 0f), 90f);
                    (s_From, s_To, s_Wide) = (new Vector3(0.9f, 1.55f, 3.1f), new Vector3(1.55f, 0.85f, 0f), 58f);
                    break;
                case HunterDeath.Dunked:
                    Killer("Grinner");
                    (stage.Wall, stage.WallOut) = (new Vector3(3f, 3f, 0f), Vector3.left);
                    (s_From, s_To, s_Wide) = (new Vector3(0.6f, 1.6f, 4.6f), new Vector3(1.9f, 1.9f, 0f), 60f);
                    break;
                default: Killer("Grinner"); break;
            }
            s_Death = new HunterDeaths(kind, stage, (int)kind);
        }

        // For the tests: one death in the yard that is open, start to end without pictures. How long it took, and who died how.
        public static (float seconds, int pieces, int landed, bool dead, HunterDeath by, bool freed) PlayThrough(HunterDeath kind)
        {
            if (s_Camera == null)
                Enter();
            Set("d" + (int)kind);
            const float dt = 1f / 60f;
            var time = 0f;
            var one = s_Death;
            var victim = s_Lives[s_Cast.FindIndex(who => !who.Body.Heavy)];
            var killers = s_Lives.Where(life => life.Mover.Body.Heavy).ToArray();
            while (!one.Over && time < 20f)
            {
                time += dt;
                one.Step(dt);
                for (var i = 0; i < s_Cast.Count; i++)
                {
                    var me = s_Cast[i];
                    me.Step(Act("d", i, me, time), dt);
                    me.Body.Step(dt);
                    if (!float.IsFinite(me.At.sqrMagnitude + me.Speed.sqrMagnitude + me.Body.EyesAt.sqrMagnitude + me.Body.Hands[0].At.sqrMagnitude + me.Body.Hands[1].At.sqrMagnitude))
                        throw new Exception($"{kind} {time:F2}: {i} is nowhere");
                }
                foreach (var life in s_Lives)
                    life.Step(dt, s_Lives);
                HunterBlood.Now.Step(dt);
                Physics.Simulate(dt);
            }
            return (time, one.Pieces.Count, HunterBlood.Now.Fallen, victim.Dead, victim.By, killers.Take(1).All(life => !life.Directed));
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
                    face.Now = HunterFace.Mood.Scared;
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
                        face.Now = me.Now == HunterMover.State.Tumble ? HunterFace.Mood.Pain : t < 2.3f ? HunterFace.Mood.Calm : t < 5f ? HunterFace.Mood.Dizzy : HunterFace.Mood.Angry;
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
                        face.Now = me.Now == HunterMover.State.Held ? HunterFace.Mood.Terror : me.Now == HunterMover.State.Tumble ? HunterFace.Mood.Pain : HunterFace.Mood.Scared;
                        face.Voice = me.Now == HunterMover.State.Held ? 0.6f + 0.4f * Mathf.Sin(t * 14f) : 0f;
                        if (t < 1.4f) wish.Look = Toward(me.At, from);
                        else if (t < 2.8f) Go(Quaternion.Euler(0f, 35f, 0f) * -Toward(me.At, from));
                    }
                    break;
                case "face":
                    face.Now = (HunterFace.Mood)Mathf.Min(8, (int)(t / 0.9f));
                    if (t > 8.1f)
                    {
                        face.Now = who == 0 ? HunterFace.Mood.Happy : HunterFace.Mood.Hungry;
                        face.Voice = Mathf.Max(0f, Mathf.Sin(t * 19f + who)) * (0.4f + 0.6f * Mathf.PerlinNoise(t * 2.3f, who));
                    }
                    wish.Look = Quaternion.Euler(6f * Mathf.Sin(t * 1.7f), 180f + 12f * Mathf.Sin(t * 1.1f + who), 0f) * Vector3.forward;
                    break;
                case "moods":
                case "roars":
                    face.Now = (HunterFace.Mood)Mathf.Min(11, (int)(t / 1.3f));
                    break;
                case "parts": face.Now = who == 2 ? HunterFace.Mood.Dead : HunterFace.Mood.Terror; break;
                case "wounds": face.Now = who == 0 ? HunterFace.Mood.Pain : who == 1 ? HunterFace.Mood.Cry : HunterFace.Mood.Happy; break;
                case "fear":
                    var it = s_Cast[2];
                    if (who == 2)
                    {
                        var to = Toward(me.At, s_Cast[0].At);
                        wish.Look = to;
                        if (Vector3.Distance(me.At, s_Cast[0].At) > 2.9f) Go(to * 0.42f, false);
                    }
                    else
                    {
                        var far = Vector3.Distance(me.At, it.At);
                        wish.Look = (it.Body.HeadAt - me.At).normalized;
                        // One goes to the floor and cries; the other backs off, then runs, looking over its shoulder.
                        if (who == 0) wish.Cower = far < 8.5f;
                        else if (far < 8f) { wish.Way = Quaternion.Euler(0f, 25f, 0f) * -Toward(me.At, it.At); wish.Sprint = far < 5.5f; }
                    }
                    break;
                case "talk":
                case "growl":
                    // A real recording through the same listener the microphone uses.
                    face.Now = t < 1.5f ? HunterFace.Mood.Scared : HunterFace.Mood.Calm;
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
                case "handown":
                    // One real hand: near the phone and in the middle, pulling, flicked up, then a fist.
                    me.Body.Own = true;
                    wish.Look = Quaternion.Euler(8f, 0f, 0f) * Vector3.forward;
                    var pull = Mathf.Repeat(t, 0.6f) / 0.6f;
                    var real = new HunterMover.Real { Seen = true, Up = Vector3.up, Point = Vector3.forward, Fist = t > 6f, At = t < 1.5f ? new Vector3(-0.05f, -0.03f, 0.18f) : t < 4.5f ? new Vector3(0.1f, -0.12f, Mathf.Lerp(0.45f, 0.2f, pull)) : t < 5.2f ? new Vector3(0.12f, Mathf.Lerp(-0.2f, 0.15f, (t - 4.5f) / 0.3f), 0.35f) : new Vector3(0.12f, -0.08f, 0.32f) };
                    real.Pull = t is > 1.5f and < 4.5f;
                    (wish.Right, wish.Yours) = (real, true);
                    if (real.Pull) (wish.Way, wish.Sprint) = (Vector3.forward, true);
                    wish.Jump = t is > 4.6f and < 4.8f;
                    break;
                case "rest":
                    // Arms up: down it sits. Arms down: up it comes.
                    wish.Raise = t > (who == 0 ? 0.7f : 1.0f) && t < 2.6f || t > 3.8f && t < 5.2f;
                    face.Now = wish.Raise ? HunterFace.Mood.Happy : HunterFace.Mood.Calm;
                    break;
                case "tools":
                    wish.Strike = t > 1f + who * 0.95f && t < 1.3f + who * 0.95f;
                    face.Now = wish.Strike ? HunterFace.Mood.Angry : HunterFace.Mood.Hungry;
                    break;
                case "strike":
                    wish.Look = Toward(me.At, s_Cast[1 - who].At);
                    if (who == 0)
                    {
                        if (t > 0.6f && t < 1.5f && Vector3.Distance(me.At, s_Cast[1].At) > 2.3f) Go(wish.Look);
                        wish.Strike = t is > 1.0f and < 1.2f or > 3.6f and < 3.8f;
                    }
                    face.Now = who == 0 ? HunterFace.Mood.Angry : me.Now == HunterMover.State.Tumble ? HunterFace.Mood.Pain : t < 1.8f ? HunterFace.Mood.Scared : HunterFace.Mood.Dizzy;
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
                    face.Now = HunterFace.Mood.Scared;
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
            if (s_Death is { Over: true })
                s_After += 1f / k_Rate;
            if (s_Clip < 0 || s_Time >= s_Clipped[s_Clip].time || s_After > 0.8f)
            {
                foreach (var one in s_Cast)
                    if (s_Clipped[s_Clip].name.StartsWith("regal"))
                        Debug.Log($"[Hunter] {s_Clipped[s_Clip].name}: {(one.Body.Heavy ? "the monster" : "the monkey")} ended at {one.At - s_Regal}");
                do s_Clip++;
                while (s_Clip < s_Clipped.Length && s_Clips != "" && Array.IndexOf(s_Clips.Split(','), s_Clipped[s_Clip].name) < 0);
                if (s_Clip >= s_Clipped.Length)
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
                Directory.CreateDirectory($"{s_Folder}/{s_Clipped[s_Clip].name}");
                Set(s_Clipped[s_Clip].name);
            }
            var clip = s_Clipped[s_Clip].name;
            const float dt = 1f / k_Rate;
            // Two steps to a picture, as the phone's 60 a second.
            for (var half = 0; half < 2; half++)
            {
                s_Time += dt * 0.5f;
                s_Death?.Step(dt * 0.5f);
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
                foreach (var life in s_Lives)
                    life.Step(dt * 0.5f, s_Lives);
                foreach (var piece in s_Pieces)
                    piece.Step(dt * 0.5f);
                HunterBlood.Now.Step(dt * 0.5f);
                Physics.Simulate(dt * 0.5f);
                if (clip == "throw" && !s_Hit && s_Crate.linearVelocity.magnitude > 4f && Vector3.Distance(s_Crate.position, s_Cast[1].At) < 0.55f)
                {
                    s_Hit = true;
                    s_Cast[1].Struck(s_Crate.linearVelocity * s_Crate.mass, s_Crate.position);
                    s_Crate.linearVelocity *= -0.15f;
                }
            }
            // How far off the floor the lowest of each body is.
            if (clip is "fear" or "rest" && s_Shot % 30 == 0)
                foreach (var one in s_Cast)
                {
                    var baked = new Mesh();
                    one.Body.Levels[0].BakeMesh(baked);
                    var low = 9f;
                    foreach (var p in baked.vertices)
                        if (Mathf.Abs(p.x - one.At.x) < 0.09f * one.Body.Size && Mathf.Abs(p.z - one.At.z) < 0.09f * one.Body.Size)
                            low = Mathf.Min(low, p.y);
                    Debug.Log($"[Hunter] a gap {clip} {s_Time:F1} {one.Body.name}: chest {one.At.y:F2}, sits at {one.Body.Sit:F2}, lowest {low:F3}");
                    Object.DestroyImmediate(baked);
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
                    hit &= body.Cells != 0 && s_Cast[i].At.z > -50f;
                    shade.gameObject.SetActive(hit);
                    if (hit)
                    {
                        var high = floor.distance / body.Size;
                        shade.SetPositionAndRotation(floor.point + floor.normal * 0.012f, Quaternion.LookRotation(-floor.normal, Vector3.forward));
                        shade.localScale = Vector3.one * (size * (1f + high * 0.35f)) * Mathf.Clamp01(j == 0 ? 1.4f - high * 0.32f : 1.15f - high * 1.7f);
                    }
                }
            var lead = s_Cast[clip == "throw" ? 1 : 0];
            if (clip == "dead")
            {
                // Through the eyes of the one it happens to.
                var (me, by) = (s_Lives[0], s_Cast[1].Body.HeadAt);
                if (!me.Dead)
                    me.SeenFrom(me.Mover.Body.EyesAt);
                me.Mover.Body.Own = !me.Dead;
                me.Colour();
                var eye = me.View(-90f);
                s_Aim = s_Time < 0.05f ? by : Vector3.Lerp(s_Aim, me.Dead ? (by + me.Mover.At) / 2f : by, 0.12f);
                s_Camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(s_Aim - eye));
                s_Camera.fieldOfView = 92f;
            }
            else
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
                    _ when s_Death != null => (s_From - s_To, s_To, s_Wide),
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
                    "moods" => (new Vector3(-0.30f, 0.12f, -1.25f), new Vector3(0f, 0.86f, 0f), 36f),
                    "roars" => (new Vector3(-0.6f, 0.1f, -2.4f), new Vector3(0f, 2.0f, 0f), 40f),
                    "fear" => (s_Time < 6.5f ? new Vector3(0.75f, 0.35f, -1.9f) : new Vector3(-1.3f, 0.5f, -3.4f), s_Time < 6.5f ? new Vector3(-0.55f, 0.72f, 0.2f) : new Vector3(0.6f, 0.95f, 0.1f), 50f),
                    "parts" => (new Vector3(0f, 0.9f, -4.4f), new Vector3(0f, 0.45f, 0f), 66f),
                    "wounds" => (new Vector3(-0.2f, 0.5f, -3.3f), new Vector3(0.35f, 0.85f, 0f), 50f),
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
            HunterBlood.Now.Draw(s_Camera.transform.position);
            s_Camera.Render();
            RenderTexture.active = s_Target;
            s_Image.ReadPixels(new Rect(0, 0, 960, 640), 0, 0);
            RenderTexture.active = null;
            File.WriteAllBytes($"{s_Folder}/{clip}/{s_Shot++:D4}.jpg", s_Image.EncodeToJPG(90));
        }
    }
}
