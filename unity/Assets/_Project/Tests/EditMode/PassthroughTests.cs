using System.Collections.Generic;
using NUnit.Framework;
using BombayBlues.World;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    public class PassthroughTests
    {
        [Test]
        public void RoomKeepsStereoCentredAndReturnsToFullLensSeparation()
        {
            var centre = new Vector3(0, 0, .012f);
            var left = centre - Vector3.right * .032f;
            var right = centre + Vector3.right * .032f;
            var a = StereoRig.EyePosition(centre, left, PassthroughController.RoomBaseline);
            var b = StereoRig.EyePosition(centre, right, PassthroughController.RoomBaseline);
            Assert.AreEqual(centre, (a+b)/2);
            Assert.Greater(b.x - a.x, 0);
            Assert.Less(b.x - a.x, right.x - left.x);
            Assert.AreEqual(left, StereoRig.EyePosition(centre, left, 1));
        }

        [Test]
        public void AnchorMovesWholeWindowAroundItsCentreWithoutJump()
        {
            var anchor = new Pose(new Vector3(1, 2, 3), Quaternion.Euler(0, 45, 0));
            var root = new Pose(new Vector3(0, 1, -1), Quaternion.Euler(0, -25, 0));
            var offset = BombayBlues.Shell.BBRoomDesk.Relative(anchor, root);
            var initial = BombayBlues.Shell.BBRoomDesk.Follow(anchor, offset);
            Assert.Less(Vector3.Distance(root.position, initial.position), .0001f);
            Assert.Less(Quaternion.Angle(root.rotation, initial.rotation), .1f);
            var turn = Quaternion.Euler(0, 30, 0);
            var moved = new Pose(anchor.position + Vector3.right, turn * anchor.rotation);
            var actual = BombayBlues.Shell.BBRoomDesk.Follow(moved, offset);
            Assert.Less(Vector3.Distance(moved.position + turn * (root.position-anchor.position),actual.position),.0001f);
        }

        [Test]
        public void RoomStatusRequiresRealTrackingAndExplainsPlacement()
        {
            StringAssert.DoesNotContain("active",BombayBlues.Shell.BBRoomDesk.Message(false,true,false,4));
            StringAssert.Contains("1 surface",BombayBlues.Shell.BBRoomDesk.Message(true,true,false,1));
            StringAssert.Contains("pinch",BombayBlues.Shell.BBRoomDesk.Message(true,false,true,1));
        }

        sealed class Lamp : BBEnvironment.ISwitch
        {
            public BBEnvironment.Setting Group => BBEnvironment.Setting.Lamps;
            public int Choice { get; private set; }
            public void Select(int choice) => Choice = choice;
        }

        [Test]
        public void RoomControlsRespectIndividualLampsAndApplyGroupedChanges()
        {
            var left = new Lamp();
            var right = new Lamp();
            BBEnvironment.Register(left);
            BBEnvironment.Register(right);
            try
            {
                right.Select(2);
                Assert.AreEqual(-1, BBEnvironment.Choice(BBEnvironment.Setting.Lamps));
                BBEnvironment.Select(BBEnvironment.Setting.Lamps,1);
                Assert.AreEqual(1, left.Choice);
                Assert.AreEqual(1, right.Choice);
                Assert.AreEqual(1, BBEnvironment.Choice(BBEnvironment.Setting.Lamps));
                BBEnvironment.Select(BBEnvironment.Setting.View,0);
                Assert.AreEqual(1, left.Choice);
            }
            finally
            {
                BBEnvironment.Unregister(left);
                BBEnvironment.Unregister(right);
            }
        }

        [Test]
        public void ParkedHomeStaysHiddenWhenPassthroughEnds()
        {
            var root = new GameObject("Test Home");
            var room = root.AddComponent<VirtualEnvironment>();
            // In EditMode Unity doesn't dispatch the runtime lifecycle.
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic;
            typeof(VirtualEnvironment).GetMethod("Awake",flags).Invoke(room,null);
            try
            {
                room.Suspend(true);
                VirtualEnvironment.SetAllHidden(true);
                VirtualEnvironment.SetAllHidden(false);
                Assert.IsFalse(root.activeSelf);
                VirtualEnvironment.SetAllHidden(true);
                room.Suspend(false);
                Assert.IsFalse(root.activeSelf);
                VirtualEnvironment.SetAllHidden(false);
                Assert.IsTrue(root.activeSelf);
            }
            finally
            {
                typeof(VirtualEnvironment).GetMethod("OnDestroy",flags).Invoke(room,null);
                VirtualEnvironment.SetAllHidden(false);
                Object.DestroyImmediate(root);
            }
        }

        [TestCase(false, 0, 3)]
        [TestCase(false, 5, 2)]
        [TestCase(true, 0, 2)]
        [TestCase(true, 5, 3)]
        public void PhonePreviewCorrectsSensorRowsAndHeadsetRotation(bool flipped,int input,int expected)
        {
            Assert.AreEqual(expected, ViewerQrScanner.PreviewIndex(input,3,2,flipped));
        }

        [Test]
        public void CroppedDisplayTransform_WidensToTheWholeImage()
        {
            // A 4:3 image on a wider screen: all of its width, the middle 60% of its height.
            var display = Transform(new Vector2(1f, 0f), new Vector2(0f, 0.6f), new Vector2(0f, 0.2f));
            Assert.IsTrue(PassthroughController.TryWidenDisplayTransform(display, out var widened, out var min, out var max));

            AssertClose(new Vector2(0f, -1f / 3f), min);
            AssertClose(new Vector2(1f, 4f / 3f), max);
            AssertClose(new Vector2(0f, 0f), Apply(widened, new Vector2(0f, 0f)));
            AssertClose(new Vector2(1f, 1f), Apply(widened, new Vector2(1f, 1f)));
        }

        [Test]
        public void RotatedDisplayTransform_StillCoversEveryCorner()
        {
            // The image turned a quarter turn and cropped: tex = (0.2 + 0.6 v, 1 - u).
            var display = Transform(new Vector2(0f, -1f), new Vector2(0.6f, 0f), new Vector2(0.2f, 1f));
            Assert.IsTrue(PassthroughController.TryWidenDisplayTransform(display, out var widened, out _, out _));

            var corners = new HashSet<Vector2Int>();
            foreach (var screen in new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one })
            {
                var texture = Apply(widened, screen);
                var corner = new Vector2Int(Mathf.RoundToInt(texture.x), Mathf.RoundToInt(texture.y));
                AssertClose(corner, texture);
                corners.Add(corner);
            }
            Assert.AreEqual(4, corners.Count, "each screen corner lands on a different image corner");
        }

        // The ARCore shader's convention: tex = u * (m00, m01) + v * (m10, m11) + (m20, m21).
        static Matrix4x4 Transform(Vector2 perU, Vector2 perV, Vector2 offset)
        {
            var matrix = Matrix4x4.identity;
            matrix.m00 = perU.x;
            matrix.m01 = perU.y;
            matrix.m10 = perV.x;
            matrix.m11 = perV.y;
            matrix.m20 = offset.x;
            matrix.m21 = offset.y;
            return matrix;
        }

        static Vector2 Apply(Matrix4x4 m, Vector2 uv) =>
            new(uv.x * m.m00 + uv.y * m.m10 + m.m20, uv.x * m.m01 + uv.y * m.m11 + m.m21);

        static void AssertClose(Vector2 expected, Vector2 actual) =>
            Assert.That((actual - expected).magnitude, Is.LessThan(1e-5f), $"expected {expected}, got {actual}");
    }
}
