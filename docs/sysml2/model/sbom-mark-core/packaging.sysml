package SbomMarkCore_PackagingSubsystem {
    public import SbomMarkCore_NupkgEmbedder::*;
    public import SbomMarkCore_NupkgVerifier::*;
    public import SbomMarkCore_NupkgExtractor::*;
    private import SoftwareItemMetadata::*;

    part def PackagingSubsystem {
        doc /* The NuGet package handling: failure-atomic embedding of the SBOMs, verification of the payload against the embedded SBOM, and extraction of sidecar SBOMs. Units: NupkgEmbedder, NupkgVerifier, NupkgExtractor; the public facade NupkgSbom belongs to the Api subsystem. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Packaging/PackagingSubsystemTests.cs", "test/DemaConsulting.SbomMark.Tests/Packaging/PackagingVerifyExtractSubsystemTests.cs", "test/DemaConsulting.SbomMark.Tests/Packaging/EmbedFixture.cs", "test/DemaConsulting.SbomMark.Tests/Packaging/HostileArchive.cs", "test/DemaConsulting.SbomMark.Tests/Packaging/VerifyFixture.cs");
            designFiles = ("docs/design/sbom-mark-core/packaging.md");
            verificationFiles = ("docs/verification/sbom-mark-core/packaging.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/packaging.yaml");
        }

        part nupkgEmbedder : NupkgEmbedder;
        part nupkgVerifier : NupkgVerifier;
        part nupkgExtractor : NupkgExtractor;
    }
}
