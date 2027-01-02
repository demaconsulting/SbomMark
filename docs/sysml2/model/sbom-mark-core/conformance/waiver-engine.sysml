package SbomMarkCore_WaiverEngine {
    private import SoftwareItemMetadata::*;
    private import OtsDependencies::*;
    private import SbomMarkCore_SbomModel::*;
    private import SbomMarkCore_PackageUrl::*;
    private import SbomMarkCore_SbomDiagnostic::*;
    private import SbomMarkCore_DecorationEngine::*;
    private import SbomMarkCore_NtiaProfile::*;
    private import SbomMarkCore_CisaProfile::*;
    private import SbomMarkCore_BsiProfile::*;

    part def WaiverEngine {
        doc /* Decides which findings of a conformance profile a waiver that the caller supplies accepts (issue 101, decision D82): the waivable rules (the component-level rules of the three profiles), the validation of the waivers of the generation and check options, the resolution of the component text of such a waiver against the model (the subject, a full package URL, a decoration id or a unique package id; a reference that several components match is refused; the package URL rule is PackageUrl.FindByPurl), the recording of a waiver on its component, the listing of the waivers that a model records and nobody applied, the date of the SBOM (the UTC date of its creation time, never the clock of the machine), and the split of the failing components of a rule into active, waived and expired ones, with the stale waivers. It never reads a record of the model as a waiver to apply. Stateless. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Conformance/WaiverEngine.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Conformance/WaiverEngineTests.cs", "test/DemaConsulting.SbomMark.Tests/Conformance/WaiverConformanceTests.cs");
            designFiles = ("docs/design/sbom-mark-core/conformance/waiver-engine.md");
            verificationFiles = ("docs/verification/sbom-mark-core/conformance/waiver-engine.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/conformance/waiver-engine.yaml");
        }
    }

    // The model whose components carry the waivers as properties, and the canonical purls that a waiver is resolved by
    dependency WaiverEngine to SbomModel;
    dependency WaiverEngine to PackageUrl;

    // Coded errors of an invalid waiver
    dependency WaiverEngine to SbomDiagnostic;

    // The component-level rules of the profiles are the waivable rules
    dependency WaiverEngine to NtiaProfile;
    dependency WaiverEngine to CisaProfile;
    dependency WaiverEngine to BsiProfile;

    // The id of a component that a decoration added (the property sbommark:decorationId) names it in an option waiver;
    // the DecorationEngine in turn records the waivers of a decoration through the WaiverEngine, so the dependency
    // runs in both directions (the units share one assembly)
    dependency WaiverEngine to DecorationEngine;
}
