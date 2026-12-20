### LicensePolicy

#### Verification Approach

`LicensePolicy` is verified with unit tests defined in `LicensePolicyTests.cs`. The tests parse policy text with
`Parse` (and one file with `Load`), build models with an MIT subject and dependencies with given licenses, call
`Evaluate`, and compare the diagnostics with the expected codes, severities and messages. The policy files are YAML
text, so the tests exercise the real YamlLoader unit and SharpYaml. No mocking is applied.

#### Test Environment

N/A - standard test environment; one test writes a policy file to the temporary folder and deletes it.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- A GPL component in an MIT package is SBM7302 against an allow list and SBM7301 against a deny list.
- An `OR` expression passes when any branch passes, an `AND` expression needs every term, and a denied term fails an
  `AND` but not an `OR` with another branch.
- A `WITH` term matches the entry of its license, a `+` term the `-or-later` identifier, and the concluded license is
  evaluated in preference to the declared one.
- A license of NOASSERTION is SBM7303, SBM7304 or nothing, as `noassertion` says, and a warning by default.
- An exception exempts a component by a name pattern, by name and version, or by package URL.
- Each kind of invalid policy file is SBM7305 with its reason.
- Hostile or unbounded YAML (65 levels of nesting, an alias bomb, a repeated key, an unknown tag, a control character,
  a malformed second document, an alias before its anchor) is SBM7305 with the reason and its line and column, a second
  valid document is SBM7305, and a policy that uses anchors and aliases within the bound is read.

#### Test Scenarios

**LicensePolicy_Evaluate_GplComponentInMitPackage_ReportedAsNotAllowedOrDenied**: A GPL-3.0-only dependency and an
Apache-2.0 dependency of an MIT subject are evaluated against an allow list of MIT and Apache-2.0, and against a deny
list of GPL-3.0-only; the first gives SBM7302 and the second SBM7301, both errors naming `Gpl.Library (GPL-3.0-only)`.
This scenario is tested by `LicensePolicy_Evaluate_GplComponentInMitPackage_ReportedAsNotAllowedOrDenied`.

**LicensePolicy_Evaluate_OrAndExpressions_AnyBranchOrAllTerms**: Four expressions over MIT, GPL-2.0-only and
GPL-3.0-only are evaluated against the allow list and against the deny list; the results are as the acceptance criteria
say. This scenario is tested by `LicensePolicy_Evaluate_OrAndExpressions_AnyBranchOrAllTerms`.

**LicensePolicy_Evaluate_WithExceptionAndOrLater_MatchBaseLicense**: A `GPL-2.0-only WITH Classpath-exception-2.0`
component passes an allow list of GPL-2.0-only, and a `GPL-2.0+` component is denied by `GPL-2.0-or-later`. This
scenario is tested by `LicensePolicy_Evaluate_WithExceptionAndOrLater_MatchBaseLicense`.

**LicensePolicy_Evaluate_ConcludedLicense_PreferredOverDeclared**: A component declared GPL-3.0-only and concluded MIT
passes the permissive policy. This scenario is tested by
`LicensePolicy_Evaluate_ConcludedLicense_PreferredOverDeclared`.

**LicensePolicy_Evaluate_NoAssertion_SeverityFromPolicy**: A component without a license assertion gives SBM7303 with
`noassertion: error`, SBM7304 with `warning` and by default, and nothing with `ignore`. This scenario is tested by
`LicensePolicy_Evaluate_NoAssertion_SeverityFromPolicy`.

**LicensePolicy_Evaluate_ExceptionMatches_ExemptComponent**: Five GPL components, three of which are exempted by the
pattern `legacy.*` (two components), the name and version `Exact.Version@1.0.0` and the package URL, give one finding
that names only `Not.Exempt`. This scenario is tested by `LicensePolicy_Evaluate_ExceptionMatches_ExemptComponent`.

**LicensePolicy_Parse_InvalidFile_ThrowsSbm7305**: Eleven invalid texts (no schema, a wrong schema, an unknown key, an
`allow` that is not a list, an unknown license, a compound entry, a bad `noassertion`, an exception without a reason, an
exception with an extra key, a root list and unclosed YAML) each throw SBM7305 with the reason and the source. This
scenario is tested by `LicensePolicy_Parse_InvalidFile_ThrowsSbm7305`.

**LicensePolicy_Parse_HostileYaml_ThrowsSbm7305WithPosition**: Seven policy texts each throw one SBM7305 located at
the source whose message names the reason and the position: a `deny` value of 64 nested flow sequences (line 3,
column 70), an alias bomb (the limit of 100,000), `allow` twice (line 3, column 1), a `!custom` tag (line 2, column 8),
U+0001 in a flow sequence (line 2, column 12), a malformed second document (line 5, column 1) and an alias before its
anchor (line 2, column 9). This scenario is tested by `LicensePolicy_Parse_HostileYaml_ThrowsSbm7305WithPosition`.

**LicensePolicy_Parse_AliasesWithinBound_Accepted**: A policy with an anchored allow list and two exceptions that share
a reason through an alias is read with two exceptions, and an MIT dependency passes it. This scenario is tested by
`LicensePolicy_Parse_AliasesWithinBound_Accepted`.

**LicensePolicy_Parse_SecondDocument_ThrowsSbm7305**: Two valid policy documents in one text are SBM7305, "the file
must hold one YAML mapping". This scenario is tested by `LicensePolicy_Parse_SecondDocument_ThrowsSbm7305`.

**LicensePolicy_Load_FileAndMissingFile_ReadsOrThrows**: A policy file with one exception is loaded, and a missing file
is SBM7305. This scenario is tested by `LicensePolicy_Load_FileAndMissingFile_ReadsOrThrows`.

**LicensePolicy_Evaluate_ManyWildcardsLongName_EvaluatesWithoutTimeout**: A policy that allows MIT and exempts the
pattern `*a*a*a*a*a*a*a*a*a*a*a*a*a*a*b` is evaluated over a GPL component whose name is 200 letters `a`; the component
is not exempt and is reported as SBM7302, without a timeout. This scenario is tested by
`LicensePolicy_Evaluate_ManyWildcardsLongName_EvaluatesWithoutTimeout`.

**LicensePolicy_Parse_PatternWithTooManyWildcards_IsSbm7305**: A policy whose exception pattern has a thousand wildcards
is refused with one SBM7305 that says the pattern has too many wildcards. This scenario is tested by
`LicensePolicy_Parse_PatternWithTooManyWildcards_IsSbm7305`.
