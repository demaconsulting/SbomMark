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

using System.Globalization;

namespace DemaConsulting.SbomMark.Tool.Commands;

/// <summary>
///     A failure of the schema validation that has an SBM code: the document cannot be validated (SBM8002, SBM8003) or
///     the tool is at fault (SBM8004, SBM9001).
/// </summary>
/// <remarks>
///     The codes are in the diagnostic catalog of the core library (8xxx, written by the tool), but the tool cannot
///     create a <see cref="SbomDiagnostic"/> (the public API has no constructor for it), so it carries the code and
///     the message itself, as <see cref="Cli.Context.WriteCodedError"/> writes them. The message is the title of the
///     code, then a colon and the detail, as the catalog builds a message. Part of the <c>SchemaValidator</c> unit. It is
///     public only because an exception type is (rule S3871); the tool has no public API.
/// </remarks>
public sealed class SchemaValidationException : Exception
{
    /// <summary>
    ///     The titles of the codes that the validation uses, as the diagnostic catalog of the core library has them.
    /// </summary>
    private static readonly Dictionary<string, string> Titles = new(StringComparer.Ordinal)
    {
        ["SBM1002"] = "The input is not valid JSON",
        ["SBM1003"] = "The input is not an SBOM",
        ["SBM1004"] = "The SBOM format or version is not supported",
        ["SBM8001"] = "The document violates its JSON schema",
        ["SBM8002"] = "The document is too large or cannot be read for validation",
        ["SBM8003"] = "No JSON schema is embedded for the format or version",
        ["SBM8004"] = "An embedded JSON schema resource is missing",
        ["SBM9001"] = "An internal error occurred",
    };

    /// <summary>
    ///     Initializes a new instance of the <see cref="SchemaValidationException"/> class.
    /// </summary>
    /// <param name="code">The code, such as <c>SBM8003</c>.</param>
    /// <param name="detail">A detail that follows the title of the code.</param>
    /// <param name="innerException">The exception that caused the failure, or null.</param>
    /// <exception cref="ArgumentException">Thrown when <paramref name="code"/> is not one of the codes of the validation.</exception>
    public SchemaValidationException(string code, string? detail, Exception? innerException = null)
        : base(Describe(code, detail), innerException)
    {
        Code = code;
    }

    /// <summary>
    ///     Gets the code of the failure.
    /// </summary>
    public string Code { get; }

    /// <summary>
    ///     Builds the message of a code: the title, then a colon and the detail, or the title and a period.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <param name="detail">The detail, or null.</param>
    /// <returns>The message.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="code"/> is not one of the codes of the validation.</exception>
    public static string Describe(string code, string? detail)
    {
        ArgumentNullException.ThrowIfNull(code);
        if (!Titles.TryGetValue(code, out var title))
        {
            throw new ArgumentException($"The code '{code}' is not a code of the schema validation.", nameof(code));
        }

        return detail == null ? title + "." : string.Format(CultureInfo.InvariantCulture, "{0}: {1}", title, detail);
    }
}
