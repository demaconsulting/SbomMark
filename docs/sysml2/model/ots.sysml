package OtsDependencies {
    private import SoftwareItemMetadata::*;

    doc /* Off-the-shelf (OTS) runtime dependencies used by SbomMark. */

    part def CycloneDxCore {
        doc /* OTS: CycloneDX.Core, CycloneDX object model, JSON serializer and schema validator. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/ots/cyclonedx-core.md");
            verificationFiles = ("docs/verification/ots/cyclonedx-core.md");
            requirementFiles = ("docs/reqstream/ots/cyclonedx-core.yaml");
        }
    }

    part def CycloneDxSpdx {
        doc /* OTS: CycloneDX.Spdx, SPDX 2.3 object model and JSON serializer. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/ots/cyclonedx-spdx.md");
            verificationFiles = ("docs/verification/ots/cyclonedx-spdx.md");
            requirementFiles = ("docs/reqstream/ots/cyclonedx-spdx.yaml");
        }
    }

    part def YamlDotNet {
        doc /* OTS: YamlDotNet, YAML parser with a node model that has source marks. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/ots/yamldotnet.md");
        }
    }

    part def Polyfill {
        doc /* OTS: Polyfill, source-only language support compiled into the netstandard2.0 assembly of SbomMarkCore. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/ots/polyfill.md");
            verificationFiles = ("docs/verification/ots/polyfill.md");
            requirementFiles = ("docs/reqstream/ots/polyfill.yaml");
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
