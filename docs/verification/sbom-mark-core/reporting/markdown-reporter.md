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
- The notices print the text that the document holds for a license identifier instead of the embedded standard text and
  the link (decision D77).
- Grouping gives one table per license or per supplier and leaves out the column of the grouped-by field (an ungrouped
  table keeps all columns), `ThirdPartyOnly` leaves out first-party components, and the Purl column is the last column
  of every table only with `IncludePurl`.
- A heading depth outside 1 to 6 is rejected.
- A package that redistributes nothing gets a notices document that says so.
- The output has LF line endings and one final line feed, and is the same on every call.
- The standard license texts have no copyright placeholder line.

#### Test Scenarios

**MarkdownReporter_Report_GroupByLicense_OneTablePerLicense**: The report is grouped by license; the groups are in
order (BSD-3-Clause before MIT) and each has its own table, two tables in all, with the header `Name`, `Version` and
`Supplier` (no License column). This scenario is tested by `MarkdownReporter_Report_GroupByLicense_OneTablePerLicense`.

**MarkdownReporter_Report_GroupBySupplier_OneTablePerSupplier**: The report is grouped by supplier; the group headings
name the suppliers (`Jb Evain` and `Sam Harwell`). This scenario is tested by
`MarkdownReporter_Report_GroupBySupplier_OneTablePerSupplier`.

**MarkdownReporter_Report_GroupByLicense_OmitsLicenseColumn**: With grouping by license and the build-time section,
every table header is `Name`, `Version`, `Supplier` with a three-column separator, no table has a License column, and a
row is `Mono.Cecil`, `0.11.6`, `Jb Evain`. This scenario is tested by
`MarkdownReporter_Report_GroupByLicense_OmitsLicenseColumn`.

**MarkdownReporter_Report_GroupBySupplier_OmitsSupplierColumn**: With grouping by supplier and the build-time section,
every table header is `Name`, `Version`, `License` with a three-column separator, no table has a Supplier column, and a
row is `Mono.Cecil`, `0.11.6`, `MIT`. This scenario is tested by
`MarkdownReporter_Report_GroupBySupplier_OmitsSupplierColumn`.

**MarkdownReporter_Report_NoGrouping_KeepsAllColumns**: Without grouping the table has the columns Name, Version,
License and Supplier, and Purl as the fifth when asked. This scenario is tested by
`MarkdownReporter_Report_NoGrouping_KeepsAllColumns`.

**MarkdownReporter_Report_IncludePurl_GroupedTablesHavePurlColumn**: With `IncludePurl` and grouping by license, both
tables have the header `Name`, `Version`, `Supplier`, `Purl` and its four-column separator, and a row ends with its
purl as a code span. This scenario is tested by `MarkdownReporter_Report_IncludePurl_GroupedTablesHavePurlColumn`.

**MarkdownReporter_Report_GroupBySupplier_IncludePurl_PurlLastColumn**: With `IncludePurl` and grouping by supplier, the
header is `Name`, `Version`, `License`, `Purl`, there is no Supplier column, and the purl is the last cell of a row.
This scenario is tested by `MarkdownReporter_Report_GroupBySupplier_IncludePurl_PurlLastColumn`.

**MarkdownReporter_Report_Default_GroupedTablesHaveNoPurlColumn**: By default, with grouping by supplier and the
build-time section, every table row has three cells and the report holds no purl. This scenario is tested by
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

**MarkdownReporter_Notices_ListedLicenseTextInTheDocument_PrintedInsteadOfLinkAndStandardText**: A generated package
that redistributes a GPL package and an MIT package gets notices with the link to the license list for the GPL license
and the embedded standard text for MIT. After the document holds a text for each identifier, the notices print those
texts, the link and the standard text are gone, and the entry of the GPL license names `Gpl.Pkg` as its user. This
scenario is tested by the test of the same name (decision D77).
