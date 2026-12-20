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
- The SPDX file gets a new namespace under the namespace base of the embedded SPDX document, or under the base of
  `--namespace-base`; an invalid base exits with 1 and SBM3011 and writes nothing.
- A package without an SBOM exits with 1 and writes nothing; a missing input, a missing `--output` and an invalid
  `--format` are argument errors.

#### Test Scenarios

**ExtractCommand_Run_EmbeddedPackage_WritesSidecarsWithPackageHash**: This scenario is tested by
`ExtractCommand_Run_EmbeddedPackage_WritesSidecarsWithPackageHash`.

**ExtractCommand_Run_FormatOnSignedPackage_WritesOnlyThatFormat**: After a signature entry is added, `--format spdx`
writes one file with the hash of the signed package. This scenario is tested by
`ExtractCommand_Run_FormatOnSignedPackage_WritesOnlyThatFormat`.

**ExtractCommand_Run_EmbeddedNamespaceBase_KeptInSpdxSidecar**: For a package whose SBOMs were embedded with
`generate --namespace-base https://example.com/unit/sbom`, `--format spdx` writes a file whose namespace starts with
that base followed by `/` and differs from the embedded namespace. This scenario is tested by
`ExtractCommand_Run_EmbeddedNamespaceBase_KeptInSpdxSidecar`.

**ExtractCommand_Run_NamespaceBaseOption_SetsSpdxBase**: For a package whose SBOMs were embedded under
`https://example.com/embedded`, `--namespace-base https://example.com/release` writes both files, and the SPDX
namespace starts with `https://example.com/release/`. This scenario is tested by
`ExtractCommand_Run_NamespaceBaseOption_SetsSpdxBase`.

**ExtractCommand_Run_InvalidNamespaceBase_ExitsOneWithSbm3011**: `--namespace-base ftp://example.com/sbom` gives exit
code 1, the log holds SBM3011, and no folder is written. This scenario is tested by
`ExtractCommand_Run_InvalidNamespaceBase_ExitsOneWithSbm3011`.

**ExtractCommand_Run_InvalidInput_ExitsOneOrThrows**: SBM6001 gives exit code 1 and no folder; the three option mistakes
throw `ArgumentException`. This scenario is tested by `ExtractCommand_Run_InvalidInput_ExitsOneOrThrows`.
