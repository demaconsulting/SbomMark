package SbomMarkCore_NupkgSbom {
    private import SoftwareItemMetadata::*;
    private import OtsDependencies::*;
    private import SbomMarkCore_NupkgEmbedder::*;
    private import SbomMarkCore_NupkgVerifier::*;
    private import SbomMarkCore_NupkgExtractor::*;
    private import SbomMarkCore_SbomDocument::*;
    private import SbomMarkCore_SbomDiagnostic::*;

    part def NupkgSbom {
        doc /* The public static facade of the Packaging subsystem: embeds the SBOMs of a package into the package, reads the embedded SBOM, verifies the payload against the SBOMs and extracts them as sidecar files. It checks its arguments and hands each call to the Packaging unit that does the work; SbomEmbedOptions and SbomExtractOptions carry the embedding and the extraction options. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Api/NupkgSbom.cs", "src/DemaConsulting.SbomMark/Api/SbomEmbedOptions.cs", "src/DemaConsulting.SbomMark/Api/SbomExtractOptions.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Api/NupkgSbomTests.cs");
            designFiles = ("docs/design/sbom-mark-core/api/nupkg-sbom.md");
            verificationFiles = ("docs/verification/sbom-mark-core/api/nupkg-sbom.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/api/nupkg-sbom.yaml");
        }
    }

    // Hands each operation to the Packaging unit that does the work
    dependency NupkgSbom to NupkgEmbedder;
    dependency NupkgSbom to NupkgVerifier;
    dependency NupkgSbom to NupkgExtractor;

    // Embeds and checks documents, and reports coded diagnostics
    dependency NupkgSbom to SbomDocument;
    dependency NupkgSbom to SbomDiagnostic;
}
