package SbomMarkCore_DepsFile {
    private import SoftwareItemMetadata::*;

    part def DepsFile {
        doc /* Reads a *.deps.json file: the libraries of the selected runtime target with their types, package hashes and dependencies, and the folder-relative paths of the files that each contributes. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Generation/DepsFile.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Generation/DepsFileTests.cs", "test/DemaConsulting.SbomMark.Tests/Generation/FolderFixture.cs");
            designFiles = ("docs/design/sbom-mark-core/generation/deps-file.md");
            verificationFiles = ("docs/verification/sbom-mark-core/generation/deps-file.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/generation/deps-file.yaml");
        }
    }
}