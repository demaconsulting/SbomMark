// Copyright (c) DEMA Consulting
// 
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
// 
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
// 
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.


using System.Text;

namespace DemaConsulting.SbomMark.Decoration;

/// <summary>
///     Strips an RTF document to plain text, for a license text or a copyright file that a package ships as
///     <c>COPYING.rtf</c>.
/// </summary>
/// <remarks>
///     <para>
///         The converter keeps the visible text and drops the formatting: the paragraph ends (<c>\par</c>, <c>\line</c>)
///         become line feeds, the escapes <c>\\</c>, <c>\{</c>, <c>\}</c>, <c>\'hh</c> (Windows-1252) and
///         <c>\uN</c> (a signed 16-bit code unit, followed by the fallback characters that <c>\ucN</c> announces and
///         that are skipped) become their characters, and the common typographic words (<c>\emdash</c>,
///         <c>\rquote</c> and the like) become their characters. The groups that hold no document text are skipped as a
///         whole: a group that starts with <c>\*</c>, the font, color and style tables, the document information, the
///         headers and footers, pictures, objects and field instructions. The data that <c>\bin N</c> announces is
///         skipped by its length.
///     </para>
///     <para>
///         The converter reads hostile input safely: it is one iterative loop over the bytes with an explicit group
///         stack, so no nesting can overflow the call stack; nesting deeper than <see cref="MaxDepth"/> groups, a
///         group that is not closed and a closing brace without a group are rejected with a message, never an
///         exception; the input is limited by the caller (the package text files read at most 4 MiB), and the text is
///         never longer than the input because every character comes from at least one byte of it. Stateless and
///         thread-safe.
///     </para>
/// </remarks>
internal static class RtfText
{
    /// <summary>
    ///     The deepest nesting of groups that is accepted (decision D71 limits nested input the same way).
    /// </summary>
    public const int MaxDepth = 64;

    /// <summary>
    ///     The control words that start a group whose content is not document text.
    /// </summary>
    private static readonly HashSet<string> SkippedDestinations = new(StringComparer.Ordinal)
    {
        "fonttbl", "colortbl", "stylesheet", "info", "pict", "object", "header", "headerl", "headerr", "headerf",
        "footer", "footerl", "footerr", "footerf", "footnote", "annotation", "fldinst", "listtable",
        "listoverridetable", "rsidtbl", "generator", "themedata", "datastore", "xmlnstbl", "latentstyles",
        "colorschememapping", "revtbl", "filetbl", "template", "bkmkstart", "bkmkend", "nonshppict", "shpinst",
        "private", "pgptbl", "mmathPr", "wgrffmtfilter", "userprops", "falt", "panose", "fontemb", "fontfile",
    };

    /// <summary>
    ///     The characters of the Windows-1252 code page from 0x80 to 0x9F; the other bytes map to themselves.
    /// </summary>
    private static readonly char[] Windows1252High =
    [
        '\u20AC', '\u0081', '\u201A', '\u0192', '\u201E', '\u2026', '\u2020', '\u2021', '\u02C6', '\u2030', '\u0160',
        '\u2039', '\u0152', '\u008D', '\u017D', '\u008F', '\u0090', '\u2018', '\u2019', '\u201C', '\u201D', '\u2022',
        '\u2013', '\u2014', '\u02DC', '\u2122', '\u0161', '\u203A', '\u0153', '\u009D', '\u017E', '\u0178',
    ];

    /// <summary>
    ///     Checks whether bytes start like an RTF document: optional white space or a UTF-8 byte order mark, then
    ///     <c>{\rtf</c>.
    /// </summary>
    /// <param name="content">The bytes of the file.</param>
    /// <returns>True when the file is RTF, whatever its name.</returns>
    public static bool IsRtf(ReadOnlySpan<byte> content)
    {
        var i = 0;
        if (content.Length >= 3 && content[0] == 0xEF && content[1] == 0xBB && content[2] == 0xBF)
        {
            i = 3;
        }

        while (i < content.Length && content[i] is (byte)' ' or (byte)'\t' or (byte)'\r' or (byte)'\n')
        {
            i++;
        }

        return content.Length - i >= 5 && content.Slice(i, 5).SequenceEqual("{\\rtf"u8);
    }

