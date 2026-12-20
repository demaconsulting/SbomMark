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

namespace DemaConsulting.SbomMark.Fuzz.Targets;

/// <summary>
///     A scratch folder for one execution of a target whose SbomMark entry point reads files, not memory.
/// </summary>
/// <remarks>
///     <para>
///         Every execution gets a fresh folder that is deleted when it ends, so no state is carried from one input to
///         the next and an input reproduces the same result in every mode. The folder is under the folder that the
///         <c>SBOMMARK_FUZZ_SCRATCH</c> environment variable names (the fuzz script names a memory-backed folder on
///         Linux, which keeps the file operations of a fuzz run cheap) and under the temporary folder otherwise.
///     </para>
///     <para>
///         Only fixed names chosen by the harness are written, joined with <see cref="Path.Join(string, string)"/>; no
///         part of a fuzz input becomes a path.
///     </para>
/// </remarks>
internal sealed class FuzzScratch : IDisposable
{
    /// <summary>
    ///     The number of scratch folders that this process created, which keeps their names unique.
    /// </summary>
    private static int _counter;

    /// <summary>
    ///     The environment variable that names the folder that holds the scratch folders, instead of the temporary
    ///     folder; <c>run-fuzz.ps1</c> sets it to the memory-backed <c>/dev/shm</c> on Linux.
    /// </summary>
    internal const string ScratchVariable = "SBOMMARK_FUZZ_SCRATCH";

    /// <summary>
    ///     Initializes a new instance of the <see cref="FuzzScratch"/> class and creates its folder.
    /// </summary>
    public FuzzScratch()
    {
        var baseFolder = Environment.GetEnvironmentVariable(ScratchVariable) is { Length: > 0 } configured ? configured : Path.GetTempPath();
        var number = NextNumber();
        Root = Path.Join(baseFolder, $"sbommark-fuzz-{Environment.ProcessId}-{number}");
        Directory.CreateDirectory(Root);
    }

    /// <summary>
    ///     Gets the full path of the scratch folder.
    /// </summary>
    public string Root { get; }

    /// <summary>
    ///     Gets the next number of a scratch folder of this process. The counter is process-wide, so scratch folders
    ///     created in parallel (the replay tests) never share a name.
    /// </summary>
    /// <returns>The number, unique in this process.</returns>
    private static int NextNumber() => Interlocked.Increment(ref _counter);

    /// <summary>
    ///     Writes bytes to a file of the scratch folder, creating its folders.
    /// </summary>
    /// <param name="relativePath">The fixed relative path, with <c>/</c> separators.</param>
    /// <param name="data">The content.</param>
    /// <returns>The full path of the file.</returns>
    public string Write(string relativePath, ReadOnlySpan<byte> data)
    {
        var path = Path.Join(Root, relativePath.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var file = File.Create(path);
        file.Write(data);
        return path;
    }

    /// <summary>
    ///     Writes text as UTF-8 without a byte order mark to a file of the scratch folder, creating its folders.
    /// </summary>
    /// <param name="relativePath">The fixed relative path, with <c>/</c> separators.</param>
    /// <param name="text">The content.</param>
    /// <returns>The full path of the file.</returns>
    public string Write(string relativePath, string text) => Write(relativePath, Encoding.UTF8.GetBytes(text));

    /// <summary>
    ///     Gets the full path of a folder of the scratch folder, creating it.
    /// </summary>
    /// <param name="relativePath">The fixed relative path, with <c>/</c> separators.</param>
    /// <returns>The full path of the folder.</returns>
    public string Folder(string relativePath)
    {
        var path = Path.Join(Root, relativePath.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(path);
        return path;
    }

    /// <summary>
    ///     Deletes the scratch folder. A file that the system still holds is left behind rather than failing the
    ///     execution, which has already given its result.
    /// </summary>
    public void Dispose()
    {
        try
        {
            Directory.Delete(Root, true);
        }
        catch (IOException)
        {
            // Left behind: the result of the execution does not depend on the clean-up
        }
        catch (UnauthorizedAccessException)
        {
            // Left behind: the result of the execution does not depend on the clean-up
        }
    }
}
