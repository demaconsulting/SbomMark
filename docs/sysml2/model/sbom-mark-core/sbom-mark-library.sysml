package SbomMarkCore_SbomMarkLibrary {
    private import SoftwareItemMetadata::*;

    part def SbomMarkLibrary {
        doc /* The public source of the informational version of the core library: the MSBuild task and the tool report it, and the generation engines record it as the tool version of the creation information. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/SbomMarkLibrary.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/SbomMarkLibraryTests.cs");
            designFiles = ("docs/design/sbom-mark-core/sbom-mark-library.md");
            verificationFiles = ("docs/verification/sbom-mark-core/sbom-mark-library.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/sbom-mark-library.yaml");
        }
    }
}
