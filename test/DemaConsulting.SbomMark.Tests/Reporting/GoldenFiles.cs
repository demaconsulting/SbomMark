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

using DemaConsulting.SbomMark.Tests.Corpus;

namespace DemaConsulting.SbomMark.Tests.Reporting;

/// <summary>
///     Compares generated Markdown with the golden files under <c>Fixtures/Reports</c>.
/// </summary>
/// <remarks>
///     Set the environment variable <c>SBOMMARK_UPDATE_GOLDEN</c> to <c>1</c> to rewrite the golden files in the
///     source tree from the actual output, then review the difference before committing it.
/// </remarks>
internal static class GoldenFiles
{
    /// <summary>
    ///     The environment variable that switches the helper to rewriting the golden files.
    /// </summary>
    private const string UpdateVariable = "SBOMMARK_UPDATE_GOLDEN";

    /// <summary>
    ///     Reads a golden file with LF line endings.
    /// </summary>
    /// <param name="name">The file name under <c>Fixtures/Reports</c>.</param>
    /// <returns>The golden text.</returns>
    public static string Read(string name) =>
        File.ReadAllText(TestSupport.Fixture("Reports", name)).Replace("\r\n", "\n");

    /// <summary>
    ///     Asserts that the actual text equals the golden file, or rewrites the golden file in update mode.
    /// </summary>
    /// <param name="name">The file name under <c>Fixtures/Reports</c>.</param>
    /// <param name="actual">The actual text.</param>
    public static void AssertMatches(string name, string actual)
    {
        if (Environment.GetEnvironmentVariable(UpdateVariable) == "1")
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory != null && !File.Exists(Path.Combine(directory.FullName, "DemaConsulting.SbomMark.Tests.csproj")))
            {
                directory = directory.Parent;
            }

            Assert.NotNull(directory);
            var folder = Path.Combine(directory.FullName, "Fixtures", "Reports");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, name), actual, new System.Text.UTF8Encoding(false));
            return;
        }

        Assert.Equal(Read(name), actual);
    }
}
