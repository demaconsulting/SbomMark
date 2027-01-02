package SbomMarkTool_SchemaValidator {
    private import SoftwareItemMetadata::*;
    private import OtsDependencies::*;
    private import SbomMarkCore_SbomDiagnostic::*;

    part def SchemaValidator {
        doc /* Validates the JSON text of an SBOM against the unmodified official JSON schema of its format and version (CycloneDX 1.4 to 1.7, SPDX 2.2 and 2.3), which the tool assembly embeds, offline: the references between the schemas are served from the embedded resources by file name and every URL is refused. Reports each violation with its location, kind and line. The only code of the tool that references NJsonSchema and the libraries it brings; the core library and the MSBuild extension do not contain it. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.SbomMark.Tool/Commands/SchemaValidator.cs", "src/DemaConsulting.SbomMark.Tool/Commands/SchemaValidationException.cs", "src/DemaConsulting.SbomMark.Tool/Commands/Schemas/README.md");
            testFiles = ("test/DemaConsulting.SbomMark.Tool.Tests/Commands/SchemaValidatorTests.cs");
            designFiles = ("docs/design/sbom-mark-tool/commands/schema-validator.md");
            verificationFiles = ("docs/verification/sbom-mark-tool/commands/schema-validator.md");
            requirementFiles = ("docs/reqstream/sbom-mark-tool/commands/schema-validator.yaml");
        }
    }

    // Takes the detected format family of the public API
    dependency SchemaValidator to SbomDiagnostic;

    // Loads the embedded schemas from memory and validates the text, with the resolver overrides and the limits
    dependency SchemaValidator to NJsonSchema;
}
