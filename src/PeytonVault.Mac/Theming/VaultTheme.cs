using Avalonia.Media;
using Avalonia.Media.Immutable;
using PeytonVault.Core.Configuration;

namespace PeytonVault.Mac.Theming;

public sealed record VaultTheme(
    VaultThemeId Id,
    string DisplayName,
    string Subtitle,
    Color BgCanvas,
    Color BgCard,
    Color BgElevated,
    Color BorderSubtle,
    Color TextPrimary,
    Color TextSecondary,
    Color TextMuted,
    Color PrimaryAccent,
    Color PrimaryAccentHover,
    Color PrimaryAccentPressed,
    Color PrimaryAccentForeground,
    Color PrimaryAccentTint,
    Color PrimaryAccentBorder,
    Color SecondaryAccent,
    Color HeaderAccentStart,
    Color HeaderAccentMid,
    Color HeaderAccentEnd)
{
    public IBrush SwatchPrimaryBrush { get; } = new ImmutableSolidColorBrush(PrimaryAccent);

    public IBrush SwatchSecondaryBrush { get; } = new ImmutableSolidColorBrush(SecondaryAccent);

    public IBrush SwatchSurfaceBrush { get; } = new ImmutableSolidColorBrush(BgCard);
}
