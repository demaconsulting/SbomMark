### LicenseExpression

![Model Structure](ModelView.svg)

#### Purpose

`LicenseExpression` parses, validates and renders SPDX license expressions (SPDX 2.3 Annex D) and holds the license
values of the model. Both formats carry SPDX license expressions, and an invalid expression makes an SBOM invalid, so
every expression is parsed and validated against the embedded SPDX License List before it enters the model. The tree
lets the writers tell a single listed identifier, a single `LicenseRef-` and a compound expression apart (CycloneDX
writes each differently), and lets the designed conformance checks evaluate `OR` (any branch passes) and `AND` (all
branches must pass).

The unit consists of two files:

- `LicenseExpression.cs`: the `LicenseOperator` enumeration, the abstract `LicenseExpression` with its private
  recursive-descent `Parser`, and the node classes `LicenseIdExpression`, `LicenseRefExpression`, `WithExpression` and
  `CompoundExpression`;
- `LicenseValue.cs`: the `LicenseValueKind` enumeration and `LicenseValue`.

#### Data Model

**LicenseExpression** (abstract, immutable and thread-safe):

- `LicenseRefPrefix`: `const string` — `LicenseRef-`.
- `DocumentRefPrefix`: `const string` — `DocumentRef-`.
- `IsSingleListedId`: `bool` — true for a single listed identifier without `+` and without an exception.
- `IsSingleLicenseRef`: `bool` — true for a single local `LicenseRef-` (without a document reference).
- `IsCompound`: `bool` (derived) — true when the expression is neither of the two above.
- `Precedence`: `int` — the binding strength used for rendering: 4 for identifiers and references, 3 for `WITH`, 2 for
  `AND` and 1 for `OR`.

**LicenseIdExpression**: `Id` (`string`, the canonical identifier from the list) and `OrLater` (`bool`, true when `+`
follows the identifier).

**LicenseRefExpression**: `DocumentRef` (`string?`, the `DocumentRef-` qualifier, or null for a local reference) and
`LicenseRef` (`string`).

**WithExpression**: `License` (`LicenseExpression`, an identifier or a reference) and `ExceptionId` (`string`, the
canonical exception identifier).

**CompoundExpression**: `Operator` (`LicenseOperator`: `And`, `Or`), `Left` and `Right` (`LicenseExpression`).

**LicenseValue** (immutable and thread-safe):

- `Kind`: `LicenseValueKind` — `NoAssertion` (no determination was made), `None` (there is no license) or
  `Expression`. NOASSERTION and NONE mean different things and are kept apart.
- `Expression`: `LicenseExpression?` — the expression when `Kind` is `Expression`; otherwise null.
- `IsExpression`: `bool` (derived) — true when `Kind` is `Expression`.
- `NoAssertion`, `None`: `LicenseValue` — the two shared keyword instances.
- `NoAssertionText`, `NoneText`: `const string` — `NOASSERTION` and `NONE`.

Two license values are equal when their canonical texts are equal (ordinal comparison); the hash code follows the same
rule.

#### Key Methods

**LicenseExpression.TryParse**: Parses and validates an expression.

- *Parameters*: `string? text` — the expression text; `out LicenseExpression? expression`; `out string? error`.
- *Returns*: `bool` — true when the text is a valid expression whose identifiers are on the list.
- *Preconditions*: None.
- *Postconditions*: On true, `expression` is the tree and `error` is null; on false, `expression` is null and `error`
  describes the problem.

The text is split into words, with whitespace and parentheses ending a word and each parenthesis being a token of its
own. A recursive-descent parser then applies the grammar `or := and ("OR" and)*`, `and := with ("AND" with)*`,
`with := simple ["WITH" exception] | "(" or ")"` and `simple := id ["+"] | LicenseRef-x | DocumentRef-y:LicenseRef-x`,
so `WITH` binds tighter than `AND`, and `AND` tighter than `OR`; operators of the same kind associate to the left.
Tokens left over after the whole expression are an error.

- Operators match in any letter case.
- A word that starts with `DocumentRef-` and has a colon is a qualified license reference; both parts must be the
  prefix followed by a non-empty id string of letters, digits, `.` and `-`.
