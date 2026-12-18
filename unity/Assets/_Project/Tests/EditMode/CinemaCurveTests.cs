using BombayBlues.Experiences;
using NUnit.Framework;
using UnityEngine;

public class CinemaCurveTests
{
    [TestCase(16f/9f)]
    [TestCase(2.39f)]
    [TestCase(4f/3f)]
    [TestCase(9f/16f)]
    public void CurvePreservesAspectAndVerticalLines(float aspect)
    {
        float width = Mathf.Min(20.7f,11.64f*aspect);
        var mesh = CinemaSphere.Curve(width,width/aspect,6.77f,9.3f,0);
        try
        {
            var v=mesh.vertices;
            var uv=mesh.uv;
            float arc=0;
            for (int i=0;i<v.Length;i+=2)
            {
                Assert.AreEqual(v[i].x,v[i+1].x);
                Assert.AreEqual(v[i].z,v[i+1].z);
                Assert.AreEqual(0,uv[i].y);
                Assert.AreEqual(1,uv[i+1].y);
                if (i>0)
                {
                    Assert.Greater(uv[i].x,uv[i-2].x);
                    arc+=Vector3.Distance(v[i],v[i-2]);
                }
            }
            Assert.AreEqual(aspect,arc/(v[1].y-v[0].y),.0001f);
            Assert.AreEqual(0f,uv[0].x);
            Assert.AreEqual(1f,uv[uv.Length-1].x);
            Assert.AreEqual(v[0].z,v[v.Length-1].z,.0001f);
            var centre = v[64];
            Assert.AreEqual(9.3f*.84f,centre.z,.001f);
            Assert.GreaterOrEqual(centre.y,.299f);
            Assert.That(centre.z-v[0].z,Is.InRange(.12f*width,.14f*width));
            Assert.Greater(Mathf.Abs(v[0].x)/v[0].z, width*.5f/9.3f);
        }
        finally { Object.DestroyImmediate(mesh); }
    }
}