    /// <summary>
    ///     Converts an RTF document to plain text.
    /// </summary>
    /// <param name="rtf">The RTF bytes.</param>
    /// <param name="text">The text, with LF line ends, when the conversion succeeds; otherwise empty.</param>
    /// <param name="problem">Why the document cannot be read, or null.</param>
    /// <returns>True when the document was converted; false with <paramref name="problem"/> set otherwise.</returns>
    public static bool TryConvert(ReadOnlySpan<byte> rtf, out string text, out string? problem)
    {
        text = string.Empty;
        var converter = new Converter(rtf);
        problem = converter.Run();
        if (problem != null)
        {
            return false;
        }

        text = converter.Result();
        return true;
    }

    /// <summary>
    ///     Converts an RTF document, given as text whose characters are the bytes, to plain text.
    /// </summary>
    /// <param name="rtf">The RTF text; a character above 0xFF counts as a question mark.</param>
    /// <param name="text">The text, with LF line ends, when the conversion succeeds; otherwise empty.</param>
    /// <param name="problem">Why the document cannot be read, or null.</param>
    /// <returns>True when the document was converted; false with <paramref name="problem"/> set otherwise.</returns>
    public static bool TryConvert(string rtf, out string text, out string? problem) =>
        TryConvert(Encoding.Latin1.GetBytes(rtf), out text, out problem);

    /// <summary>
    ///     The state of a group: what is skipped and how many fallback characters follow a Unicode escape.
    /// </summary>
    /// <param name="Skip">True while the content of a skipped destination is read.</param>
    /// <param name="UnicodeSkip">The number of fallback characters after <c>\uN</c> (<c>\ucN</c>, default 1).</param>
    private readonly record struct GroupState(bool Skip, int UnicodeSkip);

