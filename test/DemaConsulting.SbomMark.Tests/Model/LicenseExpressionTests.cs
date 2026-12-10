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
}
