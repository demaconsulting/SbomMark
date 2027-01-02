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

using DemaConsulting.SbomMark.Tests.Corpus;
using DemaConsulting.SbomMark.Tests.Generation;

namespace DemaConsulting.SbomMark.Tests.Api;

/// <summary>
///     Subsystem tests of the Api subsystem for conformance waivers (issue 101): the waivers of the generation options
///     and of a decoration, the generation result, and the check of the SBOM that was written.
/// </summary>
/// <remarks>
///     The fixture package has, with the default BSI profile, SBM7203 for <c>Declared.Transitive</c> and SBM7207 for
///     <c>Declared.Pkg</c> and <c>Declared.Transitive</c>. The fixed timestamp of the scenarios is 2026-01-02 03:04:05 UTC.
/// </remarks>
public class ApiSubsystemWaiverTests
{
    /// <summary>
    ///     The profile that the fixture package has findings for.
    /// </summary>
    private const string Bsi = "bsi-tr-03183-2";

    /// <summary>
    ///     The NTIA profile, which a check of an SPDX document evaluates too.
    /// </summary>
    private const string Ntia = "ntia-2021";

    /// <summary>
    ///     Creates the generation options of the fixture package.
    /// </summary>
    /// <param name="fixture">The fixture.</param>
    /// <param name="waivers">The waivers of the options.</param>
    /// <param name="decoration">A decoration, or null.</param>
    /// <param name="timestamp">The timestamp of the SBOM.</param>
    /// <param name="profile">The conformance profile.</param>
    /// <returns>The options.</returns>
    private static SbomGenerationOptions Options(
        PackageFixture fixture,
        IReadOnlyList<SbomWaiver> waivers,
        SbomDecoration? decoration = null,
        string timestamp = GenerationScenarios.Timestamp,
        string profile = Bsi)
    {
        var (package, assets) = GenerationScenarios.DeclaredDependencies(fixture);
        return new SbomGenerationOptions
        {
            PackagePath = package,
            PackageFolders = [fixture.Packages],
            Assets = [new SbomAssetsBinding { Path = assets, TargetFrameworks = ["net10.0"] }],
            Timestamp = timestamp,
            ConformanceProfiles = [profile],
            Waivers = waivers,
            Decoration = decoration,
        };
    }

    /// <summary>
    ///     Creates a waiver of SBM7001 (no supplier).
    /// </summary>
    /// <param name="component">The component text.</param>
    /// <param name="until">The expiry date, or null.</param>
    /// <returns>The waiver.</returns>
    private static SbomWaiver Supplier(string component, string? until = null) => new()
    {
        Rule = "SBM7001",
        Component = component,
        Reason = "The supplier is unknown.",
        ReviewedBy = "build-team",
        Until = until,
    };

    /// <summary>
    ///     Creates a waiver of SBM7207 (no distribution license).
    /// </summary>
    /// <param name="component">The component text.</param>
    /// <param name="until">The expiry date, or null.</param>
    /// <returns>The waiver.</returns>
    private static SbomWaiver License(string component, string? until = null) => new()
    {
        Rule = "SBM7207",
        Component = component,
        Reason = "The license is reviewed elsewhere.",
        ReviewedBy = "build-team",
        Until = until,
    };

