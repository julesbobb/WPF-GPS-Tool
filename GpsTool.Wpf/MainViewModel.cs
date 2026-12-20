using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Input;
using GpsTool.Core;
using GpsTool.Core.Serial;

namespace GpsTool.Wpf;

public sealed class MainViewModel : ObservableObject
{
    private const int MaxLogLines = 500;

    private readonly SynchronizationContext _ui = SynchronizationContext.Current ?? new SynchronizationContext();
    private CancellationTokenSource? _cts;
    private string? _selectedPort;
    private int _baudRate = 4800;
    private bool _isConnected;
    private bool _isScanning;
    private bool _isDarkMode;
    private string _status = "Disconnected";
    private GpsSnapshot _snapshot = new();

    public MainViewModel()
    {
        _isDarkMode = ThemeService.SystemPrefersDark();
        ThemeService.Apply(_isDarkMode);
        RefreshPorts();
        ConnectCommand = new AsyncRelayCommand(ToggleConnectionAsync, () => IsBusy || SelectedPort is not null);
        ScanCommand = new AsyncRelayCommand(ScanAsync, () => !IsBusy && Ports.Count > 0);
        MockCommand = new AsyncRelayCommand(() =>
        {
            _ = RunAsync("Mock signal (simulated)", ct => new GpsSimulator().StreamAsync(ct: ct));
            return Task.CompletedTask;
        }, () => !IsBusy);
        RefreshCommand = new AsyncRelayCommand(() => { RefreshPorts(); return Task.CompletedTask; }, () => !IsBusy);
    }

    public ObservableCollection<string> Ports { get; } = [];
    public ObservableCollection<string> Log { get; } = [];
    public ObservableCollection<SatelliteViewModel> Satellites { get; } = [];
    public IReadOnlyList<int> BaudRates { get; } = [2400, 4800, 9600, 19200, 38400, 57600, 115200];

    public ICommand ConnectCommand { get; }
    public ICommand ScanCommand { get; }
    public ICommand RefreshCommand { get; }
    public ICommand MockCommand { get; }

    public string? SelectedPort { get => _selectedPort; set => Set(ref _selectedPort, value); }
    public int BaudRate { get => _baudRate; set => Set(ref _baudRate, value); }
    public string Status { get => _status; private set => Set(ref _status, value); }

    public bool IsDarkMode
    {
        get => _isDarkMode;
        set
        {
            if (Set(ref _isDarkMode, value))
            {
                ThemeService.Apply(value);
            }
        }
    }

    public bool IsConnected
    {
        get => _isConnected;
        private set
        {
            if (Set(ref _isConnected, value))
            {
                OnBusyChanged();
            }
        }
    }

    public bool IsScanning
    {
        get => _isScanning;
        private set
        {
            if (Set(ref _isScanning, value))
            {
                OnBusyChanged();
            }
        }
    }

    /// <summary>True while connected or scanning; the connection settings and other commands are locked.</summary>
    public bool IsBusy => IsConnected || IsScanning;
    public bool IsDisconnected => !IsBusy;
    public string ConnectButtonText => IsConnected ? "Disconnect" : IsScanning ? "Cancel scan" : "Connect";

    private void OnBusyChanged()
    {
        RaisePropertyChanged(nameof(IsBusy));
        RaisePropertyChanged(nameof(IsDisconnected));
        RaisePropertyChanged(nameof(ConnectButtonText));
        CommandManager.InvalidateRequerySuggested();
    }

    public GpsSnapshot Snapshot
    {
        get => _snapshot;
        private set
        {
            _snapshot = value;
            UpdateSatellites(value);
            RaisePropertyChanged(nameof(Latitude));
            RaisePropertyChanged(nameof(Longitude));
            RaisePropertyChanged(nameof(LocalTime));
            RaisePropertyChanged(nameof(FixStatus));
            RaisePropertyChanged(nameof(FixMode));
            RaisePropertyChanged(nameof(SatellitesInView));
            RaisePropertyChanged(nameof(SatellitesInUse));
            RaisePropertyChanged(nameof(SatellitesTracked));
            RaisePropertyChanged(nameof(SatellitesStrong));
        }
    }

