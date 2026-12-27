using CustomRPC;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace NEXRPC.Tests
{
    [TestClass]
    public class UpdateArtifactIntegrityTests
    {
        [TestMethod]
        public void TryParseSha256Digest_ParsesGithubDigestAndMatchesBytes()
        {
            byte[] contents = Encoding.UTF8.GetBytes("NEXRP update integrity test");
            byte[] hash;
            using (SHA256 sha = SHA256.Create())
                hash = sha.ComputeHash(contents);

            string digest = "sha256:" + BitConverter.ToString(hash).Replace("-", string.Empty).ToLowerInvariant();
            byte[] parsed;
            Assert.IsTrue(UpdateArtifactIntegrity.TryParseSha256Digest(digest, out parsed));
            CollectionAssert.AreEqual(hash, parsed);
            Assert.IsTrue(UpdateArtifactIntegrity.Sha256Matches(hash, digest));
            Assert.IsFalse(UpdateArtifactIntegrity.Sha256Matches(new byte[32], digest));
        }

        [TestMethod]
        public void TryParseSha256Digest_RejectsMissingOrMalformedMetadata()
        {
            string[] invalid = { null, string.Empty, "sha1:" + new string('a', 64), "sha256:abcd", "sha256:" + new string('g', 64) };
            foreach (string digest in invalid)
            {
                byte[] parsed;
                Assert.IsFalse(UpdateArtifactIntegrity.TryParseSha256Digest(digest, out parsed));
                Assert.IsNull(parsed);
            }
        }

        [TestMethod]
        public void IsExpectedAssetName_RequiresSafeExpectedExtension()
        {
            Assert.IsTrue(UpdateArtifactIntegrity.IsExpectedAssetName("NEXRP-Setup.EXE", ".exe"));
            Assert.IsTrue(UpdateArtifactIntegrity.IsExpectedAssetName("NEXRP-Portable.zip", ".zip"));
            Assert.IsFalse(UpdateArtifactIntegrity.IsExpectedAssetName("NEXRP-Portable.zip", ".exe"));
            Assert.IsFalse(UpdateArtifactIntegrity.IsExpectedAssetName("../../payload.exe", ".exe"));
            Assert.IsFalse(UpdateArtifactIntegrity.IsExpectedAssetName("payload.zip.exe", ".zip"));
            Assert.IsFalse(UpdateArtifactIntegrity.IsExpectedAssetName(".exe", ".exe"));
        }

        [TestMethod]
        public void DownloadUrls_RequireTheNexrpcReleasePathAndApprovedHttpsHosts()
        {
            Assert.IsTrue(UpdateArtifactIntegrity.IsAllowedReleaseDownloadUri(
                new Uri("https://github.com/ayoItzzseb/NEXRPC/releases/download/v1.0/NEXRP-Setup.exe")));
            Assert.IsFalse(UpdateArtifactIntegrity.IsAllowedReleaseDownloadUri(
                new Uri("http://github.com/ayoItzzseb/NEXRPC/releases/download/v1.0/NEXRP-Setup.exe")));
            Assert.IsFalse(UpdateArtifactIntegrity.IsAllowedReleaseDownloadUri(
                new Uri("https://github.com/maximmax42/Discord-CustomRP/releases/download/v1.0/CustomRP.exe")));
            Assert.IsFalse(UpdateArtifactIntegrity.IsAllowedReleaseDownloadUri(
                new Uri("https://github.com.evil.test/ayoItzzseb/NEXRPC/releases/download/v1.0/NEXRP.exe")));
            Assert.IsFalse(UpdateArtifactIntegrity.IsAllowedReleaseDownloadUri(
                new Uri("https://user@github.com/ayoItzzseb/NEXRPC/releases/download/v1.0/NEXRP.exe")));
            Assert.IsFalse(UpdateArtifactIntegrity.IsAllowedReleaseDownloadUri(
                new Uri("https://github.com:444/ayoItzzseb/NEXRPC/releases/download/v1.0/NEXRP.exe")));

            Assert.IsTrue(UpdateArtifactIntegrity.IsAllowedRedirectUri(
                new Uri("https://release-assets.githubusercontent.com/download/asset")));
            Assert.IsFalse(UpdateArtifactIntegrity.IsAllowedRedirectUri(
                new Uri("https://release-assets.githubusercontent.com.evil.test/download/asset")));
            Assert.IsFalse(UpdateArtifactIntegrity.IsAllowedRedirectUri(
                new Uri("http://release-assets.githubusercontent.com/download/asset")));
            Assert.IsFalse(UpdateArtifactIntegrity.IsAllowedRedirectUri(
                new Uri("https://release-assets.githubusercontent.com:444/download/asset")));
        }

        [TestMethod]
        public async Task UpdaterRequests_HonorPreCanceledTokensBeforeNetworkActivity()
        {
            using (var cancellation = new CancellationTokenSource())
            {
                cancellation.Cancel();

                await Assert.ThrowsExceptionAsync<OperationCanceledException>(
                    () => UpdateArtifactDownloader.GetAssetDigestAsync(1, cancellation.Token));
                await Assert.ThrowsExceptionAsync<OperationCanceledException>(
                    () => UpdateArtifactDownloader.DownloadAndVerifyAsync(
                        null, null, 0, ".invalid", null, cancellation.Token));
            }
        }

        [TestMethod]
        public void AuthenticodeVerifier_RejectsUnsignedTestAssembly()
        {
            string testAssembly = typeof(UpdateArtifactIntegrityTests).Assembly.Location;
            Assert.IsFalse(AuthenticodeVerifier.IsTrustedSigned(testAssembly));
            Assert.IsFalse(AuthenticodeVerifier.IsTrustedSigned(testAssembly + ".missing"));
        }
    }
}
