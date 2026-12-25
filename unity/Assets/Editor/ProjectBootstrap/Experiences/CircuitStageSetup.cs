using System;
using System.IO;
using System.Linq;
using BombayBlues.Experiences;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ProjectBootstrap
{
    // Puts together what CircuitStage shows: twenty-one cars, their smoke and lamps, two pit crews, the rain and your visor;
    // and saves each circuit as a scene of its own for the game to fetch.
    internal static class CircuitStageSetup
    {
        // Your visor: a piece of a ball that turns with your head and covers all you see, hands and wheel too. uv0 = how far
        // over it (as if it were 0.8 m away) from the point under your chin where the air first meets it, so everything the air
        // does to a drop is a straight line away from there: up in the middle, flatter towards the sides.
        static Mesh Glass()
        {
            var shaper = new NatureKit.Shaper();
            const int columns = 56, rows = 36;
            const float radius = 0.40f, seen = 0.80f;
            var first = Quaternion.Euler(56f, 0f, 0f);
            for (var c = 0; c <= columns; c++)
                for (var r = 0; r <= rows; r++)
                {
                    float turn = Mathf.Lerp(-1.75f, 1.75f, c / (float)columns), up = Mathf.Lerp(-0.95f, 1.25f, r / (float)rows);
                    var out1 = new Vector3(Mathf.Sin(turn) * Mathf.Cos(up), Mathf.Sin(up), Mathf.Cos(turn) * Mathf.Cos(up));
                    var from = Quaternion.Inverse(first) * out1;
                    var far = Mathf.Acos(Mathf.Clamp(from.z, -1f, 1f));
                    shaper.Add(out1 * radius, out1, new Color(1f, 1f, 1f, Mathf.InverseLerp(1.25f, 0.95f, up) * Mathf.InverseLerp(1.75f, 1.35f, Mathf.Abs(turn))), new Vector2(from.x, from.y).normalized * (far * seen));
                    if (c == 0 || r == 0)
                        continue;
                    int d = shaper.Points.Count - 1, b = d - 1, a = b - rows - 1, e = d - rows - 1;
                    shaper.Triangle(a, b, d);
                    shaper.Triangle(a, d, e);
                }
            return shaper.Mesh();
        }

        // kind: 0 rain round you, 1 water off a car's wheels, 6 smoke and dust off them.
        static Mesh Rain(int drops, float kind = 0f)
        {
            var random = new System.Random(4);
            var shaper = new NatureKit.Shaper();
            for (var i = 0; i < drops; i++)
            {
                float Next() => (float)random.NextDouble();
                var place = new Vector3(Next(), Next(), Next());
                var seed = new Vector2(Next(), kind);
                var first = shaper.Points.Count;
                foreach (var corner in new[] { new Vector2(-1, -1), new Vector2(-1, 1), new Vector2(1, 1), new Vector2(1, -1) })
                    shaper.Add(place, Vector3.up, Color.white, corner, seed);
                shaper.Triangle(first, first + 1, first + 2);
                shaper.Triangle(first, first + 2, first + 3);
            }
            var mesh = shaper.Mesh();
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 60f);
            return mesh;
        }

        // The game to try on a PC (DeskBuild).
        internal static void Game(string folder)
        {
            var root = new GameObject("Night Circuit game");
            var game = root.AddComponent<CircuitGame>();
            var voice = new GameObject("Voice").AddComponent<CircuitVoice>();
            voice.transform.SetParent(root.transform, false);
            FootballSetup.Fill(game, ("m_Stage", Build(root.transform)), ("m_Voice", voice), ("m_OverText", Shader.Find("TextMeshPro/Mobile/Distance Field Overlay")), ("m_OverShape", Shader.Find("BombayBlues/Over UI")));
        }

        internal static string[] Scenes => Array.ConvertAll(CircuitPlace.All, place => $"{CircuitSetup.Folder}/Circuit {place.Id}.unity");

        // Only what has changed is built again: the code that builds it is the measure.
        internal static void Circuits()
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var made = string.Join(" ", new[] { "CircuitPlaceSetup.cs", "CircuitRoadside.cs", "CircuitScenery.cs" }.Select(f => AssetDatabase.GetAssetDependencyHash("Assets/Editor/ProjectBootstrap/Experiences/" + f).ToString()))
                + AssetDatabase.GetAssetDependencyHash("Assets/BombayBlues/Scripts/Experiences/Circuit/CircuitPlaces.cs") + AssetDatabase.GetAssetDependencyHash("Assets/BombayBlues/Scripts/Experiences/Circuit/CircuitLine.cs");
            var note = CircuitSetup.Folder + "/circuits.txt";
            if (Scenes.All(File.Exists) && File.Exists(note) && File.ReadAllText(note) == made)
                return;
            for (var i = 0; i < Scenes.Length; i++)
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                CircuitPlaceSetup.Place(CircuitPlace.All[i], null);
                EditorSceneManager.SaveScene(scene, Scenes[i]);
            }
            File.WriteAllText(note, made);
            Debug.Log($"[Circuit] nine circuits built in {watch.Elapsed.TotalSeconds:F0} s");
        }

        internal static CircuitStage Build(Transform parent)
        {
            StereoBuilder.EnsureFolder(CircuitSetup.Folder);
            var importer = (ModelImporter)AssetImporter.GetAtPath(CircuitSetup.Art + "Car.fbx");
            if (importer.materialImportMode != ModelImporterMaterialImportMode.None)
            {
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.importAnimation = false;
                importer.SaveAndReimport();
            }
            var root = new GameObject("Night Circuit").transform;
            root.SetParent(parent, false);
            var world = new GameObject("World").transform;
            world.SetParent(root, false);

            var sky = GameObject.CreatePrimitive(PrimitiveType.Sphere).transform;
            sky.GetComponent<Renderer>().sharedMaterial = CircuitSetup.Dress("Sky", "Circuit Sky");
            sky.localScale = Vector3.one * 6000f;
            sky.SetParent(root, false);
            Object.DestroyImmediate(sky.GetComponent<Collider>());

            var wheel = CircuitSetup.Picture("wheel");
            Material Paint(string name) => CircuitSetup.Dress(name, "Circuit Car", ("_Livery", CircuitSetup.Picture(name)), ("_Face", wheel), ("_Digits", CircuitSetup.Picture("digits", linear: true)), ("_Cockpit", CircuitSetup.Picture("cockpit")));
            var mine = Paint("car");
            mine.SetTexture("_Dash", CircuitSetup.Picture("dash"));
            var you = CircuitSetup.Build("You", world, mine, true);
            const int many = 20;
            var rivals = new CircuitBody[many];
            var rainMaterial = CircuitSetup.Dress("Rain", "Circuit Rain");
            void Water(string name, Transform under, int drops, float kind = 0f)
            {
                var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(under, false);
                go.GetComponent<MeshFilter>().sharedMesh = Rain(drops, kind);
                go.GetComponent<MeshRenderer>().sharedMaterial = rainMaterial;
            }
            void Lights(Transform under, bool tail)
            {
                var shaper = new NatureKit.Shaper();
                CircuitSetup.Glow(shaper, new Vector3(1.38f, 3.2f, -1.6f), 1f, 4f);
                if (tail)
                    CircuitSetup.Glow(shaper, new Vector3(0f, 0.42f, -4.35f), 0.75f, 3f);
                var mesh = shaper.Mesh();
                mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 12f);
                var go = new GameObject("Lights", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(under, false);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                go.GetComponent<MeshRenderer>().sharedMaterial = rainMaterial;
            }
            Water("Rain", root, 2600);
            Lights(you.transform, false);
            var sun = new NatureKit.Shaper();
            CircuitSetup.Glow(sun, Vector3.zero, 1f, 7f);
            var glare = new GameObject("Glare", typeof(MeshFilter), typeof(MeshRenderer));
            glare.transform.SetParent(root, false);
            var wide = sun.Mesh();
            wide.bounds = new Bounds(Vector3.zero, Vector3.one * 60f);
            glare.GetComponent<MeshFilter>().sharedMesh = wide;
            glare.GetComponent<MeshRenderer>().sharedMaterial = rainMaterial;
            var glass = new GameObject("Glass", typeof(MeshFilter), typeof(MeshRenderer));
            glass.GetComponent<MeshFilter>().sharedMesh = Glass();
            glass.GetComponent<MeshRenderer>().sharedMaterial = CircuitSetup.Dress("Glass", "Circuit Glass");
            var marks = new GameObject("Marks", typeof(CircuitMarks)).GetComponent<CircuitMarks>();
            marks.transform.SetParent(world, false);
            marks.GetComponent<MeshRenderer>().sharedMaterial = rainMaterial;
            var clouds = new GameObject("Dust", typeof(MeshFilter), typeof(MeshRenderer));
            clouds.transform.SetParent(world, false);
            clouds.GetComponent<MeshRenderer>().sharedMaterial = CircuitSetup.Dress("Dust", "Circuit Dust");
            var teams = Enumerable.Range(0, 10).Select(i => Paint("rival-" + i)).ToArray();
            for (var i = 0; i < many; i++)
            {
                rivals[i] = CircuitSetup.Build("Rival " + i, world, teams[i % 10], false);
                Water("Spray", rivals[i].transform, 110, 1f);
                Lights(rivals[i].transform, true);
            }

            var behind = new GameObject("Behind").AddComponent<Camera>();
            (behind.nearClipPlane, behind.farClipPlane, behind.fieldOfView, behind.depth) = (0.3f, 7000f, 22f, -5f);
            (behind.clearFlags, behind.backgroundColor) = (CameraClearFlags.SolidColor, Color.black);
            behind.transform.SetParent(you.transform, false);
            behind.transform.SetLocalPositionAndRotation(new Vector3(0f, 1.05f, -4.8f), Quaternion.Euler(0f, 180f, 0f));

            var stage = root.gameObject.AddComponent<CircuitStage>();
            FootballSetup.Fill(stage, ("m_World", world), ("m_Sky", sky), ("m_Marks", marks), ("m_Clouds", clouds.GetComponent<MeshFilter>()), ("m_Glass", glass), ("m_Glare", glare), ("m_Behind", behind));
            var fields = new SerializedObject(stage);
            void List(string name, Object[] things)
            {
                var list = fields.FindProperty(name);
                list.arraySize = things.Length;
                for (var i = 0; i < things.Length; i++)
                    list.GetArrayElementAtIndex(i).objectReferenceValue = things[i];
            }
            List("m_Bodies", new Object[] { you }.Concat(rivals).ToArray());
            List("m_Crews", new Object[] { CircuitSetup.Crew(world, mine), CircuitSetup.Crew(world, mine) });
            fields.ApplyModifiedPropertiesWithoutUndo();
            return stage;
        }
    }
}
