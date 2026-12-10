package SbomMarkCore_NupkgEmbedder {
    private import SoftwareItemMetadata::*;

    part def NupkgEmbedder {
        doc /* Embeds the SBOMs and the third-party notices into a NuGet package atomically: an exclusive lock, a same-directory temporary file, an atomic replace, cleanup on failure or cancellation, and entry times copied from the nuspec entry. It is reached through the public NupkgSbom.Embed. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Packaging/NupkgEmbedder.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Packaging/NupkgEmbedderTests.cs");
            designFiles = ("docs/design/sbom-mark-core/packaging/nupkg-embedder.md");
            verificationFiles = ("docs/verification/sbom-mark-core/packaging/nupkg-embedder.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/packaging/nupkg-embedder.yaml");
        }
    }
}
