using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using PeytonVault.Core.Configuration;

namespace PeytonVault.Mac.Theming;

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
            BgCanvas: Color.Parse("#031109"),
            BgCard: Color.Parse("#061B0F"),
            BgElevated: Color.Parse("#0A2917"),
            BorderSubtle: Color.Parse("#166534"),
            TextPrimary: Color.Parse("#7CFFB2"),
            TextSecondary: Color.Parse("#34D399"),
            TextMuted: Color.Parse("#1F8A52"),
            PrimaryAccent: Color.Parse("#22FF88"),
            PrimaryAccentHover: Color.Parse("#6EFFB0"),
            PrimaryAccentPressed: Color.Parse("#10B981"),
            PrimaryAccentForeground: Color.Parse("#021208"),
            PrimaryAccentTint: Color.Parse("#0A2E1A"),
            PrimaryAccentBorder: Color.Parse("#22FF88"),
            SecondaryAccent: Color.Parse("#38BDF8"),
            HeaderAccentStart: Color.Parse("#10B981"),
            HeaderAccentMid: Color.Parse("#22FF88"),
            HeaderAccentEnd: Color.Parse("#38BDF8")),

        new VaultTheme(
            Id: VaultThemeId.SapphireNight,
            DisplayName: "Vault-Tec Blue",
            Subtitle: "Deep CRT navy & cobalt phosphor",
            BgCanvas: Color.Parse("#040D1B"),
            BgCard: Color.Parse("#07162C"),
            BgElevated: Color.Parse("#0C2242"),
            BorderSubtle: Color.Parse("#1E4976"),
            TextPrimary: Color.Parse("#BAE6FD"),
            TextSecondary: Color.Parse("#7DD3FC"),
            TextMuted: Color.Parse("#3B82B6"),
            PrimaryAccent: Color.Parse("#38BDF8"),
            PrimaryAccentHover: Color.Parse("#7DD3FC"),
            PrimaryAccentPressed: Color.Parse("#0284C7"),
            PrimaryAccentForeground: Color.Parse("#03101E"),
            PrimaryAccentTint: Color.Parse("#0B2440"),
            PrimaryAccentBorder: Color.Parse("#38BDF8"),
            SecondaryAccent: Color.Parse("#818CF8"),
            HeaderAccentStart: Color.Parse("#0EA5E9"),
            HeaderAccentMid: Color.Parse("#38BDF8"),
            HeaderAccentEnd: Color.Parse("#818CF8")),

        new VaultTheme(
            Id: VaultThemeId.AmethystDusk,
            DisplayName: "Nuka-Grape Violet",
            Subtitle: "Dark CRT & amethyst phosphor",
            BgCanvas: Color.Parse("#0D0617"),
            BgCard: Color.Parse("#160B26"),
            BgElevated: Color.Parse("#211138"),
            BorderSubtle: Color.Parse("#5B21B6"),
            TextPrimary: Color.Parse("#EDE9FE"),
            TextSecondary: Color.Parse("#C4B5FD"),
            TextMuted: Color.Parse("#7E5BEF"),
            PrimaryAccent: Color.Parse("#C084FC"),
            PrimaryAccentHover: Color.Parse("#D8B4FE"),
            PrimaryAccentPressed: Color.Parse("#A855F7"),
            PrimaryAccentForeground: Color.Parse("#120521"),
            PrimaryAccentTint: Color.Parse("#281345"),
            PrimaryAccentBorder: Color.Parse("#C084FC"),
            SecondaryAccent: Color.Parse("#60A5FA"),
            HeaderAccentStart: Color.Parse("#818CF8"),
            HeaderAccentMid: Color.Parse("#C084FC"),
            HeaderAccentEnd: Color.Parse("#60A5FA")),

        new VaultTheme(
            Id: VaultThemeId.AuroraPride,
            DisplayName: "Appalachia Aurora",
            Subtitle: "Teal-green, sky blue & violet CRT",
            BgCanvas: Color.Parse("#041016"),
            BgCard: Color.Parse("#081A22"),
            BgElevated: Color.Parse("#0E2833"),
            BorderSubtle: Color.Parse("#155E75"),
            TextPrimary: Color.Parse("#CCFBF1"),
            TextSecondary: Color.Parse("#5EEAD4"),
            TextMuted: Color.Parse("#2A8C82"),
            PrimaryAccent: Color.Parse("#2DD4BF"),
            PrimaryAccentHover: Color.Parse("#5EEAD4"),
            PrimaryAccentPressed: Color.Parse("#0D9488"),
            PrimaryAccentForeground: Color.Parse("#031715"),
            PrimaryAccentTint: Color.Parse("#0D2F33"),
            PrimaryAccentBorder: Color.Parse("#2DD4BF"),
            SecondaryAccent: Color.Parse("#A78BFA"),
            HeaderAccentStart: Color.Parse("#22FF88"),
            HeaderAccentMid: Color.Parse("#38BDF8"),
            HeaderAccentEnd: Color.Parse("#A855F7")),

        new VaultTheme(
            Id: VaultThemeId.LavenderSage,
            DisplayName: "RobCo Sage-Grey",
            Subtitle: "Charcoal grey, sage & lavender CRT",
            BgCanvas: Color.Parse("#0E1113"),
            BgCard: Color.Parse("#151A1D"),
            BgElevated: Color.Parse("#1F262B"),
            BorderSubtle: Color.Parse("#3D4D4A"),
            TextPrimary: Color.Parse("#ECFDF5"),
            TextSecondary: Color.Parse("#A7F3D0"),
            TextMuted: Color.Parse("#6E8B82"),
            PrimaryAccent: Color.Parse("#6EE7B7"),
            PrimaryAccentHover: Color.Parse("#A7F3D0"),
            PrimaryAccentPressed: Color.Parse("#34D399"),
            PrimaryAccentForeground: Color.Parse("#071711"),
            PrimaryAccentTint: Color.Parse("#172C26"),
            PrimaryAccentBorder: Color.Parse("#6EE7B7"),
            SecondaryAccent: Color.Parse("#C084FC"),
            HeaderAccentStart: Color.Parse("#6EE7B7"),
            HeaderAccentMid: Color.Parse("#818CF8"),
            HeaderAccentEnd: Color.Parse("#C084FC"))
    ];

    public static VaultTheme GetTheme(VaultThemeId id) =>
        AllThemes.FirstOrDefault(t => t.Id == id) ?? AllThemes[0];

    public static void ApplyTheme(VaultThemeId id)
    {
        var theme = GetTheme(id);
        var resources = Application.Current?.Resources;
        if (resources is null)
        {
            return;
        }

        resources["BgCanvasBrush"] = new ImmutableSolidColorBrush(theme.BgCanvas);
        resources["BgCardBrush"] = new ImmutableSolidColorBrush(theme.BgCard);
        resources["BgElevatedBrush"] = new ImmutableSolidColorBrush(theme.BgElevated);
        resources["BorderSubtleBrush"] = new ImmutableSolidColorBrush(theme.BorderSubtle);
        resources["TextPrimaryBrush"] = new ImmutableSolidColorBrush(theme.TextPrimary);
        resources["TextSecondaryBrush"] = new ImmutableSolidColorBrush(theme.TextSecondary);
        resources["TextMutedBrush"] = new ImmutableSolidColorBrush(theme.TextMuted);

        resources["PrimaryAccentBrush"] = new ImmutableSolidColorBrush(theme.PrimaryAccent);
        resources["PrimaryAccentHoverBrush"] = new ImmutableSolidColorBrush(theme.PrimaryAccentHover);
        resources["PrimaryAccentPressedBrush"] = new ImmutableSolidColorBrush(theme.PrimaryAccentPressed);
        resources["PrimaryAccentForegroundBrush"] = new ImmutableSolidColorBrush(theme.PrimaryAccentForeground);
        resources["PrimaryAccentTintBrush"] = new ImmutableSolidColorBrush(theme.PrimaryAccentTint);
        resources["PrimaryAccentBorderBrush"] = new ImmutableSolidColorBrush(theme.PrimaryAccentBorder);
        resources["SecondaryAccentBrush"] = new ImmutableSolidColorBrush(theme.SecondaryAccent);

        var gradient = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
            GradientStops =
            [
                new GradientStop(theme.HeaderAccentStart, 0.0),
                new GradientStop(theme.HeaderAccentMid, 0.5),
                new GradientStop(theme.HeaderAccentEnd, 1.0)
            ]
        };
        resources["HeaderAccentGradientBrush"] = gradient;
    }
}
