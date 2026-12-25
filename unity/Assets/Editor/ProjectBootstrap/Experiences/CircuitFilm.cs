using System;
using System.IO;
using System.Linq;
using BombayBlues.Experiences;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ProjectBootstrap
{
    // Pictures of Night Circuit to judge its look by: every circuit from the driver's seat and from above, the pits with a
    // crew at work, and a car with each thing that can break. The cars drive themselves.
    //   Unity -batchmode -projectPath unity -executeMethod ProjectBootstrap.CircuitFilm.Run -film <folder> [-show 0,3,pits,hurt]
    internal static class CircuitFilm
    {
        public static void Run()
        {
            var all = Environment.GetCommandLineArgs();
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                var folder = all[Array.IndexOf(all, "-film") + 1];
                Directory.CreateDirectory(folder);
                var show = Array.IndexOf(all, "-show");
                Film(folder, show < 0 ? Enumerable.Range(0, CircuitPlace.All.Length).Select(i => i.ToString()).Append("pits").Append("hurt").ToArray() : all[show + 1].Split(','));
                EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Debug.LogError($"[Circuit] {exception}");
                EditorApplication.Exit(1);
            }
        }

        static CircuitStage s_Stage;
        static Camera s_Camera;
        static CircuitLine s_Line;
        static CircuitTrack s_Track;
        static RenderTexture s_Target;
        static Texture2D s_Image;
        static float s_Time = 20f;

        static void Film(string folder, string[] shows)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            s_Stage = CircuitStageSetup.Build(null);
            static long Triangles(Component of) => of.GetComponentsInChildren<MeshFilter>(true).Sum(f => f.sharedMesh == null ? 0L : (long)f.sharedMesh.GetIndexCount(0) / 3);
            var cars = s_Stage.GetComponentsInChildren<CircuitBody>(true);
            Debug.Log($"[Circuit] your car {Triangles(cars[0]):N0} triangles, a rival {Triangles(cars[1].Whole):N0} near and {Triangles(cars[1].Far):N0} far, a crew {Triangles(s_Stage.GetComponentInChildren<CircuitCrew>(true)):N0}");
            s_Camera = new GameObject("Eye").AddComponent<Camera>();
            (s_Camera.nearClipPlane, s_Camera.farClipPlane, s_Camera.fieldOfView) = (0.05f, 7000f, 72f);
            (s_Camera.clearFlags, s_Camera.backgroundColor) = (CameraClearFlags.SolidColor, Color.black);
            s_Camera.targetTexture = s_Target = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            s_Image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            s_Stage.Begin(s_Camera.transform);
            foreach (var show in shows)
                if (show == "pits")
                    Pits(folder);
                else if (show == "hurt")
                    Hurt(folder);
                else
                    Tour(folder, int.Parse(show));
        }

        static void Go(int which)
        {
            if (s_Track != null)
                UnityEngine.Object.DestroyImmediate(s_Track.gameObject);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            s_Line = CircuitPlace.All[which].Line;
            s_Track = CircuitPlaceSetup.Place(CircuitPlace.All[which], null);
            s_Stage.Use(s_Line, s_Track);
            var meshes = s_Track.GetComponentsInChildren<MeshFilter>();
            Debug.Log($"[Circuit] {CircuitPlace.All[which].Name}: {meshes.Sum(f => (long)f.sharedMesh.GetIndexCount(0) / 3):N0} triangles in {meshes.Length} pieces, built in {watch.Elapsed.TotalSeconds:F0} s");
        }

        static void Shoot(string path)
        {
            s_Camera.Render();
            RenderTexture.active = s_Target;
            s_Image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            RenderTexture.active = null;
            File.WriteAllBytes(path + ".jpg", s_Image.EncodeToJPG(90));
        }

        // From the seat.
        static void Sit(string path, float turn = 0f)
        {
            s_Stage.Show(s_Time += 0.03f, Matrix4x4.identity);
            s_Stage.Behind.Render();
            s_Camera.transform.SetPositionAndRotation(CircuitStage.Seat + s_Stage.Head.Off, Quaternion.Euler(3f, turn, 0f) * Quaternion.Euler(0f, 0f, s_Stage.Head.Tip * Mathf.Rad2Deg));
            Shoot(path);
        }

        // A car's place on the ground; its own knows no height.
        static Vector3 On(CircuitCar car) => car.At + Vector3.up * car.RoadHigh;

        // From a place on the circuit, looking at another.
        static void Stand(string path, Vector3 eye, Vector3 at)
        {
            s_Stage.Show(s_Time += 0.03f, Matrix4x4.identity, true, Matrix4x4.TRS(eye, Quaternion.LookRotation(at - eye), Vector3.one));
            s_Camera.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Shoot(path);
        }

        static void Field(int condition, float at, float speed = 0.85f)
        {
            var places = new (float, float, float, float, bool)[s_Stage.Most];
            for (var i = 0; i < places.Length; i++)
                places[i] = (at + (i == 0 ? 0f : i < 8 ? i * 17f - 2f : (7 - i) * 15f), i % 2 == 0 ? 1.4f : -1.2f, speed, 0.9f, false);
            places[0].Item2 = 0f;
            s_Stage.Grid(condition, places);
        }

        static void Tour(string folder, int which)
        {
            Go(which);
            var id = CircuitPlace.All[which].Id;
            for (var shot = 0; shot < 7; shot++)
            {
                var condition = shot < 5 ? 0 : shot - 4;
                Field(condition, s_Line.Length * (shot == 0 ? 0.985f : shot == 1 ? 0.115f : shot < 5 ? shot * 0.205f : shot == 5 ? 0.31f : 0.62f) - 60f);
                for (var i = 0; i < 80; i++)
                    s_Stage.Step(1f / 60f);
                Sit($"{folder}/{id}-{shot}");
            }
            Field(0, 0f);
            // From a crane over the start, along the straight and out over the rest.
            var crane = s_Line.Point(-150f, 26f) + Vector3.up * 75f;
            Stand($"{folder}/{id}-above", crane, s_Line.Middle(130f));
            Vector3 middle = Vector3.zero;
            for (var at = 0; at < 20; at++)
                middle += s_Line.Middle(s_Line.Length * at / 20f) / 20f;
            Stand($"{folder}/{id}-across", crane + Vector3.up * 60f, middle);
        }

        // Your stop, seen from the wall and from the seat.
        static void Pits(string folder)
        {
            Go(0);
            Field(0, s_Line.PitIn - 180f, 0.5f);
            var (cars, pilots) = (s_Stage.Cars, s_Stage.Pilots);
            var times = new CircuitTimes(cars, s_Line.Length, 7);
            var pits = s_Stage.Pits = new CircuitPits(s_Line, cars, pilots, times, 7, 0f);
            cars[0].Fuel = 20f;
            pilots[0].Pit = pilots[3].Pit = true;
            var taken = 0;
            for (var i = 0; i < 60 * 60 && taken < 6; i++)
            {
                s_Stage.Step(1f / 60f);
                times.Follow(cars, i / 60f);
                pits.Move(1f / 60f);
                ref var stop = ref pits.Stops[0];
                var box = s_Line.Box(CircuitPits.BoxOf(0));
                if (taken == 0 && stop.Now == CircuitPits.Step.Lane && pits.Miss(0).along > -45f)
                {
                    Sit($"{folder}/pits-in");
                    Stand($"{folder}/pits-lane", s_Line.Point(box + 34f, -s_Line.Base - 2.5f, 2.2f), s_Line.Point(box - 6f, -s_Line.Base - 7f, 0.8f));
                    taken++;
                }
                // The crews follow the clock that Show moves.
                else if (stop.Now is CircuitPits.Step.Work or CircuitPits.Step.Wait)
                {
                    s_Stage.Show(s_Time += 1f / 60f, Matrix4x4.identity);
                    if (taken is > 0 and < 5 && stop.Time > new[] { 0f, 0.4f, 1.0f, 1.9f, 2.6f }[taken])
                    {
                        Stand($"{folder}/pits-{taken}", On(cars[0]) + cars[0].Ahead * (taken % 2 == 0 ? 3.9f : -4.6f) + cars[0].Right * (taken > 2 ? -3.4f : 3.6f) + Vector3.up * 1.75f, On(cars[0]) + Vector3.up * 0.6f);
                        Sit($"{folder}/pits-{taken}-seat", taken % 2 == 0 ? 28f : -28f);
                        taken++;
                    }
                }
                else if (taken == 5)
                {
                    Sit($"{folder}/pits-out");
                    taken++;
                }
            }
            Debug.Log($"[Circuit] the pits: {taken} of 6 pictures, stop took {pits.Stops[0].Need:F1} s, {pits.Stops[0].From:F0} to {pits.Stops[0].To:F0} kg, on {cars[0].Tyre}");
        }

        // One thing broken at a time, from outside and from the seat.
        static void Hurt(string folder)
        {
            if (s_Track == null || s_Track.Id != CircuitPlace.All[0].Id)
                Go(0);
            void One(string name, Action<CircuitCar> hurt, float beside, float ahead, float up = 1.3f, float seconds = 1.6f, bool each = false, int condition = 0)
            {
                Field(condition, 60f, 0.55f);
                var car = s_Stage.Cars[0];
                hurt(car);
                for (var t = 0f; t < seconds; t += 1f / 60f)
                {
                    if (each)
                        hurt(car);
                    s_Stage.Step(1f / 60f);
                }
                Stand($"{folder}/hurt-{name}", On(car) + car.Right * beside + car.Ahead * ahead + Vector3.up * up, On(car) + Vector3.up * 0.45f);
                Sit($"{folder}/hurt-{name}-seat");
            }
            One("new", _ => { }, 3.2f, 3.6f);
            One("wing", c => c.FrontWing = 0.35f, 2.2f, 4.2f);
            One("arm", c => (c.Wheels[1].Arm, c.Wheels[1].Toe, c.FrontWing) = (0.25f, 0.08f, 0.6f), 2.4f, 4.4f, 1f);
            One("burst", c => c.Pop(3), 3.4f, -3.2f, 0.9f);
            One("wheel", c => c.Tear(1), 3.4f, 3.4f, 1.5f, 0.35f);
            One("hot", c => c.Hot = 146f, 4.5f, -11f, 1.8f, 1.6f, true);
            One("fire", c => (c.Fire, c.Hot) = (Mathf.Max(c.Fire, 0.6f), 160f), -4.5f, -9f, 1.8f, 1.8f, true);
            One("fire-night", c => (c.Fire, c.Hot) = (Mathf.Max(c.Fire, 0.6f), 160f), -4.5f, -9f, 1.8f, 1.8f, true, 1);
            One("brakes", c => { for (var i = 0; i < 4; i++) c.Wheels[i].Disc = 1150f; }, 2.8f, 2.4f, 0.9f, 0.6f, true, 1);
        }
    }
}
