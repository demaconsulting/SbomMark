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

using System.Collections;
using Microsoft.Build.Framework;
using SbomMark.Core;

namespace SbomMark.MSBuild.Tests;

/// <summary>
///     Unit tests for the <see cref="SbomMarkTask"/> class.
/// </summary>
public class SbomMarkTaskTests
{
    /// <summary>
    ///     Proves that the placeholder task succeeds and reports, with the core library version, that SBOM
    ///     generation for the project is not implemented yet.
    /// </summary>
    [Fact]
    public void SbomMarkTask_Execute_ProjectNameSet_ReportsNotImplemented()
    {
        // Arrange: a task for project "SampleLib" with a build engine that records the logged messages
        var engine = new RecordingBuildEngine();
        var task = new SbomMarkTask
        {
            BuildEngine = engine,
            ProjectName = "SampleLib"
        };

        // Act: run the task
        var result = task.Execute();

        // Assert: the task succeeds, logs no error, and logs the not-implemented message with the core version
        Assert.True(result);
        Assert.Empty(engine.Errors);
        var message = Assert.Single(engine.Messages);
        Assert.Equal(MessageImportance.High, message.Importance);
        Assert.Equal(
            $"SbomMark {SbomMarkLibrary.Version}: SBOM generation for 'SampleLib' is not implemented yet.",
            message.Message);
    }

    /// <summary>
    ///     Build engine that records the events a task logs.
    /// </summary>
    private sealed class RecordingBuildEngine : IBuildEngine
    {
        /// <summary>
        ///     Gets the logged messages.
        /// </summary>
        public List<BuildMessageEventArgs> Messages { get; } = [];

        /// <summary>
        ///     Gets the logged errors.
        /// </summary>
        public List<BuildErrorEventArgs> Errors { get; } = [];

        /// <inheritdoc />
        public bool ContinueOnError => false;

        /// <inheritdoc />
        public int LineNumberOfTaskNode => 0;

        /// <inheritdoc />
        public int ColumnNumberOfTaskNode => 0;

        /// <inheritdoc />
        public string ProjectFileOfTaskNode => "SampleLib.csproj";

        /// <inheritdoc />
        public bool BuildProjectFile(
            string projectFileName,
            string[] targetNames,
            IDictionary globalProperties,
            IDictionary targetOutputs) => false;

        /// <inheritdoc />
        public void LogCustomEvent(CustomBuildEventArgs e)
        {
            // Custom events are not used by the task
        }

        /// <inheritdoc />
        public void LogErrorEvent(BuildErrorEventArgs e) => Errors.Add(e);

        /// <inheritdoc />
        public void LogMessageEvent(BuildMessageEventArgs e) => Messages.Add(e);

        /// <inheritdoc />
        public void LogWarningEvent(BuildWarningEventArgs e)
        {
            // Warnings are not used by the task
        }
    }
}
