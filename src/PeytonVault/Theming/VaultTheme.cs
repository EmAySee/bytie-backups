using System.Windows.Media;
using PeytonVault.Core.Configuration;
using MediaBrush = System.Windows.Media.Brush;
using MediaColor = System.Windows.Media.Color;

namespace PeytonVault.Theming;

public sealed record VaultTheme(
    VaultThemeId Id,
    string DisplayName,
    string Subtitle,
    MediaColor BgCanvas,
    MediaColor BgCard,
    MediaColor BgElevated,
    MediaColor BorderSubtle,
    MediaColor TextPrimary,
    MediaColor TextSecondary,
    MediaColor TextMuted,
    MediaColor PrimaryAccent,
    MediaColor PrimaryAccentHover,
    MediaColor PrimaryAccentPressed,
    MediaColor PrimaryAccentForeground,
    MediaColor PrimaryAccentTint,
    MediaColor PrimaryAccentBorder,
    MediaColor SecondaryAccent,
    MediaColor HeaderAccentStart,
    MediaColor HeaderAccentMid,
    MediaColor HeaderAccentEnd)
{
    public MediaBrush SwatchPrimaryBrush { get; } = CreateFrozenBrush(PrimaryAccent);

    public MediaBrush SwatchSecondaryBrush { get; } = CreateFrozenBrush(SecondaryAccent);

    public MediaBrush SwatchSurfaceBrush { get; } = CreateFrozenBrush(BgCard);

    private static SolidColorBrush CreateFrozenBrush(MediaColor color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
