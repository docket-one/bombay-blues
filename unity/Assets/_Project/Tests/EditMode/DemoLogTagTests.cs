using Snap = BombayBlues.Shell.ScreenSnap;
using CardboardXR.Demos;
using NUnit.Framework;

namespace CardboardXR.Stereo.Tests
{
    // A demo's log lines reach the session log by its scene's name, with no list of demo tags to keep.
    public class DemoLogTagTests
    {
        [TestCase("home",true)]
        [TestCase("escape-beach",true)]
        [TestCase("escape-himalaya",true)]
        [TestCase("escape-monsoon",true)]
        [TestCase("mirror",true)]
        [TestCase("cinema",true)]
        [TestCase("hand-lessons",true)]
        [TestCase("calm-preview",true)]
        [TestCase("future-app",true)]
        [TestCase("",false)]
        public void CaptureFailsClosed(string route,bool expected)
        {
            var policy = BombayBlues.Shell.CapturePolicy.Resolve(route,false,true);
            Assert.AreEqual(expected,policy.Allows(false));
            Assert.AreEqual(expected,policy.Allows(true));
            Assert.AreEqual(expected,BombayBlues.Shell.CapturePolicy.Resolve(route,true,true).Allows(false));
            Assert.IsFalse(BombayBlues.Shell.CapturePolicy.Resolve(route,false,true,protectedSource:true).Allows(true));
            Assert.IsFalse(BombayBlues.Shell.CapturePolicy.Resolve(route,false,true,sensitive:true).Allows(false));
            Assert.IsFalse(BombayBlues.Shell.CapturePolicy.Resolve(route,false,false).Allows(true));
            Assert.AreEqual(expected,policy.AllowsAudioCapture);
            policy.HasEyeSpecificContent=true;
            Assert.IsFalse(policy.Allows(false));
            Assert.IsFalse(policy.Allows(true));
            Assert.IsFalse(policy.AllowsAudioCapture);
            Assert.AreEqual(expected,BombayBlues.Shell.CapturePolicy.Resolve(route,true,true).AllowsAudioCapture);
            Assert.IsFalse(BombayBlues.Shell.CapturePolicy.Resolve(route,false,false).AllowsAudioCapture);
        }

        [TestCase(30, 24)]
        [TestCase(60, 30)]
        [TestCase(30, 10)]
        public void SceneReplacementKeepsEncoderClockWithoutRenderingUnloadedObjects(int display, int fps)
        {
            float next=0, last=-1;
            int covered=0, count=0;
            for(int i=0;i<display*3;i++)
            {
                float now=i/(float)display;
                bool switching=i>=display && i<display*2;
                float clock=Snap.CaptureClock(now,1f/display);
                var source=Snap.SelectFrame(switching,clock,next,now-last,fps);
                if(source==Snap.FrameSource.Wait)continue;
                Assert.AreEqual(switching ? Snap.FrameSource.Fade : Snap.FrameSource.Scene,source);
                if(switching)covered++;
                if(last>=0)Assert.LessOrEqual(now-last,1f/fps+1f/display+.0001f);
                count++;
                last=now;
                next=Snap.NextFrame(next,clock,fps);
            }
            Assert.AreEqual(fps,covered);
            Assert.AreEqual(fps*3,count);
        }

        [Test]
        public void RejectedReadbackReturnsOnlyItsOwnSlot()
        {
            int outstanding = 1;
            Assert.Throws<System.InvalidOperationException>(() =>
                Snap.SubmitFrame(ref outstanding, () => throw new System.InvalidOperationException()));
            Assert.AreEqual(1,outstanding);
            Snap.SubmitFrame(ref outstanding, () => {});
            Assert.AreEqual(2,outstanding);
        }

        // Founder's rule, 24 Dec 2026: people share Reels from every app and game. The phone's saver only
        // accepts names made of small letters, digits and dashes.
        [Test]
        public void EveryAppAndGameCanBeRecorded()
        {
            var routes=new System.Collections.Generic.List<string>{"home","mirror"};
            // The builders live in the editor's own assembly, which tests can't name.
            var setup=System.Type.GetType("ProjectBootstrap.DemoSetup, Assembly-CSharp-Editor",true);
            foreach(var type in UnityEditor.TypeCache.GetTypesDerivedFrom(setup))
                if(!type.IsAbstract && setup.GetProperty("Entry").GetValue(System.Activator.CreateInstance(type,true)) is CardboardXR.Demos.DemoCatalog.Entry entry)
                    routes.Add(entry.Id);
            Assert.Greater(routes.Count,8);
            foreach(var route in routes)
            {
                StringAssert.IsMatch("^[a-z0-9-]+$",route);
                Assert.IsTrue(BombayBlues.Shell.CapturePolicy.Resolve(route,false,true).Allows(true),route);
            }
        }

        [Test]
        public void ReelIsTallAndCostsThePhoneNoMoreThanWide()
        {
            Assert.AreEqual(16f/9f,BombayBlues.Shell.ScreenSnap.LongSide/(float)BombayBlues.Shell.ScreenSnap.ShortSide,.001f);
            var across=UnityEngine.Camera.VerticalToHorizontalFieldOfView(BombayBlues.Shell.ScreenSnap.TallVerticalFov,9f/16f);
            Assert.That(across,Is.InRange(60f,66f));
        }

        [Test]
        public void WideScreenSnapCameraHas110DegreeHorizontalView()
        {
            var horizontal=UnityEngine.Camera.VerticalToHorizontalFieldOfView(
                BombayBlues.Shell.ScreenSnap.VerticalFov,16f/9f);
            Assert.AreEqual(110f,horizontal,.01f);
        }

