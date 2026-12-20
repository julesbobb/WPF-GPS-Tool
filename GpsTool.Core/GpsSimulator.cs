using System.Globalization;
using System.Runtime.CompilerServices;
using GpsTool.Core.Nmea;

namespace GpsTool.Core;

/// <summary>
/// Generates a realistic, continuously evolving NMEA stream: the receiver starts with no fix, acquires 2D
/// then 3D, satellites move across the sky with fluctuating signal strength, and the position drifts slightly.
/// </summary>
public sealed class GpsSimulator
{
    public const int NoFixTicks = 3;
    public const int Fix2DTicks = 7;

    private sealed class SimSatellite(int id, double phase, double phaseRate, double azimuth, double azimuthRate, double baseSnr)
    {
        public int Id => id;
        public double Phase = phase;
        public double Azimuth = azimuth;
        public int Elevation { get; private set; }
        public int? Snr { get; private set; }

        public void Advance(Random rng, bool acquiring)
        {
            Phase += phaseRate;
            Azimuth = (Azimuth + azimuthRate) % 360;
            Elevation = (int)Math.Round(5 + 80 * (0.5 + 0.5 * Math.Sin(Phase)));

            // Low satellites are weak; very low ones drop out entirely.
            var elevationFactor = 0.45 + 0.55 * Elevation / 90.0;
            var snr = baseSnr * elevationFactor + rng.NextDouble() * 6 - 3;
            if (acquiring)
            {
                snr *= 0.5;
            }
            Snr = Elevation < 8 && rng.NextDouble() < 0.5 ? null : Math.Clamp((int)Math.Round(snr), 0, 55);
        }
    }

    private readonly Random _rng;
    private readonly Func<DateTime> _clock;
    private readonly List<SimSatellite> _satellites;
    private double _latitude = 48.1173;
    private double _longitude = 11.5167;
    private int _tick;

    public GpsSimulator(int? seed = null, Func<DateTime>? clock = null)
    {
        _rng = seed is { } s ? new Random(s) : new Random();
        _clock = clock ?? (() => DateTime.UtcNow);
        _satellites = Enumerable.Range(0, 11)
            .Select(i => new SimSatellite(
                id: new[] { 2, 5, 7, 9, 12, 14, 17, 21, 25, 29, 31 }[i],
                phase: _rng.NextDouble() * Math.PI * 2,
                phaseRate: 0.01 + _rng.NextDouble() * 0.03,
                azimuth: _rng.NextDouble() * 360,
                azimuthRate: 0.2 + _rng.NextDouble() * 0.8,
                baseSnr: 28 + _rng.NextDouble() * 20))
            .ToList();
    }

    /// <summary>Advances the simulation one second and returns that second's sentences.</summary>
    public IReadOnlyList<string> NextSecond()
    {
        _tick++;
        var mode = _tick <= NoFixTicks ? FixMode.NoFix : _tick <= Fix2DTicks ? FixMode.Fix2D : FixMode.Fix3D;
        foreach (var sat in _satellites)
        {
            sat.Advance(_rng, acquiring: mode == FixMode.NoFix);
        }

        if (mode != FixMode.NoFix)
        {
            _latitude += (_rng.NextDouble() - 0.5) * 0.00002;
            _longitude += (_rng.NextDouble() - 0.5) * 0.00002;
        }

        var visible = _satellites.Where(s => s.Snr is not null).ToList();
        var used = mode switch
        {
            FixMode.Fix3D => visible.Where(s => s.Snr >= 25).Take(12).ToList(),
            FixMode.Fix2D => visible.OrderByDescending(s => s.Snr).Take(3).ToList(),
            _ => [],
        };

        var sentences = new List<string> { Gga(mode, used.Count), Gsa(mode, used), Rmc(mode) };
        sentences.AddRange(Gsv());
        return sentences;
    }

    /// <summary>Streams sentences with a pause after each second's burst, until cancelled.</summary>
    public async IAsyncEnumerable<string> StreamAsync(TimeSpan? interval = null, [EnumeratorCancellation] CancellationToken ct = default)
    {
        var delay = interval ?? TimeSpan.FromSeconds(1);
        while (!ct.IsCancellationRequested)
        {
            foreach (var line in NextSecond())
            {
                yield return line;
            }
            await Task.Delay(delay, ct);
        }
    }

    private static string Frame(string body) => $"${body}*{NmeaSentence.ComputeChecksum(body):X2}";

    private static string Fmt(double v, int decimals) => v.ToString("F" + decimals, CultureInfo.InvariantCulture);

    private static string Coordinate(double degrees, int degreeDigits)
    {
        var deg = (int)degrees;
        var minutes = (degrees - deg) * 60;
        return deg.ToString(new string('0', degreeDigits), CultureInfo.InvariantCulture) + Fmt(minutes, 4).PadLeft(7, '0');
    }

    private string TimeField() => _clock().ToString("HHmmss.00", CultureInfo.InvariantCulture);

    private string Position() =>
        $"{Coordinate(_latitude, 2)},N,{Coordinate(_longitude, 3)},E";

    private string Gga(FixMode mode, int sats) => Frame(
        $"GPGGA,{TimeField()},{(mode == FixMode.NoFix ? ",,,," : Position() + ",")}{(mode == FixMode.NoFix ? 0 : 1)},{sats:00},0.9,545.4,M,46.9,M,,");

    private static string Gsa(FixMode mode, List<SimSatellite> used)
    {
        var ids = Enumerable.Range(0, 12).Select(i => i < used.Count ? used[i].Id.ToString("00") : "");
        var fix = mode switch { FixMode.Fix3D => 3, FixMode.Fix2D => 2, _ => 1 };
        return Frame($"GPGSA,A,{fix},{string.Join(',', ids)},2.5,1.3,2.1");
    }

    private string Rmc(FixMode mode)
    {
        var date = _clock().ToString("ddMMyy", CultureInfo.InvariantCulture);
        return mode == FixMode.NoFix
            ? Frame($"GPRMC,{TimeField()},V,,,,,,,{date},,")
            : Frame($"GPRMC,{TimeField()},A,{Position()},{Fmt(_rng.NextDouble() * 0.4, 1)},{Fmt(_rng.NextDouble() * 360, 1)},{date},,");
    }

    private IEnumerable<string> Gsv()
    {
        var pages = (_satellites.Count + 3) / 4;
        for (var page = 0; page < pages; page++)
        {
            var blocks = _satellites.Skip(page * 4).Take(4)
                .Select(s => $"{s.Id:00},{s.Elevation:00},{(int)s.Azimuth:000},{s.Snr?.ToString("00", CultureInfo.InvariantCulture)}");
            yield return Frame($"GPGSV,{pages},{page + 1},{_satellites.Count:00},{string.Join(',', blocks)}");
        }
    }
}
