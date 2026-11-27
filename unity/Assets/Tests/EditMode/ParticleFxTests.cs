using NUnit.Framework;
using UnityEngine;

namespace DriftwoodGP.Tests
{
    /// <summary>Regression for the "Mesh.vertices is too small / Mesh.colors is out of bounds / Mesh.uv2 is out of bounds" console spam: the dynamic particle meshes must accept
    /// any live count (0, a few, all slots) without Unity logging a mesh error (the test runner fails a test that logs an error).</summary>
    public class ParticleFxTests
    {
        [Test]
        public void UpdatingWithVaryingLiveCountsLogsNoMeshErrors()
        {
            var fx = new ParticleFx(null, 64);
            try
            {
                fx.Update(1f / 60f);                                               // nothing alive
                for (int round = 0; round < 6; round++)
                {
                    int n = round == 5 ? 200 : round * 7;                          // more than the pool: wraps around
                    for (int i = 0; i < n; i++) fx.Emit(i % 2 == 0, new Vector3(i, 0f, 0f), Vector3.up, 0.2f + 0.05f * round, 0.3f, 0.1f, 0xffd060, 0xff3010, 1f, 0f);
                    for (int f = 0; f < 20; f++) fx.Update(1f / 60f);              // particles die off one by one
                }
                for (int f = 0; f < 60; f++) fx.Update(1f / 60f);
                Assert.AreEqual(0, fx.Count, "all particles expired");
            }
            finally { fx.Dispose(); }
        }
    }
}
