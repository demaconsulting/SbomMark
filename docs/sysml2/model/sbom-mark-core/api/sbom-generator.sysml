package SbomMarkCore_SbomGenerator {
    private import SoftwareItemMetadata::*;
    private import OtsDependencies::*;
    private import SbomMarkCore_DecorationEngine::*;
    private import SbomMarkCore_EmbeddedSbomMerger::*;
    private import SbomMarkCore_FolderEngine::*;
    private import SbomMarkCore_GenerationEngine::*;
    private import SbomMarkCore_RuleEngine::*;
    private import SbomMarkCore_SbomDiagnostic::*;
    private import SbomMarkCore_SbomDocument::*;
    private import SbomMarkCore_WaiverEngine::*;

    part def SbomGenerator {
        doc /* The public entry point of generation of a package or of a folder (including an MSI image), which applies the reviewed license conclusions, the decoration and the conformance waivers of the options (SbomWaiver, validated before any input is read, decision D82), takes the licenses of the projects of the same build as data (with the decorations of each project) and evaluates the conformance profiles (the findings that only the SBOM of a dependency package causes follow the upstream conformance setting), with the public detector plugin interface (ISbomDetector, SbomDetectionContext, SbomDetection, SbomDetectedComponent) and the data types of its inputs and result (SbomGenerationOptions, SbomUpstreamConformance, SbomLicenseConclusion, SbomProjectLicense, SbomAssetsBinding, SbomInstallerEvidence, SbomGenerationResult, SbomConformanceSummary and SbomProfileResult, which group the conformance findings by profile, decision D80, with the waived findings of each profile, SbomWaivedFinding and SbomRecordedWaiver) and the options of the report methods (SbomReportOptions, SbomNoticesOptions). */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Api/SbomGenerator.cs", "src/DemaConsulting.SbomMark/Api/SbomGenerationOptions.cs", "src/DemaConsulting.SbomMark/Api/SbomLicenseConclusion.cs", "src/DemaConsulting.SbomMark/Api/SbomWaiver.cs", "src/DemaConsulting.SbomMark/Api/SbomWaivedFinding.cs", "src/DemaConsulting.SbomMark/Api/SbomRecordedWaiver.cs", "src/DemaConsulting.SbomMark/Api/SbomProjectLicense.cs", "src/DemaConsulting.SbomMark/Api/SbomGenerationResult.cs", "src/DemaConsulting.SbomMark/Api/SbomConformanceSummary.cs", "src/DemaConsulting.SbomMark/Api/SbomProfileResult.cs", "src/DemaConsulting.SbomMark/Api/SbomAssetsBinding.cs", "src/DemaConsulting.SbomMark/Api/SbomReportOptions.cs", "src/DemaConsulting.SbomMark/Api/SbomInstallerEvidence.cs", "src/DemaConsulting.SbomMark/Api/ISbomDetector.cs", "src/DemaConsulting.SbomMark/Api/SbomDetectionContext.cs", "src/DemaConsulting.SbomMark/Api/SbomDetection.cs", "src/DemaConsulting.SbomMark/Api/SbomDetectedComponent.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Api/ApiSubsystemGeneratorTests.cs", "test/DemaConsulting.SbomMark.Tests/Api/ApiSubsystemWaiverTests.cs");
            designFiles = ("docs/design/sbom-mark-core/api/sbom-generator.md");
            verificationFiles = ("docs/verification/sbom-mark-core/api/sbom-generator.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/api/sbom-generator.yaml");
        }
    }

    // Runs the pipeline of a package or of a folder
    dependency SbomGenerator to GenerationEngine;
    dependency SbomGenerator to FolderEngine;

    // Applies the decoration of the options, decides the completeness that embedded SBOMs stated on the final graph, and
    // evaluates the conformance profiles on the finished document
    dependency SbomGenerator to DecorationEngine;
    dependency SbomGenerator to EmbeddedSbomMerger;
    dependency SbomGenerator to RuleEngine;

    // Validates the waivers of the options first and records them after the decorations
    dependency SbomGenerator to WaiverEngine;

    // Wraps the generated model in a document, and reports coded diagnostics
    dependency SbomGenerator to SbomDocument;
    dependency SbomGenerator to SbomDiagnostic;
}
