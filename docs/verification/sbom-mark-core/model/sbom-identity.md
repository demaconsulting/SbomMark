### SbomIdentity

#### Verification Approach

`SbomIdentity` is verified with unit tests defined in `SbomIdentityTests.cs`, which cover `SbomIdentity` and its
helper `Uuid5`. The tests build small generated and loaded models from the real SbomModel types and compare the
derived identifiers with values computed from the documented derivation rules; `Uuid5` is checked against the RFC test
vector. No mocking or test doubles are required.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- `Uuid5.Create` reproduces the RFC version 5 test vector.
- A generated package model gets the serial number, version 1 and SPDX namespace of the [D8] derivation, with the
  identity purl in lowercase and one UUID shared by both identifiers.
- A generated model with `RandomIdentity` gets a different version 4 UUID on every derivation.
- A generated model without an artifact type is refused with `InvalidOperationException`.
- A loaded model saved in its own family keeps its source identity; saved in the other family it gets a
  deterministic derived identity.

#### Test Scenarios

**SbomIdentity_UuidV5_RfcExample_MatchesVector**: `Uuid5.Create` is called with the DNS namespace
`6ba7b810-9dad-11d1-80b4-00c04fd430c8` and the name `www.example.com`; the result is
`2ed6657d-e927-568b-95e1-2665a8aea6a2`. This scenario is tested by `SbomIdentity_UuidV5_RfcExample_MatchesVector`.

**SbomIdentity_ForGenerated_NupkgIdentity_MatchesDerivation**: A generated package model with the subject
`Demo.Minimal` version `2.0.0-Beta` is derived; the serial number is `urn:uuid:` plus the version 5 UUID of
`sbommark-identity/1\nnupkg\npkg:nuget/demo.minimal@2.0.0-beta`, the CycloneDX version is 1, and the SPDX namespace is
`https://spdx.org/spdxdocs/Demo.Minimal-2.0.0-Beta-` plus the same UUID. This scenario is tested by
`SbomIdentity_ForGenerated_NupkgIdentity_MatchesDerivation`.

**SbomIdentity_ForGenerated_RandomRequested_Version4Uuid**: A generated model with `RandomIdentity` set is derived
twice; both serial numbers carry the UUID version digit `4`, and they differ. This scenario is tested by
`SbomIdentity_ForGenerated_RandomRequested_Version4Uuid`.

**SbomIdentity_ForGenerated_NoArtifactType_Throws**: A generated model without an artifact type is derived;
`InvalidOperationException` is thrown. This scenario is tested by `SbomIdentity_ForGenerated_NoArtifactType_Throws`.

**SbomIdentity_ForLoaded_SameFamily_KeepsSourceIdentity**: A loaded CycloneDX model with a serial number and version
7 is derived for CycloneDX, and a loaded SPDX model with a namespace is derived for SPDX; the serial number, the
version 7 and the namespace of the sources are kept. This scenario is tested by
`SbomIdentity_ForLoaded_SameFamily_KeepsSourceIdentity`.

**SbomIdentity_ForLoaded_OtherFamily_DerivedDeterministically**: A loaded CycloneDX model is derived for SPDX and a
loaded SPDX model is derived for CycloneDX twice; the SPDX namespace is
`https://spdx.org/spdxdocs/App-1.0-` plus the source serial UUID, the CycloneDX serial number is `urn:uuid:` plus the
version 5 UUID of `sbommark-source/1\n` and the source namespace, and the two CycloneDX derivations are equal. This
scenario is tested by `SbomIdentity_ForLoaded_OtherFamily_DerivedDeterministically`.
