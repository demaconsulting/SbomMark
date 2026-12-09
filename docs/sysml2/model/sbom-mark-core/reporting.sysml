package SbomMarkCore_ReportingSubsystem {
    private import SoftwareItemMetadata::*;

    part def ReportingSubsystem {
        doc /* The Markdown evidence report of an SBOM, rendered at a chosen heading depth. Planned unit, documented in the subsystem design until implemented: MarkdownReporter. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/sbom-mark-core/reporting.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/reporting.yaml");
        }
    }
}
