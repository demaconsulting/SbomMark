package SbomMarkCore_DecorationSubsystem {
    private import SoftwareItemMetadata::*;

    part def DecorationSubsystem {
        doc /* The decoration engine: reads the versioned decoration file under a strict YAML profile and applies its components, overrides and relationships to an SBOM. Planned units, documented in the subsystem design until implemented: DecorationFileReader, DecorationEngine. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/sbom-mark-core/decoration.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/decoration.yaml");
        }
    }
}
