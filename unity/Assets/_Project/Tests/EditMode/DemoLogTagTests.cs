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
        [TestCase("mirror",false)]
        [TestCase("cinema",false)]
        [TestCase("unknown",false)]
        public void CaptureFailsClosed(string route,bool expected)
        {
            var policy = BombayBlues.Shell.CapturePolicy.Resolve(route,false,true);
            Assert.AreEqual(expected,policy.Allows(false));
            Assert.AreEqual(expected,policy.Allows(true));
            Assert.IsFalse(BombayBlues.Shell.CapturePolicy.Resolve(route,true,true).Allows(false));
            Assert.IsFalse(BombayBlues.Shell.CapturePolicy.Resolve(route,false,false).Allows(true));
            Assert.AreEqual(expected,policy.AllowsAudioCapture);
            policy.HasEyeSpecificContent=true;
            Assert.IsFalse(policy.Allows(false));
            Assert.IsFalse(policy.Allows(true));
            Assert.IsFalse(policy.AllowsAudioCapture);
            Assert.IsFalse(BombayBlues.Shell.CapturePolicy.Resolve(route,true,true).AllowsAudioCapture);
            Assert.IsFalse(BombayBlues.Shell.CapturePolicy.Resolve(route,false,false).AllowsAudioCapture);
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
                "escape-himalaya", "calm-preview", "hand-lessons" }, ids);
            Assert.IsFalse(catalog.TryGet(-1, out _));
            Assert.IsFalse(catalog.TryGet(ids.Count, out _));
        }
    }
}
