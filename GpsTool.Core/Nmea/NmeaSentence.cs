namespace GpsTool.Core.Nmea;

/// <summary>A raw NMEA 0183 sentence split into its talker, type and data fields.</summary>
public sealed record NmeaSentence(string Talker, string Type, IReadOnlyList<string> Fields)
{
    /// <summary>Computes the NMEA checksum (XOR of all characters between '$' and '*').</summary>
    public static byte ComputeChecksum(ReadOnlySpan<char> body)
    {
        byte checksum = 0;
        foreach (var c in body)
        {
            checksum ^= (byte)c;
        }
        return checksum;
    }

    /// <summary>
    /// Parses a line such as <c>$GPGGA,...*47</c>. A sentence without a checksum is accepted;
    /// one with an incorrect checksum is rejected.
    /// </summary>
    public static bool TryParse(string? line, out NmeaSentence sentence)
    {
        sentence = null!;
        if (string.IsNullOrWhiteSpace(line))
        {
            return false;
        }

        var span = line.AsSpan().Trim();
        if (span.Length < 6 || span[0] != '$')
        {
            return false;
        }

        span = span[1..];
        var star = span.IndexOf('*');
        ReadOnlySpan<char> body = span;
        if (star >= 0)
        {
            body = span[..star];
            if (!byte.TryParse(span[(star + 1)..], System.Globalization.NumberStyles.HexNumber,
                    System.Globalization.CultureInfo.InvariantCulture, out var expected)
                || expected != ComputeChecksum(body))
            {
                return false;
            }
        }

        var parts = body.ToString().Split(',');
        var address = parts[0];
        if (address.Length < 5)
        {
            return false;
        }

        sentence = new NmeaSentence(address[..2], address[2..], parts[1..]);
        return true;
    }

    /// <summary>Returns the field at <paramref name="index"/> or an empty string when absent.</summary>
    public string Field(int index) => index >= 0 && index < Fields.Count ? Fields[index] : string.Empty;
}