    public string Latitude => _snapshot.Latitude?.ToString() ?? "";
    public string Longitude => _snapshot.Longitude?.ToString() ?? "";
    public string LocalTime => _snapshot.TimeUtc?.ToLocalTime().ToString("G") ?? "";
    public string FixStatus => _snapshot.HasFix switch { true => "Fix obtained", false => "Fix lost", _ => "" };
    public string FixMode => _snapshot.FixMode.ToString();
    public string SatellitesInView => _snapshot.SatellitesInView.ToString();
    public string SatellitesInUse => _snapshot.SatellitesInUse?.ToString() ?? "";
    public string SatellitesTracked => _snapshot.SatellitesTracked.ToString();
    public string SatellitesStrong => _snapshot.SatellitesWithRequiredStrength.ToString();


    private void UpdateSatellites(GpsSnapshot s)
    {
        Satellites.Clear();
        foreach (var sat in s.Satellites.OrderBy(x => x.Id))
        {
            Satellites.Add(new SatelliteViewModel(sat, s.UsedSatelliteIds.Contains(sat.Id), GpsTracker.DefaultMinSignalToNoise));
        }
    }

    private void RefreshPorts()
    {
        Ports.Clear();
        foreach (var p in GpsPortScanner.GetAvailablePorts())
        {
            Ports.Add(p);
        }
        SelectedPort = Ports.FirstOrDefault();
        Status = Ports.Count == 0 ? "No COM ports detected" : "Disconnected";
    }

    private Task ToggleConnectionAsync()
    {
        if (IsBusy)
        {
            _cts?.Cancel();
        }
        else
        {
            // Not awaited so the button stays usable to disconnect while the session runs.
            _ = ConnectAsync(SelectedPort!, BaudRate);
        }
        return Task.CompletedTask;
    }

    private async Task ScanAsync()
    {
        PortProbeResult? result;
        using (var cts = new CancellationTokenSource())
        {
            _cts = cts;
            IsScanning = true;
            Status = "Scanning...";
            try
            {
                result = await GpsPortScanner.ScanAsync(Ports.ToList(), ct: cts.Token);
            }
            catch (OperationCanceledException)
            {
                Status = "Scan cancelled";
                return;
            }
            catch (Exception ex)
            {
                Status = $"Error: {ex.Message}";
                return;
            }
            finally
            {
                _cts = null;
                IsScanning = false;
            }
        }

        if (result is null)
        {
            Status = "No GPS detected";
            return;
        }
        SelectedPort = result.PortName;
        BaudRate = result.BaudRate;
        await ConnectAsync(result.PortName, result.BaudRate);
    }

    private Task ConnectAsync(string port, int baud) =>
        RunAsync($"Connected to {port} @ {baud}", ct =>
        {
            var reader = new SerialGpsReader(port, baud);
            return Dispose(reader, reader.ReadLinesAsync(ct));
        });

    private static async IAsyncEnumerable<string> Dispose(IAsyncDisposable owner, IAsyncEnumerable<string> lines)
    {
        await using (owner)
        {
            await foreach (var line in lines)
            {
                yield return line;
            }
        }
    }

    private async Task RunAsync(string statusText, Func<CancellationToken, IAsyncEnumerable<string>> sourceFactory)
    {
        using var cts = new CancellationTokenSource();
        _cts = cts;
        IsConnected = true;
        Status = statusText;
        Log.Clear();
        Snapshot = new GpsSnapshot();
        var session = new GpsSession();
        session.SnapshotChanged += s => _ui.Post(_ => Snapshot = s, null);
        session.LineReceived += AppendLog;
        try
        {
            var source = sourceFactory(cts.Token);
            var code = await Task.Run(() => session.RunAsync(source, cts.Token));
            Status = code == ExitCode.NoGps ? "No GPS detected" : "Disconnected";
        }
        catch (Exception ex)
        {
            Status = $"Error: {ex.Message}";
        }
        finally
        {
            _cts = null;
            IsConnected = false;
        }
    }

    private void AppendLog(string line) => _ui.Post(_ =>
    {
        Log.Add(line);
        while (Log.Count > MaxLogLines)
        {
            Log.RemoveAt(0);
        }
    }, null);
}
