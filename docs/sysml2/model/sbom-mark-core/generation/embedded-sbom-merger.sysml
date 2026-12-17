package SbomMarkCore_EmbeddedSbomMerger {
    private import SoftwareItemMetadata::*;
    private import SbomMarkCore_ContentHashes::*;
    private import SbomMarkCore_PackageUrl::*;
    private import SbomMarkCore_SbomDiagnostic::*;
    private import SbomMarkCore_SbomModel::*;

    part def EmbeddedSbomMerger {
        doc /* Merges the components and relationships of an SBOM that a dependency carries into the model of the run, beneath the dependency (decision D32): runtime components only, declared licenses and never concluded ones, the evidence of the build wins and a difference is reported, components are unified by canonical package URL, and each contributed component records the detector and the source SBOM. The same merge, with its settings, serves the SBOMs that the caller names (decision D43). It also decides, on the final graph, the completeness statements that were recorded for an embedded SBOM (decision D63) or for a bundled first-party project of the build (decision D67). For an embedded SBOM it classifies each component by delivery evidence (decision D69): build-only components (an upstream scope, or a nuspec dependency without run-time assets) are left out and counted apart from the components that no edge reaches, and a component that only the SBOM lists is kept and labeled upstream-asserted; a component without a supplier gets one from its authors, marked inferred. The root of the SBOM of a package that the same release publishes also carries its concluded license and provenance onto the dependency (decision D68). */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Generation/EmbeddedSbomMerger.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Generation/EmbeddedSbomMergerTests.cs", "test/DemaConsulting.SbomMark.Tests/Generation/ProjectLicenseTests.cs", "test/DemaConsulting.SbomMark.Tests/Generation/UpstreamDeliveryTests.cs");
            designFiles = ("docs/design/sbom-mark-core/generation/embedded-sbom-merger.md");
            verificationFiles = ("docs/verification/sbom-mark-core/generation/embedded-sbom-merger.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/generation/embedded-sbom-merger.yaml");
        }
    }

    // Adds components to the model, identified by their canonical package URL, with their hashes
    dependency EmbeddedSbomMerger to SbomModel;
    dependency EmbeddedSbomMerger to PackageUrl;
    dependency EmbeddedSbomMerger to ContentHashes;

    // Reports skipped data (SBM3025) and differing values (SBM3027)
    dependency EmbeddedSbomMerger to SbomDiagnostic;
}