package SbomMarkCore_FormatRegistry {
    private import SoftwareItemMetadata::*;
    private import OtsDependencies::*;
    private import SbomMarkCore_CycloneDxReader::*;
    private import SbomMarkCore_CycloneDxWriter::*;
    private import SbomMarkCore_FormatDetector::*;
    private import SbomMarkCore_SbomDiagnostic::*;
    private import SbomMarkCore_SbomIdentity::*;
    private import SbomMarkCore_SbomModel::*;
    private import SbomMarkCore_SpdxReader::*;
    private import SbomMarkCore_SpdxWriter::*;

    part def FormatRegistry {
        doc /* The registry of the format adapters (CycloneDX JSON and SPDX JSON): which reader reads a detected format and which writer writes a public format value; the extension point for new serializations (decision D29). */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Formats/FormatRegistry.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Formats/FormatRegistryTests.cs");
            designFiles = ("docs/design/sbom-mark-core/formats/format-registry.md");
            verificationFiles = ("docs/verification/sbom-mark-core/formats/format-registry.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/formats/format-registry.yaml");
        }
    }

    // The adapters delegate to the reader and writer units
    dependency FormatRegistry to CycloneDxReader;
    dependency FormatRegistry to CycloneDxWriter;
    dependency FormatRegistry to SpdxReader;
    dependency FormatRegistry to SpdxWriter;

    // Reads detected documents into the model and writes the model with its identity and diagnostics
    dependency FormatRegistry to FormatDetector;
    dependency FormatRegistry to SbomModel;
    dependency FormatRegistry to SbomIdentity;
    dependency FormatRegistry to SbomDiagnostic;

    // Argument guards on netstandard2.0
    dependency FormatRegistry to Polyfill;
}
