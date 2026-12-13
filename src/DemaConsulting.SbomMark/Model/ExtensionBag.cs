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


namespace DemaConsulting.SbomMark.Model;

/// <summary>
///     The data of a loaded element that the neutral model has no field for, kept so that a save in the same format
///     family can restore it (decision D21).
/// </summary>
/// <remarks>
///     <para>
///         A bag belongs to one element (the document, a component, a file or an extracted license), so removing the
///         element drops its bag. Each member is one JSON value of the source format, kept as compact JSON text under
///         the member name of the format (for example <c>pedigree</c> or <c>annotations</c>); a member that is only
///         partly unmapped, such as the <c>properties</c> of a component, holds the JSON array of the unmapped items.
///         The text is neutral: only the Formats subsystem interprets it, with its own JSON types, and the revision
///         digest canonicalizes it (see <see cref="RevisionDigest"/>).
///     </para>
///     <para>
///         The bag remembers the format family it came from; a writer of another family ignores it, because the data
///         is expressed in the vocabulary of the source format. Not thread-safe.
///     </para>
/// </remarks>
/// <param name="family">The format family of the source, which can restore the members.</param>
internal sealed class ExtensionBag(FormatFamily family)
{
    /// <summary>
    ///     Gets the format family of the source.
    /// </summary>
    public FormatFamily Family { get; } = family;

    /// <summary>
    ///     Gets the members by name in ordinal order; each value is compact JSON text.
    /// </summary>
    public SortedDictionary<string, string> Members { get; } = [with(StringComparer.Ordinal)];

    /// <summary>
    ///     Gets whether the bag holds no member.
    /// </summary>
    public bool IsEmpty => Members.Count == 0;

    /// <summary>
    ///     Sets a member.
    /// </summary>
    /// <param name="name">The member name.</param>
    /// <param name="json">The compact JSON text of the value.</param>
    public void Set(string name, string json) => Members[name] = json;

    /// <summary>
    ///     Creates a deep copy of the bag.
    /// </summary>
    /// <returns>The copy.</returns>
    public ExtensionBag Clone()
    {
        var copy = new ExtensionBag(Family);
        foreach (var member in Members)
        {
            copy.Members[member.Key] = member.Value;
        }

        return copy;
    }
}
