using CustomRPC;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using System.IO.Pipes;
using System.Threading;

namespace NEXRPC.Tests
{
    [TestClass]
    public class SingleInstanceIpcTests
    {
        [TestMethod]
        public void EncodeDecode_RoundTripsPresetImport()
        {
            string path = Path.Combine(Path.GetTempPath(), "legacy-preset.crp");
            IpcRequest decoded = IpcRequestCodec.Decode(IpcRequestCodec.Encode(IpcRequest.ImportPreset(path, true)));

            Assert.AreEqual(IpcCommand.ActivateAndImportPreset, decoded.Command);
            Assert.AreEqual(path, decoded.PresetPath);
            Assert.IsTrue(decoded.ShouldActivate);
        }

        [TestMethod]
        public void EncodeDecode_RoundTripsActivationWithoutPath()
        {
            IpcRequest decoded = IpcRequestCodec.Decode(IpcRequestCodec.Encode(IpcRequest.Activate()));

            Assert.AreEqual(IpcCommand.Activate, decoded.Command);
            Assert.IsNull(decoded.PresetPath);
            Assert.IsTrue(decoded.ShouldActivate);
        }

        [TestMethod]
        public void Encode_RejectsRelativePresetPath()
        {
            Assert.ThrowsException<InvalidDataException>(() =>
                IpcRequestCodec.Encode(IpcRequest.ImportPreset("relative.crp", false)));
        }

        [TestMethod]
        public void Encode_RejectsOversizedPresetPath()
        {
            string path = Path.GetTempPath() + new string('x', IpcRequestCodec.MaximumPayloadBytes);
            Assert.ThrowsException<InvalidDataException>(() =>
                IpcRequestCodec.Encode(IpcRequest.ImportPreset(path, false)));
        }

        [TestMethod]
        public void Decode_RejectsOversizedPayload()
        {
            Assert.ThrowsException<InvalidDataException>(() =>
                IpcRequestCodec.Decode(new byte[IpcRequestCodec.MaximumPayloadBytes + 1]));
        }

        [TestMethod]
        public void Decode_RejectsUnsupportedProtocolVersion()
        {
            Assert.ThrowsException<InvalidDataException>(() => IpcRequestCodec.Decode(new byte[] { 0, 1 }));
        }

        [TestMethod]
        public void Decode_RejectsMalformedUtf8Path()
        {
            Assert.ThrowsException<InvalidDataException>(() =>
                IpcRequestCodec.Decode(new byte[] { 1, (byte)IpcCommand.ImportPreset, 0xff }));
        }

        [TestMethod]
        public void Decode_RejectsMissingOrUnexpectedPath()
        {
            Assert.ThrowsException<InvalidDataException>(() =>
                IpcRequestCodec.Decode(new byte[] { 1, (byte)IpcCommand.ImportPreset }));
            Assert.ThrowsException<InvalidDataException>(() =>
                IpcRequestCodec.Decode(new byte[] { 1, (byte)IpcCommand.Activate, (byte)'x' }));
        }

        [TestMethod]
        public void CreatePipeName_IsScopedToUserInstanceAndSession()
        {
            string first = SingleInstanceIpc.CreatePipeName("S-1-5-21-A", "CustomRP", 1);

            Assert.AreNotEqual(first, SingleInstanceIpc.CreatePipeName("S-1-5-21-B", "CustomRP", 1));
            Assert.AreNotEqual(first, SingleInstanceIpc.CreatePipeName("S-1-5-21-A", "CustomRP", 2));
            Assert.AreNotEqual(first, SingleInstanceIpc.CreatePipeName("S-1-5-21-A", "CustomRP 2", 1));
        }

        [TestMethod]
        public void Server_RejectsMalformedFrameAndContinuesServing()
        {
            string pipeName = "NEXRPC-test-" + Guid.NewGuid().ToString("N");
            using (var received = new ManualResetEventSlim())
            using (var server = new SingleInstanceIpcServer(pipeName, request => received.Set()))
            {
                server.Start();
                bool rejectedMalformedRequest = false;
                var deadline = DateTime.UtcNow.AddSeconds(3);
                while (!rejectedMalformedRequest && DateTime.UtcNow < deadline)
                {
                    try
                    {
                        using (var client = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.None))
                        {
                            client.Connect(250);
                            byte[] payload = { 0, (byte)IpcCommand.Activate };
                            byte[] header = BitConverter.GetBytes(payload.Length);
                            client.Write(header, 0, header.Length);
                            client.Write(payload, 0, payload.Length);
                            client.Flush();
                            rejectedMalformedRequest = client.ReadByte() == 0;
                        }
                    }
                    catch (TimeoutException)
                    {
                        Thread.Sleep(50);
                    }
                    catch (IOException)
                    {
                        Thread.Sleep(50);
                    }
                }

                Assert.IsTrue(rejectedMalformedRequest, "Malformed IPC frames must receive a negative acknowledgement.");
                Assert.IsTrue(SingleInstanceIpc.Send(pipeName, IpcRequest.Activate(), attempts: 10, connectTimeoutMilliseconds: 250));
                Assert.IsTrue(received.Wait(TimeSpan.FromSeconds(2)), "A malformed request must not permanently stop the listener.");
            }
        }

        [TestMethod]
        public void Send_ReturnsFalseWhenPrimaryInstanceIsUnavailable()
        {
            string pipeName = "NEXRPC-test-missing-" + Guid.NewGuid().ToString("N");

            bool sent = SingleInstanceIpc.Send(pipeName, IpcRequest.Activate(), attempts: 1, connectTimeoutMilliseconds: 100);

            Assert.IsFalse(sent, "A failed connection must be reported rather than treated as a successful activation.");
        }
    }
}
