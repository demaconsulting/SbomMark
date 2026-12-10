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

#if NET10_0_OR_GREATER
using DemaConsulting.TestResults;
using DemaConsulting.TestResults.IO;

namespace OtsSoftwareTests;

/// <summary>
///     Integration tests proving the TestResults features that the self-validation of the tool uses: serializing a
///     collection of test results to the TRX format and to the JUnit XML format, with the outcome of each test.
///     TestResults is a library of the tool, which is on <c>net10.0</c> and <c>net11.0</c>, so this class compiles to
///     nothing on <c>net481</c>.
/// </summary>
public class TestResultsTests
{
    /// <summary>
    ///     Proves that a collection of results serializes to a TRX test run that holds each test with its outcome.
    /// </summary>
    [Fact]
    public void TestResults_TrxSerializer_PassedAndFailedResults_WritesTrxWithOutcomes()
    {
        // Arrange: a collection with one passed and one failed result
        var results = Sample();

        // Act: serialize to TRX
        var trx = TrxSerializer.Serialize(results);

        // Assert: a test run with both tests, each with its own outcome, read as XML
        var document = System.Xml.Linq.XDocument.Parse(trx);
        Assert.Equal("TestRun", document.Root!.Name.LocalName);
        var outcomes = document.Descendants()
            .Where(e => e.Name.LocalName == "UnitTestResult")
            .ToDictionary(e => (string)e.Attribute("testName")!, e => (string)e.Attribute("outcome")!);
        Assert.Equal("Passed", outcomes["Sample_Passes"]);
        Assert.Equal("Failed", outcomes["Sample_Fails"]);
        Assert.Equal(2, outcomes.Count);
    }

    /// <summary>
    ///     Proves that a collection of results serializes to a JUnit XML document that holds each test case and marks
    ///     the failed one.
    /// </summary>
    [Fact]
    public void TestResults_JUnitSerializer_PassedAndFailedResults_WritesJUnitWithFailure()
    {
        // Arrange: a collection with one passed and one failed result
        var results = Sample();

        // Act: serialize to JUnit
        var xml = JUnitSerializer.Serialize(results);

        // Assert: a test suite with both test cases read as XML, and a failure element only in the failed one
        var document = System.Xml.Linq.XDocument.Parse(xml);
        var cases = document.Descendants().Where(e => e.Name.LocalName == "testcase").ToList();
        Assert.Equal(2, cases.Count);
        Assert.DoesNotContain(cases.Single(c => (string)c.Attribute("name")! == "Sample_Passes").Elements(), e => e.Name.LocalName == "failure");
        Assert.Single(cases.Single(c => (string)c.Attribute("name")! == "Sample_Fails").Elements(), e => e.Name.LocalName == "failure");
    }

    /// <summary>
    ///     Creates a collection with one passed and one failed result.
    /// </summary>
    /// <returns>The collection.</returns>
    private static DemaConsulting.TestResults.TestResults Sample()
    {
        var results = new DemaConsulting.TestResults.TestResults { Name = "Sample Run" };
        results.Results.Add(new DemaConsulting.TestResults.TestResult
        {
            Name = "Sample_Passes",
            ClassName = "Sample",
            CodeBase = "OtsSoftwareTests",
            Outcome = DemaConsulting.TestResults.TestOutcome.Passed,
            Duration = TimeSpan.FromMilliseconds(5),
        });
        results.Results.Add(new DemaConsulting.TestResults.TestResult
        {
            Name = "Sample_Fails",
            ClassName = "Sample",
            CodeBase = "OtsSoftwareTests",
            Outcome = DemaConsulting.TestResults.TestOutcome.Failed,
            ErrorMessage = "expected failure",
            Duration = TimeSpan.FromMilliseconds(5),
        });
        return results;
    }
}
#endif
