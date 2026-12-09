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


using DemaConsulting.SbomMark.Tests.Corpus;
using static DemaConsulting.SbomMark.Tests.Corpus.TestSupport;

namespace DemaConsulting.SbomMark.Tests.Api;

/// <summary>
///     Subsystem tests of the Api subsystem: the public document, view and diagnostic types working together.
/// </summary>
public class ApiSubsystemTests
{
    /// <summary>
    ///     Proves that the format is detected from the content: a CycloneDX file named like SPDX loads as CycloneDX.
    /// </summary>
    [Fact]
    public void ApiSubsystem_Load_MisnamedCycloneDxFile_Detected()
    {
        // Arrange: a CycloneDX document saved under an SPDX file name
        var path = Path.Combine(Path.GetTempPath(), $"misnamed-{Guid.NewGuid():N}.spdx.json");
        File.Copy(Fixture("Foreign", "hand-made-15.cdx.json"), path);
        try
        {
            // Act: load the file
            var document = SbomDocument.Load(path);

            // Assert: CycloneDX 1.5
            Assert.Equal(SbomFormat.CycloneDx, document.Format);
            Assert.Equal("1.5", document.FormatVersion);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    ///     Proves that a save that drops data returns coded warnings.
    /// </summary>
    [Fact]
    public void ApiSubsystem_Save_DroppedData_ReturnsCodedWarning()
    {
        // Arrange: a CycloneDX document with a service
        var document = SbomDocument.Load(Fixture("Foreign", "hand-made-15.cdx.json"));

        // Act: save it
        var diagnostics = Save(document, SbomFormat.Spdx).Diagnostics;

        // Assert: the service is reported as a coded warning
        var warning = Assert.Single(diagnostics, d => d.Code == "SBM2006" && d.Message.Contains("services"));
        Assert.Equal(SbomSeverity.Warning, warning.Severity);
    }

    /// <summary>
    ///     Proves that invalid input is rejected with a coded exception.
    /// </summary>
    [Fact]
    public void ApiSubsystem_Load_InvalidJson_ThrowsCodedException()
    {
        // Arrange: a stream with broken JSON
        using var stream = new MemoryStream("{\"bomFormat\": "u8.ToArray());

        // Act: load it
        var exception = Assert.Throws<SbomException>(() => SbomDocument.Load(stream));

        // Assert: one coded error
        var diagnostic = Assert.Single(exception.Diagnostics);
        Assert.Equal("SBM1002", diagnostic.Code);
        Assert.Equal(SbomSeverity.Error, diagnostic.Severity);
    }

    /// <summary>
    ///     Proves that cyclic dependencies are exposed as references that a caller can traverse safely.
    /// </summary>
    [Fact]
    public void ApiSubsystem_Components_CyclicDependencies_Exposed()
    {
        // Arrange: a document with a cycle, saved and loaded through the public API
        var bytes = Save(Document(CorpusModels.Cycle()), SbomFormat.CycloneDx).Bytes;
        var document = Load(bytes);

        // Act: traverse the graph from the subject, tracking the visited views
        var visited = new HashSet<ComponentInfo>();
        var stack = new Stack<ComponentInfo>([document.Subject!]);
        while (stack.Count > 0)
        {
            var current = stack.Pop();
            if (visited.Add(current))
            {
                foreach (var dependency in current.DependsOn)
                {
                    stack.Push(dependency);
                }
            }
        }

        // Assert: the traversal ends and reaches the subject and both cycle members
        Assert.Equal(["Cycle.A", "Cycle.B", "Demo.Cycle"], visited.Select(c => c.Name).OrderBy(n => n, StringComparer.Ordinal));
    }
}
