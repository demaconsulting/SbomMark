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
using ModelComponent = DemaConsulting.SbomMark.Model.Component;

namespace DemaConsulting.SbomMark.Tests.Model;

/// <summary>
///     Unit tests for the <see cref="WaiverProperties"/> class.
/// </summary>
public class WaiverPropertiesTests
{
    /// <summary>
    ///     Creates a component without properties.
    /// </summary>
    /// <returns>The component.</returns>
    private static ModelComponent NewComponent() => new() { Key = "c", Name = "C" };

    /// <summary>
    ///     Proves that a waiver that is written is read back with every field, and that the property names are the ones
    ///     that the formats carry.
    /// </summary>
    [Fact]
    public void WaiverProperties_WriteRead_AllFields_RoundTripAndPropertyNames()
    {
        // Arrange: a waiver with a reviewer and an expiry date
        var component = NewComponent();
        var waiver = new WaiverRecord("SBM7001", "System library", "build-team", new DateOnly(2027, 6, 30));

        // Act
        WaiverProperties.Write(component, waiver);

        // Assert: three properties with the documented names and values, and the read gives the waiver back
        Assert.Equal("System library", component.Properties["sbommark:waiver:SBM7001"]);
        Assert.Equal("build-team", component.Properties["sbommark:waiver:SBM7001:reviewed-by"]);
        Assert.Equal("2027-06-30", component.Properties["sbommark:waiver:SBM7001:until"]);
        Assert.Equal(waiver, Assert.Single(WaiverProperties.Read(component)));
    }

    /// <summary>
    ///     Proves that a waiver without a reviewer and an expiry writes one property, and that writing a waiver again
    ///     replaces the optional properties of the earlier one.
    /// </summary>
    [Fact]
    public void WaiverProperties_Write_OptionalFieldsOmittedAndReplaced()
    {
        // Arrange: a full waiver, then the same rule without the optional fields
        var component = NewComponent();
        WaiverProperties.Write(component, new WaiverRecord("SBM7001", "one", "x", new DateOnly(2027, 1, 1)));

        // Act
        WaiverProperties.Write(component, new WaiverRecord("SBM7001", "two", null, null));

        // Assert: only the reason is left
        Assert.Equal(["sbommark:waiver:SBM7001"], component.Properties.Keys);
        Assert.Equal("two", component.Properties["sbommark:waiver:SBM7001"]);
    }

    /// <summary>
    ///     Proves that line breaks, control characters and runs of white space become one space, so a value cannot start a
    ///     line of its own in a line-based place, and that a value of nothing but those is empty.
    /// </summary>
    [Theory]
    [InlineData("a\r\nb", "a b")]
    [InlineData("  a \t\t b\n\nc  ", "a b c")]
    [InlineData("a\u0001b", "a b")]
    [InlineData("\n \t", "")]
    public void WaiverProperties_OneLine_WhiteSpaceAndControlCharacters_BecomeOneSpace(string text, string expected)
    {
        // Act / Assert
        Assert.Equal(expected, WaiverProperties.OneLine(text));
    }

    /// <summary>
    ///     Proves that reading puts the reason and the reviewer on one line.
    /// </summary>
    [Fact]
    public void WaiverProperties_Read_MultiLineValues_OneLine()
    {
        // Arrange: a loaded component whose values hold line breaks
        var component = NewComponent();
        component.Properties["sbommark:waiver:SBM7002"] = "first\nsecond";
        component.Properties["sbommark:waiver:SBM7002:reviewed-by"] = "a\r\nb";

        // Act
        var waiver = Assert.Single(WaiverProperties.Read(component));

        // Assert
        Assert.Equal("first second", waiver.Reason);
        Assert.Equal("a b", waiver.ReviewedBy);
    }

    /// <summary>
    ///     Proves that reading is tolerant: a property set that is not a valid waiver is not a waiver, so that an edited
    ///     SBOM cannot crash a check.
    /// </summary>
    [Theory]
    [InlineData("sbommark:waiver:SBM70", "reason", null)]
    [InlineData("sbommark:waiver:SBM7001x", "reason", null)]
    [InlineData("sbommark:waiver:sbm7001", "reason", null)]
    [InlineData("sbommark:waiver:SBM7001", "   ", null)]
    [InlineData("sbommark:waiver:SBM7001", "reason", "2027-02-30")]
    [InlineData("sbommark:waiver:SBM7001", "reason", "30.06.2027")]
    public void WaiverProperties_Read_InvalidWaiver_Ignored(string name, string value, string? until)
    {
        // Arrange
        var component = NewComponent();
        component.Properties[name] = value;
        if (until != null)
        {
            component.Properties[name + ":until"] = until;
        }

        // Act / Assert
        Assert.Empty(WaiverProperties.Read(component));
    }

    /// <summary>
    ///     Proves that the reviewer and the expiry properties alone are not a waiver, and that several waivers are read in
    ///     rule order.
    /// </summary>
    [Fact]
    public void WaiverProperties_Read_SeveralRules_OrderedByRule()
    {
        // Arrange: two waivers written in reverse order and an orphan reviewer property
        var component = NewComponent();
        WaiverProperties.Write(component, new WaiverRecord("SBM7101", "b", null, null));
        WaiverProperties.Write(component, new WaiverRecord("SBM7001", "a", null, null));
        component.Properties["sbommark:waiver:SBM7205:reviewed-by"] = "nobody";

        // Act
        var waivers = WaiverProperties.Read(component);

        // Assert
        Assert.Equal(["SBM7001", "SBM7101"], waivers.Select(w => w.Rule));
    }

    /// <summary>
    ///     Proves the strict date form and the shape of a rule code.
    /// </summary>
    [Fact]
    public void WaiverProperties_TryParseDateAndIsRuleCode_StrictForms()
    {
        // Assert: only a real calendar date of the form yyyy-MM-dd
        Assert.True(WaiverProperties.TryParseDate("2028-02-29", out var leap));
        Assert.Equal(new DateOnly(2028, 2, 29), leap);
        Assert.False(WaiverProperties.TryParseDate("2027-02-29", out _));
        Assert.False(WaiverProperties.TryParseDate("2027-6-30", out _));
        Assert.False(WaiverProperties.TryParseDate(" 2027-06-30", out _));
        Assert.False(WaiverProperties.TryParseDate(null, out _));
        Assert.Equal("2027-06-30", WaiverProperties.FormatDate(new DateOnly(2027, 6, 30)));

        // Assert: SBM and four digits
        Assert.True(WaiverProperties.IsRuleCode("SBM7001"));
        Assert.False(WaiverProperties.IsRuleCode("SBM700"));
        Assert.False(WaiverProperties.IsRuleCode("sbm7001"));
        Assert.False(WaiverProperties.IsRuleCode("SBM70a1"));
        Assert.False(WaiverProperties.IsRuleCode(null));
    }
}
