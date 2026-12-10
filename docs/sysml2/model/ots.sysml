package OtsDependencies {
    private import SoftwareItemMetadata::*;

    doc /* Off-the-shelf (OTS) runtime dependencies used by SbomMark. */

    part def YamlDotNet {
        doc /* OTS: YamlDotNet, YAML parser whose parsing events carry source marks, anchors, tags and scalar styles. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/ots/yamldotnet.md");
            verificationFiles = ("docs/verification/ots/yamldotnet.md");
            requirementFiles = ("docs/reqstream/ots/yamldotnet.yaml");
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

    part def FileScope {
        doc /* OTS: DemaConsulting.FileScope, confined file access for the untrusted paths of package folders on net10.0 and net11.0. */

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
