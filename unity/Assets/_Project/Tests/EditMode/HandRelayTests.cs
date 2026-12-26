using System.Diagnostics;
using System.Threading;
using CardboardXR.Hands;
using NUnit.Framework;
using Unity.Collections;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    // The hands followed on a thread of their own, with a camera and a model that only pretend.
    public class HandRelayTests
    {
        const int k_Wide = 64, k_High = 48;

        sealed class Camera : IHandCamera
        {
            readonly Stopwatch m_Clock = Stopwatch.StartNew();
            public volatile int Last = 1000;
            long m_Taken;
            public string Description => "pretend";
            public void Tick() { }
            public void Stop() { }

            // A picture every 5 ms, until the last one.
            public bool TryTake(ref NativeArray<byte> rgba, out HandImage image)
            {
                var number = System.Math.Min(m_Clock.ElapsedMilliseconds / 5 + 1, Last);
                image = Picture(number);
                if (number <= m_Taken)
                    return false;
                m_Taken = number;
                return true;
            }
        }

        static HandImage Picture(long number) => new()
        {
            Width = k_Wide, Height = k_High, TimestampNs = number * 5_000_000, FocalLength = new Vector2(40f, 40f), PrincipalPoint = new Vector2(32f, 24f),
            XOnScreen = Vector2.right, YOnScreen = Vector2.down, Rotation = Quaternion.identity,
        };

        // Outputs: 0 landmarks, 1 presence, 2 handedness, 3 the shape. Needs 2 ms.
        sealed class Model : IHandModelRunner, IOffThread
        {
            readonly Stopwatch m_Clock = new();
            public volatile int Asked, Gone = int.MaxValue;
            public volatile int Entered, Left;
            public string Description => "pretend";
            public bool IsReady => true;
            public string Error => null;
            public float LastRunMs => 2f;
            public bool IsDone => m_Clock.ElapsedMilliseconds >= 2;
            public int OutputIndex(string name, int fallback) => fallback;
            public void Schedule(float[] input) { Asked++; m_Clock.Restart(); }
            public void Enter() => Entered++;
            public void Leave() => Left++;
            public void Dispose() { }

            public void ReadOutput(int index, float[] values)
            {
                Assert.IsTrue(IsDone, "read before it was done");
                if (index == 1 || index == 2)
                    values[0] = index == 2 || Asked < Gone ? 0.9f : 0.1f;
                else
                    for (var i = 0; i < HandGeometry.JointCount; i++)
                        (values[i * 3], values[i * 3 + 1]) = (80f + i * 3f, 150f - i * 4f);
            }
        }

        static (HandRelay relay, TrackedHand hand, Model model) Start(Camera camera, ref NativeArray<byte> pixels)
        {
            var model = new Model();
            var hand = new TrackedHand(0, 1f, 1f, 1f, 1f) { Landmarker = model, Pixels = new float[224 * 224 * 3], InputFilter = new LowLightInput(224), IsTracking = true };
            var relay = new HandRelay(model, (_, image) => Interlocked.Exchange(ref s_Searched, image.TimestampNs));
            (relay.Look.Landmarks, relay.Look.Presence, relay.Look.Handedness, relay.Look.Metric, relay.Look.MinPresence) = (0, 1, 2, 3, 0.5f);
            var region = new HandRegion { center = new Vector2(32f, 24f), size = 30f };
            hand.Region = region;
            relay.Look.Ask(hand, pixels, Picture(0), region);
            relay.Begin(camera, pixels, Picture(0), new[] { hand }, 1);
            return (relay, hand, model);
        }

        static long s_Searched;

        static bool Ends(HandRelay relay, int ms) => SpinWait.SpinUntil(() => !relay.Busy, ms);

        [Test]
        public void HandsAreFollowedWhileTheGameIsBusy()
        {
            var pixels = new NativeArray<byte>(k_Wide * k_High * 4, Allocator.Persistent);
            var camera = new Camera();
            s_Searched = 0;
            var (relay, hand, model) = Start(camera, ref pixels);
            // One long frame of the game, in which nobody asks.
            Thread.Sleep(1000);
            Assert.Zero(s_Searched);
            relay.Want();
            Thread.Sleep(500);
            Assert.IsFalse(relay.Wanted);
            Assert.Greater(Interlocked.Read(ref s_Searched), 0, "a search is given its picture without a stop");
            Assert.IsTrue(relay.Busy);
            Assert.IsTrue(relay.Follows(new[] { hand, new TrackedHand(1, 1f, 1f, 1f, 1f) }, 2));
            Assert.IsFalse(relay.Follows(new[] { hand, new TrackedHand(1, 1f, 1f, 1f, 1f) { Region = hand.Region } }, 2), "another one was found");
            relay.Stop();
            Assert.IsTrue(Ends(relay, 1000));
            var (count, last) = (0, -1L);
            while (relay.TryRead(out var reading))
            {
                Assert.AreSame(hand, reading.Hand);
                Assert.Greater(reading.Image.TimestampNs, last, "in the order of the pictures, each once");
                Assert.AreEqual(0.9f, reading.Presence);
                Assert.AreEqual(150f, reading.Landmarks[1]);
                (count, last) = (count + 1, reading.Image.TimestampNs);
            }
            Assert.Greater(count, 5);
            Assert.AreEqual(relay.Pictures + (relay.Left ? 0 : 1), count, "every picture is either read or left");
            relay.Dispose();
            Assert.IsTrue(SpinWait.SpinUntil(() => model.Left == 1, 1000), "the thread ends");
            Assert.AreEqual(1, model.Entered);
            pixels.Dispose();
        }

        [Test]
        public void AHandNotSeenIsLeftToTheTracker()
        {
            var pixels = new NativeArray<byte>(k_Wide * k_High * 4, Allocator.Persistent);
            var (relay, hand, model) = Start(new Camera(), ref pixels);
            model.Gone = 4;
            Assert.IsTrue(Ends(relay, 5000));
            Assert.IsTrue(relay.Left);
            Assert.AreEqual(0.1f, hand.Seen, "after two more looks at the same picture");
            Assert.GreaterOrEqual(model.Asked, 6);
            relay.Dispose();
            pixels.Dispose();
        }

        [Test]
        public void ItEndsWhenTheCameraStops()
        {
            var pixels = new NativeArray<byte>(k_Wide * k_High * 4, Allocator.Persistent);
            var (relay, _, _) = Start(new Camera { Last = 2 }, ref pixels);
            Assert.IsTrue(Ends(relay, 5000));
            Assert.IsFalse(relay.Left);
            relay.Dispose();
            pixels.Dispose();
        }
    }
}
