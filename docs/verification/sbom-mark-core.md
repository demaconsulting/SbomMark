# SbomMarkCore

## Verification Approach

System-level verification of the core library checks the delivered package. FileAssert opens the packed
`DemaConsulting.SbomMark` package in the CI build and checks that it holds the library for every target
framework, the package readme, and the embedded SBOM. The behavior of the library is verified by the unit
tests of its units, which run on every target framework of the test project.

## Test Environment

The FileAssert package check runs in the CI build job on Windows, Linux, and macOS, after `dotnet pack`.
The unit tests run on .NET Framework 4.8.1 (Windows only, which exercises the `netstandard2.0` build),
.NET 8, .NET 9, .NET 10, and .NET 11.

## Acceptance Criteria

- The package holds `DemaConsulting.SbomMark.dll` under `lib/` for `netstandard2.0`, `net8.0`, `net9.0`, `net10.0`,
  and `net11.0`.
- The package holds its readme and an SPDX SBOM under `_manifest/`.
- All unit tests pass on every target framework.

## Test Scenarios

**SbomMarkCore_Package_Layout**: FileAssert opens the packed `DemaConsulting.SbomMark` package and checks
its entries against the acceptance criteria above. This scenario is tested by the FileAssert test
`SbomMarkCore_Package_Layout` in `.fileassert.yaml`.
