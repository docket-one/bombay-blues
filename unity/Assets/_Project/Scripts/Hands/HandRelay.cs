using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Threading;
using Unity.Collections;
using UnityEngine;

[assembly: InternalsVisibleTo("CardboardXR.Stereo.Tests")]

namespace CardboardXR.Hands
{
    // A camera or a model runner that may be used away from Unity's own thread, by one thread at a time.
    public interface IOffThread
    {
        void Enter();
        void Leave();
    }

    // What the landmarker said about one hand in one picture.
    sealed class HandReading
    {
        public TrackedHand Hand;
        public HandImage Image;
        // Where it looked, and where the hand would have been if only the camera had turned.
        public HandRegion Region;
        public Vector2 Still;
        public float Presence, Handedness;
        public readonly float[] Landmarks = new float[HandGeometry.JointCount * 3];
        public readonly float[] Metric = new float[HandGeometry.JointCount * 3];

        public void Points(Vector2[] points)
        {
            for (var i = 0; i < HandGeometry.JointCount; i++)
                points[i] = Region.CropToImage(new Vector2(Landmarks[i * 3], Landmarks[i * 3 + 1]) / HandModelRunners.k_LandmarkerSize);
        }
    }

    // Asks a hand's landmarker about a picture. HandTracker has one, and its relay another.
    sealed class HandLook
    {
        // A fist, or a hand seen from its side, is often missed in one cut-out of the picture and seen in the next: wider, closer,
        // or turned a little. On the founder's recording that kept a hand 1.6 s instead of 0.9.
        static readonly (float wider, float turned)[] s_Looks = { (1.35f, 0f), (0.75f, 0f), (1f, 0.5f), (1f, -0.5f) };
        const int k_MoreLooks = 2;
        const float k_SurePresence = 0.6f;

        public int Landmarks, Presence, Handedness, Metric;
        public float MinPresence;
        public float Found { get; private set; }
        public int FoundAgain;

        readonly float[] m_One = new float[1];
        readonly Vector2[] m_Tried = new Vector2[HandGeometry.JointCount];

        public void Ask(TrackedHand hand, NativeArray<byte> rgba, HandImage image, HandRegion region, bool again = false)
        {
            hand.RunRegion = region;
            ImageSampler.SampleRegion(rgba, image.Width, image.Height, region, HandModelRunners.k_LandmarkerSize, hand.Pixels);
            if (again)
                hand.InputFilter.Again(hand.Pixels, HandModelRunners.k_LandmarkerSize);
            else
                hand.InputFilter.Process(hand.Pixels, HandModelRunners.k_LandmarkerSize, image.TimestampNs * 1e-9);
            hand.Landmarker.Schedule(hand.Pixels);
        }

        public float PresenceOf(TrackedHand hand)
        {
            hand.Landmarker.ReadOutput(Presence, m_One);
            // The model may give a probability or a logit.
            return m_One[0] is < 0f or > 1f ? PalmDecoder.Sigmoid(m_One[0]) : m_One[0];
        }

        public HandReading Read(TrackedHand hand, HandImage image, Vector2 still, float presence)
        {
            var reading = new HandReading { Hand = hand, Image = image, Region = hand.RunRegion, Still = still, Presence = presence };
            hand.Landmarker.ReadOutput(Landmarks, reading.Landmarks);
            hand.Landmarker.ReadOutput(Metric, reading.Metric);
            hand.Landmarker.ReadOutput(Handedness, m_One);
            reading.Handedness = m_One[0];
            return reading;
        }

