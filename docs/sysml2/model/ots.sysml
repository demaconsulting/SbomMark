package OtsDependencies {
    private import SoftwareItemMetadata::*;

    doc /* Off-the-shelf (OTS) runtime dependencies used by SbomMark. */

    part def SharpYaml {
        doc /* OTS: SharpYaml, YAML 1.2 parser whose parsing events and bounded node tree carry source marks, anchors, tags and scalar styles, with a nesting limit and an alias expansion limit. */

        metadata info : SoftwareInfo {
            testFiles = ("test/OtsSoftwareTests/SharpYamlTests.cs");
            designFiles = ("docs/design/ots/sharpyaml.md");
            verificationFiles = ("docs/verification/ots/sharpyaml.md");
            requirementFiles = ("docs/reqstream/ots/sharpyaml.yaml");
        }
    }

    part def NJsonSchema {
        doc /* OTS: NJsonSchema (MIT), used by the tool (SbomMarkTool) and not by the core library: the JSON Schema engine that validates CycloneDX and SPDX documents against the embedded official schemas, loaded from memory with a resolver that serves the referenced schemas from the embedded resources and refuses every URL. The core library tests use it as a test-only reference to validate everything that SbomMark writes. */

        metadata info : SoftwareInfo {
            testFiles = ("test/OtsSoftwareTests/NJsonSchemaTests.cs");
            designFiles = ("docs/design/ots/njsonschema.md");
            verificationFiles = ("docs/verification/ots/njsonschema.md");
            requirementFiles = ("docs/reqstream/ots/njsonschema.yaml");
        }
    }

    part def Polyfill {
        doc /* OTS: Polyfill, source-only language support compiled into the netstandard2.0 assembly of the SbomMarkMsbuild task. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/ots/polyfill.md");
            verificationFiles = ("docs/verification/ots/polyfill.md");
            requirementFiles = ("docs/reqstream/ots/polyfill.yaml");
        }
    }

    part def FileScope {
        doc /* OTS: DemaConsulting.FileScope, confined file access for the untrusted paths of package folders. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/ots/filescope.md");
            verificationFiles = ("docs/verification/ots/filescope.md");
            requirementFiles = ("docs/reqstream/ots/filescope.yaml");
        }
    }

    part def HelpCards {
        doc /* OTS: DemaConsulting.HelpCards. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/ots/help-cards.md");
            verificationFiles = ("docs/verification/ots/help-cards.md");
            requirementFiles = ("docs/reqstream/ots/help-cards.yaml");
        }
    }

    part def TestResults {
        doc /* OTS: DemaConsulting.TestResults. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/ots/test-results.md");
            verificationFiles = ("docs/verification/ots/test-results.md");
            requirementFiles = ("docs/reqstream/ots/test-results.yaml");
        }
    }
}
