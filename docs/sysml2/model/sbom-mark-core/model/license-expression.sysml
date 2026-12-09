package SbomMarkCore_LicenseExpression {
    private import SoftwareItemMetadata::*;
    private import OtsDependencies::*;
    private import SbomMarkCore_SpdxLicenseList::*;

    part def LicenseExpression {
        doc /* The SPDX license expression parser and tree, and the license value that also holds NOASSERTION and NONE. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark/Model/LicenseExpression.cs", "src/DemaConsulting.SbomMark/Model/LicenseValue.cs");
            testFiles = ("test/DemaConsulting.SbomMark.Tests/Model/LicenseExpressionTests.cs");
            designFiles = ("docs/design/sbom-mark-core/model/license-expression.md");
            verificationFiles = ("docs/verification/sbom-mark-core/model/license-expression.md");
            requirementFiles = ("docs/reqstream/sbom-mark-core/model/license-expression.yaml");
        }
    }

    // Identifiers are validated and canonicalized against the embedded list
    dependency LicenseExpression to SpdxLicenseList;

    // Argument guards on netstandard2.0
    dependency LicenseExpression to Polyfill;
}
