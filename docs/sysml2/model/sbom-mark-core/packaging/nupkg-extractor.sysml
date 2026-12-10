package SbomMarkCore_NupkgExtractor {
    private import SoftwareItemMetadata::*;

    part def NupkgExtractor {
        doc /* Writes the embedded SBOMs of a package as standalone files that carry the SHA-512 of the package, as revisions of the embedded SBOMs. The public entry point NupkgSbom.Extract belongs to the unit. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Packaging/NupkgExtractor.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Packaging/NupkgExtractorTests.cs", "test/DemaConsulting.SbomMark.Tests/Packaging/VerifyFixture.cs");
            designFiles = ("docs/design/sbom-mark-core/packaging/nupkg-extractor.md");
            verificationFiles = ("docs/verification/sbom-mark-core/packaging/nupkg-extractor.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/packaging/nupkg-extractor.yaml");
        }
    }
}