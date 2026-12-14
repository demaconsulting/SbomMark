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

namespace DemaConsulting.SbomMark.Generation;

/// <summary>
///     The version, or version range, that a reviewed license conclusion covers (decision D55).
/// </summary>
/// <remarks>
///     <para>
///         A license usually changes with a major version, so a review that names a range such as
///         <c>[18.0.0, 19.0.0)</c> stays valid across the routine updates inside it. The notation is NuGet's:
///         <c>[1.0,2.0)</c>, <c>(1.0,2.0]</c>, <c>[1.0,)</c>, <c>(,2.0]</c> and <c>[1.2.3]</c>. The one deliberate difference
///         is the <b>bare</b> version (<c>1.2.3</c>), which NuGet reads as "1.2.3 or higher" and which here means exactly
///         that version, because a review of one version must not silently extend to every later one.
///     </para>
///     <para>
///         Versions are compared with <see cref="NuGetVersion"/>, so <c>1.0</c> equals <c>1.0.0</c>, build metadata is
///         ignored and a pre-release sorts before its release (<c>2.0.0-beta</c> is inside <c>[1.0.0, 2.0.0)</c>; end the
///         range with <c>2.0.0-0</c> to leave the pre-releases of 2.0.0 out). The parser is stricter than NuGet where
///         NuGet is lenient: a floating <c>*</c>, a range without a bound, an inclusive bracket next to an empty bound, an
///         inverted or empty range and anything after the closing bracket are errors, because a conclusion that covers
///         more versions than its author meant is worse than a rejected one. Instances are immutable and thread-safe.
///     </para>
/// </remarks>
internal sealed class ReviewedVersionRange
{
    /// <summary>
    ///     The characters that cannot be part of one version inside a range: the range punctuation, the floating
    ///     wildcard and white space.
    /// </summary>
    private static readonly char[] NotInVersion = ['[', ']', '(', ')', ',', '*'];

    /// <summary>
    ///     Initializes a new instance of the <see cref="ReviewedVersionRange"/> class.
    /// </summary>
    /// <param name="lower">The lower bound, or null for none.</param>
    /// <param name="lowerInclusive">True when the lower bound itself is inside the range.</param>
    /// <param name="upper">The upper bound, or null for none.</param>
    /// <param name="upperInclusive">True when the upper bound itself is inside the range.</param>
    /// <param name="isExact">True for one version (a bare version or <c>[v]</c>).</param>
    /// <param name="isBare">True when the text was a bare version without brackets.</param>
    private ReviewedVersionRange(
        NuGetVersion? lower,
        bool lowerInclusive,
        NuGetVersion? upper,
        bool upperInclusive,
        bool isExact,
        bool isBare)
    {
        Lower = lower;
        LowerInclusive = lowerInclusive;
        Upper = upper;
        UpperInclusive = upperInclusive;
        IsExact = isExact;
        IsBare = isBare;
    }

    /// <summary>
    ///     Gets the lower bound, or null when the range has none.
    /// </summary>
    public NuGetVersion? Lower { get; }

    /// <summary>
    ///     Gets whether the lower bound itself is inside the range.
    /// </summary>
    public bool LowerInclusive { get; }

    /// <summary>
    ///     Gets the upper bound, or null when the range has none.
    /// </summary>
    public NuGetVersion? Upper { get; }

    /// <summary>
    ///     Gets whether the upper bound itself is inside the range.
    /// </summary>
    public bool UpperInclusive { get; }

    /// <summary>
    ///     Gets whether the range holds exactly one version: a bare version or <c>[v]</c>.
    /// </summary>
    public bool IsExact { get; }

    /// <summary>
    ///     Gets whether the text was a bare version, which the messages name a version and not a range.
    /// </summary>
    public bool IsBare { get; }