- A word that starts with `LicenseRef-` is a local license reference with the same id string rule.
- Any other word is looked up in the SPDX License List case-insensitively, after removing a trailing `+`; the node
  keeps the canonical spelling. Deprecated identifiers that themselves end in `+` (for example `GPL-2.0+`) are accepted
  as the listed identifier without the *or later* flag.
- The word after `WITH` must be a listed exception identifier and is stored in its canonical spelling. A parenthesized
  expression cannot take an exception.

**LicenseExpression.Parse**: Calls `TryParse` and returns the tree.

- *Parameters*: `string text`.
- *Returns*: `LicenseExpression`.
- *Preconditions*: None.
- *Postconditions*: The returned tree is valid.

**ToString** (each node): Returns the canonical text: canonical identifiers, uppercase operators, `+` directly after an
identifier, `{license} WITH {exception}`, and `{DocumentRef}:{LicenseRef}`. A compound expression puts parentheses
around an operand only when the operand binds less tightly than the operator, so needed parentheses are kept and
redundant ones disappear.

**GetLicenseRefs**: Returns the local `LicenseRef-` identifiers that the expression uses.

- *Parameters*: None.
- *Returns*: `IEnumerable<string>` — the references without a document qualifier, distinct, in order of appearance
  (depth first, left to right).
- *Preconditions*: None.
- *Postconditions*: The expression is unchanged.

**LicenseValue.TryParse**: Parses a license value.

- *Parameters*: `string? text`; `out LicenseValue value`; `out string? error`.
- *Returns*: `bool` — true when the text is valid.
- *Preconditions*: None.
- *Postconditions*: On true, `value` is the parsed value; on false, `value` is `NoAssertion` and `error` describes the
  problem.

The text is trimmed; the keywords `NOASSERTION` and `NONE` are recognized in any letter case before the expression
grammar is applied.

**LicenseValue.Parse**: Calls `TryParse` and returns the value.

**LicenseValue.Of**: Wraps a parsed expression in a value of kind `Expression`.

**LicenseValue.ToString**: Returns `NOASSERTION`, `NONE` or the canonical expression text.

#### Error Handling

`LicenseExpression.TryParse` and `LicenseValue.TryParse` do not throw: they catch the internal `FormatException` of the
parser and return false with a message. The messages name the problem: an empty expression, an unexpected token, a
missing closing parenthesis, an expression that ends where a part is expected, a word that is not an SPDX license
identifier, a word after `WITH` that is not an SPDX license exception identifier, or an invalid `LicenseRef-` or
`DocumentRef-` reference.

`LicenseExpression.Parse` and `LicenseValue.Parse` throw `FormatException` with the same message. `LicenseValue.Of`
throws `ArgumentNullException` for a null expression. The readers turn an invalid license of a loaded document into
NOASSERTION with SBM1104 (see *Formats Design*).

Hostile expressions are bounded so that no expression can end the process (decision D73). The parser counts the open
parentheses and refuses an expression nested deeper than `MaxNestingDepth` (64 levels, the nesting limit of SbomMark's
JSON and YAML inputs) with a message that names the limit, before it descends into the next level. A chain of one
operator (`A OR B OR C ...`) is collected into a list and built by `Join` as a balanced tree, so a chain of n terms is
log2(n) levels deep and the recursive walks over the tree (`ToString`, `GetLicenseRefs`, the license policy, the
CycloneDX writer) stay shallow for any number of terms. Because operands of one operator are never parenthesized, the
canonical text of a balanced tree is the text of the chain. The CycloneDX reader joins a list of licenses with `Join`
too.

#### Dependencies

- **SpdxLicenseList** — `TryGetLicense` and `TryGetException` validate the identifiers and give their canonical
  spelling.
- **.NET BCL** — `StringBuilder` and LINQ.

#### Callers

- **SbomModel** — the license fields of `Component` and `FileEntry` are `LicenseValue`.
- **Formats** — `FormatText.ReadLicense` parses the licenses of loaded documents; `CycloneDxReader` turns named
  licenses into `LicenseRef-` references and joins several license entries with `AND`; `CycloneDxWriter` chooses the
  license form from `IsSingleListedId`, `IsSingleLicenseRef` and `GetLicenseRefs`; `SpdxWriter` derives the names of
  extracted licenses from the `LicenseRef-` prefix (see *Formats Design*).
- **Api** — `ComponentInfo` reports the concluded license when it is an expression, else the declared one, as text
  (see *Api Design*).
