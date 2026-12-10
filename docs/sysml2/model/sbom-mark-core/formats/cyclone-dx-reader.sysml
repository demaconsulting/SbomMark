package SbomMarkCore_CycloneDxReader {
    private import SoftwareItemMetadata::*;
    private import OtsDependencies::*;
    private import SbomMarkCore_ContentHashes::*;
    private import SbomMarkCore_CycloneDxJsonModel::*;
    private import SbomMarkCore_FormatDetector::*;
    private import SbomMarkCore_LicenseExpression::*;
    private import SbomMarkCore_SbomDiagnostic::*;
    private import SbomMarkCore_SbomModel::*;
    private import SbomMarkCore_FormatShared::*;

    part def CycloneDxReader {
        doc /* Reads CycloneDX 1.4 to 1.6 JSON into the neutral model and counts the data the model cannot represent. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Formats/CycloneDxReader.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Formats/CycloneDxReaderTests.cs");
            designFiles = ("docs/design/sbom-mark-core/formats/cyclone-dx-reader.md");
            verificationFiles = ("docs/verification/sbom-mark-core/formats/cyclone-dx-reader.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/formats/cyclone-dx-reader.yaml");
        }
    }

    // Reads the detected document into the model, its licenses and hashes
    dependency CycloneDxReader to FormatDetector;
    dependency CycloneDxReader to SbomModel;
    dependency CycloneDxReader to LicenseExpression;
    dependency CycloneDxReader to ContentHashes;

    // Reports dangling and duplicate references and invalid licenses
    dependency CycloneDxReader to SbomDiagnostic;

    // Deserializes SbomMark's own CycloneDX JSON types
    dependency CycloneDxReader to CycloneDxJsonModel;

    // Argument guards on netstandard2.0
    dependency CycloneDxReader to Polyfill;

    // Uses the shared property names, conversions and helpers of the formats
    dependency CycloneDxReader to FormatShared;
}
