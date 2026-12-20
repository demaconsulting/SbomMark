### LicenseExpression

#### Verification Approach

`LicenseExpression` is verified with unit tests defined in `LicenseExpressionTests.cs`, which cover both
`LicenseExpression` and `LicenseValue`. The tests parse expression text and inspect the resulting tree, its canonical
text and its classification properties. The identifiers are validated against the real embedded SPDX License List of
the SpdxLicenseList unit, so the tests also confirm the integration with the list; no mocking or test doubles are
required.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- Operator precedence builds the correct tree (`AND` binds tighter than `OR`).
- Unknown identifiers, unknown exceptions, unbalanced parentheses, missing operands and empty text are rejected, and
  `Parse` throws `FormatException` for invalid text.
- `LicenseRef-`, `DocumentRef-...:LicenseRef-`, `WITH` and `+` are accepted and kept in the canonical text.
- The canonical text uses the identifier spelling of the list, uppercase operators and only the parentheses that
  precedence needs.
- NOASSERTION and NONE are distinct license values, and values compare by their canonical text.

#### Test Scenarios

**LicenseExpression_Parse_CompoundWithPrecedence_BuildsTree**: `MIT OR Apache-2.0 AND BSD-3-Clause` is parsed; the
root is an `OR` node with `MIT` on the left and an `AND` node on the right, and the expression is compound. This
scenario is tested by `LicenseExpression_Parse_CompoundWithPrecedence_BuildsTree`.

**LicenseExpression_Parse_UnknownId_Fails**: `MIT OR Not-A-License` is parsed with `TryParse`; the parse fails, the
expression is null, and the error names `Not-A-License`. This scenario is tested by
`LicenseExpression_Parse_UnknownId_Fails`.

**LicenseExpression_Parse_SyntaxErrors_Fail**: A missing closing parenthesis, a trailing `AND`, blank text and an
unknown exception after `WITH` all fail `TryParse`, and `Parse` throws `FormatException` for a leading `AND`. This
scenario is tested by `LicenseExpression_Parse_SyntaxErrors_Fail`.

**LicenseExpression_Parse_LicenseRefAndWith_Accepted**: An expression with a local `LicenseRef-`, a `WITH` exception,
a `DocumentRef-x:LicenseRef-y` reference and `Apache-2.0+` is parsed; its canonical text equals the input,
`GetLicenseRefs` returns only `LicenseRef-Custom`, a single `LicenseRef-Custom` is a single license reference, and
`Apache-2.0+` is not a single listed identifier. This scenario is tested by
`LicenseExpression_Parse_LicenseRefAndWith_Accepted`.

**LicenseExpression_ToString_LowercaseId_CanonicalCasing**: `mit or apache-2.0 and bsd-3-clause` is parsed; the
canonical text is `MIT OR Apache-2.0 AND BSD-3-Clause`. This scenario is tested by
`LicenseExpression_ToString_LowercaseId_CanonicalCasing`.

**LicenseExpression_ToString_NestedOr_KeepsNeededParentheses**: `(MIT OR Apache-2.0) AND BSD-3-Clause` keeps its
parentheses in the canonical text, while `((MIT))` renders as `MIT` and is a single listed identifier. This scenario
is tested by `LicenseExpression_ToString_NestedOr_KeepsNeededParentheses`.

**LicenseValue_Parse_NoAssertionAndNone_Distinct**: `NOASSERTION`, `none` and `MIT` are parsed as license values;
their kinds are `NoAssertion`, `None` and `Expression`, the NONE value renders as `NONE`, the NOASSERTION and NONE
values are not equal, and the values of `mit` and `MIT` are equal. This scenario is tested by
`LicenseValue_Parse_NoAssertionAndNone_Distinct`.

**LicenseExpression_TryParse_NestedBeyondLimit_Fails**: `MIT` in 64 levels of parentheses parses and renders as `MIT`;
in 65 levels, and in 20,000 levels, it is refused as invalid with a message that names the limit of 64, without
overflowing the stack of the parser. This scenario is tested by `LicenseExpression_TryParse_NestedBeyondLimit_Fails`.

**LicenseExpression_ToString_LongChain_RendersEveryTerm**: A chain of 30,000 terms joined by OR and a chain of 30,000
license references joined by AND are parsed, and 30,000 copies of `MIT` are joined by `Join`; each renders as its input
text in the order of its terms, and the 30,000 references are listed, the first one first, without overflowing the
stack. This scenario is tested by `LicenseExpression_ToString_LongChain_RendersEveryTerm`.
