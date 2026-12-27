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

namespace DemaConsulting.SbomMark.Model;

/// <summary>
///     The binary operators of an SPDX license expression.
/// </summary>
internal enum LicenseOperator
{
    /// <summary>The conjunctive operator: all operands apply.</summary>
    And,

    /// <summary>The disjunctive operator: any operand may be chosen.</summary>
    Or,
}

/// <summary>
///     A parsed SPDX license expression (SPDX 2.3 Annex D), as an immutable tree.
/// </summary>
/// <remarks>
///     <para>
///         Both formats carry SPDX license expressions, and an invalid expression makes an SBOM invalid, so every
///         expression is parsed and validated against the embedded <see cref="SpdxLicenseList"/> before it enters the
///         model. The tree lets the writers tell a single listed identifier, a single <c>LicenseRef-</c> and a
///         compound expression apart (CycloneDX writes each differently), and lets later conformance checks evaluate
///         <c>OR</c> and <c>AND</c>.
///     </para>
///     <para>
///         The grammar is: <c>or := and ("OR" and)*</c>, <c>and := with ("AND" with)*</c>,
///         <c>with := simple ["WITH" exception] | "(" or ")"</c>, and <c>simple := id ["+"] | LicenseRef-x |
///         DocumentRef-y:LicenseRef-x</c>. Operators match in any letter case and identifiers match the list
///         case-insensitively; <see cref="ToString"/> returns the canonical spelling with uppercase operators and only
///         the parentheses that precedence needs. A chain of one operator is built as a balanced tree, so the depth of
///         a tree grows with the logarithm of its terms, and parentheses may nest at most
///         <see cref="MaxNestingDepth"/> levels; a deeper expression is invalid. Instances are immutable and thread-safe.
///     </para>
/// </remarks>
internal abstract class LicenseExpression
{
    /// <summary>
    ///     The prefix of a license reference that is not on the SPDX License List.
    /// </summary>
    public const string LicenseRefPrefix = "LicenseRef-";

    /// <summary>
    ///     The prefix of a reference to another SPDX document.
    /// </summary>
    public const string DocumentRefPrefix = "DocumentRef-";

    /// <summary>
    ///     The deepest nesting of parentheses that an expression may have.
    /// </summary>
    /// <remarks>
    ///     The parser descends once per level of parentheses, so an expression nested many thousands of levels deep
    ///     would overflow the stack and end the process, which no caller can catch. 64 levels is the nesting limit
    ///     that SbomMark applies to its JSON and YAML inputs too, far beyond any real license expression.
    /// </remarks>
    internal const int MaxNestingDepth = 64;

    /// <summary>
    ///     Gets whether the expression is a single listed license identifier without <c>+</c> or an exception.
    /// </summary>
    public virtual bool IsSingleListedId => false;

    /// <summary>
    ///     Gets whether the expression is a single local <c>LicenseRef-</c> (without a document reference).
    /// </summary>
    public virtual bool IsSingleLicenseRef => false;

    /// <summary>
    ///     Gets whether the expression is neither a single listed identifier nor a single license reference.
    /// </summary>
    public bool IsCompound => !IsSingleListedId && !IsSingleLicenseRef;

    /// <summary>
    ///     Gets the precedence of the node for rendering: higher binds tighter.
    /// </summary>
    internal abstract int Precedence { get; }

    /// <summary>
    ///     Parses an SPDX license expression.
    /// </summary>
    /// <param name="text">The expression text.</param>
    /// <returns>The parsed expression.</returns>
    /// <exception cref="FormatException">Thrown when the text is not a valid expression.</exception>
    public static LicenseExpression Parse(string text) =>
        TryParse(text, out var expression, out var error) ? expression! : throw new FormatException(error);

