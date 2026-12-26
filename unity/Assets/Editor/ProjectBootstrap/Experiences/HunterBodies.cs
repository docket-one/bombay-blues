using System.Collections.Generic;
using System.IO;
using System.Linq;
using BombayBlues.Experiences;
using UnityEditor;
using UnityEngine;
using Random = System.Random;

namespace ProjectBootstrap
{
    // Turns what tools/art/hunter/human.py sculpted into the monkey and the monster: skin, joints, faces, fur.
    internal static class HunterBodies
    {
        internal const string Folder = "Assets/_Project/Demos/Hunter";

        // Saved over the one that is there, so that what already uses it goes on using it.
        internal static T Save<T>(T asset, string path) where T : UnityEngine.Object
        {
            var old = AssetDatabase.LoadAssetAtPath<T>(path);
            if (old == null || old == asset)
                return StereoBuilder.SaveAsset(asset, path);
            EditorUtility.CopySerialized(asset, old);
            // What is on the graphics card is still the old one.
            if (old is Mesh mesh)
            {
                mesh.MarkModified();
                mesh.UploadMeshData(false);
            }
            EditorUtility.SetDirty(old);
            UnityEngine.Object.DestroyImmediate(asset);
            return old;
        }

        internal static Material Paint(string name, string shader, string folder = Folder) => Save(new Material(Shader.Find(shader)) { name = name }, $"{folder}/{name}.mat");
        static readonly string[] s_Faces = { "Smile", "Frown", "Brows up", "Brows down", "Round", "Puff", "Worry", "Sneer", "Squeezed", "Pulled wide", "To one side", "Tongue" };

        // The monsters and what each has for a right arm, from what the Grinner's bare hands do up to the loudest.
        internal static readonly string[] Monsters = { "Grinner", "Tinker", "Crusher", "Hook", "Climber", "Whisper", "Bellows" };

        internal static HunterBody Make(string who, Transform parent, Color fur, Color tips)
        {
            StereoBuilder.EnsureFolder(Folder);
            var heavy = who == "monster";
            var root = new GameObject(heavy ? Monsters[0] : "Monkey");
            root.transform.SetParent(parent, false);
            var body = root.AddComponent<HunterBody>();
            using var file = new BinaryReader(File.OpenRead($"Assets/Editor/ProjectBootstrap/Hunter/{who}.bytes"));
            int joints = file.ReadInt32(), levels = file.ReadInt32();
            var names = new string[joints];
            var rest = new Vector3[joints];
            var bones = new Transform[joints];
            var poses = new Matrix4x4[joints];
            for (var i = 0; i < joints; i++)
            {
                names[i] = System.Text.Encoding.ASCII.GetString(file.ReadBytes(8)).TrimEnd('\0');
                file.ReadInt32();
                rest[i] = Three(file);
                bones[i] = new GameObject(names[i]).transform;
                bones[i].SetParent(root.transform, false);
                bones[i].localPosition = rest[i];
                poses[i] = Matrix4x4.Translate(-rest[i]);
            }
            Three(file);
            file.ReadSingle();
            var drawn = new SkinnedMeshRenderer[levels];
            for (var level = 0; level < levels; level++)
            {
                var mesh = Read(file, poses, names);
                mesh.name = $"{who} {level}";
                mesh = Save(mesh, $"{Folder}/{mesh.name}.asset");
                var go = new GameObject($"Skin {level}");
                go.transform.SetParent(root.transform, false);
                var skin = drawn[level] = go.AddComponent<SkinnedMeshRenderer>();
                skin.sharedMesh = mesh;
                skin.bones = bones;
                skin.rootBone = root.transform;
                skin.updateWhenOffscreen = false;
                skin.quality = level == 0 ? SkinQuality.Bone4 : SkinQuality.Bone2;
                skin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                skin.receiveShadows = false;
                skin.enabled = level == 0;
                skin.sharedMaterials = Coat(who, fur, tips, level switch { 0 => 12, 1 => 5, _ => 0 }, heavy);
            }
            var fields = new SerializedObject(body);
            Fill(fields, "m_Levels", drawn);
            Fill(fields, "m_Joints", bones);
            var (nameList, restList) = (fields.FindProperty("m_Names"), fields.FindProperty("m_Rest"));
            nameList.arraySize = restList.arraySize = joints;
            for (var i = 0; i < joints; i++)
                (nameList.GetArrayElementAtIndex(i).stringValue, restList.GetArrayElementAtIndex(i).vector3Value) = (names[i], rest[i]);
            fields.FindProperty("m_FingerCount").intValue = 2;
            fields.FindProperty("m_Size").floatValue = heavy ? 2.35f : 1f;
            fields.FindProperty("m_Heavy").boolValue = heavy;
            // The lowest of the torso, away from the arms.
            var under = float.MaxValue;
            foreach (var point in drawn[0].sharedMesh.vertices)
                if (Mathf.Abs(point.x) < (heavy ? 0.2f : 0.1f))
                    under = Mathf.Min(under, point.y);
            fields.FindProperty("m_Under").floatValue = under;
            fields.ApplyModifiedPropertiesWithoutUndo();
            return body;
        }

