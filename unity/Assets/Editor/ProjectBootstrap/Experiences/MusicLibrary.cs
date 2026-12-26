using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ProjectBootstrap
{
    // The songs every title draws from are kept in design/music, with library.json saying who made each and
    // under which licence. Only the ones chosen here are copied into the app. One song per use.
    internal static class MusicLibrary
    {
        const string k_Folder = "Assets/BombayBlues/Audio/Music/";
        static string Library => Path.Combine(Application.dataPath, "../../design/music/");

        static readonly Dictionary<string, string> s_Uses = new()
        {
            ["drone-monsoon"] = "drive-drive.ogg",
            ["drone-kites"] = "drive-spinnin.ogg",
            ["drone-works"] = "drive-reusenoise-dnb-mix.ogg",
            ["gfc-menu"] = "epic-tendency.ogg",
            ["gfc-match"] = "drive-dawns-battle.ogg",
            ["hunter-menu"] = "epic-undercover.ogg",
            ["hunter-calm"] = "epic-interstellar-noodle.ogg",
            ["hunter-tense"] = "drive-the-dice-are-thrown.ogg",
            ["hunter-won"] = "drive-zest.ogg",
            ["dome"] = "epic-toward-isolation.ogg",
        };

        [Serializable]
        internal sealed class Song { public string file, title, artist, license, license_url, page_url; }

        [Serializable]
        sealed class All { public Song[] tracks; }

        internal static Song[] Songs() => File.Exists(Library + "library.json")
            ? JsonUtility.FromJson<All>(File.ReadAllText(Library + "library.json")).tracks : Array.Empty<Song>();

        // The song for a use, and the credit its licence asks for. A title without its song plays on without.
        internal static (AudioClip clip, string credit) For(string use)
        {
            if (!s_Uses.TryGetValue(use, out var file) || !File.Exists(Library + file) && !File.Exists(k_Folder + file))
            {
                Debug.LogWarning($"[Music] No song for {use}");
                return (null, "");
            }
            var song = Array.Find(Songs(), s => s.file == file) ?? throw new Exception($"{file} is not in library.json, so it can't be credited");
            if (!File.Exists(k_Folder + file))
            {
                Directory.CreateDirectory(k_Folder);
                File.Copy(Library + file, k_Folder + file);
                AssetDatabase.Refresh();
            }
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
            return (AssetDatabase.LoadAssetAtPath<AudioClip>(k_Folder + file), $"{song.title} by {song.artist} ({song.license})");
        }
    }
}
