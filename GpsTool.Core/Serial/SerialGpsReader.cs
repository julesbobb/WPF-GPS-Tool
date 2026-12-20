using System.IO.Ports;
using System.Runtime.CompilerServices;

namespace GpsTool.Core.Serial;

/// <summary>Reads text lines from a serial port as an async stream.</summary>
public sealed class SerialGpsReader : IAsyncDisposable
{
    private readonly SerialPort _port;

    public SerialGpsReader(string portName, int baudRate = 4800)
    {
        _port = new SerialPort(portName, baudRate, Parity.None, 8, StopBits.One)
        {
            NewLine = "\r\n",
        };
    }

    public async IAsyncEnumerable<string> ReadLinesAsync([EnumeratorCancellation] CancellationToken ct = default)
    {
        _port.Open();
        // Serial stream reads ignore cancellation, so closing the port is what unblocks them.
        using var registration = ct.Register(() => _port.Dispose());
        using var reader = new StreamReader(_port.BaseStream);
        while (!ct.IsCancellationRequested)
        {
            string? line;
            try
            {
                line = await reader.ReadLineAsync(ct);
            }
            catch (Exception ex) when (ct.IsCancellationRequested && ex is not OperationCanceledException)
            {
                throw new OperationCanceledException(ct);
            }
            if (line is null)
            {
                yield break;
            }
            yield return line;
        }
    }

    public ValueTask DisposeAsync()
    {
        _port.Dispose();
        return ValueTask.CompletedTask;
    }
}
