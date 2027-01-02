package SbomMarkCore_RuleEngine {
    private import SoftwareItemMetadata::*;
    private import OtsDependencies::*;
    private import SbomMarkCore_NtiaProfile::*;
    private import SbomMarkCore_CisaProfile::*;
    private import SbomMarkCore_BsiProfile::*;
    private import SbomMarkCore_WaiverEngine::*;

    part def RuleEngine {
        doc /* Evaluates conformance profiles over a model and aggregates the findings into one diagnostic per failed rule; its component-level rules skip the components that do not ship unless the caller includes excluded components, and one information reports the skipped ones. A rule that fails for the components that only the SBOM of a dependency package describes is evaluated apart and reported as SBM7308, SBM7309 or one SBM7310 by the upstream conformance setting (decision D69). The detailed evaluation (RuleEvaluation) keeps the findings of each profile apart from the notes that belong to no profile (decision D80). In both passes the components that a valid waiver of the caller names leave the finding and are returned as waived findings, an expired waiver is SBM7313 and a waiver that matches no finding is SBM7312; a waiver that the model records is never evaluated (decision D82). */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Conformance/RuleEngine.cs", "src/DemaConsulting.SbomMark/Conformance/RuleEvaluation.cs", "src/DemaConsulting.SbomMark/Conformance/ConformanceRule.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Conformance/RuleEngineTests.cs", "test/DemaConsulting.SbomMark.Tests/Conformance/UpstreamConformanceTests.cs", "test/DemaConsulting.SbomMark.Tests/Conformance/WaiverConformanceTests.cs");
            designFiles = ("docs/design/sbom-mark-core/conformance/rule-engine.md");
            verificationFiles = ("docs/verification/sbom-mark-core/conformance/rule-engine.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/conformance/rule-engine.yaml");
        }
    }

    // The engine evaluates the rules of the three profiles
    dependency RuleEngine to NtiaProfile;
    dependency RuleEngine to CisaProfile;
    dependency RuleEngine to BsiProfile;

    // Splits the failing components of a rule by their recorded waivers and reports the stale and the expired ones
    dependency RuleEngine to WaiverEngine;
}
