using BombayBlues.Experiences;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Tests
{
    public class HunterSpringTests
    {
        // A joint carried along must stay where it belongs, at any speed and frame time. It once ran ahead of the body.
        [TestCase(0.004f)]
        [TestCase(0.009f)]
        [TestCase(0.033f)]
        public void CarriedJointNeitherLeadsNorTrails(float dt)
        {
            var speed = new Vector3(0f, 0f, 10f);
            var spring = new HunterSpring { Speed = speed };
            var goal = Vector3.zero;
            for (var i = 0; i < 300; i++)
                spring.Follow(goal += speed * dt, speed, 4.6f, 0.42f, dt);
            Assert.Less((spring.At - goal).magnitude, 0.002f);
        }

        [Test]
        public void StoppedJointSwingsOnPastThenSettles()
        {
            var spring = new HunterSpring { Speed = new Vector3(0f, 0f, 10f) };
            var furthest = 0f;
            for (var i = 0; i < 400; i++)
            {
                spring.Follow(Vector3.zero, Vector3.zero, 3f, 0.42f, 0.008f);
                furthest = Mathf.Max(furthest, spring.At.z);
            }
            Assert.Greater(furthest, 0.1f);
            Assert.Less(spring.At.magnitude, 0.002f);
        }
    }
}
