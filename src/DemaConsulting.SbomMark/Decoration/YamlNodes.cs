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


namespace DemaConsulting.SbomMark.Decoration;

/// <summary>
///     A node of SbomMark's own YAML tree, which <see cref="YamlLoader"/> builds and the decoration reader
///     (<see cref="DecorationFileReader"/>) and the license policy of the Conformance subsystem read.
/// </summary>
/// <remarks>
///     The tree is the validated representation of a YAML document: only scalars, mappings and sequences exist, every
///     scalar is a string, and no type of the YAML library appears in it, so the readers depend on SbomMark types only.
///     Positions are 1-based. Mutable only inside the reader that owns the tree (the decoration reader substitutes
///     variables in scalar values).
/// </remarks>
internal abstract class YamlNode
{
    /// <summary>
    ///     Gets or sets the line in the source (1-based).
    /// </summary>
    public int Line { get; set; }

    /// <summary>
    ///     Gets or sets the column in the source (1-based).
    /// </summary>
    public int Column { get; set; }
}

/// <summary>
///     A scalar node: always a string, whatever its YAML style.
/// </summary>
internal sealed class YamlScalarNode : YamlNode
{
    /// <summary>
    ///     Gets or sets the text of the scalar.
    /// </summary>
    public string Value { get; set; } = string.Empty;

    /// <summary>
    ///     Gets or sets whether the scalar was written in the plain style (no quotes, no block indicator).
    /// </summary>
    public bool IsPlain { get; set; }
}

/// <summary>
///     A mapping node: the entries in file order, with unique keys (the loader refuses or reports a repeated key).
/// </summary>
internal sealed class YamlMappingNode : YamlNode
{
    /// <summary>
    ///     Gets the entries in file order.
    /// </summary>
    public List<KeyValuePair<YamlScalarNode, YamlNode>> Entries { get; } = [];

    /// <summary>
    ///     Finds the value of a key.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <returns>The value, or null when the mapping has no such key.</returns>
    public YamlNode? Find(string key) =>
        Entries.FirstOrDefault(e => string.Equals(e.Key.Value, key, StringComparison.Ordinal)).Value;
}

/// <summary>
///     A sequence node.
/// </summary>
internal sealed class YamlSequenceNode : YamlNode
{
    /// <summary>
    ///     Gets the items in file order.
    /// </summary>
    public List<YamlNode> Items { get; } = [];
}
