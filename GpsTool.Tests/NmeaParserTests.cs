using GpsTool.Core.Nmea;

namespace GpsTool.Tests;

public class NmeaParserTests
{
    [Fact]
    public void Checksum_MatchesKnownSentence() =>
        Assert.True(NmeaSentence.TryParse("$GPGLL,4916.45,N,12311.12,W,225444,A*31", out _));

    [Fact]
    public void BadChecksum_IsRejected() =>
        Assert.False(NmeaSentence.TryParse("$GPGLL,4916.45,N,12311.12,W,225444,A*00", out _));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("garbage")]
    [InlineData("GPGGA,no,dollar")]
    public void NonNmeaInput_IsRejected(string? line)
    {
        Assert.False(NmeaSentence.TryParse(line, out _));
        Assert.Null(NmeaParser.Parse(line));
    }

    [Fact]
    public void Rmc_ParsesPositionTimeAndFix()
    {
        var rmc = Assert.IsType<RmcMessage>(NmeaParser.Parse(NmeaTestData.Rmc, new DateTime(2024, 5, 1)));

        Assert.True(rmc.HasFix);
        Assert.Equal(48.1173, rmc.Latitude!.Value.Signed, 4);
        Assert.Equal(11.5167, rmc.Longitude!.Value.Signed, 4);
        Assert.Equal(new DateTime(1994, 3, 23, 12, 35, 19, 500, DateTimeKind.Utc), rmc.TimeUtc);
    }

    [Fact]
    public void Rmc_WithoutDateFallsBackToSuppliedDay()
    {
        var line = NmeaTestData.WithChecksum("GPRMC,123519,A,4807.038,N,01131.000,E,,,,,");
        var rmc = Assert.IsType<RmcMessage>(NmeaParser.Parse(line, new DateTime(2024, 5, 1)));

        Assert.Equal(new DateTime(2024, 5, 1, 12, 35, 19, DateTimeKind.Utc), rmc.TimeUtc);
    }

    [Fact]
    public void Rmc_SouthWestIsNegative()
    {
        var line = NmeaTestData.WithChecksum("GNRMC,010203,V,3351.000,S,15112.000,W,,,010120,,");
        var rmc = Assert.IsType<RmcMessage>(NmeaParser.Parse(line));

        Assert.False(rmc.HasFix);
        Assert.True(rmc.Latitude!.Value.Signed < 0);
        Assert.True(rmc.Longitude!.Value.Signed < 0);
    }

    [Fact]
    public void Rmc_EmptyFieldsYieldNulls()
    {
        var rmc = Assert.IsType<RmcMessage>(NmeaParser.Parse(NmeaTestData.WithChecksum("GPRMC,,V,,,,,,,,,")));

        Assert.Null(rmc.TimeUtc);
        Assert.Null(rmc.Latitude);
        Assert.Null(rmc.Longitude);
    }

    [Fact]
    public void Gga_ParsesSatellitesInUse() =>
        Assert.Equal(8, Assert.IsType<GgaMessage>(NmeaParser.Parse(NmeaTestData.Gga)).SatellitesInUse);

    [Fact]
    public void Gsa_ParsesModeAndUsedSatellites()
    {
        var gsa = Assert.IsType<GsaMessage>(NmeaParser.Parse(NmeaTestData.Gsa));

        Assert.Equal(FixMode.Fix3D, gsa.Mode);
        Assert.Equal([4, 5, 9, 12, 24], gsa.SatellitesUsed);
    }

    [Fact]
    public void Gsv_ParsesSatelliteBlocksIncludingMissingSnr()
    {
        var gsv = Assert.IsType<GsvMessage>(NmeaParser.Parse(NmeaTestData.Gsv2));

        Assert.Equal((2, 2, 8), (gsv.TotalMessages, gsv.MessageNumber, gsv.SatellitesInView));
        Assert.Equal(4, gsv.Satellites.Count);
        Assert.Null(gsv.Satellites[1].SignalToNoise);
        Assert.Equal(31, gsv.Satellites[2].SignalToNoise);
    }

    [Fact]
    public void Gsv_ShortFinalBlockIsHandled()
    {
        var gsv = Assert.IsType<GsvMessage>(NmeaParser.Parse(NmeaTestData.WithChecksum("GPGSV,1,1,01,07,10,020")));

        Assert.Equal(new SatelliteInfo(7, 10, 20, null, "GP"), Assert.Single(gsv.Satellites));
    }

    [Fact]
    public void Gsv_NonNumericHeaderDefaultsToZero()
    {
        var gsv = Assert.IsType<GsvMessage>(NmeaParser.Parse(NmeaTestData.WithChecksum("GPGSV,x,y,z,1,2,3,4")));

        Assert.Equal(0, gsv.TotalMessages);
    }

    [Theory]
    [InlineData("GP", true)]
    [InlineData("GN", true)]
    [InlineData("XX", false)]
    public void IsNmeaLine_ChecksTalker(string talker, bool expected) =>
        Assert.Equal(expected, NmeaParser.IsNmeaLine(NmeaTestData.WithChecksum($"{talker}GGA,1")));
}