        [Test]
        public void CinemaCaptureShowsOneMovieAndNoRecordingControls()
        {
            int mask=BombayBlues.Shell.ScreenSnap.SceneMask;
            Assert.AreNotEqual(0,mask & (1 << StereoRig.LeftEyeOnlyLayer));
            Assert.AreEqual(0,mask & (1 << StereoRig.RightEyeOnlyLayer));
            Assert.AreEqual(0,mask & (1 << StereoRig.CompositorLayer));
            Assert.AreEqual(0,mask & (1 << 5));
        }

        [TestCase(10)]
        [TestCase(15)]
        [TestCase(24)]
        [TestCase(30)]
        public void CaptureDeadlinesAdvanceWithoutBursting(int rate)
        {
            float next=0;
            int frames=0;
            for (int i=0;i<1800;i++)
            {
                float now=i/60f;
                if(now<next)continue;
                next=BombayBlues.Shell.ScreenSnap.NextFrame(next,now,rate);
                Assert.Greater(next,now);
                frames++;
            }
            Assert.That(frames,Is.InRange(30*rate-1,30*rate+1));
            float late=BombayBlues.Shell.ScreenSnap.NextFrame(1,1.51f,rate);
            Assert.Greater(late,1.51f);
            Assert.LessOrEqual(late,1.51f+1f/rate);
        }

        [TestCase(0,16f,30)]
        [TestCase(1,16f,30)]
        [TestCase(2,27f,24)]
        [TestCase(0,34f,24)]
        [TestCase(0,45f,15)]
        [TestCase(3,16f,10)]
        public void RecordingAdaptsToLoad(int thermal,float ms,int rate)
        {
            Assert.AreEqual(rate,BombayBlues.Shell.ScreenSnap.CaptureRate(thermal,ms));
        }

        [Test]
        public void LowMemoryAlwaysReleasesHome()
        {
            Assert.IsFalse(CardboardXR.Demos.DemoManager.CanKeepHome(true,12000));
            Assert.IsFalse(CardboardXR.Demos.DemoManager.CanKeepHome(false,4096));
            Assert.IsTrue(CardboardXR.Demos.DemoManager.CanKeepHome(false,6144));
        }

        [Test]
        public void SmallDisplayJitterKeepsEveryOtherFrameAtThirty()
        {
            float next=0;
            for(int i=0;i<1800;i++)
            {
                float now=i/60f + UnityEngine.Mathf.Sin(i*.34f)*.002f;
                float clock=BombayBlues.Shell.ScreenSnap.CaptureClock(now,1f/60f);
                Assert.AreEqual(i%2==0,clock>=next);
                if(clock>=next) next=BombayBlues.Shell.ScreenSnap.NextFrame(next,clock,30);
            }
        }

        [Test]
        public void MenusStayInFrontOfTheNextSeat()
        {
            var dock=BombayBlues.Shell.BBPlace.HallDistance(1.1f);
            var glass=BombayBlues.Shell.BBPlace.HallDistance(2.12f);
            Assert.Less(dock,glass);
            Assert.Less(glass,.85f);
            Assert.Less(dock,BombayBlues.Shell.BBPlace.HallDistance(1.3f));
        }

        [Test]
        public void TagIsTheScenesName()
        {
            Assert.AreEqual("[Portal]", DemoCatalog.Entry.LogTagFor("Assets/_Project/Demos/Portal/Portal.unity"));
            Assert.AreEqual("[Video]", new DemoCatalog.Entry { ScenePath = "Assets/_Project/Demos/Video/Video.unity" }.LogTag);
            Assert.IsNull(new DemoCatalog.Entry().LogTag);
        }

        [Test]
        public void KeptTagsAreKept()
        {
            // A tag no other test or demo uses, since the session log's tags last the whole run.
            const string tag = "[LogTagTestDemo]";
            Assert.IsFalse(SessionLog.IsTagged(tag + " Ready"));
            SessionLog.KeepTag(tag);
            SessionLog.KeepTag(tag);
            Assert.IsTrue(SessionLog.IsTagged(tag + " Ready"));
            Assert.IsFalse(SessionLog.IsTagged("Ready " + tag));
        }

        [Test]
        public void CoreTagsAreKeptAndEmptyOnesIgnored()
        {
            SessionLog.KeepTag(null);
            SessionLog.KeepTag("");
            Assert.IsTrue(SessionLog.IsTagged("[Demos] Entering portal"));
            Assert.IsFalse(SessionLog.IsTagged("Untagged line"));
        }

        [Test]
        public void PlayerCatalogIncludesOnlyReviewedRoutesAndExistingScenes()
        {
            var catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<DemoCatalog>("Assets/_Project/Demos/DemoCatalog.asset");
            Assert.IsNotNull(catalog);
            Assert.IsNotNull(UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.SceneAsset>(catalog.LobbyScenePath));
            var ids = new System.Collections.Generic.List<string>();
            foreach (var entry in catalog.Demos)
            {
                Assert.AreEqual(ids.Count, catalog.IndexOf(entry.Id));
                Assert.IsNotNull(UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.SceneAsset>(entry.ScenePath), entry.Id);
                ids.Add(entry.Id);
            }
            CollectionAssert.AreEqual(new[] { "cinema", "escape-monsoon", "escape-beach",
                "escape-himalaya", "calm-preview", "hunter-inbound", "hand-lessons" }, ids);
            Assert.IsFalse(catalog.TryGet(-1, out _));
            Assert.IsFalse(catalog.TryGet(ids.Count, out _));
        }
    }
}
