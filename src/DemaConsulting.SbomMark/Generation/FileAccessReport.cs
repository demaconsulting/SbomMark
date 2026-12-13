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

namespace DemaConsulting.SbomMark.Generation;

/// <summary>
///     Collects, for one generation run, the folders that were read with reduced file-access guarantees because their
///     file system is not classified as local (a network share, a FUSE file system, the overlay file system of a
///     container), and reports them as one information diagnostic (SBM3018).
/// </summary>
/// <remarks>
///     Thread-safe. The report is created by the generation engine and passed to <see cref="ConfinedFiles"/>; it stays
///     empty on <c>netstandard2.0</c>, which has no scope to reduce.
/// </remarks>
internal sealed class FileAccessReport
{
    /// <summary>
    ///     The folders in ordinal order.
    /// </summary>
    private readonly SortedSet<string> _roots = [with(StringComparer.Ordinal)];

    /// <summary>
    ///     Records a folder that was read with reduced guarantees.
    /// </summary>
    /// <param name="root">The folder.</param>
    public void Add(string root)
    {
        lock (_roots)
        {
            _roots.Add(root);
        }
    }

    /// <summary>
    ///     Adds the one information diagnostic of the run when any folder was read with reduced guarantees.
    /// </summary>
    /// <param name="diagnostics">The diagnostics that receive SBM3018.</param>
    public void Report(DiagnosticList diagnostics)
    {
        lock (_roots)
        {
            // The list aggregates the occurrences into one diagnostic that counts the folders and names a few
            foreach (var root in _roots)
            {
                diagnostics.Add("SBM3018", root);
            }
        }
    }
}