    /// <summary>
    ///     Tries to parse an SPDX license expression.
    /// </summary>
    /// <param name="text">The expression text; null or blank text fails.</param>
    /// <param name="expression">The parsed expression when successful; otherwise null.</param>
    /// <param name="error">A description of the problem when unsuccessful; otherwise null.</param>
    /// <returns>True when the text is a valid expression whose identifiers are on the list.</returns>
    public static bool TryParse(string? text, out LicenseExpression? expression, out string? error)
    {
        expression = null;
        if (text is null || text.Trim().Length == 0)
        {
            error = "The license expression is empty.";
            return false;
        }

        try
        {
            // Parse the whole token stream; trailing tokens are an error
            var parser = new Parser(Tokenize(text));
            var result = parser.ParseOr();
            if (!parser.AtEnd)
            {
                throw new FormatException($"Unexpected '{parser.Peek}' in the license expression '{text}'.");
            }

            expression = result;
            error = null;
            return true;
        }
        catch (FormatException ex)
        {
            error = ex.Message;
            return false;
        }
    }

    /// <summary>
    ///     Gets the local <c>LicenseRef-</c> identifiers that the expression uses, in order of appearance.
    /// </summary>
    /// <returns>The license references without document references.</returns>
    public IEnumerable<string> GetLicenseRefs()
    {
        var found = new List<string>();
        Collect(this, found);
        return found.Distinct(StringComparer.Ordinal);

        // Walk the tree depth first
        static void Collect(LicenseExpression node, List<string> found)
        {
            switch (node)
            {
                case LicenseRefExpression { DocumentRef: null } reference:
                    found.Add(reference.LicenseRef);
                    break;
                case WithExpression with:
                    Collect(with.License, found);
                    break;
                case CompoundExpression compound:
                    Collect(compound.Left, found);
                    Collect(compound.Right, found);
                    break;
                default:
                    break;
            }
        }
    }

    /// <summary>
    ///     Gets the distinct atomic license identifiers of the expression: the listed SPDX identifiers (without
    ///     <c>+</c>) and the license references (with their document reference), but not the exception identifiers.
    /// </summary>
    /// <returns>The identifiers in order of appearance.</returns>
    internal IEnumerable<string> GetAtomicIds()
    {
        var found = new List<string>();
        Collect(this, found);
        return found.Distinct(StringComparer.Ordinal);

        // Walk the tree depth first
        static void Collect(LicenseExpression node, List<string> found)
        {
            switch (node)
            {
                case LicenseIdExpression id:
                    found.Add(id.Id);
                    break;
                case LicenseRefExpression reference:
                    found.Add(reference.ToString());
                    break;
                case WithExpression with:
                    Collect(with.License, found);
                    break;
                case CompoundExpression compound:
                    Collect(compound.Left, found);
                    Collect(compound.Right, found);
                    break;
                default:
                    break;
            }
        }
    }

    /// <summary>
    ///     Joins operands with one operator into a balanced tree.
    /// </summary>
    /// <remarks>
    ///     <c>AND</c> and <c>OR</c> are associative, so the shape of a chain does not change its meaning or its
    ///     canonical text (operands of the same operator are never parenthesized). A balanced tree keeps the depth of a
    ///     chain of n operands at log2(n), so the recursive walks over a tree (the rendering, the license policy, the
    ///     writers) stay shallow even for an expression of many thousands of terms, where a chain built left to right
    ///     would be n levels deep and could overflow the stack.
    /// </remarks>
    /// <param name="op">The operator.</param>
    /// <param name="operands">The operands, in order; at least one.</param>
    /// <returns>The single operand, or the balanced tree of the operands in their order.</returns>
    /// <exception cref="ArgumentException">Thrown when there is no operand.</exception>
    internal static LicenseExpression Join(LicenseOperator op, IReadOnlyList<LicenseExpression> operands)
    {
        if (operands.Count == 0)
        {
            throw new ArgumentException("At least one operand is required.", nameof(operands));
        }

        return JoinRange(0, operands.Count);

        // Split the range in two halves until one operand remains; the recursion is log2(n) deep
        LicenseExpression JoinRange(int start, int count)
        {
            if (count == 1)
            {
                return operands[start];
            }

            var half = count / 2;
            return new CompoundExpression(op, JoinRange(start, half), JoinRange(start + half, count - half));
        }
    }

