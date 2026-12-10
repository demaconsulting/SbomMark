package SbomMarkCore_FolderEngine {
    private import SoftwareItemMetadata::*;

    part def FolderEngine {
        doc /* Builds the neutral model of a folder of files, such as a publish folder: hashes and classifies every file, takes the components from the deps files of the folder, attributes each file to the component that contributes it, and gives the document the identity of a folder. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Generation/FolderEngine.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Generation/FolderEngineTests.cs", "test/DemaConsulting.SbomMark.Tests/Generation/FolderFixture.cs");
            designFiles = ("docs/design/sbom-mark-core/generation/folder-engine.md");
            verificationFiles = ("docs/verification/sbom-mark-core/generation/folder-engine.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/generation/folder-engine.yaml");
        }
    }
}