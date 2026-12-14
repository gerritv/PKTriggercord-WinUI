using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PKTriggercord_WinUI.Interop;

namespace PKTriggercord_WinUI;

public sealed partial class MainPage : Page
{
    private CameraDevice? _camera;
    private bool _busy;

    public MainPage() => InitializeComponent();

    private async void Connect_Click(object sender, RoutedEventArgs e)
    {
        await RunUiAsync(async () =>
        {
            _camera?.Dispose();
            _camera = null;
            Log("Scanning Windows drive letters for a Pentax camera…");
            _camera = CameraDevice.Create();
            await _camera.ConnectAsync();
            ConnectionText.Text = "Connected · Pentax camera discovered via drive scan";
            SetConnected(true);
            Log("Connected. Reading initial status.");
            await RefreshStatusAsync();
        });
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e) => await RunUiAsync(RefreshStatusAsync);

    private async Task RefreshStatusAsync()
    {
        if (_camera is null) return;
        var s = await _camera.GetStatusAsync();
        StatusText.Text = $"ISO {s.Iso} · Shutter {s.ShutterSpeed.Numerator}/{s.ShutterSpeed.Denominator} s · Aperture f/{s.Aperture.Value:0.0} · EV {s.ExposureCompensation.Value:+0.0;-0.0;0.0}\n" +
            $"Mode {s.ExposureMode} · Drive {s.DriveMode} · Focus {s.FocusMode} · Buffer mask 0x{s.BufferMask:X4}\n" +
            $"Battery fields: {s.Battery1}, {s.Battery2}, {s.Battery3}, {s.Battery4}";
        Log($"Status refreshed. Buffer mask 0x{s.BufferMask:X4}; ISO {s.Iso}.");
    }

    private async void Focus_Click(object sender, RoutedEventArgs e) => await RunUiAsync(async () => { await RequireCamera().FocusAsync(); Log("Focus action completed."); });
    private async void Shutter_Click(object sender, RoutedEventArgs e) => await RunUiAsync(async () => { await RequireCamera().ShutterAsync(); Log("Shutter action completed; capture requested."); await RefreshStatusAsync(); });

    private async void Download_Click(object sender, RoutedEventArgs e)
    {
        await RunUiAsync(async () =>
        {
            var typeName = (BufferTypeBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "JpegMax";
            var type = Enum.Parse<CameraBufferType>(typeName);
            var download = await RequireCamera().DownloadBufferAsync(0, type, type == CameraBufferType.Preview ? 4 : 0);
            var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "PKTether");
            Directory.CreateDirectory(folder);
            var extension = type switch { CameraBufferType.JpegMax or CameraBufferType.JpegMaxM1 or CameraBufferType.JpegMaxM2 or CameraBufferType.JpegMaxM3 or CameraBufferType.Preview or CameraBufferType.Thumbnail => ".jpg", CameraBufferType.Dng => ".dng", _ => ".pef" };
            var path = Path.Combine(folder, $"K5-buffer0-{DateTime.Now:yyyyMMdd-HHmmss}{extension}");
            await File.WriteAllBytesAsync(path, download.Data);
            SavedText.Text = $"Saved {download.Length:N0} bytes to {path}";
            Log($"Downloaded buffer 0 ({type}), {download.Length:N0} bytes → {path}");
        });
    }

    private async void Disconnect_Click(object sender, RoutedEventArgs e) => await DisconnectCoreAsync();

    private async Task DisconnectCoreAsync()
    {
        await RunUiAsync(async () =>
        {
            if (_camera is not null) { await _camera.DisconnectAsync(); _camera.Dispose(); _camera = null; }
            ConnectionText.Text = "Disconnected · ready to discover and reconnect";
            SetConnected(false);
            Log("Disconnected cleanly.");
        });
    }

    private CameraDevice RequireCamera() => _camera ?? throw new InvalidOperationException("Connect to a camera first.");

    private async Task RunUiAsync(Func<Task> action)
    {
        if (_busy) return;
        _busy = true;
        SetBusy(true);
        try { await action(); }
        catch (Exception ex) { Log($"ERROR: {ex.Message}"); ConnectionText.Text = ex is CameraInitializationException ? "Camera not discovered · check USB Mass Storage mode, power, USB connection, and drive assignment" : ConnectionText.Text; }
        finally { _busy = false; SetBusy(false); }
    }

    private void SetConnected(bool connected)
    {
        RefreshButton.IsEnabled = DisconnectButton.IsEnabled = FocusButton.IsEnabled = ShutterButton.IsEnabled = DownloadButton.IsEnabled = connected;
        ConnectButton.IsEnabled = !connected;
    }

    private void SetBusy(bool busy)
    {
        ConnectButton.IsEnabled = !busy && _camera is null;
        RefreshButton.IsEnabled = DisconnectButton.IsEnabled = FocusButton.IsEnabled = ShutterButton.IsEnabled = DownloadButton.IsEnabled = !busy && _camera is not null;
    }

    private void Log(string message) => LogBox.Text = $"[{DateTime.Now:HH:mm:ss}] {message}\n" + LogBox.Text;
}
