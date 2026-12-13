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

namespace DemaConsulting.SbomMark.Tests.Generation;

/// <summary>
///     Unit tests of the <c>DetectorSelection</c> class: the choice of the detectors that run, from the names of the
///     options and the plugins.
/// </summary>
public class DetectorSelectionTests
{
    /// <summary>
    ///     An assets file binding: the evidence that makes the restore graph run by default.
    /// </summary>
    private static readonly IReadOnlyList<SbomAssetsBinding> Bound =
        [new SbomAssetsBinding { Path = "project.assets.json", TargetFrameworks = ["net10.0"] }];

    /// <summary>
    ///     Proves that no selection runs the standard detectors and every plugin, standard detectors first.
    /// </summary>
    [Fact]
    public void DetectorSelection_Select_NoNames_StandardThenAllPlugins()
    {
        // Arrange
        var diagnostics = new DiagnosticList();
        var options = new SbomGenerationOptions { Assets = Bound, DetectorPlugins = [new ScriptedDetector("alpha"), new ScriptedDetector("beta")] };

        // Act
        var selected = DetectorSelection.Select(options, diagnostics);

        // Assert
        Assert.Equal(["project-assets", "embedded-sbom", "alpha", "beta"], selected.Select(d => d.Name));
        Assert.Empty(diagnostics.ToList());
    }

