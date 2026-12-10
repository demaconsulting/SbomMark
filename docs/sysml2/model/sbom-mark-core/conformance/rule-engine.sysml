package SbomMarkCore_RuleEngine {
    private import SoftwareItemMetadata::*;
    private import OtsDependencies::*;
    private import SbomMarkCore_NtiaProfile::*;
    private import SbomMarkCore_CisaProfile::*;
    private import SbomMarkCore_BsiProfile::*;

    part def RuleEngine {
        doc /* Evaluates conformance profiles over a model and aggregates the findings into one diagnostic per failed rule. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Conformance/RuleEngine.cs", "src/DemaConsulting.SbomMark/Conformance/ConformanceRule.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Conformance/RuleEngineTests.cs");
            designFiles = ("docs/design/sbom-mark-core/conformance/rule-engine.md");
            verificationFiles = ("docs/verification/sbom-mark-core/conformance/rule-engine.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/conformance/rule-engine.yaml");
        }
    }

    // The engine evaluates the rules of the three profiles
    dependency RuleEngine to NtiaProfile;
    dependency RuleEngine to CisaProfile;
    dependency RuleEngine to BsiProfile;

    // Argument guards on netstandard2.0
    dependency RuleEngine to Polyfill;
}
