### MarkdownReporter

#### Verification Approach

`MarkdownReporter` and its helpers `ReportGraph` and `StandardLicenseTexts` are verified with unit tests in
`Reporting/MarkdownReporterTests.cs`. The tests generate a real document from the `PackageFixture` scenarios, call the
public report methods of `SbomDocument` through the helper `ReportTestSupport`, which renders the report and the
notices from a document, and call `StandardLicenseTexts` directly. Nothing is mocked. The behavior of the default
report, the options and the notices as a whole is verified by the Reporting subsystem tests (see *Reporting
Verification*).

#### Test Environment

N/A - standard test environment. The fixtures are created in a unique temporary folder and deleted after each test.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- Grouping gives one table per license or per supplier, and `ThirdPartyOnly` leaves out first-party components.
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

**StandardLicenseTexts_Find_CommonLicenses_TextWithoutCopyrightPlaceholder**: The texts of MIT, Apache-2.0,
BSD-2-Clause, BSD-3-Clause and ISC are found and hold no copyright placeholder line, and an unknown identifier gives
null. This scenario is tested by `StandardLicenseTexts_Find_CommonLicenses_TextWithoutCopyrightPlaceholder`.

**MarkdownText_Inline_Metacharacters_AreEscaped** and the other `MarkdownText_*` scenarios: The helper `MarkdownText`
escapes pipes, backticks, brackets, angle brackets, emphasis characters, ampersands and backslashes; collapses line
breaks and control characters to spaces; neutralizes the words that start a block (`#`, `-`, `---`, `1.`); keeps
ordinary versions, license expressions and names unchanged; breaks bare addresses; builds a code span that backticks
cannot terminate; links only absolute `http` and `https` addresses; and renders a heading as one line. These scenarios
are tested by `MarkdownText_Inline_Metacharacters_AreEscaped`, `MarkdownText_Inline_Newlines_CollapseToOneLine`,
`MarkdownText_Inline_NullOrBlank_Empty`, `MarkdownText_Inline_BlockStartWords_AreNeutralized`,
`MarkdownText_Inline_OrdinaryMetadata_Unchanged`, `MarkdownText_Inline_BareUrl_NotAutolinked`,
`MarkdownText_CodeSpan_Backticks_CannotTerminate`, `MarkdownText_CodeSpan_TableCellAndMissing`,
`MarkdownText_Autolink_OnlyWebAddressesBecomeLinks` and `MarkdownText_Heading_UntrustedTitle_StaysOneHeading`.

**MarkdownReporter_Report_HostileMetadata_CannotInjectMarkdown**,
**MarkdownReporter_Notices_HostileMetadata_CannotInjectMarkdown** and
**MarkdownReporter_Report_HostileTitle_OneHeadingLine**: A foreign CycloneDX SBOM whose component name, version,
supplier and copyright carry headings, list items, links, images, raw HTML and pipes gives a report (for every grouping)
and notices with only the headings of the document, one list item per component, one table row per component and no
unescaped brackets or angle brackets, and a title with line breaks and headings stays one heading line. These scenarios
are tested by `MarkdownReporter_Report_HostileMetadata_CannotInjectMarkdown`,
`MarkdownReporter_Notices_HostileMetadata_CannotInjectMarkdown` and
`MarkdownReporter_Report_HostileTitle_OneHeadingLine`.
