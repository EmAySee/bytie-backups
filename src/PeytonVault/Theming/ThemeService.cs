using System.Windows;
using System.Windows.Media;
using PeytonVault.Core.Configuration;
using MediaColor = System.Windows.Media.Color;
using MediaColorConverter = System.Windows.Media.ColorConverter;
using WpfApplication = System.Windows.Application;

namespace PeytonVault.Theming;

/// <summary>
/// Provides 5 curated Pip-Boy CRT phosphor color schemes across greens, blues, purples, and greys.
/// </summary>
public static class ThemeService
{
    public static IReadOnlyList<VaultTheme> AllThemes { get; } =
    [
        new VaultTheme(
            Id: VaultThemeId.MidnightEmerald,
            DisplayName: "Pip-Boy Green",
            Subtitle: "Classic RobCo phosphor green",
            BgCanvas: Hex("#031109"),
            BgCard: Hex("#061B0F"),
            BgElevated: Hex("#0A2917"),
            BorderSubtle: Hex("#166534"),
            TextPrimary: Hex("#7CFFB2"),
            TextSecondary: Hex("#34D399"),
            TextMuted: Hex("#1F8A52"),
            PrimaryAccent: Hex("#22FF88"),
            PrimaryAccentHover: Hex("#6EFFB0"),
            PrimaryAccentPressed: Hex("#10B981"),
            PrimaryAccentForeground: Hex("#021208"),
            PrimaryAccentTint: Hex("#0A2E1A"),
            PrimaryAccentBorder: Hex("#22FF88"),
            SecondaryAccent: Hex("#38BDF8"),
            HeaderAccentStart: Hex("#10B981"),
            HeaderAccentMid: Hex("#22FF88"),
            HeaderAccentEnd: Hex("#38BDF8")),

        new VaultTheme(
            Id: VaultThemeId.SapphireNight,
            DisplayName: "Vault-Tec Blue",
            Subtitle: "Deep CRT navy & cobalt phosphor",
            BgCanvas: Hex("#040D1B"),
            BgCard: Hex("#07162C"),
            BgElevated: Hex("#0C2242"),
            BorderSubtle: Hex("#1E4976"),
            TextPrimary: Hex("#BAE6FD"),
            TextSecondary: Hex("#7DD3FC"),
            TextMuted: Hex("#3B82B6"),
            PrimaryAccent: Hex("#38BDF8"),
            PrimaryAccentHover: Hex("#7DD3FC"),
            PrimaryAccentPressed: Hex("#0284C7"),
            PrimaryAccentForeground: Hex("#03101E"),
            PrimaryAccentTint: Hex("#0B2440"),
            PrimaryAccentBorder: Hex("#38BDF8"),
            SecondaryAccent: Hex("#818CF8"),
            HeaderAccentStart: Hex("#0EA5E9"),
            HeaderAccentMid: Hex("#38BDF8"),
            HeaderAccentEnd: Hex("#818CF8")),

        new VaultTheme(
            Id: VaultThemeId.AmethystDusk,
            DisplayName: "Nuka-Grape Violet",
            Subtitle: "Dark CRT & amethyst phosphor",
            BgCanvas: Hex("#0D0617"),
            BgCard: Hex("#160B26"),
            BgElevated: Hex("#211138"),
            BorderSubtle: Hex("#5B21B6"),
            TextPrimary: Hex("#EDE9FE"),
            TextSecondary: Hex("#C4B5FD"),
            TextMuted: Hex("#7E5BEF"),
            PrimaryAccent: Hex("#C084FC"),
            PrimaryAccentHover: Hex("#D8B4FE"),
            PrimaryAccentPressed: Hex("#A855F7"),
            PrimaryAccentForeground: Hex("#120521"),
            PrimaryAccentTint: Hex("#281345"),
            PrimaryAccentBorder: Hex("#C084FC"),
            SecondaryAccent: Hex("#60A5FA"),
            HeaderAccentStart: Hex("#818CF8"),
            HeaderAccentMid: Hex("#C084FC"),
            HeaderAccentEnd: Hex("#60A5FA")),

        new VaultTheme(
            Id: VaultThemeId.AuroraPride,
            DisplayName: "Appalachia Aurora",
            Subtitle: "Teal-green, sky blue & violet CRT",
            BgCanvas: Hex("#041016"),
            BgCard: Hex("#081A22"),
            BgElevated: Hex("#0E2833"),
            BorderSubtle: Hex("#155E75"),
            TextPrimary: Hex("#CCFBF1"),
            TextSecondary: Hex("#5EEAD4"),
            TextMuted: Hex("#2A8C82"),
            PrimaryAccent: Hex("#2DD4BF"),
            PrimaryAccentHover: Hex("#5EEAD4"),
            PrimaryAccentPressed: Hex("#0D9488"),
            PrimaryAccentForeground: Hex("#031715"),
            PrimaryAccentTint: Hex("#0D2F33"),
            PrimaryAccentBorder: Hex("#2DD4BF"),
            SecondaryAccent: Hex("#A78BFA"),
            HeaderAccentStart: Hex("#22FF88"),
            HeaderAccentMid: Hex("#38BDF8"),
            HeaderAccentEnd: Hex("#A855F7")),

        new VaultTheme(
            Id: VaultThemeId.LavenderSage,
            DisplayName: "RobCo Sage-Grey",
            Subtitle: "Charcoal grey, sage & lavender CRT",
            BgCanvas: Hex("#0E1113"),
            BgCard: Hex("#151A1D"),
            BgElevated: Hex("#1F262B"),
            BorderSubtle: Hex("#3D4D4A"),
            TextPrimary: Hex("#ECFDF5"),
            TextSecondary: Hex("#A7F3D0"),
            TextMuted: Hex("#6E8B82"),
            PrimaryAccent: Hex("#6EE7B7"),
            PrimaryAccentHover: Hex("#A7F3D0"),
            PrimaryAccentPressed: Hex("#34D399"),
            PrimaryAccentForeground: Hex("#071711"),
            PrimaryAccentTint: Hex("#172C26"),
            PrimaryAccentBorder: Hex("#6EE7B7"),
            SecondaryAccent: Hex("#C084FC"),
            HeaderAccentStart: Hex("#6EE7B7"),
            HeaderAccentMid: Hex("#818CF8"),
            HeaderAccentEnd: Hex("#C084FC"))
    ];

