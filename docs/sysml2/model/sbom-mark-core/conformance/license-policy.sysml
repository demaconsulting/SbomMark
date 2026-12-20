package SbomMarkCore_LicensePolicy {
    private import SoftwareItemMetadata::*;
    private import SbomMarkCore_YamlLoader::*;

    part def LicensePolicy {
        doc /* The license policy: reads the YAML policy file and evaluates it over the SPDX expression tree of each license. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Conformance/LicensePolicy.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Conformance/LicensePolicyTests.cs");
            designFiles = ("docs/design/sbom-mark-core/conformance/license-policy.md");
            verificationFiles = ("docs/verification/sbom-mark-core/conformance/license-policy.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/conformance/license-policy.yaml");
        }
    }

    // The policy file is read with the bounded node model of the YAML loader
    dependency LicensePolicy to YamlLoader;
}
