### VerifyCommand

#### Verification Approach

`VerifyCommand` is verified with unit tests in `VerifyCommandTests.cs`. Each test builds the fixture package, embeds its
SBOMs with the `generate` command (the helper `PackageTools`), tampers with the package and runs the command on a
`Context` whose output goes to a log file. Nothing is mocked.

#### Test Environment

N/A - standard test environment. The fixtures are created in a unique temporary folder and deleted after each test.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- An untouched package prints that it matches and exits with 0.
- A changed, an extra and a removed file are printed with SBM6002, SBM6003 and SBM6004 and the file, and the exit code
  is 1.
- `--sbom` compares the payload with that file and needs no embedded SBOM.
- A package without an SBOM, a missing package and a missing SBOM file exit with 1 and their codes; a call without a
  package is an argument error.

#### Test Scenarios

**VerifyCommand_Run_UntouchedPackage_ExitsZero**: This scenario is tested by
`VerifyCommand_Run_UntouchedPackage_ExitsZero`.

**VerifyCommand_Run_ModifiedPayload_PrintsEachFindingAndExitsOne**: A file is replaced, one is added and one removed;
each finding is printed with its file. This scenario is tested by
`VerifyCommand_Run_ModifiedPayload_PrintsEachFindingAndExitsOne`.

**VerifyCommand_Run_SbomOption_ComparesWithFile**: A sidecar of a package without embedded SBOMs matches the package
until a file is added. This scenario is tested by `VerifyCommand_Run_SbomOption_ComparesWithFile`.

**VerifyCommand_Run_InvalidInput_ExitsOneWithCode**: SBM6001, SBM3007 and SBM1001 give exit code 1, and a missing input
is an `ArgumentException`. This scenario is tested by `VerifyCommand_Run_InvalidInput_ExitsOneWithCode`.
