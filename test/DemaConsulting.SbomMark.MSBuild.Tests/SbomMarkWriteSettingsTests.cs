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

using Microsoft.Build.Utilities;

namespace DemaConsulting.SbomMark.MSBuild.Tests;

/// <summary>
///     Unit tests for the <see cref="SbomMarkWriteSettings"/> class.
/// </summary>
public class SbomMarkWriteSettingsTests
{
    /// <summary>
    ///     Proves that the conformance profiles, the decoration file and its variables map to the tool options, and that
    ///     a blank variable entry from an empty item list is dropped.
    /// </summary>
    [Fact]
    public void SbomMarkWriteSettings_BuildArguments_ConformanceAndDecoration_MapsToToolOptions()
    {
        // Arrange: the variable list starts with the empty property and ends with an item
        var task = new SbomMarkWriteSettings
        {
            Conformance = "bsi-tr-03183-2;ntia-2021",
            DecorationFile = "C:\\repo\\pandoc.decoration.yaml",
            DecorationVariables = ";pandoc-version=3.9;channel=stable"
        };

        // Act
        var arguments = task.BuildArguments();

        // Assert
        Assert.Equal(
            [
                "--conformance", "bsi-tr-03183-2;ntia-2021",
                "--decoration", "C:\\repo\\pandoc.decoration.yaml",
                "--variable", "pandoc-version=3.9",
                "--variable", "channel=stable"
            ],
            arguments);
    }

