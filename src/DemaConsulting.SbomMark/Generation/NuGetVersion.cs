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

namespace DemaConsulting.SbomMark.Generation;

/// <summary>
///     A NuGet package version: parsing, normalization (decision D27) and comparison, and the version ranges of
///     nuspec dependencies.
/// </summary>
/// <remarks>
///     Follows the NuGet rules that matter for identity: up to four numeric parts, an optional release label and
///     build metadata. The normalized form drops build metadata and a zero fourth part. Immutable and thread-safe.
/// </remarks>
internal sealed class NuGetVersion : IComparable<NuGetVersion>, IEquatable<NuGetVersion>
{
    /// <summary>
    ///     The numeric parts: major, minor, patch and revision.
    /// </summary>
    private readonly int[] _parts;

    /// <summary>
    ///     The dot-separated release labels, or an empty array for a stable version.
    /// </summary>
    private readonly string[] _release;

    /// <summary>
    ///     Initializes a new instance of the <see cref="NuGetVersion"/> class.
    /// </summary>
    /// <param name="parts">The four numeric parts.</param>
    /// <param name="release">The release labels.</param>
    private NuGetVersion(int[] parts, string[] release)
    {
        _parts = parts;
        _release = release;
    }

    /// <summary>
    ///     Tries to parse a version.
    /// </summary>
    /// <param name="text">The version text; null fails.</param>
    /// <param name="version">The parsed version when successful.</param>
    /// <returns>True when the text is a valid NuGet version.</returns>
    public static bool TryParse(string? text, out NuGetVersion version)
    {
        version = null!;
        var value = text?.Trim();
        if (value is null || value.Length == 0)
        {
            return false;
        }

        // Drop the build metadata and split the release labels
        var plus = value.IndexOf('+');
        if (plus >= 0)
        {
            value = value.Substring(0, plus);
        }

        var release = Array.Empty<string>();
        var dash = value.IndexOf('-');
        if (dash >= 0)
        {
            var label = value.Substring(dash + 1);
            value = value.Substring(0, dash);
            if (label.Length == 0)
            {
                return false;
            }

            release = label.Split('.');
            if (release.Any(l => l.Length == 0))
            {
                return false;
            }
        }

        var numbers = value.Split('.');
        if (numbers.Length is < 1 or > 4)
        {
            return false;
        }

        var parts = new int[4];
        for (var i = 0; i < numbers.Length; i++)
        {
            if (!int.TryParse(numbers[i], NumberStyles.None, CultureInfo.InvariantCulture, out parts[i]))
            {
                return false;
            }
        }

        version = new NuGetVersion(parts, release);
        return true;
    }

    /// <summary>
    ///     Normalizes a version text: three numeric parts (a fourth only when it is not zero), the release labels
    ///     and no build metadata. Text that is not a version is returned trimmed.
    /// </summary>
    /// <param name="text">The version text.</param>
    /// <returns>The normalized version.</returns>
    public static string Normalize(string text) =>
        TryParse(text, out var version) ? version.ToNormalizedString() : text.Trim();

    /// <summary>
    ///     Checks whether two version texts are the same version by NuGet's rules: equal by precedence, so that a
    ///     numeric release label without its leading zeros and a label in another case are the same
    ///     (<c>1.0.0-Beta.01</c> and <c>1.0.0-beta.1</c>), and build metadata and a zero fourth part do not count. Text
    ///     that is not a version is compared as trimmed text without regard to case.
    /// </summary>
    /// <param name="left">The first version text.</param>
    /// <param name="right">The second version text.</param>
    /// <returns>True when both texts are the same version.</returns>
    public static bool AreEqual(string? left, string? right) =>
        TryParse(left, out var first) && TryParse(right, out var second)
            ? first.Equals(second)
            : string.Equals(left?.Trim(), right?.Trim(), StringComparison.OrdinalIgnoreCase);

    /// <summary>
    ///     Renders the normalized form.
    /// </summary>
    /// <returns>The normalized version.</returns>
    public string ToNormalizedString()
    {
        var text = string.Format(CultureInfo.InvariantCulture, "{0}.{1}.{2}", _parts[0], _parts[1], _parts[2]);
        if (_parts[3] != 0)
        {
            text += "." + _parts[3].ToString(CultureInfo.InvariantCulture);
        }

        return _release.Length == 0 ? text : text + "-" + string.Join(".", _release);
    }

    /// <summary>
    ///     Renders the identity form of the version: the normalized form with the release labels as
    ///     <see cref="CompareTo"/> sees them, so that two versions are equal exactly when their identity forms are equal.
    /// </summary>
    /// <returns>
    ///     The normalized version with lower-case alphanumeric labels and numeric labels without leading zeros
    ///     (<c>1.0.0-Beta.01</c> and <c>1.0.0.0-beta.1</c> both give <c>1.0.0-beta.1</c>).
    /// </returns>
    public string ToIdentityString()
    {
        var text = ToNormalizedString();
        if (_release.Length == 0)
        {
            return text;
        }

        var labels = _release.Select(IdentityLabel);
        return text.Substring(0, text.IndexOf('-')) + "-" + string.Join(".", labels);
    }

