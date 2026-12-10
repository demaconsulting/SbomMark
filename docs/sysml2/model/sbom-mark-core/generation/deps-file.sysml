package SbomMarkCore_DepsFile {
    private import SoftwareItemMetadata::*;
    private import SbomMarkCore_ContentHashes::*;

    part def DepsFile {
        doc /* Reads a *.deps.json file: the libraries of the selected runtime target with their types, package hashes and dependencies, and the folder-relative paths of the files that each contributes. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Generation/DepsFile.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Generation/DepsFileTests.cs");
            designFiles = ("docs/design/sbom-mark-core/generation/deps-file.md");
            verificationFiles = ("docs/verification/sbom-mark-core/generation/deps-file.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/generation/deps-file.yaml");
        }
    }

    // Converts the SHA-512 of a package to hexadecimal text
    dependency DepsFile to ContentHashes;
}
