using System;
using System.Collections.Generic;
using System.Linq;
using BombayBlues.Experiences;
using CardboardXR.Demos;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;
using Sort = BombayBlues.Experiences.HunterThing.Sort;

namespace ProjectBootstrap
{
    // Hunter Inbound's scene: the three places with everything loose in them, the bodies rounds are made from, sound and menus.
    sealed class HunterSetup : DemoSetup
    {
        public override string Name => "HunterInbound";
        public override int Order => 60;
        public override DemoCatalog.Entry Entry => new()
        {
            Id = "hunter-inbound", Title = "Hunter Inbound",
            Description = "Hunter Inbound: run on your own two arms through a school at night, an old picture palace and a lodge by the sea, while something with a saw for a hand looks for you. Hunt or be hunted, find the one who isn't a monkey, or get through twelve nights.",
            Tagline = "Run. It is as fast as you", Icon = "arcade", Category = "arcade",
            Art = WorldBuilder.Tile("hunter-cover"), Tint = new Color(0.85f, 0.42f, 0.10f),
            Requirements = new DemoRequirements { SixDof = Need.Off, Passthrough = Need.Off, Hands = Need.On },
        };

        public override void BuildScene(string folder)
        {
            var root = new GameObject("Hunter Inbound");
            var game = root.AddComponent<HunterGame>();
            var world = new GameObject("World").transform;
            world.SetParent(root.transform, false);
            var places = new[] { Place("Regal", world), Place("Lodge", world), Place("School", world) };
            foreach (var one in places)
            {
                one.Air = AssetDatabase.LoadAssetAtPath<AudioClip>($"{k_Sounds}{one.name.ToLowerInvariant()}-air.ogg");
                one.gameObject.SetActive(false);
            }
            var cast = Cast(world);
            var blood = HunterBodies.Paint("Blood", "BombayBlues/Hunter Blood");
            HunterBlood.Make(blood, world);
            var sound = Sound(root.transform);
            FootballSetup.Fill(game, ("m_World", world), ("m_Cast", cast), ("m_Sound", sound), ("m_Trailer", AssetDatabase.LoadAssetAtPath<UnityEngine.Video.VideoClip>("Assets/BombayBlues/Video/hunter-trailer.mp4")),
                ("m_Shade", HunterBodies.Paint("Shade", "BombayBlues/Hunter Shade")),
                ("m_Vignette", HunterProps.Put("Vignette", root.transform, HunterBodies.Save(DroneRacerSetup.Ring(), HunterBodies.Folder + "/Vignette.asset"), Vector3.zero, HunterBodies.Paint("Vignette", "BombayBlues/Race Vignette")).GetComponent<MeshRenderer>()), ("m_Mic", root.AddComponent<HunterMic>()),
                ("m_OverText", Shader.Find("TextMeshPro/Mobile/Distance Field Overlay")), ("m_OverShape", Shader.Find("BombayBlues/Over UI")));
            var fields = new SerializedObject(game);
            Many(fields.FindProperty("m_Places"), places);
            fields.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---- Sound ----

        const string k_Sounds = "Assets/BombayBlues/Audio/Hunter/";

        static HunterSound Sound(Transform parent)
        {
            var sound = new GameObject("Sound").AddComponent<HunterSound>();
            sound.transform.SetParent(parent, false);
            var clips = AssetDatabase.FindAssets("t:AudioClip", new[] { k_Sounds.TrimEnd('/') }).Select(guid => AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(guid))).OrderBy(clip => clip.name).ToArray();
            foreach (var cue in Enum.GetNames(typeof(HunterMatch.Cue)))
                if (!clips.Any(clip => clip.name.TrimEnd('1', '2', '3', '4') == cue.ToLowerInvariant()))
                    throw new Exception("No sound for " + cue);
            var songs = new[] { "hunter-menu", "hunter-calm", "hunter-tense", "hunter-won" }.Select(MusicLibrary.For).ToArray();
            FootballSetup.Fill(sound, ("m_Heart", AssetDatabase.LoadAssetAtPath<AudioClip>(k_Sounds + "heart.ogg")));
            var fields = new SerializedObject(sound);
            Many(fields.FindProperty("m_Clips"), clips.Where(clip => char.IsDigit(clip.name[^1])).ToArray());
            Many(fields.FindProperty("m_Songs"), songs.Select(song => song.clip).ToArray());
            const string licence = " (CC BY 3.0)";
            if (songs.Any(song => !song.credit.EndsWith(licence)))
                throw new Exception("A song with another licence: say so in Settings");
            fields.FindProperty("m_Credit").stringValue = string.Join(", ", songs.Select(song => song.credit[..^licence.Length])) + ". All CC BY 3.0";
            fields.ApplyModifiedPropertiesWithoutUndo();
            return sound;
        }

