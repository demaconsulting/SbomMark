package SbomMarkCore_FormatDetector {
    private import SoftwareItemMetadata::*;
    private import OtsDependencies::*;
    private import SbomMarkCore_FormatRegistry::*;
    private import SbomMarkCore_SbomDiagnostic::*;
    private import SbomMarkCore_SbomModel::*;

    part def FormatDetector {
        doc /* Detects the format family and version of a document from its JSON content and rejects unsupported input. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Formats/FormatDetector.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Formats/FormatDetectorTests.cs");
            designFiles = ("docs/design/sbom-mark-core/formats/format-detector.md");
            verificationFiles = ("docs/verification/sbom-mark-core/formats/format-detector.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/formats/format-detector.yaml");
        }
    }

    // Returns the format identifier and raises coded errors
    dependency FormatDetector to SbomModel;
    dependency FormatDetector to SbomDiagnostic;

    // Accepts a version only when the registry has a reader for it
    dependency FormatDetector to FormatRegistry;

    // Records and argument guards on netstandard2.0
    dependency FormatDetector to Polyfill;
}
