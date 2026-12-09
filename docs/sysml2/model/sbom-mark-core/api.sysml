package SbomMarkCore_ApiSubsystem {
    private import SoftwareItemMetadata::*;

    part def ApiSubsystem {
        doc /* The public API of the core library: SbomDocument, ComponentInfo, SbomGenerator, SbomGenerationOptions, SbomDecoration, NupkgSbom and the coded diagnostics. Planned units, documented in the subsystem design until implemented: SbomDocument, ComponentInfo, SbomGenerator, SbomGenerationOptions, SbomDecoration, NupkgSbom, SbomDiagnostic. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/sbom-mark-core/api.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/api.yaml");
        }
    }
}
