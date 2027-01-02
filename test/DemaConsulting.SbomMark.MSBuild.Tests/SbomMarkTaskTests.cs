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

using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;

namespace DemaConsulting.SbomMark.MSBuild.Tests;

/// <summary>
///     Unit tests for the <see cref="SbomMarkTask"/> class.
/// </summary>
public class SbomMarkTaskTests
{
    /// <summary>
    ///     Proves that the tool arguments name the command, the package, the embedding, the MSBuild diagnostic format,
    ///     every assets binding with its target frameworks and runtime identifier, the sidecar folder, the report and
    ///     notices files, and the settings file.
    /// </summary>
    [Fact]
    public void SbomMarkTask_BuildToolArguments_AllInputsSet_GeneratesEmbedCommand()
    {
        // Arrange: a task with every input, and an extra assets file for another framework
        var extra = new TaskItem("extra/project.assets.json");
        extra.SetMetadata("TargetFramework", "net8.0");
        extra.SetMetadata("RuntimeIdentifier", "linux-x64");
        var task = new SbomMarkTask
        {
            Package = "pkg/Lib.1.0.0.nupkg",
            SettingsFile = "obj/settings.rsp",
            AssetsFile = "obj/project.assets.json",
            TargetFrameworks = "net9.0;net10.0",
            RuntimeIdentifier = "win-x64",
            ExtraAssets = [extra],
            SidecarDirectory = "sidecars",
            ReportFile = "docs/dependencies.md",
            NoticesFile = "docs/notices.md"
        };

        // Act
        var arguments = task.BuildToolArguments();

        // Assert
        Assert.Equal(
            [
                "generate", "--nupkg", "pkg/Lib.1.0.0.nupkg", "--embed", "--msbuild-diagnostics",
                "--assets", "obj/project.assets.json;tfm=net9.0,net10.0;rid=win-x64",
                "--assets", Path.GetFullPath("extra/project.assets.json") + ";tfm=net8.0;rid=linux-x64",
                "--output", "sidecars",
                "--report-file", "docs/dependencies.md",
                "--notices-file", "docs/notices.md",
                "@obj/settings.rsp"
            ],
            arguments);
    }

    /// <summary>
    ///     Proves that an extra assets file with the metadata <c>Bundled</c> is passed with the part <c>bundled</c>, and
    ///     that any other value of the metadata leaves it out.
    /// </summary>
    [Fact]
    public void SbomMarkTask_BuildToolArguments_BundledMetadata_AddsBundledPart()
    {
        // Arrange: the restore data of a bundled tool, and one extra file whose metadata is not true
        var tool = new TaskItem("tool/project.assets.json");
        tool.SetMetadata("TargetFramework", "net10.0");
        tool.SetMetadata("Bundled", "true");
        var other = new TaskItem("other/project.assets.json");
        other.SetMetadata("TargetFramework", "net10.0");
        other.SetMetadata("Bundled", "false");
        var task = new SbomMarkTask { Package = "Lib.nupkg", SettingsFile = "s.rsp", ExtraAssets = [tool, other] };

        // Act
        var arguments = task.BuildToolArguments();

        // Assert
        Assert.Equal(
            [
                "generate", "--nupkg", "Lib.nupkg", "--embed", "--msbuild-diagnostics",
                "--assets", Path.GetFullPath("tool/project.assets.json") + ";tfm=net10.0;bundled",
                "--assets", Path.GetFullPath("other/project.assets.json") + ";tfm=net10.0",
                "@s.rsp"
            ],
            arguments);
    }

