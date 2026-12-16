using Newtonsoft.Json;

namespace Contoso.Widgets;

/// <summary>A class that uses both direct dependencies of the library.</summary>
public static class Widget
{
    /// <summary>Describes a widget as JSON.</summary>
    public static string Describe() => JsonConvert.SerializeObject(Contoso.Formatting.Formatter.Format());
}
