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


using DemaConsulting.SbomMark.Model;

namespace DemaConsulting.SbomMark.Tests.Model;

/// <summary>
///     Unit tests for the <see cref="LicenseExpression"/> and <see cref="LicenseValue"/> classes.
/// </summary>
public class LicenseExpressionTests
{
    /// <summary>
    ///     Proves that AND binds tighter than OR, so the tree follows the SPDX precedence.
    /// </summary>
    [Fact]
    public void LicenseExpression_Parse_CompoundWithPrecedence_BuildsTree()
    {
        // Act: parse an expression that mixes OR and AND without parentheses
        var expression = LicenseExpression.Parse("MIT OR Apache-2.0 AND BSD-3-Clause");

        // Assert: OR at the root, with the AND on its right
        var root = Assert.IsType<CompoundExpression>(expression);
        Assert.Equal(LicenseOperator.Or, root.Operator);
        Assert.Equal("MIT", root.Left.ToString());
        var right = Assert.IsType<CompoundExpression>(root.Right);
        Assert.Equal(LicenseOperator.And, right.Operator);
        Assert.True(expression.IsCompound);
    }

    /// <summary>
    ///     Proves that an identifier that is not on the SPDX License List fails.
    /// </summary>
    [Fact]
    public void LicenseExpression_Parse_UnknownId_Fails()
    {
        // Act: parse an expression with an unknown identifier
        var parsed = LicenseExpression.TryParse("MIT OR Not-A-License", out var expression, out var error);

        // Assert: the parse fails and names the identifier
        Assert.False(parsed);
        Assert.Null(expression);
        Assert.Contains("Not-A-License", error, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that syntax errors fail: unbalanced parentheses, a dangling operator and an empty text.
    /// </summary>
    [Fact]
    public void LicenseExpression_Parse_SyntaxErrors_Fail()
    {
        // Act / Assert: each malformed expression fails
        Assert.False(LicenseExpression.TryParse("(MIT OR Apache-2.0", out _, out _));
        Assert.False(LicenseExpression.TryParse("MIT AND", out _, out _));
        Assert.False(LicenseExpression.TryParse("  ", out _, out _));
        Assert.False(LicenseExpression.TryParse("MIT WITH Not-An-Exception", out _, out _));
        Assert.Throws<FormatException>(() => LicenseExpression.Parse("AND MIT"));
    }

    /// <summary>
    ///     Proves that license references, document references, exceptions and "or later" are accepted.
    /// </summary>
    [Fact]
    public void LicenseExpression_Parse_LicenseRefAndWith_Accepted()
    {
        // Act: parse an expression with each construct
        var expression = LicenseExpression.Parse(
            "LicenseRef-Custom AND GPL-2.0-only WITH Classpath-exception-2.0 OR DocumentRef-x:LicenseRef-y OR Apache-2.0+");

        // Assert: the constructs are kept, and only the local reference is listed
        Assert.Equal(
            "LicenseRef-Custom AND GPL-2.0-only WITH Classpath-exception-2.0 OR DocumentRef-x:LicenseRef-y OR Apache-2.0+",
            expression.ToString());
        Assert.Equal(["LicenseRef-Custom"], expression.GetLicenseRefs());
        Assert.True(LicenseExpression.Parse("LicenseRef-Custom").IsSingleLicenseRef);
        Assert.False(LicenseExpression.Parse("Apache-2.0+").IsSingleListedId);
    }

    /// <summary>
    ///     Proves that a deprecated identifier that itself ends in "+" is the listed identifier, not its base plus "or later".
    /// </summary>
    [Fact]
    public void LicenseExpression_Parse_DeprecatedPlusIdentifier_IsListedId()
    {
        // Act: parse the deprecated identifiers, alone and in a compound expression
        var single = LicenseExpression.Parse("gpl-2.0+");
        var compound = LicenseExpression.Parse("MIT OR LGPL-2.0+");

        // Assert: the deprecated identifier is a single listed identifier, written canonically
        Assert.True(single.IsSingleListedId);
        Assert.Equal("GPL-2.0+", single.ToString());
        Assert.Equal("MIT OR LGPL-2.0+", compound.ToString());
    }

    /// <summary>
    ///     Proves that identifiers and operators in any letter case are written in their canonical spelling.
    /// </summary>
    [Fact]
    public void LicenseExpression_ToString_LowercaseId_CanonicalCasing()
    {
        // Act: parse a lowercase expression
        var expression = LicenseExpression.Parse("mit or apache-2.0 and bsd-3-clause");

        // Assert: canonical identifiers and uppercase operators
        Assert.Equal("MIT OR Apache-2.0 AND BSD-3-Clause", expression.ToString());
    }

    /// <summary>
    ///     Proves that parentheses that precedence needs are kept and redundant ones are dropped.
    /// </summary>
    [Fact]
    public void LicenseExpression_ToString_NestedOr_KeepsNeededParentheses()
    {
        // Act: parse expressions with needed and redundant parentheses
        var needed = LicenseExpression.Parse("(MIT OR Apache-2.0) AND BSD-3-Clause");
        var redundant = LicenseExpression.Parse("((MIT))");

        // Assert: only the needed parentheses remain
        Assert.Equal("(MIT OR Apache-2.0) AND BSD-3-Clause", needed.ToString());
        Assert.Equal("MIT", redundant.ToString());
        Assert.True(redundant.IsSingleListedId);
    }

    /// <summary>
    ///     Proves that NOASSERTION and NONE are distinct values, apart from expressions.
    /// </summary>
    [Fact]
    public void LicenseValue_Parse_NoAssertionAndNone_Distinct()
    {
        // Act: parse the two keywords and an expression
        var noAssertion = LicenseValue.Parse("NOASSERTION");
        var none = LicenseValue.Parse("none");
        var expression = LicenseValue.Parse("MIT");

        // Assert: three different kinds with their SPDX text
        Assert.Equal(LicenseValueKind.NoAssertion, noAssertion.Kind);
        Assert.Equal(LicenseValueKind.None, none.Kind);
        Assert.Equal(LicenseValueKind.Expression, expression.Kind);
        Assert.Equal("NONE", none.ToString());
        Assert.NotEqual(noAssertion, none);
        Assert.Equal(LicenseValue.Parse("mit"), expression);
    }

    /// <summary>
    ///     Proves that parentheses nested up to the limit of 64 levels parse, and that one level more is refused as
    ///     invalid instead of overflowing the stack of the parser.
    /// </summary>
    [Fact]
    public void LicenseExpression_TryParse_NestedBeyondLimit_Fails()
    {
        // Arrange: MIT in 64 and in 65 levels of parentheses, and in far more
        var atLimit = new string('(', LicenseExpression.MaxNestingDepth) + "MIT" + new string(')', LicenseExpression.MaxNestingDepth);
        var beyond = "(" + atLimit + ")";
        var hostile = new string('(', 20000) + "MIT" + new string(')', 20000);

        // Act
        var atLimitParsed = LicenseExpression.TryParse(atLimit, out var expression, out _);
        var beyondParsed = LicenseExpression.TryParse(beyond, out _, out var beyondError);
        var hostileParsed = LicenseExpression.TryParse(hostile, out _, out _);

        // Assert: the limit is accepted, anything deeper is an invalid expression with a message that names the limit
        Assert.True(atLimitParsed);
        Assert.Equal("MIT", expression!.ToString());
        Assert.False(beyondParsed);
        Assert.Contains("64", beyondError, StringComparison.Ordinal);
        Assert.False(hostileParsed);
    }

    /// <summary>
    ///     Proves that an expression of many thousands of terms parses, renders every term in its order and lists its
    ///     license references, without overflowing the stack.
    /// </summary>
    [Fact]
    public void LicenseExpression_ToString_LongChain_RendersEveryTerm()
    {
        // Arrange: 30,000 terms joined by OR, and 30,000 license references joined by AND
        var orChain = string.Join(" OR ", Enumerable.Range(0, 30000).Select(i => i % 2 == 0 ? "MIT" : "Apache-2.0"));
        var andChain = string.Join(" AND ", Enumerable.Range(0, 30000).Select(i => "LicenseRef-" + i));

        // Act
        var or = LicenseExpression.Parse(orChain);
        var and = LicenseExpression.Parse(andChain);
        var joined = LicenseExpression.Join(LicenseOperator.And, [.. Enumerable.Repeat<LicenseExpression>(LicenseExpression.Parse("MIT"), 30000)]);

        // Assert: the canonical text is the input, and every reference is listed once in order
        Assert.Equal(orChain, or.ToString());
        Assert.Equal(andChain, and.ToString());
        Assert.Equal(30000, and.GetLicenseRefs().Count());
        Assert.Equal("LicenseRef-0", and.GetLicenseRefs().First());
        Assert.Equal(string.Join(" AND ", Enumerable.Repeat("MIT", 30000)), joined.ToString());
    }
}
