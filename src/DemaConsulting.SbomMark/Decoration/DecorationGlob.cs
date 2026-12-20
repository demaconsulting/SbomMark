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
using System.Text.RegularExpressions;

namespace DemaConsulting.SbomMark.Decoration;

/// <summary>
///     Matches payload paths and component names against the glob patterns of a decoration file.
/// </summary>
/// <remarks>
///     <para>
///         The patterns are case-sensitive and use <c>/</c> separators: <c>*</c> matches any run of characters except
///         <c>/</c>, <c>?</c> matches one character except <c>/</c>, <c>**</c> matches any run of characters including
///         <c>/</c>, and <c>**/</c> also matches nothing, so <c>**/x</c> matches <c>x</c>. All other characters match
///         themselves. A pattern is matched in time linear in the length of the text, whatever its wildcards.
///         Stateless and thread-safe.
///     </para>
/// </remarks>
internal static class DecorationGlob
{
    /// <summary>
    ///     Checks whether a text matches a glob pattern.
    /// </summary>
    /// <param name="pattern">The pattern.</param>
    /// <param name="text">The path or name.</param>
    /// <returns>True when the whole text matches.</returns>
    public static bool IsMatch(string pattern, string text) => ToRegex(pattern).IsMatch(text);

    /// <summary>
    ///     Checks whether a glob pattern can be compiled: a pattern with hundreds of wildcards makes an automaton larger
    ///     than the non-backtracking engine accepts.
    /// </summary>
    /// <remarks>
    ///     The decoration validator calls it for every glob, so that such a pattern is an invalid value of the file
    ///     (SBM4009) with its position, never a failure of the application (decision D73).
    /// </remarks>
    /// <param name="pattern">The pattern.</param>
    /// <returns>True when <see cref="ToRegex"/> compiles the pattern.</returns>
    public static bool IsSupported(string pattern)
    {
        try
        {
            _ = ToRegex(pattern);
            return true;
        }
        catch (NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>
    ///     Translates a glob pattern into an anchored, culture-invariant regular expression.
    /// </summary>
    /// <param name="pattern">The pattern.</param>
    /// <returns>The expression, to be reused for many texts.</returns>
    /// <exception cref="NotSupportedException">
    ///     Thrown when the pattern is too complex for the non-backtracking engine (see <see cref="IsSupported"/>).
    /// </exception>
    public static Regex ToRegex(string pattern)
    {
        var expression = new StringBuilder("^");
        var i = 0;
        while (i < pattern.Length)
        {
            var c = pattern[i];
            if (c == '*' && i + 1 < pattern.Length && pattern[i + 1] == '*')
            {
                var followedBySlash = i + 2 < pattern.Length && pattern[i + 2] == '/';
                expression.Append(followedBySlash ? "(?:.*/)?" : ".*");
                i += followedBySlash ? 3 : 2;
                continue;
            }

            expression.Append(c switch
            {
                '*' => "[^/]*",
                '?' => "[^/]",
                _ => Regex.Escape(c.ToString()),
            });
            i++;
        }

        // The non-backtracking engine matches in time linear in the text, so a pattern with many wildcards (for example
        // *a*a*a*a*b) cannot make the match explode against a long name; the timeout stays as a second guard
        expression.Append('$');
        return new Regex(
            expression.ToString(),
            RegexOptions.CultureInvariant | RegexOptions.Singleline | RegexOptions.NonBacktracking,
            TimeSpan.FromSeconds(5));
    }
}
