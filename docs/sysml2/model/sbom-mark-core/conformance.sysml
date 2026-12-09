package SbomMarkCore_ConformanceSubsystem {
    private import SoftwareItemMetadata::*;

    part def ConformanceSubsystem {
        doc /* The conformance checks: the NTIA 2021, CISA 2025 and BSI TR-03183-2 rule profiles, the license policy, and the aggregation of findings at generation time. Planned units, documented in the subsystem design until implemented: RuleEngine, the NTIA, CISA and BSI profiles, LicensePolicy. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/sbom-mark-core/conformance.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/conformance.yaml");
        }
    }
}
