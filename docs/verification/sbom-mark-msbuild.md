# SbomMarkMsbuild

## Verification Approach

System-level verification of the MSBuild extension uses the packed `DemaConsulting.SbomMark.MSBuild`
package as a consumer gets it. The package tests in `PackageIntegrationTests.cs` copy a fixture under
`Fixtures/` to a temporary folder, reference the package under test from a local package source with a
private package cache, run `dotnet pack` as a separate process, and check the exit code and the build
output. The `Direct` fixture is a library that references the package; in the `Transitive` fixture,
`SampleApp` gets the package only through a project reference to `SampleLib`, so NuGet imports only the
`buildTransitive/` props and targets.
FileAssert checks the layout of the package in the CI build.

The package tests need the packed package: `build.ps1` and the CI build pack it first and name its folder
in `SBOMMARK_TEST_PACKAGES_DIR`. When no package is found the tests are skipped, and a skipped test is
not evidence for a requirement.

## Test Environment

The package tests run on .NET 10 on Windows, Linux, and macOS, and need the .NET SDK on the path. The
sample project restores the package under test from the local folder. The FileAssert package check runs
in the CI build job after `dotnet pack`.

## Acceptance Criteria

- The package has `developmentDependency` set, no `lib/` folder, the props and targets in `build/` and
  `buildTransitive/`, and the task and core library assemblies in `tools/netstandard2.0/`.
- Packing a project that references the package succeeds and runs the SbomMark task.
- Packing with `SbomMarkEnabled` set to `false` succeeds without running the task.
- Packing a project that gets the package only through a project reference imports the `buildTransitive/`
  targets and runs the task.

## Test Scenarios

**SbomMarkMsbuild_Package_Layout**: FileAssert opens the packed package and checks its entries and its
manifest against the first acceptance criterion. This scenario is tested by the FileAssert test
`SbomMarkMsbuild_Package_Layout` in `.fileassert.yaml`.

**SbomMarkMsbuild_NuGetPackage_PackProject_RunsSbomMarkTask**: The sample project is packed; the pack
exits with code 0, the output holds the task's not-implemented message for `SampleLib`, and one
`SampleLib` package is written. This scenario is tested by
`SbomMarkMsbuild_NuGetPackage_PackProject_RunsSbomMarkTask`.

**SbomMarkMsbuild_NuGetPackage_SbomMarkDisabled_SkipsSbomMarkTask**: The sample project is packed with
`-p:SbomMarkEnabled=false`; the pack exits with code 0 and the output does not hold the task's message.
This scenario is tested by `SbomMarkMsbuild_NuGetPackage_SbomMarkDisabled_SkipsSbomMarkTask`.

**SbomMarkMsbuild_NuGetPackage_TransitiveConsumer_RunsSbomMarkTask**: `SampleApp` of the `Transitive` fixture
is packed; the pack exits with code 0, the NuGet-generated targets of `SampleApp` import the package's
`buildTransitive/` targets, and the output holds the task's not-implemented message for `SampleApp`. This
scenario is tested by `SbomMarkMsbuild_NuGetPackage_TransitiveConsumer_RunsSbomMarkTask`.
