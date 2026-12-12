package SbomMarkCore_SpdxReader {
    private import SoftwareItemMetadata::*;
    private import OtsDependencies::*;
    private import SbomMarkCore_ContentHashes::*;
    private import SbomMarkCore_FormatDetector::*;
    private import SbomMarkCore_LicenseExpression::*;
    private import SbomMarkCore_ModelOrdering::*;
    private import SbomMarkCore_SbomDiagnostic::*;
    private import SbomMarkCore_SbomModel::*;
    private import SbomMarkCore_SpdxJsonModel::*;
    private import SbomMarkCore_SpdxWriter::*;
    private import SbomMarkCore_FormatShared::*;

    part def SpdxReader {
        doc /* Reads SPDX 2.2 and 2.3 JSON into the neutral model, mapping the relationship types onto scopes and completeness. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Formats/SpdxReader.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Formats/SpdxReaderTests.cs", "test/DemaConsulting.SbomMark.Tests/Formats/SpdxLinkTypeTests.cs");
            designFiles = ("docs/design/sbom-mark-core/formats/spdx-reader.md");
            verificationFiles = ("docs/verification/sbom-mark-core/formats/spdx-reader.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/formats/spdx-reader.yaml");
        }
    }

    // Reads the detected document into the model, its licenses and hashes
    dependency SpdxReader to FormatDetector;
    dependency SpdxReader to SbomModel;
    dependency SpdxReader to LicenseExpression;
    dependency SpdxReader to ContentHashes;
    dependency SpdxReader to ModelOrdering;

    // Parses the lifecycle and kind texts that the SPDX writer emits
    dependency SpdxReader to SpdxWriter;

    // Reports dangling and duplicate references and invalid licenses
    dependency SpdxReader to SbomDiagnostic;

    // Deserializes SbomMark's own SPDX JSON types
    dependency SpdxReader to SpdxJsonModel;

    // Argument guards on netstandard2.0
    dependency SpdxReader to Polyfill;

    // Uses the shared property names, conversions and helpers of the formats
    dependency SpdxReader to FormatShared;
}
