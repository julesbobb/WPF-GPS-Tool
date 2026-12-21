using GpsTool.Core;

namespace GpsTool.Tests;

public class GpsSessionTests
{
    private static async IAsyncEnumerable<string> Lines(params string[] lines)
    {
        foreach (var l in lines)
        {
            yield return l;
            await Task.Yield();
        }
    }

    [Fact]
    public async Task Fix3DCheck_StopsAtFirstSatisfyingSentence()
    {
        var session = new GpsSession(GpsCheck.Fix3D);

        var code = await session.RunAsync(Lines(NmeaTestData.Rmc, NmeaTestData.Gsa, NmeaTestData.Gga));

        Assert.Equal(ExitCode.FixOk, code);
        Assert.Equal(Core.Nmea.FixMode.Fix3D, session.Snapshot.FixMode);
        Assert.NotEqual(8, session.Snapshot.SatellitesInUse); // stopped before the GGA sentence
    }

    [Fact]
    public async Task SignalStrengthCheck_NeedsFourStrongSatellites()
    {
        var session = new GpsSession(GpsCheck.SignalStrength);

        Assert.Equal(ExitCode.SignalStrengthOk,
            await session.RunAsync(Lines(NmeaTestData.Gsv1, NmeaTestData.Gsv2)));
    }

    [Fact]
    public async Task NoNmea_ReturnsNoGps() =>
        Assert.Equal(ExitCode.NoGps, await new GpsSession().RunAsync(Lines("hello", "world")));

    [Fact]
    public async Task DetectOnly_ReturnsGpsDetected() =>
        Assert.Equal(ExitCode.GpsDetected, await new GpsSession().RunAsync(Lines(NmeaTestData.Gga)));

    [Fact]
    public async Task UnmetCheck_ReturnsUserEndedWhenSourceEnds() =>
        Assert.Equal(ExitCode.UserEnded,
            await new GpsSession(GpsCheck.Fix3D).RunAsync(Lines(NmeaTestData.Gga)));

    [Fact]
    public async Task Cancellation_ReturnsUserEnded()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        Assert.Equal(ExitCode.UserEnded, await new GpsSession().RunAsync(Lines(NmeaTestData.Gga), cts.Token));
    }

    [Fact]
    public async Task DetectGps_StopsOnEndlessSourceAfterFirstSentence()
    {
        async IAsyncEnumerable<string> Endless()
        {
            while (true)
            {
                yield return NmeaTestData.Gga;
                await Task.Yield();
            }
        }

        var code = await new GpsSession(GpsCheck.DetectGps).RunAsync(Endless()).WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(ExitCode.GpsDetected, code);
    }
}
