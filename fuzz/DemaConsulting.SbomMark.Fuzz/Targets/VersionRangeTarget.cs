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

namespace DemaConsulting.SbomMark.Fuzz.Targets;

/// <summary>
///     Fuzz target for NuGet versions and version ranges: the first line of the input is a range, the second a
///     version.
/// </summary>
/// <remarks>
///     NuGet versions and ranges come from nuspec dependencies, assets files, <c>packages.config</c> files and the
///     reviewed license conclusions of the caller. The target parses and normalizes the version, evaluates the range
///     against it and against a fixed version, takes the minimum of the range, and parses the range as a reviewed
///     version range and tests both versions against it. None of these may throw: a text that is not a version or
///     a range is refused with <c>false</c> or <c>null</c> by design.
/// </remarks>
internal static class VersionRangeTarget
{
    /// <summary>
    ///     A fixed version with a prerelease label and build metadata.
    /// </summary>
    private static readonly NuGetVersion FixedVersion = NuGetVersion.TryParse("1.2.3-beta.1+build", out var fixedVersion)
        ? fixedVersion
        : throw new InvalidOperationException("The fixed version of the fuzz target is not a NuGet version");

    /// <summary>
    ///     Runs the target.
    /// </summary>
    /// <param name="data">The bytes of the input, read as UTF-8: a range, a line feed, and a version.</param>
    internal static void Run(ReadOnlySpan<byte> data)
    {
        // Split the input into the range and the version
        var text = TargetSupport.Decode(data);
        var newline = text.IndexOf('\n', StringComparison.Ordinal);
        var range = newline < 0 ? text : text[..newline];
        var versionText = newline < 0 ? text : text[(newline + 1)..];

        // The version: parse, normalize and compare
        var version = FixedVersion;
        if (NuGetVersion.TryParse(versionText, out var parsed))
        {
            version = parsed;
            _ = parsed.ToNormalizedString();
            _ = parsed.ToIdentityString();
            _ = parsed.CompareTo(FixedVersion);
        }

        _ = NuGetVersion.Normalize(versionText);

        // The range of NuGet: satisfaction and minimum
        _ = NuGetVersion.Satisfies(range, version);
        _ = NuGetVersion.Satisfies(range, FixedVersion);
        _ = NuGetVersion.MinimumOf(range);

        // The range of a reviewed license conclusion
        if (ReviewedVersionRange.TryParse(range, out var reviewed, out _) && reviewed != null)
        {
            _ = reviewed.Contains(version);
            _ = reviewed.Contains(versionText);
            _ = reviewed.Overlaps(reviewed);
            _ = reviewed.ToString();
            _ = reviewed.ToIdentityString();
        }
    }
}
