using System.IO.Ports;
using GpsTool.Core.Nmea;

namespace GpsTool.Core.Serial;

public sealed record PortProbeResult(string PortName, int BaudRate);

/// <summary>Lists serial ports and probes them for NMEA traffic.</summary>
public static class GpsPortScanner
{
    public static readonly IReadOnlyList<int> CommonBaudRates = [4800, 9600, 19200, 38400, 57600, 115200, 2400];

    /// <summary>Returns the port names that can currently be opened.</summary>
    public static IReadOnlyList<string> GetAvailablePorts()
    {
        var result = new List<string>();
        foreach (var name in SerialPort.GetPortNames().Order(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                using var port = new SerialPort(name);
                port.Open();
                result.Add(name);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
            {
            }
        }
        return result;
    }

    /// <summary>Tries every port/baud combination and returns the first that produces NMEA sentences.</summary>
    public static async Task<PortProbeResult?> ScanAsync(
        IEnumerable<string> ports,
        IEnumerable<int>? baudRates = null,
        TimeSpan? perAttemptTimeout = null,
        CancellationToken ct = default)
    {
        var timeout = perAttemptTimeout ?? TimeSpan.FromSeconds(3);
        foreach (var port in ports)
        {
            foreach (var baud in baudRates ?? CommonBaudRates)
            {
                ct.ThrowIfCancellationRequested();
                if (await ProbeAsync(port, baud, timeout, ct))
                {
                    return new PortProbeResult(port, baud);
                }
            }
        }
        return null;
    }

    public static async Task<bool> ProbeAsync(string portName, int baudRate, TimeSpan timeout, CancellationToken ct = default)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct);
        linked.CancelAfter(timeout);
        try
        {
            await using var reader = new SerialGpsReader(portName, baudRate);
            await foreach (var line in reader.ReadLinesAsync(linked.Token))
            {
                if (NmeaParser.IsNmeaLine(line))
                {
                    return true;
                }
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
        }
        return false;
    }
}