    public static VaultTheme GetTheme(VaultThemeId id) =>
        AllThemes.FirstOrDefault(t => t.Id == id) ?? AllThemes[0];

    public static void ApplyTheme(VaultThemeId id)
    {
        var theme = GetTheme(id);
        var resources = WpfApplication.Current?.Resources;
        if (resources is null)
        {
            return;
        }

        SetBrush(resources, "BgCanvasBrush", theme.BgCanvas);
        SetBrush(resources, "BgCardBrush", theme.BgCard);
        SetBrush(resources, "BgElevatedBrush", theme.BgElevated);
        SetBrush(resources, "BorderSubtleBrush", theme.BorderSubtle);
        SetBrush(resources, "TextPrimaryBrush", theme.TextPrimary);
        SetBrush(resources, "TextSecondaryBrush", theme.TextSecondary);
        SetBrush(resources, "TextMutedBrush", theme.TextMuted);

        SetBrush(resources, "PrimaryAccentBrush", theme.PrimaryAccent);
        SetBrush(resources, "PrimaryAccentHoverBrush", theme.PrimaryAccentHover);
        SetBrush(resources, "PrimaryAccentPressedBrush", theme.PrimaryAccentPressed);
        SetBrush(resources, "PrimaryAccentForegroundBrush", theme.PrimaryAccentForeground);
        SetBrush(resources, "PrimaryAccentTintBrush", theme.PrimaryAccentTint);
        SetBrush(resources, "PrimaryAccentBorderBrush", theme.PrimaryAccentBorder);
        SetBrush(resources, "SecondaryAccentBrush", theme.SecondaryAccent);

        var gradient = new LinearGradientBrush
        {
            StartPoint = new System.Windows.Point(0, 0),
            EndPoint = new System.Windows.Point(1, 0)
        };
        gradient.GradientStops.Add(new GradientStop(theme.HeaderAccentStart, 0.0));
        gradient.GradientStops.Add(new GradientStop(theme.HeaderAccentMid, 0.5));
        gradient.GradientStops.Add(new GradientStop(theme.HeaderAccentEnd, 1.0));
        gradient.Freeze();
        resources["HeaderAccentGradientBrush"] = gradient;
    }

    private static void SetBrush(ResourceDictionary resources, string key, MediaColor color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        resources[key] = brush;
    }

    private static MediaColor Hex(string hex) =>
        (MediaColor)MediaColorConverter.ConvertFromString(hex);
}
