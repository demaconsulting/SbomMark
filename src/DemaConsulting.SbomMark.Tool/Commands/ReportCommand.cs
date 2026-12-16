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

using System.Text;
using DemaConsulting.SbomMark.Tool.Cli;
using DemaConsulting.SbomMark.Tool.Utilities;

namespace DemaConsulting.SbomMark.Tool.Commands;

/// <summary>
///     The <c>report</c> command: writes the Markdown dependency report, or the third-party notices, of an SBOM.
/// </summary>
/// <remarks>
///     A thin caller of <see cref="SbomDocument"/>: it loads the SBOM, builds the report options from the
///     <see cref="Context"/> and writes the text that the library produces. The text goes to standard output
///     unless <c>--output</c> names a file, so the diagnostics of the command go to standard error. Stateless and
///     thread-safe.
/// </remarks>
internal static class ReportCommand
{
    /// <summary>
    ///     The name of the command as the user types it.
    /// </summary>
    internal const string Name = "report";

    /// <summary>
    ///     Runs the command.
    /// </summary>
    /// <param name="context">The context that holds the options and receives the output.</param>
    /// <remarks>
    ///     The input is an SBOM file, or a <c>.nupkg</c> package whose embedded SBOM is used. The heading depth is
    ///     the global <c>--depth</c> option. With <c>--notices</c> the notices are written and the report options
    ///     are ignored. An error diagnostic (a missing or unreadable input, SBM3007, or a package that embeds no SBOM,
    ///     SBM6001) sets the exit code of the context to 1 and writes no document.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="context"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the input is missing or an option has an invalid value.</exception>
    /// <exception cref="IOException">Thrown when the output file cannot be written.</exception>
    public static void Run(Context context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Read and check every option before any work is done
        if (context.Arguments.Count != 1)
        {
            throw new ArgumentException("report requires one input: an SBOM file or a .nupkg package");
        }

        var input = context.Arguments[0];
        var title = context.GetOption("--title");
        var notices = context.HasFlag("--notices");
        var reportOptions = new SbomReportOptions
        {
            Depth = context.HeadingDepth,
            Title = title,
            GroupBy = ParseGrouping(context.GetOption("--group")),
            ThirdPartyOnly = context.HasFlag("--third-party-only"),
            Dependencies = ParseDependencies(context.GetOption("--dependencies")),
            IncludeBuildDependencies = context.HasFlag("--build-dependencies"),
            IncludePurl = context.HasFlag("--purl")
        };

        // Load the document and write the text to memory first, so that a failure leaves no partial output
        using var writer = new StringWriter { NewLine = "\n" };
        try
        {
            var document = Load(input);
            if (document == null)
            {
                // SBM6001: the same finding and exit code as for check, verify and extract
                context.WriteCodedError("SBM6001", $"The package has no embedded SBOM ({Path.GetFileName(input)})");
                return;
            }

            foreach (var diagnostic in document.LoadDiagnostics)
            {
                context.WriteDiagnostic(diagnostic, useErrorStream: true);
            }

            if (notices)
            {
                document.WriteThirdPartyNotices(writer, new SbomNoticesOptions { Depth = context.HeadingDepth, Title = title });
            }
            else
            {
                document.WriteDependencyReport(writer, reportOptions);
            }
        }
        catch (SbomException ex)
        {
            context.WriteFailure(ex, useErrorStream: true);
            return;
        }

        var text = writer.ToString();
        var output = context.GetOption("--output");
        if (output == null)
        {
            context.WriteText(text);
            return;
        }

        PathHelpers.CreateParentDirectory(output);
        File.WriteAllText(output, text, new UTF8Encoding(false));
        context.WriteLine($"Wrote {output}");
    }

    /// <summary>
    ///     Loads the SBOM of an input: the file itself, or the SBOM embedded in a package.
    /// </summary>
    /// <param name="input">The path of an SBOM file or a <c>.nupkg</c> package.</param>
    /// <returns>The document, or null when the package embeds no SBOM.</returns>
    /// <exception cref="SbomException">
    ///     Thrown when the SBOM cannot be loaded, or the package is missing or is not a zip archive (SBM3007).
    /// </exception>
    private static SbomDocument? Load(string input) =>
        input.EndsWith(".nupkg", StringComparison.OrdinalIgnoreCase)
            ? NupkgSbom.ReadEmbedded(input)
            : SbomDocument.Load(input);

    /// <summary>
    ///     Parses the value of <c>--group</c>.
    /// </summary>
    /// <param name="value">The value, or null for the default.</param>
    /// <returns>The grouping.</returns>
    /// <exception cref="ArgumentException">Thrown when the value is not <c>none</c>, <c>license</c> or <c>supplier</c>.</exception>
    internal static SbomReportGrouping ParseGrouping(string? value) =>
        value?.ToLowerInvariant() switch
        {
            null or "none" => SbomReportGrouping.None,
            "license" => SbomReportGrouping.License,
            "supplier" => SbomReportGrouping.Supplier,
            _ => throw new ArgumentException($"--group must be none, license or supplier, not '{value}'")
        };

    /// <summary>
    ///     Parses the value of <c>--dependencies</c>.
    /// </summary>
    /// <param name="value">The value, or null for the default.</param>
    /// <returns>The dependencies to list.</returns>
    /// <exception cref="ArgumentException">Thrown when the value is not <c>direct</c> or <c>all</c>.</exception>
    internal static SbomReportDependencies ParseDependencies(string? value) =>
        value?.ToLowerInvariant() switch
        {
            null or "direct" => SbomReportDependencies.Direct,
            "all" => SbomReportDependencies.All,
            _ => throw new ArgumentException($"--dependencies must be direct or all, not '{value}'")
        };
}
