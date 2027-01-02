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
///     The BSI TR-03183-2 classification of a component or file (decision D22).
/// </summary>
/// <remarks>
///     Each value is null when it is unknown; the CycloneDX writer writes the <c>bsi:component:*</c> properties only
///     for known values.
/// </remarks>
internal sealed class BsiClass
{
    /// <summary>
    ///     Gets or sets whether the element is executable, or null when unknown.
    /// </summary>
    public bool? Executable { get; set; }

    /// <summary>
    ///     Gets or sets whether the element is an archive, or null when unknown.
    /// </summary>
    public bool? Archive { get; set; }

    /// <summary>
    ///     Gets or sets whether the element is a structured archive (an archive with a defined manifest), or null when
    ///     unknown.
    /// </summary>
    public bool? Structured { get; set; }
}

/// <summary>
///     The deployable form of a component: where it can be downloaded and its hashes (BSI TR-03183-2).
/// </summary>
internal sealed class DistributionRef
{
    /// <summary>
    ///     Gets or sets the download address, or null when it cannot be derived.
    /// </summary>
    public string? Url { get; set; }

    /// <summary>
    ///     Gets the hashes of the deployable form.
    /// </summary>
    public ContentHashes Hashes { get; } = [];
}

/// <summary>
///     A license that is not on the SPDX License List and is referenced as <c>LicenseRef-</c>, or the text of a listed
///     license (see <see cref="SbomModel.ExtractedLicenses"/> for the three shapes of an entry).
/// </summary>
internal sealed class ExtractedLicense
{
    /// <summary>
    ///     Gets or sets the license reference, starting with <c>LicenseRef-</c>; the entry of the text that a component
    ///     has of a listed SPDX license (<see cref="SbomModel.LicenseTextEntryId"/>, decision D84); or a listed SPDX
    ///     license identifier, the text of SbomMark 0.4.0 for a whole identifier that belongs to no component
    ///     (decision D77).
    /// </summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>
    ///     Gets or sets the human-readable license name, or null when unknown.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    ///     Gets or sets the actual license text, or null when the source did not provide it.
    /// </summary>
    public string? Text { get; set; }

    /// <summary>
    ///     Gets the addresses where the license is published.
    /// </summary>
    public List<string> SeeAlso { get; } = [];

    /// <summary>
    ///     Gets or sets the data of the loaded source entry that the model has no field for, or null (decision D21).
    /// </summary>
    public ExtensionBag? Extensions { get; set; }
}
