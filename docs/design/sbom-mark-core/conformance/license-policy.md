### LicensePolicy

![Conformance Structure](ConformanceView.svg)

#### Purpose

`LicensePolicy` reads a license policy file and evaluates it over the SPDX expression tree of the license of each
component. Its single responsibility is to answer "which components break the policy": a GPL component in an MIT
package is found, a dual-licensed component with one allowed license passes. The file format is described in
*Conformance Design*.

#### Data Model

A `LicensePolicy` instance is immutable and thread-safe; it is created only by `Load` and `Parse`. It holds the allow
list and the deny list (license terms in their canonical spelling), the code for a license of NOASSERTION (SBM7303 for
`error`, SBM7304 for `warning`, none for `ignore`) and the exemptions, each a case-insensitive pattern with a reason.
The file is read as YAML 1.2 through the bounded node model of `YamlLoader.Load` (see *YamlLoader Design*), so no
YAML type is constructed: at most 64 levels of nesting, aliases expanded to at most 100,000 nodes, no repeated key and
no tag outside the YAML 1.2 Core schema. The keys are read from SbomMark's own tree by enumeration.

#### Key Methods

**Load**: Reads a policy file.

- *Parameters*: `string path`.
- *Returns*: the policy.
- *Preconditions*: `path` is not null.
- *Postconditions*: None.

**Parse**: Parses policy text. The text must be one YAML mapping with the keys `schema` (required, the value
`sbommark-license-policy/1`), `allow`, `deny`, `noassertion` and `exceptions` only. Each `allow` and `deny` entry must
parse as an SPDX license expression that is one term (not an `AND` or `OR` expression). Each exception must have a
`match` and a `reason` and no other key. A `match` is turned into a regular expression with `*` and `?` as wildcards.

**Evaluate**: Evaluates the policy over the components of a model.

- *Parameters*: `SbomModel model`, `int maxExamples`.
- *Returns*: one diagnostic per code, ordered by code.
- *Preconditions*: The model is not null.
- *Postconditions*: The model is not modified.

For each component that no exception matches, the license is the concluded license when it is an expression and
otherwise the declared license. A license that is not an expression (NOASSERTION or NONE) is reported with the
`noassertion` code, unless the policy ignores it. An expression is evaluated recursively: an `OR` passes when either
branch passes and an `AND` when both do; a term passes when it is not on the deny list and, if the allow list is not
empty, is on the allow list. A term is on a list when the list holds its text, the text of its license without the
`WITH` exception, or, for a `+` term, the `-or-later` identifier. An expression that fails is SBM7301 when it also fails
with the deny list alone and SBM7302 otherwise. The finding names the component and its expression.

#### Error Handling

`Load` and `Parse` throw `SbomException` with SBM7305 (location: the file) for a missing file, a file that cannot be
read, text that `YamlLoader.Load` returns as a failure (not valid YAML 1.2, nested deeper than 64 levels, aliases that
expand beyond 100,000 nodes or name no earlier anchor, a repeated key, a complex key, a tag outside the Core schema, a
character outside the YAML character set, a malformed later document; the message is the reason followed by
`(line L, column C)`), a text that is not exactly one document whose root is a mapping, an unknown key, a wrong or
missing schema, a value of the wrong kind, a `noassertion` that is not `error`, `warning` or `ignore`, an entry that is
not a single license term, and an exception without a `match` or a `reason`. The message names the reason.

The exception patterns are compiled with `RegexOptions.NonBacktracking`, which matches in time linear in the length of
the name, the `name@version` or the purl, so a pattern with many wildcards cannot make the evaluation time out; the
timeout of 1 second stays as a second guard (decision D73). A pattern with so many wildcards that the automaton of the
engine would be too large cannot be compiled (`NotSupportedException`) and is reported as SBM7305 when the policy is
read.

#### Dependencies

- **RuleEngine** — `Aggregate`, and `ConformanceRule.Describe` for the component name.
- **Model** — `SbomModel`, `Component`, `LicenseValue` and the `LicenseExpression` tree.
- **SbomDiagnostic** — `DiagnosticCatalog` for the exception and the diagnostics.
- **YamlLoader** (Decoration subsystem) — `Load` and the tree of `YamlNodes.cs` (see *YamlLoader Design*).
- **.NET BCL** — `File` and `Regex`.

#### Callers

- **SbomDocument** — `Check` loads the policy and evaluates it.