    /// <summary>
    ///     Gives a release label in the form that <see cref="CompareLabel"/> compares: a numeric label without leading
    ///     zeros (<c>0</c> for zeros only), any other label in lower case.
    /// </summary>
    /// <param name="label">The release label.</param>
    /// <returns>The identity form of the label.</returns>
    private static string IdentityLabel(string label)
    {
        if (!IsNumericLabel(label))
        {
            return label.ToLowerInvariant();
        }

        var digits = label.TrimStart('0');
        return digits.Length == 0 ? "0" : digits;
    }

    /// <summary>
    ///     Compares this version with another in NuGet's precedence order.
    /// </summary>
    /// <param name="other">The other version, or null (which is lower).</param>
    /// <returns>A negative number, zero or a positive number as this version is lower, equal or higher.</returns>
    public int CompareTo(NuGetVersion? other)
    {
        if (other is null)
        {
            return 1;
        }

        for (var i = 0; i < 4; i++)
        {
            var compare = _parts[i].CompareTo(other._parts[i]);
            if (compare != 0)
            {
                return compare;
            }
        }

        // A stable version is greater than any of its pre-releases
        if (_release.Length == 0 || other._release.Length == 0)
        {
            return other._release.Length.CompareTo(_release.Length);
        }

        for (var i = 0; i < Math.Min(_release.Length, other._release.Length); i++)
        {
            var compare = CompareLabel(_release[i], other._release[i]);
            if (compare != 0)
            {
                return compare;
            }
        }

        return _release.Length.CompareTo(other._release.Length);
    }

    /// <inheritdoc />
    public bool Equals(NuGetVersion? other) => CompareTo(other) == 0;

    /// <inheritdoc />
    public override bool Equals(object? obj) => Equals(obj as NuGetVersion);

    /// <inheritdoc />
    /// <remarks>
    ///     Consistent with <see cref="CompareTo"/>: numeric release labels hash by value and the others without regard
    ///     to case.
    /// </remarks>
    public override int GetHashCode()
    {
        var hash = 17;
        foreach (var part in _parts)
        {
            hash = unchecked((hash * 31) + part);
        }

        foreach (var labelHash in _release.Select(LabelHash))
        {
            hash = unchecked((hash * 31) + labelHash);
        }

        return hash;
    }

    /// <summary>
    ///     Gets the hash code of a release label, consistent with <see cref="CompareLabel"/>.
    /// </summary>
    /// <param name="label">The release label.</param>
    /// <returns>The hash of the number for a numeric label, otherwise the hash without regard to case.</returns>
    private static int LabelHash(string label) =>
        IsNumericLabel(label)
            ? StringComparer.Ordinal.GetHashCode(label.TrimStart('0'))
            : StringComparer.OrdinalIgnoreCase.GetHashCode(label);

    /// <summary>
    ///     Tests two versions for equality.
    /// </summary>
    /// <param name="left">The first version.</param>
    /// <param name="right">The second version.</param>
    /// <returns>True when both are null or <see cref="Equals(NuGetVersion?)"/> holds.</returns>
    public static bool operator ==(NuGetVersion? left, NuGetVersion? right) => left is null ? right is null : left.Equals(right);

    /// <summary>
    ///     Tests two versions for inequality.
    /// </summary>
    /// <param name="left">The first version.</param>
    /// <param name="right">The second version.</param>
    /// <returns>True when the versions are not equal.</returns>
    public static bool operator !=(NuGetVersion? left, NuGetVersion? right) => !(left == right);

    /// <summary>
    ///     Tests whether the first version is lower; null is lower than any version.
    /// </summary>
    /// <param name="left">The first version.</param>
    /// <param name="right">The second version.</param>
    /// <returns>True when the first version is lower.</returns>
    public static bool operator <(NuGetVersion? left, NuGetVersion? right) => left is null ? right is not null : left.CompareTo(right) < 0;

    /// <summary>
    ///     Tests whether the first version is lower or equal.
    /// </summary>
    /// <param name="left">The first version.</param>
    /// <param name="right">The second version.</param>
    /// <returns>True when the first version is not higher.</returns>
    public static bool operator <=(NuGetVersion? left, NuGetVersion? right) => left is null || left.CompareTo(right) <= 0;

    /// <summary>
    ///     Tests whether the first version is higher.
    /// </summary>
    /// <param name="left">The first version.</param>
    /// <param name="right">The second version.</param>
    /// <returns>True when the first version is higher.</returns>
    public static bool operator >(NuGetVersion? left, NuGetVersion? right) => left is not null && left.CompareTo(right) > 0;

    /// <summary>
    ///     Tests whether the first version is higher or equal.
    /// </summary>
    /// <param name="left">The first version.</param>
    /// <param name="right">The second version.</param>
    /// <returns>True when the first version is not lower.</returns>
    public static bool operator >=(NuGetVersion? left, NuGetVersion? right) => left is null ? right is null : left.CompareTo(right) >= 0;

