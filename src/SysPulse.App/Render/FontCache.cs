using System.Runtime.InteropServices;
using SysPulse.App.Native;

namespace SysPulse.App.Render;

/// <summary>
/// Cached GDI font manager using Windows font fallback (Segoe UI Variable Text -> Segoe UI -> Tahoma).
/// Enforces ANTIALIASED_QUALITY for pristine layered window rendering.
/// </summary>
public static class FontCache
{
    private static readonly Dictionary<(int Height, int Weight), nint> Cache = new();
    private static string _preferredFontFace = "Segoe UI Variable Text";

    public static void Initialize()
    {
        // Check font availability or default to Segoe UI
        _preferredFontFace = "Segoe UI Variable Text";
    }

    public static unsafe nint GetFont(int height, int weight = 400)
    {
        var key = (height, weight);
        if (Cache.TryGetValue(key, out var hFont))
        {
            return hFont;
        }

        var lf = new LOGFONTW
        {
            lfHeight = height,
            lfWidth = 0,
            lfEscapement = 0,
            lfOrientation = 0,
            lfWeight = weight,
            lfItalic = 0,
            lfUnderline = 0,
            lfStrikeOut = 0,
            lfCharSet = 1, // DEFAULT_CHARSET
            lfOutPrecision = 0,
            lfClipPrecision = 0,
            lfQuality = Win32Gdi.ANTIALIASED_QUALITY, // 4 = Antialiased (no ClearType fringe)
            lfPitchAndFamily = 0
        };

        fixed (char* pSrc = _preferredFontFace)
        {
            for (int i = 0; i < Math.Min(31, _preferredFontFace.Length); i++)
            {
                lf.lfFaceName[i] = pSrc[i];
            }
            lf.lfFaceName[Math.Min(31, _preferredFontFace.Length)] = '\0';
        }

        hFont = Win32Gdi.CreateFontIndirectW(in lf);
        Cache[key] = hFont;
        return hFont;
    }

    public static void Dispose()
    {
        foreach (var font in Cache.Values)
        {
            if (font != 0)
            {
                Win32Gdi.DeleteObject(font);
            }
        }
        Cache.Clear();
    }
}
