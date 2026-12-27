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

using DemaConsulting.SbomMark.Generation;
using DemaConsulting.SbomMark.Model;

namespace DemaConsulting.SbomMark.Tests.Generation;

/// <summary>
///     Unit tests of the <c>GenerationEngine</c> class: its input validation, timestamp choice and subject kind
///     parsing, called directly. The pipeline as a whole is tested by the Generation subsystem tests.
/// </summary>
public class GenerationEngineTests
{
    /// <summary>
    ///     Proves that the engine collects the input errors of a run before it reads any file: a missing package, an
    ///     invalid namespace base and an assets binding without a target framework are all reported.
    /// </summary>
    [Fact]
    public void GenerationEngine_Run_InvalidInputs_ThrowsEveryInputError()
    {
        // Arrange: options with a package that does not exist, an invalid namespace base and an unbound assets file
        var options = new SbomGenerationOptions
        {
            PackagePath = Path.Join(Path.GetTempPath(), "does-not-exist-" + Guid.NewGuid().ToString("N") + ".nupkg"),
            NamespaceBase = "ftp://example.org/spdx",
            Assets = [new SbomAssetsBinding { Path = "project.assets.json" }],
        };

        // Act: run the engine
        var exception = Assert.Throws<SbomException>(() => GenerationEngine.Run(options));

        // Assert: every input error is reported in one exception
        var codes = exception.Diagnostics.Select(d => d.Code).ToArray();
        Assert.Contains("SBM3007", codes);
        Assert.Contains("SBM3011", codes);
        Assert.Contains("SBM3002", codes);
    }

