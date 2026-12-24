using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ProjectBootstrap
{
    // The songs every title draws from: Assets/BombayBlues/Audio/Music, with library.json saying who made each
    // and under which licence. Only songs a scene uses are in a build. One song per use, chosen here.
    internal static class MusicLibrary
    {
        const string k_Folder = "Assets/BombayBlues/Audio/Music/";

        static readonly Dictionary<string, string> s_Uses = new()
        {
        };

        [Serializable]
        internal sealed class Song { public string file, title, artist, licence, licence_url, page; }

        [Serializable]
        sealed class All { public Song[] songs; }

        internal static Song[] Songs() => File.Exists(k_Folder + "library.json")
            ? JsonUtility.FromJson<All>(File.ReadAllText(k_Folder + "library.json")).songs : Array.Empty<Song>();

        // The song for a use, and the credit its licence asks for. A title without its song plays on without.
        internal static (AudioClip clip, string credit) For(string use)
        {
            if (!s_Uses.TryGetValue(use, out var file) || !File.Exists(k_Folder + file))
            {
                Debug.LogWarning($"[Music] No song for {use}");
                return (null, "");
            }
            var song = Array.Find(Songs(), s => s.file == file) ?? throw new Exception($"{file} is not in library.json, so it can't be credited");
            var importer = (AudioImporter)AssetImporter.GetAtPath(k_Folder + file);
            var want = importer.defaultSampleSettings;
            if (want.loadType != AudioClipLoadType.Streaming)
            {
                // Streamed: minutes of music would not fit in memory unpacked.
                want.loadType = AudioClipLoadType.Streaming;
                want.compressionFormat = AudioCompressionFormat.Vorbis;
                want.quality = 0.5f;
                importer.defaultSampleSettings = want;
                importer.SaveAndReimport();
            }
            return (AssetDatabase.LoadAssetAtPath<AudioClip>(k_Folder + file), $"{song.title} by {song.artist} ({song.licence})");
        }
    }
}
