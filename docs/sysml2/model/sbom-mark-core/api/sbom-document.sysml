package SbomMarkCore_SbomDocument {
    private import SoftwareItemMetadata::*;
    private import OtsDependencies::*;
    private import SbomMarkCore_ComponentInfo::*;
    private import SbomMarkCore_FormatDetector::*;
    private import SbomMarkCore_FormatRegistry::*;
    private import SbomMarkCore_JsonOutput::*;
    private import SbomMarkCore_ModelOrdering::*;
    private import SbomMarkCore_SbomDiagnostic::*;
    private import SbomMarkCore_SbomIdentity::*;
    private import SbomMarkCore_SbomModel::*;
    private import SbomMarkCore_DecorationEngine::*;
    private import SbomMarkCore_RuleEngine::*;
    private import SbomMarkCore_WaiverEngine::*;
    private import SbomMarkCore_LicensePolicy::*;

    part def SbomDocument {
        doc /* The public SBOM document: loads CycloneDX or SPDX detected from the content, exposes the read-only view, saves either format with coded diagnostics, applies a decoration, and checks the document against conformance profiles (CheckDetailed also returns the findings that the waivers of the caller accept and lists the waivers that the document records without applying them, SbomCheckResult, SbomWaivedFinding and SbomRecordedWaiver; skipping the components that do not ship unless the caller includes them, and reporting the findings that only an upstream SBOM causes by the upstream conformance setting) and a license policy. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Api/SbomDocument.cs", "src/DemaConsulting.SbomMark/Api/SbomCheckOptions.cs", "src/DemaConsulting.SbomMark/Api/SbomCheckResult.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Api/SbomDocumentTests.cs");
            designFiles = ("docs/design/sbom-mark-core/api/sbom-document.md");
            verificationFiles = ("docs/verification/sbom-mark-core/api/sbom-document.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/api/sbom-document.yaml");
        }
    }

    // Load: detects the format and reads the document into the model with the registry's reader adapter
    dependency SbomDocument to FormatDetector;
    dependency SbomDocument to FormatRegistry;

    // Save: canonical order, identity, the registry's writer adapter and byte normalization
    dependency SbomDocument to ModelOrdering;
    dependency SbomDocument to SbomIdentity;
    dependency SbomDocument to JsonOutput;

    // Wraps the model, exposes the component views and returns coded diagnostics
    dependency SbomDocument to SbomModel;
    dependency SbomDocument to ComponentInfo;
    dependency SbomDocument to SbomDiagnostic;

    // Apply: the decoration engine changes the model
    dependency SbomDocument to DecorationEngine;

    // Check: evaluates the profiles and the license policy
    dependency SbomDocument to RuleEngine;
    dependency SbomDocument to LicensePolicy;

    // Check: validates the waivers of the caller and resolves them against the model (a record of the document is never applied)
    dependency SbomDocument to WaiverEngine;
}
