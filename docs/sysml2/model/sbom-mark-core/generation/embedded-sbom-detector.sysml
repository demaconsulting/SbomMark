package SbomMarkCore_EmbeddedSbomDetector {
    private import SoftwareItemMetadata::*;
    private import SbomMarkCore_ConfinedFiles::*;
    private import SbomMarkCore_ContentHashes::*;
    private import SbomMarkCore_DependencyClassifier::*;
    private import SbomMarkCore_EmbeddedSbomMerger::*;
    private import SbomMarkCore_FormatDetector::*;
    private import SbomMarkCore_FormatRegistry::*;
    private import SbomMarkCore_PackageUrl::*;
    private import SbomMarkCore_SbomDiagnostic::*;

    part def EmbeddedSbomDetector {
        doc /* The standard detector embedded-sbom: for each dependency package that flows to a consumer and comes from a trusted package folder, it reads the SBOM in the _manifest/ folder (SbomMark's CycloneDX 1.6 and SPDX 2.3, the SPDX 2.2 of Microsoft.Sbom.Targets), checks that it describes the package (the root, the package hash and the file hashes), and hands the usable one to the merger together with the evidence of the nuspec of the package, and reports what was left out (SBM3031, build-only apart from unreached) and what was kept as upstream-asserted (SBM3050). */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Generation/EmbeddedSbomDetector.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Generation/EmbeddedSbomDetectorTests.cs", "test/DemaConsulting.SbomMark.Tests/Generation/EmbeddedSbomScenarios.cs");
            designFiles = ("docs/design/sbom-mark-core/generation/embedded-sbom-detector.md");
            verificationFiles = ("docs/verification/sbom-mark-core/generation/embedded-sbom-detector.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/generation/embedded-sbom-detector.yaml");
        }
    }

    // Reads the documents through the confined reads of the trusted package folders
    dependency EmbeddedSbomDetector to ConfinedFiles;

    // Detects the format of a document and reads it into the neutral model
    dependency EmbeddedSbomDetector to FormatDetector;
    dependency EmbeddedSbomDetector to FormatRegistry;

    // Reads the package nodes, compares package URLs and file hashes
    dependency EmbeddedSbomDetector to DependencyClassifier;
    dependency EmbeddedSbomDetector to PackageUrl;
    dependency EmbeddedSbomDetector to ContentHashes;

    // Merges each usable SBOM beneath its dependency
    dependency EmbeddedSbomDetector to EmbeddedSbomMerger;

    // Reports coded diagnostics
    dependency EmbeddedSbomDetector to SbomDiagnostic;
}