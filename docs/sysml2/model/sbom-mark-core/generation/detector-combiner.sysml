package SbomMarkCore_DetectorCombiner {
    private import SoftwareItemMetadata::*;
    private import SbomMarkCore_PackageUrl::*;
    private import SbomMarkCore_SbomDiagnostic::*;
    private import SbomMarkCore_SbomModel::*;

    part def DetectorCombiner {
        doc /* Combines the detections of plugin detectors into the model by the rules of decision D31: identity by canonical package URL, the data of the model wins and gaps are filled, a differing value is reported, the edges are the union, and each component records the detectors that produced it. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Generation/DetectorCombiner.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Generation/DetectorCombinerTests.cs");
            designFiles = ("docs/design/sbom-mark-core/generation/detector-combiner.md");
            verificationFiles = ("docs/verification/sbom-mark-core/generation/detector-combiner.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/generation/detector-combiner.yaml");
        }
    }

    // Adds components to the model, identified by their canonical package URL
    dependency DetectorCombiner to SbomModel;
    dependency DetectorCombiner to PackageUrl;

    // Reports skipped data (SBM3025) and differing values (SBM3027)
    dependency DetectorCombiner to SbomDiagnostic;
}
