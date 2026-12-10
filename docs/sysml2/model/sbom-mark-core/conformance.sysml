package SbomMarkCore_ConformanceSubsystem {
    public import SbomMarkCore_RuleEngine::*;
    public import SbomMarkCore_NtiaProfile::*;
    public import SbomMarkCore_CisaProfile::*;
    public import SbomMarkCore_BsiProfile::*;
    public import SbomMarkCore_LicensePolicy::*;
    private import SoftwareItemMetadata::*;

    part def ConformanceSubsystem {
        doc /* The conformance checks: the NTIA 2021, CISA 2025 and BSI TR-03183-2 rule profiles, the license policy, and the aggregation of findings. Implemented units: RuleEngine, NtiaProfile, CisaProfile, BsiProfile, LicensePolicy. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Conformance/ConformanceSubsystemTests.cs", "test/DemaConsulting.SbomMark.Tests/Conformance/ConformanceFixtures.cs");
            designFiles = ("docs/design/sbom-mark-core/conformance.md");
            verificationFiles = ("docs/verification/sbom-mark-core/conformance.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/conformance.yaml");
        }

        part ruleEngine : RuleEngine;
        part ntiaProfile : NtiaProfile;
        part cisaProfile : CisaProfile;
        part bsiProfile : BsiProfile;
        part licensePolicy : LicensePolicy;
    }
}
