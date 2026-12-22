using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CardboardXR.Stereo.Tests
{
    public class StereoRigTests
    {
        // Headset settings rebuild the rig while Home is the active scene. The compositor went into Home
        // and was unloaded with it, so the next app froze on Home's last frames (21 Dec, G57).
        [Test]
        public void RebuiltCompositorStaysInTheRigsSceneNotTheActiveOne()
        {
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            var core = EditorSceneManager.NewPreviewScene();
            try
            {
                var head = new GameObject("Head");
                SceneManager.MoveGameObjectToScene(head, core);
                var rig = head.AddComponent<StereoRig>();
                void Set(string name, object value) => typeof(StereoRig).GetField(name, flags).SetValue(rig, value);
                Set("m_ScreenSizeOverride", new Vector2(.1556f, .0702f));
                Set("m_DistortionShader", Shader.Find("CardboardXR/Distortion"));
                Assert.AreNotEqual(core, SceneManager.GetActiveScene());
                typeof(StereoRig).GetMethod("Rebuild", flags).Invoke(rig, null);
                var compositor = (GameObject)typeof(StereoRig).GetField("m_Compositor", flags).GetValue(rig);
                Assert.AreEqual(core, compositor.scene);
            }
            finally { EditorSceneManager.ClosePreviewScene(core); }
        }
    }
}
