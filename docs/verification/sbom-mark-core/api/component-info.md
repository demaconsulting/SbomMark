### ComponentInfo

#### Verification Approach

`ComponentInfo` is verified with unit tests defined in `ComponentInfoTests.cs`. Most tests create views directly
through the internal constructor from model components built with the real Model types (`Component`, `Party` and
`LicenseValue`), so each property rule is checked in isolation. The dependency test wraps the cyclic corpus model
`CorpusModels.Cycle` in a document through the `Document` helper of `TestSupport`, because the dependencies are linked
by `SbomDocument`. No mocking or test doubles are required.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- The name, version, supplier, purl and CPE of the component are exposed unchanged, and `ToString` gives
  `name version`.
- The concluded license is preferred over the declared one; the declared license is used when nothing was concluded.
- NOASSERTION is exposed as null, and NONE as the text `NONE`.
- Dependencies of a cyclic graph reference the same view instances.

#### Test Scenarios

**ComponentInfo_Properties_LoadedComponent_MatchModel**: A view is created from a component with a name, version,
supplier, purl and CPE; the properties hold the same values, `ToString` returns `Name 1.0`, and `DependsOn` is empty.
This scenario is tested by `ComponentInfo_Properties_LoadedComponent_MatchModel`.

**ComponentInfo_License_ConcludedAndDeclared_ReturnsConcluded**: A view is created from a component with the declared
license `MIT OR Apache-2.0` and the concluded license `MIT`; `License` is `MIT`. This scenario is tested by
`ComponentInfo_License_ConcludedAndDeclared_ReturnsConcluded`.

**ComponentInfo_License_NoAssertion_IsNull**: Views are created from a component without any license and from a
component with only the declared license `MIT`; the first `License` is null and the second is `MIT`. This scenario is
tested by `ComponentInfo_License_NoAssertion_IsNull`.

**ComponentInfo_License_None_IsNoneText**: A view is created from a component whose declared license is NONE;
`License` is the text `NONE`. This scenario is tested by `ComponentInfo_License_None_IsNoneText`.

**ComponentInfo_DependsOn_Cycle_ReferencesSameInstances**: A document is created from the corpus model with the cycle
`Cycle.A` to `Cycle.B` to `Cycle.A`; `Cycle.A` has the single dependency `Cycle.B`, whose single dependency is the same
`Cycle.A` instance. This scenario is tested by `ComponentInfo_DependsOn_Cycle_ReferencesSameInstances`.