    /// <summary>
    ///     Proves the timestamp precedence of decision D7 for the explicit value and the deterministic value, the
    ///     truncation to whole seconds and the rejection of an invalid value with SBM3009.
    /// </summary>
    [Fact]
    public void GenerationEngine_ResolveTimestamp_ExplicitDeterministicAndInvalid_ChoosesByPrecedence()
    {
        // Act: resolve the explicit value over the deterministic one, a deterministic number, and an invalid value
        var explicitFirst = GenerationEngine.ResolveTimestamp(
            new SbomGenerationOptions { Timestamp = "2023-11-14T22:13:20.999Z", DeterministicTimestamp = "1700000001" },
            new DiagnosticList());
        var deterministic = GenerationEngine.ResolveTimestamp(
            new SbomGenerationOptions { DeterministicTimestamp = "1700000001" },
            new DiagnosticList());
        var diagnostics = new DiagnosticList();
        var invalid = GenerationEngine.ResolveTimestamp(new SbomGenerationOptions { Timestamp = "yesterday" }, diagnostics);

        // Assert: the explicit value wins and loses its fraction, the deterministic number is used, and the invalid
        // value reports SBM3009 and gives the epoch
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1700000000), explicitFirst);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1700000001), deterministic);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(0), invalid);
        Assert.Equal(["SBM3009"], diagnostics.ToList().Select(d => d.Code).ToArray());
    }

    /// <summary>
    ///     Proves that the subject kind accepts every kind name in any letter case with hyphens and underscores, gives
    ///     a library for no value, and rejects an unknown kind.
    /// </summary>
    [Fact]
    public void GenerationEngine_ParseKind_NamesAndUnknown_ParsesOrThrows()
    {
        // Act and assert: no value is a library, a kind name parses ignoring case, and an unknown name throws
        Assert.Equal(ComponentKind.Library, GenerationEngine.ParseKind(null));
        Assert.Equal(ComponentKind.Library, GenerationEngine.ParseKind("  "));
        Assert.Equal(ComponentKind.Application, GenerationEngine.ParseKind("APPLICATION"));
        Assert.Throws<ArgumentException>(() => GenerationEngine.ParseKind("not-a-kind"));
    }

    /// <summary>
    ///     Proves decision D76: a package whose nuspec declares the <c>DotnetTool</c> package type (in any letter case,
    ///     next to other package types) gets an application subject when the caller names no kind, and no property
    ///     records the inference.
    /// </summary>
    /// <param name="packageTypes">The <c>packageTypes</c> element.</param>
    [Theory]
    [InlineData("<packageTypes><packageType name=\"DotnetTool\" /></packageTypes>")]
    [InlineData("<packageTypes><packageType name=\"dotnetTool\" /></packageTypes>")]
    [InlineData("<packageTypes><packageType name=\"Template\" /><packageType name=\"DotnetTool\" /></packageTypes>")]
    public void GenerationEngine_Run_DotnetToolPackageType_SubjectIsApplication(string packageTypes)
    {
        // Arrange / Act: a package of the package type, and no kind from the caller
        var subject = RunSubject(packageTypes, subjectKind: null);

        // Assert
        Assert.Equal(ComponentKind.Application, subject.Kind);
        Assert.DoesNotContain(subject.Properties.Keys, key => key.Contains("kind", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    ///     Proves that a kind that the caller names wins over the package type, for any kind and in any letter case, and
    ///     that an unknown kind is still an argument error for a tool.
    /// </summary>
    [Fact]
    public void GenerationEngine_Run_DotnetToolPackageTypeWithExplicitKind_ExplicitWins()
    {
        // Arrange / Act / Assert: a library, a framework and a blank kind (which names none)
        const string tool = "<packageTypes><packageType name=\"DotnetTool\" /></packageTypes>";
        Assert.Equal(ComponentKind.Library, RunSubject(tool, "library").Kind);
        Assert.Equal(ComponentKind.Framework, RunSubject(tool, "FRAMEWORK").Kind);
        Assert.Equal(ComponentKind.Application, RunSubject(tool, "  ").Kind);
        Assert.Throws<ArgumentException>(() => RunSubject(tool, "gadget"));
    }

    /// <summary>
    ///     Proves that a package without the <c>DotnetTool</c> package type stays a library: a nuspec without package
    ///     types, with other package types, or with an empty element.
    /// </summary>
    /// <param name="packageTypes">The <c>packageTypes</c> element, or an empty string.</param>
    [Theory]
    [InlineData("")]
    [InlineData("<packageTypes />")]
    [InlineData("<packageTypes><packageType name=\"Dependency\" /></packageTypes>")]
    [InlineData("<packageTypes><packageType name=\"Template\" /><packageType name=\"MSBuildSdk\" /></packageTypes>")]
    public void GenerationEngine_Run_NoDotnetToolPackageType_SubjectStaysLibrary(string packageTypes)
    {
        // Arrange / Act / Assert: the library of every package before the inference, and an explicit application is kept
        Assert.Equal(ComponentKind.Library, RunSubject(packageTypes, subjectKind: null).Kind);
        Assert.Equal(ComponentKind.Application, RunSubject(packageTypes, "application").Kind);
    }

    /// <summary>
    ///     Proves that the namespace base must be an absolute http or https address without a query or a fragment, and
    ///     that empty text is cleaned to nothing.
    /// </summary>
    [Fact]
    public void GenerationEngine_IsValidNamespaceBase_AddressForms_AcceptsOnlyPlainHttpAddresses()
    {
        // Act and assert: plain http and https addresses are valid; other schemes, queries and fragments are not
        Assert.True(GenerationEngine.IsValidNamespaceBase("https://example.org/spdx"));
        Assert.True(GenerationEngine.IsValidNamespaceBase("http://example.org/spdx"));
        Assert.False(GenerationEngine.IsValidNamespaceBase("ftp://example.org/spdx"));
        Assert.False(GenerationEngine.IsValidNamespaceBase("https://example.org/spdx?x=1"));
        Assert.False(GenerationEngine.IsValidNamespaceBase("https://example.org/spdx#frag"));
        Assert.False(GenerationEngine.IsValidNamespaceBase("relative/path"));
        Assert.Equal("a b", GenerationEngine.Clean("  a b "));
        Assert.Null(GenerationEngine.Clean("   "));
    }

    /// <summary>
    ///     Proves that a package whose entries the zip reader cannot open (encrypted entries, which the zip reader of
    ///     .NET 11 refuses with <see cref="NotSupportedException"/>) is reported as an unreadable payload source (SBM3007)
    ///     instead of an internal error. The zip reader of .NET 10 ignores the encryption flag and reads such entries.
    /// </summary>
    [Fact]
    public void GenerationEngine_Run_UnreadableEntries_ReportsSbm3007()
    {
        // Arrange: a package whose entries are marked as encrypted
        using var fixture = new PackageFixture();
        var package = fixture.WriteNupkg(
            "encrypted.1.0.0.nupkg",
            PackageFixture.Nuspec("Encrypted", "1.0.0"),
            new Dictionary<string, byte[]> { ["lib/net10.0/Encrypted.dll"] = PackageFixture.Binary("encrypted") },
            "Encrypted.nuspec");
        Packaging.HostileArchive.MarkEncrypted(package);

        // Act
        var exception = Record.Exception(() => GenerationEngine.Run(new SbomGenerationOptions { PackagePath = package }));

        // Assert
#if NET11_0_OR_GREATER
        var diagnostic = Assert.Single(Assert.IsType<SbomException>(exception).Diagnostics, d => d.Code == "SBM3007");
        Assert.Contains("encrypted.1.0.0.nupkg", diagnostic.Message, StringComparison.Ordinal);
#else
        Assert.Null(exception);
#endif
    }

    /// <summary>
    ///     Generates the model of a package without an assets file and returns its subject.
    /// </summary>
    /// <param name="packageTypes">The <c>packageTypes</c> element of the nuspec, or an empty string.</param>
    /// <param name="subjectKind">The kind of the caller, or null.</param>
    /// <returns>The subject.</returns>
    private static Component RunSubject(string packageTypes, string? subjectKind)
    {
        using var fixture = new PackageFixture();
        var package = fixture.WriteNupkg(
            "tool.1.0.0.nupkg",
            PackageFixture.Nuspec("Sample.Tool", "1.0.0", "<authors>DEMA Consulting</authors>" + packageTypes),
            new Dictionary<string, byte[]> { ["tools/readme.txt"] = PackageFixture.Text("a tool") },
            "Sample.Tool.nuspec");
        var (model, _, _, _) = GenerationEngine.Run(new SbomGenerationOptions
        {
            PackagePath = package,
            SubjectKind = subjectKind,
            Timestamp = "2026-01-02T03:04:05Z",
        });
        return model.Components[Assert.Single(model.DescribedKeys)];
    }
}
