package SbomMarkCore_ModelSubsystem {
    private import SoftwareItemMetadata::*;

    part def ModelSubsystem {
        doc /* The internal neutral SBOM model: document, components, files, relationships, hashes, identifiers, parties, licenses, completeness, identity and the extension bag. Planned units, documented in the subsystem design until implemented: SbomModel, Component, FileEntry, Relationship, Party, HashSet, LicenseValue, Completeness, SbomIdentity, ExtensionBag, ModelOrdering, CanonicalProjection. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/sbom-mark-core/model.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/model.yaml");
        }
    }
}
