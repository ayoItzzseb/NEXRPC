using System.Threading;

namespace CustomRPC
{
    /// <summary>
    /// Coordinates a single shutdown transition across racing callbacks and disposal paths.
    /// </summary>
    internal sealed class ShutdownGate
    {
        private int shutdownStarted;

        public bool IsShutdown
        {
            get { return Volatile.Read(ref shutdownStarted) != 0; }
        }

        public bool TryBeginShutdown()
        {
            return Interlocked.CompareExchange(ref shutdownStarted, 1, 0) == 0;
        }
    }
}
