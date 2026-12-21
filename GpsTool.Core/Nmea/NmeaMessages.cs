namespace GpsTool.Core.Nmea;

public enum FixMode { Unknown, NoFix, Fix2D, Fix3D }

public abstract record NmeaMessage;

/// <summary>Recommended minimum navigation data (RMC).</summary>
public sealed record RmcMessage(
    DateTime? TimeUtc,
    bool? HasFix,
    GeoCoordinate? Latitude,
    GeoCoordinate? Longitude) : NmeaMessage;

/// <summary>Fix data (GGA).</summary>
public sealed record GgaMessage(int? SatellitesInUse) : NmeaMessage;

/// <summary>DOP and active satellites (GSA).</summary>
public sealed record GsaMessage(FixMode Mode, IReadOnlyList<int> SatellitesUsed, string Talker = "", string SystemId = "") : NmeaMessage;

/// <summary>One page of satellites in view (GSV).</summary>
public sealed record GsvMessage(
    string Talker,
    int TotalMessages,
    int MessageNumber,
    int SatellitesInView,
    IReadOnlyList<SatelliteInfo> Satellites) : NmeaMessage;

public sealed record SatelliteInfo(int Id, int? Elevation, int? Azimuth, int? SignalToNoise, string Talker = "");

/// <summary>A latitude or longitude in decimal degrees.</summary>
public readonly record struct GeoCoordinate(double Degrees, char Hemisphere)
{
    public double Signed => Hemisphere is 'S' or 'W' ? -Degrees : Degrees;

    public override string ToString() => $"{Degrees:F5}° {Hemisphere}";
}
