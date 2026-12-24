using System;
using System.IO;
using UnityEngine;

namespace BombayBlues.Experiences
{
    // Packs a hall for the phone's own renderer (BBLiveHall), which draws it round a shared app while that app
    // stays in front. Only the installed hall goes in: no camera picture, no media, no panels. Little-endian.
    public static class LiveHall
    {
        public const int Cinema = 0x48414C31, Dome = 0x444F4D31;

        // Cinema: where its flat screen is. The Dome: its middle, the spot pictures are drawn for and its radius.
        public static byte[] Pack(int kind, float[] header, int parts, Action<BinaryWriter> write)
        {
            using var data = new MemoryStream(8 * 1024 * 1024);
            using var writer = new BinaryWriter(data);
            writer.Write(kind);
            foreach (var value in header)
                writer.Write(value);
            writer.Write(parts);
            write(writer);
            writer.Flush();
            return data.ToArray();
        }

        public static void Part(BinaryWriter writer, Mesh mesh, Vector3 offset, int light, float gloss, Color tint, Texture2D map, Vector2[] uv)
        {
            writer.Write(light);
            writer.Write(gloss);
            writer.Write(map ? map.width : 0);
            writer.Write(map ? map.height : 0);
            if (map)
            {
                var pixels = map.GetPixelData<byte>(0);
                if (map.format != TextureFormat.RGBA32 || pixels.Length != map.width * map.height * 4)
                    throw new InvalidOperationException("Unexpected hall texture format");
                writer.Write(pixels.ToArray());
            }
            var points = mesh.vertices;
            var normals = mesh.normals;
            var colors = mesh.colors;
            writer.Write(points.Length);
            for (int i = 0; i < points.Length; ++i)
            {
                var v = points[i] + offset;
                var n = normals.Length > i ? normals[i] : Vector3.up;
                var u = uv.Length > i ? uv[i] : Vector2.zero;
                Color32 c = (colors.Length > i ? colors[i] : Color.white) * tint;
                writer.Write(v.x); writer.Write(v.y); writer.Write(v.z);
                writer.Write(n.x); writer.Write(n.y); writer.Write(n.z);
                writer.Write(u.x); writer.Write(u.y);
                writer.Write(c.r); writer.Write(c.g); writer.Write(c.b); writer.Write(c.a);
            }
            var indices = mesh.triangles;
            writer.Write(indices.Length);
            foreach (var index in indices) writer.Write(index);
        }
    }
}
