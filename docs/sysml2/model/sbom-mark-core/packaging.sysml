package SbomMarkCore_PackagingSubsystem {
    public import SbomMarkCore_NupkgEmbedder::*;
    private import SoftwareItemMetadata::*;

    part def PackagingSubsystem {
        doc /* The NuGet package handling: failure-atomic embedding of the SBOMs, verification of the payload against the embedded SBOM, and extraction of sidecar SBOMs. Unit: NupkgEmbedder. Planned units, documented in the subsystem design until implemented: NupkgVerifier, NupkgExtractor. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Packaging/PackagingSubsystemTests.cs");
            designFiles = ("docs/design/sbom-mark-core/packaging.md");
            verificationFiles = ("docs/verification/sbom-mark-core/packaging.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/packaging.yaml");
        }

        part nupkgEmbedder : NupkgEmbedder;
    }
}
