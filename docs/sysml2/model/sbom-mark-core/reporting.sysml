package SbomMarkCore_ReportingSubsystem {
    private import SoftwareItemMetadata::*;

    part def ReportingSubsystem {
        doc /* The Markdown dependency report and the version-free third-party notices generated from an SBOM, with options for heading depth, grouping, direct or transitive dependencies and build-time components. Planned unit, documented in the subsystem design until implemented: MarkdownReporter. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/sbom-mark-core/reporting.md");
        }
    }
}
