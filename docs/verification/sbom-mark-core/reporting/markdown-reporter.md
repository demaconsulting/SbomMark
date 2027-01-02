### MarkdownReporter

#### Verification Approach

`MarkdownReporter` and its helpers `ReportGraph` and `StandardLicenseTexts` are verified with unit tests in
`Reporting/MarkdownReporterTests.cs` and `Reporting/MarkdownReporterExceptionTests.cs` (the license exceptions of the
notices). The tests generate a real document from the `PackageFixture` scenarios (or load a small CycloneDX document),
call the
public report methods of `SbomDocument` through the helper `ReportTestSupport`, which renders the report and the notices
from a document, and call `StandardLicenseTexts` directly. Nothing is mocked. The escaping routine `MarkdownText` has
its own unit tests (see *MarkdownText Verification*); the hostile-metadata tests below prove that the reporter uses it
for every text. The behavior of the default report, the options and the notices as a whole is verified by the Reporting
subsystem tests (see *Reporting Verification*).

#### Test Environment

N/A - standard test environment. The fixtures are created in a unique temporary folder and deleted after each test.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- The notices print the text that a component has of its own for a license identifier instead of the embedded standard
  text and the link, for that component and the components with the same text only, print each distinct text once
  with its components, and print a text of SbomMark 0.4.0 that belongs to no component once under its identifier,
  marked as not attributed (decisions D77 and D84).
- The notices print the standard text of each license exception of a `WITH` expression under its own heading with its
  own users, for every notices path; an exception that is not on the SPDX License List is an invalid expression
  (SBM1104); the embedded exception texts are exactly those of the embedded SPDX License List (GitHub issue #98).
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

**MarkdownReporter_Notices_ListedLicenseTextOfTheComponent_PrintedInsteadOfLinkAndStandardText**: A generated package
that redistributes a GPL package and an MIT package gets notices with the link to the license list for the GPL license
and the embedded standard text for MIT. After each of the two components has a text of its own, the notices print those
texts, the link and the standard text are gone, and the entry of the GPL license names `Gpl.Pkg` as its user. This
scenario is tested by the test of the same name (decisions D77 and D84).

**MarkdownReporter_Notices_OldShapeListedLicenseText_PrintedOnceAndNotAttributedToAComponent**: The same document holds
a text under the bare identifier `MIT` (the old shape) and gives the GPL package a text of its own. The old text is
printed once under the heading `MIT (text not attributed to a component)` without a list of components, the standard
MIT text is printed under `MIT (Mit.Pkg)` with its one user, and the text of the GPL package is printed once with it.
This scenario is tested by the test of the same name (decision D84).

**MarkdownReporter_Notices_TextOfAReplacedLicenseOrWrongDigest_StandardTextPrinted**: In the GPL and MIT document the
MIT package gets a text and then the license Apache-2.0, and the GPL package names an entry of the text shape whose hash
is not the hash of its text. The notices print neither text and print the link to the license list. This scenario is
tested by the test of the same name (decision D84).

**MarkdownReporter_Notices_ApacheWithLlvmException_ExceptionTextUnderItsOwnHeading**: A loaded SBOM whose bundled
component `Native` is under `Apache-2.0 WITH LLVM-exception` (the example of GitHub issue #98) gives notices with the
subsection `### Apache-2.0` and, after it, `### LLVM-exception` with the text of the exception and its own line
`Used by: Native.`, and no link to the license list. This scenario is tested by the test of the same name.

**MarkdownReporter_Notices_TwoExceptions_EachTextOnceWithItsOwnUsers**: A component with the two exceptions of
`(GPL-2.0-only WITH Classpath-exception-2.0) AND (Apache-2.0 WITH LLVM-exception)`, a second component that shares the
Classpath exception, a third with the LLVM exception written in lower case and one under MIT give one subsection and
one text for each exception, with the users of that exception only (`Both, Java` and `Both, Lower`), and the
subsections of the licenses keep their own users. This scenario is tested by the test of the same name.

**MarkdownReporter_Notices_ExceptionAtDepth_OneLevelBelowTheSection**: With the depth 2 the section is `###` and the
exception subsection `####`. This scenario is tested by the test of the same name.

**MarkdownReporter_Notices_UnknownException_Sbm1104AndNoInventedText**: An exception that is not on the SPDX License
List, an `AdditionRef-` and an unknown exception of a `LicenseRef-` each make the expression invalid: the load reports
SBM1104, the license of the component is NOASSERTION, and the notices have neither a License Texts section nor an
exception for it. This scenario is tested by the test of the same name (a theory over the three expressions).

**StandardLicenseTexts_FindException_EveryListedException_HasTheText**: The exception identifiers of the embedded list
and the embedded exception texts are the same set, every text is found and is not blank, and an unknown identifier and a
license identifier give null (so an update of the list without its texts fails). This scenario is tested by the test of
the same name.

**StandardLicenseTexts_FindException_Llvm_NormalizedText**: The text of `LLVM-exception` starts with its title, has LF
line endings, no run of blank lines and no final line feed. This scenario is tested by the test of the same name.

**GenerateCommand_Run_NoticesFile_ExceptionTextUnderItsOwnHeading** and
**GenerateCommand_Run_EmbedNotices_ExceptionTextInEmbeddedNotices** (tool unit tests, see *GenerateCommand
Verification*), **ReportCommand_Run_NoticesFlag_ExceptionLicense_PrintsExceptionText** (see *ReportCommand
Verification*) and **SbomMarkMsbuild_Pack_EmbedNoticesWithExceptionLicense_NoticesCarryTheExceptionText** (see
*SbomMarkMsbuild Verification*) prove the same behavior for every notices path: `generate --notices-file`,
`generate --embed-notices`, `report --notices` and `SbomMarkEmbedNotices`. They are evidence of the requirements of
those levels, not of this unit.