    /// <summary>
    ///     Proves the default set of a run without an assets file (decision D34): the restore graph is skipped with the
    ///     information SBM3034, the nuspec detector runs in its place, and the embedded SBOMs are read.
    /// </summary>
    [Fact]
    public void DetectorSelection_Select_NoAssetsFile_NuspecReplacesRestoreGraphWithInformation()
    {
        // Arrange
        var diagnostics = new DiagnosticList();

        // Act
        var selected = DetectorSelection.Select(new SbomGenerationOptions(), diagnostics);

        // Assert
        Assert.Equal(["nuspec", "embedded-sbom"], selected.Select(d => d.Name));
        var finding = Assert.Single(diagnostics.ToList());
        Assert.Equal("SBM3034", finding.Code);
        Assert.Equal(SbomSeverity.Info, finding.Severity);
        Assert.Contains("project-assets", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the nuspec detector does not run by default next to an assets file, but runs when it is named,
    ///     and that naming the restore graph without an assets file is not an information (the engine fails it).
    /// </summary>
    [Fact]
    public void DetectorSelection_Select_NuspecNamed_RunsAlsoNextToAssetsFile()
    {
        // Arrange
        var diagnostics = new DiagnosticList();

        // Act
        var named = DetectorSelection.Select(new SbomGenerationOptions { Assets = Bound, Detectors = ["nuspec", "project-assets"] }, diagnostics);
        var explicitGraph = DetectorSelection.Select(new SbomGenerationOptions { Detectors = ["project-assets"] }, diagnostics);

        // Assert
        Assert.Equal(["project-assets", "nuspec"], named.Select(d => d.Name));
        Assert.Equal(["project-assets"], explicitGraph.Select(d => d.Name));
        Assert.Empty(diagnostics.ToList());
    }

    /// <summary>
    ///     Proves that naming detectors restricts the set, ignoring letter case, and keeps the order of precedence.
    /// </summary>
    [Fact]
    public void DetectorSelection_Select_NamedPlugin_RunsOnlyTheNamedDetectors()
    {
        // Arrange
        var diagnostics = new DiagnosticList();
        var options = new SbomGenerationOptions
        {
            Detectors = ["BETA", " "],
            DetectorPlugins = [new ScriptedDetector("alpha"), new ScriptedDetector("beta")],
        };

        // Act
        var selected = DetectorSelection.Select(options, diagnostics);

        // Assert: the restore graph is not selected, so it does not run
        Assert.Equal(["beta"], selected.Select(d => d.Name));
        Assert.Empty(diagnostics.ToList());
    }

    /// <summary>
    ///     Proves that a name that no detector has is the error SBM3024 and that the standard names are listed.
    /// </summary>
    [Fact]
    public void DetectorSelection_Select_UnknownName_ReportsSbm3024()
    {
        // Arrange
        var diagnostics = new DiagnosticList();

        // Act
        DetectorSelection.Select(new SbomGenerationOptions { Detectors = ["nope"] }, diagnostics);

        // Assert
        var finding = Assert.Single(diagnostics.ToList());
        Assert.Equal("SBM3024", finding.Code);
        Assert.Equal(SbomSeverity.Error, finding.Severity);
        Assert.Contains("nope", finding.Message, StringComparison.Ordinal);
        Assert.Contains("project-assets, packages-config, nuspec, embedded-sbom", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an invalid, duplicate or standard plugin name is the error SBM3024 and that the plugin is not
    ///     run.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("has space")]
    [InlineData("a,b")]
    [InlineData("-leading")]
    [InlineData("PROJECT-ASSETS")]
    [InlineData("Embedded-SBOM")]
    public void DetectorSelection_Select_BadPluginName_ReportsSbm3024(string name)
    {
        // Arrange
        var diagnostics = new DiagnosticList();

        // Act
        var selected = DetectorSelection.Select(new SbomGenerationOptions { Assets = Bound, DetectorPlugins = [new ScriptedDetector(name)] }, diagnostics);

        // Assert
        Assert.Equal(["project-assets", "embedded-sbom"], selected.Select(d => d.Name));
        Assert.Equal("SBM3024", Assert.Single(diagnostics.ToList()).Code);
    }

    /// <summary>
    ///     Proves that two plugins with one name (ignoring letter case) are the error SBM3024.
    /// </summary>
    [Fact]
    public void DetectorSelection_Select_DuplicatePluginName_ReportsSbm3024()
    {
        // Arrange
        var diagnostics = new DiagnosticList();
        var options = new SbomGenerationOptions { Assets = Bound, DetectorPlugins = [new ScriptedDetector("same"), new ScriptedDetector("SAME")] };

        // Act
        var selected = DetectorSelection.Select(options, diagnostics);

        // Assert
        Assert.Equal(["project-assets", "embedded-sbom", "same"], selected.Select(d => d.Name));
        Assert.Equal("SBM3024", Assert.Single(diagnostics.ToList()).Code);
    }

    /// <summary>
    ///     Proves that the standard detector of the embedded SBOMs can be named alone or with the restore graph, and that
    ///     it is a detector that runs after the classification.
    /// </summary>
    [Fact]
    public void DetectorSelection_Select_EmbeddedSbomNamed_RunsAfterTheClassification()
    {
        // Arrange
        var diagnostics = new DiagnosticList();

        // Act
        var selected = DetectorSelection.Select(new SbomGenerationOptions { Detectors = ["EMBEDDED-SBOM"] }, diagnostics);

        // Assert: only the embedded SBOM detector, which merges after the dependencies are classified
        var detector = Assert.Single(selected);
        Assert.Equal("embedded-sbom", detector.Name);
        Assert.IsType<IPostClassificationDetector>(detector, exactMatch: false);
        Assert.Empty(diagnostics.ToList());
    }

    /// <summary>
    ///     A plugin whose name is valid the first time that it is read and throws afterwards.
    /// </summary>
    private sealed class OneShotNameDetector : ISbomDetector
    {
        /// <summary>The number of times that the name was read.</summary>
        private int _reads;

        /// <inheritdoc />
        public string Name => ++_reads == 1 ? "one-shot" : throw new InvalidOperationException("The name was read twice.");

        /// <inheritdoc />
        public SbomDetection Detect(SbomDetectionContext context) => new();
    }

    /// <summary>
    ///     Proves that the name of a plugin is read once, validated, and then kept: a getter that fails or changes on the
    ///     second access cannot change the provenance name or escape as an internal error.
    /// </summary>
    [Fact]
    public void DetectorSelection_Select_PluginNameReadOnce_ValidatedNameIsKept()
    {
        // Arrange
        var diagnostics = new DiagnosticList();
        var options = new SbomGenerationOptions { Assets = Bound, DetectorPlugins = [new OneShotNameDetector()] };

        // Act
        var selected = DetectorSelection.Select(options, diagnostics);

        // Assert: the name can be asked for again, and is the validated one
        var plugin = selected.Single(d => d.Name == "one-shot");
        Assert.Equal("one-shot", plugin.Name);
        Assert.Equal("one-shot", plugin.Name);
        Assert.Empty(diagnostics.ToList());
    }
    /// <summary>
    ///     Proves the rule of a valid detector name.
    /// </summary>
    [Theory]
    [InlineData("project-assets", true)]
    [InlineData("a", true)]
    [InlineData("Vendor.List_2", true)]
    [InlineData("", false)]
    [InlineData(null, false)]
    [InlineData("_x", false)]
    [InlineData("x y", false)]
    [InlineData("x,y", false)]
    public void DetectorSelection_IsValidName_Names_FollowTheRule(string? name, bool expected)
    {
        Assert.Equal(expected, DetectorSelection.IsValidName(name));
    }

    /// <summary>
    ///     Proves that the <c>packages-config</c> detector runs by default exactly when a file is named, before the
    ///     nuspec detector, for a package and for a folder (decision D35), and that a folder reads embedded SBOMs only
    ///     for the packages that a list names.
    /// </summary>
    [Fact]
    public void DetectorSelection_Select_PackagesConfigNamed_RunsForPackageAndFolder()
    {
        // Arrange
        var named = new SbomGenerationOptions { PackagesConfigs = ["packages.config"] };

        // Act
        var package = DetectorSelection.Select(named, new DiagnosticList());
        var folder = DetectorSelection.Select(named, new DiagnosticList(), folder: true);
        var plainFolder = DetectorSelection.Select(new SbomGenerationOptions(), new DiagnosticList(), folder: true);

        // Assert
        Assert.Equal(["packages-config", "nuspec", "embedded-sbom"], package.Select(d => d.Name));
        Assert.Equal(["packages-config", "embedded-sbom"], folder.Select(d => d.Name));
        Assert.Empty(plainFolder);
    }

    /// <summary>
    ///     Proves that a folder or an installer with a named assets file runs the restore graph by default, with the
    ///     embedded SBOM detector, and that the restore graph named for a folder runs with an assets file (decision D45).
    /// </summary>
    [Fact]
    public void DetectorSelection_Select_FolderWithAssets_RunsRestoreGraph()
    {
        // Arrange
        var assets = new SbomAssetsBinding { Path = "obj/project.assets.json" };
        var diagnostics = new DiagnosticList();

        // Act
        var byDefault = DetectorSelection.Select(new SbomGenerationOptions { Assets = [assets] }, diagnostics, folder: true);
        var named = DetectorSelection.Select(new SbomGenerationOptions { Assets = [assets], Detectors = ["project-assets", "nuspec"] }, diagnostics, folder: true);

        // Assert: no nuspec for a folder, and only that one is ignored
        Assert.Equal(["project-assets", "embedded-sbom"], byDefault.Select(d => d.Name));
        Assert.Equal(["project-assets"], named.Select(d => d.Name));
        var warning = Assert.Single(diagnostics.ToList());
        Assert.Equal("SBM3028", warning.Code);
        Assert.Contains("nuspec", warning.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a named detector that cannot apply is ignored with the warning SBM3028 and nothing else: the
    ///     nuspec detector for a folder, the restore graph for a folder without an assets file, and
    ///     <c>packages-config</c> without a file; the restore graph of a package without an assets file stays the error
    ///     of the engine.
    /// </summary>
    [Fact]
    public void DetectorSelection_Select_NamedDetectorThatCannotApply_IgnoredWithSbm3028()
    {
        // Arrange
        var folderDiagnostics = new DiagnosticList();
        var packageDiagnostics = new DiagnosticList();

        // Act
        var folder = DetectorSelection.Select(
            new SbomGenerationOptions { Detectors = ["project-assets", "nuspec", "packages-config"] },
            folderDiagnostics,
            folder: true);
        var package = DetectorSelection.Select(new SbomGenerationOptions { Detectors = ["project-assets", "packages-config"] }, packageDiagnostics);

        // Assert
        Assert.Empty(folder);
        Assert.Contains("3 occurrence", Assert.Single(folderDiagnostics.ToList()).Message, StringComparison.Ordinal);
        Assert.Equal(["project-assets"], package.Select(d => d.Name));
        Assert.Equal("SBM3028", Assert.Single(packageDiagnostics.ToList()).Code);
    }
}
