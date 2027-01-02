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

namespace DemaConsulting.SbomMark.Reporting;

/// <summary>
///     The standard texts of the SPDX-listed licenses and license exceptions that the notices can print when the SBOM
///     holds no package text (decision D25).
/// </summary>
/// <remarks>
///     The texts are embedded resources from the SPDX License List data (CC-BY-3.0, attributed in
///     <c>THIRD-PARTY-NOTICES.md</c>), release 3.29.0: a few common
///     licenses, and every listed exception. They are without their copyright line
///     because the copyright statements of the components are listed with the components. Stateless and thread-safe.
/// </remarks>
internal static class StandardLicenseTexts
{
    /// <summary>
    ///     The prefix of the embedded resource names.
    /// </summary>
    private const string ResourcePrefix = "DemaConsulting.SbomMark.Reporting.license-texts.";

    /// <summary>
    ///     The prefix of the embedded resource names of the license exceptions.
    /// </summary>
    private const string ExceptionResourcePrefix = "DemaConsulting.SbomMark.Reporting.exception-texts.";

    /// <summary>
    ///     Finds the standard text of a license.
    /// </summary>
    /// <param name="licenseId">The SPDX license identifier.</param>
    /// <returns>The text with LF line endings, or null when the library has no text for the license.</returns>
    public static string? Find(string licenseId) => Read(ResourcePrefix + licenseId + ".txt");

    /// <summary>
    ///     Finds the standard text of a license exception of a <c>WITH</c> expression.
    /// </summary>
    /// <param name="exceptionId">The SPDX license exception identifier.</param>
    /// <returns>The text with LF line endings, or null when the library has no text for the exception.</returns>
    public static string? FindException(string exceptionId) => Read(ExceptionResourcePrefix + exceptionId + ".txt");

    /// <summary>
    ///     Reads an embedded text and normalizes it.
    /// </summary>
    /// <param name="resourceName">The name of the embedded resource.</param>
    /// <returns>The text with LF line endings, or null when there is no such resource.</returns>
    private static string? Read(string resourceName)
    {
        using var stream = typeof(StandardLicenseTexts).GetTypeInfo().Assembly.GetManifestResourceStream(resourceName);
        if (stream == null)
        {
            return null;
        }

        using var reader = new StreamReader(stream);
        var lines = reader.ReadToEnd().Replace("\r\n", "\n").Replace('\r', '\n').Split('\n')
            .Where(l => !(l.TrimStart().StartsWith("Copyright", StringComparison.Ordinal) && l.Contains('<')))
            .Select(l => l.TrimEnd());
        var text = string.Join("\n", lines).Trim('\n');
        while (text.Contains("\n\n\n"))
        {
            text = text.Replace("\n\n\n", "\n\n");
        }

        return text;
    }
}