    /// <summary>
    ///     Tries to parse the version text of a reviewed conclusion.
    /// </summary>
    /// <param name="text">The text: a bare version (exactly that version) or a NuGet version range.</param>
    /// <param name="range">The parsed range when successful; otherwise null.</param>
    /// <param name="error">What is wrong when unsuccessful; otherwise null.</param>
    /// <returns>True when the text is a valid bare version or version range.</returns>
    public static bool TryParse(string? text, out ReviewedVersionRange? range, out string? error)
    {
        range = null;
        error = null;
        var value = text?.Trim();
        if (string.IsNullOrEmpty(value))
        {
            error = "the version is empty";
            return false;
        }

        // A bare version is exactly that version, which differs from NuGet, where it means "that version or higher"
        var opens = value[0] is '[' or '(';
        var closes = value[value.Length - 1] is ']' or ')';
        if (!opens && !closes)
        {
            if (!TryParseVersion(value, out var exact))
            {
                error = "it is neither a package version nor a version range";
                return false;
            }

            range = new ReviewedVersionRange(exact, true, exact, true, true, true);
            return true;
        }

        if (!opens || !closes)
        {
            error = "a version range needs both an opening and a closing bracket";
            return false;
        }

        // The bounds between the brackets: one version is exact, two are a range
        var inclusiveLower = value[0] == '[';
        var inclusiveUpper = value[value.Length - 1] == ']';
        var bounds = value.Substring(1, value.Length - 2).Split(',');
        if (bounds.Length > 2)
        {
            error = "a version range has at most two bounds";
            return false;
        }

        if (bounds.Length == 1)
        {
            if (!inclusiveLower || !inclusiveUpper)
            {
                error = "a single version in a range needs square brackets, as in [1.2.3]";
                return false;
            }

            if (!TryParseVersion(bounds[0], out var only))
            {
                error = "'" + bounds[0].Trim() + "' is not a package version";
                return false;
            }

            range = new ReviewedVersionRange(only, true, only, true, true, false);
            return true;
        }

        return TryParseBounds(bounds[0].Trim(), bounds[1].Trim(), inclusiveLower, inclusiveUpper, out range, out error);
    }

    /// <summary>
    ///     Checks whether a version is inside the range.
    /// </summary>
    /// <param name="version">The version of a component, or null.</param>
    /// <returns>
    ///     True when the version parses as a NuGet version inside the range; a version that does not parse is never
    ///     inside.
    /// </returns>
    public bool Contains(string? version) =>
        NuGetVersion.TryParse(version, out var parsed) && Contains(parsed);

