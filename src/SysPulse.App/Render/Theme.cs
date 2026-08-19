namespace SysPulse.App.Render;

/// <summary>
/// SysPulse 2026 visual system: deep navy surfaces, subtle glass borders and
/// restrained neon accents. Values are COLORREF (0x00BBGGRR).
/// </summary>
public static class Theme
{
    public const uint ColorBackground = 0x00110D08;      // near-black navy with warm cinematic undertone
    public const uint ColorBackgroundGlowBlue = 0x00231306;
    public const uint ColorBackgroundGlowAmber = 0x00124186;
    public const uint ColorShell = 0x000A101B;
    public const uint ColorSidebar = 0x000C1421;
    public const uint ColorCard = 0x00101725;
    public const uint ColorCardRaised = 0x0015202F;
    public const uint ColorCardHover = 0x001E2C42;
    public const uint ColorCardBorder = 0x003A4B67;
    public const uint ColorGlassBorder = 0x00645A45;
    public const uint ColorDivider = 0x001C2A3C;
    public const uint ColorHeaderBar = 0x00121A27;

    public const uint ColorTextPrimary = 0x00F8FAFF;
    public const uint ColorTextSecondary = 0x00B7C3D7;
    public const uint ColorTextMuted = 0x0077869D;
    public const uint ColorTextDim = 0x0057657B;

    public const uint ColorAccentCyan = 0x00E7A42B;      // #2BA4E7
    public const uint ColorAccentPurple = 0x00C97CFF;    // #FF7CC9
    public const uint ColorNeonGreen = 0x0058D89B;       // #9BD858
    public const uint ColorNeonAmber = 0x0019A8FF;       // #FFA819
    public const uint ColorNeonCoral = 0x004B5CFF;       // #FF5C4B
    public const uint ColorBlueActive = 0x0020264A;
    public const uint ColorSelection = 0x00192536;
    public const uint ColorPillBg = 0x00192336;
    public const uint ColorProgressBg = 0x001A263B;
    public const uint ColorSearchBg = 0x00131D31;

    public const uint BgraBackground = 0xF520100B;
    public const uint BgraCardSurface = 0xF52C1A12;
    public const uint BgraCardBorder = 0xFF4F3425;
    public const uint BgraTextPrimary = 0xFFFCF8F6;
    public const uint BgraTextSecondary = 0xFFD0BCB2;
    public const uint BgraNeonGreen = 0xFF9BD858;
    public const uint BgraNeonAmber = 0xFFFFA819;
    public const uint BgraNeonCoral = 0xFFFF5C4B;
    public const uint BgraAccentCyan = 0xFFE7A42B;
    public const uint BgraAccentPurple = 0xFFC97CFF;
    public const uint BgraAccentViolet = BgraAccentPurple;
    public const uint ColorAccentViolet = ColorAccentPurple;

    public const uint ColorRefBackground = ColorBackground;
    public const uint ColorRefCard = ColorCard;
    public const uint ColorRefTextPrimary = ColorTextPrimary;
    public const uint ColorRefTextSecondary = ColorTextSecondary;
    public const uint ColorRefNormal = ColorNeonGreen;
    public const uint ColorRefWarning = ColorNeonAmber;
    public const uint ColorRefCritical = ColorNeonCoral;
    public const uint ColorRefAccent = ColorAccentCyan;
}
