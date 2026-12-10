package SbomMarkCore_ApiSubsystem {
    public import SbomMarkCore_SbomDocument::*;
    public import SbomMarkCore_ComponentInfo::*;
    public import SbomMarkCore_SbomDiagnostic::*;
    private import SoftwareItemMetadata::*;

    part def ApiSubsystem {
        doc /* The public API of the core library. Implemented units: SbomDocument, ComponentInfo and SbomDiagnostic (with SbomException, SbomSeverity, SbomFormat and the diagnostic catalog). Planned units, documented in the subsystem design until implemented: SbomGenerator, SbomGenerationOptions, SbomDecoration, NupkgSbom. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Api/ApiSubsystemTests.cs");
            designFiles = ("docs/design/sbom-mark-core/api.md");
            verificationFiles = ("docs/verification/sbom-mark-core/api.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/api.yaml");
        }

        part sbomDocument : SbomDocument;
        part componentInfo : ComponentInfo;
        part sbomDiagnostic : SbomDiagnostic;
    }
}
