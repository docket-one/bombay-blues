using System;
using System.IO;
using System.Reflection;
using System.Linq;
using UnityEngine.Video;
using CardboardXR.Demos;
using CardboardXR.Stereo;
using BombayBlues.World;
using UnityEngine;

using UnityEngine.SceneManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using Object = UnityEngine.Object;

namespace ProjectBootstrap {
[InitializeOnLoad]
internal static class AllAppsGallery {
  const string Armed="Bombay.ArtifactGallery.Run";
  static readonly string[] Names={"Cinema","CalmPreview","EscapeMonsoon","EscapeBeach","EscapeHimalaya","HandLessons"};
  static string Folder => Path.Combine(Directory.GetParent(Application.dataPath).Parent.FullName,"..","revised");
  static int i, ok; static bool stagedExtra; static Demo scenario;
  static double when;
  static Camera cam;
  static bool loading, requested; static double loadDeadline;
  static AllAppsGallery() {
    EditorApplication.playModeStateChanged += (s) => { if(s==PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Armed,false)) {
      SessionState.SetBool(Armed,false); i=ok=0; loading=true; when=EditorApplication.timeSinceStartup+.2;
      AudioListener.pause=true;
      EditorApplication.update+=Step;
    }};
  }
  public static void Run() {
    StereoBuilder.BuildScenes();
    AssetReview.Run();
    EditorSceneManager.OpenScene(DemoScenes.LobbyFolder + "/Lobby.unity");
    EnvironmentShots.Render(Path.Combine(Folder,"Home"));
    Directory.CreateDirectory(Folder);
    SessionState.SetBool(Armed,true);
    EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
    EditorApplication.isPlaying=true;
  }
  static void Step() {
    if(EditorApplication.timeSinceStartup<when) return;
    if(i==Names.Length) { EditorApplication.update-=Step; Debug.Log($"[Gallery] {ok}/{Names.Length} captured."); EditorApplication.Exit(ok==Names.Length?0:1); return; }
    var key=Names[i];
    try {
      if(loading) {
        var path=$"Assets/_Project/Demos/{key}/{key}.unity";
        if(!requested) {
          EditorSceneManager.LoadSceneInPlayMode(path,new LoadSceneParameters(LoadSceneMode.Single));
          requested=true; loadDeadline=EditorApplication.timeSinceStartup+12; when=EditorApplication.timeSinceStartup+.15; return;
        }
        var scene=SceneManager.GetSceneByPath(path);
        if(!scene.IsValid() || !scene.isLoaded) {
          if(EditorApplication.timeSinceStartup>loadDeadline) throw new Exception("Scene load timed out: "+path);
          return;
        }
        requested=false;
        SceneManager.SetActiveScene(scene);
        foreach(var c in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)) c.enabled=false;
        foreach(var lamps in Object.FindObjectsByType<BBLamps>(FindObjectsSortMode.None)) lamps.Apply();
        BBEnvironment.SetDim(0,true);
        var host=new GameObject("Gallery stationary core");
        var core=host.AddComponent<CoreServices>();
        var head=new GameObject("Gallery stationary head");
        head.SetActive(false); var fusion=head.AddComponent<HeadPoseFusion>();
        fusion.enabled=false; head.SetActive(true);
        var fade=new GameObject("Screen Fade"); fade.transform.SetParent(head.transform,false);
        fade.AddComponent<MeshRenderer>();fade.AddComponent<ScreenFade>();
        var manager=host.AddComponent<DemoManager>(); manager.enabled=false;
        typeof(CoreServices).GetField("m_Fusion",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(core,fusion);
        typeof(CoreServices).GetField("m_Demos",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(core,manager);
        var gaze=head.AddComponent<CardboardXR.Interaction.GazePointer>();
        gaze.enabled=false;
        typeof(CoreServices).GetField("m_Gaze",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(core,gaze);
        cam=new GameObject("Gallery camera").AddComponent<Camera>();
        cam.enabled=false;cam.tag="MainCamera"; cam.gameObject.AddComponent<AudioListener>();
        cam.fieldOfView=67;cam.nearClipPlane=.05f;cam.farClipPlane=130;
        cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.025f,.035f,.055f);
        cam.transform.position=head.transform.position;
        if(key=="Cinema") cam.transform.rotation=Quaternion.Euler(-16,0,0);
        if(key.StartsWith("Escape")) cam.transform.rotation=Quaternion.Euler(6,0,0);
        var demos=scene.GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<Demo>()).ToArray();
        if(demos.Length==0) throw new Exception("No Demo entry");
        scenario=demos[0];stagedExtra=false;
        foreach(var d in demos) d.OnDemoEnter(core);
        var calm=Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).FirstOrDefault(x=>x.GetType().Name=="CalmWorld");
        if(key=="CalmPreview" && calm != null) calm.GetType().GetMethod("SkipTitle",BindingFlags.Instance|BindingFlags.Public)?.Invoke(calm,null);
        loading=false;when=EditorApplication.timeSinceStartup+1.25;
      } else {
        var rt=new RenderTexture(1360,765,24,RenderTextureFormat.ARGB32){antiAliasing=2};
        var img=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
        var prev=RenderTexture.active; cam.targetTexture=rt;
        try {
          Canvas.ForceUpdateCanvases();
          if (stagedExtra && key=="Cinema") {
            var player=scenario.GetComponent<VideoPlayer>();
            if (!player || !player.isPrepared || player.frame<1) throw new InvalidOperationException("Bundled movie has no decoded frames");
            Debug.Log($"[Gallery] Cinema frame {player.frame}, {player.width}x{player.height}");
          }

          cam.Render();RenderTexture.active=rt;
          img.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);img.Apply();
          var dst=Path.Combine(Folder,key+(stagedExtra?"-active":"")+".png"); File.WriteAllBytes(dst,img.EncodeToPNG());
          if(!stagedExtra){if(key!="Cinema")ok++;Debug.Log($"[Gallery] Captured {key}.");}
          else {ok++;Debug.Log($"[Gallery] Captured active {key}.");}
        } finally {cam.targetTexture=null;RenderTexture.active=prev;rt.Release();Object.Destroy(rt);Object.Destroy(img);}
        if (!stagedExtra && key=="Cinema") {
          ((BombayBlues.Experiences.CinemaDemo)scenario).PlayBundledForReview();
          cam.fieldOfView=89; cam.transform.rotation=Quaternion.Euler(-20,0,0);
          stagedExtra=true;when=EditorApplication.timeSinceStartup+7;return;
        }
        scenario.OnDemoExit(Object.FindAnyObjectByType<CoreServices>());
        i++; loading=true; when=EditorApplication.timeSinceStartup+.15;
      }
    }catch(Exception ex){Debug.LogError("[Gallery] Failed "+key+": "+ex);i++;requested=false;loading=true;when=EditorApplication.timeSinceStartup+.15;}
  }
}
}
