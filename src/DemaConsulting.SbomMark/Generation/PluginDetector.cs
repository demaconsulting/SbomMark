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
///     Runs a public <see cref="ISbomDetector"/> inside the engine: it gives the plugin its context, turns a failure
///     into SBM3026 and the plugin's warnings into SBM3025, and records the detection for the combiner.
/// </summary>
/// <param name="plugin">The plugin.</param>
/// <param name="name">The name of the plugin that the selection validated; the name of a plugin is read once, because it is foreign code.</param>
internal sealed class PluginDetector(ISbomDetector plugin, string name) : IDetector
{
    /// <inheritdoc />
    public string Name => name;

    /// <inheritdoc />
    public void Detect(DetectionState state)
    {
        var context = new SbomDetectionContext
        {
            Options = state.Options,
            SubjectName = state.Subject.Id,
            SubjectVersion = state.Subject.Version,
            SubjectPurl = state.Subject.Purl,
        };

        SbomDetection? detection;
        try
        {
            detection = plugin.Detect(context);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // A plugin is foreign code: whatever it throws (except the exhaustion of the process itself) is a detector
            // failure of the run, reported as SBM3026, not an internal error
            state.Diagnostics.Add("SBM3026", Name + ": " + ex.Message);
            return;
        }

        if (detection == null)
        {
            return;
        }

        foreach (var warning in detection.Warnings ?? [])
        {
            state.Diagnostics.Add("SBM3025", Name + ": " + warning);
        }

        state.Detections.Add((Name, detection));
    }
}
