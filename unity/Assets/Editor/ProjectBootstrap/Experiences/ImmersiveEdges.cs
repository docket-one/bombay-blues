using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using BombayBlues.Platform;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace ProjectBootstrap
{
    // Immersive 3D's moving-edge test. Plays a made-up six second film whose depth is known (people crossing a
    // brick wall, thin posts, subtitles, a pan and two cuts) through the code that ships: ImmersiveDepth's timing,
    // the phone's own Java DepthFilter and the screen shader. The depth model is imitated: right on average, but
    // soft at the edges, drifting in scale and as late as it is on a phone.
    //   Unity -batchmode -projectPath unity -executeMethod ProjectBootstrap.ImmersiveEdges.Run -edges <folder>
    // Runs once with a phone that answers in 0.15 s and once in 0.3 s, writes the numbers and pictures, and exits 1 if
    // any figure is past its limit. It says nothing about comfort, heat or the real model.
    internal static class ImmersiveEdges
    {
        const int W = 1280, H = 720, N = 256, k_Frames = 180;
        static readonly float[] k_Cuts = { 3f, 4.5f };

        // Stands in for the phone: hands the picture to the Java filter and gives the map back late.
        sealed class LatePhone : IVisualMedia
        {
            public float Now, Late;
            public Func<byte[]> Depth;      // the model's answer for the picture on screen now
            readonly Process java;
            readonly byte[] map = new byte[N*N*4];
            float ready = -1;
            public readonly List<float> Asked = new();
            public LatePhone(string folder, float late)
            {
                Late = late;
                string bin = Path.Combine(EditorApplication.applicationContentsPath, "PlaybackEngines/AndroidPlayer/OpenJDK/bin/");
                string classes = Path.Combine(folder, "classes");
                Directory.CreateDirectory(classes);
                Start(bin+"javac", $"-d \"{classes}\" Assets/Plugins/Android/BBBridge.androidlib/src/main/java/com/bombayblues/bridge/DepthFilter.java Tools/DepthFilterServer.java", false).WaitForExit();
                java = Start(bin+"java", $"-cp \"{classes}\" com.bombayblues.bridge.DepthFilterServer", true);
            }
            static Process Start(string exe, string arguments, bool piped) => Process.Start(new ProcessStartInfo(exe, arguments)
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = piped, RedirectStandardOutput = piped,
                WorkingDirectory = Directory.GetParent(Application.dataPath)!.FullName,
            });
            public int DepthState => ready < 0 ? 1 : Now >= ready ? 3 : 2;
            public void Estimate(byte[] rgba, bool reset)
            {
                Asked.Add(Now);
                var to = java.StandardInput.BaseStream;
                to.WriteByte(reset ? (byte)1 : (byte)0);
                to.Write(rgba, 0, rgba.Length);
                var answer = Depth();
                to.Write(answer, 0, answer.Length);
                to.Flush();
                for (int got = 0; got < map.Length;)
                {
                    int read = java.StandardOutput.BaseStream.Read(map, got, map.Length-got);
                    if (read <= 0) throw new IOException("The Java filter stopped");
                    got += read;
                }
                ready = Now+Late;
            }
            public void Receive(Texture2D target) { target.LoadRawTextureData(map); target.Apply(false); ready = -1; }
            public void CloseDepth() { }
            public void Dispose() { java.StandardInput.Close(); if (!java.WaitForExit(2000)) java.Kill(); }
            public void Pick(bool live) { }
            public void Hall(byte[] packed) { }
            public string Status => "";
            public bool Read(ref Texture2D texture) => false;
            public void Stop() { }
        }

        public static void Run()
        {
            var arguments = Environment.GetCommandLineArgs();
            string Argument(string name, string otherwise) => Array.IndexOf(arguments, name) is var i and >= 0 ? arguments[i+1] : otherwise;
            string folder = Argument("-edges", "");
            bool good = Play(folder+"/quick", .15f);
            good &= Play(folder+"/slow", .3f);
            EditorApplication.Exit(good ? 0 : 1);
        }

        // The most each figure may be on average once a shot has settled. depth is the least it may be.
        static readonly Dictionary<string, float> k_Limits = new()
        {
            ["depth"] = 4, ["depth_change"] = .08f, ["edge_wrong_%"] = 22, ["repeated_px_per_100"] = .03f,
            ["back_shimmer"] = .05f, ["wrong_way_%"] = .4f, ["text_bend"] = .03f, ["text_jitter"] = .05f,
        };

        static bool Play(string folder, float late)
        {
            Directory.CreateDirectory(folder);
            s_Depth = float.NaN;

            var scene = new Material(Shader.Find("Hidden/BombayBlues/ImmersiveEdges"));
            var left = new Material(Shader.Find("BombayBlues/Screen"));
            var right = new Material(left);
            var film = new RenderTexture(W, H, 0, RenderTextureFormat.ARGB32) { useMipMap = true, autoGenerateMips = true };
            var truth = new RenderTexture(W, H, 0, RenderTextureFormat.ARGBFloat) { filterMode = FilterMode.Point };
            var small = new RenderTexture(N, N, 0, RenderTextureFormat.ARGBFloat);
            var probe = new RenderTexture(W, H, 0, RenderTextureFormat.ARGBFloat);
            var eye = new RenderTexture(W, H, 0, RenderTextureFormat.ARGB32);
            left.SetTexture("_MainTex", film);
            right.SetTexture("_MainTex", film);

            using var phone = new LatePhone(folder, late);
            var type = typeof(BombayBlues.Experiences.CinemaDemo).Assembly.GetType("BombayBlues.Experiences.ImmersiveDepth");
            var depth = (IDisposable)Activator.CreateInstance(type, phone, left, right);
            var tick = type.GetMethod("Tick", BindingFlags.Instance | BindingFlags.NonPublic);
            var failed = type.GetProperty("Failed");

            var rows = new List<Dictionary<string, float>>();
            float[] offsetBefore = null, layerBefore = null;
            for (int step = 0; step < k_Frames*2; step++)
            {
                float now = step/60f;
                bool fresh = step%2 == 0;
                if (fresh)
                {
                    scene.SetFloat("_Clock", now+.001f);
                    Graphics.Blit(null, film, scene, 0);
                    Graphics.Blit(null, truth, scene, 1);
                }
                phone.Depth = () => { Graphics.Blit(truth, small); return Imitate(Read(small), phone.Asked.Count-1); };
                phone.Now = now;
                tick.Invoke(depth, new object[] { film, false, (long)(step/2), 100+now, 1/60f });
                AsyncGPUReadback.WaitAllRequests();
                if ((bool)failed.GetValue(depth)) { Debug.LogError("[ImmersiveEdges] The depth engine gave up"); return false; }
                if (!fresh) continue;

                scene.SetTexture("_StereoDepth", right.GetTexture("_StereoDepth"));
                scene.SetTexture("_MainTex", film);
                scene.SetFloat("_EyeShift", right.GetFloat("_EyeShift"));
                Graphics.Blit(film, probe, scene, 2);
                var where = Read(probe);
                var known = Read(truth);
                var offset = new float[W*H];
                var layer = new float[W*H];
                var real = new float[W*H];
                for (int i = 0; i < W*H; i++) { offset[i] = where[i].r*W; layer[i] = known[i].g; real[i] = known[i].r; }
                rows.Add(Measure(now, offset, layer, real, offsetBefore, layerBefore));
                offsetBefore = offset; layerBefore = layer;

                int frame = step/2;
                if (frame is 15 or 45 or 60 or 91 or 94 or 110 or 136 or 139 or 155)
                {
                    Save(film, $"{folder}/{frame:000}-film.png");
                    Graphics.Blit(film, eye, left, 0); Save(eye, $"{folder}/{frame:000}-left.png");
                    Graphics.Blit(film, eye, right, 0); Save(eye, $"{folder}/{frame:000}-right.png");
                    var map = new Texture2D(W, H, TextureFormat.RGB24, false);
                    map.SetPixels(offset.Select(o => new Color(.5f+o/9f, .5f+o/9f, .5f+o/9f)).ToArray());
                    File.WriteAllBytes($"{folder}/{frame:000}-shift.png", map.EncodeToPNG());
                    Object.DestroyImmediate(map);
                }
            }
            depth.Dispose();

            var keys = rows[2].Keys.ToList();
            File.WriteAllLines(folder+"/numbers.csv", rows.Select(r => string.Join(",", keys.Select(k => r.TryGetValue(k, out float v) ? v.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture) : ""))).Prepend(string.Join(",", keys)));
            bool Settled(float t) => t > .6f && k_Cuts.All(c => t < c || t > c+.6f);
            var summary = new List<string> { $"model late by {late*1000:0} ms, {phone.Asked.Count} maps in {k_Frames/30f:0} s" };
            bool good = true;
            foreach (string key in keys.Skip(1))
            {
                float[] Of(Func<float, bool> when) => rows.Where(r => when(r["time"]) && r.ContainsKey(key) && !float.IsNaN(r[key])).Select(r => r[key]).ToArray();
                float[] settled = Of(Settled), cut = Of(t => k_Cuts.Any(c => t >= c && t < c+.35f));
                if (settled.Length == 0) continue;
                float mean = settled.Average();
                bool fine = key == "depth" ? mean >= k_Limits[key] : mean <= k_Limits[key];
                if (key == "wrong_way_%") fine &= cut.Average() < 1;    // the last shot's depth must not show in the next
                good &= fine;
                summary.Add($"{(fine ? "ok  " : "FAIL")} {key,-20} mean {mean,7:0.000}  spread {Mathf.Sqrt(settled.Average(v => (v-mean)*(v-mean))),7:0.000}  worst {settled.Max(),7:0.000}  after cuts {(cut.Length > 0 ? cut.Average() : 0),7:0.000}");
            }
            File.WriteAllLines(folder+"/summary.txt", summary);
            Debug.Log("[ImmersiveEdges]\n"+string.Join("\n", summary));
            foreach (var made in new Object[] { scene, left, right, film, truth, small, probe, eye }) Object.DestroyImmediate(made);
            return good;
        }

        // What a small depth model gets wrong: soft edges, a scale and offset that drift from picture to picture,
        // broad blotches, and no idea what subtitles are. Top row first, as the model writes it.
        static byte[] Imitate(Color[] truth, int count)
        {
            var random = new System.Random(count*7919+1);
            float scale = 640*(1+.06f*(float)(random.NextDouble()*2-1)), rise = 180+30*(float)(random.NextDouble()*2-1);
            float px = (float)random.NextDouble()*6, py = (float)random.NextDouble()*6;
            var line = new float[N*N];
            var soft = new float[N*N];
            float[] weight = { .06f, .12f, .2f, .24f, .2f, .12f, .06f };
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                for (int k = -3; k <= 3; k++) line[y*N+x] += weight[k+3]*(truth[y*N+Mathf.Clamp(x+k, 0, N-1)].r+(truth[y*N+Mathf.Clamp(x+k, 0, N-1)].g > 4.5f ? .15f : 0));
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                for (int k = -3; k <= 3; k++) soft[y*N+x] += weight[k+3]*line[Mathf.Clamp(y+k, 0, N-1)*N+x];
                soft[y*N+x] += .025f*Mathf.Sin(x*.05f+px)*Mathf.Sin(y*.06f+py);
            }
            var bytes = new byte[N*N*4];
            var row = new float[N];
            for (int y = 0; y < N; y++)
            {
                for (int x = 0; x < N; x++) row[x] = rise+scale*soft[(N-1-y)*N+x];
                Buffer.BlockCopy(row, 0, bytes, y*N*4, N*4);
            }
            return bytes;
        }

        // Everything is in pixels of the 1280-wide picture, for the right eye.
        static Dictionary<string, float> Measure(float now, float[] offset, float[] layer, float[] real, float[] before, float[] layerBefore)
        {
            var shown = new int[W*H];
            Parallel.For(0, H, y => { for (int x = 0; x < W; x++) shown[y*W+x] = Mathf.RoundToInt(layer[y*W+Mathf.Clamp(Mathf.RoundToInt(x+offset[y*W+x]), 0, W-1)]); });
            float Middle(Func<int, bool> which)
            {
                var values = new List<float>();
                for (int i = 0; i < W*H; i += 3) if (which(i)) values.Add(offset[i]);
                if (values.Count < 40) return float.NaN;
                values.Sort();
                return values[values.Count/2];
            }
            var near = new bool[W*H];           // within 14 pixels of a person's or block's outline, along the row
            var beside = new bool[W*H];         // within 40
            Parallel.For(0, H, y =>
            {
                for (int x = 1; x < W; x++)
                {
                    int a = Mathf.RoundToInt(layer[y*W+x]), b = Mathf.RoundToInt(layer[y*W+x-1]);
                    if (a == b || (a is < 2 or > 4 && b is < 2 or > 4)) continue;
                    for (int k = -40; k < 40; k++) if (x+k >= 0 && x+k < W) { beside[y*W+x+k] = true; if (k >= -14 && k < 14) near[y*W+x+k] = true; }
                }
            });
            bool High(int i) => i >= W*H/4;     // clear of the ground, whose own depth slopes
            float person = Middle(i => shown[i] is 2 or 3 or 4 && real[i] > .7f && High(i)), back = Middle(i => shown[i] == 0 && !beside[i] && High(i));
            double wrong = 0, edge = 0, fold = 0, foldRows = 0, still = 0, stills = 0, wrongWay = 0, ways = 0;
            var gap = Mathf.Max(Mathf.Abs(person-back), .5f);
            for (int y = H/4; y < H; y++)
                for (int x = 1; x < W; x++)
                {
                    int i = y*W+x;
                    if (near[i] && !float.IsNaN(person+back) && shown[i] is 0 or 2 or 4)
                    {
                        edge++;
                        // How far this pixel is from moving with its own surface, as a share of the depth between the two.
                        wrong += Mathf.Min(1, Mathf.Abs(offset[i]-(shown[i] == 0 ? back : person))/gap);
                    }
                    if (near[i]) { fold += Mathf.Max(0, offset[i-1]-offset[i]-1); foldRows++; }
                    if (before != null && !beside[i] && layer[i] == 0 && layerBefore[i] == 0) { still += Mathf.Abs(offset[i]-before[i]); stills++; }
                    if (real[i] is > .7f or < .2f) { ways++; if (Mathf.Abs(offset[i]) > .8f && offset[i] > 0 != real[i] > .5f) wrongWay++; }
                }
            float textMean = 0, textSquare = 0; int text = 0; float textJitter = 0;
            for (int i = 0; i < W*H; i++)
                if (layer[i] == 5) { text++; textMean += offset[i]; textSquare += offset[i]*offset[i]; if (before != null) textJitter += Mathf.Abs(offset[i]-before[i]); }
            var row = new Dictionary<string, float>
            {
                ["time"] = now,
                ["depth"] = person-back,                                       // how far apart near and far are drawn
                ["depth_change"] = float.NaN,
                ["edge_wrong_%"] = edge > 0 ? (float)(100*wrong/edge) : float.NaN,       // torn or halo pixels at outlines
                ["repeated_px_per_100"] = foldRows > 0 ? (float)(100*fold/foldRows) : float.NaN, // picture drawn twice at outlines
                ["back_shimmer"] = stills > 0 ? (float)(still/stills) : float.NaN,       // wall moving when it shouldn't
                ["wrong_way_%"] = ways > 0 ? (float)(100*wrongWay/ways) : float.NaN,     // near drawn far or far drawn near
                ["text_bend"] = text > 100 ? Mathf.Sqrt(Mathf.Max(0, textSquare/text-textMean/text*textMean/text)) : float.NaN,
                ["text_jitter"] = text > 100 && before != null ? textJitter/text : float.NaN,
            };
            row["depth_change"] = float.IsNaN(row["depth"]) || float.IsNaN(s_Depth) ? float.NaN : Mathf.Abs(row["depth"]-s_Depth);
            s_Depth = row["depth"];
            return row;
        }
        static float s_Depth = float.NaN;

        static Color[] Read(RenderTexture source)
        {
            var request = AsyncGPUReadback.Request(source, 0, TextureFormat.RGBAFloat);
            request.WaitForCompletion();
            return request.GetData<Color>().ToArray();
        }

        static void Save(RenderTexture source, string path)
        {
            var before = RenderTexture.active;
            RenderTexture.active = source;
            var image = new Texture2D(W, H, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            RenderTexture.active = before;
            File.WriteAllBytes(path, image.EncodeToPNG());
            Object.DestroyImmediate(image);
        }
    }
}
