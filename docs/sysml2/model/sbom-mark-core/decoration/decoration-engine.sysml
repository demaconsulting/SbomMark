package SbomMarkCore_DecorationEngine {
    private import SoftwareItemMetadata::*;
    private import OtsDependencies::*;
    private import SbomMarkCore_SbomModel::*;
    private import SbomMarkCore_PackageUrl::*;
    private import SbomMarkCore_LicenseExpression::*;
    private import SbomMarkCore_SbomDiagnostic::*;
    private import SbomMarkCore_DecorationFileReader::*;
    private import SbomMarkCore_WaiverEngine::*;

    part def DecorationEngine {
        doc /* Applies a validated decoration to the neutral model: adds components and moves their files, applies overrides (suppliers, licenses with the provenance decoration, which replace a reviewed conclusion, its reason and its reviewed declared license, completeness, scope reclassification), and adds relationships; idempotent and atomic. Applies several decorations in order and sets or removes the declared linkage; finds the concluded license that some decorations state for one component (decision D68). Includes the glob matcher, the reading of the license text and copyright files of the package (PackageTextFiles, verified against the recorded SHA-256) and the bounded RTF-to-text converter (RtfText) (decision D77). Records the waivers of a decoration on their components after the relationships, and returns them as the applied waivers of a generation, and checks their references with the others before it changes the model (decision D82). Resolves every purl: reference (relationship ends, waivers) and the purl match of an override by the full package URL through PackageUrl.FindByPurl, refuses one that several components match (SBM4009), and detects a component collision by the full package URL (decision D83, issue 105). Gives the license text of a license-text-file for a listed identifier to the component that names it only, as its own entry, and keeps two texts of one LicenseRef as SBM4006 (decision D84, issue 104). */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Decoration/DecorationEngine.cs", "src/DemaConsulting.SbomMark/Decoration/DecorationGlob.cs", "src/DemaConsulting.SbomMark/Decoration/PackageTextFiles.cs", "src/DemaConsulting.SbomMark/Decoration/RtfText.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Decoration/DecorationEngineTests.cs", "test/DemaConsulting.SbomMark.Tests/Decoration/DecorationMultiAndLinkageTests.cs", "test/DemaConsulting.SbomMark.Tests/Decoration/PackageTextFilesTests.cs", "test/DemaConsulting.SbomMark.Tests/Decoration/RtfTextTests.cs", "test/DemaConsulting.SbomMark.Tests/Decoration/DecorationWaiverTests.cs");
            designFiles = ("docs/design/sbom-mark-core/decoration/decoration-engine.md");
            verificationFiles = ("docs/verification/sbom-mark-core/decoration/decoration-engine.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/decoration/decoration-engine.yaml");
        }
    }

    // The validated decoration data that the reader produces
    dependency DecorationEngine to DecorationFileReader;

    // The model that is changed, canonical purls and license values
    dependency DecorationEngine to SbomModel;
    dependency DecorationEngine to PackageUrl;
    dependency DecorationEngine to LicenseExpression;

    // Records the waivers of a decoration on their components
    dependency DecorationEngine to WaiverEngine;

    // Coded warnings and errors
    dependency DecorationEngine to SbomDiagnostic;
}
