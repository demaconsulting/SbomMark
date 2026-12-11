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

using System.Diagnostics;

namespace DemaConsulting.SbomMark.Tool.Commands;

/// <summary>
///     The administrative image of an MSI: the files that the installer installs, extracted into a temporary folder
///     with <c>msiexec /a</c>, deleted on disposal.
/// </summary>
/// <remarks>
///     An administrative install only extracts the files of the product into a folder tree. It runs no user interface
///     (<c>/qn</c>), installs and registers nothing and needs no elevation for the MSI of a normal product. It is not a sandbox:
///     an MSI can carry custom actions in its administrative sequence, which run with the rights of the caller, so only
///     an MSI that the caller built or otherwise trusts may be given to it. The files that it
///     writes are the bytes that a normal install writes, so hashing them proves what the MSI installs (decision D8 and
///     the spike of PR 10). The copy of the MSI itself, and the external cabinets that sit next to the MSI, are removed
///     from the image: they are the installer, not what it installs. Windows only.
/// </remarks>
internal sealed class MsiImage : IDisposable
{
    /// <summary>
    ///     How long an administrative install may take.
    /// </summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(10);

    /// <summary>
    ///     How many times <c>msiexec</c> is run when Windows Installer is busy (exit code 1618).
    /// </summary>
    private const int Attempts = 6;

    /// <summary>
    ///     Initializes a new instance of the <see cref="MsiImage"/> class.
    /// </summary>
    /// <param name="folder">The folder that holds the image.</param>
    private MsiImage(string folder)
    {
        Folder = folder;
    }

    /// <summary>
    ///     Gets the folder that holds the administrative image.
    /// </summary>
    public string Folder { get; }

    /// <summary>
    ///     Gets a value that tells whether an administrative image can be made on this operating system.
    /// </summary>
    public static bool IsSupported => OperatingSystem.IsWindows();

    /// <summary>
    ///     Extracts the administrative image of an MSI into a new temporary folder.
    /// </summary>
    /// <param name="msiPath">The path of the <c>.msi</c> file.</param>
    /// <returns>The image; dispose it to delete the folder.</returns>
    /// <exception cref="IOException">
    ///     Thrown when the MSI does not exist, the operating system is not Windows, or <c>msiexec</c> failed or did not
    ///     finish in time.
    /// </exception>
    public static MsiImage Extract(string msiPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(msiPath);
        var msi = Path.GetFullPath(msiPath);
        if (!File.Exists(msi))
        {
            throw new FileNotFoundException($"The installer '{msi}' does not exist.", msi);
        }

        if (!IsSupported)
        {
            throw new IOException(
                $"An administrative image of '{msi}' can be made only on Windows (msiexec /a); pass --fallback-folder <dir> to " +
                "describe the payload folder instead, which is fallback evidence.");
        }

        var folder = Path.Join(Path.GetTempPath(), "sbommark-msi-" + Guid.NewGuid().ToString("N"));
        var image = new MsiImage(folder);
        try
        {
            Directory.CreateDirectory(folder);
            image.RunMsiexec(msi);
            RemoveInstaller(folder, msi);
            return image;
        }
        catch
        {
            image.Dispose();
            throw;
        }
    }

    /// <summary>
    ///     Deletes the image folder.
    /// </summary>
    public void Dispose()
    {
        try
        {
            foreach (var file in Directory.EnumerateFiles(Folder, "*", SearchOption.AllDirectories))
            {
                // A read-only file would stop the deletion of the folder
                File.SetAttributes(file, FileAttributes.Normal);
            }

            Directory.Delete(Folder, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A temporary folder that a stray process still holds is left for the operating system to clean up
        }
    }

    /// <summary>
    ///     Removes the copy of the MSI and the copies of its external cabinets from the root of the image.
    /// </summary>
    /// <param name="folder">The image folder.</param>
    /// <param name="msi">The full path of the source MSI.</param>
    private static void RemoveInstaller(string folder, string msi)
    {
        var sourceFolder = Path.GetDirectoryName(msi)!;
        foreach (var file in Directory.GetFiles(folder))
        {
            var name = Path.GetFileName(file);
            var isMsi = string.Equals(name, Path.GetFileName(msi), StringComparison.OrdinalIgnoreCase);
            var isCabinet = name.EndsWith(".cab", StringComparison.OrdinalIgnoreCase) &&
                            File.Exists(Path.Join(sourceFolder, name));
            if (isMsi || isCabinet)
            {
                File.SetAttributes(file, FileAttributes.Normal);
                File.Delete(file);
            }
        }
    }

    /// <summary>
    ///     Runs <c>msiexec /a</c> without a user interface into the image folder, again after a short wait when
    ///     Windows Installer is busy.
    /// </summary>
    /// <remarks>
    ///     Windows Installer runs one installation at a time per machine, so <c>msiexec</c> exits with 1618
    ///     (ERROR_INSTALL_ALREADY_RUNNING) when another installer is running. Only that exit code is retried, up to
    ///     <see cref="Attempts"/> times with a growing wait; every other failure is final, because for example 1603
    ///     (ERROR_INSTALL_FAILURE) is a real failure whose retry would run the MSI, including its custom actions, again.
    /// </remarks>
    /// <param name="msi">The full path of the MSI.</param>
    private void RunMsiexec(string msi)
    {
        for (var attempt = 1; attempt <= Attempts; attempt++)
        {
            var exitCode = RunMsiexecOnce(msi);
            if (exitCode == 0)
            {
                return;
            }

            if (attempt == Attempts || exitCode != 1618)
            {
                throw new IOException($"The administrative install of '{msi}' failed with msiexec exit code {exitCode}.");
            }

            Thread.Sleep(TimeSpan.FromSeconds(5 * attempt));
        }
    }

    /// <summary>
    ///     Runs <c>msiexec /a</c> once.
    /// </summary>
    /// <param name="msi">The full path of the MSI.</param>
    /// <returns>The exit code of <c>msiexec</c>.</returns>
    private int RunMsiexecOnce(string msi)
    {
        // The property value is quoted by hand: ArgumentList would quote the whole property, which msiexec reads badly
        var startInfo = new ProcessStartInfo(Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.System), "msiexec.exe"))
        {
            Arguments = $"/a \"{msi}\" /qn /norestart TARGETDIR=\"{Folder}\"",
            UseShellExecute = false,
            CreateNoWindow = true
        };

        using var process = Process.Start(startInfo) ?? throw new IOException("msiexec.exe could not be started.");
        if (!process.WaitForExit(Timeout))
        {
            process.Kill(entireProcessTree: true);
            throw new IOException($"The administrative install of '{msi}' did not finish within {Timeout.TotalMinutes:0} minutes.");
        }

        return process.ExitCode;
    }
}
