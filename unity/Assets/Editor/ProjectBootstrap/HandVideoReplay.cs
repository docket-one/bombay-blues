using System;
using System.Globalization;
using System.IO;
using BombayBlues.Hands;
using BombayBlues.Input;
using CardboardXR.Hands;
using Unity.Collections;
using Unity.InferenceEngine;
using UnityEditor;
using UnityEngine;

namespace ProjectBootstrap
{
    // Offline single-hand benchmark. Feed top-down RGBA and one presentation
    // timestamp in seconds per frame. No source media goes into the project.
    public static class HandVideoReplay
    {
        const int W = 640, H = 480, D = PalmDecoder.InputSize, L = HandModelRunners.k_LandmarkerSize;
        const string Root = "Assets/_Project/Hands/Models/";

        public static void Run()
        {
            var directory = Environment.GetEnvironmentVariable("BB_HAND_REPLAY");
            if (!Directory.Exists(directory)) throw new DirectoryNotFoundException(directory);
            using var detector = HandModelRunners.CreateDefault(HandModel.Detector,
                AssetDatabase.LoadAssetAtPath<ModelAsset>(Root + "hand_detector.onnx"));
            using var model = HandModelRunners.CreateDefault(HandModel.Landmarker,
                AssetDatabase.LoadAssetAtPath<ModelAsset>(Root + "hand_landmarks_detector.onnx"));
            foreach (string file in Directory.GetFiles(directory, "*.rgba"))
                Replay(file, detector, model);
        }

