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


namespace DemaConsulting.SbomMark.Model;

/// <summary>
///     The kinds of license value.
/// </summary>
internal enum LicenseValueKind
{
    /// <summary>No determination was made (SPDX <c>NOASSERTION</c>).</summary>
    NoAssertion,

    /// <summary>There is no license (SPDX <c>NONE</c>).</summary>
    None,

    /// <summary>A license expression.</summary>
    Expression,
}

/// <summary>
///     A license value of the model: NOASSERTION, NONE or a parsed SPDX license expression.
/// </summary>
/// <remarks>
///     NOASSERTION ("no determination was made") and NONE ("there is no license") mean different things and are kept
///     apart. Instances are immutable and thread-safe, and compare by their canonical text.
/// </remarks>
internal sealed class LicenseValue : IEquatable<LicenseValue>
{
    /// <summary>
    ///     The SPDX text of <see cref="LicenseValueKind.NoAssertion"/>.
    /// </summary>
    public const string NoAssertionText = "NOASSERTION";

    /// <summary>
    ///     The SPDX text of <see cref="LicenseValueKind.None"/>.
    /// </summary>
    public const string NoneText = "NONE";

    /// <summary>
    ///     Initializes a new instance of the <see cref="LicenseValue"/> class.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <param name="expression">The expression for <see cref="LicenseValueKind.Expression"/>; otherwise null.</param>
    private LicenseValue(LicenseValueKind kind, LicenseExpression? expression)
    {
        Kind = kind;
        Expression = expression;
    }

    /// <summary>
    ///     Gets the NOASSERTION value.
    /// </summary>
    public static LicenseValue NoAssertion { get; } = new(LicenseValueKind.NoAssertion, null);

    /// <summary>
    ///     Gets the NONE value.
    /// </summary>
    public static LicenseValue None { get; } = new(LicenseValueKind.None, null);

    /// <summary>
    ///     Gets the kind of the value.
    /// </summary>
    public LicenseValueKind Kind { get; }

    /// <summary>
    ///     Gets the expression, or null unless <see cref="Kind"/> is <see cref="LicenseValueKind.Expression"/>.
    /// </summary>
    public LicenseExpression? Expression { get; }

    /// <summary>
    ///     Gets whether the value is an expression.
    /// </summary>
    public bool IsExpression => Kind == LicenseValueKind.Expression;

    /// <summary>
    ///     Creates a value from a parsed expression.
    /// </summary>
    /// <param name="expression">The expression. Must not be null.</param>
    /// <returns>The value.</returns>
    public static LicenseValue Of(LicenseExpression expression)
    {
        ArgumentNullException.ThrowIfNull(expression);
        return new LicenseValue(LicenseValueKind.Expression, expression);
    }

    /// <summary>
    ///     Parses a license value.
    /// </summary>
    /// <param name="text">The text: NOASSERTION, NONE (any letter case) or an SPDX license expression.</param>
    /// <returns>The value.</returns>
    /// <exception cref="FormatException">Thrown when the text is neither keyword nor a valid expression.</exception>
    public static LicenseValue Parse(string text) =>
        TryParse(text, out var value, out var error) ? value : throw new FormatException(error);

    /// <summary>
    ///     Tries to parse a license value.
    /// </summary>
    /// <param name="text">The text: NOASSERTION, NONE (any letter case) or an SPDX license expression.</param>
    /// <param name="value">The value when successful; otherwise <see cref="NoAssertion"/>.</param>
    /// <param name="error">A description of the problem when unsuccessful; otherwise null.</param>
    /// <returns>True when the text is valid.</returns>
    public static bool TryParse(string? text, out LicenseValue value, out string? error)
    {
        var trimmed = text?.Trim();
        value = NoAssertion;
        error = null;

        // The two keywords are checked before the expression grammar
        if (string.Equals(trimmed, NoAssertionText, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (string.Equals(trimmed, NoneText, StringComparison.OrdinalIgnoreCase))
        {
            value = None;
            return true;
        }

        if (!LicenseExpression.TryParse(trimmed, out var expression, out error))
        {
            return false;
        }

        value = Of(expression!);
        return true;
    }

    /// <summary>
    ///     Gets the SPDX text of the value.
    /// </summary>
    /// <returns><c>NOASSERTION</c>, <c>NONE</c> or the canonical expression.</returns>
    public override string ToString() => Kind switch
    {
        LicenseValueKind.NoAssertion => NoAssertionText,
        LicenseValueKind.None => NoneText,
        _ => Expression!.ToString(),
    };

    /// <inheritdoc/>
    public bool Equals(LicenseValue? other) =>
        other is not null && string.Equals(ToString(), other.ToString(), StringComparison.Ordinal);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as LicenseValue);

    /// <inheritdoc/>
    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(ToString());
}