    /// <summary>
    ///     Proves that the settings that a response file cannot carry (a value that starts with <c>#</c>, or holds a line
    ///     break) follow the response file on the command line, in file order, and that the settings that it carries do
    ///     not.
    /// </summary>
    [Fact]
    public void SbomMarkTask_BuildToolArguments_LiteralSettings_FollowResponseFile()
    {
        // Arrange: a settings file as the settings task writes it, with a supplier that starts with #
        var folder = Path.Join(Path.GetTempPath(), $"sbommark-literal-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        try
        {
            var settings = Path.Join(folder, "settings.rsp");
            File.WriteAllText(settings, new SbomMarkWriteSettings { Supplier = "#1 Software", Author = "@Author\nTwo" }.BuildContent(null));
            var task = new SbomMarkTask { Package = "Lib.nupkg", SettingsFile = settings };

            // Act
            var arguments = task.BuildToolArguments();

            // Assert: the response file, then the two pairs; the quoted command line keeps each one argument
            Assert.Equal(
                ["generate", "--nupkg", "Lib.nupkg", "--embed", "--msbuild-diagnostics", "@" + settings, "--supplier", "#1 Software", "--author", "@@Author\nTwo"],
                arguments);
            Assert.Contains("\"@@Author\nTwo\"", task.CreateCommandLine(), StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    ///     Proves that every value that the task takes from the build and hands to the tool is escaped when it starts with
    ///     <c>@</c>: the package, the installer, the payload folder, the subject, the assets file and the packages
    ///     folder (the items name full paths, which never start with <c>@</c>), so that a file or folder name that starts with <c>@</c> is not read as a response file.
    /// </summary>
    [Fact]
    public void SbomMarkTask_BuildToolArguments_EveryValueStartsWithAt_Escaped()
    {
        // Arrange: a package, then an installer, then a payload folder, each with a name that starts with @
        var package = new SbomMarkTask
        {
            Package = "@pkg/Lib.nupkg",
            SettingsFile = "s.rsp",
            AssetsFile = "@obj/project.assets.json",
            PackagesDirectory = "@packages"
        };
        var msi = new SbomMarkTask { Msi = "@Setup.msi", SettingsFile = "s.rsp", FallbackFolder = "@fallback", SubjectName = "@Name", SubjectVersion = "@1.0" };
        var folder = new SbomMarkTask { PayloadFolder = "@payload", SettingsFile = "s.rsp" };

        // Act
        var packageArguments = package.BuildToolArguments();
        var msiArguments = msi.BuildToolArguments();
        var folderArguments = folder.BuildToolArguments();

        // Assert: only the response file that the task names itself keeps its single @
        Assert.Equal(
            [
                "generate", "--nupkg", "@@pkg/Lib.nupkg", "--embed", "--msbuild-diagnostics",
                "--assets", "@@obj/project.assets.json",
                "--packages-dir", "@@packages",
                "@s.rsp"
            ],
            packageArguments);
        Assert.Equal(
            ["generate", "--msi", "@@Setup.msi", "--fallback-folder", "@@fallback", "--subject-name", "@@Name", "--subject-version", "@@1.0", "--msbuild-diagnostics", "@s.rsp"],
            msiArguments);
        Assert.Equal(["generate", "--folder", "@@payload", "--msbuild-diagnostics", "@s.rsp"], folderArguments);
    }

    /// <summary>
    ///     Proves that a value of the task itself that starts with <c>@</c> is passed with the escape of the response
    ///     file format, so that the tool does not take it for a response file.
    /// </summary>
    [Fact]
    public void SbomMarkTask_BuildToolArguments_ValueStartsWithAt_Escaped()
    {
        // Arrange
        var task = new SbomMarkTask { Package = "Lib.nupkg", SettingsFile = "s.rsp", SidecarDirectory = "@sidecars" };

        // Act
        var arguments = task.BuildToolArguments();

        // Assert
        Assert.Equal(
            ["generate", "--nupkg", "Lib.nupkg", "--embed", "--msbuild-diagnostics", "--output", "@@sidecars", "@s.rsp"],
            arguments);
    }

    /// <summary>
    ///     Proves that a <c>dotnet</c> host without a .NET 10 or later runtime is reported as the error SBM5004 that
    ///     names the runtimes that it has, before the tool is started, and that the package stays.
    /// </summary>
    /// <param name="runtimes">The output of the stand-in host for <c>--list-runtimes</c>.</param>
    /// <param name="expectedVersions">The versions that the error names.</param>
    [Theory]
    [InlineData("Microsoft.NETCore.App 8.0.11 [/dotnet/shared/Microsoft.NETCore.App]\nMicrosoft.NETCore.App 9.0.2 [/dotnet/shared/Microsoft.NETCore.App]\nMicrosoft.AspNetCore.App 10.0.0 [/dotnet/shared/Microsoft.AspNetCore.App]", "8, 9")]
    [InlineData("", "none")]
    public void SbomMarkTask_Execute_HostWithoutRuntime10_ErrorSbm5004(string runtimes, string expectedVersions)
    {
        // Arrange: a stand-in host that lists only runtimes older than 10 (an ASP.NET runtime of 10 does not run the tool)
        var folder = Path.Join(Path.GetTempPath(), $"sbommark-runtime-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        try
        {
            var package = Path.Join(folder, "Lib.1.0.0.nupkg");
            WriteZip(package, "lib/a.dll");
            var engine = new RecordingBuildEngine();
            var task = new SbomMarkTask
            {
                BuildEngine = engine,
                ToolDllPath = "tool.dll",
                Package = package,
                SettingsFile = "s.rsp",
                DeletePackageOnFailure = true,
                DotNetHostPath = CreateStandInHost(folder, runtimes, 0),
            };

            // Act
            var result = task.Execute();

            // Assert: SBM5004 names the host, the requirement and what is installed, and nothing else was reported
            Assert.False(result);
            var error = Assert.Single(engine.Errors);
            Assert.Equal("SBM5004", error.Code);
            Assert.Contains(".NET 10 or later runtime", error.Message, StringComparison.Ordinal);
            Assert.Contains("versions: " + expectedVersions, error.Message, StringComparison.Ordinal);
            Assert.Contains("DOTNET_ROOT", error.Message, StringComparison.Ordinal);
            Assert.True(File.Exists(package));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    ///     Proves that a host with a .NET 10 or later runtime, or one that cannot say what it has, is not rejected with
    ///     SBM5004: the tool is started, and what goes wrong then is its own error (SBM5005).
    /// </summary>
    /// <param name="runtimes">The output of the stand-in host for <c>--list-runtimes</c>.</param>
    /// <param name="exitCode">The exit code of the stand-in host.</param>
    [Theory]
    [InlineData("Microsoft.NETCore.App 10.0.1 [/dotnet/shared/Microsoft.NETCore.App]", 1)]
    [InlineData("Microsoft.NETCore.App 8.0.11 [/dotnet/shared/Microsoft.NETCore.App]\nMicrosoft.NETCore.App 11.0.0 [/dotnet/shared/Microsoft.NETCore.App]", 1)]
    [InlineData("Microsoft.NETCore.App 8.0.11 [/dotnet/shared/Microsoft.NETCore.App]", 7)]
    public void SbomMarkTask_Execute_HostWithRuntime10OrUnknown_StartsTool(string runtimes, int exitCode)
    {
        // Arrange: the stand-in host lists its runtimes and exits with the given code for --list-runtimes; the tool
        // start (any other arguments) exits with 1
        var folder = Path.Join(Path.GetTempPath(), $"sbommark-runtime-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        try
        {
            var engine = new RecordingBuildEngine();
            var task = new SbomMarkTask
            {
                BuildEngine = engine,
                ToolDllPath = "tool.dll",
                Package = "Lib.nupkg",
                SettingsFile = "s.rsp",
                DotNetHostPath = CreateStandInHost(folder, runtimes, exitCode),
            };

            // Act
            var result = task.Execute();

            // Assert: the tool failed (exit code 1), which is not a host problem
            Assert.False(result);
            Assert.DoesNotContain(engine.Errors, error => error.Code == "SBM5004");
            Assert.Contains(engine.Errors, error => error.Code == "SBM5005");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    ///     Writes a stand-in for the <c>dotnet</c> host: for <c>--list-runtimes</c> it prints the given lines and exits
    ///     with the given code, for any other arguments (the start of the tool) it exits with 1.
    /// </summary>
    /// <param name="folder">The folder for the stand-in.</param>
    /// <param name="runtimes">The lines to print, separated by line feeds.</param>
    /// <param name="listExitCode">The exit code for <c>--list-runtimes</c>.</param>
    /// <returns>The path of the stand-in.</returns>
    private static string CreateStandInHost(string folder, string runtimes, int listExitCode)
    {
        if (OperatingSystem.IsWindows())
        {
            var path = Path.Join(folder, "dotnet-stand-in.cmd");
            var echoes = string.Concat(runtimes.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => $"echo {line}\r\n"));
            File.WriteAllText(path, $"@echo off\r\nif \"%~1\"==\"--list-runtimes\" (\r\n{echoes}exit /b {listExitCode}\r\n)\r\nexit /b 1\r\n");
            return path;
        }

        var script = Path.Join(folder, "dotnet-stand-in");
        File.WriteAllText(script, $"#!/bin/sh\nif [ \"$1\" = \"--list-runtimes\" ]; then\ncat <<'EOF'\n{runtimes}\nEOF\nexit {listExitCode}\nfi\nexit 1\n");
        using (var chmod = System.Diagnostics.Process.Start("chmod", ["+x", script]))
        {
            chmod.WaitForExit();
        }

        return script;
    }

    /// <summary>
    ///     Proves that the optional inputs leave their options out.
    /// </summary>
    [Fact]
    public void SbomMarkTask_BuildToolArguments_OnlyRequiredInputs_OmitsOptionalOptions()
    {
        // Arrange
        var task = new SbomMarkTask { Package = "Lib.nupkg", SettingsFile = "s.rsp", AssetsFile = "a.json", TargetFrameworks = "net10.0" };

        // Act
        var arguments = task.BuildToolArguments();

        // Assert
        Assert.Equal(
            ["generate", "--nupkg", "Lib.nupkg", "--embed", "--msbuild-diagnostics", "--assets", "a.json;tfm=net10.0", "@s.rsp"],
            arguments);
    }

    /// <summary>
    ///     Proves that an argument with blanks, quotes or semicolons is quoted for the command line, and others are not.
    /// </summary>
    /// <param name="argument">The argument.</param>
    /// <param name="expected">The argument as the command line carries it.</param>
    [Theory]
    [InlineData("plain", "plain")]
    [InlineData("two words", "\"two words\"")]
    [InlineData("a;b", "\"a;b\"")]
    [InlineData("say \"hi\"", "\"say \\\"hi\\\"\"")]
    [InlineData("C:\\folder with blank\\", "\"C:\\folder with blank\\\\\"")]
    [InlineData("", "\"\"")]
    public void SbomMarkTask_Quote_Argument_QuotedWhenNeeded(string argument, string expected)
    {
        Assert.Equal(expected, SbomMarkTask.Quote(argument));
    }

    /// <summary>
    ///     Proves that the arguments of an installer name the MSI, the fallback payload, the subject, the MSBuild
    ///     diagnostic format, the sidecar folder and the settings file, and that no package option is passed.
    /// </summary>
    [Fact]
    public void SbomMarkTask_BuildToolArguments_Msi_GeneratesMsiCommand()
    {
        // Arrange
        var task = new SbomMarkTask
        {
            Msi = "bin/Setup.msi",
            FallbackFolder = "publish",
            SubjectName = "Setup",
            SubjectVersion = "1.2.3",
            SettingsFile = "obj/msi.rsp",
            SidecarDirectory = "bin",
            AssetsFile = "obj/project.assets.json",
            TargetFrameworks = "net10.0"
        };

        // Act
        var arguments = task.BuildToolArguments();

        // Assert: the assets of the project that the installer packages are passed (decision D45); the embedding is not
        Assert.Equal(
            [
                "generate", "--msi", "bin/Setup.msi", "--fallback-folder", "publish", "--subject-name", "Setup",
                "--subject-version", "1.2.3", "--msbuild-diagnostics", "--assets", "obj/project.assets.json;tfm=net10.0",
                "--output", "bin", "@obj/msi.rsp"
            ],
            arguments);
    }

    /// <summary>
    ///     Proves that the arguments of the payload that is bound into an installer describe the folder as the payload
    ///     of an MSI.
    /// </summary>
    [Fact]
    public void SbomMarkTask_BuildToolArguments_PayloadFolder_GeneratesMsiPayloadCommand()
    {
        // Arrange
        var task = new SbomMarkTask
        {
            PayloadFolder = "publish",
            InstallerPayload = true,
            SubjectName = "Setup",
            SubjectVersion = "1.2.3",
            SettingsFile = "obj/msi.rsp",
            SidecarDirectory = "obj/sboms"
        };

        // Act
        var arguments = task.BuildToolArguments();

        // Assert
        Assert.Equal(
            [
                "generate", "--folder", "publish", "--msi-payload", "--subject-name", "Setup", "--subject-version", "1.2.3",
                "--msbuild-diagnostics", "--output", "obj/sboms", "@obj/msi.rsp"
            ],
            arguments);
    }

    /// <summary>
    ///     Proves that the arguments of the output folder of a project describe the folder as it is, with the
    ///     <c>packages.config</c> files and the packages folder, the subject, the sidecar, report and notices files and
    ///     the settings file, and that none of the package options is passed.
    /// </summary>
    [Fact]
    public void SbomMarkTask_BuildToolArguments_OutputFolderWithPackagesConfig_GeneratesFolderCommand()
    {
        // Arrange
        var task = new SbomMarkTask
        {
            PayloadFolder = "bin/x64/Release",
            SubjectName = "Native",
            SubjectVersion = "1.2.3",
            SettingsFile = "obj/settings.rsp",
            PackagesConfig = [new TaskItem("src/packages.config"), new TaskItem("lib/packages.config")],
            PackagesDirectory = "src/packages",
            SidecarDirectory = "obj/sbommark",
            ReportFile = "docs/dependencies.md",
            NoticesFile = "docs/notices.md",
            AssetsFile = "obj/project.assets.json"
        };

        // Act
        var arguments = task.BuildToolArguments();

        // Assert: no --msi-payload, and the assets file is bound without a target framework, which the tool takes from
        // the only target of the file (decision D45)
        Assert.Equal(
            [
                "generate", "--folder", "bin/x64/Release", "--subject-name", "Native", "--subject-version", "1.2.3",
                "--msbuild-diagnostics", "--assets", "obj/project.assets.json", "--packages-config", Path.GetFullPath("src/packages.config"),
                "--packages-config", Path.GetFullPath("lib/packages.config"), "--packages-dir", "src/packages",
                "--output", "obj/sbommark", "--report-file", "docs/dependencies.md", "--notices-file", "docs/notices.md",
                "@obj/settings.rsp"
            ],
            arguments);
    }

    /// <summary>
    ///     Proves that a task that is given none or more than one input fails before it looks for the host.
    /// </summary>
    [Fact]
    public void SbomMarkTask_Execute_NotExactlyOneInput_ErrorSbm5005()
    {
        // Arrange
        var engine = new RecordingBuildEngine();
        var none = new SbomMarkTask { BuildEngine = engine, ToolDllPath = "tool.dll", SettingsFile = "s.rsp" };
        var both = new SbomMarkTask
        {
            BuildEngine = engine,
            ToolDllPath = "tool.dll",
            SettingsFile = "s.rsp",
            Package = "Lib.nupkg",
            Msi = "Setup.msi"
        };

        // Act and assert
        Assert.False(none.Execute());
        Assert.False(both.Execute());
        Assert.Equal(2, engine.Errors.Count);
        Assert.All(engine.Errors, error => Assert.Equal("SBM5005", error.Code));
    }

    /// <summary>
    ///     Proves that a missing <c>dotnet</c> host is reported as the error SBM5004 and fails the task.
    /// </summary>
    [Fact]
    public void SbomMarkTask_Execute_HostMissing_ErrorSbm5004()
    {
        // Arrange: no override, and an environment that names no host
        var engine = new RecordingBuildEngine();
        var task = new SbomMarkTask
        {
            BuildEngine = engine,
            ToolDllPath = "tool.dll",
            Package = "Lib.nupkg",
            SettingsFile = "s.rsp",
            GetEnvironmentVariable = _ => null
        };

        // Act
        var result = task.Execute();

        // Assert
        Assert.False(result);
        var error = Assert.Single(engine.Errors);
        Assert.Equal("SBM5004", error.Code);
    }

    /// <summary>
    ///     Proves that a run in which generation ran and failed deletes the package and its symbol package when asked to
    ///     (decision D51), keeps them when not asked to, keeps a signed package, and that a failure before the tool starts
    ///     (no host, a wrong input, a host that cannot be executed) leaves the package although the flag is set.
    /// </summary>
    [Fact]
    public void SbomMarkTask_Execute_FailureWithDeleteOnFailure_DeletesPackageUnlessSigned()
    {
        // Arrange: packages in a folder: one to delete, one to keep because the flag is off, one signed, and two that
        // fail before the tool starts. The tool runs under a real dotnet host, which fails because the tool does not exist.
        var host = new SbomMarkTask().ResolveHost();
        Assert.NotNull(host);
        var folder = Path.Join(Path.GetTempPath(), $"sbommark-delete-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        try
        {
            var plain = Path.Join(folder, "Plain.1.0.0.nupkg");
            var symbols = Path.Join(folder, "Plain.1.0.0.snupkg");
            var kept = Path.Join(folder, "Kept.1.0.0.nupkg");
            var signed = Path.Join(folder, "Signed.1.0.0.nupkg");
            WriteZip(plain, "lib/a.dll");
            WriteZip(symbols, "lib/a.pdb");
            WriteZip(kept, "lib/a.dll");
            WriteZip(signed, "lib/a.dll", ".signature.p7s");
            var noHost = Path.Join(folder, "NoHost.1.0.0.nupkg");
            var badInput = Path.Join(folder, "BadInput.1.0.0.nupkg");
            WriteZip(noHost, "lib/a.dll");
            WriteZip(badInput, "lib/a.dll");
            var engine = new RecordingBuildEngine();
            SbomMarkTask TaskFor(string package, bool delete) => new()
            {
                BuildEngine = engine,
                ToolDllPath = Path.Join(folder, "missing-tool.dll"),
                Package = package,
                SettingsFile = "s.rsp",
                DeletePackageOnFailure = delete,
                DotNetHostPath = host,
            };
            var withoutHost = TaskFor(noHost, true);
            withoutHost.DotNetHostPath = null;
            withoutHost.GetEnvironmentVariable = _ => null;
            var twoInputs = TaskFor(badInput, true);
            twoInputs.Msi = "Setup.msi";

            // A host that exists but cannot be executed (a text file): the process never starts
            var notExecutable = Path.Join(folder, "NotExecutable.1.0.0.nupkg");
            WriteZip(notExecutable, "lib/a.dll");
            var fakeHost = Path.Join(folder, OperatingSystem.IsWindows() ? "dotnet-fake.exe" : "dotnet-fake");
            File.WriteAllText(fakeHost, "not an executable");
            var cannotStart = TaskFor(notExecutable, true);
            cannotStart.DotNetHostPath = fakeHost;

            // Act
            var results = new[]
            {
                TaskFor(plain, true).Execute(),
                TaskFor(kept, false).Execute(),
                TaskFor(signed, true).Execute(),
                withoutHost.Execute(),
                twoInputs.Execute(),
                cannotStart.Execute(),
            };

            // Assert: the tool ran and failed for the first three, so only the first package is deleted
            Assert.All(results, Assert.False);
            Assert.False(File.Exists(plain));
            Assert.False(File.Exists(symbols));
            Assert.True(File.Exists(kept));
            Assert.True(File.Exists(signed));

            // Assert: SBM5004 and SBM5005 come before generation ran, so the packages stay
            Assert.True(File.Exists(noHost));
            Assert.True(File.Exists(badInput));
            Assert.True(File.Exists(notExecutable));
            Assert.Contains(engine.Messages, m => m.Message!.Contains("was deleted from the pack output", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    ///     Writes a zip file with empty entries.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <param name="entries">The entry names.</param>
    private static void WriteZip(string path, params string[] entries)
    {
        using var archive = System.IO.Compression.ZipFile.Open(path, System.IO.Compression.ZipArchiveMode.Create);
        foreach (var entry in entries)
        {
            archive.CreateEntry(entry);
        }
    }

    /// <summary>
    ///     Proves that the host is found from the override first, then from <c>DOTNET_HOST_PATH</c>.
    /// </summary>
    [Fact]
    public void SbomMarkTask_ResolveHost_OverrideAndEnvironment_FindsHost()
    {
        // Arrange: two files that stand for hosts
        var folder = Path.Join(Path.GetTempPath(), $"sbommark-host-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        try
        {
            var first = Path.Join(folder, "first-host");
            var second = Path.Join(folder, "second-host");
            File.WriteAllText(first, string.Empty);
            File.WriteAllText(second, string.Empty);

            // Act and assert: the override wins over the environment, and the environment is used without an override
            Assert.Equal(first, new SbomMarkTask { DotNetHostPath = first, GetEnvironmentVariable = _ => second }.ResolveHost());
            Assert.Equal(second, new SbomMarkTask { GetEnvironmentVariable = name => name == "DOTNET_HOST_PATH" ? second : null }.ResolveHost());
            Assert.Null(new SbomMarkTask { DotNetHostPath = Path.Join(folder, "missing"), GetEnvironmentVariable = _ => null }.ResolveHost());
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    ///     Proves that a line that the tool printed for an error without a code is logged as the error SBM5005, and
    ///     that other lines are not.
    /// </summary>
    [Fact]
    public void SbomMarkTask_TryLogToolError_ErrorLine_LogsSbm5005()
    {
        // Arrange
        var engine = new RecordingBuildEngine();
        var task = new SbomMarkTask { BuildEngine = engine };

        // Act
        var logged = task.TryLogToolError("Error: --nupkg requires a value");
        var ignored = task.TryLogToolError("Wrote sidecars/Lib.cdx.json");

        // Assert
        Assert.True(logged);
        Assert.False(ignored);
        var error = Assert.Single(engine.Errors);
        Assert.Equal("SBM5005", error.Code);
        Assert.Equal("--nupkg requires a value", error.Message);
    }

    /// <summary>
    ///     Proves that a failed tool that printed no error is reported as SBM5005 with its exit code, and one that
    ///     printed errors is not reported twice.
    /// </summary>
    [Fact]
    public void SbomMarkTask_ReportToolFailure_NoErrorLogged_ErrorSbm5005()
    {
        // Arrange
        var silent = new RecordingBuildEngine();
        var withError = new RecordingBuildEngine();
        var silentTask = new SbomMarkTask { BuildEngine = silent, Package = "Lib.nupkg" };
        var errorTask = new SbomMarkTask { BuildEngine = withError, Package = "Lib.nupkg" };
        errorTask.Log.LogError("SBM3001", "SBM3001", null, null, 0, 0, 0, 0, "assets missing");

        // Act
        var silentResult = silentTask.ReportToolFailure();
        var errorResult = errorTask.ReportToolFailure();

        // Assert
        Assert.False(silentResult);
        Assert.False(errorResult);
        Assert.Equal("SBM5005", Assert.Single(silent.Errors).Code);
        Assert.Equal("SBM3001", Assert.Single(withError.Errors).Code);
    }

    /// <summary>
    ///     Proves that the command line starts with the quoted tool assembly and carries the quoted arguments.
    /// </summary>
    [Fact]
    public void SbomMarkTask_GenerateCommandLine_PathsWithBlanks_Quoted()
    {
        // Arrange
        var task = new SbomMarkTask
        {
            ToolDllPath = "C:\\my tools\\SbomMark.Tool.dll",
            Package = "C:\\out dir\\Lib.1.0.0.nupkg",
            SettingsFile = "C:\\obj dir\\settings.rsp",
            AssetsFile = "C:\\obj dir\\project.assets.json",
            TargetFrameworks = "net10.0"
        };

        // Act
        // MSBuild rewrites backslashes in file names on non-Windows hosts, so the comparison ignores the separator style
        var commandLine = task.CreateCommandLine().Replace('/', '\\');

        // Assert
        Assert.StartsWith("\"C:\\my tools\\SbomMark.Tool.dll\" generate --nupkg \"C:\\out dir\\Lib.1.0.0.nupkg\" --embed", commandLine, StringComparison.Ordinal);
        Assert.Contains("--assets \"C:\\obj dir\\project.assets.json;tfm=net10.0\"", commandLine, StringComparison.Ordinal);
        Assert.EndsWith("\"@C:\\obj dir\\settings.rsp\"", commandLine, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a warning line of the tool is logged as a warning with its SBM code by default, and as an error
    ///     with the same code and text when the project sets <c>TreatWarningsAsErrors</c>.
    /// </summary>
    [Fact]
    public void SbomMarkTask_RelayToolLine_TreatWarningsAsErrors_LogsErrorWithCode()
    {
        // Arrange
        const string line = "SbomMark : warning SBM3004: The license of 'Contoso.Lib' could not be resolved";
        var plain = new RecordingBuildEngine();
        var strict = new RecordingBuildEngine();
        var plainTask = new SbomMarkTask { BuildEngine = plain };
        var strictTask = new SbomMarkTask { BuildEngine = strict, TreatWarningsAsErrors = true };

        // Act
        plainTask.RelayToolLine(line, MessageImportance.Normal);
        strictTask.RelayToolLine(line, MessageImportance.Normal);

        // Assert: the same diagnostic, a warning for the default and an error for TreatWarningsAsErrors
        var warning = Assert.Single(plain.Warnings);
        Assert.Equal("SBM3004", warning.Code);
        Assert.Empty(plain.Errors);
        var error = Assert.Single(strict.Errors);
        Assert.Equal("SBM3004", error.Code);
        Assert.Equal(warning.Message, error.Message);
        Assert.Empty(strict.Warnings);
        Assert.True(strictTask.Log.HasLoggedErrors);
    }

    /// <summary>
    ///     Proves that the lines that report waivers are messages and never warnings or errors of the build, also when
    ///     <c>TreatWarningsAsErrors</c> is set: a waived finding is not a finding, while the stale (SBM7312) and expired
    ///     (SBM7313) waivers are conformance warnings that are never promoted.
    /// </summary>
    [Fact]
    public void SbomMarkTask_RelayToolLine_WaivedLine_IsMessageAndStaleWaiverStaysWarning()
    {
        // Arrange
        const string waived = "waived SBM7001: Components have no supplier: Native.Core; reason: System library; reviewed by build-team; until 2027-06-30";
        const string stale = "SbomMark : warning SBM7312: A conformance waiver matches no finding and is stale: SBM7001 for 'Native.Core': no finding to waive";
        var engine = new RecordingBuildEngine();
        var task = new SbomMarkTask { BuildEngine = engine, TreatWarningsAsErrors = true };

        // Act
        task.RelayToolLine(waived, MessageImportance.Normal);
        task.RelayToolLine(stale, MessageImportance.Normal);

        // Assert
        Assert.Empty(engine.Errors);
        Assert.Contains(engine.Messages, m => m.Message == waived);
        Assert.Equal("SBM7312", Assert.Single(engine.Warnings).Code);
    }

    /// <summary>
    ///     Proves that the task lists the files that the tool reported with <c>Wrote {path}</c> lines in
    ///     <see cref="SbomMarkTask.WrittenFiles"/>, which the targets keep as the outputs of the incremental build when
    ///     <c>SbomMarkOutputName</c> names the sidecar files (decision D79), and that other lines are not listed.
    /// </summary>
    [Fact]
    public void SbomMarkTask_RelayToolLine_WroteLines_ListedAsWrittenFiles()
    {
        // Arrange
        var engine = new RecordingBuildEngine();
        var task = new SbomMarkTask { BuildEngine = engine };
        var cyclonedx = Path.Join(Path.GetTempPath(), "out dir", "My.Lib-1.0.0.cdx.json");
        var spdx = Path.Join(Path.GetTempPath(), "out dir", "My.Lib-1.0.0.spdx.json");

        // Act
        task.RelayToolLine("Wrote " + cyclonedx, MessageImportance.Normal);
        task.RelayToolLine("Wrote " + spdx, MessageImportance.Normal);
        task.RelayToolLine("Wrote ", MessageImportance.Normal);
        task.RelayToolLine("Embedded the SBOMs into " + cyclonedx, MessageImportance.Normal);

        // Assert: the two files in the order of the tool, and nothing else
        Assert.Equal([cyclonedx, spdx], task.WrittenFiles.Select(item => item.ItemSpec).ToArray());
        Assert.Empty(engine.Errors);
    }

    /// <summary>
    ///     Proves that the path of a <c>Wrote {path}</c> line is kept exactly after the fixed prefix (only the line
    ///     terminator is removed), so that a literal output name with trailing white space is tracked under the path that
    ///     was written.
    /// </summary>
    [Fact]
    public void SbomMarkTask_RelayToolLine_WroteLineWithTrailingWhiteSpace_KeepsThePathText()
    {
        // Arrange: a literal output name that ends in a space, and the same name with a line terminator
        var engine = new RecordingBuildEngine();
        var task = new SbomMarkTask { BuildEngine = engine };
        var spaced = Path.Join(Path.GetTempPath(), "out", "My Lib .cdx.json ");

        // Act
        task.RelayToolLine("Wrote " + spaced, MessageImportance.Normal);
        task.RelayToolLine("Wrote " + spaced + "\r\n", MessageImportance.Normal);

        // Assert: the trailing space is part of the path, and the terminator is not
        Assert.Equal([spaced, spaced], task.WrittenFiles.Select(item => item.ItemSpec).ToArray());
    }

    /// <summary>
    ///     Proves decision D69 in the task: the upstream data-quality warning (SBM7308) stays a warning under
    ///     <c>TreatWarningsAsErrors</c> (it is a conformance finding), and the error that the setting <c>error</c> gives
    ///     (SBM7309) is logged as an error, so that the pack fails.
    /// </summary>
    [Fact]
    public void SbomMarkTask_RelayToolLine_UpstreamFindings_WarningStaysAndErrorFails()
    {
        // Arrange
        const string warningLine = "SbomMark : warning SBM7308: Components that only the SBOM of a dependency package describes fail a conformance rule: SBM7001; upstream: pkg:nuget/A@1 x";
        const string errorLine = "SbomMark : error SBM7309: Components that only the SBOM of a dependency package describes fail a conformance rule: SBM7001; upstream: pkg:nuget/A@1 x";
        var warned = new RecordingBuildEngine();
        var failed = new RecordingBuildEngine();
        var warnedTask = new SbomMarkTask { BuildEngine = warned, TreatWarningsAsErrors = true };
        var failedTask = new SbomMarkTask { BuildEngine = failed };

        // Act
        warnedTask.RelayToolLine(warningLine, MessageImportance.Normal);
        failedTask.RelayToolLine(errorLine, MessageImportance.Normal);

        // Assert
        Assert.Equal("SBM7308", Assert.Single(warned.Warnings).Code);
        Assert.Empty(warned.Errors);
        Assert.Equal("SBM7309", Assert.Single(failed.Errors).Code);
        Assert.True(failedTask.Log.HasLoggedErrors);
    }

    /// <summary>
    ///     Proves that a code in <c>WarningsNotAsErrors</c> or in <c>NoWarn</c> (in any letter case, separated by
    ///     semicolons, commas or white space) stays a warning although <c>TreatWarningsAsErrors</c> is set (MSBuild turns
    ///     the second into a message), and that a conformance finding (<c>SBM7xxx</c>) is never promoted by it.
    /// </summary>
    [Theory]
    [InlineData("SBM3004", null, "SBM3004", true)]
    [InlineData("sbm3004", null, "SBM3004", true)]
    [InlineData("SBM5002", " sbm5002 ", null, true)]
    [InlineData("SBM5002", "1701,  sbm5002\t;\r\n1702", null, true)]
    [InlineData("SBM5002", null, "x;sbm5002", true)]
    [InlineData("SBM3004", "SBM3004;SBM7207", null, true)]
    [InlineData("SBM3004", "1701,SBM3004", null, true)]
    [InlineData("SBM3004", "SBM3017", "SBM7207", false)]
    [InlineData("SBM3004", null, null, false)]
    [InlineData("SBM7207", null, null, true)]
    [InlineData("sbm7208", null, null, true)]
    [InlineData("SBM7308", null, null, true)]
    [InlineData("SBM7101", "SBM3004", "SBM5002", true)]
    public void SbomMarkTask_IsPromotedToError_WarningControlLists_ExemptCodes(
        string code,
        string? noWarn,
        string? warningsNotAsErrors,
        bool exempt)
    {
        // Act
        var promoted = SbomMarkTask.IsPromotedToError(code, true, warningsNotAsErrors, noWarn);

        // Assert
        Assert.Equal(!exempt, promoted);
        Assert.False(SbomMarkTask.IsPromotedToError(code, false, null, null));
    }

    /// <summary>
    ///     Proves that only warning lines that carry an SBM code are rewritten when warnings are errors: other warnings,
    ///     errors and plain messages pass through unchanged.
    /// </summary>
    [Theory]
    [InlineData("SbomMark : warning SBM3004: Licenses could not be resolved: 2 occurrence(s)", "SbomMark : error SBM3004: Licenses could not be resolved: 2 occurrence(s)")]
    [InlineData("SbomMark : warning SBM7207: Components have no license: 3 affected", "SbomMark : warning SBM7207: Components have no license: 3 affected")]
    [InlineData("SbomMark : warning SBM7308: upstream data-quality finding", "SbomMark : warning SBM7308: upstream data-quality finding")]
    [InlineData("C:\\p\\Lib.nupkg(1,2): warning SBM3014: stale", "C:\\p\\Lib.nupkg(1,2): error SBM3014: stale")]
    [InlineData("SbomMark : warning CS1234: not ours", "SbomMark : warning CS1234: not ours")]
    [InlineData("SbomMark : error SBM3001: assets missing", "SbomMark : error SBM3001: assets missing")]
    [InlineData("Wrote sidecars/Lib.cdx.json", "Wrote sidecars/Lib.cdx.json")]
    public void SbomMarkTask_PromoteWarning_Line_RewritesOnlySbmWarnings(string line, string expected)
    {
        // Arrange
        var task = new SbomMarkTask { TreatWarningsAsErrors = true };

        // Act
        var promoted = task.PromoteWarning(line);

        // Assert
        Assert.Equal(expected, promoted);
    }
}
