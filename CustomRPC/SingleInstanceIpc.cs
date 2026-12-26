using System;
using System.IO;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace CustomRPC
{
    public enum IpcCommand : byte
    {
        Activate = 1,
        ImportPreset = 2,
        ActivateAndImportPreset = 3
    }

    public sealed class IpcRequest
    {
        public IpcCommand Command { get; private set; }
        public string PresetPath { get; private set; }

        public bool ShouldActivate
        {
            get { return Command == IpcCommand.Activate || Command == IpcCommand.ActivateAndImportPreset; }
        }

        private IpcRequest(IpcCommand command, string presetPath)
        {
            Command = command;
            PresetPath = presetPath;
        }

        public static IpcRequest Activate()
        {
            return new IpcRequest(IpcCommand.Activate, null);
        }

        public static IpcRequest ImportPreset(string path, bool activate)
        {
            return new IpcRequest(activate ? IpcCommand.ActivateAndImportPreset : IpcCommand.ImportPreset, path);
        }

        internal static IpcRequest Create(IpcCommand command, string path)
        {
            return new IpcRequest(command, path);
        }
    }

    public static class IpcRequestCodec
    {
        public const int MaximumPayloadBytes = 32768;
        private static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(false, true);
        private const byte ProtocolVersion = 1;

        public static byte[] Encode(IpcRequest request)
        {
            if (request == null)
                throw new ArgumentNullException(nameof(request));

            bool hasPath = request.Command == IpcCommand.ImportPreset || request.Command == IpcCommand.ActivateAndImportPreset;
            if (request.Command != IpcCommand.Activate && !hasPath)
                throw new InvalidDataException("Unknown IPC command.");

            byte[] pathBytes = new byte[0];
            if (hasPath)
            {
                ValidatePath(request.PresetPath);
                pathBytes = StrictUtf8.GetBytes(request.PresetPath);
            }
            else if (request.PresetPath != null)
            {
                throw new InvalidDataException("Activation requests cannot contain a path.");
            }

            int payloadLength = 2 + pathBytes.Length;
            if (payloadLength > MaximumPayloadBytes)
                throw new InvalidDataException("IPC request exceeds the maximum payload size.");

            byte[] payload = new byte[payloadLength];
            payload[0] = ProtocolVersion;
            payload[1] = (byte)request.Command;
            Buffer.BlockCopy(pathBytes, 0, payload, 2, pathBytes.Length);
            return payload;
        }

        public static IpcRequest Decode(byte[] payload)
        {
            if (payload == null)
                throw new ArgumentNullException(nameof(payload));
            if (payload.Length < 2 || payload.Length > MaximumPayloadBytes)
                throw new InvalidDataException("IPC request has an invalid size.");
            if (payload[0] != ProtocolVersion)
                throw new InvalidDataException("IPC protocol version is not supported.");

            var command = (IpcCommand)payload[1];
            bool hasPath = command == IpcCommand.ImportPreset || command == IpcCommand.ActivateAndImportPreset;
            if (command != IpcCommand.Activate && !hasPath)
                throw new InvalidDataException("Unknown IPC command.");

            int pathLength = payload.Length - 2;
            if (!hasPath && pathLength != 0)
                throw new InvalidDataException("Activation request contains unexpected data.");
            if (hasPath && pathLength == 0)
                throw new InvalidDataException("Preset import request has no path.");

            string path = null;
            if (hasPath)
            {
                try
                {
                    path = StrictUtf8.GetString(payload, 2, pathLength);
                }
                catch (DecoderFallbackException exception)
                {
                    throw new InvalidDataException("IPC path is not valid UTF-8.", exception);
                }
                ValidatePath(path);
            }

            return IpcRequest.Create(command, path);
        }

        private static void ValidatePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || path.IndexOf('\0') >= 0)
                throw new InvalidDataException("Preset path is empty or invalid.");

            foreach (char character in path)
            {
                if (char.IsControl(character))
                    throw new InvalidDataException("Preset path contains a control character.");
            }

            try
            {
                if (!Path.IsPathRooted(path))
                    throw new InvalidDataException("Preset path must be absolute.");
            }
            catch (ArgumentException exception)
            {
                throw new InvalidDataException("Preset path is invalid.", exception);
            }
        }
    }

    public static class SingleInstanceIpc
    {
        public static string CreatePipeName(string userSid, string instanceName, int sessionId)
        {
            if (string.IsNullOrWhiteSpace(userSid))
                throw new ArgumentException("A Windows user SID is required.", nameof(userSid));
            if (string.IsNullOrWhiteSpace(instanceName))
                throw new ArgumentException("An instance name is required.", nameof(instanceName));

            byte[] input = Encoding.UTF8.GetBytes(userSid + "|" + instanceName + "|" + sessionId.ToString());
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(input);
                var result = new StringBuilder("NEXRPC-");
                for (int index = 0; index < 16; index++)
                    result.Append(hash[index].ToString("x2"));
                return result.ToString();
            }
        }

        public static bool Send(string pipeName, IpcRequest request, int attempts = 5, int connectTimeoutMilliseconds = 750)
        {
            if (string.IsNullOrWhiteSpace(pipeName))
                throw new ArgumentException("A pipe name is required.", nameof(pipeName));
            if (attempts < 1 || connectTimeoutMilliseconds < 1)
                throw new ArgumentOutOfRangeException("Retry count and connection timeout must be positive.");

            byte[] payload = IpcRequestCodec.Encode(request);
            byte[] header = BitConverter.GetBytes(payload.Length);

            for (int attempt = 0; attempt < attempts; attempt++)
            {
                try
                {
                    using (var client = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous))
                    {
                        client.Connect(connectTimeoutMilliseconds);
                        client.Write(header, 0, header.Length);
                        client.Write(payload, 0, payload.Length);
                        client.Flush();
                        byte[] acknowledgement = new byte[1];
                        using (var responseTimeout = new CancellationTokenSource())
                        {
                            responseTimeout.CancelAfter(1500);
                            int bytesRead = client.ReadAsync(acknowledgement, 0, 1, responseTimeout.Token)
                                .GetAwaiter().GetResult();
                            return bytesRead == 1 && acknowledgement[0] == 1;
                        }
                    }
                }
                catch (IOException)
                {
                    if (attempt + 1 == attempts)
                        return false;
                }
                catch (TimeoutException)
                {
                    if (attempt + 1 == attempts)
                        return false;
                }
                catch (UnauthorizedAccessException)
                {
                    return false;
                }
                catch (OperationCanceledException)
                {
                    return false;
                }

                if (attempt + 1 < attempts)
                    Thread.Sleep(150);
            }

            return false;
        }
    }

    public sealed class SingleInstanceIpcServer : IDisposable
    {
        private readonly string pipeName;
        private readonly Action<IpcRequest> requestHandler;
        private readonly PipeSecurity pipeSecurity;
        private readonly CancellationTokenSource shutdown = new CancellationTokenSource();
        private Task listener;
        private bool disposed;

        public SingleInstanceIpcServer(string pipeName, Action<IpcRequest> requestHandler)
        {
            if (string.IsNullOrWhiteSpace(pipeName))
                throw new ArgumentException("A pipe name is required.", nameof(pipeName));
            this.pipeName = pipeName;
            this.requestHandler = requestHandler ?? throw new ArgumentNullException(nameof(requestHandler));
            pipeSecurity = CreateCurrentUserPipeSecurity();
        }

        private static PipeSecurity CreateCurrentUserPipeSecurity()
        {
            SecurityIdentifier currentUserSid;
            using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
                currentUserSid = identity.User;
            if (currentUserSid == null)
                throw new InvalidOperationException("Unable to determine the current Windows user SID for IPC.");

            var security = new PipeSecurity();
            security.SetAccessRuleProtection(true, false);
            security.AddAccessRule(new PipeAccessRule(currentUserSid,
                PipeAccessRights.ReadWrite | PipeAccessRights.CreateNewInstance, AccessControlType.Allow));
            return security;
        }

        public void Start()
        {
            if (listener != null)
                throw new InvalidOperationException("The IPC server has already been started.");
            listener = Task.Run(() => ListenAsync(shutdown.Token));
        }

        private async Task ListenAsync(CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                try
                {
                    using (var server = new NamedPipeServerStream(pipeName, PipeDirection.InOut, 1,
                        PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 4096, 4096, pipeSecurity))
                    {
                        await server.WaitForConnectionAsync(cancellationToken).ConfigureAwait(false);
                        using (var requestTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
                        {
                            requestTimeout.CancelAfter(TimeSpan.FromSeconds(3));
                            try
                            {
                                byte[] payload = await ReadFrameAsync(server, requestTimeout.Token).ConfigureAwait(false);
                                IpcRequest request = IpcRequestCodec.Decode(payload);
                                requestHandler(request);
                                await server.WriteAsync(new byte[] { 1 }, 0, 1, requestTimeout.Token).ConfigureAwait(false);
                            }
                            catch (Exception exception) when (!(exception is OperationCanceledException && cancellationToken.IsCancellationRequested))
                            {
                                try
                                {
                                    await server.WriteAsync(new byte[] { 0 }, 0, 1, cancellationToken).ConfigureAwait(false);
                                }
                                catch
                                {
                                    // The client may have disconnected; the listener will accept the next request.
                                }
                            }
                        }
                    }
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    break;
                }
                catch (ObjectDisposedException) when (cancellationToken.IsCancellationRequested)
                {
                    break;
                }
                catch
                {
                    try
                    {
                        await Task.Delay(100, cancellationToken).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }
                }
            }
        }

        private static async Task<byte[]> ReadFrameAsync(Stream stream, CancellationToken cancellationToken)
        {
            byte[] header = new byte[4];
            await ReadExactlyAsync(stream, header, cancellationToken).ConfigureAwait(false);
            int length = BitConverter.ToInt32(header, 0);
            if (length < 2 || length > IpcRequestCodec.MaximumPayloadBytes)
                throw new InvalidDataException("IPC frame length is invalid.");

            byte[] payload = new byte[length];
            await ReadExactlyAsync(stream, payload, cancellationToken).ConfigureAwait(false);
            return payload;
        }

        private static async Task ReadExactlyAsync(Stream stream, byte[] buffer, CancellationToken cancellationToken)
        {
            int offset = 0;
            while (offset < buffer.Length)
            {
                int read = await stream.ReadAsync(buffer, offset, buffer.Length - offset, cancellationToken).ConfigureAwait(false);
                if (read == 0)
                    throw new EndOfStreamException("IPC client disconnected before completing the request.");
                offset += read;
            }
        }

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;
            shutdown.Cancel();
            try
            {
                if (listener != null)
                    listener.Wait(TimeSpan.FromSeconds(2));
            }
            catch (AggregateException)
            {
                // Shutdown is best-effort; the process is already leaving its message loop.
            }
            shutdown.Dispose();
        }
    }
}
