namespace SysPulse.App.Render;

/// <summary>
/// SysPulse 2026 visual system: deep navy surfaces, subtle glass borders and
/// restrained neon accents. Values are COLORREF (0x00BBGGRR).
/// </summary>
public static class Theme
{
    public const uint ColorBackground = 0x000B1020;      // #20100B-ish deep navy
    public const uint ColorSidebar = 0x000D1426;
    public const uint ColorCard = 0x00121A2C;
    public const uint ColorCardRaised = 0x00162032;
    public const uint ColorCardHover = 0x001C2740;
    public const uint ColorCardBorder = 0x0025344F;
    public const uint ColorDivider = 0x001A2940;
    public const uint ColorHeaderBar = 0x000F1728;

    public const uint ColorTextPrimary = 0x00F6F8FC;
    public const uint ColorTextSecondary = 0x00B2BCD0;
    public const uint ColorTextMuted = 0x006C7890;
    public const uint ColorTextDim = 0x004A566D;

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