        // A followed hand the model doesn't see where it should be: a few other cut-outs of the same picture, each time the next
        // ones. What one of them finds counts only if it still looks like a hand from there. Each step waits for the model;
        // then Found is the presence of what was found, or the one given.
        public IEnumerator Again(TrackedHand hand, NativeArray<byte> rgba, HandImage image, float presence)
        {
            var first = hand.RunRegion;
            for (var n = 0; n < k_MoreLooks; n++)
            {
                var (wider, turned) = s_Looks[(hand.WeakResults * k_MoreLooks + n) % s_Looks.Length];
                var region = first;
                (region.size, region.rotation) = (first.size * wider, first.rotation + turned);
                Ask(hand, rgba, image, region, true);
                while (!hand.Landmarker.IsDone)
                    yield return null;
                if (PresenceOf(hand) < MinPresence)
                    continue;
                Read(hand, image, default, 0f).Points(m_Tried);
                Ask(hand, rgba, image, HandRegion.FromLandmarks(m_Tried), true);
                while (!hand.Landmarker.IsDone)
                    yield return null;
                Found = PresenceOf(hand);
                if (Found < k_SurePresence)
                    continue;
                FoundAgain++;
                yield break;
            }
            hand.RunRegion = first;
            Found = presence;
        }

        // Where to look for a hand in a picture: its last region, moved by what the camera has turned since and by how fast
        // the hand itself was going. Without it a quick hand, or a phone turned in the hand, leaves the crop within an image.
        public static HandRegion Ahead(HandRegion region, Quaternion from, long ns, Vector2 drift, HandImage image, out Vector2 still)
        {
            still = HandRegion.Turned(region.center, Quaternion.Inverse(image.Rotation) * from, image.FocalLength, image.PrincipalPoint, image.XOnScreen, image.YOnScreen);
            var gap = Mathf.Clamp((float)((image.TimestampNs - ns) * 1e-9), 0f, 0.15f);
            region.center = still + Vector2.ClampMagnitude(drift * (gap * 0.8f), region.size * 0.35f);
            return region;
        }

        // How fast it goes besides the camera, in pixels a second.
        public static Vector2 Drift(Vector2 before, Vector2 centre, Vector2 still, float seconds) =>
            seconds is > 0f and < 0.2f ? Vector2.Lerp(before, (centre - still) / seconds, 0.6f) : Vector2.zero;
    }

    // Follows hands from picture to picture on a thread of its own while a game is played with them. The landmarker needs about
    // 20 ms, but the game asks for its answer only between its frames, 15 to 30 ms apart, so every second picture was missed:
    // on the founder's recording that is 70 of 100 hands followed and 0.6 s in a row, instead of 86 and 1.6 s. Only what goes
    // well happens here. For anything else (a hand not seen, another one found, a pause) it stops and leaves the picture it
    // has to HandTracker, which waits for it and never works on the same picture, camera or landmarker at the same time.
    sealed class HandRelay : IDisposable
    {
        const int k_NoPictureMs = 250;

        struct Followed
        {
            public TrackedHand Hand;
            public HandRegion Region;
            public Quaternion Rotation;
            public long Ns;
            public Vector2 Drift, Still;
        }

        public readonly HandLook Look = new();
        readonly ConcurrentQueue<HandReading> m_Readings = new();
        readonly AutoResetEvent m_Go = new(false);
        readonly Vector2[] m_Points = new Vector2[HandGeometry.JointCount];
        readonly Followed[] m_Hands = new Followed[2];
        readonly IOffThread m_Thread;
        int m_Count;
        IHandCamera m_Camera;
        volatile bool m_Stop, m_Busy, m_Ended, m_Want;
        readonly Action<NativeArray<byte>, HandImage> m_Search;

        // The picture it got to, and how many it took itself.
        public NativeArray<byte> Pixels;
        public HandImage Image;
        public int Pictures { get; private set; }
        // Whether that picture's answers are still to be used: the last hand wasn't seen well, or it was stopped before.
        public bool Left { get; private set; }

        public bool Busy => m_Busy;

        // Whether it is to give the next picture to the palm detector as well.
        public bool Wanted => m_Want;
        public void Want() => m_Want = true;

        // Whether the hands with a region are still the ones it follows: another one was found, or one was let go of.
        public bool Follows(TrackedHand[] hands, int most)
        {
            var regions = 0;
            for (var i = 0; i < most; i++)
                regions += hands[i].Region != null ? 1 : 0;
            for (var i = 0; i < m_Count; i++)
                regions -= m_Hands[i].Hand.Region != null ? 1 : 2;
            return regions == 0;
        }

