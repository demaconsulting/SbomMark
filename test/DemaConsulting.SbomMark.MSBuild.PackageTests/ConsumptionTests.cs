// Copyright (c) DEMA Consulting
// 
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
// 
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
// 
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace DemaConsulting.SbomMark.MSBuild.PackageTests;

/// <summary>
///     Package tests of what happens to a package after the SBOMs are embedded: signing and verifying it, restoring it
///     in a consuming project, and packing it again.
/// </summary>
public class ConsumptionTests
{
    /// <summary>
    ///     The SBOM timestamp that the tests fix, so that the embedded bytes do not depend on the clock.
    /// </summary>
    private const string FixedTimestamp = "-p:SbomMarkTimestamp=2026-01-02T03:04:05Z";

    /// <summary>
    ///     The password of the throwaway signing certificate.
    /// </summary>
    private const string CertificatePassword = "sbommark-test";

    /// <summary>
    ///     Proves that a package with embedded SBOMs can be signed with the NuGet tooling, that the NuGet tooling reads
    ///     the signed package and finds its content hash intact, and that the SBOMs are still in it.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_ThenSignAndVerify_Succeeds()
    {
        // Arrange: a package with embedded SBOMs and a throwaway code-signing certificate
        using var workspace = PackageTestHarness.Prepare("Direct");
        workspace.Pack("SampleLib.csproj", FixedTimestamp).Succeeded();
        var package = workspace.OnlyPackage("SampleLib.*.nupkg");
        var certificate = CreateCertificate(workspace, out var fingerprint);

        // Act: sign, then verify
        FixtureWorkspace.Dotnet(
            workspace.Root,
            new Dictionary<string, string?>(),
            ["nuget", "sign", package, "--certificate-path", certificate, "--certificate-password", CertificatePassword]).Succeeded();
        var verify = FixtureWorkspace.Dotnet(workspace.Root, new Dictionary<string, string?>(), ["nuget", "verify", "--all", package]);

        // Assert: the package has a signature and still the SBOMs
        var entries = PackageTestHarness.EntryNames(package);
        Assert.Contains(".signature.p7s", entries);
        Assert.Contains(SbomJson.CycloneDxEntry, entries);
        Assert.Contains(SbomJson.SpdxEntry, entries);

        // Assert: NuGet read the signature and its content hash. The throwaway certificate is self-signed, so the only
        // failure that the verification may report is the untrusted root, never a broken package integrity
        Assert.Contains("Signature type: Author", verify.Output, StringComparison.Ordinal);
        Assert.Contains(fingerprint, verify.Output, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("NU3008", verify.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("NU3012", verify.Output, StringComparison.Ordinal);
        foreach (var line in verify.Output.Split('\n').Where(l => l.StartsWith("error", StringComparison.Ordinal)))
        {
            Assert.Contains("NU3018", line, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Proves that embedding into a package that was already signed is refused with SBM5007, which is why SbomMark
    ///     runs before signing, and that the signed package is left as it was.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_SignedPackage_ErrorSbm5007()
    {
        // Arrange: pack, then sign
        using var workspace = PackageTestHarness.Prepare("Direct");
        workspace.Pack("SampleLib.csproj", FixedTimestamp).Succeeded();
        var package = workspace.OnlyPackage("SampleLib.*.nupkg");
        var certificate = CreateCertificate(workspace, out _);
        FixtureWorkspace.Dotnet(
            workspace.Root,
            new Dictionary<string, string?>(),
            ["nuget", "sign", package, "--certificate-path", certificate, "--certificate-password", CertificatePassword]).Succeeded();
        var signed = File.ReadAllBytes(package);

        // Act: pack again with a changed input, so that the target runs on the signed package
        var result = workspace.Pack("SampleLib.csproj", "-p:SbomMarkTimestamp=2026-02-03T04:05:06Z");

        // Assert
        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("error SBM5007", result.Output, StringComparison.Ordinal);
        Assert.Equal(signed, File.ReadAllBytes(package));
    }

    /// <summary>
    ///     Proves that a package with embedded SBOMs installs and restores in a consuming project from a local feed,
    ///     that the consumer builds, and that NuGet extracts the SBOMs with the package.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_EmbeddedPackage_RestoresInConsumer()
    {
        // Arrange: pack the library with a version that no earlier run used, so that no cached copy can be restored
        var version = $"1.0.0-consumer.{Guid.NewGuid():N}";
        using var library = PackageTestHarness.Prepare("Direct");
        library.Pack("SampleLib.csproj", $"-p:Version={version}", FixedTimestamp).Succeeded();
        using var consumer = PackageTestHarness.Prepare("Consumer", library.PackageFolder);
        var project = consumer.PathOf("Consumer.csproj");
        File.WriteAllText(project, File.ReadAllText(project).Replace("Version=\"1.0.0\"", $"Version=\"{version}\"", StringComparison.Ordinal));

        // Act: restore and build the consumer
        FixtureWorkspace.Dotnet(consumer.Root, new Dictionary<string, string?>(), ["build", "Consumer.csproj", "--configuration", "Release"]).Succeeded();

        // Assert: the consumer got the library, and the package folder of NuGet holds the SBOMs next to it
        var installed = Path.Join(PackageTestHarness.SharedPackageCache, "SampleLib".ToLowerInvariant(), version.ToLowerInvariant());
        Assert.True(File.Exists(Path.Join(installed, "lib", "net10.0", "SampleLib.dll")));
        Assert.True(File.Exists(Path.Join(installed, "_manifest", "cyclonedx_1.6", "manifest.cdx.json")));
        Assert.True(File.Exists(Path.Join(installed, "_manifest", "spdx_2.3", "manifest.spdx.json")));
    }

    /// <summary>
    ///     Proves that packing the same project twice from scratch, with the same inputs and a fixed timestamp, gives
    ///     SBOMs with identical bytes.
    /// </summary>
    [Fact]
    public void SbomMarkMsbuild_Pack_RepackedFromScratch_IdenticalSbomBytes()
    {
        // Arrange: pack once and keep the SBOMs
        using var workspace = PackageTestHarness.Prepare("Direct");
        workspace.Pack("SampleLib.csproj", FixedTimestamp).Succeeded();
        var package = workspace.OnlyPackage("SampleLib.*.nupkg");
        var cyclonedx = PackageTestHarness.EntryBytes(package, SbomJson.CycloneDxEntry);
        var spdx = PackageTestHarness.EntryBytes(package, SbomJson.SpdxEntry);

        // Act: remove every build output and pack again
        Directory.Delete(workspace.PackageFolder, recursive: true);
        Directory.Delete(workspace.PathOf("bin"), recursive: true);
        Directory.Delete(workspace.PathOf("obj"), recursive: true);
        workspace.Pack("SampleLib.csproj", FixedTimestamp).Succeeded();

        // Assert
        var repacked = workspace.OnlyPackage("SampleLib.*.nupkg");
        Assert.Equal(cyclonedx, PackageTestHarness.EntryBytes(repacked, SbomJson.CycloneDxEntry));
        Assert.Equal(spdx, PackageTestHarness.EntryBytes(repacked, SbomJson.SpdxEntry));
    }

    /// <summary>
    ///     Creates a throwaway code-signing certificate.
    /// </summary>
    /// <param name="workspace">The workspace that receives the certificate file.</param>
    /// <param name="fingerprint">Receives the SHA-256 fingerprint of the certificate, in hexadecimal.</param>
    /// <returns>The path of the PFX file.</returns>
    private static string CreateCertificate(FixtureWorkspace workspace, out string fingerprint)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=SbomMark package test", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, critical: true));
        request.CertificateExtensions.Add(
            new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.3")], critical: true));
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, critical: true));
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        fingerprint = certificate.GetCertHashString(HashAlgorithmName.SHA256);
        var path = workspace.PathOf("signing.pfx");
        File.WriteAllBytes(path, certificate.Export(X509ContentType.Pfx, CertificatePassword));
        return path;
    }
}
