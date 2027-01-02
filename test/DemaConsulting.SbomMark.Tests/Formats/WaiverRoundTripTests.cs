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
using System.Text.Json;
using System.Text.Json.Nodes;
using DemaConsulting.SbomMark.Model;
using DemaConsulting.SbomMark.Tests.Conformance;
using DemaConsulting.SbomMark.Tests.Corpus;

namespace DemaConsulting.SbomMark.Tests.Formats;

/// <summary>
///     Tests that the conformance waivers of a component are recorded in both formats and read back (issue 101):
///     CycloneDX component properties, SPDX package annotations, and a check of the written SBOM that agrees with the
///     check of the model that was written.
/// </summary>
public class WaiverRoundTripTests
{
    /// <summary>
    ///     The options of the checks that the tests compare; they apply no waiver of the caller.
    /// </summary>
    private static readonly SbomCheckOptions Options = new() { Profiles = ["ntia-2021", "cisa-2025"] };

    /// <summary>
    ///     The waivers that <see cref="WaivedModel"/> records, as the caller of a check supplies them.
    /// </summary>
    private static readonly SbomWaiver[] Supplied =
    [
        new() { Rule = "SBM7001", Component = "subject", Reason = "Subject has no supplier" },
        new()
        {
            Rule = "SBM7001",
            Component = "Native.Core",
            Reason = "System library; supplier unknown",
            ReviewedBy = "build-team",
            Until = "2027-06-30",
        },
    ];

    /// <summary>
    ///     The options of the checks that apply the waivers that <see cref="WaivedModel"/> records.
    /// </summary>
    private static readonly SbomCheckOptions OptionsWithWaivers = new() { Profiles = ["ntia-2021", "cisa-2025"], Waivers = Supplied };

    /// <summary>
    ///     Builds a model with a waiver on the subject, a waiver with every field on a dependency, and a gap that stays.
    /// </summary>
    /// <returns>The model; the timestamp is the corpus timestamp, 2026-12-01 12:00 UTC.</returns>
    private static SbomModel WaivedModel()
    {
        var model = ConformanceFixtures.ConformantModel();
        model.Subject!.Supplier = null;
        WaiverProperties.Write(model.Subject, new WaiverRecord("SBM7001", "Subject has no supplier", null, null));
        var native = ConformanceFixtures.AddDependency(model, "Native.Core", c => c.Supplier = null, true, true);
        WaiverProperties.Write(native, new WaiverRecord("SBM7001", "System library; supplier unknown", "build-team", new DateOnly(2027, 6, 30)));
        ConformanceFixtures.AddDependency(model, "Open.Gap", c => c.Supplier = null, true, true);
        return model;
    }

    /// <summary>
    ///     Saves a document in a format.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="format">The format.</param>
    /// <returns>The JSON text.</returns>
    private static string SaveText(SbomDocument document, SbomFormat format)
    {
        var (bytes, diagnostics) = TestSupport.Save(document, format);
        Assert.DoesNotContain(diagnostics, d => d.Severity == SbomSeverity.Error);
        return Encoding.UTF8.GetString(bytes);
    }

    /// <summary>
    ///     Summarizes a check result so that two results can be compared.
    /// </summary>
    /// <param name="result">The result.</param>
    /// <returns>The findings, the waived findings and the recorded waivers as text.</returns>
    private static (List<string> Findings, List<string> Waived, List<string> Recorded) Summarize(SbomCheckResult result) =>
        (
            [.. result.Findings.Select(f => f.Code + ":" + f.Message)],
            [.. result.Waived.Select(w => string.Join("|", w.Code, w.Severity, w.Message, w.Clause, w.Component, w.Reason, w.ReviewedBy, w.Until))],
            [.. result.RecordedWaivers.Select(r => string.Join("|", r.Rule, r.Component, r.Reason, r.ReviewedBy, r.Until))]);

    /// <summary>
    ///     Proves that CycloneDX records the waivers as component properties of the subject and of the component, with the
    ///     documented names and values, and that the output is valid against the official schema.
    /// </summary>
    [Fact]
    public async Task WaiverRoundTrip_CycloneDx_WaiversAreComponentProperties()
    {
        // Arrange
        var document = TestSupport.Document(WaivedModel());

        // Act
        var json = SaveText(document, SbomFormat.CycloneDx);
        var root = JsonDocument.Parse(json).RootElement;

        // Assert: the properties of the dependency and of the subject (the metadata component)
        var native = root.GetProperty("components").EnumerateArray().Single(c => c.GetProperty("name").GetString() == "Native.Core");
        Assert.Equal(
            ["sbommark:waiver:SBM7001=System library; supplier unknown", "sbommark:waiver:SBM7001:reviewed-by=build-team", "sbommark:waiver:SBM7001:until=2027-06-30"],
            Properties(native).Where(p => p.StartsWith("sbommark:waiver:", StringComparison.Ordinal)));
        var subject = root.GetProperty("metadata").GetProperty("component");
        Assert.Contains("sbommark:waiver:SBM7001=Subject has no supplier", Properties(subject));
        Assert.Empty(await OfficialSchemas.ValidateCycloneDxAsync(json));
    }

