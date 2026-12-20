using BombayBlues.Experiences;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ProjectBootstrap
{
    // Home: the monsoon penthouse over Marine Drive (Bible V3 BB-01, docs/design.md 3.2a, 3.3 and 4.2),
    // furnished in every direction (founder, 8 Dec: "full 360 something ... to ensure richness"):
    //   ahead:  a low lattice coffee table with brass candles, three globe pendants over it, and beyond the
    //           rain glass the terrace's planters and the Queen's Necklace (Codex's panorama);
    //   sides:  a leather Chesterfield (left) and a lounge chair with its ottoman (right) facing you, floor
    //           lamps between, plants against the glass;
    //   behind: a slatted credenza with bottles, a brass vase and our own Bombay art framed above it,
    //           shelves of books either side, a reading corner, wall sconces;
    //   up:     a coffered timber ceiling, an amber cove where it meets the glass, recessed downlights;
    //   down:   a patterned round rug on a teak floor that reflects the city.
    // Life: rain on the glass, candles that flicker, leaves that drift. Furniture, plants and objects are
    // CC0 models from Poly Haven (Art/Props), in our materials and lit by six warm lamps. Its triangles
    // are logged against design.md 3.2a's budget. Under passthrough ("Your room") the Environment hides.
    internal static class HomeScene
    {
        // Codex's view is turned so the skyline is ahead and the Necklace curves away to the right.
        internal const string Panorama = "marine-drive-night-rain";
        internal const float PanoramaYaw = 20f;

        const float k_GlassRadius = 3.4f;
        const float k_GlassFrom = -115f;
        const float k_GlassTo = 115f;
        const float k_Ceiling = 1.65f;
        const int k_TriangleBudget = 150000;

        // A prop at a yaw and distance from the seat, turned to face the seat.
        static float Toward(float yaw) => yaw + 180f;

        internal static void Build(string folder)
        {
            WorldBuilder.BeginScene();
            var environment = DemoAssets.Environment();
            var root = environment.transform;
            var floorY = -WorldBuilder.EyeHeight;
            var pano = WorldBuilder.Pano(Panorama);
            var sky = WorldBuilder.Sky(root, folder, pano, PanoramaYaw);

            var stone = WorldBuilder.Warm(folder, "Stone Floor", new Color(0.30f, 0.25f, 0.21f), gloss: 0.28f, roughness: 4f,
                reflection: pano, reflectionYaw: PanoramaYaw);
            stone.SetTexture("_MainTex", Pattern(folder, "Stone Tiles", 512, StoneTile));
            stone.SetFloat("_Tiling", 1f / 1.2f);
            var rug = WorldBuilder.Warm(folder, "Rug", Color.white);
            rug.SetTexture("_MainTex", Pattern(folder, "Rug Pattern", 1024, RugPattern));
            rug.SetFloat("_Tiling", 1f / 3.2f);
            var timber = WorldBuilder.Warm(folder, "Timber", new Color(0.32f, 0.22f, 0.15f));
            var beams = WorldBuilder.Warm(folder, "Ceiling Beams", new Color(0.16f, 0.10f, 0.065f), gloss: 0.08f, roughness: 6f,
                reflection: pano, reflectionYaw: PanoramaYaw);
            var plaster = WorldBuilder.Warm(folder, "Plaster", new Color(0.46f, 0.36f, 0.27f));
            var panel = WorldBuilder.Warm(folder, "Wall Panels", new Color(0.20f, 0.13f, 0.085f), gloss: 0.06f, roughness: 6f,
                reflection: pano, reflectionYaw: PanoramaYaw);
            var bronze = WorldBuilder.Warm(folder, "Bronze", new Color(0.30f, 0.21f, 0.13f), gloss: 0.35f, roughness: 3f,
                reflection: pano, reflectionYaw: PanoramaYaw);
            var cove = WorldBuilder.Warm(folder, "Cove Light", Color.black, emission: new Color(1.0f, 0.62f, 0.28f));
            var glow = WorldBuilder.Warm(folder, "Downlight", Color.black, emission: new Color(1.0f, 0.82f, 0.6f));
            var shade = WorldBuilder.Warm(folder, "Lamp Shade", new Color(0.3f, 0.2f, 0.1f), emission: new Color(1.0f, 0.74f, 0.42f));
            var books = WorldBuilder.Warm(folder, "Book Spines", Color.white);
            books.SetTexture("_MainTex", Pattern(folder, "Book Colours", 64, BookColour));
            books.SetFloat("_Tiling", 1f);

            var rain = new Material(Shader.Find("BombayBlues/RainGlass")) { name = "Rain Glass" };
            var glassLength = Mathf.Deg2Rad * (k_GlassTo - k_GlassFrom) * k_GlassRadius;
            rain.SetFloat("_Width", glassLength);
            rain.SetFloat("_Height", k_Ceiling - floorY);
            StereoBuilder.SaveAsset(rain, $"{folder}/Rain Glass.mat");

            // Down: teak meets stone at the terrace threshold; the rug under the seating.
            var wood = WorldBuilder.Warm(folder, "Oiled Teak", Color.white, gloss: .17f, roughness: 4.5f,
                reflection: pano, reflectionYaw: PanoramaYaw);
            wood.SetTexture("_MainTex", Pattern(folder, "Teak Planks", 1024, Planks));
            wood.SetFloat("_Tiling", 1f / 2.56f);
            var inside = WorldBuilder.Shape("Floor", root, WorldBuilder.Ring(0, k_GlassRadius, floorY, 96), wood, folder);
            var terrace = WorldBuilder.Shape("Balcony", root, WorldBuilder.Ring(k_GlassRadius, 4.2f, floorY, 96), stone, folder);
            WorldBuilder.Shape("Brass Inlay", root, WorldBuilder.Ring(1.68f, 1.704f, floorY + .002f, 96), bronze, folder);
            var linen = WorldBuilder.Warm(folder, "Woven Linen", new Color(.83f,.71f,.55f));
            linen.SetTexture("_MainTex", Pattern(folder, "Linen Weave", 256, Fabric));
            linen.SetFloat("_Tiling", 3f);
            linen.SetFloat("_Cull", 0);
            linen.SetFloat("_VertexLit", 1);
            foreach (int yaw in new[] { -92, -46, 46, 92 })
            {
                var fabric = WorldBuilder.Shape($"Drape {yaw}", root, Curtain(k_Ceiling - floorY - .15f), linen, folder);
                fabric.transform.SetLocalPositionAndRotation(WorldBuilder.At(yaw, 3.19f, k_Ceiling - .12f), Quaternion.Euler(0, yaw, 0));
                var control = fabric.AddComponent<PenthouseSwitch>();
                control.Surface = fabric.GetComponent<Renderer>();
                control.Mode = PenthouseSwitch.Control.Curtain;
                fabric.AddComponent<BoxCollider>();
            }
            WorldBuilder.Shape("Rug", root, WorldBuilder.Ring(0f, 1.6f, floorY + 0.006f, 64), rug, folder);

            // Up: timber, coffered by beams (radial and a ring), a cove where it meets the glass, and
            // square downlights between the beams.
            WorldBuilder.Shape("Ceiling", root, WorldBuilder.Ring(0f, 4.2f, k_Ceiling, 48, faceUp: false), timber, folder);
            var coffers = new List<(Vector3, Vector3, float)>();
            for (var yaw = 0f; yaw < 360f; yaw += 30f)
                coffers.Add((WorldBuilder.At(yaw, 2.0f, k_Ceiling - 0.09f), new Vector3(0.12f, 0.18f, 2.8f), yaw));
            const float ringStep = 7.5f;
            foreach (var radius in new[] { 1.1f, 2.3f })
                for (var yaw = 0f; yaw < 360f; yaw += ringStep)
                {
                    var chord = 2f * radius * Mathf.Sin(ringStep / 2f * Mathf.Deg2Rad) + 0.02f;
                    coffers.Add((WorldBuilder.At(yaw + ringStep / 2f, radius, k_Ceiling - 0.09f), new Vector3(chord, 0.18f, 0.12f), yaw + ringStep / 2f));
                }
            WorldBuilder.Shape("Ceiling Beams", root, WorldBuilder.Boxes(coffers), beams, folder);
            var downlights = new List<(Vector3, Vector3, float)>();
            for (var yaw = 15f; yaw < 360f; yaw += 30f)
            {
                downlights.Add((WorldBuilder.At(yaw, 1.7f, k_Ceiling - 0.004f), new Vector3(0.11f, 0.006f, 0.11f), yaw));
                downlights.Add((WorldBuilder.At(yaw, 2.85f, k_Ceiling - 0.004f), new Vector3(0.11f, 0.006f, 0.11f), yaw));
            }
            WorldBuilder.Shape("Downlights", root, WorldBuilder.Boxes(downlights), glow, folder);
            WorldBuilder.Shape("Cove", root, WorldBuilder.Band(k_GlassRadius - 0.25f, k_Ceiling - 0.08f, k_Ceiling, k_GlassFrom, k_GlassTo, 48),
                cove, folder);

            // Behind: the wall where the glass stops, panelled in dark timber, with sconces.
            WorldBuilder.Shape("Back Wall", root, WorldBuilder.Band(k_GlassRadius, floorY, k_Ceiling, k_GlassTo, 360f + k_GlassFrom, 24),
                plaster, folder);
            var panels = new List<(Vector3, Vector3, float)>();
            for (var yaw = k_GlassTo + 6f; yaw <= 360f + k_GlassFrom - 6f; yaw += 8f)
                panels.Add((WorldBuilder.At(yaw, k_GlassRadius - 0.03f, floorY + 1.2f), new Vector3(0.42f, 2.3f, 0.04f), yaw));
            WorldBuilder.Shape("Wall Panels", root, WorldBuilder.Boxes(panels), panel, folder);
            var sconces = new List<(Vector3, Vector3, float)>();
            foreach (var yaw in new[] { 150f, 210f, 128f, 232f })
                sconces.Add((WorldBuilder.At(yaw, k_GlassRadius - 0.09f, floorY + 2.05f), new Vector3(0.09f, 0.32f, 0.07f), yaw));
            WorldBuilder.Shape("Sconces", root, WorldBuilder.Boxes(sconces), shade, folder);

            // Ahead and to the sides: mullions every 23 degrees, a sill and a transom, the terrace rail.
            var bars = new List<(Vector3, Vector3, float)>();
            for (var yaw = k_GlassFrom; yaw <= k_GlassTo + 0.1f; yaw += 23f)
                bars.Add((WorldBuilder.At(yaw, k_GlassRadius + 0.02f, (floorY + k_Ceiling) / 2f), new Vector3(0.07f, k_Ceiling - floorY, 0.1f), yaw));
            const float segment = 5f;
            for (var yaw = k_GlassFrom; yaw < k_GlassTo; yaw += segment)
            {
                var mid = yaw + segment / 2f;
                var chord = 2f * k_GlassRadius * Mathf.Sin(segment / 2f * Mathf.Deg2Rad) + 0.01f;
                bars.Add((WorldBuilder.At(mid, k_GlassRadius, floorY + 0.06f), new Vector3(chord, 0.12f, 0.16f), mid));
                bars.Add((WorldBuilder.At(mid, k_GlassRadius, k_Ceiling - 0.55f), new Vector3(chord, 0.04f, 0.06f), mid));
                bars.Add((WorldBuilder.At(mid, k_GlassRadius + 0.7f, floorY + 1.0f), new Vector3(chord * 1.2f, 0.035f, 0.05f), mid));
            }
            for (var yaw = k_GlassFrom; yaw <= k_GlassTo + 0.1f; yaw += 11.5f)
                bars.Add((WorldBuilder.At(yaw, k_GlassRadius + 0.7f, floorY + 0.5f), new Vector3(0.03f, 1.0f, 0.03f), yaw));
            WorldBuilder.Shape("Mullions And Rail", root, WorldBuilder.Boxes(bars), bronze, folder);
            var rainGlass = WorldBuilder.Shape("Rain Glass", root,
                WorldBuilder.Band(k_GlassRadius - 0.01f, floorY, k_Ceiling, k_GlassFrom, k_GlassTo, 64), rain, folder);

            // Floor lamps either side of the table.
            var lampControls = new List<PenthouseSwitch>();
            var woven = WorldBuilder.Warm(folder, "Fluted Silk", new Color(.7f,.52f,.33f), emission: new Color(.88f,.55f,.24f));
            woven.SetTexture("_MainTex", linen.mainTexture);
            woven.SetFloat("_Tiling", 3);
            woven.SetFloat("_Cull", 0);
            foreach (var (name, yaw) in new[] { ("Lamp Left", -48f), ("Lamp Right", 48f) })
            {
                var lamp = new GameObject(name).transform;
                lamp.SetParent(root, false);
                lamp.localPosition = WorldBuilder.At(yaw, 2.5f, floorY);
                var pole = WorldBuilder.Shape($"{name} Pole", lamp, WorldBuilder.Cylinder(0.018f, 1.45f, 12), bronze, folder);
                pole.transform.localPosition = new Vector3(0f, 0.725f, 0f);
                var foot = WorldBuilder.Shape($"{name} Foot", lamp, WorldBuilder.Cylinder(0.16f, 0.03f), bronze, folder);
                foot.transform.localPosition = new Vector3(0f, 0.015f, 0f);
                var top = WorldBuilder.Shape($"{name} Shade", lamp, PleatedShade(), woven, folder);
                top.AddComponent<BoxCollider>();
                var control = top.AddComponent<PenthouseSwitch>();
                control.Surface = top.GetComponent<Renderer>();
                control.LampIndex = lampControls.Count;
                lampControls.Add(control);
                foreach (var rim in new[] { -1, 1 })
                {
                    var band = WorldBuilder.Shape($"{name} Trim {rim}", lamp, WorldBuilder.Cylinder(.212f - .024f * rim, .01f, 56), bronze, folder);
                    band.transform.localPosition = Vector3.up * (1.5f + .15f * rim);
                }
                top.transform.localPosition = new Vector3(0f, 1.5f, 0f);
            }

            var outlook = Furnish(root, folder, floorY, books);
            if (outlook != null)
            {
                outlook.Mode = PenthouseSwitch.Control.Outlook;
                outlook.Sky = sky.GetComponent<Renderer>();
                outlook.Rain = rainGlass;
                outlook.Sunset = WorldBuilder.Pano("marine-drive-dusk-rooftop");
                outlook.Reflectors = new[] { inside.GetComponent<Renderer>(), terrace.GetComponent<Renderer>() };
            }

            var lights = WorldBuilder.Lamps(root,
                ("Left Lamp", WorldBuilder.At(-48f, 2.5f, floorY + 1.5f), new Color(1.5f, 0.95f, 0.5f), 3.2f, 0.03f),
                ("Right Lamp", WorldBuilder.At(48f, 2.5f, floorY + 1.5f), new Color(1.5f, 0.95f, 0.5f), 3.2f, 0.03f),
                ("Side Pendant", WorldBuilder.At(-57f, 2.05f, 0.2f), new Color(1.0f, 0.68f, 0.38f), 2.4f, 0f),
                ("Candles", WorldBuilder.At(175f, 2.8f, floorY + 1.0f), new Color(0.9f, 0.5f, 0.2f), 1.6f, 0.12f),
                ("Dining", WorldBuilder.At(180f, 2.21f, floorY + 1.94f), new Color(1.2f, 0.72f, 0.38f), 3.2f, 0f),
                ("Cove", new Vector3(0f, k_Ceiling - 0.1f, 0f), new Color(0.55f, 0.36f, 0.2f), 5f, 0f));

            foreach (var control in lampControls) control.Lamps = lights;
            WorldBuilder.Ambience(root, 0.75f, 0.55f);

            FinishInterior(root, folder);
            var triangles = WorldBuilder.PropTriangles;
            Debug.Log($"[World] Home: props {triangles:N0} triangles (budget {k_TriangleBudget:N0} for the whole room)");
            if (triangles > k_TriangleBudget)
                Debug.LogWarning($"[World] Home is over design.md 3.2a's triangle budget: {triangles:N0}");
        }

        // Bake soft contact shadows and recessed ceiling light into separate channels.
        // A single shared lookup per receiver avoids extra lights or per-eye shadow passes.
        internal static void FinishInterior(Transform root, string folder)
        {
            var sofa = root.Find("sofa_02");
            if (sofa)
            {
                sofa.localPosition = WorldBuilder.At(-89f, 2.23f, -WorldBuilder.EyeHeight);
                sofa.localRotation = Quaternion.Euler(0, Toward(-89f), 0);
            }
            var art = root.Find("hanging_picture_frame_01");
            if (art)
            {
                art.localRotation = Quaternion.Euler(0,0,-90);
                var picture = art.GetComponentInChildren<MeshRenderer>();
                if (picture)
                    art.localPosition += new Vector3(0,.48f,-3.22f) - root.InverseTransformPoint(picture.bounds.center);
            }
            // Support every row even where the imported shelf has open bays.
            var boards = new List<(Vector3, Vector3, float)>();
            foreach (string name in new[] { "Books 137", "Books 223" })
            {
                var row = root.Find(name);
                if (!row) continue;
                var books = row.GetComponent<MeshFilter>().sharedMesh;
                var bounds = books.bounds;
                var levels = new List<float>();
                foreach (var vertex in books.vertices)
                    if (!levels.Exists(y => Mathf.Abs(y - vertex.y) < .01f)) levels.Add(vertex.y);
                levels.Sort();
                float last = -10;
                foreach (float y in levels)
                {
                    if (y < last + .29f) continue;
                    last = y;
                    var c = bounds.center;
                    c.y = y - .014f;
                    boards.Add((row.localPosition + row.localRotation*c,
                        new Vector3(bounds.size.x+.055f,.028f,bounds.size.z+.075f), row.localEulerAngles.y));
                }
            }
            if (boards.Count > 0 && !root.Find("Library boards"))
                WorldBuilder.Shape("Library boards",root,WorldBuilder.Boxes(boards),
                    AssetDatabase.LoadAssetAtPath<Material>(folder+"/Oiled Teak.mat"),folder);
            const int size = 512;
            const float span = 8.6f;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = ((x + .5f) / size - .5f) * span;
                float v = ((y + .5f) / size - .5f) * span;
                float radius = Mathf.Sqrt(u*u + v*v);
                float angle = Mathf.Atan2(u,v) * Mathf.Rad2Deg;
                float arc = Mathf.DeltaAngle(0, Mathf.Repeat(angle,30) - 15) * Mathf.Deg2Rad * radius;
                float ring = Mathf.Min(Mathf.Abs(radius-1.7f), Mathf.Abs(radius-2.85f));
                float d2 = ring*ring + arc*arc;
                float halo = .48f * Mathf.Exp(-d2*24) + .4f * Mathf.Exp(-d2*135);
                halo += .64f * Mathf.Exp(-Mathf.Abs(radius-3.15f)*5) * Mathf.Clamp01((116-Mathf.Abs(angle))*.25f);
                float wall = Mathf.Min(Mathf.Abs(Mathf.Abs(angle)-128),Mathf.Abs(Mathf.Abs(angle)-150));
                float sconce = .80f*Mathf.Exp(-wall*wall*.027f);
                float edge = Mathf.Exp(-Mathf.Abs(radius-k_GlassRadius)*7);
                pixels[y*size+x] = new Color(1-.55f*edge, Mathf.Clamp01(halo), sconce, 1);
            }
            foreach (Transform item in root)
            {
                // Ground the furnishings in the scene's own coordinates. Ignore architecture
                // and tabletop pieces. The two lamp feet have separate, narrow footprints.
                bool lamp = item.name == "Lamp Left" || item.name == "Lamp Right";
                if (!lamp && (!item.name.Contains("_") || item.localPosition.y > -WorldBuilder.EyeHeight+.05f)) continue;
                Bounds bounds = new Bounds(item.localPosition, Vector3.zero);
                bool found = false;
                foreach (var mesh in item.GetComponentsInChildren<MeshFilter>())
                {
                    if (!mesh.sharedMesh || (lamp && !mesh.name.EndsWith("Foot"))) continue;
                    var box = mesh.sharedMesh.bounds;
                    for (int j = 0; j < 8; j++)
                    {
                        Vector3 point = box.center + Vector3.Scale(box.extents,
                            new Vector3((j&1)==0?-1:1, (j&2)==0?-1:1, (j&4)==0?-1:1));
                        point = item.InverseTransformPoint(mesh.transform.TransformPoint(point));
                        if (!found) bounds = new Bounds(point, Vector3.zero);
                        else bounds.Encapsulate(point);
                        found = true;
                    }
                }
                if (!found) continue;
                var center = root.InverseTransformPoint(item.TransformPoint(bounds.center));
                var ext = Vector3.Scale(bounds.extents, item.localScale);
                float reach = ext.magnitude + .45f;
                int X(float value) => Mathf.Clamp(Mathf.RoundToInt((value/span+.5f)*size),0,size);
                var inverse = Quaternion.Inverse(item.localRotation);
                for (int y = X(center.z-reach); y < X(center.z+reach); y++)
                for (int x = X(center.x-reach); x < X(center.x+reach); x++)
                {
                    var local = inverse * new Vector3(((x+.5f)/size-.5f)*span-center.x,0,((y+.5f)/size-.5f)*span-center.z);
                    float dx = Mathf.Max(0,Mathf.Abs(local.x)-ext.x*.58f);
                    float dz = Mathf.Max(0,Mathf.Abs(local.z)-ext.z*.58f);
                    float blur = .065f + .48f * Mathf.Min(ext.x,ext.z);
                    float shade = .74f * Mathf.Exp(-(dx*dx+dz*dz)/(blur*blur));
                    int i = y*size+x;
                    pixels[i].r = (byte)(pixels[i].r * (1-shade));
                }
            }
            string path = folder + "/Interior Light.png";
            var bake = new Texture2D(size,size,TextureFormat.RGBA32,false,true);
            bake.SetPixels32(pixels);
            bake.Apply();
            File.WriteAllBytes(path,bake.EncodeToPNG());
            Object.DestroyImmediate(bake);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.sRGBTexture = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = true;
            importer.SaveAndReimport();
            var light = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>())
            foreach (var material in renderer.sharedMaterials)
            {
                if (!material || material.shader.name != "BombayBlues/Warm") continue;
                int kind = material.name switch {
                    "Oiled Teak" or "Stone Floor" or "Rug" => 1,
                    "Timber" or "Ceiling Beams" => 2,
                    "Fluted Silk" => 3,
                    "Woven Linen" => 4,
                    "Wall Panels" or "Plaster" => 5,
                    "sofa_02 sofa_02" => 6,
                    _ => 0
                };
                if (material.name.StartsWith("hanging_picture_frame_01 "))
                {
                    // The imported frame and pane share a renderer. Put the print on the
                    // visible pane as well, so opaque glass cannot conceal the artwork.
                    if (material.name.EndsWith("_glass") || material.name.EndsWith("_artwork"))
                    {
                        var print = WorldBuilder.Tile("escape-monsoon");
                        if (print) material.SetTexture("_MainTex",print.texture);
                        material.SetColor("_Ambient",new Color(.74f,.74f,.75f));
                        EditorUtility.SetDirty(material);
                    }
                }
                if (kind == 0) continue;
                material.EnableKeyword("BB_INTERIOR");
                material.SetTexture("_InteriorLight", light);
                material.SetFloat("_InteriorKind",kind);
                EditorUtility.SetDirty(material);
            }
            AssetDatabase.SaveAssets();
        }

        static PenthouseSwitch Furnish(Transform root, string folder, float floorY, Material books)
        {
            var leather = WorldBuilder.Finish.Matte;
            var brass = new WorldBuilder.Finish { Gloss = 0.4f, Roughness = 3f, Tint = Color.white, Glowing = new[] { "flame" },
                Emission = new Color(1.6f, 0.9f, 0.4f) };
            var leaves = new WorldBuilder.Finish { Roughness = 6f, Tint = Color.white, Sway = 0.012f };
            var pendant = new WorldBuilder.Finish { Gloss = 0.3f, Roughness = 3f, Tint = Color.white, Glowing = new[] { "globe", "glass" },
                Emission = new Color(0.75f, 0.55f, 0.34f) };

            // Ahead: the lattice coffee table with a vase and a small plant on it. Nothing hangs ahead, where
            // the launcher opens.
            WorldBuilder.Prop("modern_coffee_table_02", root, folder, WorldBuilder.At(0f, 1.35f, floorY), Toward(0f), out var table);
            var top = floorY + table.max.y;
            var vase = WorldBuilder.Prop("ceramic_vase_01", root, folder, WorldBuilder.At(-9f, 1.4f, top), 0f, out var vessel, .8f, maxTriangles: 3000);
            PenthouseSwitch outlook = null;
            if (vase != null)
            {
                vase.name = "Harbour Vase";
                outlook = vase.AddComponent<PenthouseSwitch>();
                outlook.Surface = vase.GetComponentInChildren<MeshRenderer>();
                var hit = vase.AddComponent<BoxCollider>();
                hit.center = vessel.center / vase.transform.localScale.x;
                hit.size = vessel.size / vase.transform.localScale.x + Vector3.one * .045f;
            }
            WorldBuilder.Prop("potted_plant_04", root, folder, WorldBuilder.At(10f, 1.3f, top), 30f, 0.9f, maxTriangles: 3000);
            // Globe pendants over the left side table, the reading corner and the credenza's end, hung from
            // the ceiling (the model's origin is at its foot, so it's lifted by its height).
            foreach (var (yaw, radius) in new[] { (-57f, 2.05f), (110f, 2.5f), (180f, 2.21f) })
            {
                var lamp = WorldBuilder.Prop("modern_ceiling_lamp_01", root, folder, WorldBuilder.At(yaw, radius, k_Ceiling), 0f,
                    out var hang, 0.8f, pendant, 3000);
                if (lamp != null)
                    lamp.transform.localPosition += Vector3.down * (hang.max.y - 0.35f);
            }

            // Left: the Chesterfield, a side table with a plant, a big plant at the glass.
            // Face the seat cushions towards the centre.
            WorldBuilder.Prop("sofa_02", root, folder, WorldBuilder.At(-80f, 2.1f, floorY), Toward(-80f), 1f, leather);
            WorldBuilder.Prop("coffee_table_round_01", root, folder, WorldBuilder.At(-57f, 2.05f, floorY), 0f, out var side, 0.7f);
            WorldBuilder.Prop("potted_plant_04", root, folder, WorldBuilder.At(-57f, 2.05f, floorY + side.max.y), 20f, 1f, maxTriangles: 3000);
            WorldBuilder.Prop("potted_plant_02", root, folder, WorldBuilder.At(-101f, 2.95f, floorY), 40f, 1.3f, leaves, 5000);
            // Right: the lounge chair and its ottoman, a plant at the glass.
            WorldBuilder.Prop("mid_century_lounge_chair", root, folder, WorldBuilder.At(78f, 2.05f, floorY), Toward(78f), 1f, leather);
            WorldBuilder.Prop("Ottoman_01", root, folder, WorldBuilder.At(60f, 1.5f, floorY), Toward(60f) + 15f, 0.85f, leather);
            WorldBuilder.Prop("potted_plant_02", root, folder, WorldBuilder.At(100f, 2.95f, floorY), -70f, 1.15f, leaves, 5000);

            // Beyond the glass, on the terrace: planters either side of the view.
            foreach (var yaw in new[] { -34f, 34f, -86f, 86f })
                WorldBuilder.Prop("potted_plant_02", root, folder, WorldBuilder.At(yaw, 3.85f, floorY), yaw * 2f, 1.5f, leaves, 5000);

            // A compact two-place setting between the rug and credenza, modelled at 1:1 in Blender.
            WorldBuilder.Prop("sea_salt", root, folder, new Vector3(0, floorY, -2.21f), 0,
                1, new WorldBuilder.Finish { Gloss = .16f, Roughness = 4f }, 23000);

            // Behind: the credenza with the candelabra, bottles and a brass vase, our art framed above it,
            // shelves of books either side, a reading corner and a plant.
            WorldBuilder.Prop("modern_wooden_cabinet", root, folder, WorldBuilder.At(180f, 3.05f, floorY), Toward(180f), out var credenza);
            var shelfTop = floorY + credenza.max.y;
            WorldBuilder.Prop("brass_candleholders", root, folder, WorldBuilder.At(175f, 3.08f, shelfTop), Toward(175f), 0.75f, brass, 6000);
            WorldBuilder.Prop("wine_bottles_01", root, folder, WorldBuilder.At(190f, 3.08f, shelfTop), Toward(190f), 0.85f,
                new WorldBuilder.Finish { Gloss = 0.5f, Roughness = 2f, Tint = Color.white }, 6000);
            WorldBuilder.Prop("brass_vase_01", root, folder, WorldBuilder.At(163f, 3.08f, shelfTop), 0f, 0.9f, brass, 3000);
            WorldBuilder.Prop("ceramic_vase_03", root, folder, WorldBuilder.At(197f, 3.08f, shelfTop), 0f, 0.7f, maxTriangles: 3000);
            var art = WorldBuilder.Tile("escape-monsoon");
            // FinishInterior aligns the printed face above the dining suite.
            WorldBuilder.Prop("hanging_picture_frame_01", root, folder, WorldBuilder.At(180f, k_GlassRadius - 0.07f, shelfTop + 0.35f), 180f, 1.4f,
                new WorldBuilder.Finish { Roughness = 6f, Tint = Color.white, Hide = new[] { "glass" },
                    Replace = ("artwork", art != null ? art.texture : null) });
            foreach (var yaw in new[] { 137f, 223f })
            {
                var shelf = WorldBuilder.Prop("steel_frame_shelves_03", root, folder, WorldBuilder.At(yaw, 3.1f, floorY), Toward(yaw),
                    out var shelfBounds, 0.85f);
                if (shelf != null)
                    Books(root, shelf.transform, shelfBounds, folder, books, yaw);
            }
            WorldBuilder.Prop("modern_arm_chair_01", root, folder, WorldBuilder.At(119f, 2.45f, floorY), Toward(119f) - 15f, 1f, leather);
            WorldBuilder.Prop("side_table_tall_01", root, folder, WorldBuilder.At(108f, 2.6f, floorY), 0f, out var tall);
            WorldBuilder.Prop("ceramic_vase_01", root, folder, WorldBuilder.At(108f, 2.6f, floorY + tall.max.y), 0f, 0.45f, maxTriangles: 3000);
            WorldBuilder.Prop("potted_plant_02", root, folder, WorldBuilder.At(238f, 2.9f, floorY), 60f, 1.25f, leaves, 5000);
            return outlook;
        }

        // Rows of books standing on a shelf's three boards (steel_frame_shelves_03: above the drawers,
        // and two higher), boxes of varied height and thickness merged into one mesh, in the shelf's frame.
        static void Books(Transform root, Transform shelf, Bounds bounds, string folder, Material material, float seed)
        {
            var random = new System.Random((int)seed);
            var boxes = new List<(Vector3, Vector3, float)>();
            var alongX = bounds.size.x >= bounds.size.z;
            var width = (alongX ? bounds.size.x : bounds.size.z) * 0.86f;
            var depth = (alongX ? bounds.size.z : bounds.size.x) * 0.6f;
            foreach (var level in new[] { 0.31f, 0.535f, 0.755f })
            {
                var along = -width / 2f;
                while (along < width / 2f - 0.04f)
                {
                    if (random.NextDouble() < 0.1)
                    {
                        along += 0.1f + (float)random.NextDouble() * 0.12f;
                        continue;
                    }
                    var thickness = 0.022f + (float)random.NextDouble() * 0.03f;
                    var height = 0.18f + (float)random.NextDouble() * 0.08f;
                    var bookDepth = depth * (0.75f + 0.25f * (float)random.NextDouble());
                    var y = bounds.min.y + bounds.size.y * level + 0.015f + height / 2f;
                    var centre = alongX
                        ? new Vector3(bounds.center.x + along + thickness / 2f, y, bounds.center.z)
                        : new Vector3(bounds.center.x, y, bounds.center.z + along + thickness / 2f);
                    var size = alongX ? new Vector3(thickness, height, bookDepth) : new Vector3(bookDepth, height, thickness);
                    boxes.Add((centre, size, 0f));
                    along += thickness + 0.002f;
                }
            }
            var row = WorldBuilder.Shape($"Books {seed:F0}", root, WorldBuilder.Boxes(boxes), material, folder);
            row.transform.SetLocalPositionAndRotation(shelf.localPosition, shelf.localRotation);
        }

        // A texture drawn by a function of uv, saved as a PNG beside the scene and imported repeating.
        static Texture2D Pattern(string folder, string name, int size, System.Func<float, float, Color> colour)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGB24, false);
            var pixels = new Color[size * size];
            for (var y = 0; y < size; y++)
                for (var x = 0; x < size; x++)
                    pixels[y * size + x] = colour((x + 0.5f) / size, (y + 0.5f) / size);
            texture.SetPixels(pixels);
            var path = $"{folder}/{name}.png";
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
            if (AssetImporter.GetAtPath(path) is TextureImporter importer)
            {
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.mipmapEnabled = true;
                importer.filterMode = size <= 64 ? FilterMode.Point : FilterMode.Trilinear;
                importer.anisoLevel = 4;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Color Planks(float u, float v)
        {
            float plank = Mathf.Floor(u * 16);
            float x = Mathf.Repeat(u * 16, 1);
            float y = Mathf.Repeat(v * 2 + plank * .38197f, 1);
            float warp = Mathf.PerlinNoise(u * 28, v * 9) * .64f;
            float grain = Mathf.PerlinNoise(u * 270 + warp * 3, v * 8);
            float colour = .65f + .32f * Mathf.PerlinNoise(plank * 7, Mathf.Floor(v * 2 + plank * .38197f)) + grain * .32f;
            float bevel = Mathf.Clamp01(Mathf.Min(Mathf.Min(x, 1-x) * 62, Mathf.Min(y, 1-y) * 430));
            return new Color(.49f, .286f, .155f) * colour * (.48f + .52f * bevel);
        }

        static Color Fabric(float u, float v)
        {
            float warp = Mathf.Sin(2 * Mathf.PI * 64 * u), weft = Mathf.Sin(2 * Mathf.PI * 48 * v);
            return Color.white * (.8f + .11f * warp * weft + .08f * Mathf.PerlinNoise(u * 19, v * 200));
        }

        static Mesh Curtain(float drop) => Textile(84, 16, (u, v) =>
        {
            float phase = u * 14 * Mathf.PI + .23f * Mathf.Sin(5 * v + 11 * u);
            float x = (u - .5f) * (.42f + .12f * v * v);
            return new Vector3(x, -drop * v + .012f * v * Mathf.Sin(phase), .044f * Mathf.Cos(phase) + .02f * v * Mathf.Sin(8 * u));
        });

        static Mesh PleatedShade() => Textile(160, 4, (u,v) =>
        {
            float radius = .188f + .048f * v + .007f * Mathf.Cos(80 * Mathf.PI * u);
            return WorldBuilder.At(-u * 360, radius, .15f - .3f * v);
        });

        static Mesh Textile(int width, int height, System.Func<float, float, Vector3> point)
        {
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var indices = new List<int>();
            for (int j = 0; j <= height; j++)
                for (int i = 0; i <= width; i++)
                {
                    int a = vertices.Count, b = a + width + 1;
                    vertices.Add(point((float)i / width, (float)j / height));
                    uvs.Add(new Vector2((float)i / width, (float)j / height));
                    if (j < height && i < width)
                        indices.AddRange(new[] { a, a+1, b, b, a+1, b+1 });
                }
            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            return mesh;
        }

        // Large honed stone tiles with fine grout and faint veins (one tile per repeat).
        static Color StoneTile(float u, float v)
        {
            var grout = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v)) < 0.004f;
            var vein = Mathf.PerlinNoise(u * 3f + 11f, v * 9f) * 0.6f + Mathf.PerlinNoise(u * 14f, v * 5f + 3f) * 0.4f;
            var veinLine = Mathf.Clamp01(1f - Mathf.Abs(vein - 0.5f) * 18f) * 0.25f;
            var cloud = 0.92f + Mathf.PerlinNoise(u * 4f + 5f, v * 4f) * 0.16f;
            var c = new Color(0.82f, 0.76f, 0.69f) * cloud + new Color(0.18f, 0.16f, 0.14f) * veinLine;
            return grout ? new Color(0.42f, 0.36f, 0.31f) : c;
        }

        // A round rug in indigo and madder red: a medallion, a patterned field and a deep border with a
        // diamond band, centred on the texture's corner so it sits round the seat (repeat wrap).
        static Color RugPattern(float u, float v)
        {
            var x = u < 0.5f ? u : u - 1f;
            var y = v < 0.5f ? v : v - 1f;
            var r = Mathf.Sqrt(x * x + y * y) * 2f;
            var angle = Mathf.Atan2(y, x);
            var indigo = new Color(0.10f, 0.12f, 0.26f);
            var madder = new Color(0.40f, 0.12f, 0.09f);
            var saffron = new Color(0.66f, 0.45f, 0.19f);
            var ivory = new Color(0.80f, 0.72f, 0.58f);
            var wear = 0.9f + Mathf.PerlinNoise(u * 40f, v * 40f) * 0.15f;
            Color c;
            if (r < 0.16f)
                c = Mathf.Cos(angle * 8f) * 0.5f + 0.5f > r / 0.16f ? saffron : madder;
            else if (r < 0.19f)
                c = ivory;
            else if (r < 0.74f)
            {
                var petals = Mathf.Abs(Mathf.Sin(angle * 12f + r * 9f));
                var ring = Mathf.Abs(Mathf.Sin(r * 22f));
                c = petals * ring > 0.62f ? saffron * 0.8f : madder;
            }
            else if (r < 0.77f || (r > 0.93f && r < 0.96f))
                c = ivory;
            else if (r < 0.93f)
            {
                var t = (r - 0.77f) / 0.16f;
                var diamond = Mathf.Abs(Mathf.Repeat(angle * 36f / Mathf.PI, 2f) - 1f) + Mathf.Abs(t - 0.5f) * 2f;
                c = diamond < 0.7f ? (diamond < 0.35f ? saffron : ivory * 0.9f) : indigo;
            }
            else
                c = indigo;
            return c * wear;
        }

        // Book spines: a column of colours, read along a box's world position (planar UV).
        static Color BookColour(float u, float v)
        {
            var palette = new[]
            {
                new Color(0.42f, 0.12f, 0.10f), new Color(0.12f, 0.20f, 0.30f), new Color(0.55f, 0.42f, 0.24f),
                new Color(0.18f, 0.26f, 0.18f), new Color(0.70f, 0.62f, 0.50f), new Color(0.25f, 0.16f, 0.12f),
                new Color(0.60f, 0.30f, 0.12f), new Color(0.20f, 0.18f, 0.22f),
            };
            var band = Mathf.FloorToInt(u * 37f) * 7 + Mathf.FloorToInt(v * 3f);
            return palette[Mathf.Abs(band) % palette.Length];
        }
    }
}
