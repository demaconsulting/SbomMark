package SbomMarkCore_FormatsSubsystem {
    private import SoftwareItemMetadata::*;

    part def FormatsSubsystem {
        doc /* The format adapters: format detection and the CycloneDX 1.6 and SPDX 2.3 readers and writers, the only place that uses the third-party format libraries. Planned units, documented in the subsystem design until implemented: FormatDetector, CycloneDxWriter, CycloneDxReader, SpdxWriter, SpdxReader, JsonOutput. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/sbom-mark-core/formats.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/formats.yaml");
        }
    }
}
