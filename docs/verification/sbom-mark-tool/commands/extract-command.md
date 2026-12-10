### ExtractCommand

#### Verification Approach

`ExtractCommand` is verified with unit tests in `ExtractCommandTests.cs`. Each test builds the fixture package, embeds
its SBOMs with the `generate` command (the helper `PackageTools`), runs the command on a `Context` whose output goes to
a log file and reads the files that it wrote. Nothing is mocked.

#### Test Environment

N/A - standard test environment. The fixtures are created in a unique temporary folder and deleted after each test.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- Both SBOMs are written under the names of the package, each holds the SHA-512 of the package, and each file is
  reported.
- `--format` limits the files, and a signed package gives the hash of its signed bytes.
- A package without an SBOM exits with 1 and writes nothing; a missing input, a missing `--output` and an invalid
  `--format` are argument errors.

#### Test Scenarios

**ExtractCommand_Run_EmbeddedPackage_WritesSidecarsWithPackageHash**: This scenario is tested by
`ExtractCommand_Run_EmbeddedPackage_WritesSidecarsWithPackageHash`.

**ExtractCommand_Run_FormatOnSignedPackage_WritesOnlyThatFormat**: After a signature entry is added, `--format spdx`
writes one file with the hash of the signed package. This scenario is tested by
`ExtractCommand_Run_FormatOnSignedPackage_WritesOnlyThatFormat`.

**ExtractCommand_Run_InvalidInput_ExitsOneOrThrows**: SBM6001 gives exit code 1 and no folder; the three option mistakes
throw `ArgumentException`. This scenario is tested by `ExtractCommand_Run_InvalidInput_ExitsOneOrThrows`.