    /// <summary>
    ///     Gets the canonical text of the expression.
    /// </summary>
    /// <returns>The canonical expression text.</returns>
    public abstract override string ToString();

    /// <summary>
    ///     Splits expression text into words and parentheses.
    /// </summary>
    /// <param name="text">The expression text.</param>
    /// <returns>The tokens.</returns>
    private static List<string> Tokenize(string text)
    {
        var tokens = new List<string>();
        var word = new StringBuilder();
        foreach (var c in text)
        {
            if (c == '(' || c == ')' || char.IsWhiteSpace(c))
            {
                // A parenthesis or whitespace ends the current word
                if (word.Length > 0)
                {
                    tokens.Add(word.ToString());
                    word.Clear();
                }

                if (!char.IsWhiteSpace(c))
                {
                    tokens.Add(c.ToString());
                }
            }
            else
            {
                word.Append(c);
            }
        }

        if (word.Length > 0)
        {
            tokens.Add(word.ToString());
        }

        return tokens;
    }

    /// <summary>
    ///     A recursive-descent parser over the tokens of one expression.
    /// </summary>
    /// <param name="tokens">The tokens to parse.</param>
    private sealed class Parser(List<string> tokens)
    {
        /// <summary>
        ///     The index of the next token.
        /// </summary>
        private int _position;

        /// <summary>
        ///     The number of parentheses that are open at the current token.
        /// </summary>
        private int _depth;

        /// <summary>
        ///     Gets whether every token was consumed.
        /// </summary>
        public bool AtEnd => _position >= tokens.Count;

        /// <summary>
        ///     Gets the next token without consuming it, or an empty string at the end.
        /// </summary>
        public string Peek => AtEnd ? string.Empty : tokens[_position];

        /// <summary>
        ///     Parses a disjunction (the lowest precedence).
        /// </summary>
        /// <returns>The parsed node: a balanced tree when several operands are joined.</returns>
        public LicenseExpression ParseOr()
        {
            var operands = new List<LicenseExpression> { ParseAnd() };
            while (IsOperator("OR"))
            {
                _position++;
                operands.Add(ParseAnd());
            }

            return Join(LicenseOperator.Or, operands);
        }

        /// <summary>
        ///     Parses a conjunction.
        /// </summary>
        /// <returns>The parsed node: a balanced tree when several operands are joined.</returns>
        private LicenseExpression ParseAnd()
        {
            var operands = new List<LicenseExpression> { ParseWith() };
            while (IsOperator("AND"))
            {
                _position++;
                operands.Add(ParseWith());
            }

            return Join(LicenseOperator.And, operands);
        }

        /// <summary>
        ///     Parses a parenthesized expression or a simple license with an optional exception.
        /// </summary>
        /// <returns>The parsed node.</returns>
        /// <exception cref="FormatException">
        ///     Thrown on a syntax error, an unknown identifier, or parentheses nested deeper than
        ///     <see cref="MaxNestingDepth"/>.
        /// </exception>
        private LicenseExpression ParseWith()
        {
            // A parenthesized expression may not take an exception; its depth is bounded before the parser descends
            if (Peek == "(")
            {
                if (++_depth > MaxNestingDepth)
                {
                    throw new FormatException(
                        $"The license expression is nested deeper than {MaxNestingDepth} levels of parentheses.");
                }

                _position++;
                var inner = ParseOr();
                if (Peek != ")")
                {
                    throw new FormatException("A closing parenthesis is missing in the license expression.");
                }

                _position++;
                _depth--;
                return inner;
            }

            var license = ParseSimple();
            if (!IsOperator("WITH"))
            {
                return license;
            }

            // An exception follows WITH and must be a listed exception identifier
            _position++;
            var exception = Next("an exception identifier after WITH");
            if (!SpdxLicenseList.TryGetException(exception, out var canonical, out _))
            {
                throw new FormatException($"'{exception}' is not an SPDX license exception identifier.");
            }

            return new WithExpression(license, canonical!);
        }

