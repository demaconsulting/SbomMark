package SbomMarkCore_ContentHashes {
    private import SoftwareItemMetadata::*;
    private import OtsDependencies::*;

    part def ContentHashes {
        doc /* The validated content hashes of an element, keyed by algorithm, and the one-pass SHA-1, SHA-256 and SHA-512 computation for payload files. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Model/ContentHashes.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Model/ContentHashesTests.cs");
            designFiles = ("docs/design/sbom-mark-core/model/content-hashes.md");
            verificationFiles = ("docs/verification/sbom-mark-core/model/content-hashes.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/model/content-hashes.yaml");
        }
    }

    // Argument guards on netstandard2.0
    dependency ContentHashes to Polyfill;
}
