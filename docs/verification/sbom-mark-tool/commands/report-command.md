### ReportCommand

#### Verification Approach

`ReportCommand` is verified with unit tests defined in `ReportCommandTests.cs`. Each test generates the SBOMs of a
small package fixture with `GenerateCommand` into a temporary folder, then runs `ReportCommand.Run` on a silent
`Context` that logs to a file; the log holds the Markdown that went to standard output and the diagnostics. No
mocking is applied: the tests use the real SbomMarkCore library and the file system.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- The Markdown goes to standard output without `--output`, and to the file with it, as UTF-8 with LF line endings.
- `--depth` and `--title` set the title; `--dependencies all` and `--notices` change the content.
- A package input is read through its embedded SBOM.
- A wrong input or option value is an error with a descriptive message.
- `--group`, `--third-party-only`, `--build-dependencies` and `--purl` change the report as the options say, and have no
  effect without them.

#### Test Scenarios

**ReportCommand_Run_NoOutputOption_WritesMarkdownToOutput**: the report of a generated CycloneDX SBOM, without
`--output`, starts with a level-1 heading and names `Fixture.Dep`. This scenario is tested by
`ReportCommand_Run_NoOutputOption_WritesMarkdownToOutput`.

**ReportCommand_Run_OutputOption_WritesFileWithLfEndings**: with `--output` in a folder that does not exist, the file
of the SPDX report starts with `#`, has no byte order mark and no carriage return, and the command says
where it wrote. This scenario is tested by `ReportCommand_Run_OutputOption_WritesFileWithLfEndings`.

**ReportCommand_Run_DepthAndTitle_OffsetsHeadings**: `--depth 3 --title` gives a level-3 title and no heading above
level 3. This scenario is tested by `ReportCommand_Run_DepthAndTitle_OffsetsHeadings`.

**ReportCommand_Run_DependenciesAll_ListsTransitiveDependencies**: the default report does not name the transitive
dependency `Fixture.Transitive`; `--dependencies all` does. This scenario is tested by
`ReportCommand_Run_DependenciesAll_ListsTransitiveDependencies`.

**ReportCommand_Run_NoticesFlag_WritesNotices**: `--notices` writes a document that differs from the report and names
`Fixture.Dep`. This scenario is tested by `ReportCommand_Run_NoticesFlag_WritesNotices`.

**ReportCommand_Run_NoticesFlag_ExceptionLicense_PrintsExceptionText**: `--notices` is run on a CycloneDX file, on an
SPDX file and on a `.nupkg` that embeds a CycloneDX SBOM, each with a bundled component `Native` under
`Apache-2.0 WITH LLVM-exception` (GitHub issue #98); every notices output has the subsections `### Apache-2.0` and
`### LLVM-exception`, the text of the exception and `Used by: Native.`. This scenario is tested by the test of the same
name (a theory over the three inputs).

**ReportCommand_Run_NupkgInput_ReadsEmbeddedSbom**: a `.nupkg` that holds the SPDX SBOM under `_manifest/` is
reported; the report names `Fixture.Dep`. This scenario is tested by `ReportCommand_Run_NupkgInput_ReadsEmbeddedSbom`.

**ReportCommand_Run_NupkgWithoutSbom_ReportsSbm6001AndExitsOne**: a `.nupkg` without an SBOM gives `error SBM6001:`
that names the package, exit code 1 and no output file. This scenario is tested by
`ReportCommand_Run_NupkgWithoutSbom_ReportsSbm6001AndExitsOne`.

**ReportCommand_Run_MissingOrBrokenPackage_ReportsSbm3007AndExitsOne**: a `.nupkg` that does not exist and one that is
not a zip archive each give `error SBM3007:` and exit code 1. This scenario is tested by
`ReportCommand_Run_MissingOrBrokenPackage_ReportsSbm3007AndExitsOne`.

**ReportCommand_Run_MissingSbomFile_ReportsErrorAndExitsOne**: a file that does not exist gives `error SBM1001:` and
exit code 1. This scenario is tested by `ReportCommand_Run_MissingSbomFile_ReportsErrorAndExitsOne`.

**ReportCommand_Run_InvalidArguments_ThrowsArgumentException**: no input, two inputs, an invalid `--group` and an
invalid `--dependencies` each throw an `ArgumentException` with a descriptive message. This scenario is tested by
`ReportCommand_Run_InvalidArguments_ThrowsArgumentException`.

**ReportCommand_Run_Group_OneTablePerLicenseOrSupplier**: A hand-written CycloneDX SBOM with two licenses and suppliers
is reported with `--group license`, `--group supplier` and without a group; the group headings (`Apache-2.0`, `MIT`,
`Beta Inc`, `Zed Corp`) appear only with the option. This scenario is tested by
`ReportCommand_Run_Group_OneTablePerLicenseOrSupplier`.

**ReportCommand_Run_Group_OmitsGroupedByColumn**: The same SBOM is reported with `--group license` and
`--group supplier`, with and without `--purl`, and without a group. The license groups have the header Name, Version,
Supplier and no License column; the supplier groups have Name, Version, License and no Supplier column; with `--purl`
the Purl column is the last one in both; the ungrouped report keeps all four columns. This scenario is tested by
`ReportCommand_Run_Group_OmitsGroupedByColumn`.

**ReportCommand_Run_ThirdPartyOnly_LeavesOutFirstParty**: The first-party component of the same SBOM is a table row of
the default report and not of the report with `--third-party-only`; a third-party component stays. This scenario is
tested by `ReportCommand_Run_ThirdPartyOnly_LeavesOutFirstParty`.

**ReportCommand_Run_BuildDependencies_AddsSeparateSection**: The build tool of the same SBOM is a table row only with
`--build-dependencies`, and after the shipped components. This scenario is tested by
`ReportCommand_Run_BuildDependencies_AddsSeparateSection`.

**ReportCommand_Run_Purl_AddsPurlColumnOnlyWhenAsked**: The default report of the same SBOM has the header Name,
Version, License and Supplier and no purl; with `--purl` the header has the Purl column and the row of `Zed.Lib` ends
with its purl as a code span. This scenario is tested by `ReportCommand_Run_Purl_AddsPurlColumnOnlyWhenAsked`.
