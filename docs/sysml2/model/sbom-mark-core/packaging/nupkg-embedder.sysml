package SbomMarkCore_NupkgEmbedder {
    private import SoftwareItemMetadata::*;

    part def NupkgEmbedder {
        doc /* Embeds the SBOMs and the third-party notices into a NuGet package atomically: an exclusive lock, a same-directory temporary file, an atomic replace, cleanup on failure or cancellation, and entry times copied from the nuspec entry. The public entry point NupkgSbom.Embed and its options SbomEmbedOptions belong to the unit. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Packaging/NupkgEmbedder.cs", "src/DemaConsulting.SbomMark/Api/NupkgSbom.cs", "src/DemaConsulting.SbomMark/Api/SbomEmbedOptions.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Packaging/NupkgEmbedderTests.cs", "test/DemaConsulting.SbomMark.Tests/Packaging/EmbedFixture.cs");
            designFiles = ("docs/design/sbom-mark-core/packaging/nupkg-embedder.md");
            verificationFiles = ("docs/verification/sbom-mark-core/packaging/nupkg-embedder.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/packaging/nupkg-embedder.yaml");
        }
    }
}