        public HandRelay(IOffThread runner, Action<NativeArray<byte>, HandImage> search)
        {
            (m_Thread, m_Search) = (runner, search);
            new Thread(Run) { IsBackground = true, Name = "Hand relay", Priority = System.Threading.ThreadPriority.AboveNormal }.Start();
        }

        // The hands' landmarkers have already been asked about this picture.
        public void Begin(IHandCamera camera, NativeArray<byte> pixels, HandImage image, TrackedHand[] hands, int running)
        {
            (m_Camera, Pixels, Image, Pictures, Left, m_Stop, m_Want, m_Count) = (camera, pixels, image, 0, false, false, false, 0);
            for (var i = 0; i < hands.Length; i++)
            {
                if ((running & (1 << i)) != 0)
                    m_Hands[m_Count++] = new Followed { Hand = hands[i], Region = hands[i].RunRegion, Ns = hands[i].RegionNs, Drift = hands[i].Drift, Still = hands[i].StillCentre };
            }
            m_Busy = true;
            m_Go.Set();
        }

        public void Stop() => m_Stop = true;

        public bool TryRead(out HandReading reading) => m_Readings.TryDequeue(out reading);

        // Where it looked last, for the answers it leaves.
        public void GiveBack()
        {
            for (var i = 0; i < m_Count; i++)
                m_Hands[i].Hand.StillCentre = m_Hands[i].Still;
        }

        public void Dispose()
        {
            m_Stop = true;
            // The camera and the models are let go of next.
            SpinWait.SpinUntil(() => !m_Busy, 1000);
            m_Ended = true;
            m_Go.Set();
        }

        void Run()
        {
            m_Thread.Enter();
            try
            {
                while (true)
                {
                    m_Go.WaitOne();
                    if (m_Ended)
                        return;
                    try { Follow(); }
                    catch (Exception e) { UnityEngine.Debug.LogException(e); }
                    m_Busy = false;
                }
            }
            finally { m_Thread.Leave(); }
        }

        void Follow()
        {
            while (true)
            {
                Left = true;
                for (var i = 0; i < m_Count; i++)
                {
                    var hand = m_Hands[i].Hand;
                    while (!hand.Landmarker.IsDone)
                        Thread.Sleep(1);
                }
                for (var i = 0; i < m_Count; i++)
                {
                    var hand = m_Hands[i].Hand;
                    hand.Seen = Look.PresenceOf(hand);
                    if (hand.Seen >= Look.MinPresence)
                        continue;
                    for (var looks = Look.Again(hand, Pixels, Image, hand.Seen); looks.MoveNext();)
                        Thread.Sleep(1);
                    hand.Seen = Look.Found;
                }
                for (var i = 0; i < m_Count; i++)
                    m_Stop |= m_Hands[i].Hand.Seen < Look.MinPresence;
                if (m_Stop)
                    return;
                for (var i = 0; i < m_Count; i++)
                {
                    ref var one = ref m_Hands[i];
                    var reading = Look.Read(one.Hand, Image, one.Still, one.Hand.Seen);
                    reading.Points(m_Points);
                    one.Region = HandRegion.FromLandmarks(m_Points);
                    one.Drift = HandLook.Drift(one.Drift, one.Region.center, one.Still, (float)((Image.TimestampNs - one.Ns) * 1e-9));
                    (one.Rotation, one.Ns) = (Image.Rotation, Image.TimestampNs);
                    m_Readings.Enqueue(reading);
                }
                Left = false;
                var waited = Stopwatch.StartNew();
                HandImage next;
                while (!m_Camera.TryTake(ref Pixels, out next))
                {
                    if (m_Stop || waited.ElapsedMilliseconds > k_NoPictureMs)
                        return;
                    Thread.Sleep(1);
                }
                Image = next;
                Pictures++;
#if DEVELOPMENT_BUILD
                HandFootage.Again(Pixels);
#endif
                for (var i = 0; i < m_Count; i++)
                {
                    ref var one = ref m_Hands[i];
                    Look.Ask(one.Hand, Pixels, Image, HandLook.Ahead(one.Region, one.Rotation, one.Ns, one.Drift, Image, out one.Still));
                }
                if (m_Want)
                {
                    m_Search(Pixels, Image);
                    m_Want = false;
                }
            }
        }
    }
}
