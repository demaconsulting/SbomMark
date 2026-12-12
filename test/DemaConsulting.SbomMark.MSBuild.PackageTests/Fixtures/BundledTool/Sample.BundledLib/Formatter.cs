using Newtonsoft.Json;

namespace Sample.BundledLib;

/// <summary>A class that uses the third-party dependency of the library.</summary>
public static class Formatter
{
    /// <summary>Formats a value as JSON.</summary>
    public static string Format(object value) => JsonConvert.SerializeObject(value);
}