    /// <summary>
    ///     Reads the <c>name=value</c> pairs of the properties of a CycloneDX component.
    /// </summary>
    /// <param name="component">The component element.</param>
    /// <returns>The pairs.</returns>
    private static IEnumerable<string> Properties(JsonElement component) =>
        component.GetProperty("properties").EnumerateArray().Select(p => p.GetProperty("name").GetString() + "=" + p.GetProperty("value").GetString());

    /// <summary>
    ///     Proves that a written CycloneDX document is checked like the model that was written: as it is, both show the
    ///     records and apply nothing, and with the waivers of the caller both give the same waived findings with the same
    ///     reason, reviewer and date, and the same findings.
    /// </summary>
    [Fact]
    public void WaiverRoundTrip_CycloneDx_CheckOfTheWrittenSbomAgreesWithTheModel()
    {
        // Arrange
        var original = TestSupport.Document(WaivedModel());
        var expectedAsIs = Summarize(original.CheckDetailed(Options));
        var expected = Summarize(original.CheckDetailed(OptionsWithWaivers));

        // Act: write and load
        var loaded = TestSupport.Load(Encoding.UTF8.GetBytes(SaveText(original, SbomFormat.CycloneDx)));
        var actualAsIs = Summarize(loaded.CheckDetailed(Options));
        var actual = Summarize(loaded.CheckDetailed(OptionsWithWaivers));

        // Assert: as it is, nothing is waived and both records are shown
        Assert.Empty(actualAsIs.Waived);
        Assert.Equal(expectedAsIs.Findings, actualAsIs.Findings);
        Assert.Equal(expectedAsIs.Recorded, actualAsIs.Recorded);
        Assert.Equal(2, actualAsIs.Recorded.Count);
        Assert.DoesNotContain(actualAsIs.Findings, f => f.StartsWith("SBM7312", StringComparison.Ordinal) || f.StartsWith("SBM7313", StringComparison.Ordinal));

        // Assert: with the waivers of the caller, the result is the same as for the model
        Assert.Equal(expected.Waived, actual.Waived);
        Assert.Equal(expected.Findings, actual.Findings);
        Assert.Empty(actual.Recorded);
        Assert.Equal(2, actual.Waived.Count);
        Assert.Contains(actual.Findings, f => f.Contains("1 affected (Open.Gap)", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that SPDX records each waiver as one REVIEW annotation of the package, with the reviewer as the annotator
    ///     (or the tool), the creation time of the SBOM as the date and the property lines as the comment, that the
    ///     waiver lines are not in the package comment, and that the output is valid against the official schema.
    /// </summary>
    [Fact]
    public async Task WaiverRoundTrip_Spdx_WaiversAreReviewAnnotationsOfThePackage()
    {
        // Arrange
        var document = TestSupport.Document(WaivedModel());

        // Act
        var json = SaveText(document, SbomFormat.Spdx);
        var root = JsonDocument.Parse(json).RootElement;

        // Assert: the dependency has one annotation with the documented shape
        var native = TestSupport.SpdxPackage(root, "Native.Core");
        var annotation = Assert.Single(native.GetProperty("annotations").EnumerateArray());
        Assert.Equal("REVIEW", annotation.GetProperty("annotationType").GetString());
        Assert.Equal("Person: build-team", annotation.GetProperty("annotator").GetString());
        Assert.Equal("2026-12-01T12:00:00Z", annotation.GetProperty("annotationDate").GetString());
        Assert.Equal(
            "sbommark:waiver:SBM7001=System library; supplier unknown\nsbommark:waiver:SBM7001:reviewed-by=build-team\nsbommark:waiver:SBM7001:until=2027-06-30",
            annotation.GetProperty("comment").GetString());
        Assert.DoesNotContain("sbommark:waiver", native.TryGetProperty("comment", out var comment) ? comment.GetString() : string.Empty, StringComparison.Ordinal);

        // Assert: a waiver without a reviewer is attributed to the tool, and a package without a waiver has no annotations
        var subjectAnnotation = Assert.Single(TestSupport.SpdxPackage(root, "Demo.Good").GetProperty("annotations").EnumerateArray());
        Assert.Equal("Tool: SbomMark", subjectAnnotation.GetProperty("annotator").GetString());
        Assert.False(TestSupport.SpdxPackage(root, "Open.Gap").TryGetProperty("annotations", out _));
        Assert.Empty(await OfficialSchemas.ValidateSpdxAsync(json));
    }

    /// <summary>
    ///     Proves that a written SPDX document is checked like the model that was written, as it is and with the waivers
    ///     of the caller.
    /// </summary>
    [Fact]
    public void WaiverRoundTrip_Spdx_CheckOfTheWrittenSbomAgreesWithTheModel()
    {
        // Arrange
        var original = TestSupport.Document(WaivedModel());
        var expectedAsIs = Summarize(original.CheckDetailed(Options));
        var expected = Summarize(original.CheckDetailed(OptionsWithWaivers));

        // Act
        var loaded = TestSupport.Load(Encoding.UTF8.GetBytes(SaveText(original, SbomFormat.Spdx)));
        var actualAsIs = Summarize(loaded.CheckDetailed(Options));
        var actual = Summarize(loaded.CheckDetailed(OptionsWithWaivers));

        // Assert: as it is, the records are shown and nothing is applied
        Assert.Empty(actualAsIs.Waived);
        Assert.Equal(expectedAsIs.Findings, actualAsIs.Findings);
        Assert.Equal(expectedAsIs.Recorded, actualAsIs.Recorded);
        Assert.Equal(2, actualAsIs.Recorded.Count);

        // Assert: with the waivers of the caller, the result is the same as for the model
        Assert.Equal(expected.Waived, actual.Waived);
        Assert.Equal(expected.Findings, actual.Findings);
        Assert.Equal(2, actual.Waived.Count);
    }

    /// <summary>
    ///     Proves that a waiver survives a conversion in both directions, CycloneDX to SPDX to CycloneDX and back: the
    ///     records are shown by each result and the waivers of the caller give the same waived findings.
    /// </summary>
    [Fact]
    public void WaiverRoundTrip_CrossFormat_WaiversSurviveBothConversions()
    {
        // Arrange
        var original = TestSupport.Document(WaivedModel());
        var expected = Summarize(original.CheckDetailed(OptionsWithWaivers)).Waived;
        var expectedRecorded = Summarize(original.CheckDetailed(Options)).Recorded;

        // Act: CycloneDX -> SPDX -> CycloneDX, and SPDX -> CycloneDX -> SPDX
        var viaSpdx = TestSupport.Load(Encoding.UTF8.GetBytes(SaveText(
            TestSupport.Load(Encoding.UTF8.GetBytes(SaveText(original, SbomFormat.CycloneDx))), SbomFormat.Spdx)));
        var viaCycloneDx = TestSupport.Load(Encoding.UTF8.GetBytes(SaveText(
            TestSupport.Load(Encoding.UTF8.GetBytes(SaveText(original, SbomFormat.Spdx))), SbomFormat.CycloneDx)));
        var backToCdx = TestSupport.Load(Encoding.UTF8.GetBytes(SaveText(viaSpdx, SbomFormat.CycloneDx)));

        // Assert
        foreach (var converted in new[] { viaSpdx, viaCycloneDx, backToCdx })
        {
            Assert.Equal(expected, Summarize(converted.CheckDetailed(OptionsWithWaivers)).Waived);
            Assert.Equal(expectedRecorded, Summarize(converted.CheckDetailed(Options)).Recorded);
        }
    }

    /// <summary>
    ///     Proves that a foreign annotation next to a waiver annotation is tolerated: the waiver is read, the foreign
    ///     annotation is counted as unmapped data as before and is kept by a save in the same family, and the waiver
    ///     annotation is written after it without a duplicate.
    /// </summary>
    [Fact]
    public void WaiverRoundTrip_Spdx_ForeignAnnotationNextToWaiver_ReadKeptAndNotDuplicated()
    {
        // Arrange: an SPDX document in which the waived package also has a foreign annotation, placed before the waiver's
        var root = JsonNode.Parse(SaveText(TestSupport.Document(WaivedModel()), SbomFormat.Spdx))!;
        var package = root["packages"]!.AsArray().Single(p => p!["name"]!.GetValue<string>() == "Native.Core")!;
        package["annotations"]!.AsArray().Insert(0, new JsonObject
        {
            ["annotationType"] = "OTHER",
            ["annotator"] = "Person: Somebody Else",
            ["annotationDate"] = "2026-01-02T03:04:05Z",
            ["comment"] = "A note that SbomMark does not model",
        });

        // Act
        var loaded = TestSupport.Load(Encoding.UTF8.GetBytes(root.ToJsonString()));
        var result = loaded.CheckDetailed(Options);
        var saved = JsonDocument.Parse(SaveText(loaded, SbomFormat.Spdx)).RootElement;

        // Assert: the waiver is read and shown, and only the foreign annotation is unmapped data
        Assert.Contains(result.RecordedWaivers, w => w.Component == "Native.Core" && w.Until == "2027-06-30");
        Assert.Equal(1, loaded.Model.UnmappedCounts["annotations"]);

        // Assert: the same-family save keeps the foreign annotation first and writes the waiver once after it
        var annotations = TestSupport.SpdxPackage(saved, "Native.Core").GetProperty("annotations").EnumerateArray().ToList();
        Assert.Equal(2, annotations.Count);
        Assert.Equal("OTHER", annotations[0].GetProperty("annotationType").GetString());
        Assert.Equal("REVIEW", annotations[1].GetProperty("annotationType").GetString());
    }

    /// <summary>
    ///     Loads the SPDX form of <see cref="WaivedModel"/> after a change of the package Native.Core.
    /// </summary>
    /// <param name="change">The change of the package node.</param>
    /// <returns>The loaded document.</returns>
    private static SbomDocument LoadSpdxChanged(Action<JsonNode> change)
    {
        var root = JsonNode.Parse(SaveText(TestSupport.Document(WaivedModel()), SbomFormat.Spdx))!;
        change(root["packages"]!.AsArray().Single(p => p!["name"]!.GetValue<string>() == "Native.Core")!);
        return TestSupport.Load(Encoding.UTF8.GetBytes(root.ToJsonString()));
    }

    /// <summary>
    ///     Gets the waivers that the model of a document records on Native.Core.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <returns>The recorded waivers.</returns>
    private static IReadOnlyList<WaiverRecord> RecordedOnNative(SbomDocument document) =>
        WaiverProperties.Read(document.Model.Components.Values.Single(c => c.Name == "Native.Core"));

    /// <summary>
    ///     Proves that an annotation is a recorded waiver only in the form that the writer emits: one of another type, with an
    ///     annotator that is no SPDX actor, or with a date that is no SPDX date-time is not read as a waiver, and it stays a
    ///     foreign annotation that is counted, kept by a same-family save and reported by no diagnostic.
    /// </summary>
    [Theory]
    [InlineData("annotationType", "OTHER")]
    [InlineData("annotationType", "review")]
    [InlineData("annotator", "build-team")]
    [InlineData("annotator", "Person:")]
    [InlineData("annotator", "Robot: SbomMark")]
    [InlineData("annotationDate", "2026-12-01")]
    [InlineData("annotationDate", "2026-12-01T12:00:00")]
    [InlineData("annotationDate", "yesterday")]
    public void WaiverRoundTrip_Spdx_AnnotationNotInTheRecordedForm_NotReadAndKept(string member, string value)
    {
        // Arrange: the waiver annotation of Native.Core with one member that is not valid
        var loaded = LoadSpdxChanged(native => native["annotations"]![0]![member] = value);

        // Assert: no waiver is recorded, the annotation is foreign data, and nothing is reported
        Assert.Empty(RecordedOnNative(loaded));
        Assert.Equal(1, loaded.Model.UnmappedCounts["annotations"]);
        Assert.DoesNotContain(loaded.LoadDiagnostics, d => d.Code == "SBM1108");
        Assert.DoesNotContain(loaded.CheckDetailed(Options).RecordedWaivers, w => w.Component == "Native.Core");

        // Assert: a same-family save keeps the annotation as it was read
        var saved = JsonDocument.Parse(SaveText(loaded, SbomFormat.Spdx)).RootElement;
        var annotation = Assert.Single(TestSupport.SpdxPackage(saved, "Native.Core").GetProperty("annotations").EnumerateArray());
        Assert.Equal(value, annotation.GetProperty(member).GetString());
        Assert.StartsWith("sbommark:waiver:SBM7001=", annotation.GetProperty("comment").GetString(), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an annotation that is not a complete waiver is not a recorded waiver, even when its type, annotator
    ///     and date are those of the writer: it stays a foreign annotation that is counted, kept by a same-family save
    ///     exactly as it was read, and reported by no diagnostic.
    /// </summary>
    /// <param name="comment">The comment that replaces the comment of the waiver annotation of Native.Core.</param>
    [Theory]
    [InlineData("sbommark:waiver:SBM7001:until=2027-06-30")]
    [InlineData("sbommark:waiver:SBM7001=   ")]
    [InlineData("sbommark:waiver:SBM7001=System library; supplier unknown\nsbommark:waiver:SBM7002=Another rule")]
    public void WaiverRoundTrip_Spdx_IncompleteWaiverAnnotation_KeptAsForeignAnnotation(string comment)
    {
        // Arrange: the waiver annotation of Native.Core with a comment that is not one complete waiver
        var loaded = LoadSpdxChanged(native => native["annotations"]![0]!["comment"] = comment);

        // Assert: no waiver is recorded, the annotation is foreign data, and nothing is reported
        Assert.Empty(RecordedOnNative(loaded));
        Assert.Equal(1, loaded.Model.UnmappedCounts["annotations"]);
        Assert.DoesNotContain(loaded.LoadDiagnostics, d => d.Code == "SBM1108");
        Assert.DoesNotContain(loaded.CheckDetailed(Options).RecordedWaivers, w => w.Component == "Native.Core");

        // Assert: a same-family save keeps the annotation as it was read
        var saved = JsonDocument.Parse(SaveText(loaded, SbomFormat.Spdx)).RootElement;
        var annotation = Assert.Single(TestSupport.SpdxPackage(saved, "Native.Core").GetProperty("annotations").EnumerateArray());
        Assert.Equal(comment, annotation.GetProperty("comment").GetString());
    }

    /// <summary>
    ///     Proves that an annotation that mixes the lines of a complete waiver with lines of another kind is not a
    ///     recorded waiver: it stays a foreign annotation, so that the foreign lines are not lost.
    /// </summary>
    [Fact]
    public void WaiverRoundTrip_Spdx_AnnotationMixingWaiverAndForeignLines_KeptAsForeignAnnotation()
    {
        // Arrange: the waiver annotation of Native.Core with a foreign line after the waiver lines
        var comment = "";
        var loaded = LoadSpdxChanged(native =>
        {
            comment = native["annotations"]![0]!["comment"]!.GetValue<string>() + "\nReviewed by somebody else";
            native["annotations"]![0]!["comment"] = comment;
        });

        // Assert: no waiver is recorded and the annotation is foreign data
        Assert.Empty(RecordedOnNative(loaded));
        Assert.Equal(1, loaded.Model.UnmappedCounts["annotations"]);
        Assert.DoesNotContain(loaded.CheckDetailed(Options).RecordedWaivers, w => w.Component == "Native.Core");

        // Assert: a same-family save keeps the mixed comment as it was read
        var saved = JsonDocument.Parse(SaveText(loaded, SbomFormat.Spdx)).RootElement;
        var annotation = Assert.Single(TestSupport.SpdxPackage(saved, "Native.Core").GetProperty("annotations").EnumerateArray());
        Assert.Equal(comment, annotation.GetProperty("comment").GetString());
    }

    /// <summary>
    ///     Proves that a waiver value with line breaks in a CycloneDX property (an SBOM that was edited by hand) is put on
    ///     one line when it is converted to SPDX, so that the conversion gives one well-formed annotation that reads back
    ///     as one waiver, and the line of a forged property that the value contains does not become a line of its own.
    /// </summary>
    [Fact]
    public void WaiverRoundTrip_CycloneDxToSpdx_MultilineWaiverValue_OneWellFormedAnnotation()
    {
        // Arrange: a CycloneDX document whose waiver reason of Native.Core holds CR/LF and a line that looks like a property
        var root = JsonNode.Parse(SaveText(TestSupport.Document(WaivedModel()), SbomFormat.CycloneDx))!;
        var native = root["components"]!.AsArray().Single(c => c!["name"]!.GetValue<string>() == "Native.Core")!;
        var reason = native["properties"]!.AsArray().Single(p => p!["name"]!.GetValue<string>() == "sbommark:waiver:SBM7001")!;
        reason["value"] = "System library;\r\nsbommark:waiver:SBM7001:until=1999-01-01\r\n supplier unknown\t";
        var loaded = TestSupport.Load(Encoding.UTF8.GetBytes(root.ToJsonString()));

        // Act
        var spdx = JsonDocument.Parse(SaveText(loaded, SbomFormat.Spdx)).RootElement;
        var reloaded = TestSupport.Load(Encoding.UTF8.GetBytes(spdx.GetRawText()));

        // Assert: one annotation whose comment has one line for each property, none of them split
        var annotation = Assert.Single(TestSupport.SpdxPackage(spdx, "Native.Core").GetProperty("annotations").EnumerateArray());
        Assert.Equal(
            "sbommark:waiver:SBM7001=System library; sbommark:waiver:SBM7001:until=1999-01-01 supplier unknown\n" +
            "sbommark:waiver:SBM7001:reviewed-by=build-team\n" +
            "sbommark:waiver:SBM7001:until=2027-06-30",
            annotation.GetProperty("comment").GetString());

        // Assert: it reads back as one waiver with the normalized reason and the original expiry date, and nothing is foreign
        var waiver = Assert.Single(RecordedOnNative(reloaded));
        Assert.Equal(("SBM7001", "System library; sbommark:waiver:SBM7001:until=1999-01-01 supplier unknown", "build-team", new DateOnly(2027, 6, 30)),
            (waiver.Rule, waiver.Reason, waiver.ReviewedBy, waiver.Until));
        Assert.DoesNotContain("annotations", reloaded.Model.UnmappedCounts.Keys);
    }

    /// <summary>
    ///     Proves that a waiver line in a package comment is not a recorded waiver: it stays an unmapped comment line.
    /// </summary>
    [Fact]
    public void WaiverRoundTrip_Spdx_WaiverLineInPackageComment_NotRead()
    {
        // Arrange: the waiver of Native.Core moved from its annotation into its package comment
        var loaded = LoadSpdxChanged(native =>
        {
            var comment = native["annotations"]![0]!["comment"]!.GetValue<string>();
            native.AsObject().Remove("annotations");
            native["comment"] = comment;
        });

        // Assert
        Assert.Empty(RecordedOnNative(loaded));
        Assert.DoesNotContain(loaded.CheckDetailed(Options).RecordedWaivers, w => w.Component == "Native.Core");
    }

    /// <summary>
    ///     Proves that conflicting recorded waivers of one rule and component in SPDX are reported as SBM1108 (the first is
    ///     read and the other is kept as a foreign annotation), and that an identical repeat is no conflict.
    /// </summary>
    [Fact]
    public void WaiverRoundTrip_Spdx_DuplicateAnnotations_ConflictReportedIdenticalAccepted()
    {
        // Arrange: a second annotation for SBM7001 with another reason, and one that repeats the first
        static JsonNode Copy(JsonNode annotation, string? reason)
        {
            var copy = JsonNode.Parse(annotation.ToJsonString())!;
            if (reason != null)
            {
                copy["comment"] = "sbommark:waiver:SBM7001=" + reason;
            }

            return copy;
        }

        var conflicting = LoadSpdxChanged(native => native["annotations"]!.AsArray().Add(Copy(native["annotations"]![0]!, "Another reason")));
        var identical = LoadSpdxChanged(native => native["annotations"]!.AsArray().Add(Copy(native["annotations"]![0]!, null)));

        // Assert: the first waiver is read in both cases
        Assert.Equal("System library; supplier unknown", Assert.Single(RecordedOnNative(conflicting)).Reason);
        Assert.Equal("System library; supplier unknown", Assert.Single(RecordedOnNative(identical)).Reason);

        // Assert: the conflict is a warning and the other annotation is kept; the identical repeat is silent
        var warning = Assert.Single(conflicting.LoadDiagnostics, d => d.Code == "SBM1108");
        Assert.Equal(SbomSeverity.Warning, warning.Severity);
        Assert.Contains("Native.Core SBM7001", warning.Message, StringComparison.Ordinal);
        Assert.Equal(1, conflicting.Model.UnmappedCounts["annotations"]);
        Assert.DoesNotContain(identical.LoadDiagnostics, d => d.Code == "SBM1108");
        Assert.DoesNotContain("annotations", identical.Model.UnmappedCounts.Keys);
    }

    /// <summary>
    ///     Proves that a repeated waiver property in CycloneDX that says something else than the first is reported as
    ///     SBM1108 while the first is read, and that an identical repeat is silent.
    /// </summary>
    [Fact]
    public void WaiverRoundTrip_CycloneDx_DuplicateProperties_ConflictReportedIdenticalAccepted()
    {
        // Arrange: Native.Core with its reason repeated, once different and once the same
        static SbomDocument Load(string value)
        {
            var root = JsonNode.Parse(SaveText(TestSupport.Document(WaivedModel()), SbomFormat.CycloneDx))!;
            var native = root["components"]!.AsArray().Single(c => c!["name"]!.GetValue<string>() == "Native.Core")!;
            native["properties"]!.AsArray().Add(new JsonObject { ["name"] = "sbommark:waiver:SBM7001", ["value"] = value });
            return TestSupport.Load(Encoding.UTF8.GetBytes(root.ToJsonString()));
        }

        var conflicting = Load("Another reason");
        var identical = Load("System library; supplier unknown");

        // Assert
        Assert.Equal("System library; supplier unknown", Assert.Single(RecordedOnNative(conflicting)).Reason);
        Assert.Single(conflicting.LoadDiagnostics, d => d.Code == "SBM1108" && d.Message.Contains("Native.Core SBM7001", StringComparison.Ordinal));
        Assert.DoesNotContain(identical.LoadDiagnostics, d => d.Code == "SBM1108");
    }

    /// <summary>
    ///     Proves that adding a waiver to a loaded document changes its revision digest, so that a document that was edited
    ///     is recognized as modified, and that the digest does not change for an identical waiver.
    /// </summary>
    [Fact]
    public void WaiverRoundTrip_RevisionDigest_WaiverAdded_DigestChanges()
    {
        // Arrange: a loaded model
        var loaded = TestSupport.Load(Encoding.UTF8.GetBytes(SaveText(TestSupport.Document(WaivedModel()), SbomFormat.CycloneDx)));
        var model = loaded.Model;
        ModelOrdering.Canonicalize(model);
        var before = RevisionDigest.Compute(model);
        var component = model.Components.Values.Single(c => c.Name == "Open.Gap");

        // Act
        WaiverProperties.Write(component, new WaiverRecord("SBM7001", "added later", null, null));
        ModelOrdering.Canonicalize(model);
        var after = RevisionDigest.Compute(model);

        // Assert
        Assert.NotEqual(before, after);
    }

    /// <summary>
    ///     Proves that a waiver of the known-unknowns rule SBM7008 agrees in both formats, with the completeness mapping of
    ///     the SPDX reader (an unmarked dependency set reads as unknown, decision D20): the waiver of a component that is a
    ///     known unknown holds after a round trip, and the waiver of a component that states incomplete dependencies is
    ///     stale (SBM7312) in the model, in CycloneDX and in SPDX alike.
    /// </summary>
    [Fact]
    public void WaiverRoundTrip_Sbm7008_WaivedAndStaleAgreeInBothFormats()
    {
        // Arrange: a known unknown with a waiver, a component that states "dependencies-complete: false" with a waiver that
        // therefore matches nothing, and the same two states through the SPDX mapping
        var model = ConformanceFixtures.ConformantModel();
        ConformanceFixtures.AddDependency(model, "Unknown.Deps", c => c.DependencyCompleteness = Completeness.Unknown, true, true);
        ConformanceFixtures.AddDependency(model, "Incomplete.Deps", c => c.DependencyCompleteness = Completeness.Incomplete, true, true);
        var original = TestSupport.Document(model);
        var ntia = new SbomCheckOptions
        {
            Profiles = ["ntia-2021"],
            Waivers =
            [
                new SbomWaiver { Rule = "SBM7008", Component = "Unknown.Deps", Reason = "Vendor does not publish its dependencies", ReviewedBy = "build-team", Until = "2027-06-30" },
                new SbomWaiver { Rule = "SBM7008", Component = "Incomplete.Deps", Reason = "Was unknown once" },
            ],
        };
        var expected = Summarize(original.CheckDetailed(ntia));

        // Act
        var viaCycloneDx = Summarize(TestSupport.Load(Encoding.UTF8.GetBytes(SaveText(original, SbomFormat.CycloneDx))).CheckDetailed(ntia));
        var viaSpdx = Summarize(TestSupport.Load(Encoding.UTF8.GetBytes(SaveText(original, SbomFormat.Spdx))).CheckDetailed(ntia));

        // Assert: the model has the waived component and the stale waiver, and both formats give the same result
        Assert.Single(expected.Waived);
        Assert.Contains("SBM7008", expected.Waived[0], StringComparison.Ordinal);
        Assert.Contains("Unknown.Deps", expected.Waived[0], StringComparison.Ordinal);
        var stale = Assert.Single(expected.Findings);
        Assert.StartsWith("SBM7312:", stale, StringComparison.Ordinal);
        Assert.Contains("SBM7008 for 'Incomplete.Deps'", stale, StringComparison.Ordinal);
        Assert.Equal(expected.Waived, viaCycloneDx.Waived);
        Assert.Equal(expected.Findings, viaCycloneDx.Findings);
        Assert.Equal(expected.Waived, viaSpdx.Waived);
        Assert.Equal(expected.Findings, viaSpdx.Findings);
    }

    /// <summary>
    ///     Proves that a waiver of SBM7008 survives the SPDX round trip when the component is a known unknown only because
    ///     SPDX cannot say that its listed dependencies are complete: a component with a dependency and the state
    ///     "complete" reads back unknown, has a dependency, satisfies the rule, and its waiver is stale in every format.
    /// </summary>
    [Fact]
    public void WaiverRoundTrip_Sbm7008_CompleteWithDependencyReadsUnknownInSpdx_WaiverStaleInBothFormats()
    {
        // Arrange: a component that is complete and lists a dependency, with a waiver that does not match
        var model = ConformanceFixtures.ConformantModel();
        var native = ConformanceFixtures.AddDependency(model, "Native.Core", c => c.DependencyCompleteness = Completeness.Complete, true, true);
        var other = ConformanceFixtures.AddDependency(model, "Other.Part", _ => { }, true, true);
        model.Relationships.Add(new Relationship(native.Key, RelationshipKind.DependsOn, DependencyScope.Runtime, other.Key));
        var original = TestSupport.Document(model);
        var ntia = new SbomCheckOptions
        {
            Profiles = ["ntia-2021"],
            Waivers = [new SbomWaiver { Rule = "SBM7008", Component = "Native.Core", Reason = "stale" }],
        };

        // Act
        var viaCycloneDx = TestSupport.Load(Encoding.UTF8.GetBytes(SaveText(original, SbomFormat.CycloneDx)));
        var viaSpdx = TestSupport.Load(Encoding.UTF8.GetBytes(SaveText(original, SbomFormat.Spdx)));

        // Assert: the waiver is stale in the model and in both formats, and SPDX reads the completeness as unknown
        Assert.Equal(Completeness.Unknown, viaSpdx.Model.Components.Values.Single(c => c.Name == "Native.Core").DependencyCompleteness);
        foreach (var result in new[] { original, viaCycloneDx, viaSpdx }.Select(document => document.CheckDetailed(ntia)))
        {
            Assert.Equal(["SBM7312"], result.Findings.Select(f => f.Code));
            Assert.Empty(result.Waived);
        }
    }

    /// <summary>
    ///     Proves that a waiver that is not valid in a loaded SBOM (an unreadable expiry date) is not read, so it is not
    ///     shown as recorded either, and the finding is reported, so that an edited SBOM cannot crash a check.
    /// </summary>
    [Fact]
    public void WaiverRoundTrip_CycloneDx_EditedInvalidWaiver_FindingReportedAndRecordNotShown()
    {
        // Arrange: the written document with the expiry date of the waiver broken
        var json = SaveText(TestSupport.Document(WaivedModel()), SbomFormat.CycloneDx).Replace("2027-06-30", "next summer", StringComparison.Ordinal);

        // Act
        var result = TestSupport.Load(Encoding.UTF8.GetBytes(json)).CheckDetailed(Options);

        // Assert: Native.Core has no readable record and is not waived
        Assert.DoesNotContain(result.Waived, w => w.Component == "Native.Core");
        Assert.DoesNotContain(result.RecordedWaivers, w => w.Component == "Native.Core");
        Assert.Contains(result.Findings, f => f.Code == "SBM7001" && f.Message.Contains("Native.Core", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Regression for the trust boundary of a check (issue 101): a foreign, hand-written CycloneDX SBOM that records a
    ///     waiver of its own gap does not excuse it. The check reports the finding, counts it, shows the record as not
    ///     applied, and produces no stale or expired warning, whatever the record says.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData(",{\"name\":\"sbommark:waiver:SBM7001:reviewed-by\",\"value\":\"the producer\"},{\"name\":\"sbommark:waiver:SBM7001:until\",\"value\":\"2999-12-31\"}")]
    public void WaiverRoundTrip_ForeignCycloneDx_RecordedWaiverOfItsOwnGap_DoesNotExcuseTheFinding(string more)
    {
        // Arrange: a hand-written SBOM whose only dependency has no supplier and records a waiver of SBM7001
        var json = """
            {
              "bomFormat": "CycloneDX",
              "specVersion": "1.5",
              "version": 1,
              "metadata": {
                "timestamp": "2026-12-01T12:00:00Z",
                "component": { "type": "application", "name": "Foreign", "version": "1.0", "bom-ref": "root" }
              },
              "components": [
                {
                  "type": "library", "name": "Gap.Lib", "version": "1.0", "bom-ref": "gap",
                  "properties": [ { "name": "sbommark:waiver:SBM7001", "value": "Accepted by the producer" }__MORE__ ]
                }
              ],
              "dependencies": [ { "ref": "root", "dependsOn": [ "gap" ] } ]
            }
            """.Replace("__MORE__", more, StringComparison.Ordinal);

        // Act
        var result = TestSupport.Load(Encoding.UTF8.GetBytes(json)).CheckDetailed(new SbomCheckOptions { Profiles = ["ntia-2021"] });

        // Assert: the finding is there and counts, nothing is waived, the record is shown, and it is neither stale nor expired
        var finding = Assert.Single(result.Findings, f => f.Code == "SBM7001");
        Assert.Equal(SbomSeverity.Warning, finding.Severity);
        Assert.Contains("Gap.Lib", finding.Message, StringComparison.Ordinal);
        Assert.Empty(result.Waived);
        var recorded = Assert.Single(result.RecordedWaivers);
        Assert.Equal(("SBM7001", "Gap.Lib", "Accepted by the producer"), (recorded.Rule, recorded.Component, recorded.Reason));
        Assert.DoesNotContain(result.Findings, f => f.Code is "SBM7312" or "SBM7313");
    }
}
