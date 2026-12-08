using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace BombayBlues.Platform
{
    // A video on the phone, as the platform's media library lists it.
    public class PhoneVideo
    {
        public long Id;
        public string Title;
        public float Seconds;
        public int Width;
        public int Height;
        // A path VideoPlayer.url plays.
        public string Path;
    }

    public enum MediaAccess
    {
        Granted,
        NotAsked,
        Denied,
    }

    // The phone's own videos (IPlatform, rule 2): Android's MediaStore (Gallery, Movies, Downloads) behind
    // one interface; iOS fills it from the Photos library when the Mac arrives. Asking for access is the
    // platform's own dialog, shown just in time (the first time Cinema opens).
    public interface IMediaLibrary
    {
        MediaAccess Access { get; }
        // Shows the platform's permission dialog; done(true) once access is granted.
        void RequestAccess(Action<bool> done);
        // Newest first, at most max.
        List<PhoneVideo> Videos(int max);
        // Starts making thumbnails for these videos in the background; Thumbnail says when one is ready.
        void PrepareThumbnails(IEnumerable<PhoneVideo> videos);
        // A thumbnail image file's path, or null while it's being made (or if there can't be one).
        string Thumbnail(PhoneVideo video);
    }

    public static class MediaLibrary
    {
        // Set by the platform's adapter at startup (AndroidMediaLibrary).
        public static Func<IMediaLibrary> Factory;

        static IMediaLibrary s_Instance;

        public static IMediaLibrary Instance => s_Instance ??= Factory?.Invoke() ?? new FolderMediaLibrary();
    }

    // In the Editor and until a platform adapter exists: the videos in the app's own Videos folder.
    public class FolderMediaLibrary : IMediaLibrary
    {
        static readonly string[] k_Extensions = { ".mp4", ".mov", ".m4v", ".webm" };

        public MediaAccess Access => MediaAccess.Granted;

        public void RequestAccess(Action<bool> done) => done?.Invoke(true);

        public List<PhoneVideo> Videos(int max)
        {
            var list = new List<PhoneVideo>();
            var folder = System.IO.Path.Combine(Application.persistentDataPath, "Videos");
            if (!Directory.Exists(folder))
                return list;
            var id = 1L;
            foreach (var file in Directory.GetFiles(folder))
            {
                if (Array.IndexOf(k_Extensions, System.IO.Path.GetExtension(file).ToLowerInvariant()) < 0)
                    continue;
                list.Add(new PhoneVideo { Id = id++, Title = System.IO.Path.GetFileNameWithoutExtension(file), Path = file });
                if (list.Count >= max)
                    break;
            }
            return list;
        }

        public void PrepareThumbnails(IEnumerable<PhoneVideo> videos) { }

        public string Thumbnail(PhoneVideo video) => null;
    }
}
