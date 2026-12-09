### JsonOutput

#### Verification Approach

`JsonOutput` is verified with unit tests defined in `JsonOutputTests.cs`. The tests call `Normalize` with literal JSON
text and `Write` with an in-memory `MemoryStream`, and compare the resulting bytes with the expected text. No mocking
or test doubles are required.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- CRLF and lone CR line endings become LF, and the output has no carriage return byte.
- The output ends with exactly one newline, whether the input had none or several.
- The output is UTF-8 without a byte order mark, non-ASCII characters are encoded as UTF-8, and `Write` leaves the
  stream open.

#### Test Scenarios

**JsonOutput_Normalize_CrLf_BecomesLf**: Text with CRLF and lone CR line endings is normalized; the result is the same
text with LF line endings and contains no carriage return byte. This scenario is tested by
`JsonOutput_Normalize_CrLf_BecomesLf`.

**JsonOutput_Normalize_NoTrailingNewline_AddsOne**: `{}` without a final newline and `{}` with three final newlines
are normalized; both give `{}` followed by one newline. This scenario is tested by
`JsonOutput_Normalize_NoTrailingNewline_AddsOne`.

**JsonOutput_Normalize_Output_HasNoBom**: JSON text with the non-ASCII name `Zürich` is written to a memory stream with
`Write`; the first byte is `{` (no byte order mark), the bytes decode as UTF-8 to the text plus one newline, and the
stream can still be written. This scenario is tested by `JsonOutput_Normalize_Output_HasNoBom`.
