using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SysPulse.Core.I18n;

[JsonSourceGenerationOptions(WriteIndented = false)]
[JsonSerializable(typeof(Dictionary<string, string>))]
public partial class StringsJsonContext : JsonSerializerContext
{
}

/// <summary>
/// Embedded localization manager for SysPulse (en-US and fa-IR).
/// </summary>
public static class Strings
{
    private static Dictionary<string, string> _stringsEn = new(StringComparer.Ordinal);
    private static Dictionary<string, string> _stringsFa = new(StringComparer.Ordinal);
    private static string _currentLanguage = "en-US";

    public static string CurrentLanguage
    {
        get => _currentLanguage;
        set => _currentLanguage = value.StartsWith("fa", StringComparison.OrdinalIgnoreCase) ? "fa-IR" : "en-US";
    }

    public static bool IsRtl => _currentLanguage.StartsWith("fa", StringComparison.OrdinalIgnoreCase);

    public static void Initialize(Assembly assembly)
    {
        _stringsEn = LoadFromEmbedded(assembly, "strings.en.json");
        _stringsFa = LoadFromEmbedded(assembly, "strings.fa.json");
    }

    public static string Get(string key)
    {
        if (IsRtl && _stringsFa.TryGetValue(key, out var faValue))
        {
            return faValue;
        }

        if (_stringsEn.TryGetValue(key, out var enValue))
        {
            return enValue;
        }

        return key;
    }

    public static string Format(string key, params object[] args)
    {
        string pattern = Get(key);
        try
        {
            return string.Format(pattern, args);
        }
        catch
        {
            return pattern;
        }
    }

    private static Dictionary<string, string> LoadFromEmbedded(Assembly assembly, string resourceName)
    {
        try
        {
            string? fullName = assembly.GetManifestResourceNames()
                .FirstOrDefault(n => n.EndsWith(resourceName, StringComparison.OrdinalIgnoreCase));

            if (fullName == null) return new Dictionary<string, string>(StringComparer.Ordinal);

            using var stream = assembly.GetManifestResourceStream(fullName);
            if (stream == null) return new Dictionary<string, string>(StringComparer.Ordinal);

            using var reader = new StreamReader(stream);
            string json = reader.ReadToEnd();

            var dict = JsonSerializer.Deserialize(json, StringsJsonContext.Default.DictionaryStringString);
            return dict != null
                ? new Dictionary<string, string>(dict, StringComparer.Ordinal)
                : new Dictionary<string, string>(StringComparer.Ordinal);
        }
        catch
        {
            return new Dictionary<string, string>(StringComparer.Ordinal);
        }
    }
}
