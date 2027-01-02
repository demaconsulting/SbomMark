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


namespace DemaConsulting.SbomMark.Tests.Api;

/// <summary>
///     Unit tests for the <see cref="SbomDiagnostic"/> and <see cref="SbomException"/> classes and the diagnostic
///     catalog.
/// </summary>
public class SbomDiagnosticTests
{
    /// <summary>
    ///     Proves that every code of the catalog has the SBM format, a fixed severity by area, and a message.
    /// </summary>
    [Fact]
    public void SbomDiagnostic_Catalog_EveryCode_FormattedWithFixedSeverity()
    {
        foreach (var code in DiagnosticCatalog.Codes)
        {
            // Act: create a diagnostic of the code
            var diagnostic = DiagnosticCatalog.Create(code, "detail", "location");

            // Assert: SBM plus four digits, the fixed severity, and a message
            Assert.Matches("^SBM[0-9]{4}$", diagnostic.Code);
            Assert.Equal(DiagnosticCatalog.SeverityOf(code), diagnostic.Severity);
            Assert.EndsWith(": detail", diagnostic.Message, StringComparison.Ordinal);
            Assert.Equal("location", diagnostic.Location);
        }

        // Assert: the input errors, the internal error, and the upgrade information have their severities
        Assert.Equal(SbomSeverity.Error, DiagnosticCatalog.SeverityOf("SBM1004"));
        Assert.Equal(SbomSeverity.Error, DiagnosticCatalog.SeverityOf("SBM9001"));
        Assert.Equal(SbomSeverity.Info, DiagnosticCatalog.SeverityOf("SBM1103"));
        Assert.Equal(SbomSeverity.Warning, DiagnosticCatalog.SeverityOf("SBM2006"));
        Assert.Throws<ArgumentException>(() => DiagnosticCatalog.SeverityOf("SBM0000"));
    }

    /// <summary>
    ///     Proves decision D69 for the catalog: the codes of the delivery and the upstream findings have their fixed
    ///     severities (the upstream finding is a warning, an error or an information by the setting), and SBM3031 says
    ///     that it counts the unreached components apart.
    /// </summary>
    [Fact]
    public void SbomDiagnostic_Catalog_UpstreamAndDeliveryCodes_HaveFixedSeverities()
    {
        // Assert
        Assert.Equal(SbomSeverity.Info, DiagnosticCatalog.SeverityOf("SBM3050"));
        Assert.Equal(SbomSeverity.Warning, DiagnosticCatalog.SeverityOf("SBM7308"));
        Assert.Equal(SbomSeverity.Error, DiagnosticCatalog.SeverityOf("SBM7309"));
        Assert.Equal(SbomSeverity.Info, DiagnosticCatalog.SeverityOf("SBM7310"));
        Assert.Equal(SbomSeverity.Warning, DiagnosticCatalog.SeverityOf("SBM7312"));
        Assert.Equal(SbomSeverity.Warning, DiagnosticCatalog.SeverityOf("SBM7313"));
        Assert.Contains("stale", DiagnosticCatalog.TitleOf("SBM7312"), StringComparison.Ordinal);
        Assert.Contains("expired", DiagnosticCatalog.TitleOf("SBM7313"), StringComparison.Ordinal);
        Assert.Equal(SbomSeverity.Info, DiagnosticCatalog.SeverityOf("SBM3031"));
        Assert.Contains("the root of the SBOM does not reach", DiagnosticCatalog.TitleOf("SBM3031"), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that repeated findings are aggregated into one diagnostic with a count and up to five examples.
    /// </summary>
    [Fact]
    public void SbomDiagnostic_List_RepeatedFinding_AggregatedWithCountAndExamples()
    {
        // Arrange: seven findings of one code and one of another subject
        var list = new DiagnosticList();
        for (var i = 1; i <= 7; i++)
        {
            list.Add("SBM2015", null, 1, $"file{i}");
        }

        list.Add("SBM2006", "services", 3, null);

        // Act: create the diagnostics
        var diagnostics = list.ToList();

        // Assert: one per code, with the count and five examples
        Assert.Equal(["SBM2006", "SBM2015"], diagnostics.Select(d => d.Code));
        Assert.Contains("services (3 occurrence(s))", diagnostics[0].Message, StringComparison.Ordinal);
        Assert.EndsWith("7 occurrence(s), for example file1, file2, file3, file4, file5", diagnostics[1].Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the exception exposes its diagnostics and uses the first one as its message.
    /// </summary>
    [Fact]
    public void SbomException_Diagnostics_Constructed_ExposesDiagnosticsAndMessage()
    {
        // Act: create the exception of a catalog error, and the standard constructors
        var exception = DiagnosticCatalog.Exception("SBM1001", "x.json", "x.json", null);
        var plain = new SbomException("message", new InvalidOperationException());

        // Assert: the diagnostics and the message
        var diagnostic = Assert.Single(exception.Diagnostics);
        Assert.Equal("SBM1001", diagnostic.Code);
        Assert.Equal(diagnostic.ToString(), exception.Message);
        Assert.Empty(plain.Diagnostics);
        Assert.Empty(new SbomException().Diagnostics);
        Assert.Equal("message", new SbomException("message").Message);
    }

    /// <summary>
    ///     Proves that a diagnostic formats as code, message and location.
    /// </summary>
    [Fact]
    public void SbomDiagnostic_ToString_WithLocation_IncludesCodeMessageAndLocation()
    {
        // Act: format diagnostics with and without a location
        var located = DiagnosticCatalog.Create("SBM1101", "ref", "file.json").ToString();
        var plain = DiagnosticCatalog.Create("SBM1101", null, null).ToString();

        // Assert: the formats
        Assert.Equal("SBM1101: Dangling references were dropped: ref (file.json)", located);
        Assert.Equal("SBM1101: Dangling references were dropped.", plain);
    }

    /// <summary>
    ///     Proves that a conformance finding carries the clause of its rule, and that other diagnostics have none.
    /// </summary>
    [Fact]
    public void SbomDiagnostic_Clause_ConformanceFinding_CarriesClause()
    {
        // Act: create a finding with and without a clause
        var finding = DiagnosticCatalog.Create("SBM7207", "1 affected (A)", null, "BSI TR-03183-2 v2.1.0, 5.2.2");
        var plain = DiagnosticCatalog.Create("SBM1101", null, null);

        // Assert: the clause, the fixed warning severity and no clause on the plain diagnostic
        Assert.Equal("BSI TR-03183-2 v2.1.0, 5.2.2", finding.Clause);
        Assert.Equal(SbomSeverity.Warning, finding.Severity);
        Assert.Equal("SBM7207: Components have no distribution (concluded) license: 1 affected (A)", finding.ToString());
        Assert.Null(plain.Clause);
    }
}
