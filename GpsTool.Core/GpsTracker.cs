using GpsTool.Core.Nmea;

namespace GpsTool.Core;

/// <summary>
/// Folds a stream of NMEA messages into a <see cref="GpsSnapshot"/>. GSV cycles are tracked per talker
/// (GP, GL, GA, ...) so multi-constellation receivers accumulate rather than overwrite each other.
/// Not thread-safe; feed it from a single consumer.
/// </summary>
public sealed class GpsTracker(int minSignalToNoise = GpsTracker.DefaultMinSignalToNoise)
{
    public const int DefaultMinSignalToNoise = 30;

    private sealed class GsvCycle
    {
        public List<SatelliteInfo> Pending { get; } = [];
        public List<SatelliteInfo> Completed { get; private set; } = [];
        public int InView { get; set; }
        public int LastPage { get; set; }
        public bool Valid { get; set; }

        public bool Add(GsvMessage gsv)
        {
            InView = gsv.SatellitesInView;
            if (gsv.MessageNumber == 1)
            {
                Pending.Clear();
                Valid = true;
            }
            else if (!Valid || gsv.MessageNumber != LastPage + 1)
            {
                // A page was lost; discard the partial cycle until the next one starts.
                Valid = false;
                return false;
            }

            LastPage = gsv.MessageNumber;
            Pending.AddRange(gsv.Satellites.Where(s => s.SignalToNoise is not null));
            if (gsv.MessageNumber != gsv.TotalMessages)
            {
                return false;
            }

            Completed = [.. Pending];
            return true;
        }
    }

    private readonly Dictionary<string, GsvCycle> _cycles = [];
    private readonly Dictionary<(string Talker, string System), IReadOnlyList<int>> _used = [];

    public GpsSnapshot Snapshot { get; private set; } = new();

    /// <summary>Applies a message and returns the updated snapshot.</summary>
    public GpsSnapshot Apply(NmeaMessage message)
    {
        Snapshot = message switch
        {
            RmcMessage rmc => Snapshot with
            {
                TimeUtc = rmc.TimeUtc ?? Snapshot.TimeUtc,
                HasFix = rmc.HasFix ?? Snapshot.HasFix,
                Latitude = rmc.Latitude ?? Snapshot.Latitude,
                Longitude = rmc.Longitude ?? Snapshot.Longitude,
            },
            GgaMessage gga => Snapshot with { SatellitesInUse = gga.SatellitesInUse ?? Snapshot.SatellitesInUse },
            GsaMessage gsa => ApplyGsa(gsa),
            GsvMessage gsv => ApplyGsv(gsv),
            _ => Snapshot,
        };
        return Snapshot;
    }

    private GpsSnapshot ApplyGsa(GsaMessage gsa)
    {
        // Multi-GNSS receivers send one GSA per constellation; the union is what is used in the fix.
        _used[(gsa.Talker, gsa.SystemId)] = gsa.SatellitesUsed;
        var union = _used.Values.SelectMany(ids => ids).Distinct().Order().ToList();
        return Snapshot with
        {
            FixMode = gsa.Mode,
            UsedSatelliteIds = union,
            SatellitesInUse = union.Count > 0 ? union.Count : Snapshot.SatellitesInUse,
        };
    }

    private GpsSnapshot ApplyGsv(GsvMessage gsv)
    {
        if (!_cycles.TryGetValue(gsv.Talker, out var cycle))
        {
            _cycles[gsv.Talker] = cycle = new GsvCycle();
        }

        var completed = cycle.Add(gsv);
        var next = Snapshot with { SatellitesInView = _cycles.Values.Sum(c => c.InView) };
        if (!completed)
        {
            return next;
        }

        var all = _cycles.OrderBy(kv => kv.Key, StringComparer.Ordinal).SelectMany(kv => kv.Value.Completed).ToList();
        return next with
        {
            Satellites = all,
            SatellitesTracked = all.Count,
            SatellitesWithRequiredStrength = all.Count(s => s.SignalToNoise >= minSignalToNoise),
        };
    }
}
