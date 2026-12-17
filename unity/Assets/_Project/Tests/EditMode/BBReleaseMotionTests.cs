using BombayBlues.Input;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    public class BBReleaseMotionTests
    {
        [TestCase(30)]
        [TestCase(60)]
        [TestCase(90)]
        public void WrappedConstantMotion(int hz)
        {
            var times = new float[24];
            var positions = new Vector3[24];
            var speed = new Vector3(-1f, 2f, 0.5f);
            for (int i = 0; i < 50; i++)
            {
                times[i % 24] = i / (float)hz;
                positions[i % 24] = Vector3.up + speed * times[i % 24];
            }
            var v = BBReleaseMotion.Estimate(times, positions, 2, 24, times[1]);
            Assert.Less((v - speed).magnitude, 0.001f);
        }

        [Test]
        public void RejectsSparseOrBrokenTracking()
        {
            var times = new[] { 0f, 0.016f, 0.09f };
            var p = new[] { Vector3.zero, Vector3.up, Vector3.right };
            Assert.AreEqual(Vector3.zero, BBReleaseMotion.Estimate(times, p, 0, 3, 0.09f));
            Assert.AreEqual(Vector3.zero, BBReleaseMotion.Estimate(times, p, 2, 2, 0.016f));
            times[2] = 0.032f;
            Assert.AreEqual(Vector3.zero, BBReleaseMotion.Estimate(times, p, 0, 3, 0.3f));
            Assert.AreEqual(BBReleaseMotion.MaxSpeed, BBReleaseMotion.Estimate(times, p, 0, 3, times[2]).magnitude, 0.001f);
            p[2] = Vector3.up * float.NaN;
            Assert.AreEqual(Vector3.zero, BBReleaseMotion.Estimate(times, p, 0, 3, times[2]));
        }
    }
}
