using GpsTool.Core.Nmea;

namespace GpsTool.Core;

/// <summary>Immutable view of everything currently known about the receiver.</summary>
public sealed record GpsSnapshot
{
    public GeoCoordinate? Latitude { get; init; }
    public GeoCoordinate? Longitude { get; init; }
    public DateTime? TimeUtc { get; init; }
    public bool? HasFix { get; init; }
    public FixMode FixMode { get; init; }
    public int? SatellitesInUse { get; init; }
    public int SatellitesInView { get; init; }

    /// <summary>Satellites reported in the last complete GSV cycle.</summary>
    public int SatellitesTracked { get; init; }

    /// <summary>Satellites in the last complete GSV cycle with SNR at or above the threshold.</summary>
    public int SatellitesWithRequiredStrength { get; init; }

    /// <summary>IDs of satellites used in the current position fix (from GSA).</summary>
    public IReadOnlyList<int> UsedSatelliteIds { get; init; } = [];

    public IReadOnlyList<SatelliteInfo> Satellites { get; init; } = [];
}
