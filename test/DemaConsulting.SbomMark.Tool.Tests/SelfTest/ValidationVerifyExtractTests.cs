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

using DemaConsulting.SbomMark.Tool.Cli;
using DemaConsulting.SbomMark.Tool.SelfTest;

namespace DemaConsulting.SbomMark.Tool.Tests.SelfTest;

/// <summary>
///     Unit tests for the verification and extraction tests of the Validation class.
/// </summary>
public class ValidationVerifyExtractTests
{
    /// <summary>
    ///     Test that Run includes the verify and extract tests and that they pass.
    /// </summary>
    [Fact]
    public void Validation_Run_WithSilentContext_PassesVerifyAndExtractTests()
    {
        // Arrange: a unique log file captures the output of the silent context
        var logFile = Path.Join(Path.GetTempPath(), $"validation_verify_test_{Guid.NewGuid()}.log");
        try
        {
            int exitCode;
            using (var context = Context.Create(["--silent", "--log", logFile]))
            {
                // Act: run validation, which embeds into a package that it builds, verifies it and extracts from it
                Validation.Run(context);
                exitCode = context.ExitCode;
            }

            // Assert
            var logContent = File.ReadAllText(logFile);
            Assert.Equal(0, exitCode);
            Assert.Contains("✓ SbomMarkTool_VerifyPackage - Passed", logContent);
            Assert.Contains("✓ SbomMarkTool_ExtractSidecars - Passed", logContent);
        }
        finally
        {
            if (File.Exists(logFile))
            {
                File.Delete(logFile);
            }
        }
    }
}