    /// <summary>
    ///     Checks whether a version lies inside a NuGet version range.
    /// </summary>
    /// <param name="range">
    ///     The range text: <c>1.0</c> (1.0 or higher), <c>[1.0]</c>, <c>[1.0,2.0)</c> and the other bracket forms. A
    ///     floating or unparsable range is treated as satisfied, because the check only exists to detect a stale
    ///     restore.
    /// </param>
    /// <param name="version">The version to test.</param>
    /// <returns>True when the version is inside the range.</returns>
    public static bool Satisfies(string? range, NuGetVersion version)
    {
        var text = range?.Trim();
        if (text is null || text.Length == 0 || text.Contains('*'))
        {
            return true;
        }

        var first = text[0];
        if (first is not ('[' or '('))
        {
            return !TryParse(text, out var minimum) || version.CompareTo(minimum) >= 0;
        }

        var last = text[text.Length - 1];
        if (last is not (']' or ')'))
        {
            return true;
        }

        var bounds = text.Substring(1, text.Length - 2).Split(',');
        if (bounds.Length == 1)
        {
            return !TryParse(bounds[0], out var exact) || version.CompareTo(exact) == 0;
        }

        return bounds.Length != 2 ||
               (AboveLowerBound(version, bounds[0], first == '(') && BelowUpperBound(version, bounds[1], last == ')'));
    }

    /// <summary>
    ///     Checks a version against the lower bound of a range.
    /// </summary>
    /// <param name="version">The version to test.</param>
    /// <param name="bound">The bound text; an unparsable bound allows every version.</param>
    /// <param name="exclusive">True when the bound itself is not allowed.</param>
    /// <returns>True when the version is not below the bound.</returns>
    private static bool AboveLowerBound(NuGetVersion version, string bound, bool exclusive)
    {
        if (!TryParse(bound, out var lower))
        {
            return true;
        }

        var compare = version.CompareTo(lower);
        return !(compare < 0 || (compare == 0 && exclusive));
    }

    /// <summary>
    ///     Checks a version against the upper bound of a range.
    /// </summary>
    /// <param name="version">The version to test.</param>
    /// <param name="bound">The bound text; an unparsable bound allows every version.</param>
    /// <param name="exclusive">True when the bound itself is not allowed.</param>
    /// <returns>True when the version is not above the bound.</returns>
    private static bool BelowUpperBound(NuGetVersion version, string bound, bool exclusive)
    {
        if (!TryParse(bound, out var upper))
        {
            return true;
        }

        var compare = version.CompareTo(upper);
        return !(compare > 0 || (compare == 0 && exclusive));
    }

    /// <summary>
    ///     Gets the lowest version that a NuGet version range allows, which is the version that a package of the same
    ///     release declares for its sibling (<c>1.0.0</c> or <c>[1.0.0, )</c>).
    /// </summary>
    /// <param name="range">The range text.</param>
    /// <returns>The lower bound when the range has an inclusive one, else null (no bound, an exclusive bound or a floating range).</returns>
    public static string? MinimumOf(string? range)
    {
        var text = range?.Trim();
        if (text is null || text.Length == 0 || text.Contains('*'))
        {
            return null;
        }

        if (text[0] is not ('[' or '('))
        {
            return TryParse(text, out _) ? text : null;
        }

        if (text[0] != '[' || text[text.Length - 1] is not (']' or ')'))
        {
            return null;
        }

        var lower = text.Substring(1, text.Length - 2).Split(',')[0].Trim();
        return TryParse(lower, out _) ? lower : null;
    }

    /// <summary>
    ///     Compares two release labels: numeric labels numerically and before alphanumeric ones, then ignoring case.
    /// </summary>
    /// <param name="left">The first label.</param>
    /// <param name="right">The second label.</param>
    /// <returns>The comparison result.</returns>
    private static int CompareLabel(string left, string right)
    {
        var leftNumeric = IsNumericLabel(left);
        var rightNumeric = IsNumericLabel(right);
        if (leftNumeric && rightNumeric)
        {
            // Numeric labels have no size limit (SemVer 2.0), so compare them as digit strings: without leading zeros,
            // the longer one is the greater, and equal lengths compare digit by digit
            var leftDigits = left.TrimStart('0');
            var rightDigits = right.TrimStart('0');
            var length = leftDigits.Length.CompareTo(rightDigits.Length);
            return length != 0 ? length : string.CompareOrdinal(leftDigits, rightDigits);
        }

        if (leftNumeric != rightNumeric)
        {
            return leftNumeric ? -1 : 1;
        }

        return string.Compare(left, right, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Tells whether a release label is numeric: one or more ASCII digits and nothing else.
    /// </summary>
    /// <param name="label">The release label.</param>
    /// <returns>True for a label of digits only, whatever its length.</returns>
    private static bool IsNumericLabel(string label) =>
        label.Length > 0 && label.All(c => c is >= '0' and <= '9');
}
