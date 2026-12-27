### AssetsFile

#### Verification Approach

`AssetsFile` and its helper `NuGetVersion` are verified with unit tests in `Generation/AssetsFileTests.cs`. The
`AssetsFile` tests read assets files that the `PackageFixture` writes, including the ApiMark.Tool-shaped file with a
project reference, and files that are missing, malformed or of an unsupported version. `NuGetVersion` is tested directly
with theory data. Nothing is mocked. The unit was planned as `AssetsFileReader`; the tests use the implemented name.

#### Test Environment

N/A - standard test environment. The assets files are created in a temporary folder and deleted after the test.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- The file version, the project name, the direct packages and projects, the targets, the project and content-file flags
  and the framework normalization are read correctly.
- A missing, malformed or unsupported file gives exactly SBM3001 and no object.
- Versions normalize to the NuGet form, and ranges follow NuGet's rules.
- The direct packages that the restore data marks as auto-referenced are listed as implicit packages of their
  framework, and no other mark is taken for one.

#### Test Scenarios

**AssetsFile_Read_Version3_ReadsGraphAndFindsTargets**: The tool fixture file is read; it has the version 3, the project
name `DemaConsulting.Fixture.Tool`, the direct packages `Microsoft.SourceLink.GitHub`, `Polyfill` and
`SonarAnalyzer.CSharp`, the direct project `Fixture.Core`; the `net10.0` target holds the project (flagged as a
project) and `Polyfill` (flagged as compiling content), `net8.0` is not found, and the long framework names
`.NETStandard,Version=v2.0`, `.NETCoreApp,Version=v8.0` and `.NETFramework,Version=v4.8` normalize to `netstandard2.0`,
`net8.0` and `net48`. This scenario is tested by `AssetsFile_Read_Version3_ReadsGraphAndFindsTargets`.

**AssetsFile_Read_MissingMalformedOrUnsupported_ReportsSbm3001**: A path that does not exist, a file that is not JSON
and a file of version 2 are read; each returns null with exactly SBM3001. This scenario is tested by
`AssetsFile_Read_MissingMalformedOrUnsupported_ReportsSbm3001`.

**AssetsFile_Read_WrongJsonKinds_ReportsSbm3001AndIgnoresNonStringFiles**: Files whose JSON has the wrong kind for the
version or the targets (an array, null, a number, a string version, an out-of-range version, a root that is an array)
each return null with exactly SBM3001 and throw nothing; a file whose library entries are a number, an object or null is
read, and those entries are ignored while a library that is not an object is skipped. This scenario is tested by
`AssetsFile_Read_WrongJsonKinds_ReportsSbm3001AndIgnoresNonStringFiles`.

**AssetsFile_Read_OversizeUnreadableOrFolder_ReportsSbm3001**: A file one byte above the limit is refused with SBM3001
and a file of exactly the limit is read; a folder in place of the file is SBM3001 and does not throw; on Windows a file
that another process holds exclusively is SBM3001 ("cannot be read"). The default limit is 128 MiB. This scenario is
tested by `AssetsFile_Read_OversizeUnreadableOrFolder_ReportsSbm3001`; the bound on the bytes that the opened stream
delivers is tested by `BoundedReader_ReadBytes_LimitIsEnforcedOnDeliveredBytes` (see *ConfinedFiles Verification*).

**NuGetVersion_Normalize_GivesNuGetForm**: `1.0` becomes `1.0.0`, `1.2.3.0` becomes `1.2.3`, `1.2.3.4` stays, build
metadata is dropped, release labels are kept, and text that is not a version is returned unchanged. This scenario is
tested by `NuGetVersion_Normalize_GivesNuGetForm`.

**NuGetVersion_Satisfies_FollowsRangeRules**: A plain version is a minimum, `[1.0.0]` is exact, `[1.0.0, 2.0.0)`
excludes its upper bound, `(1.0.0, )` excludes its lower bound, a pre-release minimum accepts the release, and a
floating range is satisfied. This scenario is tested by `NuGetVersion_Satisfies_FollowsRangeRules`.

**NuGetVersion_CompareTo_PrereleaseBeforeStable**: `1.0.0-beta.2` is below `1.0.0-beta.10`, which is below `1.0.0`. This
scenario is tested by `NuGetVersion_CompareTo_PrereleaseBeforeStable`.

**NuGetVersion_CompareTo_HugeNumericLabels_CompareAsNumbers**: Numeric release labels of any length compare as numbers
(`9223372036854775807` below `9223372036854775808`, `99999999999999999999999` below `100000000000000000000000`, leading
zeros ignored, a numeric label below an alphanumeric one), and equal versions have equal hash codes. This scenario is
tested by `NuGetVersion_CompareTo_HugeNumericLabels_CompareAsNumbers`.

**NuGetVersion_ToIdentityString_EqualVersions_HaveOneText**: Versions that compare equal have one identity text: label
case, leading zeros of numeric labels (also beyond 64 bits), a zero fourth part and build metadata do not matter
(`1.0.0-Beta.01+abc` and `1.0.0.0-BETA.1` are `1.0.0-beta.1`). This scenario is tested by
`NuGetVersion_ToIdentityString_EqualVersions_HaveOneText`.

**AssetsFile_NormalizeFramework_NativeSpellings_AreOneName**: `native`, `native0.0`, `Native,Version=v0.0`,
`native,Version=v0.0,Profile=x` and `native,Version=v1.0` are `native`; `natively` and `native0.0.x` are not changed.
This scenario is tested by `AssetsFile_NormalizeFramework_NativeSpellings_AreOneName`.

**AssetsFile_Read_AutoReferenced_ListedAsImplicitPackages**: A `netstandard2.0` file whose direct dependency
`NETStandard.Library` carries `autoReferenced: true` (the package that it depends on is no direct dependency) and
whose other direct dependency carries the string `"true"` lists only `NETStandard.Library` as implicit, finds it by the
long and the short framework name, lists both direct packages, and lists nothing for a framework that the file does not
have. This scenario is tested by `AssetsFile_Read_AutoReferenced_ListedAsImplicitPackages` (decision D75).

**AssetsFile_Read_LibraryWithoutIdentity_ReportsSbm3001**: Assets files whose library key is `Fuzz.Dep` (no version),
`Fuzz.Dep/` (an empty version), `Fuzz.Dep/ ` (a white-space version) or `/1.0.0` (an empty name), or whose dependency
has an empty or white-space id, are each read as null with one SBM3001 whose message says that the file is malformed.
This scenario is tested by `AssetsFile_Read_LibraryWithoutIdentity_ReportsSbm3001`.