    /// <summary>
    ///     One conversion: the cursor, the group stack and the output.
    /// </summary>
    /// <param name="input">The RTF bytes.</param>
    private ref struct Converter(ReadOnlySpan<byte> input)
    {
        private readonly ReadOnlySpan<byte> _input = input;
        private readonly StringBuilder _output = new();
        private readonly Stack<GroupState> _stack = new();
        private GroupState _state = new(false, 1);
        private int _position;
        private int _pendingFallback;
        private bool _atGroupStart;
        private bool _sawRoot;

        /// <summary>
        ///     Runs the conversion.
        /// </summary>
        /// <returns>The problem, or null on success.</returns>
        public string? Run()
        {
            while (_position < _input.Length)
            {
                var b = _input[_position];
                switch (b)
                {
                    case (byte)'{':
                        if (_stack.Count >= MaxDepth)
                        {
                            return $"the RTF groups are nested more than {MaxDepth} levels deep";
                        }

                        _stack.Push(_state);
                        _position++;
                        _atGroupStart = true;
                        _pendingFallback = 0;
                        _sawRoot = true;
                        continue;
                    case (byte)'}':
                        if (_stack.Count == 0)
                        {
                            return "the RTF has a closing brace without an opening one";
                        }

                        _state = _stack.Pop();
                        _position++;
                        _atGroupStart = false;
                        _pendingFallback = 0;
                        continue;
                    case (byte)'\\':
                        var problem = Control();
                        if (problem != null)
                        {
                            return problem;
                        }

                        continue;
                    case (byte)'\r' or (byte)'\n':
                        // Line ends in the source are not text
                        _position++;
                        continue;
                    default:
                        _position++;
                        _atGroupStart = false;
                        if (b >= 0x20 || b == (byte)'\t')
                        {
                            Plain(Windows1252(b));
                        }

                        continue;
                }
            }

            if (!_sawRoot)
            {
                return "the RTF has no group";
            }

            return _stack.Count > 0 ? "the RTF ends inside a group (it is truncated or a brace is missing)" : null;
        }

        /// <summary>
        ///     Gets the text, with lone surrogates replaced, trailing blanks of the lines removed and surrounding
        ///     blank lines trimmed.
        /// </summary>
        /// <returns>The text.</returns>
        public readonly string Result()
        {
            var lines = _output.ToString().Split('\n');
            var cleaned = lines.Select(line => RepairSurrogates(line).TrimEnd(' ', '\t'));
            return string.Join('\n', cleaned).Trim('\n', ' ', '\t');
        }

        /// <summary>
        ///     Reads a control word or control symbol at the cursor, which is on a backslash.
        /// </summary>
        /// <returns>The problem, or null.</returns>
        private string? Control()
        {
            if (_position + 1 >= _input.Length)
            {
                return "the RTF ends after a backslash (it is truncated)";
            }

            var next = _input[_position + 1];
            if (IsLetter(next))
            {
                ControlWord();
                return null;
            }

            _position += 2;
            switch (next)
            {
                case (byte)'\'':
                    HexEscape();
                    return null;
                case (byte)'\\' or (byte)'{' or (byte)'}':
                    _atGroupStart = false;
                    Plain((char)next);
                    return null;
                case (byte)'*':
                    // \* starts a destination that a reader that does not know it skips
                    if (_atGroupStart)
                    {
                        _state = _state with { Skip = true };
                    }

                    _atGroupStart = false;
                    return null;
                case (byte)'~':
                    _atGroupStart = false;
                    Emit(' ');
                    return null;
                case (byte)'_':
                    _atGroupStart = false;
                    Emit('-');
                    return null;
                case (byte)'\r' or (byte)'\n':
                    // A backslash before a line end is a paragraph end
                    _atGroupStart = false;
                    Emit('\n');
                    return null;
                default:
                    // \- \| \: and the other symbols hold no text
                    _atGroupStart = false;
                    return null;
            }
        }

        /// <summary>
        ///     Reads a control word, its numeric parameter and the delimiting space, and applies it.
        /// </summary>
        private void ControlWord()
        {
            var start = _position + 1;
            var i = start;
            while (i < _input.Length && IsLetter(_input[i]))
            {
                i++;
            }

            var word = Encoding.ASCII.GetString(_input.Slice(start, i - start));
            int? parameter = null;
            var negative = false;
            if (i < _input.Length && _input[i] == (byte)'-')
            {
                negative = true;
                i++;
            }

            var digits = 0;
            long value = 0;
            while (i < _input.Length && _input[i] is >= (byte)'0' and <= (byte)'9')
            {
                // The value saturates: a hostile parameter cannot overflow
                value = Math.Min(value * 10 + (_input[i] - (byte)'0'), int.MaxValue);
                digits++;
                i++;
            }

            if (digits > 0)
            {
                parameter = (int)(negative ? -value : value);
            }
            else if (negative)
            {
                // A hyphen that follows the word is text, not a parameter
                i--;
            }

            // One space after a control word belongs to it
            if (i < _input.Length && _input[i] == (byte)' ')
            {
                i++;
            }

            _position = i;
            var first = _atGroupStart;
            _atGroupStart = false;
            if (first && SkippedDestinations.Contains(word))
            {
                _state = _state with { Skip = true };
                return;
            }

            Apply(word, parameter);
        }

        /// <summary>
        ///     Applies a control word.
        /// </summary>
        /// <param name="word">The word.</param>
        /// <param name="parameter">The numeric parameter, or null.</param>
        private void Apply(string word, int? parameter)
        {
            switch (word)
            {
                case "uc":
                    _state = _state with { UnicodeSkip = Math.Clamp(parameter ?? 1, 0, 16) };
                    return;
                case "u":
                    Unicode(parameter ?? 0);
                    return;
                case "bin":
                    // Raw binary data follows; it is skipped by its length, whatever bytes it holds
                    _position = (int)Math.Min((long)_position + Math.Max(parameter ?? 0, 0), _input.Length);
                    return;
                case "par" or "line" or "sect" or "page" or "column":
                    _pendingFallback = 0;
                    Emit('\n');
                    return;
                case "tab":
                    _pendingFallback = 0;
                    Emit('\t');
                    return;
                default:
                    _pendingFallback = 0;
                    var typographic = Typographic(word);
                    if (typographic != '\0')
                    {
                        Emit(typographic);
                    }

                    return;
            }
        }

        /// <summary>
        ///     Writes the character of a <c>\uN</c> escape and starts skipping its fallback characters.
        /// </summary>
        /// <param name="number">The signed 16-bit value.</param>
        private void Unicode(int number)
        {
            var unit = (char)(ushort)number;
            _pendingFallback = 0;
            Emit(unit);
            _pendingFallback = _state.Skip ? 0 : _state.UnicodeSkip;
        }

        /// <summary>
        ///     Reads the two hexadecimal digits of a <c>\'hh</c> escape at the cursor.
        /// </summary>
        private void HexEscape()
        {
            _atGroupStart = false;
            if (_position + 1 < _input.Length && TryHex(_input[_position], out var high) &&
                TryHex(_input[_position + 1], out var low))
            {
                _position += 2;
                Plain(Windows1252((byte)((high << 4) | low)));
            }
        }

        /// <summary>
        ///     Handles a plain character: it is the fallback of a Unicode escape while some are pending, and
        ///     otherwise text.
        /// </summary>
        /// <param name="c">The character.</param>
        private void Plain(char c)
        {
            if (_pendingFallback > 0)
            {
                _pendingFallback--;
                return;
            }

            Emit(c);
        }

        /// <summary>
        ///     Writes a character unless a skipped group is being read or the text would grow beyond the input.
        /// </summary>
        /// <param name="c">The character.</param>
        private void Emit(char c)
        {
            if (!_state.Skip && _output.Length < _input.Length)
            {
                _output.Append(c);
            }
        }

        /// <summary>
        ///     Maps a byte to its Windows-1252 character.
        /// </summary>
        /// <param name="b">The byte.</param>
        /// <returns>The character.</returns>
        private static char Windows1252(byte b) => b is >= 0x80 and <= 0x9F ? Windows1252High[b - 0x80] : (char)b;

        /// <summary>
        ///     Reads one hexadecimal digit.
        /// </summary>
        /// <param name="b">The byte.</param>
        /// <param name="value">The digit value.</param>
        /// <returns>True for a digit.</returns>
        private static bool TryHex(byte b, out int value)
        {
            value = b switch
            {
                >= (byte)'0' and <= (byte)'9' => b - (byte)'0',
                >= (byte)'a' and <= (byte)'f' => b - (byte)'a' + 10,
                >= (byte)'A' and <= (byte)'F' => b - (byte)'A' + 10,
                _ => -1,
            };
            return value >= 0;
        }

        /// <summary>
        ///     Checks for an ASCII letter, the characters of a control word.
        /// </summary>
        /// <param name="b">The byte.</param>
        /// <returns>True for a letter.</returns>
        private static bool IsLetter(byte b) => b is (>= (byte)'a' and <= (byte)'z') or (>= (byte)'A' and <= (byte)'Z');

        /// <summary>
        ///     Gets the character of a typographic control word.
        /// </summary>
        /// <param name="word">The control word.</param>
        /// <returns>The character, or NUL when the word is not one of them.</returns>
        private static char Typographic(string word) => word switch
        {
            "emdash" => '\u2014',
            "endash" => '\u2013',
            "lquote" => '\u2018',
            "rquote" => '\u2019',
            "ldblquote" => '\u201C',
            "rdblquote" => '\u201D',
            "bullet" => '\u2022',
            "enspace" or "emspace" or "qmspace" => ' ',
            _ => '\0',
        };

        /// <summary>
        ///     Replaces a surrogate that has no partner with the replacement character, so that the text is valid.
        /// </summary>
        /// <param name="line">The line.</param>
        /// <returns>The repaired line.</returns>
        private static string RepairSurrogates(string line)
        {
            if (!line.Any(char.IsSurrogate))
            {
                return line;
            }

            var repaired = new StringBuilder(line.Length);
            var index = 0;
            while (index < line.Length)
            {
                var pair = char.IsHighSurrogate(line[index]) && index + 1 < line.Length && char.IsLowSurrogate(line[index + 1]);
                if (pair)
                {
                    repaired.Append(line[index]).Append(line[index + 1]);
                    index += 2;
                }
                else
                {
                    repaired.Append(char.IsSurrogate(line[index]) ? '\uFFFD' : line[index]);
                    index++;
                }
            }

            return repaired.ToString();
        }
    }
}