        static void Replay(string file, IHandModelRunner detector, IHandModelRunner model)
        {
            using var stream = File.OpenRead(file);
            var times = File.ReadAllLines(Path.ChangeExtension(file, ".time"));
            var bytes = new byte[W*H*4];
            if (stream.Length != times.Length * (long)bytes.Length) throw new InvalidDataException(file);
            using var output = File.CreateText(Path.ChangeExtension(file, ".csv"));
            output.WriteLine("frame,time,status,score,metric,image,facing,edge,pinched,released,tx,ty,px,py,aimx,aimy,depth,visionGap,thumbX,thumbY");
            using var pixels = new NativeArray<byte>(bytes.Length, Allocator.Persistent);
            var anchors = PalmDecoder.CreateAnchors();
            var boxes = new float[anchors.Length * PalmDecoder.ValuesPerAnchor];
            var scores = new float[anchors.Length];
            var palms = new Palm[2];
            var letterbox = Letterbox.Fit(W,H,D);
            var detection = new float[D*D*3];
            var crop = new float[L*L*3];
            var light = new LowLightInput(L);
            var detectLight = new LowLightInput(D);
            var coords = new float[63];
            var metrics = new float[63];
            var score = new float[1];
            var points = new Vector2[21];
            var shape = new Vector3[21];
            var joints = new Vector3[21];
            var filters = new OneEuroFilter[21];
            for (int k = 0; k < 21; k++) filters[k] = new OneEuroFilter(1.5f,8);
            var depth = new OneEuroFilter(1,4);
            var stable = new PalmStabilizer();
            var observed = new Vector3[21];
            var contour = new BBHandContour();
            var pinch = new BBPinchIntent();
            var pointer = new BBPointerMotion();
            HandRegion? region = null;
            var centre = new Vector2(W/2,H/2);
            var focal = Vector2.one * 520; // approximate intrinsics for the reference clips
            int valid = 0, starts = 0, releases = 0;
            float size = .055f, previous = -1;
            for (int n = 0; n < times.Length; n++)
            {
                float t = float.Parse(times[n],CultureInfo.InvariantCulture);
                if (stream.Read(bytes,0,bytes.Length) != bytes.Length) throw new EndOfStreamException();
                pixels.CopyFrom(bytes);
                if (!region.HasValue)
                {
                    ImageSampler.SampleLetterbox(pixels,W,H,letterbox,detection);
                    detectLight.Process(detection,D,t);
                    detector.Schedule(detection);
                    detector.ReadOutput(detector.OutputIndex("Identity_1",1),scores);
                    detector.ReadOutput(detector.OutputIndex("Identity",0),boxes);
                    if (PalmDecoder.Decode(boxes,scores,anchors,.5f,palms) == 0)
                    {
                        output.WriteLine(FormattableString.Invariant($"{n},{t},absent"));
                        continue;
                    }
                    region = HandRegion.FromPalm(palms[0],letterbox);
                    previous = -1;
                    depth.Reset();
                    foreach (var f in filters) f.Reset();
                    stable.Reset();
                    pointer.Reset();
                }
                var box = region.Value;
                ImageSampler.SampleRegion(pixels,W,H,box,L,crop);
                light.Process(crop,L,t);
                model.Schedule(crop);
                model.ReadOutput(model.OutputIndex("Identity_1",1),score);
                float confidence = score[0];
                if (confidence < 0 || confidence > 1) confidence = PalmDecoder.Sigmoid(confidence);
                if (!(confidence >= .5f))
                {
                    output.WriteLine(FormattableString.Invariant($"{n},{t},lost,{confidence}"));
                    pinch.Reset();
                    region = null;
                    continue;
                }
                model.ReadOutput(model.OutputIndex("Identity",0),coords);
                model.ReadOutput(model.OutputIndex("Identity_3",3),metrics);
                float edge = .5f;
                for (int k = 0; k < 21; k++)
                {
                    int j = 3*k;
                    Vector2 p = points[k] = box.CropToImage(new Vector2(coords[j],coords[j+1])/L);
                    edge = Mathf.Min(edge,p.x/W,1-p.x/W,p.y/H,1-p.y/H);
                    var xy = HandRegion.Rotate(new Vector2(metrics[j],metrics[j+1]),box.rotation);
                    shape[k] = new Vector3(xy.x,xy.y,metrics[j+2]);
                }
                float palm = HandGeometry.PalmSize(shape);
                if (!(palm > 0)) throw new InvalidDataException("Degenerate model output");
                float visionGap = Vector3.Distance(shape[4],shape[8])/Mathf.Max(.01f,Vector3.Distance(shape[0],shape[9]));
                float ratio = Vector3.Distance(shape[4],shape[8])/palm;
                for (int k = 0; k < 21; k++) shape[k] *= size/palm;
                var pos = HandGeometry.FitPosition(points,shape,HandGeometry.Palm,focal,centre,out float error);
                if (error < 10) size = Mathf.Clamp(Mathf.Exp(Mathf.Lerp(Mathf.Log(size),Mathf.Log(palm),.02f)),.04f,.075f);
                float z = depth.Filter(new Vector3(pos.z,0,0),t).x;
                HandGeometry.PlaceJoints(points,shape,z,focal,centre,joints);
                float distance = HandGeometry.PalmDepth(joints);
                if (!(distance >= .05f && error <= 25) || (previous < 0 && !HandTracker.WithinReach(distance,float.NaN)))
                {
                    output.WriteLine(FormattableString.Invariant($"{n},{t},rejected,{confidence}"));
                    region = null;
                    pinch.Reset();
                    continue;
                }
                region = HandRegion.FromLandmarks(points);
                Array.Copy(joints,observed,21);
                for (int k = 0; k < 21; k++) joints[k] = filters[k].Filter(joints[k],t);
                stable.Apply(joints,previous < 0 ? 0 : t-previous,light.Strength,confidence);
                contour.Align(Vector3.zero,observed,joints,previous < 0 ? 0 : t-previous,light.Strength,confidence);
                previous = t;
                float facing = BBPinchIntent.Facing(points[0],points[5],points[17]);
                float image = Vector2.Distance(points[4],points[8])/Mathf.Max(1,HandGeometry.PalmSpan(points));
                pinch.Observe(n,t,t,ratio,image,confidence,true,edge,facing);
                var aim = pointer.Sample(n,t,joints[8].normalized);
                var p2 = HandGeometry.PalmCentre(joints);
                valid++;
                if (pinch.StartedAt == t && pinch.IsPinched) starts++;
                if (pinch.Released) releases++;
                output.WriteLine(FormattableString.Invariant($"{n},{t},tracked,{confidence},{ratio},{image},{facing},{edge},{(pinch.IsPinched?1:0)},{(pinch.Released?1:0)},{points[8].x},{points[8].y},{320+520*p2.x/p2.z},{240+520*p2.y/p2.z},{320+520*aim.x/aim.z},{240+520*aim.y/aim.z},{distance},{visionGap},{points[4].x},{points[4].y}"));
            }
            Debug.Log($"[Replay] {Path.GetFileName(file)} tracked {valid}/{times.Length} starts {starts} releases {releases}");
        }
    }
}
