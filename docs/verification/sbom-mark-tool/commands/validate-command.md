### ValidateCommand

#### Verification Approach

`ValidateCommand` is verified with unit tests in `ValidateCommandTests.cs`. Each test writes small SBOM files into a
temporary folder (`CheckFixtures`) and runs `Program.Main` in the test process with the console captured, so the
arguments go through `Context.Create` and `Program.Run` to the command, the real `SbomValidator` of the tool with its
embedded schemas, the real core library for `--profile`, and the exit code that `Main` returns (including 2). Nothing is
mocked. The tests use valid documents
of every supported version, the same documents broken in one place, and the good document of the check tests for the
profile cases.

#### Test Environment

N/A - standard test environment. The tests replace the console writers, so the class is in the `Sequential` test
collection. The files are created in a unique temporary folder and deleted after each test.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- A valid document of each of the six versions prints `{file}: valid ({format} {version})` and exits with 0, with
  nothing on standard error; a misnamed file is detected from its content.
- A CycloneDX or SPDX document that breaks its schema prints the invalid line with the number of violations, the `error
  SBM8001` line with the location, kind and line, and the summary on standard error, and exits with 1; at most 100
  violations are printed and the others are counted.
- A file that is not JSON, JSON that is not an SBOM and an unsupported version exit with 1 and their codes; the
  unsupported version names the validated versions.
- Several files are reported in order, and one invalid file makes the run exit with 1 with a summary that counts it.
- `--profile` findings make a valid document invalid and are listed, a clean document stays valid with a line that names
  the profiles, a document that breaks its schema is not checked against profiles and the output says so, and repeated
  and separated profile names are all checked.
- No file, a missing file, a folder, a file that cannot be read, an unknown or blank profile name and an option of
  another command exit with 2 and print no result; the profile and the files are checked, and every file is read once
  (at most 16 MiB), before any file is validated. A file of more than 16 MiB stays an invalid document (SBM8002, exit
  code 1), with or without `--profile`.
- `--silent` hides the output and keeps the exit code, and `--log` keeps the results.

#### Test Scenarios

**ValidateCommand_Run_ValidDocument_ExitsZeroWithFormatAndVersion**: Each of the six versions. This scenario is tested
by `ValidateCommand_Run_ValidDocument_ExitsZeroWithFormatAndVersion`.

**ValidateCommand_Run_InvalidCycloneDx_ExitsOneWithViolation** and
**ValidateCommand_Run_InvalidSpdx_ExitsOneWithViolation**: A component of an unknown type; an SPDX document without its
name in both versions. These scenarios are tested by `ValidateCommand_Run_InvalidCycloneDx_ExitsOneWithViolation` and
`ValidateCommand_Run_InvalidSpdx_ExitsOneWithViolation`.

**ValidateCommand_Run_NotASupportedDocument_ExitsOneWithLoadCode**: Text that is not JSON, JSON that is not an SBOM,
CycloneDX 1.3 and SPDX 3. This scenario is tested by `ValidateCommand_Run_NotASupportedDocument_ExitsOneWithLoadCode`.

**ValidateCommand_Run_SeveralFiles_ReportsEachInOrder**: A valid CycloneDX file, an invalid one and a valid SPDX file.
This scenario is tested by `ValidateCommand_Run_SeveralFiles_ReportsEachInOrder`.

**ValidateCommand_Run_ManyViolations_PrintsOneHundredAndCountsTheRest**: 150 components of an unknown type. This
scenario is tested by `ValidateCommand_Run_ManyViolations_PrintsOneHundredAndCountsTheRest`.

**ValidateCommand_Run_Profile_FindingsMakeTheDocumentInvalid**, **ValidateCommand_Run_ProfilesPassed_ExitsZero**,
**ValidateCommand_Run_InvalidDocumentWithProfile_SkipsTheProfiles** and
**ValidateCommand_Run_ProfileNames_RepeatedAndSeparatedAreAllChecked**: The profile cases. These scenarios are tested by
the tests of the same names.

**ValidateCommand_Run_NoFile_ExitsTwo**, **ValidateCommand_Run_MissingFile_ExitsTwoBeforeAnyValidation**,
**ValidateCommand_Run_Folder_ExitsTwo**, **ValidateCommand_Run_UnknownProfile_ExitsTwoBeforeReadingFiles**,
**ValidateCommand_Run_BlankProfile_ExitsTwo** and **ValidateCommand_Run_OptionOfAnotherCommand_ExitsTwo**: The usage
errors. These scenarios are tested by the tests of the same names.

**ValidateCommand_Run_UnreadableFile_ExitsTwoBeforeAnyResult**: A valid file followed by a file that another handle
holds open without sharing; the run exits with 2 and prints no result, not even for the valid file. This scenario is
tested by `ValidateCommand_Run_UnreadableFile_ExitsTwoBeforeAnyResult`.

**ValidateCommand_Run_FileLargerThanLimitWithProfile_IsInvalidSbm8002**: A file of 16 MiB and one byte with `--profile`
is invalid with SBM8002 (exit code 1, not a usage error) and the profiles are not checked. This scenario is tested by
`ValidateCommand_Run_FileLargerThanLimitWithProfile_IsInvalidSbm8002`.

**ValidateCommand_Run_Silent_HidesOutputKeepsExitCode**, **ValidateCommand_Run_Log_WritesTheResults**,
**ValidateCommand_Run_MisnamedFile_DetectedFromContent** and **ValidateCommand_Run_WrittenGoodDocument_IsValid**: The
output channels, the detection from the content and the positive case of the fixture. These scenarios are tested by the
tests of the same names.