        static void Many(SerializedProperty list, Object[] all)
        {
            list.arraySize = all.Length;
            for (var i = 0; i < all.Length; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = all[i];
        }

        // ---- The bodies ----

        internal static HunterCast Cast(Transform parent)
        {
            var cast = new GameObject("Cast").AddComponent<HunterCast>();
            cast.transform.SetParent(parent, false);
            var monkey = HunterBodies.Make("monkey", cast.transform, HunterCast.Furs[0].fur, HunterCast.Furs[0].tips);
            var bare = HunterBodies.Make("monster", cast.transform, new Color(0.085f, 0.060f, 0.058f), new Color(0.50f, 0.36f, 0.30f));
            var monsters = new List<Object> { bare };
            for (var i = 1; i < HunterBodies.Monsters.Length; i++)
            {
                var one = HunterBodies.Equip(bare, HunterBodies.Monsters[i]);
                one.transform.SetParent(cast.transform, false);
                monsters.Add(one);
            }
            var ears = HunterProps.Make("Ears", cast.transform);
            FootballSetup.Fill(cast, ("m_Monkey", monkey), ("m_Ears", ears));
            var fields = new SerializedObject(cast);
            Many(fields.FindProperty("m_Monsters"), monsters.ToArray());
            fields.ApplyModifiedPropertiesWithoutUndo();
            foreach (Transform one in cast.transform)
                one.gameObject.SetActive(false);
            return cast;
        }

        // ---- The places ----

        static readonly Vector3[] s_RegalSpots =
        {
            new(0, 0, -14.4f), new(5, 0, -6), new(-4.5f, 0, -6), new(-10.5f, 4.8f, -2), new(10.5f, 4.8f, -2), new(0, 4.8f, -2.3f), new(-12.9f, 0, 3), new(12.9f, 0, 3), new(0, 0, 6), new(-4.1f, 0, 12), new(4.1f, 0, 12), new(-12.9f, 0, 20),
            new(12.9f, 0, 20), new(-4.1f, 0, 22), new(4.1f, 0, 22), new(0, 0, 29f), new(-12, 0, 31), new(12, 0, 31), new(-12, 1.1f, 37.8f), new(12, 1.1f, 37.8f), new(0, 1.1f, 36.3f), new(0, 1.1f, 41.3f), new(-6, 1.1f, 44.8f), new(6, 1.1f, 43),
            new(12, 1.1f, 45), new(-10.5f, 4.8f, 9.6f), new(10.5f, 4.8f, 9.6f), new(-5.6f, 4.8f, 5), new(5.6f, 4.8f, 5),
        };
        static readonly Vector3[] s_RegalPieces =
        {
            new(3, 0, -15.1f), new(-5.2f, 0, -2.6f), new(10.6f, 4.8f, -1.2f), new(-10.6f, 4.8f, -1.2f), new(13.2f, 0, 2), new(-13.2f, 0, 8), new(13.3f, 0, 27.5f), new(-13.2f, 0, 32), new(1.5f, 0, 28.9f), new(-12.5f, 1.1f, 42.5f), new(10.2f, 1.1f, 42.8f), new(-4, 1.1f, 45),
            new(12.9f, 4.8f, 9.9f), new(-12.9f, 4.8f, 9.9f), new(2.4f, 0, 2.4f),
        };
        static readonly Vector3[] s_LodgeSpots =
        {
            new(1.3f, 0, 0), new(1, 0, -7.2f), new(0, 0, 7.5f), new(-6.3f, 0, 0), new(-13.8f, 0, -7.5f), new(-8.8f, 0, 0), new(-9.2f, 0, 7.7f), new(9.4f, 0, 7.4f), new(8.8f, 0, -7), new(13.9f, 0, 2.2f), new(-12, 0, 10), new(0, 0, 10), new(12, 0, 10),
            new(-6.3f, 4, 0), new(6.3f, 4, 0), new(0, 4, -7.3f), new(0, 4, 7.3f), new(-9, 4, -4), new(-13, 4, -1.4f), new(-9, 4, 4), new(13, 4, 1.4f), new(9, 4, -4), new(9, 4, 4), new(0, 4, 10), new(-12, 4, 10), new(12, 4, 10),
            new(-6.3f, 8, 0), new(6.3f, 8, 0), new(0, 8, -7.3f), new(0, 8, 7.3f), new(-9, 8, -1), new(-13, 8, 3.5f), new(9, 8, -1), new(13, 8, 3.5f), new(-9, 8, 7.8f), new(9, 8, 7.8f),
        };
        static readonly Vector3[] s_LodgePieces =
        {
            new(-14, 0, -8), new(-14.2f, 0, 7.9f), new(8.7f, 0, -7.9f), new(13.9f, 0, 7.8f), new(-13.9f, 0, 10.7f), new(13.9f, 0, 10.7f), new(-8.7f, 4, -7.9f), new(-14.2f, 4, 1f), new(14.2f, 4, -1f), new(8.7f, 4, 7.9f), new(12, 4, 10.7f), new(-14.2f, 8, 7.8f),
            new(14.2f, 8, 7.8f), new(-8.7f, 8, -7.9f), new(8.7f, 8, 1.4f),
        };

        // The school: ground floor from the road to the back, then upstairs.
        static readonly Vector3[] s_SchoolSpots =
        {
            new(0, 0, -20), new(-33, 0, -12), new(-22, 0, -12), new(-10, 0, -12), new(0, 0, -12), new(10, 0, -12), new(22, 0, -12), new(33, 0, -12), new(-27, 0, -18), new(-15, 0, -17.4f), new(18, 0, -17.4f), new(26, 0, -18), new(35, 0, -22.5f),
            new(-8, 0, -6), new(8, 0, 6), new(-14, 0, -4), new(13.2f, 0, 4), new(0, 0, 11.6f), new(-27, 0, 2), new(-35, 0, 14), new(-27, 1.1f, 23), new(-19, 0, 17), new(24, 0, 0), new(24, 0, 13), new(18.6f, 0, 24), new(36, 0, 19),
            new(-5, 0, 18.5f), new(-15.5f, 0, 21), new(6, 0, 18.3f), new(15.5f, 0, 20.8f), new(0, 0, 25), new(-30, 4.4f, -17), new(-15, 4.4f, -17.4f), new(-20, 4.4f, -12), new(0, 4.4f, -12), new(20, 4.4f, -12), new(33, 4.4f, -11), new(18.4f, 4.4f, -18),
            new(29, 4.4f, -20), new(-13.2f, 4.4f, 0), new(13.2f, 4.4f, 0), new(0, 4.4f, 11.6f), new(-7, 4.4f, 20), new(-1, 4.4f, 18), new(8, 4.4f, 24.2f), new(-18.8f, 4.4f, 8), new(-35.2f, 4.4f, 8), new(27, 4.4f, -7.2f),
        };
        static readonly Vector3[] s_SchoolPieces =
        {
            new(-36, 0, -17), new(25, 4.4f, -16.4f), new(-19, 0, 25.2f), new(36, 0, 25.8f), new(-16, 0, 15.4f), new(-24, 0, -16.4f), new(8.4f, 0, -16.6f), new(24, 0, -16.3f), new(-35.8f, 0, -7.6f), new(-35.6f, 1.1f, 24), new(18.2f, 0, 15.8f), new(16, 0, 15.6f),
            new(-1.6f, 0, 26), new(-36, 4.4f, -18.2f), new(-22, 4.4f, -26), new(8, 4.4f, -20.4f), new(35.8f, 4.4f, -16.4f), new(-4.4f, 4.4f, 18), new(15.6f, 4.4f, 24.4f), new(-35.4f, 4.4f, 17), new(35.6f, 4.4f, -7.4f), new(9, 0, -7.4f),
        };

        internal static HunterPlace Place(string which, Transform parent)
        {
            var map = which switch { "Regal" => HunterMaps.Regal(), "Lodge" => HunterMaps.Lodge(), _ => HunterMaps.School() };
            map.transform.SetParent(parent, false);
            var place = map.AddComponent<HunterPlace>();
            var from = map.transform;
            (place.Water, place.Spots, place.PieceSpots) = which switch
            {
                "Regal" => (new Bounds(new Vector3(0, -1.1f, 32.6f), new Vector3(20, 1.1f, 5.2f)), s_RegalSpots, s_RegalPieces),
                "Lodge" => (new Bounds(new Vector3(0, -1.1f, 15.1f), new Vector3(30, 1.1f, 6.9f)), s_LodgeSpots, s_LodgePieces),
                _ => (new Bounds(new Vector3(27.5f, -1.1f, 22.3f), new Vector3(15, 1.1f, 5.4f)), s_SchoolSpots, s_SchoolPieces),
            };
            Ways(place, which);
            if (which == "Regal")
            {
                (place.Title, place.Known) = ("The Regal", "A picture palace, long shut. The rain has filled the orchestra pit");
                (place.Piece, place.Pieces, place.Desk, place.Show) = ("A reel", "reels", "the projector", "Start the film");
                place.Gather = new Vector3(0, 0, -8);
                place.MonkeyStarts = new Vector3[] { new(3, 0, -13), new(-4.1f, 0, 20), new(5.5f, 4.8f, 9.4f), new(10, 1.1f, 40.5f) };
                place.MonsterStarts = new Vector3[] { new(-3, 0, -13), new(3, 1.1f, 44.2f), new(0, 4.8f, -2.3f), new(12.8f, 0, 27) };
                place.Doors = new[] { Door(from, new Vector3(5.6f, 0, 0.2f), 0f, 0.3f), Door(from, new Vector3(-5.6f, 0, 0.2f), 0f, 0.3f), Door(from, new Vector3(5.6f, 4.8f, 0.2f), 0f, 0.3f) };
                place.Shutters = new[] { Shutter(from, new Vector3(-5.6f, 4.8f, 0.2f), 0f) };
                place.Machine = Projector(from, new Vector3(0, 4.8f, 9.3f), out var beam);
                place.Bell = Bell(from, new Vector3(0, 0, -8), true);
                place.Exit = new Bounds(new Vector3(1.5f, 1.2f, -14.7f), new Vector3(3.2f, 2.8f, 2f));
                place.WayOut = WayOut(from, new Vector3(1.5f, 0, -15.84f), 0f, out var street);
                place.ShowOn = new[] { beam, street };
                place.Sheet = HunterProps.Water(from, 20f, 5.2f, "Pit");
                place.Sheet.transform.localPosition = new Vector3(0, -0.55f, 32.6f);
                place.Things = Things(from, "Reel", s_RegalPieces, new (string, Vector3)[] { ("Bucket", new(5.0f, 0, -3)), ("Crate", new(-4.1f, 0, 14)), ("Ball", new(4.1f, 0, 27.6f)), ("Lantern", new(12.6f, 0, 11)), ("Stool", new(-10, 1.1f, 39)), ("Crate", new(6.4f, 4.8f, 3)) },
                    new Vector3[] { new(8.6f, 0, -6.4f), new(8.6f, 1.1f, 44.6f) }, new Vector3[] { new(-12, 1.1f, 40), new(-10.8f, 4.8f, -3.4f) });
            }
            else if (which == "Lodge")
            {
                (place.Title, place.Known) = ("Sea View Lodge", "Three floors, six rooms, and something in the water");
                place.Minutes = 2f;   // smaller, so shorter
                (place.Piece, place.Pieces, place.Desk, place.Show) = ("A key", "keys", "the front desk", "Unlock the way out");
                place.Gather = new Vector3(1.3f, 0, 0);
                place.MonkeyStarts = new Vector3[] { new(-9.4f, 0, 7.4f), new(9.6f, 0, 7f), new(-9.4f, 4, -3), new(9.4f, 8, 3) };
                place.MonsterStarts = new Vector3[] { new(1.5f, 0, -7), new(-9.6f, 8, 3.4f), new(10, 4, 1.4f), new(0, 4, 10) };
                place.Doors = new[]
                {
                    Door(from, new Vector3(-7.75f, 0, -4.5f), -90f, 0.25f), Door(from, new Vector3(7.75f, 0, -4.5f), 90f, 0.25f), Door(from, new Vector3(-7.75f, 4, -4.5f), -90f, 0.25f), Door(from, new Vector3(7.75f, 4, 4.5f), 90f, 0.25f),
                    Door(from, new Vector3(-7.75f, 8, 4.5f), -90f, 0.25f),
                };
                place.Shutters = new[] { Shutter(from, new Vector3(7.75f, 0, 4.5f), 90f) };
                place.Machine = Mark(from, "Desk", new Vector3(5.5f, 1.12f, 0));
                place.Bell = Bell(from, new Vector3(5.5f, 1.12f, -0.8f), false);
                place.Exit = new Bounds(new Vector3(0, 1.2f, -7.4f), new Vector3(3.2f, 2.8f, 2f));
                place.WayOut = WayOut(from, new Vector3(0, 0, -8.42f), 0f, out var road);
                place.ShowOn = new[] { road };
                place.Sheet = HunterProps.Water(from, 120f, 42f, "Sea");
                place.Sheet.transform.localPosition = new Vector3(0, -0.55f, 27f);
                place.Things = Things(from, "Key", s_LodgePieces, new (string, Vector3)[] { ("Stool", new(-9, 0, -7)), ("Bucket", new(9, 0, 6.6f)), ("Ball", new(3.6f, 0, 10)), ("Crate", new(-6.3f, 4, 6.8f)), ("Lantern", new(9, 4, 6)), ("Crate", new(-9, 8, 0)) },
                    new Vector3[] { new(13.6f, 0, 1.6f), new(-13.6f, 8, 0.8f) }, new Vector3[] { new(-13.8f, 0, 10), new(13.8f, 4, 2.4f) });
            }
            else
            {
                (place.Title, place.Known) = ("Banyan High", "The big one: a whole school at night. Nobody uses the old end");
                place.Minutes = 3f;   // the largest, so the longest
                (place.Piece, place.Pieces, place.Desk, place.Show) = ("A register", "registers", "the head's desk", "Open the gate");
                place.Gather = new Vector3(0, 0, -20);
                place.MonkeyStarts = new Vector3[] { new(6, 0, 18.3f), new(-5, 0, 21.6f), new(24, 0, 6), new(-15, 4.4f, -17.4f) };
                place.MonsterStarts = new Vector3[] { new(-26, 1.1f, 23), new(27, 4.4f, -20), new(18.6f, 0, 22), new(8, 0, -6) };
                place.Doors = new[]
                {
                    Door(from, new Vector3(-27, 0, -8.825f), 0f, 0.25f), Door(from, new Vector3(27, 0, -8.825f), 0f, 0.25f), Door(from, new Vector3(-11, 0, -15.15f), 180f, 0.25f), Door(from, new Vector3(19, 0, -15.15f), 180f, 0.25f), Door(from, new Vector3(30, 0, -15.15f), 180f, 0.25f),
                    Door(from, new Vector3(-13, 0, 14.175f), 0f, 0.25f), Door(from, new Vector3(12, 0, 14.175f), 0f, 0.25f), Door(from, new Vector3(20.6f, 0, 17.175f), 0f, 0.25f), Door(from, new Vector3(-8, 4.4f, 14.175f), 0f, 0.25f), Door(from, new Vector3(-30, 4.4f, -15.15f), 180f, 0.25f),
                };
                place.Shutters = new[] { Shutter(from, new Vector3(16.825f, 0, -5), 90f), Shutter(from, new Vector3(-16.825f, 0, 11.5f), -90f), Shutter(from, new Vector3(11, 4.4f, -15.15f), 180f) };
                place.Machine = Mark(from, "Desk", new Vector3(-10, 5.3f, 23.6f));
                place.Bell = Bell(from, new Vector3(0, 0, -20), true);
                place.Exit = new Bounds(new Vector3(0, 1.2f, -25.9f), new Vector3(3.2f, 2.8f, 2f));
                place.WayOut = WayOut(from, new Vector3(0, 0, -26.92f), 0f, out var gate);
                place.ShowOn = new[] { gate };
                place.Sheet = HunterProps.Water(from, 15f, 5.4f, "Pool");
                place.Sheet.sharedMaterial.SetVector("_Deep", new Vector4(0.004f, 0.11f, 0.13f));
                place.Sheet.transform.localPosition = new Vector3(27.5f, -0.55f, 22.3f);
                place.Things = Things(from, "Register", s_SchoolPieces, new (string, Vector3)[]
                    {
                        ("Basketball", new(26.3f, 0, 5.7f)), ("Stool", new(-26, 0, -19)), ("Bucket", new(25, 0, -18.6f)), ("Crate", new(-19, 0, 21)), ("Lantern", new(18, 4.4f, -20.6f)), ("Crate", new(13.4f, 0, 6)), ("Bucket", new(-5, 0, 16)), ("Stool", new(-25.4f, 4.4f, -24)), ("Lantern", new(5, 0, 23.4f)), ("Crate", new(-13.2f, 4.4f, 6)),
                    },
                    new Vector3[] { new(-5, 4.4f, 22), new(-25.4f, 4.4f, -16.6f), new(31, 0, 14.6f) }, new Vector3[] { new(-16, 0, 17.6f), new(35.4f, 4.4f, -20.4f), new(-18.6f, 0, 25.6f) });
                place.Ball = place.Things[0];
                place.Hoops = new Vector3[] { new(26.3f, 3f, 15.05f), new(26.3f, 3f, -3.65f) };
                // The score, on the black board over the court.
                var score = new GameObject("Score").AddComponent<TextMeshPro>();
                score.transform.SetParent(from, false);
                score.transform.SetLocalPositionAndRotation(new Vector3(17.14f, 6.6f, 3.5f), Quaternion.Euler(0f, -90f, 0f));
                score.rectTransform.sizeDelta = new Vector2(4.5f, 1.6f);
                (score.font, score.fontSize, score.alignment, score.lineSpacing) = (BombayBlues.UI.BBAssets.Instance.SemiBold, 11f, TextAlignmentOptions.Center, -30f);
                place.Score = score;
                place.Count(0, 0);
            }
            place.Beast = HunterProps.Shark(from);
            place.Beast.transform.localPosition = place.Water.center + Vector3.down * 9f;
            foreach (var door in place.Doors)
                door.Mend();
            foreach (var shutter in place.Shutters)
                shutter.Raise();
            foreach (var thing in place.Things)
                thing.gameObject.SetActive(thing.Kind != Sort.Piece);
            foreach (var one in place.ShowOn)
                one.SetActive(false);
            EditorUtility.SetDirty(place);
            return place;
        }

        static Transform Mark(Transform parent, string name, Vector3 at)
        {
            var mark = new GameObject(name).transform;
            mark.SetParent(parent, false);
            mark.localPosition = at;
            return mark;
        }

        // Where one can walk, worked out from the same solids everybody stands on.
        static void Ways(HunterPlace place, string which)
        {
            var from = new List<NavMeshBuildSource>();
            Physics.SyncTransforms();
            NavMeshBuilder.CollectSources(place.transform, HunterMover.Solid, NavMeshCollectGeometry.PhysicsColliders, 0, new List<NavMeshBuildMarkup>(), from);
            // Nobody who lives here walks into the water.
            var wet = place.Water;
            from.Add(new NavMeshBuildSource { shape = NavMeshBuildSourceShape.ModifierBox, area = 1, size = wet.size + new Vector3(0.6f, 2f, 0.6f), transform = Matrix4x4.Translate(place.transform.TransformPoint(wet.center) + Vector3.down * 0.5f) });
            var how = NavMesh.GetSettingsByID(0);
            (how.agentRadius, how.agentHeight, how.agentClimb, how.agentSlope) = (0.3f, 1.7f, 0.5f, 46f);
            (how.overrideVoxelSize, how.voxelSize) = (true, 0.1f);
            var data = NavMeshBuilder.BuildNavMeshData(how, from, new Bounds(new Vector3(0, 5, 14), new Vector3(80, 40, 90)), Vector3.zero, Quaternion.identity);
            data.name = which + " ways";
            FootballSetup.Fill(place, ("m_Ways", HunterBodies.Save(data, $"Assets/_Project/Demos/Hunter/{which}/Ways.asset")));
        }

        static HunterDoor Door(Transform parent, Vector3 at, float yaw, float face)
        {
            var root = Mark(parent, "Door", at);
            root.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var door = root.gameObject.AddComponent<HunterDoor>();
            door.Leaves = new Transform[2];
            for (var i = 0; i < 2; i++)
            {
                var hinge = Mark(root, "Hinge", new Vector3(i == 0 ? -1.6f : 1.6f, 0f, face));
                var leaf = HunterProps.Door(hinge);
                leaf.name = "Leaf";
                leaf.localPosition = new Vector3(i == 0 ? 0.8f : -0.8f, 0f, 0f);
                leaf.localScale = new Vector3(0.855f, 1.05f, 1f);
                leaf.gameObject.layer = HunterMover.Layer;
                var solid = leaf.gameObject.AddComponent<BoxCollider>();
                (solid.center, solid.size) = (new Vector3(0f, 1.45f, 0f), new Vector3(1.86f, 2.9f, 0.16f));
                door.Leaves[i] = leaf;
            }
            return door;
        }

        static HunterShutter Shutter(Transform parent, Vector3 at, float yaw)
        {
            var root = Mark(parent, "Fire shutter", at);
            root.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var shutter = root.gameObject.AddComponent<HunterShutter>();
            var (curtain, _) = HunterProps.Shutter(root);
            shutter.Curtain = curtain;
            curtain.gameObject.layer = HunterMover.Layer;
            var solid = curtain.gameObject.AddComponent<BoxCollider>();
            (solid.center, solid.size) = (new Vector3(0f, 1.4f, 0f), new Vector3(2.8f, 2.8f, 0.16f));
            shutter.Solid = solid;
            shutter.Lever = Mark(root, "Lever", new Vector3(1.38f, 1.35f, -0.22f));
            foreach (var x in new[] { -1.4f, 1.4f })
            {
                var post = Mark(root, "Post", new Vector3(x, 1.65f, 0f)).gameObject;
                post.layer = HunterMover.Layer;
                post.AddComponent<BoxCollider>().size = new Vector3(0.3f, 3.3f, 0.34f);
            }
            return shutter;
        }

        // Two leaves over the painted street door, and the light behind them.
        static Transform[] WayOut(Transform parent, Vector3 at, float yaw, out GameObject light)
        {
            var root = Mark(parent, "Way out", at);
            root.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var leaves = new Transform[2];
            for (var i = 0; i < 2; i++)
            {
                var hinge = leaves[i] = Mark(root, "Hinge", new Vector3(i == 0 ? -1.25f : 1.25f, 0f, 0.06f));
                var shaper = new NatureKit.Shaper();
                var side = i == 0 ? 1f : -1f;
                Color wood = new(0.16f, 0.07f, 0.03f), glass = new(0.02f, 0.06f, 0.09f), brass = new(0.55f, 0.36f, 0.10f);
                foreach (var (x, y, wide, high, color, deep) in new[] { (0.62f, 1.55f, 1.22f, 3.06f, glass, 0.03f), (0.05f, 1.55f, 0.10f, 3.1f, wood, 0.08f), (1.19f, 1.55f, 0.10f, 3.1f, wood, 0.08f), (0.62f, 0.25f, 1.2f, 0.5f, wood, 0.08f), (0.62f, 3.02f, 1.2f, 0.14f, wood, 0.08f), (0.62f, 1.6f, 1.2f, 0.12f, wood, 0.08f), (1.06f, 1.25f, 0.06f, 0.5f, brass, 0.14f) })
                    HunterProps.Box(shaper, new Vector3(x * side, y, 0f), new Vector3(wide, high, deep), color);
                HunterProps.Put("Leaf", hinge, HunterBodies.Save(shaper.Mesh(), $"{HunterBodies.Folder}/Way out {i}.asset"), Vector3.zero, HunterBodies.Metal());
            }
            var glow = new NatureKit.Shaper();
            HunterProps.Box(glow, new Vector3(0f, 1.55f, 0.015f), new Vector3(2.5f, 3.1f, 0.01f), new Color(1f, 0.86f, 0.55f));
            light = HunterProps.Put("Street light", root, HunterProps.Keep("Street light", glow), Vector3.zero, HunterBodies.Paint("Street", "Universal Render Pipeline/Unlit"));
            light.GetComponent<MeshRenderer>().sharedMaterial.color = new Color(1f, 0.86f, 0.55f);
            return leaves;
        }

        static Transform Projector(Transform parent, Vector3 at, out GameObject beam)
        {
            var root = Mark(parent, "Projector", at);
            var shaper = new NatureKit.Shaper();
            Color iron = new(0.09f, 0.10f, 0.11f), brass = new(0.60f, 0.40f, 0.12f), green = new(0.06f, 0.16f, 0.14f);
            HunterProps.Box(shaper, new Vector3(0f, 0.45f, 0f), new Vector3(0.16f, 0.9f, 0.16f), iron);
            HunterProps.Box(shaper, new Vector3(0f, 0.04f, 0f), new Vector3(0.9f, 0.08f, 0.9f), iron);
            HunterProps.Box(shaper, new Vector3(0f, 1.12f, 0f), new Vector3(0.36f, 0.46f, 0.80f), green);
            HunterProps.Round(shaper, new Vector3(0f, 1.18f, 0.40f), Vector3.forward, new[] { (0.09f, 0f), (0.09f, 0.18f), (0.12f, 0.19f), (0.12f, 0.26f), (0f, 0.25f) }, 12, brass);
            foreach (var (y, z) in new[] { (1.62f, 0.26f), (1.58f, -0.34f) })
                HunterProps.Round(shaper, new Vector3(-0.05f, y, z), Vector3.right, new[] { (0f, 0f), (0.30f, 0f), (0.30f, 0.02f), (0.07f, 0.02f), (0.07f, 0.08f), (0.30f, 0.08f), (0.30f, 0.10f), (0f, 0.10f) }, 16, brass);
            HunterProps.Put("Machine", root, HunterBodies.Save(shaper.Mesh(), HunterBodies.Folder + "/Projector.asset"), Vector3.zero, HunterBodies.Metal());
            root.gameObject.layer = HunterMover.Layer;
            var solid = root.gameObject.AddComponent<BoxCollider>();
            (solid.center, solid.size) = (new Vector3(0f, 0.7f, 0f), new Vector3(0.6f, 1.4f, 0.9f));
            // Light through the dust, to the screen's four corners.
            var ray = new NatureKit.Shaper();
            var lens = new Vector3(0f, 1.18f, 0.68f);
            var far = new[] { new Vector3(-7f, 1.9f, 38.9f) - at, new Vector3(7f, 1.9f, 38.9f) - at, new Vector3(7f, 8.9f, 38.9f) - at, new Vector3(-7f, 8.9f, 38.9f) - at };
            for (var i = 0; i < 4; i++)
            {
                var first = ray.Points.Count;
                ray.Add(lens, Vector3.up, new Color(1f, 1f, 1f, 1f));
                ray.Add(far[i], Vector3.up, new Color(1f, 1f, 1f, 0f));
                ray.Add(far[(i + 1) % 4], Vector3.up, new Color(1f, 1f, 1f, 0f));
                ray.Triangle(first, first + 1, first + 2);
                ray.Triangle(first, first + 2, first + 1);
            }
            beam = HunterProps.Put("Beam", root, HunterProps.Keep("Beam", ray), Vector3.zero, HunterBodies.Paint("Beam", "BombayBlues/Hunter Beam"));
            return root;
        }

        static Transform Bell(Transform parent, Vector3 at, bool stand)
        {
            var root = Mark(parent, "Bell", at + (stand ? Vector3.up * 1.0f : Vector3.zero));
            var shaper = new NatureKit.Shaper();
            Color brass = new(0.62f, 0.41f, 0.11f), wood = new(0.13f, 0.055f, 0.025f);
            HunterProps.Round(shaper, Vector3.zero, Vector3.up, new[] { (0f, 0f), (0.15f, 0f), (0.15f, 0.03f), (0f, 0.03f) }, 14, wood);
            HunterProps.Round(shaper, Vector3.up * 0.04f, Vector3.up, new[] { (0f, 0f), (0.12f, 0f), (0.115f, 0.05f), (0.075f, 0.10f), (0.02f, 0.115f), (0.02f, 0.15f), (0f, 0.15f) }, 14, brass);
            if (stand)
            {
                HunterProps.Round(shaper, Vector3.down, Vector3.up, new[] { (0f, 0f), (0.24f, 0f), (0.24f, 0.06f), (0.05f, 0.10f), (0.05f, 0.92f), (0.17f, 0.96f), (0.17f, 1.0f), (0f, 1f) }, 14, brass);
                root.gameObject.layer = HunterMover.Layer;
                var solid = root.gameObject.AddComponent<BoxCollider>();
                (solid.center, solid.size) = (Vector3.down * 0.45f, new Vector3(0.22f, 1.1f, 0.22f));
            }
            HunterProps.Put("Bell", root, HunterBodies.Save(shaper.Mesh(), $"{HunterBodies.Folder}/Bell {(stand ? "stand" : "desk")}.asset"), Vector3.zero, HunterBodies.Metal());
            return root;
        }

        // ---- Loose things ----

        static HunterThing[] Things(Transform parent, string piece, Vector3[] pieces, (string, Vector3)[] toys, Vector3[] medicine, Vector3[] dynamite)
        {
            var all = new List<HunterThing>();
            void Put(string name, Sort kind, Vector3 at)
            {
                var root = Mark(parent, name, at + Vector3.up * 0.25f);
                root.gameObject.layer = HunterMover.Layer;
                var (size, mass, round) = HunterProps.Thing(name, root);
                if (round)
                    root.gameObject.AddComponent<SphereCollider>().radius = size.x / 2f;
                else
                    root.gameObject.AddComponent<BoxCollider>().size = size;
                var solid = root.gameObject.AddComponent<Rigidbody>();
                (solid.mass, solid.angularDamping, solid.collisionDetectionMode, solid.interpolation) = (mass, 0.8f, CollisionDetectionMode.ContinuousDynamic, RigidbodyInterpolation.Interpolate);
                var thing = root.gameObject.AddComponent<HunterThing>();
                (thing.Kind, thing.Solid) = (kind, solid);
                all.Add(thing);
            }
            foreach (var (name, at) in toys)
                Put(name, Sort.Toy, at);
            foreach (var at in medicine)
                Put("Medicine", Sort.Medicine, at);
            foreach (var at in dynamite)
                Put("Dynamite", Sort.Dynamite, at);
            for (var i = 0; i < 5; i++)
                Put(piece, Sort.Piece, pieces[i]);
            return all.ToArray();
        }
    }
}
