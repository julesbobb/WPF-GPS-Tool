using System.Windows.Media;
using GpsTool.Core;
using GpsTool.Core.Nmea;

namespace GpsTool.Wpf;

/// <summary>Display data for one satellite in the signal bars and sky plot.</summary>
public sealed class SatelliteViewModel(SatelliteInfo info, bool usedInFix, int minSnr)
{
    public const double BarMaxHeight = 100;
    public const double SkyRadius = 90;
    public const double SkyMarkerSize = 18;

    private static readonly Brush Strong = Freeze(Brushes.SeaGreen);
    private static readonly Brush Weak = Freeze(Brushes.Orange);
    private static readonly Brush None = Freeze(Brushes.Gray);

    public int Id => info.Id;
    public int Snr => info.SignalToNoise ?? 0;
    public bool UsedInFix => usedInFix;
    public double BarHeight => Math.Min(Snr, 99) / 99.0 * BarMaxHeight;
    public Brush Fill => Snr >= minSnr ? Strong : Snr > 0 ? Weak : None;
    public double Opacity => usedInFix ? 1.0 : 0.55;

    // Canvas offsets for a marker centred on a 200x200 plot.
    public double SkyX => Center + SkyRadius * Position.X - SkyMarkerSize / 2;
    public double SkyY => Center + SkyRadius * Position.Y - SkyMarkerSize / 2;
    public bool HasPosition => info.Azimuth is not null && info.Elevation is not null;

    public const double Center = 100;

    private (double X, double Y) Position =>
        HasPosition ? SkyPlot.ToUnitCircle(info.Azimuth!.Value, info.Elevation!.Value) : (0, 0);

    private static Brush Freeze(Brush b)
    {
        b.Freeze();
        return b;
    }
}
