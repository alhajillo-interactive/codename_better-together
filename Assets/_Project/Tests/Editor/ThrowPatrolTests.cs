using BetterTogether.Bot.Logic;
using NUnit.Framework;

namespace BetterTogether.Tests
{
    /// <summary>The camper's short patrol after a thrown fruit hits him (ThrowPatrol, Bryan 2026-12-17).</summary>
    public sealed class ThrowPatrolTests
    {
        [Test]
        public void Offset_StopsAreOnTheCircle()
        {
            for (var i = 0; i < 3; i++)
            {
                ThrowPatrol.Offset(i, 3, 4.5f, 30f, out var x, out var z);
                Assert.AreEqual(4.5f, System.Math.Sqrt(x * x + z * z), 1e-4);
            }
        }

        [Test]
        public void Offset_FirstStopFollowsTheStartAngle()
        {
            ThrowPatrol.Offset(0, 3, 2f, 0f, out var x, out var z);
            Assert.AreEqual(0f, x, 1e-4f);
            Assert.AreEqual(2f, z, 1e-4f);

            ThrowPatrol.Offset(0, 3, 2f, 90f, out x, out z);
            Assert.AreEqual(2f, x, 1e-4f);
            Assert.AreEqual(0f, z, 1e-4f);
        }

        [Test]
        public void Offset_StopsAreSpreadEvenly()
        {
            // Four stops starting at 0 degrees: +z, +x, -z, -x.
            ThrowPatrol.Offset(1, 4, 1f, 0f, out var x, out var z);
            Assert.AreEqual(1f, x, 1e-4f);
            Assert.AreEqual(0f, z, 1e-4f);
            ThrowPatrol.Offset(2, 4, 1f, 0f, out x, out z);
            Assert.AreEqual(0f, x, 1e-4f);
            Assert.AreEqual(-1f, z, 1e-4f);
        }

        [Test]
        public void Offset_BadCountsStayOnTheCircle()
        {
            ThrowPatrol.Offset(5, 0, 3f, 0f, out var x, out var z);
            Assert.AreEqual(0f, x, 1e-4f);
            Assert.AreEqual(3f, z, 1e-4f);
            ThrowPatrol.Offset(-2, 3, 3f, 0f, out x, out z);
            Assert.AreEqual(0f, x, 1e-4f);
            Assert.AreEqual(3f, z, 1e-4f);
        }
    }
}
