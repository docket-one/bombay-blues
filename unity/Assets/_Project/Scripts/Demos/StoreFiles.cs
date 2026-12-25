using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace CardboardXR.Demos
{
    public static class StoreFiles
    {
        [Serializable]
        public class Status
        {
            public string state, message, bundle, video, description;
            public long bytes, total, stored;
            public int version;
            public bool Installed => !string.IsNullOrEmpty(bundle);
        }

        public static string Active { get; private set; }
        public static string Video { get; private set; }
        static AssetBundle loaded;
        public static void Init(DemoCatalog catalog)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            catalog.AddMirror();
            Request("", "refresh");
#endif
        }

        public static Status Request(string id, string action = "status")
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var owner = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var api = new AndroidJavaClass("com.bombayblues.bridge.BBStore");
                return JsonUtility.FromJson<Status>(api.CallStatic<string>("request", owner, action, id));
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[Store] " + ex.Message);
                return new Status {state="unavailable", message="Store unavailable"};
            }
#else
            return new Status { state = "installed", bundle = "local" };
#endif
        }

        public static bool Ready(string id) => Request(id).Installed;

        public static IEnumerator Mount(DemoCatalog.Entry entry)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            var item = Request(entry.Id);
            if (!item.Installed || !File.Exists(item.bundle)) yield break;
            AssetBundleCreateRequest op = null;
            try { op = AssetBundle.LoadFromFileAsync(item.bundle); }
            catch (Exception e) { Debug.LogException(e); }
            if (op == null) yield break;
            yield return op;
            loaded = op.assetBundle;
            if (!loaded || !Array.Exists(loaded.GetAllScenePaths(), path =>
                string.Equals(path, entry.ScenePath, StringComparison.OrdinalIgnoreCase)))
            {
                Unmount();
                yield break;
            }
            Video = item.video;
#endif
            Active = entry.Id;
            yield break;
        }

        public static void Unmount()
        {
            Active = Video = null;
            if (loaded) loaded.Unload(true);
            loaded = null;
        }
    }
}
