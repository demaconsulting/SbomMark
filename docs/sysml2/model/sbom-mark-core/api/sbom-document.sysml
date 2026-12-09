package SbomMarkCore_SbomDocument {
    private import SoftwareItemMetadata::*;
    private import OtsDependencies::*;
    private import SbomMarkCore_ComponentInfo::*;
    private import SbomMarkCore_CycloneDxReader::*;
    private import SbomMarkCore_CycloneDxWriter::*;
    private import SbomMarkCore_FormatDetector::*;
    private import SbomMarkCore_JsonOutput::*;
    private import SbomMarkCore_ModelOrdering::*;
    private import SbomMarkCore_SbomDiagnostic::*;
    private import SbomMarkCore_SbomIdentity::*;
    private import SbomMarkCore_SbomModel::*;
    private import SbomMarkCore_SpdxReader::*;
    private import SbomMarkCore_SpdxWriter::*;

    part def SbomDocument {
        doc /* The public SBOM document: loads CycloneDX or SPDX detected from the content, exposes the read-only view, and saves either format with coded diagnostics. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Api/SbomDocument.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Api/SbomDocumentTests.cs");
            designFiles = ("docs/design/sbom-mark-core/api/sbom-document.md");
            verificationFiles = ("docs/verification/sbom-mark-core/api/sbom-document.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/api/sbom-document.yaml");
        }
    }

    // Load: detects the format and reads the document into the model
    dependency SbomDocument to FormatDetector;
    dependency SbomDocument to CycloneDxReader;
    dependency SbomDocument to SpdxReader;

    // Save: canonical order, identity, native writers and byte normalization
    dependency SbomDocument to ModelOrdering;
    dependency SbomDocument to SbomIdentity;
    dependency SbomDocument to CycloneDxWriter;
    dependency SbomDocument to SpdxWriter;
    dependency SbomDocument to JsonOutput;

    // Wraps the model, exposes the component views and returns coded diagnostics
    dependency SbomDocument to SbomModel;
    dependency SbomDocument to ComponentInfo;
    dependency SbomDocument to SbomDiagnostic;

    // Argument guards on netstandard2.0
    dependency SbomDocument to Polyfill;
}