        /// <summary>
        ///     Parses a license identifier or a license reference.
        /// </summary>
        /// <returns>The parsed node.</returns>
        /// <exception cref="FormatException">Thrown on a syntax error or an unknown identifier.</exception>
        private LicenseExpression ParseSimple()
        {
            var word = Next("a license identifier");
            if (word is "(" or ")" || IsOperatorWord(word))
            {
                throw new FormatException($"Expected a license identifier but found '{word}'.");
            }

            // A license reference, optionally qualified by a document reference
            var colon = word.IndexOf(':');
            if (word.StartsWith(DocumentRefPrefix, StringComparison.Ordinal) && colon > 0)
            {
                var document = word.Substring(0, colon);
                var reference = word.Substring(colon + 1);
                RequireIdString(document, DocumentRefPrefix.Length);
                RequireLicenseRef(reference);
                return new LicenseRefExpression(document, reference);
            }

            if (word.StartsWith(LicenseRefPrefix, StringComparison.Ordinal))
            {
                RequireLicenseRef(word);
                return new LicenseRefExpression(null, word);
            }

            // Some deprecated identifiers of the list themselves end in "+" (for example GPL-2.0+); the complete
            // token is checked first so that such an identifier is not read as its base identifier plus "or later"
            if (word.EndsWith('+') &&
                SpdxLicenseList.TryGetLicense(word, out var deprecated, out _))
            {
                return new LicenseIdExpression(deprecated!, false);
            }

            // A listed license identifier, optionally followed by "+" (or later)
            var orLater = word.EndsWith('+') && word.Length > 1;
            var id = orLater ? word.Substring(0, word.Length - 1) : word;
            if (SpdxLicenseList.TryGetLicense(id, out var canonical, out _))
            {
                return new LicenseIdExpression(canonical!, orLater);
            }

            throw new FormatException($"'{word}' is not an SPDX license identifier.");
        }

        /// <summary>
        ///     Checks that a reference is <c>LicenseRef-</c> followed by a non-empty id string.
        /// </summary>
        /// <param name="reference">The reference.</param>
        /// <exception cref="FormatException">Thrown when the reference is invalid.</exception>
        private static void RequireLicenseRef(string reference)
        {
            if (!reference.StartsWith(LicenseRefPrefix, StringComparison.Ordinal))
            {
                throw new FormatException($"'{reference}' is not a LicenseRef- reference.");
            }

            RequireIdString(reference, LicenseRefPrefix.Length);
        }

