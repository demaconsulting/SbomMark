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
- The report is a table with the columns name, version, license, supplier and purl, and the heading depth offsets every
  heading.
- By default the report lists the direct, shipped dependencies only; the transitive dependencies and the build-time
  components appear only when asked, independently of each other.
- The notices contain no component version, write each license text once with the components that use it, and include
  the upstream notice text.

### Test Scenarios

**ReportingSubsystem_Depth_OffsetsAllHeadings**: The report is written at depth 1 and at depth 3, with the build section
and grouping by license so that every heading level appears; every heading of the second report is the heading of the
first report two levels deeper, in the same order. This scenario is tested by
`ReportingSubsystem_Depth_OffsetsAllHeadings`.

**ReportingSubsystem_Report_ColumnsNameVersionLicenseSupplierPurl**: The report holds a table whose header is Name,
Version, License, Supplier and Purl, and a complete row for Mono.Cecil with its version, license, supplier and purl.
This scenario is tested by `ReportingSubsystem_Report_ColumnsNameVersionLicenseSupplierPurl`.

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
