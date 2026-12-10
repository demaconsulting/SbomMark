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

using DemaConsulting.SbomMark.Tests.Generation;

namespace DemaConsulting.SbomMark.Tests.Reporting;

/// <summary>
///     Shared helpers of the report tests: documents generated from the fixture scenarios and the rendering of the
///     two Markdown documents to strings.
/// </summary>
internal static class ReportTestSupport
{
    /// <summary>
    ///     Generates the document of the tool scenario (a tool that bundles an internal project, which brings Antlr4,
    ///     FileSystemGlobbing and Mono.Cecil, plus a source-only package and two build tools).
    /// </summary>
    /// <param name="fixture">The fixture.</param>
    /// <returns>The generated document.</returns>
    public static SbomDocument ToolDocument(PackageFixture fixture)
    {
        var (package, assets) = GenerationScenarios.ToolBundlingProjectReferences(fixture);
        return SbomGenerator.Generate(GenerationScenarios.Options(package, assets)).Document;
    }

    /// <summary>
    ///     Renders the dependency report to a string.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="options">The options.</param>
    /// <returns>The Markdown.</returns>
    public static string Report(SbomDocument document, SbomReportOptions? options = null)
    {
        using var writer = new StringWriter();
        document.WriteDependencyReport(writer, options ?? new SbomReportOptions());
        return writer.ToString();
    }

    /// <summary>
    ///     Renders the third-party notices to a string.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="options">The options.</param>
    /// <returns>The Markdown.</returns>
    public static string Notices(SbomDocument document, SbomNoticesOptions? options = null)
    {
        using var writer = new StringWriter();
        document.WriteThirdPartyNotices(writer, options ?? new SbomNoticesOptions());
        return writer.ToString();
    }

    /// <summary>
    ///     Gets the names in the first column of a report's tables.
    /// </summary>
    /// <param name="markdown">The report.</param>
    /// <returns>The component names in the order of the report.</returns>
    public static List<string> Names(string markdown) =>
        markdown.Split('\n')
            .Where(l => l.StartsWith("| ", StringComparison.Ordinal) && !l.StartsWith("| Name ", StringComparison.Ordinal) && !l.StartsWith("| ---", StringComparison.Ordinal))
            .Select(l => l.Split('|')[1].Trim())
            .ToList();
}
