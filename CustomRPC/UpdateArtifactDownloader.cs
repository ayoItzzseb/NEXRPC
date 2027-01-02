using Octokit;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace CustomRPC
{
    internal static class UpdateArtifactIntegrity
    {
        internal const long MaximumUpdateSizeBytes = 256L * 1024L * 1024L;

        internal static bool TryParseSha256Digest(string digest, out byte[] expectedHash)
        {
            expectedHash = null;
            if (string.IsNullOrEmpty(digest) || digest.Length != 71
                || !digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
                return false;

            var parsed = new byte[32];
            for (int i = 0; i < parsed.Length; i++)
            {
                int high = HexValue(digest[7 + (i * 2)]);
                int low = HexValue(digest[8 + (i * 2)]);
                if (high < 0 || low < 0)
                    return false;
                parsed[i] = (byte)((high << 4) | low);
            }

            expectedHash = parsed;
            return true;
        }

        internal static bool Sha256Matches(byte[] actualHash, string expectedDigest)
        {
            byte[] expectedHash;
            if (actualHash == null || actualHash.Length != 32
                || !TryParseSha256Digest(expectedDigest, out expectedHash))
                return false;

            int difference = 0;
            for (int i = 0; i < expectedHash.Length; i++)
                difference |= actualHash[i] ^ expectedHash[i];
            return difference == 0;
        }

        internal static bool IsExpectedAssetName(string name, string extension)
        {
            if (string.IsNullOrWhiteSpace(name) || (extension != ".exe" && extension != ".zip"))
                return false;

            if (name.IndexOfAny(new[] { '/', '\\', ':' }) >= 0)
                return false;

            foreach (char character in name)
            {
                if (char.IsControl(character))
                    return false;
            }

            return name.Length > extension.Length
                && Path.GetExtension(name).Equals(extension, StringComparison.OrdinalIgnoreCase);
        }

        internal static bool IsAllowedReleaseDownloadUri(Uri uri)
        {
            if (uri == null || !uri.IsAbsoluteUri || uri.Scheme != Uri.UriSchemeHttps
                || !uri.IsDefaultPort || !string.IsNullOrEmpty(uri.UserInfo)
                || !uri.IdnHost.Equals("github.com", StringComparison.OrdinalIgnoreCase))
                return false;

            string expectedPrefix = "/" + UpdateArtifactDownloader.RepositoryOwner + "/"
                + UpdateArtifactDownloader.RepositoryName + "/releases/download/";
            return uri.AbsolutePath.StartsWith(expectedPrefix, StringComparison.OrdinalIgnoreCase);
        }

        internal static bool IsAllowedRedirectUri(Uri uri)
        {
            if (uri == null || !uri.IsAbsoluteUri || uri.Scheme != Uri.UriSchemeHttps
                || !uri.IsDefaultPort || !string.IsNullOrEmpty(uri.UserInfo))
                return false;

            string host = uri.IdnHost;
            if (host.Equals("github.com", StringComparison.OrdinalIgnoreCase))
                return IsAllowedReleaseDownloadUri(uri);

            return host.Equals("release-assets.githubusercontent.com", StringComparison.OrdinalIgnoreCase)
                || host.Equals("objects.githubusercontent.com", StringComparison.OrdinalIgnoreCase)
                || host.Equals("github-releases.githubusercontent.com", StringComparison.OrdinalIgnoreCase);
        }

        private static int HexValue(char value)
        {
            if (value >= '0' && value <= '9')
                return value - '0';
            if (value >= 'a' && value <= 'f')
                return value - 'a' + 10;
            if (value >= 'A' && value <= 'F')
                return value - 'A' + 10;
            return -1;
        }
    }

    internal static class UpdateArtifactDownloader
    {
        internal const string RepositoryOwner = "ayoItzzseb";
        internal const string RepositoryName = "NEXRPC";
        private const int MaximumRedirects = 5;
        private const int MaximumMetadataBytes = 64 * 1024;
        private static readonly HttpClient Client = CreateHttpClient();

        internal static ReleaseAsset SelectAsset(IEnumerable<ReleaseAsset> assets, bool portable)
        {
            if (assets == null)
                throw new InvalidDataException("The release has no assets.");

            string extension = portable ? ".zip" : ".exe";
            List<ReleaseAsset> matches = assets
                .Where(asset => asset != null && UpdateArtifactIntegrity.IsExpectedAssetName(asset.Name, extension))
                .ToList();

            if (matches.Count != 1)
                throw new InvalidDataException("The release must contain exactly one expected update package.");

            ReleaseAsset selected = matches[0];
            if (selected.Id <= 0 || selected.Size <= 0 || selected.Size > UpdateArtifactIntegrity.MaximumUpdateSizeBytes)
                throw new InvalidDataException("The update package metadata is invalid or exceeds the size limit.");

            Uri downloadUri;
            if (!Uri.TryCreate(selected.BrowserDownloadUrl, UriKind.Absolute, out downloadUri)
                || !UpdateArtifactIntegrity.IsAllowedReleaseDownloadUri(downloadUri))
                throw new InvalidDataException("The release package URL is not an approved GitHub download URL.");

            return selected;
        }

        internal static async Task<string> GetAssetDigestAsync(long assetId, CancellationToken cancellationToken = default(CancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (assetId <= 0)
                throw new InvalidDataException("The release asset identifier is invalid.");

            string endpoint = "https://api.github.com/repos/" + RepositoryOwner + "/" + RepositoryName
                + "/releases/assets/" + assetId.ToString(System.Globalization.CultureInfo.InvariantCulture);
            using (var request = new HttpRequestMessage(HttpMethod.Get, endpoint))
            {
                request.Headers.Accept.Clear();
                request.Headers.Accept.ParseAdd("application/vnd.github+json");
                using (HttpResponseMessage response = await Client.SendAsync(request,
                    HttpCompletionOption.ResponseHeadersRead, cancellationToken))
                {
                    if (response.StatusCode != HttpStatusCode.OK)
                        throw new HttpRequestException("GitHub did not return release asset metadata.");

                    if (response.Content.Headers.ContentLength.HasValue
                        && response.Content.Headers.ContentLength.Value > MaximumMetadataBytes)
                        throw new InvalidDataException("The release metadata response is too large.");

                    using (Stream source = await response.Content.ReadAsStreamAsync())
                    using (var stream = new MemoryStream())
                    {
                        byte[] buffer = new byte[8192];
                        int bytesRead;
                        while ((bytesRead = await source.ReadAsync(buffer, 0, buffer.Length, cancellationToken)) > 0)
                        {
                            if (stream.Length + bytesRead > MaximumMetadataBytes)
                                throw new InvalidDataException("The release metadata response is too large.");
                            stream.Write(buffer, 0, bytesRead);
                        }

                        stream.Position = 0;
                        var serializer = new DataContractJsonSerializer(typeof(ReleaseAssetMetadata));
                        var metadata = (ReleaseAssetMetadata)serializer.ReadObject(stream);
                        byte[] ignored;
                        if (metadata == null || !UpdateArtifactIntegrity.TryParseSha256Digest(metadata.Digest, out ignored))
                            throw new InvalidDataException("GitHub did not provide a valid SHA-256 digest for this asset.");
                        return metadata.Digest;
                    }
                }
            }
        }

        internal static async Task<string> DownloadAndVerifyAsync(string downloadUrl, string expectedDigest,
            long expectedSize, string extension, Action<int> progressChanged,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if ((extension != ".exe" && extension != ".zip")
                || expectedSize <= 0 || expectedSize > UpdateArtifactIntegrity.MaximumUpdateSizeBytes)
                throw new InvalidDataException("The update package metadata is invalid or exceeds the size limit.");

            byte[] ignored;
            if (!UpdateArtifactIntegrity.TryParseSha256Digest(expectedDigest, out ignored))
                throw new InvalidDataException("The release package does not have a valid SHA-256 digest.");

            Uri currentUri;
            if (!Uri.TryCreate(downloadUrl, UriKind.Absolute, out currentUri)
                || !UpdateArtifactIntegrity.IsAllowedReleaseDownloadUri(currentUri))
                throw new InvalidDataException("The release package URL is not an approved GitHub download URL.");

            string path = Path.Combine(Path.GetTempPath(), "NEXRP-" + Guid.NewGuid().ToString("N") + extension);
            bool verified = false;
            try
            {
                for (int redirectCount = 0; redirectCount <= MaximumRedirects; redirectCount++)
                {
                    using (var request = new HttpRequestMessage(HttpMethod.Get, currentUri))
                    {
                        request.Headers.Accept.Clear();
                        request.Headers.Accept.ParseAdd("application/octet-stream");
                        using (HttpResponseMessage response = await Client.SendAsync(request,
                            HttpCompletionOption.ResponseHeadersRead, cancellationToken))
                        {
                            if (IsRedirect(response.StatusCode))
                            {
                                if (redirectCount == MaximumRedirects || response.Headers.Location == null)
                                    throw new InvalidDataException("The GitHub download used too many or invalid redirects.");

                                Uri nextUri = response.Headers.Location.IsAbsoluteUri
                                    ? response.Headers.Location
                                    : new Uri(currentUri, response.Headers.Location);
                                if (!UpdateArtifactIntegrity.IsAllowedRedirectUri(nextUri))
                                    throw new InvalidDataException("The GitHub download redirected to an unapproved host.");
                                currentUri = nextUri;
                                continue;
                            }

                            if (response.StatusCode != HttpStatusCode.OK)
                                throw new HttpRequestException("GitHub did not return the update package.");

                            long? contentLength = response.Content.Headers.ContentLength;
                            if (contentLength.HasValue && contentLength.Value != expectedSize)
                                throw new InvalidDataException("The downloaded package size does not match release metadata.");

                            using (Stream source = await response.Content.ReadAsStreamAsync())
                            using (var destination = new FileStream(path, System.IO.FileMode.CreateNew, FileAccess.Write, FileShare.None,
                                81920, FileOptions.Asynchronous | FileOptions.SequentialScan))
                            using (SHA256 hash = SHA256.Create())
                            {
                                byte[] buffer = new byte[81920];
                                long totalBytes = 0;
                                int bytesRead;
                                while ((bytesRead = await source.ReadAsync(buffer, 0, buffer.Length, cancellationToken)) > 0)
                                {
                                    totalBytes += bytesRead;
                                    if (totalBytes > expectedSize || totalBytes > UpdateArtifactIntegrity.MaximumUpdateSizeBytes)
                                        throw new InvalidDataException("The downloaded package exceeds its expected size.");

                                    hash.TransformBlock(buffer, 0, bytesRead, buffer, 0);
                                    await destination.WriteAsync(buffer, 0, bytesRead, cancellationToken);
                                    if (progressChanged != null)
                                        progressChanged((int)Math.Min(100, totalBytes * 100L / expectedSize));
                                }

                                hash.TransformFinalBlock(new byte[0], 0, 0);
                                if (totalBytes != expectedSize || !UpdateArtifactIntegrity.Sha256Matches(hash.Hash, expectedDigest))
                                    throw new InvalidDataException("The downloaded package failed size or SHA-256 verification.");
                            }

                            verified = true;
                            return path;
                        }
                    }
                }

                throw new InvalidDataException("The GitHub download exceeded the redirect limit.");
            }
            finally
            {
                if (!verified)
                {
                    try
                    {
                        if (File.Exists(path))
                            File.Delete(path);
                    }
                    catch { }
                }
            }
        }

        private static HttpClient CreateHttpClient()
        {
            var handler = new HttpClientHandler { AllowAutoRedirect = false };
            var client = new HttpClient(handler) { Timeout = TimeSpan.FromMinutes(10) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("NEXRP-Updater/1.0");
            client.DefaultRequestHeaders.TryAddWithoutValidation("X-GitHub-Api-Version", "2026-03-10");
            return client;
        }

        private static bool IsRedirect(HttpStatusCode statusCode)
        {
            return statusCode == HttpStatusCode.MovedPermanently
                || statusCode == HttpStatusCode.Redirect
                || statusCode == HttpStatusCode.RedirectMethod
                || statusCode == HttpStatusCode.TemporaryRedirect
                || (int)statusCode == 308;
        }

        [DataContract]
        private sealed class ReleaseAssetMetadata
        {
            [DataMember(Name = "digest")]
            internal string Digest { get; set; }
        }
    }

    internal static class AuthenticodeVerifier
    {
        private static readonly Guid GenericVerifyV2 = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
        private const uint UiChoiceNone = 2;
        private const uint ChoiceFile = 1;
        private const uint StateActionVerify = 1;
        private const uint StateActionClose = 2;

        internal static bool IsTrustedSigned(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                return false;

            IntPtr fileInfoPointer = IntPtr.Zero;
            try
            {
                var fileInfo = new WinTrustFileInfo
                {
                    StructSize = (uint)Marshal.SizeOf(typeof(WinTrustFileInfo)),
                    FilePath = path,
                    FileHandle = IntPtr.Zero,
                    KnownSubject = IntPtr.Zero
                };
                fileInfoPointer = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(WinTrustFileInfo)));
                Marshal.StructureToPtr(fileInfo, fileInfoPointer, false);

                var trustData = new WinTrustData
                {
                    StructSize = (uint)Marshal.SizeOf(typeof(WinTrustData)),
                    UIChoice = UiChoiceNone,
                    RevocationChecks = 1,
                    Choice = ChoiceFile,
                    FileInfo = fileInfoPointer,
                    StateAction = StateActionVerify
                };

                Guid actionId = GenericVerifyV2;
                uint status = WinVerifyTrust(IntPtr.Zero, ref actionId, ref trustData);
                trustData.StateAction = StateActionClose;
                WinVerifyTrust(IntPtr.Zero, ref actionId, ref trustData);

                return status == 0;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (fileInfoPointer != IntPtr.Zero)
                {
                    try
                    {
                        Marshal.DestroyStructure(fileInfoPointer, typeof(WinTrustFileInfo));
                    }
                    catch { }
                    Marshal.FreeHGlobal(fileInfoPointer);
                }
            }
        }

        [DllImport("wintrust.dll", ExactSpelling = true, PreserveSig = true)]
        private static extern uint WinVerifyTrust(IntPtr windowHandle, [In] ref Guid actionId, [In] ref WinTrustData trustData);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WinTrustFileInfo
        {
            internal uint StructSize;
            [MarshalAs(UnmanagedType.LPWStr)] internal string FilePath;
            internal IntPtr FileHandle;
            internal IntPtr KnownSubject;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WinTrustData
        {
            internal uint StructSize;
            internal IntPtr PolicyCallbackData;
            internal IntPtr SipClientData;
            internal uint UIChoice;
            internal uint RevocationChecks;
            internal uint Choice;
            internal IntPtr FileInfo;
            internal uint StateAction;
            internal IntPtr StateData;
            internal IntPtr URLReference;
            internal uint ProviderFlags;
            internal uint UIContext;
        }
    }
}