    /// <summary>
    ///     Checks whether a version is inside the range.
    /// </summary>
    /// <param name="version">The version.</param>
    /// <returns>True when the version is not below the lower bound and not above the upper bound.</returns>
    public bool Contains(NuGetVersion version)
    {
        if (Lower != null)
        {
            var compare = version.CompareTo(Lower);
            if (compare < 0 || (compare == 0 && !LowerInclusive))
            {
                return false;
            }
        }

        if (Upper != null)
        {
            var compare = version.CompareTo(Upper);
            if (compare > 0 || (compare == 0 && !UpperInclusive))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    ///     Checks whether some version could be inside this range and another range.
    /// </summary>
    /// <param name="other">The other range.</param>
    /// <returns>
    ///     True when the intersection is not empty. Versions between two bounds are not counted one by one, so two ranges
    ///     whose bounds touch without a gap, such as <c>[1.0, 2.0)</c> and <c>(2.0, 3.0)</c>, do not overlap, while ones
    ///     that share a bound that both include do.
    /// </returns>
    public bool Overlaps(ReviewedVersionRange other)
    {
        // The intersection starts at the higher lower bound and ends at the lower upper bound
        var (lower, lowerInclusive) = HigherLower(this, other);
        var (upper, upperInclusive) = LowerUpper(this, other);
        if (lower == null || upper == null)
        {
            return true;
        }

        var compare = lower.CompareTo(upper);
        return compare < 0 || (compare == 0 && lowerInclusive && upperInclusive);
    }

    /// <summary>
    ///     Renders the canonical text: the normalized versions in the form <c>[1.0.0, 2.0.0)</c>, and a single version
    ///     as <c>[1.2.3]</c>, so that two spellings of one range have one text (the duplicate check uses it).
    /// </summary>
    /// <returns>The canonical text.</returns>
    public override string ToString()
    {
        if (IsExact)
        {
            return "[" + Lower!.ToNormalizedString() + "]";
        }

        return (LowerInclusive ? "[" : "(") + Lower?.ToNormalizedString() + ", " + Upper?.ToNormalizedString() +
               (UpperInclusive ? "]" : ")");
    }

    /// <summary>
    ///     Renders the identity text of the range: the layout of <see cref="ToString"/> with each bound in the identity
    ///     form of <see cref="NuGetVersion.ToIdentityString"/> (release labels in lower case and numeric labels without
    ///     leading zeros), so that two ranges that compare as the same range have the same text. The duplicate check of
    ///     the conclusions uses it as a key; <see cref="ToString"/> keeps the case that the person wrote.
    /// </summary>
    /// <returns>The identity text.</returns>
    public string ToIdentityString()
    {
        if (IsExact)
        {
            return "[" + Lower!.ToIdentityString() + "]";
        }

        return (LowerInclusive ? "[" : "(") + Lower?.ToIdentityString() + ", " + Upper?.ToIdentityString() +
               (UpperInclusive ? "]" : ")");
    }

    /// <summary>
    ///     Parses the two bounds of a range and checks them against each other.
    /// </summary>
    /// <param name="lowerText">The text of the lower bound, empty for none.</param>
    /// <param name="upperText">The text of the upper bound, empty for none.</param>
    /// <param name="inclusiveLower">True when the range opens with a square bracket.</param>
    /// <param name="inclusiveUpper">True when the range closes with a square bracket.</param>
    /// <param name="range">The range when successful; otherwise null.</param>
    /// <param name="error">What is wrong when unsuccessful; otherwise null.</param>
    /// <returns>True when the bounds make a non-empty range.</returns>
    private static bool TryParseBounds(
        string lowerText,
        string upperText,
        bool inclusiveLower,
        bool inclusiveUpper,
        out ReviewedVersionRange? range,
        out string? error)
    {
        range = null;
        error = null;
        if (lowerText.Length == 0 && upperText.Length == 0)
        {
            error = "a version range needs at least one bound; leave the version out to cover every version";
            return false;
        }

        // A missing bound is open; a square bracket next to nothing is a mistake, so it is not guessed
        if ((lowerText.Length == 0 && inclusiveLower) || (upperText.Length == 0 && inclusiveUpper))
        {
            error = "a missing bound needs a round bracket, as in (,2.0] or [1.0,)";
            return false;
        }

        NuGetVersion? lower = null;
        if (lowerText.Length > 0 && !TryParseVersion(lowerText, out lower))
        {
            error = "'" + lowerText + "' is not a package version";
            return false;
        }

        NuGetVersion? upper = null;
        if (upperText.Length > 0 && !TryParseVersion(upperText, out upper))
        {
            error = "'" + upperText + "' is not a package version";
            return false;
        }

        // An inverted range, or one that no version can satisfy, is a mistake
        if (lower != null && upper != null)
        {
            var compare = lower.CompareTo(upper);
            if (compare > 0)
            {
                error = "the lower bound is higher than the upper bound";
                return false;
            }

            if (compare == 0 && !(inclusiveLower && inclusiveUpper))
            {
                error = "the range holds no version; use [" + lowerText + "] for one version";
                return false;
            }
        }

        range = new ReviewedVersionRange(
            lower,
            inclusiveLower,
            upper,
            inclusiveUpper,
            lower != null && upper != null && lower.CompareTo(upper) == 0,
            false);
        return true;
    }

    /// <summary>
    ///     Parses one version of a range after checking its complete syntax, because the shared
    ///     <see cref="NuGetVersion.TryParse"/> is lenient (it drops everything after the first <c>+</c> unchecked and
    ///     accepts any character in a release label), which suits the versions of packages that a build reads but not a
    ///     version that a person writes to say what was reviewed (decision D55).
    /// </summary>
    /// <param name="text">The version text.</param>
    /// <param name="version">The version when successful.</param>
    /// <returns>True when the text is one valid NuGet version.</returns>
    private static bool TryParseVersion(string text, out NuGetVersion? version)
    {
        var value = text.Trim();
        version = null;
        return value.IndexOfAny(NotInVersion) < 0 &&
               !value.Any(char.IsWhiteSpace) &&
               HasValidLabels(value) &&
               NuGetVersion.TryParse(value, out version);
    }

    /// <summary>
    ///     Checks the release labels and the build metadata of a version text as SemVer 2.0 and NuGet define them: one
    ///     <c>+</c> at most, a non-empty dot-separated list of identifiers of ASCII letters, digits and hyphens after the
    ///     <c>-</c> and after the <c>+</c>, and no leading zero in a numeric release label (NuGet refuses
    ///     <c>1.0.0-01</c>; a leading zero is allowed in the build metadata).
    /// </summary>
    /// <param name="value">The version text without white space.</param>
    /// <returns>True when the labels and the metadata are valid; the numeric parts are left to the parser.</returns>
    private static bool HasValidLabels(string value)
    {
        // Build metadata: after the first '+', which must be the only one
        var plus = value.IndexOf('+');
        if (plus >= 0 && !AreIdentifiers(value.Substring(plus + 1), false))
        {
            return false;
        }

        // Release labels: after the first '-' of what remains
        var core = plus < 0 ? value : value.Substring(0, plus);
        var dash = core.IndexOf('-');
        return dash < 0 || AreIdentifiers(core.Substring(dash + 1), true);
    }

    /// <summary>
    ///     Checks a dot-separated list of identifiers.
    /// </summary>
    /// <param name="list">The text after the <c>-</c> or the <c>+</c>.</param>
    /// <param name="release">True for release labels, whose numeric identifiers have no leading zero.</param>
    /// <returns>True when the list is not empty and every identifier is valid.</returns>
    private static bool AreIdentifiers(string list, bool release) =>
        list.Split('.').All(identifier =>
            identifier.Length > 0 &&
            identifier.All(c => char.IsAsciiLetterOrDigit(c) || c == '-') &&
            !(release && identifier.Length > 1 && identifier[0] == '0' && identifier.All(char.IsAsciiDigit)));

    /// <summary>
    ///     Gets the higher of the two lower bounds, which is where the intersection starts.
    /// </summary>
    /// <param name="left">The first range.</param>
    /// <param name="right">The second range.</param>
    /// <returns>The bound (null for none) and whether it is inclusive in the intersection.</returns>
    private static (NuGetVersion? Bound, bool Inclusive) HigherLower(ReviewedVersionRange left, ReviewedVersionRange right)
    {
        if (left.Lower == null)
        {
            return (right.Lower, right.LowerInclusive);
        }

        if (right.Lower == null)
        {
            return (left.Lower, left.LowerInclusive);
        }

        var compare = left.Lower.CompareTo(right.Lower);
        if (compare == 0)
        {
            return (left.Lower, left.LowerInclusive && right.LowerInclusive);
        }

        return compare > 0 ? (left.Lower, left.LowerInclusive) : (right.Lower, right.LowerInclusive);
    }

    /// <summary>
    ///     Gets the lower of the two upper bounds, which is where the intersection ends.
    /// </summary>
    /// <param name="left">The first range.</param>
    /// <param name="right">The second range.</param>
    /// <returns>The bound (null for none) and whether it is inclusive in the intersection.</returns>
    private static (NuGetVersion? Bound, bool Inclusive) LowerUpper(ReviewedVersionRange left, ReviewedVersionRange right)
    {
        if (left.Upper == null)
        {
            return (right.Upper, right.UpperInclusive);
        }

        if (right.Upper == null)
        {
            return (left.Upper, left.UpperInclusive);
        }

        var compare = left.Upper.CompareTo(right.Upper);
        if (compare == 0)
        {
            return (left.Upper, left.UpperInclusive && right.UpperInclusive);
        }

        return compare < 0 ? (left.Upper, left.UpperInclusive) : (right.Upper, right.UpperInclusive);
    }
}
