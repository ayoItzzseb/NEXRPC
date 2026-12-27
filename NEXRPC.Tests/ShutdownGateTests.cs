using CustomRPC;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Threading;
using System.Threading.Tasks;

namespace NEXRPC.Tests
{
    [TestClass]
    public class ShutdownGateTests
    {
        [TestMethod]
        public void TryBeginShutdown_IsIdempotent()
        {
            var gate = new ShutdownGate();

            Assert.IsFalse(gate.IsShutdown);
            Assert.IsTrue(gate.TryBeginShutdown());
            Assert.IsTrue(gate.IsShutdown);
            Assert.IsFalse(gate.TryBeginShutdown());
        }

        [TestMethod]
        public void TryBeginShutdown_OnlyOneConcurrentCallerWins()
        {
            var gate = new ShutdownGate();
            int winners = 0;

            Parallel.For(0, 128, _ =>
            {
                if (gate.TryBeginShutdown())
                    Interlocked.Increment(ref winners);
            });

            Assert.AreEqual(1, winners);
            Assert.IsTrue(gate.IsShutdown);
        }
    }
}
