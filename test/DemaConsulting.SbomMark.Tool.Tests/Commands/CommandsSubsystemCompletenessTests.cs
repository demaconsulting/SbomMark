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

using DemaConsulting.SbomMark.Tool.Commands;

namespace DemaConsulting.SbomMark.Tool.Tests.Commands;

/// <summary>
///     Round-trip tests of the dependency completeness of a decorated component: the SBOM is generated in both
///     formats and both written files are checked with the NTIA 2021 profile (GitHub issue #97).
/// </summary>
public class CommandsSubsystemCompletenessTests
{
    /// <summary>
    ///     Test that the three completeness states of a decorated component, each without and with a dependency of its
    ///     own, give the same known-unknowns finding (SBM7008) for the CycloneDX file and the SPDX file: only a component
    ///     whose completeness is unknown and that has no dependency is reported, and an incomplete one is not.
    /// </summary>
    /// <param name="completeness">The <c>dependencies-complete</c> line of the decoration, or an empty string.</param>
    /// <param name="withDependency">True to give the component a dependency of its own.</param>
    /// <param name="reported">True when SBM7008 is expected for the component.</param>
    [Theory]
    [InlineData("dependencies-complete: false", false, false)]
    [InlineData("dependencies-complete: false", true, false)]
    [InlineData("dependencies-complete: true", false, false)]
    [InlineData("dependencies-complete: true", true, false)]
    [InlineData("", false, true)]
    [InlineData("", true, false)]
    public void CommandsSubsystem_GenerateAndCheck_DecoratedCompleteness_NtiaAgreesInBothFormats(string completeness, bool withDependency, bool reported)
    {
        // Arrange: a folder with the native library (and, with a dependency, the library it needs), and the decoration of
        // the issue with the completeness under test; the needed library is complete so that it is not reported itself
        using var folder = new TestFolder();
        var payload = folder.Combine("payload");
        Directory.CreateDirectory(payload);
        File.WriteAllBytes(Path.Join(payload, "native.dll"), [(byte)'M', (byte)'Z', 1]);
        File.WriteAllBytes(Path.Join(payload, "needed.dll"), [(byte)'M', (byte)'Z', 2]);
        var decoration = folder.Combine("repro.yaml");
        File.WriteAllText(decoration, $$"""
            schema: sbommark-decoration/1
            components:
              - id: native
                name: Native
                version: "1.0.0"
                kind: library
                supplier: { organization: Upstream Project, url: "https://upstream.example/" }
                license: Apache-2.0 WITH LLVM-exception
                concluded-license: Apache-2.0 WITH LLVM-exception
                purl: pkg:generic/native@1.0.0
                {{completeness}}
                files: [ "native.dll" ]
              - id: needed
                name: Needed
                version: "2.0.0"
                kind: library
                supplier: { organization: Upstream Project, url: "https://upstream.example/" }
                license: MIT
                concluded-license: MIT
                purl: pkg:generic/needed@2.0.0
                dependencies-complete: true
                files: [ "needed.dll" ]
            relationships:
              - { from: subject, type: contains, to: native }
            {{(withDependency ? "  - { from: native, type: depends-on, to: needed }" : "  - { from: subject, type: contains, to: needed }")}}
            """);
        var output = folder.Combine("out");

        // Act: generate both formats, then check each written file with the profile
        var generated = CommandRunner.Run(
            GenerateCommand.Run,
            folder,
            out var log,
            "generate", "--folder", payload, "--subject-name", "Repro", "--subject-version", "1.0.0", "--supplier", "Example",
            "--subject-license", "MIT", "--decoration", decoration, "--conformance", "none", "--timestamp", GenerationFixture.Timestamp,
            "--output", output);
        var cdx = CommandRunner.Run(CheckCommand.Run, folder, out var cdxLog, "check", Path.Join(output, "Repro.1.0.0.cdx.json"), "--profile", "ntia-2021");
        var spdx = CommandRunner.Run(CheckCommand.Run, folder, out var spdxLog, "check", Path.Join(output, "Repro.1.0.0.spdx.json"), "--profile", "ntia-2021");

        // Assert: the two formats of one SBOM give the same findings about the component, and the expected ones
        Assert.True(generated == 0, log);
        Assert.Equal(Finding(cdxLog), Finding(spdxLog));
        Assert.Equal(reported, Finding(cdxLog).Contains("Native", StringComparison.Ordinal));
        Assert.Equal(reported, Finding(spdxLog).Contains("Native", StringComparison.Ordinal));
        Assert.Equal(cdx, spdx);
    }

    /// <summary>
    ///     Gets the lines of a check log that report the known-unknowns rule, with the name of the checked file removed.
    /// </summary>
    /// <param name="log">The log of the check command.</param>
    /// <returns>The lines that hold SBM7008, joined by line feeds.</returns>
    private static string Finding(string log) =>
        string.Join('\n', log.Split('\n').Where(l => l.Contains("SBM7008", StringComparison.Ordinal)).Select(l => l.Trim()));
}
