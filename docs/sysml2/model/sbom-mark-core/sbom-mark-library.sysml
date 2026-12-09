package SbomMarkCore_SbomMarkLibrary {
    private import SoftwareItemMetadata::*;

    part def SbomMarkLibrary {
        doc /* Placeholder public type of the scaffold; reports the version of the core library. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/SbomMark.Core/SbomMarkLibrary.cs");
            testFiles = ("test/SbomMark.Core.Tests/SbomMarkLibraryTests.cs");
            designFiles = ("docs/design/sbom-mark-core/sbom-mark-library.md");
            verificationFiles = ("docs/verification/sbom-mark-core/sbom-mark-library.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/sbom-mark-library.yaml");
        }
    }
}
