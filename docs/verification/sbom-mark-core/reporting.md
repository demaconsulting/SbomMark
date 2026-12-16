## Reporting

### Verification Approach

The `Reporting` subsystem is verified by integration tests defined in `ReportingSubsystemTests.cs`. Each test generates
a real SBOM document with `SbomGenerator.Generate` from the fixture packages of the Generation tests (`PackageFixture`
and the tool scenario of `ReportTestSupport`: a tool that bundles an internal project, which brings Antlr4,
FileSystemGlobbing and Mono.Cecil, plus a source-only package and two build tools), and then calls the public
`SbomDocument.WriteDependencyReport` and `WriteThirdPartyNotices` and inspects the Markdown. Nothing is mocked. The
units are verified in their own documents: see *MarkdownReporter Verification* and *MarkdownText Verification*. The
golden files that prove the exact output are in the system tests (see *SbomMarkCore Verification*).

### Test Environment

N/A - standard test environment. The fixtures are created in a unique temporary folder and deleted at the end of each
test.

### Acceptance Criteria

- All integration tests pass with zero failures.
- The report is a table with the columns name, version, license and supplier, with a purl column only when asked, and
  the heading depth offsets every heading.
- By default the report lists the direct, shipped dependencies only; the transitive dependencies and the build-time
  components appear only when asked, independently of each other.
- The notices contain no component version, write each license text once with the components that use it, and include
  the upstream notice text.
- The report has a title and a summary, a deterministic order, groups by license or supplier, a third-party filter and
  options that combine independently.
- The notices list each component with its license, the license texts and the upstream notices at the given depth.

### Test Scenarios

**ReportingSubsystem_Depth_OffsetsAllHeadings**: The report is written at depth 1 and at depth 3, with the build section
and grouping by license so that every heading level appears; every heading of the second report is the heading of the
first report two levels deeper, in the same order. This scenario is tested by
`ReportingSubsystem_Depth_OffsetsAllHeadings`.

**ReportingSubsystem_Report_ColumnsNameVersionLicenseSupplier**: The report holds a table whose header is Name,
Version, License and Supplier, a complete row for Mono.Cecil with its version, license and supplier, and no purl
anywhere. This scenario is tested by `ReportingSubsystem_Report_ColumnsNameVersionLicenseSupplier`.

**ReportingSubsystem_Report_IncludePurl_AddsPurlColumn**: With `IncludePurl`, the header is Name, Version, License,
Supplier and Purl, and the row of Mono.Cecil ends with its purl as a code span. This scenario is tested by
`ReportingSubsystem_Report_IncludePurl_AddsPurlColumn`.

**ReportingSubsystem_Default_ListsDirectShippedOnly**: The default report lists the bundled packages that the
first-party project chose and does not list the build tools. This scenario is tested by
`ReportingSubsystem_Default_ListsDirectShippedOnly`.

**ReportingSubsystem_Dependencies_All_ListsTransitive**: A transitive dependency of a third-party package is absent from
the default report and present when `Dependencies` is `All`. This scenario is tested by
`ReportingSubsystem_Dependencies_All_ListsTransitive`.

**ReportingSubsystem_IncludeBuildDependencies_AddsSeparateSection**: The build-time components are listed in a separate
section after the shipped components only when `IncludeBuildDependencies` is set, with either value of `Dependencies`.
This scenario is tested by `ReportingSubsystem_IncludeBuildDependencies_AddsSeparateSection`.

**ReportingSubsystem_Notices_ContainNoVersions**: The notices of the tool package name the redistributed components and
hold no component version. This scenario is tested by `ReportingSubsystem_Notices_ContainNoVersions`.

**ReportingSubsystem_Notices_LicenseTextWrittenOnce**: A license text is written once, followed by the components that
use it. This scenario is tested by `ReportingSubsystem_Notices_LicenseTextWrittenOnce`.

**ReportingSubsystem_Notices_UpstreamNoticeIncluded**: The upstream `NOTICE` text of a redistributed component is in the
notices. This scenario is tested by `ReportingSubsystem_Notices_UpstreamNoticeIncluded`.

**ReportingSubsystem_Report_TitleAndSummary**: The report of the tool scenario starts with `# Dependency Report`, a
summary sentence that names the subject and `5 shipped components`; a title that the caller gives replaces the default.
This scenario is tested by `ReportingSubsystem_Report_TitleAndSummary`.

**ReportingSubsystem_Report_DeterministicOrder**: The report with every option is rendered twice and is identical, and
the component names of the default report are in ordinal order. This scenario is tested by
`ReportingSubsystem_Report_DeterministicOrder`.

**ReportingSubsystem_Report_GroupsByLicenseAndSupplier**: Grouping by license gives the headings `MIT` and
`BSD-3-Clause`, grouping by supplier gives `Jb Evain` and `Sam Harwell`, and every group report lists the same
components as the ungrouped one. This scenario is tested by `ReportingSubsystem_Report_GroupsByLicenseAndSupplier`.

**ReportingSubsystem_Report_GroupedByField_OmitsThatColumn**: For grouping by license and by supplier with the purl
column, every table header is `Name`, `Version`, the other of License and Supplier, then `Purl`; the grouped-by column
is in no table, and the ungrouped report keeps `License` and `Supplier`. This scenario is tested by
`ReportingSubsystem_Report_GroupedByField_OmitsThatColumn`.

**ReportingSubsystem_Report_EveryGroupField_OmitsOneColumn**: For every value of `SbomReportGrouping` except none, the
table has exactly one column less than the ungrouped table, so that a grouping field that is added later fails until its
column is handled. This scenario is tested by `ReportingSubsystem_Report_EveryGroupField_OmitsOneColumn`.

**ReportingSubsystem_Report_ThirdPartyOnly_ExcludesFirstParty**: The default report lists the first-party project
`Fixture.Core`; with the third-party filter it does not, and `Mono.Cecil` stays. This scenario is tested by
`ReportingSubsystem_Report_ThirdPartyOnly_ExcludesFirstParty`.

**ReportingSubsystem_Report_OptionCombination_AppliesEachOption**: Depth 2, grouping by license, the third-party filter,
all dependencies and the build section together give a level-2 title, license groups, the build-time section with
`SonarAnalyzer.CSharp` and no first-party row. This scenario is tested by
`ReportingSubsystem_Report_OptionCombination_AppliesEachOption`.

**ReportingSubsystem_Notices_CompleteContentAtDepth**: Notices of the tool scenario at depth 2 with a title start with
that title, list `Antlr4.Runtime.Standard` and `Mono.Cecil` with their licenses, put the license texts after the
component list, and do not list the first-party project. This scenario is tested by
`ReportingSubsystem_Notices_CompleteContentAtDepth`.
