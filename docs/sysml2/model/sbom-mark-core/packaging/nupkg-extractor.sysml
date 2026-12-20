package SbomMarkCore_NupkgExtractor {
    private import SoftwareItemMetadata::*;
    private import SbomMarkCore_GenerationEngine::*;

    part def NupkgExtractor {
        doc /* Writes the embedded SBOMs of a package as standalone files that carry the SHA-512 of the package, as revisions of the embedded SBOMs; the SPDX revision keeps the namespace base of the embedded document. It is reached through the public NupkgSbom.Extract. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Packaging/NupkgExtractor.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Packaging/NupkgExtractorTests.cs");
            designFiles = ("docs/design/sbom-mark-core/packaging/nupkg-extractor.md");
            verificationFiles = ("docs/verification/sbom-mark-core/packaging/nupkg-extractor.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/packaging/nupkg-extractor.yaml");
        }
    }

    // Cleans and checks the caller's namespace base, and checks the one that it recovers, with the rule of generate
    dependency NupkgExtractor to GenerationEngine;
}