        // What tools and all other loose things are painted with: one for all, or the first ones lose theirs.
        internal static Material Metal()
        {
            var metal = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Tools.mat");
            if (metal == null)
                metal = Paint("Tools", "BombayBlues/Hunter Room");
            metal.SetTexture("_Strands", Strands());
            return metal;
        }

        // Hangs a monster's tool on its joints: what tools/art/hunter/tools.py made.
        internal static HunterBody Equip(HunterBody bare, string monster)
        {
            var body = Object.Instantiate(bare, bare.transform.parent);
            body.name = monster;
            var fields = new SerializedObject(body);
            using var file = new BinaryReader(File.OpenRead("Assets/Editor/ProjectBootstrap/Hunter/tools.bytes"));
            var metal = Metal();
            string Word() => System.Text.Encoding.ASCII.GetString(file.ReadBytes(8)).TrimEnd('\0');
            var count = file.ReadInt32();
            for (var part = 0; part < count; part++)
            {
                var (name, joint) = (Word(), Word());
                var both = file.ReadInt32() == 1;
                Vector3 pivot = Three(file), axle = Three(file);
                int points = file.ReadInt32(), faces = file.ReadInt32();
                var (at, normals, colors, order) = (new Vector3[points], new Vector3[points], new Color[points], new int[faces * 3]);
                for (var i = 0; i < points; i++) at[i] = Three(file);
                for (var i = 0; i < points; i++) normals[i] = Three(file);
                for (var i = 0; i < points; i++) colors[i] = new Color(file.ReadSingle(), file.ReadSingle(), file.ReadSingle());
                for (var i = 0; i < order.Length; i++) order[i] = file.ReadInt32();
                if (name != monster)
                    continue;
                for (var side = 0; side < (both ? 2 : 1); side++)
                {
                    var flip = side == 0 ? Vector3.one : new Vector3(-1f, 1f, 1f);
                    var bone = body.Joint(joint + (side == 0 ? "R" : "L"));
                    var from = axle != Vector3.zero ? pivot : bone.localPosition;
                    var turned = (int[])order.Clone();
                    if (side == 1)
                        System.Array.Reverse(turned);
                    var mesh = new Mesh { name = $"{name} {part} {side}", vertices = System.Array.ConvertAll(at, p => Vector3.Scale(p, flip) - from), normals = System.Array.ConvertAll(normals, n => Vector3.Scale(n, flip)), colors = colors };
                    mesh.triangles = turned;
                    mesh.RecalculateBounds();
                    var go = new GameObject(name);
                    go.transform.SetParent(bone, false);
                    go.transform.localPosition = from - bone.localPosition;
                    go.AddComponent<MeshFilter>().sharedMesh = Save(mesh, $"{Folder}/{mesh.name}.asset");
                    var skin = go.AddComponent<MeshRenderer>();
                    (skin.sharedMaterial, skin.shadowCastingMode, skin.receiveShadows) = (metal, UnityEngine.Rendering.ShadowCastingMode.Off, false);
                    if (axle != Vector3.zero)
                        (fields.FindProperty("m_Wheel").objectReferenceValue, fields.FindProperty("m_Axle").vector3Value) = (go.transform, axle);
                }
            }
            // What it wears, by which it is told apart from far off (tools/art/hunter/beasts.py).
            if (monster switch { "Tinker" => "Goggles", "Crusher" => "Horns", "Hook" => "Cap", "Climber" => "Helmet", "Whisper" => "Hair", "Bellows" => "Topper", _ => null } is { } worn)
                HunterProps.Make(worn, body.Joint("Head")).transform.localPosition += Vector3.down * (worn is "Cap" or "Topper" ? 0.055f : 0f);
            fields.FindProperty("m_Carries").enumValueIndex = (int)(monster switch
            {
                "Grinner" => HunterBody.Carries.Nothing,
                "Climber" => HunterBody.Carries.InFist,
                "Crusher" or "Hook" => HunterBody.Carries.ForHand,
                _ => HunterBody.Carries.OnArm,
            });
            fields.ApplyModifiedPropertiesWithoutUndo();
            return body;
        }

