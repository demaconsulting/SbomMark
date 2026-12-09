package SbomMarkCore {
    public import SbomMarkCore_SbomMarkLibrary::*;
    private import SoftwareItemMetadata::*;

    doc
    /*
     * SbomMarkCore is the core library (package DemaConsulting.SbomMark): the engine that SbomMarkMsbuild and
     * SbomMarkTool share, and that other tools can embed. It exposes capabilities through a minimal public API;
     * the scaffold holds only the placeholder SbomMarkLibrary unit.
     */

    part def SbomMarkCoreSystem {
        doc /* The SbomMarkCore system as a whole. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/sbom-mark-core.md");
            verificationFiles = ("docs/verification/sbom-mark-core.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core.yaml");
        }

        part sbomMarkLibrary : SbomMarkLibrary;
    }
}
