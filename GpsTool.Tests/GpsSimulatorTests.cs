using GpsTool.Core;
using GpsTool.Core.Nmea;

namespace GpsTool.Tests;

public class GpsSimulatorTests
{
    private static GpsSnapshot Run(GpsSimulator sim, int seconds, GpsTracker? tracker = null)
    {
        tracker ??= new GpsTracker();
        for (var i = 0; i < seconds; i++)
        {
            foreach (var line in sim.NextSecond())
            {
                tracker.Apply(NmeaParser.Parse(line)!);
            }
        }
        return tracker.Snapshot;
    }

    [Fact]
    public void EverySentence_HasValidChecksumAndParses()
    {
        var sim = new GpsSimulator(seed: 1);
        for (var i = 0; i < 15; i++)
        {
            foreach (var line in sim.NextSecond())
            {
                Assert.NotNull(NmeaParser.Parse(line));
            }
        }
    }

    [Fact]
    public void FixIsAcquiredProgressively()
    {
        var sim = new GpsSimulator(seed: 2);
        var tracker = new GpsTracker();

        Assert.Equal(FixMode.NoFix, Run(sim, GpsSimulator.NoFixTicks, tracker).FixMode);
        Assert.False(tracker.Snapshot.HasFix);
        Assert.Equal(FixMode.Fix2D, Run(sim, 1, tracker).FixMode);
        Assert.Equal(FixMode.Fix3D, Run(sim, GpsSimulator.Fix2DTicks, tracker).FixMode);
        Assert.True(tracker.Snapshot.HasFix);
        Assert.NotNull(tracker.Snapshot.Latitude);
    }

    [Fact]
    public void SatellitesAndPositionChangeOverTime()
    {
        var sim = new GpsSimulator(seed: 3);
        var tracker = new GpsTracker();
        var first = Run(sim, 10, tracker);
        var second = Run(sim, 20, tracker);

        Assert.NotEqual(first.Satellites, second.Satellites);
        Assert.NotEqual(first.Latitude, second.Latitude);
        Assert.True(second.SatellitesTracked > 0);
    }

    [Fact]
    public async Task StreamAsync_StopsOnCancellation()
    {
        using var cts = new CancellationTokenSource();
        var count = 0;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await foreach (var _ in new GpsSimulator(seed: 4).StreamAsync(TimeSpan.FromMilliseconds(1), cts.Token))
            {
                if (++count == 20)
                {
                    await cts.CancelAsync();
                }
            }
        });
        Assert.True(count >= 20);
    }
}
