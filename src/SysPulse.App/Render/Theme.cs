namespace SysPulse.App.Render;

/// <summary>
/// 2026 Ultra-Modern Obsidian Glass & Neon UI Theme Palette.
/// Pure Win32 GDI COLORREF (0x00BBGGRR) and DIB 32-bit BGRA color definitions.
/// </summary>
public static class Theme
{
    // Deep Obsidian / Slate Base Colors (COLORREF: 0x00BBGGRR)
    public const uint ColorBackground = 0x00130D0B;       // #0B0D13 - Deep Obsidian Background
    public const uint ColorSidebar = 0x001A1210;          // #10121A - Dark Sidebar Rail
    public const uint ColorCard = 0x00221613;             // #131622 - Elevated Acrylic Card Surface
    public const uint ColorCardHover = 0x002D1E1A;        // #1A1E2D - Card Hover State
    public const uint ColorCardBorder = 0x00382620;       // #202638 - 1px Border Accent
    public const uint ColorHeaderBar = 0x0018110F;        // #0F1118 - Header Bar Background

    // Crisp Typography
    public const uint ColorTextPrimary = 0x00FAF3F0;       // #F0F3FA - Crisp Bright White-Slate
    public const uint ColorTextSecondary = 0x009B857E;     // #7E859B - Cool Muted Slate Subtext
    public const uint ColorTextMuted = 0x005E514B;         // #4B515E - Dimmed Text

    // 2026 Vibrant Neon Accents
    public const uint ColorAccentCyan = 0x00FFE500;       // #00E5FF - Neon Electric Cyan (CPU / Main)
    public const uint ColorAccentPurple = 0x00F755A8;     // #A855F7 - Neon Purple / Violet (RAM)
    public const uint ColorNeonGreen = 0x0081B910;        // #10B981 - Neon Emerald Green (GPU / Healthy)
    public const uint ColorNeonAmber = 0x000B9EF5;        // #F59E0B - Neon Amber (Disk)
    public const uint ColorNeonCoral = 0x004444EF;        // #EF4444 - Neon Coral / Red (Kill / Alert)
    public const uint ColorBlueActive = 0x0038231A;       // #1A2338 - Active Nav Item Background

    // UI States / Selection / Rings
    public const uint ColorSelection = 0x0034231B;        // #1B2334 - Selected Row Highlight
    public const uint ColorPillBg = 0x00261C18;           // #181C26 - Badge / Pill Background
    public const uint ColorProgressBg = 0x00241A17;       // #171A24 - Empty Gauge Track Ring
    public const uint ColorSearchBg = 0x001E1513;         // #13151E - Search Box Background

    // 32-bit BGRA format for LayeredSurface DIBs
    public const uint BgraBackground = 0xF5130D0B;
    public const uint BgraCardSurface = 0xF2221613;
    public const uint BgraCardBorder = 0xFF382620;
    public const uint BgraTextPrimary = 0xFFFAF3F0;
    public const uint BgraTextSecondary = 0xFF9B857E;
    public const uint BgraNeonGreen = 0xFF81B910;
    public const uint BgraNeonAmber = 0xFF0B9EF5;
    public const uint BgraNeonCoral = 0xFF4444EF;
    public const uint BgraAccentCyan = 0xFFFFE500;
    public const uint BgraAccentPurple = 0xFFF755A8;
    public const uint BgraAccentViolet = BgraAccentPurple;
    public const uint ColorAccentViolet = ColorAccentPurple;

    // Legacy Aliases
    public const uint ColorRefBackground = ColorBackground;
    public const uint ColorRefCard = ColorCard;
    public const uint ColorRefTextPrimary = ColorTextPrimary;
    public const uint ColorRefTextSecondary = ColorTextSecondary;
    public const uint ColorRefNormal = ColorNeonGreen;
    public const uint ColorRefWarning = ColorNeonAmber;
    public const uint ColorRefCritical = ColorNeonCoral;
    public const uint ColorRefAccent = ColorAccentCyan;
}
