using GpsTool.Core.Nmea;

namespace GpsTool.Core;

/// <summary>
/// Consumes a line source (serial port, file, test data), updates a <see cref="GpsTracker"/> and
/// stops when the requested <see cref="GpsCheck"/> is satisfied.
/// </summary>
public sealed class GpsSession(GpsCheck? check = null)
{
    private readonly GpsTracker _tracker = new();

    public GpsSnapshot Snapshot => _tracker.Snapshot;

    public event Action<GpsSnapshot>? SnapshotChanged;
    public event Action<string>? LineReceived;

    /// <summary>Runs until the source ends, cancellation, or the check passes. Returns the exit code.</summary>
    public async Task<ExitCode> RunAsync(IAsyncEnumerable<string> lines, CancellationToken ct = default)
    {
        var sawNmea = false;
        try
        {
            ct.ThrowIfCancellationRequested();
            await foreach (var line in lines.WithCancellation(ct))
            {
                LineReceived?.Invoke(line);
                var message = NmeaParser.Parse(line);
                if (message is null)
                {
                    sawNmea |= NmeaParser.IsNmeaLine(line);
                    continue;
                }

                sawNmea = true;
                var snapshot = _tracker.Apply(message);
                SnapshotChanged?.Invoke(snapshot);
                if (check is { } c && GpsCheckEvaluator.IsSatisfied(c, snapshot))
                {
                    return GpsCheckEvaluator.SuccessCode(c);
                }
            }
        }
        catch (OperationCanceledException)
        {
            return ExitCode.UserEnded;
        }

        if (!sawNmea)
        {
            return ExitCode.NoGps;
        }
        return check is null or GpsCheck.DetectGps ? ExitCode.GpsDetected : ExitCode.UserEnded;
    }
}
