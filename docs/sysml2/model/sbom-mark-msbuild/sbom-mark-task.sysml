package SbomMarkMsbuild_SbomMarkTask {
    private import SoftwareItemMetadata::*;
    private import SbomMarkCore_SbomMarkLibrary::*;

    part def SbomMarkTask {
        doc /* MSBuild task that generates the SBOMs of a project during dotnet pack; a placeholder in the scaffold. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark.MSBuild/SbomMarkTask.cs");
            testFiles = ("test/DemaConsulting.SbomMark.MSBuild.Tests/SbomMarkTaskTests.cs");
            designFiles = ("docs/design/sbom-mark-msbuild/sbom-mark-task.md");
            verificationFiles = ("docs/verification/sbom-mark-msbuild/sbom-mark-task.md");
            requirementFiles = ("docs/reqstream/sbom-mark-msbuild/sbom-mark-task.yaml");
        }
    }

    dependency SbomMarkTask to SbomMarkLibrary;
}
