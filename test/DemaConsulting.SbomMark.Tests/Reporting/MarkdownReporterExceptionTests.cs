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

using System.Reflection;
using System.Text;
using DemaConsulting.SbomMark.Model;
using DemaConsulting.SbomMark.Reporting;
using static DemaConsulting.SbomMark.Tests.Reporting.ReportTestSupport;

namespace DemaConsulting.SbomMark.Tests.Reporting;

/// <summary>
///     Unit tests of the license exception texts in the third-party notices (GitHub issue #98): the exception of a
///     <c>WITH</c> expression gets its text and its own list of users, like a license does.
/// </summary>
public class MarkdownReporterExceptionTests
{
    /// <summary>
    ///     The first words of the text of the LLVM exception.
    /// </summary>
    private const string LlvmText = "---- LLVM Exceptions to the Apache 2.0 License ----";

    /// <summary>
    ///     The first words of the text of the Classpath exception.
    /// </summary>
    private const string ClasspathText = "Linking this library statically or dynamically with other modules";

    /// <summary>
    ///     Proves that the notices of a component under <c>Apache-2.0 WITH LLVM-exception</c> (the example of the issue)
    ///     print the text of the exception under its own heading, after the license, with its own "Used by" list.
    /// </summary>
    [Fact]
    public void MarkdownReporter_Notices_ApacheWithLlvmException_ExceptionTextUnderItsOwnHeading()
    {
        // Arrange: one bundled component under the expression of the issue
        var document = Load(("Native", "Apache-2.0 WITH LLVM-exception"));

        // Act
        var notices = Notices(document);

        // Assert: the license, then the exception, each with its text and its users
        Assert.Contains("- **Native**: Apache-2.0 WITH LLVM-exception", notices, StringComparison.Ordinal);
        var license = notices.IndexOf("### Apache-2.0\n", StringComparison.Ordinal);
        var exception = notices.IndexOf("### LLVM-exception\n", StringComparison.Ordinal);
        Assert.InRange(license, 0, exception - 1);
        Assert.Contains(LlvmText, notices[exception..], StringComparison.Ordinal);
        Assert.DoesNotContain(LlvmText, notices[..exception], StringComparison.Ordinal);
        Assert.Equal("Used by: Native.", Used(notices, "### Apache-2.0"));
        Assert.Equal("Used by: Native.", Used(notices, "### LLVM-exception"));
        Assert.DoesNotContain("The text of this license", notices, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an expression with two exceptions, and a second component that shares one of them, gives each
    ///     exception one subsection, with the users of that exception only, and that an exception that is written in
    ///     another letter case is found under its canonical identifier.
    /// </summary>
    [Fact]
    public void MarkdownReporter_Notices_TwoExceptions_EachTextOnceWithItsOwnUsers()
    {
        // Arrange: one component with two exceptions, one that shares the Classpath exception, one with the LLVM
        // exception written in lower case, and one without any exception
        var document = Load(
            ("Both", "(GPL-2.0-only WITH Classpath-exception-2.0) AND (Apache-2.0 WITH LLVM-exception)"),
            ("Java", "GPL-2.0-or-later WITH Classpath-exception-2.0"),
            ("Lower", "Apache-2.0 WITH llvm-exception"),
            ("Plain", "MIT"));

        // Act
        var notices = Notices(document);

        // Assert: one subsection per exception, with its text once and its own users
        Assert.Equal(1, Count(notices, "### Classpath-exception-2.0\n"));
        Assert.Equal(1, Count(notices, "### LLVM-exception\n"));
        Assert.Equal(1, Count(notices, ClasspathText));
        Assert.Equal(1, Count(notices, LlvmText));
        Assert.Equal("Used by: Both, Java.", Used(notices, "### Classpath-exception-2.0"));
        Assert.Equal("Used by: Both, Lower.", Used(notices, "### LLVM-exception"));

        // Assert: the licenses keep their own subsections and users, and the exceptions do not change them
        Assert.Equal("Used by: Both, Lower.", Used(notices, "### Apache-2.0"));
        Assert.Equal("Used by: Both.", Used(notices, "### GPL-2.0-only"));
        Assert.Equal("Used by: Java.", Used(notices, "### GPL-2.0-or-later"));
        Assert.Equal("Used by: Plain.", Used(notices, "### MIT"));
    }

    /// <summary>
    ///     Proves that the exception subsections are written at the heading depth of the notices, one level below the
    ///     section of the license texts.
    /// </summary>
    [Fact]
    public void MarkdownReporter_Notices_ExceptionAtDepth_OneLevelBelowTheSection()
    {
        // Arrange
        var document = Load(("Native", "Apache-2.0 WITH LLVM-exception"));

        // Act
        var notices = Notices(document, new SbomNoticesOptions { Depth = 2 });

        // Assert
        Assert.Contains("\n### License Texts\n", notices, StringComparison.Ordinal);
        Assert.Contains("\n#### LLVM-exception\n", notices, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an exception that is not on the SPDX list (an unknown identifier, or a reference that the list
    ///     does not define) is handled like an unknown license: the expression is invalid, SBM1104 says so, the license
    ///     of the component is NOASSERTION, and no text or subsection is made up for the exception.
    /// </summary>
    /// <param name="expression">The license expression.</param>
    [Theory]
    [InlineData("Apache-2.0 WITH Not-An-Exception")]
    [InlineData("Apache-2.0 WITH AdditionRef-Custom")]
    [InlineData("LicenseRef-Custom WITH LLVM-exceptional")]
    public void MarkdownReporter_Notices_UnknownException_Sbm1104AndNoInventedText(string expression)
    {
        // Arrange: a component whose exception is not on the list
        var document = Load(("Native", expression));

        // Act
        var notices = Notices(document);

        // Assert: the load reports the invalid expression, and the notices name no license and no exception for it
        Assert.Contains(document.LoadDiagnostics, d => d.Code == "SBM1104" && d.Severity == SbomSeverity.Warning);
        Assert.Contains("- **Native**: NOASSERTION", notices, StringComparison.Ordinal);
        Assert.DoesNotContain("License Texts", notices, StringComparison.Ordinal);
        Assert.DoesNotContain("Exception", notices.Replace("Exceptions", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the library has the text of every exception of the embedded SPDX License List and of no other,
    ///     so that a listed exception never falls back to a link, and that a list updated without its texts is caught.
    /// </summary>
    [Fact]
    public void StandardLicenseTexts_FindException_EveryListedException_HasTheText()
    {
        // Arrange: the identifiers of the exceptions on the embedded list
        var assembly = typeof(SpdxLicenseList).GetTypeInfo().Assembly;
        using var stream = assembly.GetManifestResourceStream(SpdxLicenseList.ResourceName)!;
        using var reader = new StreamReader(stream);
        var listed = reader.ReadToEnd().Split('\n')
            .Select(l => l.TrimEnd('\r').Split('\t'))
            .Where(f => f.Length >= 2 && f[0] == "exception")
            .Select(f => f[1])
            .ToList();
        var embedded = assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith("DemaConsulting.SbomMark.Reporting.exception-texts.", StringComparison.Ordinal))
            .Select(n => n["DemaConsulting.SbomMark.Reporting.exception-texts.".Length..^".txt".Length])
            .ToList();

        // Assert: the texts are those of the list, and each has a body
        Assert.Equal(SpdxLicenseList.ExceptionCount, listed.Count);
        Assert.Equal(listed.Order(StringComparer.Ordinal), embedded.Order(StringComparer.Ordinal));
        Assert.All(listed, id => Assert.False(string.IsNullOrWhiteSpace(StandardLicenseTexts.FindException(id)), id));
        Assert.Null(StandardLicenseTexts.FindException("Not-An-Exception"));
        Assert.Null(StandardLicenseTexts.FindException("MIT"));
    }

    /// <summary>
    ///     Proves that the text of an exception is normalized like a license text: LF line endings, no copyright
    ///     placeholder line, and no run of blank lines.
    /// </summary>
    [Fact]
    public void StandardLicenseTexts_FindException_Llvm_NormalizedText()
    {
        // Act
        var text = StandardLicenseTexts.FindException("LLVM-exception");

        // Assert
        Assert.NotNull(text);
        Assert.StartsWith(LlvmText, text, StringComparison.Ordinal);
        Assert.DoesNotContain('\r', text);
        Assert.DoesNotContain("\n\n\n", text, StringComparison.Ordinal);
        Assert.False(text.EndsWith('\n'));
    }

    /// <summary>
    ///     Loads a CycloneDX document in which the subject contains one bundled component per given name and license
    ///     expression, so that the notices cover them.
    /// </summary>
    /// <param name="components">The component names and license expressions.</param>
    /// <returns>The document.</returns>
    private static SbomDocument Load(params (string Name, string Expression)[] components)
    {
        var nested = string.Join(
            ",",
            components.Select(c =>
                $$"""
                  { "type": "library", "bom-ref": "{{c.Name}}", "name": "{{c.Name}}", "version": "1.0.0", "scope": "required",
                    "supplier": { "name": "Upstream Project" }, "licenses": [ { "expression": "{{c.Expression}}" } ] }
                  """));
        var json = $$"""
                     {
                       "bomFormat": "CycloneDX", "specVersion": "1.6", "version": 1,
                       "metadata": { "component": { "type": "application", "bom-ref": "app", "name": "App", "version": "1.0.0",
                         "components": [ {{nested}} ] } },
                       "dependencies": [ { "ref": "app", "dependsOn": [ {{string.Join(",", components.Select(c => $"\"{c.Name}\""))}} ] } ]
                     }
                     """;
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        return SbomDocument.Load(stream);
    }

    /// <summary>
    ///     Counts the occurrences of a text.
    /// </summary>
    /// <param name="text">The text to search.</param>
    /// <param name="value">The text to count.</param>
    /// <returns>The number of occurrences.</returns>
    private static int Count(string text, string value)
    {
        var count = 0;
        for (var at = text.IndexOf(value, StringComparison.Ordinal); at >= 0; at = text.IndexOf(value, at + value.Length, StringComparison.Ordinal))
        {
            count++;
        }

        return count;
    }

    /// <summary>
    ///     Gets the "Used by" line of a subsection of the notices.
    /// </summary>
    /// <param name="notices">The notices.</param>
    /// <param name="heading">The heading line of the subsection, for example <c>### MIT</c>.</param>
    /// <returns>The line that starts with "Used by:" after the heading.</returns>
    private static string Used(string notices, string heading)
    {
        var lines = notices.Split('\n');
        var start = Array.IndexOf(lines, heading);
        Assert.True(start >= 0, heading);
        return lines.Skip(start + 1).First(l => l.StartsWith("Used by:", StringComparison.Ordinal));
    }
}
