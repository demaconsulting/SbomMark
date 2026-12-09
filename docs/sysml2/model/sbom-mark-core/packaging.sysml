package SbomMarkCore_PackagingSubsystem {
    private import SoftwareItemMetadata::*;

    part def PackagingSubsystem {
        doc /* The NuGet package handling: failure-atomic embedding of the SBOMs, verification of the payload against the embedded SBOM, and extraction of sidecar SBOMs. Planned units, documented in the subsystem design until implemented: NupkgEmbedder, NupkgVerifier, NupkgExtractor. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/sbom-mark-core/packaging.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/packaging.yaml");
        }
    }
}
