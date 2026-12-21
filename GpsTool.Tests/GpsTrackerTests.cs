using GpsTool.Core;
using GpsTool.Core.Nmea;

namespace GpsTool.Tests;

public class GpsTrackerTests
{
    [Fact]
    public void GsvCycle_CountsStrongSatellitesOnlyWhenCycleCompletes()
    {
        var tracker = new GpsTracker();

        tracker.Apply(NmeaParser.Parse(NmeaTestData.Gsv1)!);
        Assert.Equal(8, tracker.Snapshot.SatellitesInView);
        Assert.Equal(0, tracker.Snapshot.SatellitesTracked);

        tracker.Apply(NmeaParser.Parse(NmeaTestData.Gsv2)!);
        Assert.Equal(7, tracker.Snapshot.SatellitesTracked);
        Assert.Equal(5, tracker.Snapshot.SatellitesWithRequiredStrength);
    }

    [Fact]
    public void NewCycle_ReplacesPreviousResults()
    {
        var tracker = new GpsTracker();
        foreach (var line in new[] { NmeaTestData.Gsv1, NmeaTestData.Gsv2, NmeaTestData.Gsv1, NmeaTestData.Gsv2 })
        {
            tracker.Apply(NmeaParser.Parse(line)!);
        }

        Assert.Equal(7, tracker.Snapshot.SatellitesTracked);
    }

    [Fact]
    public void RmcWithoutPosition_KeepsLastKnownPosition()
    {
        var tracker = new GpsTracker();
        tracker.Apply(NmeaParser.Parse(NmeaTestData.Rmc)!);
        tracker.Apply(NmeaParser.Parse(NmeaTestData.WithChecksum("GPRMC,,V,,,,,,,,,"))!);

        Assert.NotNull(tracker.Snapshot.Latitude);
        Assert.False(tracker.Snapshot.HasFix);
    }

    [Fact]
    public void Gsa_UpdatesFixModeAndGgaUpdatesSatsInUse()
    {
        var tracker = new GpsTracker();
        tracker.Apply(NmeaParser.Parse(NmeaTestData.Gsa)!);
        tracker.Apply(NmeaParser.Parse(NmeaTestData.Gga)!);

        Assert.Equal(FixMode.Fix3D, tracker.Snapshot.FixMode);
        Assert.Equal(8, tracker.Snapshot.SatellitesInUse);
    }

    [Fact]
    public void Gsa_RecordsSatellitesUsedInFix()
    {
        var tracker = new GpsTracker();
        tracker.Apply(NmeaParser.Parse(NmeaTestData.Gsa)!);

        Assert.Equal([4, 5, 9, 12, 24], tracker.Snapshot.UsedSatelliteIds);
    }

    [Fact]
    public void Constellations_AccumulateInsteadOfOverwriting()
    {
        var tracker = new GpsTracker();
        tracker.Apply(NmeaParser.Parse(NmeaTestData.Gsv1)!);
        tracker.Apply(NmeaParser.Parse(NmeaTestData.Gsv2)!);
        tracker.Apply(NmeaParser.Parse(NmeaTestData.WithChecksum("GLGSV,1,1,02,65,30,100,40,66,40,200,20"))!);

        Assert.Equal(9, tracker.Snapshot.SatellitesTracked);
        Assert.Equal(6, tracker.Snapshot.SatellitesWithRequiredStrength);
        Assert.Equal(10, tracker.Snapshot.SatellitesInView);
    }

    [Fact]
    public void LostGsvPage_DiscardsPartialCycleAndKeepsPreviousResult()
    {
        var tracker = new GpsTracker();
        tracker.Apply(NmeaParser.Parse(NmeaTestData.Gsv1)!);
        tracker.Apply(NmeaParser.Parse(NmeaTestData.Gsv2)!);
        // Page 1 of the next cycle is lost; page 2 must not complete a bogus cycle.
        tracker.Apply(NmeaParser.Parse(NmeaTestData.Gsv2)!);

        Assert.Equal(7, tracker.Snapshot.SatellitesTracked);
    }

    [Fact]
    public void MultipleGsaSentences_UnionTheUsedSatellites()
    {
        var tracker = new GpsTracker();
        tracker.Apply(NmeaParser.Parse(NmeaTestData.WithChecksum("GNGSA,A,3,04,05,,,,,,,,,,,2.5,1.3,2.1,1"))!);
        tracker.Apply(NmeaParser.Parse(NmeaTestData.WithChecksum("GNGSA,A,3,65,66,,,,,,,,,,,2.5,1.3,2.1,2"))!);

        Assert.Equal([4, 5, 65, 66], tracker.Snapshot.UsedSatelliteIds);
    }
}
