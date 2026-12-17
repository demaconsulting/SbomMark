package SbomMarkCore_DecorationEngine {
    private import SoftwareItemMetadata::*;
    private import OtsDependencies::*;
    private import SbomMarkCore_SbomModel::*;
    private import SbomMarkCore_PackageUrl::*;
    private import SbomMarkCore_LicenseExpression::*;
    private import SbomMarkCore_SbomDiagnostic::*;
    private import SbomMarkCore_DecorationFileReader::*;

    part def DecorationEngine {
        doc /* Applies a validated decoration to the neutral model: adds components and moves their files, applies overrides (suppliers, licenses with the provenance decoration, which replace a reviewed conclusion, its reason and its reviewed declared license, completeness, scope reclassification), and adds relationships; idempotent and atomic. Applies several decorations in order and sets or removes the declared linkage; finds the concluded license that some decorations state for one component (decision D68). Includes the glob matcher. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Decoration/DecorationEngine.cs", "src/DemaConsulting.SbomMark/Decoration/DecorationGlob.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Decoration/DecorationEngineTests.cs", "test/DemaConsulting.SbomMark.Tests/Decoration/DecorationMultiAndLinkageTests.cs");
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

    // Coded warnings and errors
    dependency DecorationEngine to SbomDiagnostic;
}