    /// <summary>
    ///     Proves that the include-excluded property of the conformance rules maps to its flag only when it is true, and
    ///     that a changed value changes the settings content, which is the input of the incremental build.
    /// </summary>
    [Theory]
    [InlineData("true", true)]
    [InlineData("TRUE", true)]
    [InlineData("false", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void SbomMarkWriteSettings_BuildArguments_ConformanceIncludeExcluded_AddsFlagOnlyWhenTrue(string? value, bool expected)
    {
        // Arrange
        var task = new SbomMarkWriteSettings { Conformance = "ntia-2021", ConformanceIncludeExcluded = value };

        // Act
        var arguments = task.BuildArguments();
        var content = task.BuildContent(null);
        task.ConformanceIncludeExcluded = expected ? "false" : "true";
        var changed = task.BuildContent(null);

        // Assert: the flag follows the conformance option, and the content differs between the two values
        Assert.Equal(expected ? ["--conformance", "ntia-2021", "--conformance-include-excluded"] : ["--conformance", "ntia-2021"], arguments);
        Assert.NotEqual(content, changed);
    }

    /// <summary>
    ///     Proves that the upstream conformance property (decision D69) maps to <c>--upstream-conformance</c> with its
    ///     value, and to nothing when it is empty, and that a changed value changes the settings content.
    /// </summary>
    [Theory]
    [InlineData("warn", true)]
    [InlineData("error", true)]
    [InlineData("ignore", true)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void SbomMarkWriteSettings_BuildArguments_UpstreamConformance_EmitsOptionOnlyWhenSet(string? value, bool expected)
    {
        // Arrange
        var task = new SbomMarkWriteSettings { Conformance = "ntia-2021", UpstreamConformance = value };

        // Act
        var arguments = task.BuildArguments();
        var content = task.BuildContent(null);
        task.UpstreamConformance = expected ? "other" : "error";
        var changed = task.BuildContent(null);

        // Assert
        Assert.Equal(expected ? ["--conformance", "ntia-2021", "--upstream-conformance", value!] : ["--conformance", "ntia-2021"], arguments);
        Assert.NotEqual(content, changed);
    }

    /// <summary>
    ///     Proves that the conformance output properties (decision D80) map to <c>--verbose</c> (only when <c>true</c>),
    ///     <c>--conformance-fail-on</c> and <c>--conformance-report</c> (as written, trimmed, and only when not blank),
    ///     that nothing is passed when they are not set, and that each changes the settings content.
    /// </summary>
    [Fact]
    public void SbomMarkWriteSettings_BuildArguments_ConformanceOutput_MapsToVerboseFailOnAndReport()
    {
        // Arrange: all three set, none set, and values that map to nothing
        var all = new SbomMarkWriteSettings
        {
            Conformance = "ntia-2021",
            ConformanceVerbose = "TRUE",
            ConformanceFailOn = " warning ",
            ConformanceReportFile = @" C:\reports\conformance.json ",
        };
        var none = new SbomMarkWriteSettings { Conformance = "ntia-2021" };
        var quiet = new SbomMarkWriteSettings { Conformance = "ntia-2021", ConformanceVerbose = "false", ConformanceFailOn = " ", ConformanceReportFile = "" };

        // Act
        var content = all.BuildContent(null);
        all.ConformanceFailOn = "error";
        var failOnChanged = all.BuildContent(null);
        all.ConformanceReportFile = "other.json";
        var reportChanged = all.BuildContent(null);
        all.ConformanceVerbose = "false";
        var verboseChanged = all.BuildContent(null);

        // Assert: the options follow the upstream conformance option, in a fixed order; unset or blank values pass nothing
        Assert.Equal(
            ["--conformance", "ntia-2021", "--verbose", "--conformance-fail-on", "warning", "--conformance-report", @"C:\reports\conformance.json"],
            new SbomMarkWriteSettings
            {
                Conformance = "ntia-2021",
                ConformanceVerbose = "TRUE",
                ConformanceFailOn = " warning ",
                ConformanceReportFile = @" C:\reports\conformance.json ",
            }.BuildArguments());
        Assert.Equal(["--conformance", "ntia-2021"], none.BuildArguments());
        Assert.Equal(["--conformance", "ntia-2021"], quiet.BuildArguments());
        Assert.Equal(4, new[] { content, failOnChanged, reportChanged, verboseChanged }.Distinct(StringComparer.Ordinal).Count());
    }

    /// <summary>
    ///     Proves that the <c>SbomMarkExcludePackage</c> items map to <c>--exclude-package</c>, once for each distinct id
    ///     in a fixed order that does not depend on the order of the items, that the implicit-package property maps to its
    ///     flag only when it is true, that nothing set gives no argument, and that a changed list changes the settings
    ///     content, which is the input of the incremental build (decision D75).
    /// </summary>
    [Fact]
    public void SbomMarkWriteSettings_BuildArguments_ExcludePackageItems_MapToRepeatedOptionAndFlag()
    {
        // Arrange: the ids in two orders, one repeated in another letter case, and an empty one
        var task = new SbomMarkWriteSettings
        {
            ExcludePackages = [new TaskItem("Microsoft.NETCore.Platforms"), new TaskItem("NETStandard.Library"), new TaskItem("netstandard.library"), new TaskItem(" ")],
            ExcludeImplicitPackages = "true",
        };
        var reversed = new SbomMarkWriteSettings
        {
            ExcludePackages = [new TaskItem("NETStandard.Library"), new TaskItem("Microsoft.NETCore.Platforms")],
            ExcludeImplicitPackages = "true",
        };

        // Act
        var arguments = task.BuildArguments();
        var content = task.BuildContent(null);
        task.ExcludePackages = [new TaskItem("Other.Package")];
        var changed = task.BuildContent(null);

        // Assert
        Assert.Equal(
            ["--exclude-package", "Microsoft.NETCore.Platforms", "--exclude-package", "NETStandard.Library", "--exclude-implicit-packages"],
            arguments);
        Assert.Equal(arguments, reversed.BuildArguments());
        Assert.NotEqual(content, changed);
        Assert.Empty(new SbomMarkWriteSettings { ExcludePackages = [], ExcludeImplicitPackages = "false" }.BuildArguments());
        Assert.Empty(new SbomMarkWriteSettings { ExcludeImplicitPackages = string.Empty }.BuildArguments());
    }

    /// <summary>
    ///     Proves that several decoration files and several variable files map to repeated options in their order, and
    ///     that the variable files come before the single variables (decision D37).
    /// </summary>
    [Fact]
    public void SbomMarkWriteSettings_BuildArguments_SeveralDecorationAndVariableFiles_RepeatedInOrder()
    {
        // Arrange
        var task = new SbomMarkWriteSettings
        {
            DecorationFile = "C:\\repo\\build-tools\\arm.yaml;C:\\repo\\product.yaml",
            VariableFile = "C:\\repo\\versions.json;;C:\\repo\\more.json",
            DecorationVariables = "channel=stable"
        };

        // Act
        var arguments = task.BuildArguments();

        // Assert
        Assert.Equal(
            [
                "--decoration", "C:\\repo\\build-tools\\arm.yaml",
                "--decoration", "C:\\repo\\product.yaml",
                "--variable-file", "C:\\repo\\versions.json",
                "--variable-file", "C:\\repo\\more.json",
                "--variable", "channel=stable"
            ],
            arguments);
    }

    /// <summary>
    ///     Proves that the <c>SbomMarkInputSbom</c> items map to <c>--input-sbom</c> with the full path and the role and
    ///     scope metadata that are set (decision D38).
    /// </summary>
    [Fact]
    public void SbomMarkWriteSettings_BuildArguments_InputSbomItems_MapToInputSbomOption()
    {
        // Arrange: one item with a role and a scope, one with a role only, one with neither
        var full = new Microsoft.Build.Utilities.TaskItem("tool.spdx.json");
        full.SetMetadata("Role", "build-tool");
        full.SetMetadata("Scope", "development");
        var roleOnly = new Microsoft.Build.Utilities.TaskItem("vendor.spdx.json");
        roleOnly.SetMetadata("Role", "contained");
        var plain = new Microsoft.Build.Utilities.TaskItem("other.cdx.json");
        var task = new SbomMarkWriteSettings { InputSboms = [full, roleOnly, plain] };

        // Act
        var arguments = task.BuildArguments();

        // Assert
        Assert.Equal(
            [
                "--input-sbom", Path.GetFullPath("tool.spdx.json") + ";role=build-tool;scope=development",
                "--input-sbom", Path.GetFullPath("vendor.spdx.json") + ";role=contained",
                "--input-sbom", Path.GetFullPath("other.cdx.json")
            ],
            arguments);
    }

    /// <summary>
    ///     Creates an <c>SbomMarkConclude</c> item.
    /// </summary>
    /// <param name="id">The package id.</param>
    /// <param name="version">The version metadata, or null.</param>
    /// <param name="license">The license metadata, or null.</param>
    /// <param name="reason">The reason metadata, or null.</param>
    /// <param name="declared">The declared metadata, or null.</param>
    /// <returns>The item.</returns>
    private static TaskItem ConcludeItem(string id, string? version, string? license, string? reason, string? declared = null)
    {
        var item = new TaskItem(id);
        foreach (var (name, value) in new[] { ("Version", version), ("Declared", declared), ("License", license), ("Reason", reason) })
        {
            if (value != null)
            {
                item.SetMetadata(name, value);
            }
        }

        return item;
    }

    /// <summary>
    ///     Proves that the <c>Version</c> range and the <c>Declared</c> metadata of an <c>SbomMarkConclude</c> item are
    ///     passed on as <c>version=</c> and <c>declared=</c> parts, percent-encoded like the other values (brackets,
    ///     comma and space of a range included), that an empty or white-space <c>Declared</c> adds no part, and that
    ///     a changed <c>Declared</c> changes the settings content (decision D55).
    /// </summary>
    [Fact]
    public void SbomMarkWriteSettings_BuildArguments_ConcludeItemWithRangeAndDeclared_PassedAsEncodedParts()
    {
        // Arrange
        var task = new SbomMarkWriteSettings
        {
            Conclusions =
            [
                ConcludeItem("YamlDotNet", "[18.0.0, 19.0.0)", "MIT", "Reviewed.", "MIT"),
                ConcludeItem("Example.Other", "1.0.0", "MIT", "Reviewed.", "Apache-2.0 OR MIT"),
                ConcludeItem("Example.Third", null, "MIT", "Reviewed.", "  "),
            ],
        };

        // Act
        var arguments = task.BuildArguments();
        var content = task.BuildContent(null);
        task.Conclusions = [ConcludeItem("YamlDotNet", "[18.0.0, 19.0.0)", "MIT", "Reviewed.", "Apache-2.0")];
        var changed = task.BuildContent(null);

        // Assert: the range keeps its text after the decoding, and the declared part sits between version and license
        Assert.Equal(6, arguments.Count);
        Assert.Equal("id=YamlDotNet&version=%5B18.0.0%2C%2019.0.0%29&declared=MIT&license=MIT&reason=Reviewed.", arguments[1]);
        Assert.Equal("[18.0.0, 19.0.0)", Uri.UnescapeDataString(arguments[1].Split('&')[1].Split('=')[1]));
        Assert.Equal("id=Example.Other&version=1.0.0&declared=Apache-2.0%20OR%20MIT&license=MIT&reason=Reviewed.", arguments[3]);
        Assert.Equal("id=Example.Third&license=MIT&reason=Reviewed.", arguments[5]);
        Assert.NotEqual(content, changed);
    }

    /// <summary>
    ///     Proves that each <c>SbomMarkConclude</c> item is one <c>--conclude-license</c> argument whose values are
    ///     percent-encoded, so that a reason with a semicolon, an ampersand, an equals sign, a percent sign and a line
    ///     break reaches the tool unchanged, and the version is left out when it is not set (decision D54).
    /// </summary>
    [Fact]
    public void SbomMarkWriteSettings_BuildArguments_ConcludeItems_OneEncodedArgumentEach()
    {
        // Arrange
        const string reason = "Checked a;b & c=d at 100%\r\nand more";
        var task = new SbomMarkWriteSettings
        {
            Conclusions =
            [
                ConcludeItem("Example.Library", "2.1.0", "MIT OR Apache-2.0", reason),
                ConcludeItem("Example.Other", null, "MIT", "Reviewed."),
            ],
        };

        // Act
        var arguments = task.BuildArguments();

        // Assert: two arguments, with no character that would split a line or an option in the values
        Assert.Equal(4, arguments.Count);
        Assert.Equal("--conclude-license", arguments[0]);
        Assert.Equal("--conclude-license", arguments[2]);
        Assert.DoesNotContain(';', arguments[1]);
        Assert.DoesNotContain(' ', arguments[1]);
        Assert.DoesNotContain('\n', arguments[1]);
        Assert.Equal(
            "id=Example.Library&version=2.1.0&license=MIT%20OR%20Apache-2.0&reason=" + Uri.EscapeDataString(reason),
            arguments[1]);
        Assert.Equal(reason, Uri.UnescapeDataString(arguments[1].Split("&reason=")[1]));
        Assert.Equal("id=Example.Other&license=MIT&reason=Reviewed.", arguments[3]);
    }

    /// <summary>
    ///     Proves that an item without a license or a reason is still passed on, so that the library reports the one
    ///     SBM3048 for it, and that no item gives no argument.
    /// </summary>
    [Fact]
    public void SbomMarkWriteSettings_BuildArguments_ConcludeItemWithoutMetadata_PassedOnAndNoItemsNoArgument()
    {
        // Arrange
        var incomplete = new SbomMarkWriteSettings { Conclusions = [ConcludeItem("Example.Library", null, null, null)] };
        var none = new SbomMarkWriteSettings { Conclusions = [] };
        var unset = new SbomMarkWriteSettings();

        // Act / Assert
        Assert.Equal(["--conclude-license", "id=Example.Library&license=&reason="], incomplete.BuildArguments());
        Assert.Empty(none.BuildArguments());
        Assert.Empty(unset.BuildArguments());
    }

    /// <summary>
    ///     Creates an <c>SbomMarkWaive</c> item.
    /// </summary>
    /// <param name="identity">The item, which is the component unless the metadata names it.</param>
    /// <param name="rule">The <c>Rule</c> metadata, or null.</param>
    /// <param name="reason">The <c>Reason</c> metadata, or null.</param>
    /// <param name="reviewedBy">The <c>ReviewedBy</c> metadata, or null.</param>
    /// <param name="until">The <c>Until</c> metadata, or null.</param>
    /// <param name="component">The <c>Component</c> metadata, or null.</param>
    /// <returns>The item.</returns>
    private static TaskItem WaiveItem(string identity, string? rule, string? reason, string? reviewedBy = null, string? until = null, string? component = null)
    {
        var item = new TaskItem(identity);
        foreach (var (name, value) in new[] { ("Rule", rule), ("Reason", reason), ("ReviewedBy", reviewedBy), ("Until", until), ("Component", component) })
        {
            if (value != null)
            {
                item.SetMetadata(name, value);
            }
        }

        return item;
    }

    /// <summary>
    ///     Proves that each <c>SbomMarkWaive</c> item is one <c>--waive</c> argument whose values are percent-encoded (so
    ///     that a reason with a semicolon, an ampersand, an equals sign, a percent sign and a line break reaches the tool
    ///     unchanged), that the item is the component, that the <c>Component</c> metadata wins over the item, and that
    ///     the reviewer and the last day are left out when they are not set.
    /// </summary>
    [Fact]
    public void SbomMarkWriteSettings_BuildArguments_WaiveItems_OneEncodedArgumentEach()
    {
        // Arrange
        const string reason = "Checked a;b & c=d at 100%\r\nand more";
        var task = new SbomMarkWriteSettings
        {
            Waivers =
            [
                WaiveItem("Example.Library", "SBM7001", reason, "build-team", "2027-06-30"),
                WaiveItem("ignored", " SBM7004 ", "Reviewed.", component: "purl:pkg:nuget/Example.Other@1.0.0"),
                WaiveItem("subject", "SBM7008", "Reviewed.", "  ", "  "),
            ],
        };

        // Act
        var arguments = task.BuildArguments();

        // Assert: three arguments with no character that would split a line or an option in the values
        Assert.Equal(6, arguments.Count);
        Assert.All(new[] { 0, 2, 4 }, i => Assert.Equal("--waive", arguments[i]));
        Assert.All(new[] { 1, 3, 5 }, i => Assert.DoesNotContain(';', arguments[i]));
        Assert.All(new[] { 1, 3, 5 }, i => Assert.DoesNotContain(' ', arguments[i]));
        Assert.Equal(
            "rule=SBM7001&component=Example.Library&reason=" + Uri.EscapeDataString(reason) + "&reviewed-by=build-team&until=2027-06-30",
            arguments[1]);
        Assert.Equal(reason, Uri.UnescapeDataString(arguments[1].Split("&reason=")[1].Split("&reviewed-by=")[0]));
        Assert.Equal(
            "rule=SBM7004&component=" + Uri.EscapeDataString("purl:pkg:nuget/Example.Other@1.0.0") + "&reason=Reviewed.",
            arguments[3]);
        Assert.Equal("rule=SBM7008&component=subject&reason=Reviewed.", arguments[5]);
    }

    /// <summary>
    ///     Proves that an item without a rule or a reason is still passed on, so that the library reports the one error for
    ///     it, and that no item gives no argument.
    /// </summary>
    [Fact]
    public void SbomMarkWriteSettings_BuildArguments_WaiveItemWithoutMetadata_PassedOnAndNoItemsNoArgument()
    {
        // Arrange
        var incomplete = new SbomMarkWriteSettings { Waivers = [WaiveItem("Example.Library", null, null)] };
        var none = new SbomMarkWriteSettings { Waivers = [] };
        var unset = new SbomMarkWriteSettings();

        // Act / Assert
        Assert.Equal(["--waive", "rule=&component=Example.Library&reason="], incomplete.BuildArguments());
        Assert.Empty(none.BuildArguments());
        Assert.Empty(unset.BuildArguments());
    }

    /// <summary>
    ///     Proves that a changed or added waiver changes the settings content, which is the input of the incremental
    ///     build, so that the SBOMs are generated again.
    /// </summary>
    [Fact]
    public void SbomMarkWriteSettings_BuildContent_WaiveItemChanged_ContentDiffers()
    {
        // Arrange
        var task = new SbomMarkWriteSettings { Waivers = [WaiveItem("Example.Library", "SBM7001", "Reviewed.")] };

        // Act
        var content = task.BuildContent(null);
        task.Waivers = [WaiveItem("Example.Library", "SBM7001", "Reviewed.", until: "2027-06-30")];
        var until = task.BuildContent(null);
        task.Waivers = [WaiveItem("Example.Library", "SBM7003", "Reviewed.", until: "2027-06-30")];
        var rule = task.BuildContent(null);
        task.Waivers = [];
        var none = task.BuildContent(null);

        // Assert
        Assert.Equal(4, new[] { content, until, rule, none }.Distinct(StringComparer.Ordinal).Count());
    }

    /// <summary>
    ///     Proves that a changed license or reason (or an added item) changes the settings content, which is the input
    ///     of the incremental build, so that the SBOMs are generated again.
    /// </summary>
    [Fact]
    public void SbomMarkWriteSettings_BuildContent_ConcludeItemChanged_ContentDiffers()
    {
        // Arrange
        var task = new SbomMarkWriteSettings { Conclusions = [ConcludeItem("Example.Library", null, "MIT", "Reviewed.")] };

        // Act
        var content = task.BuildContent(null);
        task.Conclusions = [ConcludeItem("Example.Library", null, "MIT", "Reviewed again.")];
        var reason = task.BuildContent(null);
        task.Conclusions = [ConcludeItem("Example.Library", null, "Apache-2.0", "Reviewed again.")];
        var license = task.BuildContent(null);
        task.Conclusions = [];
        var none = task.BuildContent(null);

        // Assert
        Assert.Equal(4, new[] { content, reason, license, none }.Distinct(StringComparer.Ordinal).Count());
    }

    /// <summary>
    ///     Proves that each project license item that states a license or a license file is one
    ///     <c>--project-license</c> argument with percent-encoded values (the alias only when it is set, the expression
    ///     preferred over the file), that an item that states neither is left out, and that a changed license or file
    ///     changes the settings content (decision D68).
    /// </summary>
    [Fact]
    public void SbomMarkWriteSettings_BuildArguments_ProjectLicenseItems_OneEncodedArgumentEach()
    {
        // Arrange: an expression with an alias, a file, an item with both, an item with neither and a nameless item
        var task = new SbomMarkWriteSettings
        {
            ProjectLicenses =
            [
                ProjectLicenseItem("Example.Core", "Example.Core.Project", "MIT OR Apache-2.0", null),
                ProjectLicenseItem("Example.Data", null, null, @"C:\src\Data;x\PACKAGE-LICENSE.md"),
                ProjectLicenseItem("Example.Both", null, "MIT", "LICENSE.md"),
                ProjectLicenseItem("Example.None", null, null, null),
                ProjectLicenseItem(" ", null, "MIT", null),
            ],
        };

        // Act
        var arguments = task.BuildArguments();
        var content = task.BuildContent(null);
        task.ProjectLicenses = [ProjectLicenseItem("Example.Core", "Example.Core.Project", "MIT", null)];
        var changed = task.BuildContent(null);

        // Assert: three arguments; no character in a value splits a line or an option
        Assert.Equal(6, arguments.Count);
        Assert.Equal("--project-license", arguments[0]);
        Assert.Equal("name=Example.Core&alias=Example.Core.Project&license=MIT%20OR%20Apache-2.0", arguments[1]);
        Assert.Equal("--project-license", arguments[2]);
        Assert.Equal("name=Example.Data&file=" + Uri.EscapeDataString(@"C:\src\Data;x\PACKAGE-LICENSE.md"), arguments[3]);
        Assert.DoesNotContain(';', arguments[3]);
        Assert.Equal("name=Example.Both&license=MIT", arguments[5]);
        Assert.NotEqual(content, changed);
        Assert.Empty(new SbomMarkWriteSettings { ProjectLicenses = [] }.BuildArguments());
    }

    /// <summary>
    ///     Proves that the metadata of a project license item that give the decorations of the project (the probe's
    ///     percent-encoded, semicolon-separated lists <c>DecorationFile</c>, <c>VariableFile</c> and <c>Variables</c>) are
    ///     passed on as the <c>decoration=</c>, <c>variable-file=</c> and <c>variable=</c> parts of the argument, in that
    ///     order and each value as it is; that they are written only for an item that states a license (a project with
    ///     only a decoration yields no argument) and the variables only with a decoration; and that a changed decoration
    ///     changes the settings content (decision D68, 0.1.6).
    /// </summary>
    [Fact]
    public void SbomMarkWriteSettings_BuildArguments_ProjectLicenseDecorations_PassedOnAsParts()
    {
        // Arrange: the lists are the encoded values that the probe writes (a path with a semicolon is %3B)
        var encodedPath = Uri.EscapeDataString(@"C:\src\Core;x\sbom-decoration.yaml");
        var task = new SbomMarkWriteSettings
        {
            ProjectLicenses =
            [
                DecoratedItem("Example.Core", "MIT", encodedPath + ";" + Uri.EscapeDataString(@"C:\src\other.yaml"), Uri.EscapeDataString(@"C:\src\vars.json"), "a%3Db%3Bc;d%3De"),
                DecoratedItem("Example.OnlyVariables", "MIT", string.Empty, string.Empty, "a%3Db"),
                DecoratedItem("Example.NoLicense", null, encodedPath, string.Empty, string.Empty),
            ],
        };

        // Act
        var arguments = task.BuildArguments();
        var content = task.BuildContent(null);
        task.ProjectLicenses = [DecoratedItem("Example.Core", "MIT", encodedPath, string.Empty, string.Empty)];
        var changed = task.BuildContent(null);

        // Assert: two arguments (the item without a license yields none), the parts in order, each value as it is
        Assert.Equal(4, arguments.Count);
        Assert.Equal(
            "name=Example.Core&license=MIT&decoration=" + encodedPath + "&decoration=" + Uri.EscapeDataString(@"C:\src\other.yaml") +
            "&variable-file=" + Uri.EscapeDataString(@"C:\src\vars.json") + "&variable=a%3Db%3Bc&variable=d%3De",
            arguments[1]);
        Assert.DoesNotContain(';', arguments[1]);

        // Assert: variables without a decoration are not passed, because the tool would refuse them
        Assert.Equal("name=Example.OnlyVariables&license=MIT", arguments[3]);
        Assert.NotEqual(content, changed);
    }

    /// <summary>
    ///     Creates a project license item with the decorations of the project.
    /// </summary>
    /// <param name="name">The item, the name of the project.</param>
    /// <param name="license">The <c>License</c> metadata, or null.</param>
    /// <param name="decorations">The <c>DecorationFile</c> metadata.</param>
    /// <param name="variableFiles">The <c>VariableFile</c> metadata.</param>
    /// <param name="variables">The <c>Variables</c> metadata.</param>
    /// <returns>The item.</returns>
    private static Microsoft.Build.Utilities.TaskItem DecoratedItem(string name, string? license, string decorations, string variableFiles, string variables)
    {
        var item = ProjectLicenseItem(name, null, license, null);

        // MSBuild gives the metadata of an item to a task with the escape sequences resolved; the probe escapes the percent
        // signs of its encoded values once more, so that the task sees the encoded values themselves
        item.SetMetadata("DecorationFile", decorations.Replace("%", "%25", StringComparison.Ordinal));
        item.SetMetadata("VariableFile", variableFiles.Replace("%", "%25", StringComparison.Ordinal));
        item.SetMetadata("Variables", variables.Replace("%", "%25", StringComparison.Ordinal));
        return item;
    }

    /// <summary>
    ///     Creates a project license item.
    /// </summary>
    /// <param name="name">The item, the name of the project.</param>
    /// <param name="alias">The <c>Alias</c> metadata, or null.</param>
    /// <param name="license">The <c>License</c> metadata, or null.</param>
    /// <param name="file">The <c>LicenseFile</c> metadata, or null.</param>
    /// <returns>The item.</returns>
    private static Microsoft.Build.Utilities.TaskItem ProjectLicenseItem(string name, string? alias, string? license, string? file)
    {
        var item = new Microsoft.Build.Utilities.TaskItem(name);
        foreach (var (key, value) in new[] { ("Alias", alias), ("License", license), ("LicenseFile", file) })
        {
            if (value != null)
            {
                item.SetMetadata(key, value);
            }
        }

        return item;
    }

    /// <summary>
    ///     Proves that a decoration variable item whose value contains semicolons is passed whole as one variable.
    /// </summary>
    [Fact]
    public void SbomMarkWriteSettings_BuildArguments_VariableItemWithSemicolon_KeptWhole()
    {
        // Arrange: a property variable and an item whose value holds semicolons
        var item = new Microsoft.Build.Utilities.TaskItem("list");
        item.SetMetadata("Value", "a;b;c");
        var task = new SbomMarkWriteSettings
        {
            DecorationVariables = "channel=stable",
            DecorationVariableItems = [item]
        };

        // Act
        var arguments = task.BuildArguments();

        // Assert: the item value is not split
        Assert.Equal(["--variable", "channel=stable", "--variable", "list=a;b;c"], arguments);
    }

    /// <summary>
    ///     Proves that an entry of the <c>SbomMarkDecorationVariables</c> property with an empty value is skipped, so the
    ///     <c>variables</c> default of the decoration file applies, while an entry that merely ends with an equals sign
    ///     inside its value stays.
    /// </summary>
    [Fact]
    public void SbomMarkWriteSettings_BuildArguments_DecorationVariablesEmptyValue_Skipped()
    {
        // Arrange: empty values (also with blanks), and a value that ends with an equals sign after a text
        var task = new SbomMarkWriteSettings { DecorationVariables = "a=;b=1; c = ;d=x=;e=" };

        // Act
        var arguments = task.BuildArguments();

        // Assert: only the entries with a value
        Assert.Equal(["--variable", "b=1", "--variable", "d=x="], arguments);
    }

    /// <summary>
    ///     Proves that a <c>SbomMarkDecorationVariable</c> item with an empty value is still passed, as the documented
    ///     way to set a variable to the empty string.
    /// </summary>
    [Fact]
    public void SbomMarkWriteSettings_BuildArguments_VariableItemWithEmptyValue_StillPassed()
    {
        // Arrange: an item without a value, next to a property entry with an empty value
        var item = new Microsoft.Build.Utilities.TaskItem("channel");
        item.SetMetadata("Value", string.Empty);
        var task = new SbomMarkWriteSettings { DecorationVariables = "skipped=", DecorationVariableItems = [item] };

        // Act
        var arguments = task.BuildArguments();

        // Assert: the property entry is skipped and the item keeps its explicit empty value
        Assert.Equal(["--variable", "channel="], arguments);
    }

    /// <summary>
    ///     Proves that every setting maps to its tool option, in a fixed order, one argument per element.
    /// </summary>
    [Fact]
    public void SbomMarkWriteSettings_BuildArguments_AllSettingsSet_MapsToToolOptions()
    {
        // Arrange
        var task = new SbomMarkWriteSettings
        {
            Formats = "SPDX;CycloneDX",
            OutputName = "{subject}-{version}-{rid}.{format}",
            Supplier = "Organization: Sample Corp",
            Author = "Author Org",
            AuthorUrl = "https://example.org/author",
            AuthorEmail = "sbom@example.org",
            ManufacturerUrl = "https://example.org/maker",
            SubjectKind = "application",
            Timestamp = "2026-01-02T03:04:05Z",
            DeterministicTimestamp = "1700000000",
            NamespaceBase = "https://example.org/spdx",
            RandomIdentity = "true",
            IncludeBuildDependencies = "false",
            ConcludeFromDeclared = "TRUE",
            PublishedProjects = "Sample.Lib; Sample.Tool;",
            Detectors = "project-assets; ",
            EmbedNotices = "true",
            NoticesDepth = "2",
            ReportDepth = "3",
            ReportGrouping = "license",
            ReportDependencies = "all",
            ReportThirdPartyOnly = "true",
            ReportIncludeBuildDependencies = "true",
            ReportPurl = "true",
            ExpectedName = "Sample.Lib",
            ExpectedVersion = "2.0.0",
            PackageFolders = @"/nuget/packages/;/fallback/;/nuget/packages/;",
            TrustAssetsPackageFolders = "false",
            AssemblyName = "Sample.Cli"
        };

        // Act
        var arguments = task.BuildArguments();

        // Assert
        Assert.Equal(
            [
                "--format", "all",
                "--output-name", "{subject}-{version}-{rid}.{format}",
                "--supplier", "Sample Corp",
                "--author", "Author Org",
                "--author-url", "https://example.org/author",
                "--author-email", "sbom@example.org",
                "--manufacturer-url", "https://example.org/maker",
                "--kind", "application",
                "--timestamp", "2026-01-02T03:04:05Z",
                "--deterministic-timestamp", "1700000000",
                "--namespace-base", "https://example.org/spdx",
                "--expected-name", "Sample.Lib",
                "--expected-version", "2.0.0",
                "--published-project", "Sample.Lib",
                "--published-project", "Sample.Tool",
                "--detector", "project-assets",
                "--package-folder", "/nuget/packages/",
                "--package-folder", "/fallback/",
                "--assembly-name", "Sample.Cli",
                "--random-identity",
                "--conclude-from-declared",
                "--build-dependencies", "exclude",
                "--embed-notices",
                "--notices-depth", "2",
                "--depth", "3",
                "--report-group", "license",
                "--report-dependencies", "all",
                "--report-third-party-only",
                "--report-build-dependencies",
                "--report-purl"
            ],
            arguments);
    }

    /// <summary>
    ///     Proves that the name pattern of the sidecar files maps to <c>--output-name</c> as written (the fields stay for
    ///     the tool to fill, the value is trimmed), and that an empty or blank value gives no option, so that the tool's
    ///     names apply (decision D79).
    /// </summary>
    [Fact]
    public void SbomMarkWriteSettings_BuildArguments_OutputName_MapsToOutputNameOption()
    {
        // Assert: a pattern with every field, a literal name, and nothing
        Assert.Equal(
            ["--output-name", "{subject}-{version}-{rid}.{format}"],
            new SbomMarkWriteSettings { OutputName = " {subject}-{version}-{rid}.{format} " }.BuildArguments());
        Assert.Equal(["--output-name", "bom.json"], new SbomMarkWriteSettings { OutputName = "bom.json" }.BuildArguments());
        Assert.Empty(new SbomMarkWriteSettings { OutputName = string.Empty }.BuildArguments());
        Assert.Empty(new SbomMarkWriteSettings { OutputName = "  " }.BuildArguments());
    }

    /// <summary>
    ///     Proves that the trust option of the package folders maps to its flag.
    /// </summary>
    [Fact]
    public void SbomMarkWriteSettings_BuildArguments_TrustAssetsPackageFolders_MapsToFlag() =>
        Assert.Equal(["--trust-assets-package-folders"], new SbomMarkWriteSettings { TrustAssetsPackageFolders = "true" }.BuildArguments());

    /// <summary>
    ///     Proves that the detectors property is split at semicolons, ignoring blanks, into one <c>--detector</c> option
    ///     each, in order, and that it gives no option when it is empty.
    /// </summary>
    [Fact]
    public void SbomMarkWriteSettings_BuildArguments_Detectors_SplitIntoRepeatedOption()
    {
        Assert.Equal(
            ["--detector", "project-assets", "--detector", "embedded-sbom"],
            new SbomMarkWriteSettings { Detectors = "project-assets; ;embedded-sbom;" }.BuildArguments());
        Assert.Empty(new SbomMarkWriteSettings { Detectors = " " }.BuildArguments());
    }
    /// <summary>
    ///     Proves that a task without settings produces no arguments, so the tool defaults apply.
    /// </summary>
    [Fact]
    public void SbomMarkWriteSettings_BuildArguments_NothingSet_NoArguments()
    {
        Assert.Empty(new SbomMarkWriteSettings { IncludeBuildDependencies = "true", EmbedNotices = "false" }.BuildArguments());
    }

    /// <summary>
    ///     Proves that the formats map to the value of the <c>--format</c> option, and that an unknown format is passed
    ///     on as written so that the tool reports it.
    /// </summary>
    /// <param name="formats">The formats property.</param>
    /// <param name="expected">The option value, or null for none.</param>
    [Theory]
    [InlineData("CycloneDX;SPDX", "all")]
    [InlineData("SPDX", "spdx")]
    [InlineData("cyclonedx", "cyclonedx")]
    [InlineData("", null)]
    [InlineData("SPDX;Other", "SPDX;Other")]
    public void SbomMarkWriteSettings_BuildArguments_Formats_MappedToFormatOption(string formats, string? expected)
    {
        // Act
        var arguments = new SbomMarkWriteSettings { Formats = formats }.BuildArguments();

        // Assert
        Assert.Equal(expected == null ? [] : ["--format", expected], arguments);
    }

    /// <summary>
    ///     Proves that the supplier prefixes of the SPDX convention are removed.
    /// </summary>
    /// <param name="supplier">The supplier property.</param>
    /// <param name="expected">The supplier name.</param>
    [Theory]
    [InlineData("Organization: DEMA Consulting", "DEMA Consulting")]
    [InlineData("person:Jane Doe", "Jane Doe")]
    [InlineData("DEMA Consulting", "DEMA Consulting")]
    [InlineData("  ", null)]
    [InlineData(null, null)]
    public void SbomMarkWriteSettings_StripSupplierPrefix_Supplier_PrefixRemoved(string? supplier, string? expected)
    {
        Assert.Equal(expected, SbomMarkWriteSettings.StripSupplierPrefix(supplier));
    }

    /// <summary>
    ///     Proves that a value that starts with <c>@</c> is written with the escape of the response file format
    ///     (<c>@@</c>), so that the tool does not take it for the name of another response file, and that an ordinary
    ///     value is written as it is.
    /// </summary>
    [Fact]
    public void SbomMarkWriteSettings_BuildContent_ValueStartsWithAt_EscapedWithDoubleAt()
    {
        // Arrange
        var task = new SbomMarkWriteSettings { Supplier = "@Acme Corp", Author = "Plain Author" };

        // Act
        var content = task.BuildContent(null);

        // Assert: the argument list is unchanged, the file has the escape
        Assert.Equal(["--supplier", "@Acme Corp", "--author", "Plain Author"], task.BuildArguments());
        Assert.EndsWith("--supplier\n@@Acme Corp\n--author\nPlain Author\n", content, StringComparison.Ordinal);
        Assert.Empty(SbomMarkWriteSettings.ReadLiteralArguments(content));
    }

    /// <summary>
    ///     Proves that a value that starts with <c>#</c> (which the tool would drop as a comment) or holds a line break
    ///     (which would end the argument) is not a line of the argument list but a literal-argument comment line with the
    ///     percent-encoded option and value, which decodes to the same arguments.
    /// </summary>
    /// <param name="value">The value of the supplier.</param>
    [Theory]
    [InlineData("#1 Software")]
    [InlineData("#")]
    [InlineData("Line one\nline two")]
    [InlineData("Line one\r\n#line two")]
    public void SbomMarkWriteSettings_BuildContent_ValueNeedsLiteral_WrittenAsLiteralCommentLine(string value)
    {
        // Arrange
        var task = new SbomMarkWriteSettings { Supplier = value, Author = "Plain Author" };

        // Act
        var content = task.BuildContent(null);

        // Assert: no line of the file is the option or the value, and the literal line decodes to the argument pair
        var lines = content.Split('\n');
        Assert.DoesNotContain("--supplier", lines);
        Assert.All(lines.Where(line => !line.StartsWith('#') && line.Length > 0), line => Assert.DoesNotContain("\r", line, StringComparison.Ordinal));
        Assert.Contains(lines, line => line.StartsWith(SbomMarkWriteSettings.LiteralPrefix + "--supplier ", StringComparison.Ordinal));
        Assert.Equal(["--supplier", value.Trim()], SbomMarkWriteSettings.ReadLiteralArguments(content));
        Assert.EndsWith("--author\nPlain Author\n", content, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the literal-argument lines are not read from lines that only look like them and that a malformed
    ///     line is ignored.
    /// </summary>
    [Fact]
    public void SbomMarkWriteSettings_ReadLiteralArguments_OtherLines_Ignored()
    {
        // Arrange
        var content = "# comment\n--supplier\n#!literal --author %23x\n#!literal broken\n#!literal --kind library\n";

        // Act
        var arguments = SbomMarkWriteSettings.ReadLiteralArguments(content);

        // Assert
        Assert.Equal(["--author", "#x", "--kind", "library"], arguments);
    }

    /// <summary>
    ///     Proves that the content has comment lines for the tool version and the epoch, so that a change of either
    ///     changes the file, and that the arguments follow one per line with LF line endings.
    /// </summary>
    [Fact]
    public void SbomMarkWriteSettings_BuildContent_EpochChanged_ContentDiffers()
    {
        // Arrange
        var task = new SbomMarkWriteSettings { SubjectKind = "library" };

        // Act
        var first = task.BuildContent("1700000000");
        var second = task.BuildContent("1700000100");

        // Assert
        Assert.NotEqual(first, second);
        Assert.Contains("# SOURCE_DATE_EPOCH=1700000000\n", first, StringComparison.Ordinal);
        Assert.Contains("# tool-version=", first, StringComparison.Ordinal);
        Assert.EndsWith("--kind\nlibrary\n", first, StringComparison.Ordinal);
        Assert.DoesNotContain('\r', first);
    }

    /// <summary>
    ///     Proves that the selection items are comment lines in ordinal order, whatever order they were given in, so that
    ///     a change of any selection fact (a payload file that is gone, a path) changes the content of the file, and
    ///     that the arguments still end the file.
    /// </summary>
    [Fact]
    public void SbomMarkWriteSettings_BuildContent_Selection_SortedCommentsChangeContent()
    {
        // Arrange
        var task = new SbomMarkWriteSettings
        {
            SubjectKind = "library",
            Selection = [new TaskItem("file=b.dll"), new TaskItem("payload=bin/"), new TaskItem("file=a.dll")]
        };

        // Act
        var content = task.BuildContent(null);
        task.Selection = [new TaskItem("payload=bin/"), new TaskItem("file=a.dll")];
        var without = task.BuildContent(null);

        // Assert
        Assert.Contains("# selection: file=a.dll\n# selection: file=b.dll\n# selection: payload=bin/\n--kind\nlibrary\n", content, StringComparison.Ordinal);
        Assert.NotEqual(content, without);
    }

    /// <summary>
    ///     Proves that the file name of the SBOMs is the one that the generate command gives a folder subject: the trimmed
    ///     name and version joined by a dot, with a character that a file name cannot hold replaced by an underscore, and
    ///     that the task reports it as an output.
    /// </summary>
    [Fact]
    public void SbomMarkWriteSettings_Execute_SubjectWithInvalidCharacter_SidecarBaseNameSanitized()
    {
        // Arrange
        var folder = Path.Join(Path.GetTempPath(), $"sbommark-settings-{Guid.NewGuid():N}");
        try
        {
            var task = new SbomMarkWriteSettings
            {
                BuildEngine = new RecordingBuildEngine(),
                SettingsFile = Path.Join(folder, "settings.rsp"),
                SubjectName = " Contoso/Firmware ",
                SubjectVersion = "1.2.3 "
            };

            // Act
            Assert.True(task.Execute());

            // Assert
            Assert.Equal("Contoso_Firmware.1.2.3", task.SidecarBaseName);
            Assert.Null(SbomMarkWriteSettings.BaseName("Name", " "));
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    /// <summary>
    ///     Proves that the file is written, and left alone, with its time stamp, when the content does not change.
    /// </summary>
    [Fact]
    public void SbomMarkWriteSettings_Execute_UnchangedContent_KeepsFileTimeStamp()
    {
        // Arrange
        var folder = Path.Join(Path.GetTempPath(), $"sbommark-settings-{Guid.NewGuid():N}");
        try
        {
            var file = Path.Join(folder, "nested", "settings.rsp");
            var engine = new RecordingBuildEngine();
            var task = new SbomMarkWriteSettings { BuildEngine = engine, SettingsFile = file, SubjectKind = "library" };

            // Act: write, age the file, write again with the same settings, then with a changed setting
            Assert.True(task.Execute());
            var oldTime = new DateTime(2020, 1, 2, 3, 4, 6, DateTimeKind.Utc);
            File.SetLastWriteTimeUtc(file, oldTime);
            Assert.True(task.Execute());
            var unchanged = File.GetLastWriteTimeUtc(file);
            task.SubjectKind = "application";
            Assert.True(task.Execute());

            // Assert: the second write kept the time stamp and the third changed the file
            Assert.Equal(oldTime, unchanged);
            Assert.NotEqual(oldTime, File.GetLastWriteTimeUtc(file));
            Assert.Contains("application", File.ReadAllText(file), StringComparison.Ordinal);
            Assert.Empty(engine.Errors);
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    /// <summary>
    ///     Proves that a settings file that cannot be written is reported as an error and fails the task.
    /// </summary>
    [Fact]
    public void SbomMarkWriteSettings_Execute_FileCannotBeWritten_ErrorSbm5005()
    {
        // Arrange: the settings file path is a folder
        var folder = Path.Join(Path.GetTempPath(), $"sbommark-settings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        try
        {
            var engine = new RecordingBuildEngine();
            var task = new SbomMarkWriteSettings { BuildEngine = engine, SettingsFile = folder };

            // Act
            var result = task.Execute();

            // Assert
            Assert.False(result);
            Assert.Equal("SBM5005", Assert.Single(engine.Errors).Code);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    ///     Proves that each dead <c>SBOMPackage*</c> property that is set gets a warning SBM5011 that names the live
    ///     property, and that an empty property gets none.
    /// </summary>
    [Fact]
    public void SbomMarkWriteSettings_Execute_DeadProperties_WarnsSbm5011()
    {
        // Arrange
        var folder = Path.Join(Path.GetTempPath(), $"sbommark-settings-{Guid.NewGuid():N}");
        try
        {
            var engine = new RecordingBuildEngine();
            var task = new SbomMarkWriteSettings
            {
                BuildEngine = engine,
                SettingsFile = Path.Join(folder, "settings.rsp"),
                DeadPackageName = "Lib",
                DeadPackageVersion = " ",
                DeadPackageSupplier = "Organization: DEMA Consulting"
            };

            // Act
            Assert.True(task.Execute());

            // Assert: two warnings, for the name and the supplier
            Assert.Equal(2, engine.Warnings.Count);
            Assert.All(engine.Warnings, warning => Assert.Equal("SBM5011", warning.Code));
            Assert.Contains("SBOMPackageName", engine.Warnings[0].Message, StringComparison.Ordinal);
            Assert.Contains("SbomGenerationPackageName", engine.Warnings[0].Message, StringComparison.Ordinal);
            Assert.Contains("SbomGenerationPackageSupplier", engine.Warnings[1].Message, StringComparison.Ordinal);

            // The text holds whether or not Microsoft.Sbom.Targets is still referenced, and is right for each property
            Assert.DoesNotContain("ignores", engine.Warnings[0].Message, StringComparison.Ordinal);
            Assert.Contains("takes the identity from the nuspec", engine.Warnings[0].Message, StringComparison.Ordinal);
            Assert.Contains("still uses it as the supplier when SbomMarkSupplier is not set", engine.Warnings[1].Message, StringComparison.Ordinal);
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    /// <summary>
    ///     Proves that a dead property is an error SBM5011 that fails the task when the project sets
    ///     <c>TreatWarningsAsErrors</c>, and stays a warning when <c>WarningsNotAsErrors</c> names the code.
    /// </summary>
    [Fact]
    public void SbomMarkWriteSettings_Execute_DeadPropertyTreatWarningsAsErrors_ErrorSbm5011()
    {
        // Arrange
        var folder = Path.Join(Path.GetTempPath(), $"sbommark-settings-{Guid.NewGuid():N}");
        try
        {
            var strictEngine = new RecordingBuildEngine();
            var exemptEngine = new RecordingBuildEngine();
            var strict = new SbomMarkWriteSettings
            {
                BuildEngine = strictEngine,
                SettingsFile = Path.Join(folder, "strict.rsp"),
                DeadPackageName = "Lib",
                TreatWarningsAsErrors = true
            };
            var exempt = new SbomMarkWriteSettings
            {
                BuildEngine = exemptEngine,
                SettingsFile = Path.Join(folder, "exempt.rsp"),
                DeadPackageName = "Lib",
                TreatWarningsAsErrors = true,
                WarningsNotAsErrors = "SBM5011"
            };

            // Act
            var strictResult = strict.Execute();
            var exemptResult = exempt.Execute();

            // Assert
            Assert.False(strictResult);
            Assert.Equal("SBM5011", Assert.Single(strictEngine.Errors).Code);
            Assert.Empty(strictEngine.Warnings);
            Assert.True(exemptResult);
            Assert.Equal("SBM5011", Assert.Single(exemptEngine.Warnings).Code);
            Assert.Empty(exemptEngine.Errors);
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }
}
