package SbomMarkCore_ApiSubsystem {
    public import SbomMarkCore_SbomDocument::*;
    public import SbomMarkCore_ComponentInfo::*;
    public import SbomMarkCore_SbomDiagnostic::*;
    public import SbomMarkCore_SbomGenerator::*;
    public import SbomMarkCore_NupkgSbom::*;
    private import SoftwareItemMetadata::*;

    part def ApiSubsystem {
        doc /* The public API of the core library. Implemented units: SbomDocument, ComponentInfo, SbomDiagnostic (with SbomException, SbomSeverity, SbomFormat and the diagnostic catalog), SbomGenerator (with its options, binding, result and installer evidence types), SbomDecoration and NupkgSbom (the public facade of the Packaging subsystem). */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Api/ApiSubsystemTests.cs", "test/DemaConsulting.SbomMark.Tests/Api/ApiSubsystemGeneratorTests.cs");
            designFiles = ("docs/design/sbom-mark-core/api.md");
            verificationFiles = ("docs/verification/sbom-mark-core/api.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/api.yaml");
        }

        part sbomDocument : SbomDocument;
        part componentInfo : ComponentInfo;
        part sbomDiagnostic : SbomDiagnostic;
        part sbomGenerator : SbomGenerator;
        part nupkgSbom : NupkgSbom;
    }
}
