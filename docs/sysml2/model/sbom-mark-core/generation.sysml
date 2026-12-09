package SbomMarkCore_GenerationSubsystem {
    private import SoftwareItemMetadata::*;

    part def GenerationSubsystem {
        doc /* The SBOM generator: reads the package payload, the restore graph and the package metadata offline, and produces the neutral model with licenses, suppliers, classification and BSI fields. Planned units, documented in the subsystem design until implemented: PayloadReader, ContentSniffer, AssetsFileReader, PackageMetadataResolver, LicenseResolver, DependencyClassifier, GenerationEngine. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/sbom-mark-core/generation.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/generation.yaml");
        }
    }
}