    /// <summary>
    ///     Proves that the waivers of the options are applied to the components they name (by name and by package URL),
    ///     that a waived finding leaves the summary and the diagnostics and is listed as waived, and that the counts do not
    ///     include it.
    /// </summary>
    [Fact]
    public void ApiSubsystem_Generate_WaiversOption_WaivedFindingsListedAndNotCounted()
    {
        // Arrange: waive the finding of SBM7207 for both components, by name and by package URL
        using var fixture = new PackageFixture();
        var options = Options(fixture, [License("Declared.Pkg"), License("purl:pkg:nuget/Declared.Transitive@2.0.0")]);

        // Act
        var result = SbomGenerator.Generate(options);

        // Assert: only the finding of SBM7203 is left, with the waived components listed by name
        var profile = Assert.Single(result.Conformance.Profiles);
        Assert.Equal(["SBM7203"], profile.Findings.Select(f => f.Code));
        Assert.Equal((0, 1), (profile.Errors, profile.Warnings));
        Assert.Equal(["Declared.Pkg", "Declared.Transitive"], profile.Waived.Select(w => w.Component));
        Assert.All(profile.Waived, w => Assert.Equal(("SBM7207", SbomSeverity.Warning, "build-team"), (w.Code, w.Severity, w.ReviewedBy)));
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == "SBM7207");
    }

    /// <summary>
    ///     Proves that the expiry is compared with the timestamp of the SBOM: the waiver holds on the day it names and
    ///     expires the day after, and a date that is long before the wall clock but after the timestamp still holds.
    /// </summary>
    [Fact]
    public void ApiSubsystem_Generate_WaiverUntil_ComparedWithTheSbomTimestamp()
    {
        // Arrange: the SBOM is created on 2026-01-02
        using var fixture = new PackageFixture();

        // Act
        var onTheDay = SbomGenerator.Generate(Options(fixture, [License("Declared.Pkg", "2026-01-02")]));
        var dayBefore = SbomGenerator.Generate(Options(fixture, [License("Declared.Pkg", "2026-01-01")]));
        var pastTheWallClock = SbomGenerator.Generate(Options(fixture, [License("Declared.Pkg", "2026-06-30")]));

        // Assert: on the day the waiver holds, a day later it has expired and the finding returns with SBM7313
        Assert.Single(onTheDay.Conformance.Profiles[0].Waived);
        Assert.Contains("1 affected (Declared.Transitive)", Assert.Single(onTheDay.Diagnostics, d => d.Code == "SBM7207").Message, StringComparison.Ordinal);
        Assert.Empty(dayBefore.Conformance.Profiles[0].Waived);
        var expired = Assert.Single(dayBefore.Diagnostics, d => d.Code == "SBM7313");
        Assert.Contains("expired on 2026-01-01 (SBOM created 2026-01-02)", expired.Message, StringComparison.Ordinal);
        Assert.Contains("2 affected", Assert.Single(dayBefore.Diagnostics, d => d.Code == "SBM7207").Message, StringComparison.Ordinal);
        Assert.Single(pastTheWallClock.Conformance.Profiles[0].Waived);
        Assert.DoesNotContain(pastTheWallClock.Diagnostics, d => d.Code == "SBM7313");
    }

    /// <summary>
    ///     Proves that a waiver that matches no finding is reported as stale (SBM7312) by the generation run.
    /// </summary>
    [Fact]
    public void ApiSubsystem_Generate_WaiverWithoutFinding_Sbm7312()
    {
        // Arrange: the subject has a supplier, so the waiver of the BSI supplier rule has nothing to accept
        using var fixture = new PackageFixture();
        var stale = new SbomWaiver { Rule = "SBM7205", Component = "subject", Reason = "not needed any more" };

        // Act
        var result = SbomGenerator.Generate(Options(fixture, [stale]));

        // Assert: the warning is in the diagnostics and in the findings of the profile of the rule
        var warning = Assert.Single(result.Diagnostics, d => d.Code == "SBM7312");
        Assert.Contains("SBM7205 for 'Fixture.Lib'", warning.Message, StringComparison.Ordinal);
        Assert.Contains(warning, result.Conformance.Profiles[0].Findings);
        Assert.Equal(SbomSeverity.Warning, warning.Severity);
    }

    /// <summary>
    ///     Proves that a waiver of a decoration and a waiver of the options are both applied, and that the same rule for
    ///     the same component from both is SBM4006.
    /// </summary>
    [Fact]
    public void ApiSubsystem_Generate_WaiverInDecorationAndOptions_BothAppliedDuplicateIsSbm4006()
    {
        // Arrange: a decoration that waives SBM7207 for one component by package URL
        using var fixture = new PackageFixture();
        var decoration = SbomDecoration.Parse(
            "schema: sbommark-decoration/1\nwaivers:\n" +
            "  - { rule: SBM7207, component: \"purl:pkg:nuget/Declared.Pkg@1.0.0\", reason: \"decoration\", reviewed-by: me }\n",
            "test.yaml",
            null);

        // Act
        var both = SbomGenerator.Generate(Options(fixture, [License("Declared.Transitive")], decoration));
        var duplicate = Assert.Throws<SbomException>(() => SbomGenerator.Generate(Options(fixture, [License("Declared.Pkg")], decoration)));

        // Assert: one component waived by each, and the duplicate is an error
        var waived = both.Conformance.Profiles[0].Waived.Where(w => w.Code == "SBM7207").ToList();
        Assert.Equal(["Declared.Pkg:decoration", "Declared.Transitive:The license is reviewed elsewhere."], waived.Select(w => w.Component + ":" + w.Reason));
        Assert.Equal("SBM4006", Assert.Single(duplicate.Diagnostics).Code);
    }

    /// <summary>
    ///     Proves that an invalid waiver stops the run before anything is read (the package does not exist and is not
    ///     reported), and that a component that is not found is SBM4005.
    /// </summary>
    [Fact]
    public void ApiSubsystem_Generate_InvalidWaiver_ThrownBeforeAnythingIsRead()
    {
        // Arrange: an invalid waiver for a package that does not exist, and a valid waiver for a missing component
        using var fixture = new PackageFixture();
        var missingPackage = new SbomGenerationOptions
        {
            PackagePath = Path.Join(fixture.Packages, "missing.nupkg"),
            Waivers = [new SbomWaiver { Rule = "SBM7006", Component = "subject", Reason = "r" }],
        };

        // Act
        var invalid = Assert.Throws<SbomException>(() => SbomGenerator.Generate(missingPackage));
        var notFound = Assert.Throws<SbomException>(() => SbomGenerator.Generate(Options(fixture, [License("No.Such.Package")])));

        // Assert
        Assert.Equal("SBM4009", Assert.Single(invalid.Diagnostics).Code);
        Assert.Equal("SBM4005", Assert.Single(notFound.Diagnostics).Code);
    }

    /// <summary>
    ///     Proves that the waivers of the options are a snapshot and that a null list is rejected.
    /// </summary>
    [Fact]
    public void ApiSubsystem_Options_Waivers_SnapshotAndNull()
    {
        // Arrange
        var waivers = new List<SbomWaiver> { License("Declared.Pkg") };
        var options = new SbomGenerationOptions { Waivers = waivers };

        // Act
        waivers.Clear();

        // Assert
        Assert.Single(options.Waivers);
        Assert.Empty(new SbomGenerationOptions().Waivers);
        Assert.Throws<ArgumentNullException>(() => new SbomGenerationOptions { Waivers = null! });
    }

    /// <summary>
    ///     Proves that the same inputs and timestamp give byte-identical documents with waivers, in both formats, so that a
    ///     waiver does not make generation depend on the time of the run.
    /// </summary>
    [Fact]
    public void ApiSubsystem_Generate_WithWaivers_ByteIdenticalForTheSameInputs()
    {
        // Arrange
        using var fixture = new PackageFixture();
        var waivers = new[] { License("Declared.Pkg", "2026-06-30"), License("Declared.Transitive") };

        // Act
        var first = SbomGenerator.Generate(Options(fixture, waivers));
        var second = SbomGenerator.Generate(Options(fixture, waivers));

        // Assert
        foreach (var format in new[] { SbomFormat.CycloneDx, SbomFormat.Spdx })
        {
            Assert.Equal(TestSupport.Save(first.Document, format).Bytes, TestSupport.Save(second.Document, format).Bytes);
        }
    }

    /// <summary>
    ///     Proves the asymmetry of generate and check: the waivers that a generation run recorded are written to the SBOM
    ///     in both formats, but a check of the written file does not apply them (it lists them as recorded, the findings
    ///     stay, and no stale or expired warning appears), while a check that is given the same waivers gives the waived
    ///     findings and the waiver findings that the generation run gave, for the waived, the expired and the stale case.
    /// </summary>
    /// <param name="format">The format that is written and read.</param>
    /// <param name="until">The expiry date of one waiver; valid at the timestamp of the SBOM or one day before it.</param>
    [Theory]
    [InlineData(SbomFormat.CycloneDx, "2026-06-30")]
    [InlineData(SbomFormat.Spdx, "2026-06-30")]
    [InlineData(SbomFormat.CycloneDx, "2026-01-01")]
    [InlineData(SbomFormat.Spdx, "2026-01-01")]
    public void ApiSubsystem_Generate_ThenCheckOfTheWrittenSbom_RecordedNotAppliedAndSameWaiversAgree(SbomFormat format, string until)
    {
        // Arrange: a decoration that makes the supplier of both packages unknown (NTIA SBM7001, which a check of SPDX
        // evaluates too), a waiver with an expiry (valid or expired at the timestamp of the SBOM), one without, and a
        // stale one for the subject, which has a supplier
        using var fixture = new PackageFixture();
        var decoration = SbomDecoration.Parse(
            "schema: sbommark-decoration/1\noverrides:\n  - { match: { name: \"Declared.*\" }, supplier: unknown }\n",
            "test.yaml",
            null);
        IReadOnlyList<SbomWaiver> waivers = [Supplier("Declared.Pkg", until), Supplier("Declared.Transitive"), Supplier("subject")];
        var result = SbomGenerator.Generate(Options(fixture, waivers, decoration, profile: Ntia));
        var loaded = TestSupport.Load(TestSupport.Save(result.Document, format).Bytes);

        // Act: check the written SBOM as it is, and with the waivers of the generation (the decoration overrides are not
        // applied by a check, and are in the SBOM already)
        var asWritten = loaded.CheckDetailed(new SbomCheckOptions { Profiles = [Ntia] });
        var withWaivers = loaded.CheckDetailed(new SbomCheckOptions { Profiles = [Ntia], Waivers = waivers });

        // Assert: the generation run applied what it recorded and has nothing that is only recorded
        Assert.Empty(result.Conformance.RecordedWaivers);

        // Assert: the check as written applies nothing: both gaps stay, no stale or expired warning, three records listed
        Assert.Empty(asWritten.Waived);
        Assert.Contains("2 affected (Declared.Pkg, Declared.Transitive)", Assert.Single(asWritten.Findings, f => f.Code == "SBM7001").Message, StringComparison.Ordinal);
        Assert.DoesNotContain(asWritten.Findings, f => f.Code is "SBM7312" or "SBM7313");
        Assert.Equal(
            ["Declared.Pkg", "Declared.Transitive", "Fixture.Lib"],
            asWritten.RecordedWaivers.Select(r => r.Component).Order(StringComparer.Ordinal));
        Assert.Equal(until, asWritten.RecordedWaivers.Single(r => r.Component == "Declared.Pkg").Until);

        // Assert: with the same waivers, the same waived findings, and the same findings about the rule and its waivers
        var profile = result.Conformance.Profiles[0];
        Assert.Equal(
            profile.Waived.Select(w => (w.Code, w.Severity, w.Message, w.Clause, w.Component, w.Reason, w.ReviewedBy, w.Until)),
            withWaivers.Waived.Select(w => (w.Code, w.Severity, w.Message, w.Clause, w.Component, w.Reason, w.ReviewedBy, w.Until)));
        Assert.Equal(
            profile.Findings.Where(f => f.Code is "SBM7001" or "SBM7312" or "SBM7313").Select(f => f.Code + ":" + f.Message),
            withWaivers.Findings.Where(f => f.Code is "SBM7001" or "SBM7312" or "SBM7313").Select(f => f.Code + ":" + f.Message));
        Assert.Contains(withWaivers.Findings, f => f.Code == "SBM7312" && f.Message.Contains("'Fixture.Lib'", StringComparison.Ordinal));
        Assert.Equal(until == "2026-01-01", withWaivers.Findings.Any(f => f.Code == "SBM7313"));
        Assert.Equal(until == "2026-01-01" ? 1 : 2, withWaivers.Waived.Count);
        Assert.Empty(withWaivers.RecordedWaivers);
    }

    /// <summary>
    ///     Proves that a check that is given the decoration of the generation (its <c>waivers</c> list) gives the result of
    ///     the generation, in both formats, and that the id of a decoration component is found in the SBOM that the
    ///     generation wrote.
    /// </summary>
    /// <param name="format">The format that is written and read.</param>
    [Theory]
    [InlineData(SbomFormat.CycloneDx)]
    [InlineData(SbomFormat.Spdx)]
    public void ApiSubsystem_Generate_ThenCheckWithTheSameDecoration_Agree(SbomFormat format)
    {
        // Arrange: a decoration that adds a component without a supplier and waives it by its id, waives a package by its
        // package URL, and the subject by its name, and overrides the suppliers of the declared packages
        using var fixture = new PackageFixture();
        var decoration = SbomDecoration.Parse(
            """
            schema: sbommark-decoration/1
            components:
              - id: native
                name: Native.Core
                version: "1.0"
                kind: library
            overrides:
              - { match: { name: "Declared.*" }, supplier: unknown }
            waivers:
              - { rule: SBM7001, component: native, reason: "system library", reviewed-by: me }
              - { rule: SBM7001, component: "purl:pkg:nuget/Declared.Pkg@1.0.0", reason: "by purl" }
              - { rule: SBM7205, component: subject, reason: "stale on purpose" }
            """,
            "extras.decoration.yaml",
            null);
        var result = SbomGenerator.Generate(Options(fixture, [], decoration, profile: Ntia));
        var loaded = TestSupport.Load(TestSupport.Save(result.Document, format).Bytes);

        // Act
        var asWritten = loaded.CheckDetailed(new SbomCheckOptions { Profiles = [Ntia] });
        var withDecoration = loaded.CheckDetailed(new SbomCheckOptions { Profiles = [Ntia], Decorations = [decoration] });

        // Assert: as written, the records are only listed; with the decoration the result is the generation's
        Assert.Empty(asWritten.Waived);
        Assert.Equal(3, asWritten.RecordedWaivers.Count);
        var profile = result.Conformance.Profiles[0];
        Assert.Equal(["Declared.Pkg", "Native.Core"], profile.Waived.Select(w => w.Component).Order(StringComparer.Ordinal));
        Assert.Equal(
            profile.Waived.Select(w => (w.Code, w.Component, w.Reason, w.ReviewedBy, w.Until)),
            withDecoration.Waived.Select(w => (w.Code, w.Component, w.Reason, w.ReviewedBy, w.Until)));
        Assert.Equal(
            profile.Findings.Select(f => f.Code + ":" + f.Message).Where(m => m.StartsWith("SBM7001", StringComparison.Ordinal)),
            withDecoration.Findings.Select(f => f.Code + ":" + f.Message).Where(m => m.StartsWith("SBM7001", StringComparison.Ordinal)));
        Assert.Empty(withDecoration.RecordedWaivers);
    }
}
