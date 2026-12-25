using System.IO;
using NUnit.Framework;

namespace CardboardXR.Tests
{
    // The Regal as Blender leaves it: light enough for a phone, sound, and closed.
    public class HunterMapTests
    {
        [Test]
        public void TheRegalFitsAPhoneAndItsLightIsWhole()
        {
            using var read = new BinaryReader(File.OpenRead("Assets/Editor/ProjectBootstrap/Hunter/regal.bytes"));
            int parts = read.ReadInt32(), corners = 0;
            Assert.AreEqual(6, parts);
            for (var part = 0; part < parts; part++)
            {
                var count = read.ReadInt32() * 4;
                corners += count;
                for (var i = 0; i < count; i++)
                    for (var k = 0; k < 15; k++)
                    {
                        var value = read.ReadSingle();
                        Assert.IsTrue(float.IsFinite(value));
                        if (k >= 12)
                            Assert.GreaterOrEqual(value, 0f);
                    }
            }
            Assert.Less(corners / 2, 90000, "triangles: characters and props need the rest of 150,000");
            var solids = read.ReadInt32();
            Assert.Greater(solids, 100);
            for (var i = 0; i < solids; i++)
            {
                read.ReadBytes(12);
                for (var k = 0; k < 3; k++)
                    Assert.Greater(read.ReadSingle(), 0f, "a solid with no thickness lets hands through");
            }
            Assert.AreEqual(2, read.ReadInt32(), "stairs");
            read.ReadBytes(2 * 24);
            int points = read.ReadInt32() * read.ReadInt32() * read.ReadInt32(), dark = 0;
            read.ReadBytes(12);
            for (var i = 0; i < points; i++)
            {
                var light = read.ReadSingle() + read.ReadSingle() + read.ReadSingle();
                Assert.IsTrue(float.IsFinite(light));
                if (light < 0.01f)
                    dark++;
            }
            Assert.Less(dark, points / 4, "unlit air would turn a monkey black");
            Assert.AreEqual(read.BaseStream.Length, read.BaseStream.Position);
        }
    }
}
