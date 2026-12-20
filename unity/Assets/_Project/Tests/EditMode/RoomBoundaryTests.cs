using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using BombayBlues.Shell;

namespace CardboardXR.Stereo.Tests
{
    // Heights are in session space with the eyes at 0.
    public class RoomBoundaryTests
    {
        [Test]
        public void ScanRequiresMeasuredSurfacesAndTracking()
        {
            Assert.IsFalse(RoomBoundary.ScanSucceeded(true,0,false,false));
            Assert.IsFalse(RoomBoundary.ScanSucceeded(false,1,false,true));
            Assert.IsFalse(RoomBoundary.ScanSucceeded(true,0,true,true));
            Assert.IsTrue(RoomBoundary.ScanSucceeded(true,1,false,false));
            Assert.IsTrue(RoomBoundary.ScanSucceeded(true,1,true,true));
        }

        [Test]
        public void ScanMotionIgnoresHeightAndRestartsAfterTrackingLoss()
        {
            var motion = new RoomBoundary.ScanMotion();
            motion.Sample(true,new Vector3(1,0,2));
            motion.Sample(true,new Vector3(1,1,2));
            Assert.AreEqual(0,motion.Metres);
            motion.Sample(true,new Vector3(1.2f,1,2));
            motion.Sample(true,new Vector3(1,1,2));
            Assert.AreEqual(.2f,motion.Metres,.001f);
            motion.Sample(false,Vector3.zero);
            motion.Sample(true,new Vector3(6,1,0));
            Assert.AreEqual(0,motion.Metres);
        }

        [Test]
        public void HintsRespondToProviderMotionAndEmptyResult()
        {
            StringAssert.Contains("Starting",BBRoomDesk.ScanHint(false,1));
            StringAssert.Contains("sideways",BBRoomDesk.ScanHint(true,.02f));
            StringAssert.Contains("texture",BBRoomDesk.ScanHint(true,.2f));
            StringAssert.Contains("Scan",BBRoomDesk.Message(true,false,false,0));
        }

        [Test]
        public void PicksTheLowestLargeHorizontalPlane()
        {
            var planes = new List<(bool, float, float)>
            {
                (true, -0.8f, 1.5f),   // table top
                (true, -1.5f, 4f),     // floor
                (true, -1.65f, 0.2f),  // small patch, too little to trust
                (false, -1.7f, 6f),    // wall
            };
            Assert.AreEqual(-1.5f, RoomBoundary.PickFloor(planes, 0f, 0.5f, 0.9f));
        }

        [Test]
        public void NothingLowEnough_IsNoFloor()
        {
            var planes = new List<(bool, float, float)> { (true, -0.6f, 3f) };
            Assert.IsNull(RoomBoundary.PickFloor(planes, 0f, 0.5f, 0.9f));
        }
    }
}
