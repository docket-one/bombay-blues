using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using BombayBlues.Platform;
using UnityEngine;
using UnityEngine.Android;

namespace BombayBlues.Platform.Android
{
    // IMediaLibrary on Android: BBMedia.java's MediaStore listing and background thumbnails, and Unity's
    // permission dialog for READ_MEDIA_VIDEO (READ_EXTERNAL_STORAGE on Android 12 and below).
    sealed class AndroidMediaLibrary : IMediaLibrary
    {
        static string MediaPermission => AndroidSdk >= 33 ? "android.permission.READ_MEDIA_VIDEO" : UnityEngine.Android.Permission.ExternalStorageRead;

        static int AndroidSdk
        {
            get
            {
                using var version = new AndroidJavaClass("android.os.Build$VERSION");
                return version.GetStatic<int>("SDK_INT");
            }
        }

        bool m_Asked;
        readonly string m_ThumbnailFolder = Path.Combine(Application.temporaryCachePath, "VideoThumbs");

        public MediaAccess Access => UnityEngine.Android.Permission.HasUserAuthorizedPermission(MediaPermission) ? MediaAccess.Granted
            : m_Asked ? MediaAccess.Denied : MediaAccess.NotAsked;

        public void RequestAccess(Action<bool> done)
        {
            if (Access == MediaAccess.Granted)
            {
                done?.Invoke(true);
                return;
            }
            m_Asked = true;
            var callbacks = new PermissionCallbacks();
            callbacks.PermissionGranted += _ => done?.Invoke(true);
            callbacks.PermissionDenied += _ => done?.Invoke(false);
            UnityEngine.Android.Permission.RequestUserPermission(MediaPermission, callbacks);
        }

        public List<PhoneVideo> Videos(int max)
        {
            var list = new List<PhoneVideo>();
            using var media = new AndroidJavaClass("com.bombayblues.bridge.BBMedia");
            var text = media.CallStatic<string>("videos", Context, max);
            if (string.IsNullOrEmpty(text))
                return list;
            foreach (var line in text.Split('\n'))
            {
                var parts = line.Split('\t');
                if (parts.Length < 6)
                    continue;
                list.Add(new PhoneVideo
                {
                    Id = long.Parse(parts[0], CultureInfo.InvariantCulture),
                    Title = parts[1],
                    Seconds = long.Parse(parts[2], CultureInfo.InvariantCulture) / 1000f,
                    Width = int.Parse(parts[3], CultureInfo.InvariantCulture),
                    Height = int.Parse(parts[4], CultureInfo.InvariantCulture),
                    Path = parts[5],
                });
            }
            return list;
        }

        public void PrepareThumbnails(IEnumerable<PhoneVideo> videos)
        {
            var ids = new List<long>();
            foreach (var video in videos)
                ids.Add(video.Id);
            if (ids.Count == 0)
                return;
            using var media = new AndroidJavaClass("com.bombayblues.bridge.BBMedia");
            media.CallStatic("thumbnails", Context, ids.ToArray(), m_ThumbnailFolder);
        }

        public string Thumbnail(PhoneVideo video)
        {
            var path = Path.Combine(m_ThumbnailFolder, $"thumb_{video.Id}.jpg");
            return File.Exists(path) ? path : null;
        }

        static AndroidJavaObject Context
        {
            get
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                return player.GetStatic<AndroidJavaObject>("currentActivity");
            }
        }
    }

    static class AndroidMediaLibraries
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register() => MediaLibrary.Factory = () => new AndroidMediaLibrary();
    }
}
