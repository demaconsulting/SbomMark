### MarkdownReporter

#### Verification Approach

`MarkdownReporter` and its helpers `ReportGraph` and `StandardLicenseTexts` are verified with unit tests in
`Reporting/MarkdownReporterTests.cs`. The tests generate a real document from the `PackageFixture` scenarios, call the
public report methods of `SbomDocument` through the helper `ReportTestSupport`, which renders the report and the notices
from a document, and call `StandardLicenseTexts` directly. Nothing is mocked. The escaping routine `MarkdownText` has
its own unit tests (see *MarkdownText Verification*); the hostile-metadata tests below prove that the reporter uses it
for every text. The behavior of the default report, the options and the notices as a whole is verified by the Reporting
subsystem tests (see *Reporting Verification*).

#### Test Environment

N/A - standard test environment. The fixtures are created in a unique temporary folder and deleted after each test.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- Grouping gives one table per license or per supplier, `ThirdPartyOnly` leaves out first-party components, and the Purl
  column is in every table only with `IncludePurl`.
- A heading depth outside 1 to 6 is rejected.
- A package that redistributes nothing gets a notices document that says so.
- The output has LF line endings and one final line feed, and is the same on every call.
- The standard license texts have no copyright placeholder line.

#### Test Scenarios

**MarkdownReporter_Report_GroupByLicense_OneTablePerLicense**: The report is grouped by license; the groups are in
order (BSD-3-Clause before MIT) and each has its own table, two tables in all. This scenario is tested by
`MarkdownReporter_Report_GroupByLicense_OneTablePerLicense`.

**MarkdownReporter_Report_GroupBySupplier_OneTablePerSupplier**: The report is grouped by supplier; the group headings
name the suppliers (`Jb Evain` and `Sam Harwell`). This scenario is tested by
`MarkdownReporter_Report_GroupBySupplier_OneTablePerSupplier`.

**MarkdownReporter_Report_IncludePurl_GroupedTablesHavePurlColumn**: With `IncludePurl` and grouping by license, both
tables have the header with the Purl column and its separator, and a row ends with its purl as a code span. This
scenario is tested by `MarkdownReporter_Report_IncludePurl_GroupedTablesHavePurlColumn`.

**MarkdownReporter_Report_Default_GroupedTablesHaveNoPurlColumn**: By default, with grouping by supplier and the
build-time section, every table row has four cells and the report holds no purl. This scenario is tested by
`MarkdownReporter_Report_Default_GroupedTablesHaveNoPurlColumn`.

**MarkdownReporter_Report_ThirdPartyOnly_ExcludesFirstParty**: With `ThirdPartyOnly`, the first-party project
`Fixture.Core` is not listed and `Mono.Cecil` is. This scenario is tested by
`MarkdownReporter_Report_ThirdPartyOnly_ExcludesFirstParty`.

**MarkdownReporter_Report_DepthOutOfRange_Rejected**: A report depth of 0 and a notices depth of 7 throw
`ArgumentOutOfRangeException`, and a custom title is used as the title. This scenario is tested by
`MarkdownReporter_Report_DepthOutOfRange_Rejected`.

**MarkdownReporter_Notices_NothingRedistributed_SaysSo**: The notices of a library that only declares a dependency are
exactly the title and the sentence that the package redistributes no third-party component. This scenario is tested by
`MarkdownReporter_Notices_NothingRedistributed_SaysSo`.

**MarkdownReporter_Output_LfOnlyOneFinalNewlineRepeatable**: The report and the notices have no carriage return, end
with exactly one line feed, and are identical when rendered twice. This scenario is tested by
`MarkdownReporter_Output_LfOnlyOneFinalNewlineRepeatable`.

**MarkdownReporter_Notices_NoticeWithCodeFence_CannotBreakOut**: A bundled package whose NOTICE text closes a code fence
and writes a heading is rendered with a five-backtick fence that is longer than any backtick run of the text, and the
injected heading stays inside the fenced block. This scenario is tested by
`MarkdownReporter_Notices_NoticeWithCodeFence_CannotBreakOut`.

**MarkdownReporter_Fenced_FenceLongerThanAnyBacktickRun**: Plain text gets a three-backtick fence, text with a run of
two backticks keeps it, and text with a run of three backticks gets a four-backtick fence. This scenario is tested by
`MarkdownReporter_Fenced_FenceLongerThanAnyBacktickRun`.

**StandardLicenseTexts_Find_CommonLicenses_TextWithoutCopyrightPlaceholder**: The texts of MIT, Apache-2.0,
BSD-2-Clause, BSD-3-Clause and ISC are found and hold no copyright placeholder line, and an unknown identifier gives
null. This scenario is tested by `StandardLicenseTexts_Find_CommonLicenses_TextWithoutCopyrightPlaceholder`.

**MarkdownReporter_Report_HostileMetadata_CannotInjectMarkdown**,
**MarkdownReporter_Notices_HostileMetadata_CannotInjectMarkdown** and
**MarkdownReporter_Report_HostileTitle_OneHeadingLine**: A foreign CycloneDX SBOM whose component name, version,
supplier and copyright carry headings, list items, links, images, raw HTML and pipes gives a report (for every grouping)
and notices with only the headings of the document, one list item per component, one table row per component and no
unescaped brackets or angle brackets, and a title with line breaks and headings stays one heading line. These scenarios
are tested by `MarkdownReporter_Report_HostileMetadata_CannotInjectMarkdown`,
`MarkdownReporter_Notices_HostileMetadata_CannotInjectMarkdown` and
`MarkdownReporter_Report_HostileTitle_OneHeadingLine`.