        /// <summary>
        ///     Checks that the text after a prefix is a non-empty SPDX id string (letters, digits, '.' and '-').
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="start">The index where the id string starts.</param>
        /// <exception cref="FormatException">Thrown when the id string is empty or has other characters.</exception>
        private static void RequireIdString(string text, int start)
        {
            if (text.Length <= start ||
                text.Skip(start).Any(c => !(c is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9' or '.' or '-')))
            {
                throw new FormatException($"'{text}' is not a valid SPDX reference.");
            }
        }

        /// <summary>
        ///     Checks whether the next token is the given operator, in any letter case.
        /// </summary>
        /// <param name="op">The operator in uppercase.</param>
        /// <returns>True when the next token is the operator.</returns>
        private bool IsOperator(string op) => !AtEnd && string.Equals(Peek, op, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        ///     Checks whether a word is one of the operators.
        /// </summary>
        /// <param name="word">The word.</param>
        /// <returns>True for AND, OR and WITH in any letter case.</returns>
        private static bool IsOperatorWord(string word) =>
            string.Equals(word, "AND", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(word, "OR", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(word, "WITH", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        ///     Consumes the next token.
        /// </summary>
        /// <param name="expected">What the grammar expects, for the error message.</param>
        /// <returns>The token.</returns>
        /// <exception cref="FormatException">Thrown at the end of the input.</exception>
        private string Next(string expected)
        {
            if (AtEnd)
            {
                throw new FormatException($"The license expression ends where {expected} is expected.");
            }

            return tokens[_position++];
        }
    }
}

/// <summary>
///     A listed SPDX license identifier, optionally with <c>+</c> (this version or later).
/// </summary>
/// <param name="id">The canonical identifier.</param>
/// <param name="orLater">Whether <c>+</c> follows the identifier.</param>
internal sealed class LicenseIdExpression(string id, bool orLater) : LicenseExpression
{
    /// <summary>
    ///     Gets the canonical identifier.
    /// </summary>
    public string Id { get; } = id;

    /// <summary>
    ///     Gets whether the expression means this version or later.
    /// </summary>
    public bool OrLater { get; } = orLater;

    /// <inheritdoc/>
    public override bool IsSingleListedId => !OrLater;

    /// <inheritdoc/>
    internal override int Precedence => 4;

    /// <inheritdoc/>
    public override string ToString() => OrLater ? Id + "+" : Id;
}

/// <summary>
///     A license reference that is not on the SPDX License List.
/// </summary>
/// <param name="documentRef">The <c>DocumentRef-</c> qualifier, or null for a local reference.</param>
/// <param name="licenseRef">The <c>LicenseRef-</c> identifier.</param>
internal sealed class LicenseRefExpression(string? documentRef, string licenseRef) : LicenseExpression
{
    /// <summary>
    ///     Gets the document reference, or null for a local reference.
    /// </summary>
    public string? DocumentRef { get; } = documentRef;

    /// <summary>
    ///     Gets the license reference.
    /// </summary>
    public string LicenseRef { get; } = licenseRef;

    /// <inheritdoc/>
    public override bool IsSingleLicenseRef => DocumentRef == null;

    /// <inheritdoc/>
    internal override int Precedence => 4;

    /// <inheritdoc/>
    public override string ToString() => DocumentRef == null ? LicenseRef : DocumentRef + ":" + LicenseRef;
}

/// <summary>
///     A license with an exception.
/// </summary>
/// <param name="license">The license (an identifier or a reference).</param>
/// <param name="exceptionId">The canonical exception identifier.</param>
internal sealed class WithExpression(LicenseExpression license, string exceptionId) : LicenseExpression
{
    /// <summary>
    ///     Gets the license.
    /// </summary>
    public LicenseExpression License { get; } = license;

    /// <summary>
    ///     Gets the canonical exception identifier.
    /// </summary>
    public string ExceptionId { get; } = exceptionId;

    /// <inheritdoc/>
    internal override int Precedence => 3;

    /// <inheritdoc/>
    public override string ToString() => License + " WITH " + ExceptionId;
}

/// <summary>
///     Two expressions joined by AND or OR.
/// </summary>
/// <param name="op">The operator.</param>
/// <param name="left">The left operand.</param>
/// <param name="right">The right operand.</param>
internal sealed class CompoundExpression(LicenseOperator op, LicenseExpression left, LicenseExpression right)
    : LicenseExpression
{
    /// <summary>
    ///     Gets the operator.
    /// </summary>
    public LicenseOperator Operator { get; } = op;

    /// <summary>
    ///     Gets the left operand.
    /// </summary>
    public LicenseExpression Left { get; } = left;

    /// <summary>
    ///     Gets the right operand.
    /// </summary>
    public LicenseExpression Right { get; } = right;

    /// <inheritdoc/>
    internal override int Precedence => Operator == LicenseOperator.And ? 2 : 1;

    /// <inheritdoc/>
    public override string ToString()
    {
        // Parenthesize an operand only when it binds less tightly than this operator
        var text = Operator == LicenseOperator.And ? " AND " : " OR ";
        return Render(Left) + text + Render(Right);

        string Render(LicenseExpression operand) =>
            operand.Precedence < Precedence ? "(" + operand + ")" : operand.ToString();
    }
}
