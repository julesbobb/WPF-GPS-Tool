using System.Globalization;

namespace GpsTool.Core.Nmea;

/// <summary>Decodes the NMEA sentences the tool cares about into strongly typed messages.</summary>
public static class NmeaParser
{
    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

    /// <summary>Returns true when the line is a valid sentence from a known talker (GP, GN, GL, GA, ...).</summary>
    public static bool IsNmeaLine(string? line) =>
        NmeaSentence.TryParse(line, out var s) && s.Talker is "GP" or "GN" or "GL" or "GA" or "GB" or "BD";

    /// <summary>Parses a raw line. Returns null for invalid, unsupported or malformed sentences.</summary>
    public static NmeaMessage? Parse(string? line, DateTime? utcNow = null)
    {
        if (!NmeaSentence.TryParse(line, out var s))
        {
            return null;
        }

        try
        {
            return s.Type switch
            {
                "RMC" => ParseRmc(s, utcNow ?? DateTime.UtcNow),
                "GGA" => new GgaMessage(Int(s.Field(6))),
                "GSA" => ParseGsa(s),
                "GSV" => ParseGsv(s),
                _ => null,
            };
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private static RmcMessage ParseRmc(NmeaSentence s, DateTime today)
    {
        var status = s.Field(1);
        return new RmcMessage(
            ParseTime(s.Field(0), ParseDate(s.Field(8)) ?? today),
            status switch { "A" => true, "V" => false, _ => null },
            ParseCoordinate(s.Field(2), s.Field(3), 2),
            ParseCoordinate(s.Field(4), s.Field(5), 3));
    }

    private static GsaMessage ParseGsa(NmeaSentence s)
    {
        var mode = s.Field(1) switch
        {
            "1" => FixMode.NoFix,
            "2" => FixMode.Fix2D,
            "3" => FixMode.Fix3D,
            _ => FixMode.Unknown,
        };
        var used = Enumerable.Range(2, 12).Select(i => Int(s.Field(i))).OfType<int>().ToList();
        return new GsaMessage(mode, used, s.Talker, s.Field(17));
    }

    private static GsvMessage ParseGsv(NmeaSentence s)
    {
        var sats = new List<SatelliteInfo>();
        for (var i = 3; i < s.Fields.Count; i += 4)
        {
            if (Int(s.Field(i)) is not { } id)
            {
                continue;
            }
            sats.Add(new SatelliteInfo(id, Int(s.Field(i + 1)), Int(s.Field(i + 2)), Int(s.Field(i + 3)), s.Talker));
        }

        return new GsvMessage(
            s.Talker,
            Int(s.Field(0)) ?? 0,
            Int(s.Field(1)) ?? 0,
            Int(s.Field(2)) ?? 0,
            sats);
    }

    private static int? Int(string value) =>
        int.TryParse(value, NumberStyles.Integer, Culture, out var i) ? i : null;

    /// <summary>Parses the RMC ddMMyy date field.</summary>
    private static DateTime? ParseDate(string value)
    {
        if (value.Length != 6
            || !int.TryParse(value.AsSpan(0, 2), NumberStyles.None, Culture, out var d)
            || !int.TryParse(value.AsSpan(2, 2), NumberStyles.None, Culture, out var m)
            || !int.TryParse(value.AsSpan(4, 2), NumberStyles.None, Culture, out var y)
            || m is < 1 or > 12 || d < 1 || d > DateTime.DaysInMonth(y < 80 ? 2000 + y : 1900 + y, m))
        {
            return null;
        }

        return new DateTime(y < 80 ? 2000 + y : 1900 + y, m, d);
    }

    private static DateTime? ParseTime(string value, DateTime today)
    {
        if (value.Length < 6
            || !int.TryParse(value.AsSpan(0, 2), NumberStyles.None, Culture, out var h)
            || !int.TryParse(value.AsSpan(2, 2), NumberStyles.None, Culture, out var m)
            || !int.TryParse(value.AsSpan(4, 2), NumberStyles.None, Culture, out var sec)
            || h > 23 || m > 59 || sec > 59)
        {
            return null;
        }

        var ms = 0;
        if (value.Length > 7 && double.TryParse(value.AsSpan(6), NumberStyles.Float, Culture, out var frac))
        {
            ms = (int)(frac * 1000);
        }

        return new DateTime(today.Year, today.Month, today.Day, h, m, sec, ms, DateTimeKind.Utc);
    }

    /// <summary>Converts NMEA (d)ddmm.mmmm plus hemisphere into decimal degrees.</summary>
    private static GeoCoordinate? ParseCoordinate(string value, string hemisphere, int degreeDigits)
    {
        if (value.Length <= degreeDigits || hemisphere.Length != 1
            || !int.TryParse(value.AsSpan(0, degreeDigits), NumberStyles.None, Culture, out var deg)
            || !double.TryParse(value.AsSpan(degreeDigits), NumberStyles.Float, Culture, out var min))
        {
            return null;
        }

        return new GeoCoordinate(deg + min / 60.0, char.ToUpperInvariant(hemisphere[0]));
    }
}
