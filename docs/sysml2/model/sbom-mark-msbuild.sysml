package SbomMarkMsbuild {
    public import SbomMarkMsbuild_SbomMarkTask::*;
    private import SoftwareItemMetadata::*;

    doc
    /*
     * SbomMarkMsbuild is the MSBuild extension (package DemaConsulting.SbomMark.MSBuild): a single-unit system whose
     * SbomMarkTask runs after dotnet pack and runs the bundled sbommark tool out of process, which calls
     * SbomMarkCore through its public API.
     */

    part def SbomMarkMsbuildSystem {
        doc /* The SbomMarkMsbuild system as a whole. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.SbomMark.MSBuild.PackageTests/PackageIntegrationTests.cs");
            designFiles = ("docs/design/sbom-mark-msbuild.md");
            verificationFiles = ("docs/verification/sbom-mark-msbuild.md");
            requirementFiles = ("docs/reqstream/sbom-mark-msbuild.yaml");
        }

        part sbomMarkTask : SbomMarkTask;
    }
}
