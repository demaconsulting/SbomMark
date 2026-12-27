package SbomMarkCore_AssetsFile {
    private import SoftwareItemMetadata::*;

    part def AssetsFile {
        doc /* Reads a project.assets.json file (versions 3 and 4) into the libraries, targets and direct dependencies of the restore graph, including the implicit packages that the SDK adds, with the NuGet version helper. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Generation/AssetsFile.cs", "src/DemaConsulting.SbomMark/Generation/NuGetVersion.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Generation/AssetsFileTests.cs");
            designFiles = ("docs/design/sbom-mark-core/generation/assets-file.md");
            verificationFiles = ("docs/verification/sbom-mark-core/generation/assets-file.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/generation/assets-file.yaml");
        }
    }
}