        static void Fill(SerializedObject fields, string name, Object[] values)
        {
            var list = fields.FindProperty(name);
            list.arraySize = values.Length;
            for (var i = 0; i < values.Length; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        static Vector3 Three(BinaryReader file) => new(file.ReadSingle(), file.ReadSingle(), file.ReadSingle());

        static Mesh Read(BinaryReader file, Matrix4x4[] poses, string[] names)
        {
            int count = file.ReadInt32(), skin = file.ReadInt32(), extra = file.ReadInt32();
            Vector3[] Threes()
            {
                var all = new Vector3[count];
                for (var i = 0; i < count; i++)
                    all[i] = Three(file);
                return all;
            }
            int[] Whole(int n)
            {
                var all = new int[n];
                for (var i = 0; i < n; i++)
                    all[i] = file.ReadInt32();
                return all;
            }
            var points = Threes();
            var normals = Threes();
            var colors = new Color[count];
            for (var i = 0; i < count; i++)
                colors[i] = new Color(file.ReadSingle(), file.ReadSingle(), file.ReadSingle(), file.ReadSingle());
            var eyes = new Vector2[count];
            for (var i = 0; i < count; i++)
                eyes[i] = new Vector2(file.ReadSingle(), file.ReadSingle());
            var which = Whole(count * 4);
            var all = new List<HunterCuts.Point>(count);
            for (var i = 0; i < count; i++)
                all.Add(new HunterCuts.Point { At = points[i], Normal = normals[i], Tint = colors[i], Eye = eyes[i], Joints = Enumerable.Range(i * 4, 4).Select(k => (which[k], file.ReadSingle())).ToArray(), Faces = new Vector3[s_Faces.Length] });
            for (var face = 0; face < s_Faces.Length; face++)
            {
                var moved = Threes();
                for (var i = 0; i < count; i++)
                    all[i].Faces[face] = moved[i];
            }
            var others = Whole(extra * 3);
            var cut = new HunterCuts(names, all, Whole(skin * 3), others);
            var made = cut.Points;
            var mesh = new Mesh { indexFormat = made.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.SetVertices(made.ConvertAll(p => p.At));
            mesh.SetNormals(made.ConvertAll(p => p.Normal));
            mesh.SetColors(made.ConvertAll(p => p.Tint));
            mesh.SetUVs(0, made.ConvertAll(p => p.Eye));
            // Where it rests, and which cell it belongs to (an end: and which one it shows when that is gone).
            mesh.SetUVs(1, made.ConvertAll(p => new Vector4(p.At.x, p.At.y, p.At.z, p.Own + 16 * p.Other)));
            mesh.boneWeights = made.ConvertAll(p =>
            {
                (int joint, float weight) J(int k) => k < p.Joints.Length ? p.Joints[k] : (0, 0f);
                return new BoneWeight { boneIndex0 = J(0).joint, boneIndex1 = J(1).joint, boneIndex2 = J(2).joint, boneIndex3 = J(3).joint, weight0 = J(0).weight, weight1 = J(1).weight, weight2 = J(2).weight, weight3 = J(3).weight };
            }).ToArray();
            mesh.bindposes = poses;
            for (var face = 0; face < s_Faces.Length; face++)
                mesh.AddBlendShapeFrame(s_Faces[face], 100f, made.Select(p => p.Faces[face]).ToArray(), null, null);
            // The furry skin comes last: the shells are drawn over the last part.
            mesh.subMeshCount = 2;
            mesh.SetTriangles(cut.Extra, 0);
            mesh.SetTriangles(cut.Skin, 1);
            mesh.RecalculateBounds();
            return mesh;
        }

        static Material[] Coat(string who, Color fur, Color tips, int shells, bool heavy)
        {
            var all = new Material[2 + shells];
            var strands = Strands();
            for (var i = 0; i < all.Length; i++)
            {
                var name = $"{who} {ColorUtility.ToHtmlStringRGB(fur)} {shells} {i}";
                var material = all[i] = Paint(name, "BombayBlues/Hunter Fur");
                material.SetColor("_Fur", fur);
                material.SetColor("_Tips", tips);
                material.SetTexture("_Strands", strands);
                material.SetFloat("_Shell", i < 2 ? 0f : (i - 1f) / shells);
                if (heavy)
                {
                    material.SetColor("_Bare", new Color(0.60f, 0.52f, 0.40f));
                    material.SetColor("_Iris", new Color(1f, 0.20f, 0.03f));
                    material.SetFloat("_Glow", 3.2f);
                    material.SetFloat("_Crack", 1f);
                    material.SetFloat("_Long", 0.060f);
                    material.SetFloat("_Fine", 4.6f);
                    material.SetColor("_Seen", new Color(1f, 0.16f, 0.04f));
                }
            }
            return all;
        }

        static Texture3D s_Strands;

        // A block of fur, 64 to a side, that repeats: how high the strand at each place grows, and soft patches.
        internal static Texture3D Strands()
        {
            if (s_Strands != null)
                return s_Strands;
            const int n = 64, cells = 16;
            var random = new Random(5);
            var at = new Vector4[cells * cells * cells];
            for (var i = 0; i < at.Length; i++)
                at[i] = new Vector4((float)random.NextDouble(), (float)random.NextDouble(), (float)random.NextDouble(), 0.45f + 0.55f * (float)random.NextDouble());
            float Soft(Vector3 p, int size, int seed)
            {
                float Value(int x, int y, int z) => Mathf.Repeat(Mathf.Sin((x % size) * 127.1f + (y % size) * 311.7f + (z % size) * 74.7f + seed) * 43758.547f, 1f);
                p *= size;
                int x = (int)p.x, y = (int)p.y, z = (int)p.z;
                float u = Mathf.SmoothStep(0, 1, p.x - x), v = Mathf.SmoothStep(0, 1, p.y - y), w = Mathf.SmoothStep(0, 1, p.z - z);
                float Row(int b, int c) => Mathf.Lerp(Value(x, b, c), Value(x + 1, b, c), u);
                return Mathf.Lerp(Mathf.Lerp(Row(y, z), Row(y + 1, z), v), Mathf.Lerp(Row(y, z + 1), Row(y + 1, z + 1), v), w);
            }
            var colors = new Color32[n * n * n];
            System.Threading.Tasks.Parallel.For(0, n, z =>
            {
                for (var y = 0; y < n; y++)
                    for (var x = 0; x < n; x++)
                    {
                        var p = new Vector3(x + 0.5f, y + 0.5f, z + 0.5f) / n;
                        var q = p * cells;
                        float best = 9f, high = 0f;
                        for (var dz = -1; dz <= 1; dz++)
                            for (var dy = -1; dy <= 1; dy++)
                                for (var dx = -1; dx <= 1; dx++)
                                {
                                    int cx = Mathf.FloorToInt(q.x) + dx, cy = Mathf.FloorToInt(q.y) + dy, cz = Mathf.FloorToInt(q.z) + dz;
                                    var c = at[(cx + cells) % cells + cells * ((cy + cells) % cells + cells * ((cz + cells) % cells))];
                                    var far = Vector3.Distance(q, new Vector3(cx + c.x, cy + c.y, cz + c.z));
                                    if (far < best)
                                        (best, high) = (far, c.w);
                                }
                        var strand = Mathf.Clamp01(1.25f - best * 1.45f) * high;
                        var soft = Soft(p, 4, 1) * 0.5f + Soft(p, 8, 2) * 0.3f + Soft(p, 16, 3) * 0.2f;
                        colors[x + n * (y + n * z)] = new Color(strand, soft, Soft(p, 16, 4), Soft(p, 5, 6) * 0.7f + Soft(p, 11, 7) * 0.3f);
                    }
            });
            var texture = new Texture3D(n, n, n, TextureFormat.RGBA32, true) { name = "Strands", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear };
            texture.SetPixels32(colors);
            texture.Apply(true, true);
            return s_Strands = Save(texture, Folder + "/Strands.asset");
        }
    }
}
