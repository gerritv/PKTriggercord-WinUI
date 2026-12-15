using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using IOPath = System.IO.Path;
using PKTriggercord_WinUI.Interop;
using Windows.Graphics.Imaging;
using Windows.Storage;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace PKTriggercord_WinUI;

public sealed partial class MainPage : Page
{
    private CameraDevice? _camera;
    private readonly DispatcherQueue _dispatcher = DispatcherQueue.GetForCurrentThread();
    private readonly Dictionary<string, PendingSettingUpdate> _pendingSettingUpdates = new();
    private bool _busy;
    private string _saveFolder = IOPath.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Pentax K Tether");
    private string _savePrefix = "K5";
    private int _saveCounter;
    private bool _autoSave;
    private bool _autoDelete;
    private int _cameraFileFormat = 1;
    private bool _syncingFileFormat;

    private static readonly int[] ApertureSteps = [10, 11, 12, 14, 16, 17, 18, 20, 22, 24, 25, 28, 32, 35, 40, 45, 50, 56, 63, 67, 71, 80, 90, 95, 100, 110, 130, 140, 160, 180, 190, 200, 220, 250, 280, 320, 360, 400, 450, 510, 570];
    private static readonly int[] IsoSteps = [80, 100, 125, 160, 200, 250, 320, 400, 500, 640, 800, 1000, 1250, 1600, 2000, 2500, 3200, 4000, 5000, 6400, 8000, 10000, 12800, 16000, 20000, 25600, 32000, 40000, 51200, 64000, 80000, 102400];
    private static readonly (int Numerator, int Denominator)[] ShutterSteps =
    [
        (30,1),(25,1),(20,1),(15,1),(13,1),(10,1),(8,1),(6,1),(5,1),(4,1),(3,1),(25,10),(2,1),(16,10),(13,10),(1,1),
        (8,10),(6,10),(5,10),(4,10),(3,10),(1,4),(1,5),(1,6),(1,8),(1,10),(1,13),(1,15),(1,20),(1,25),(1,30),(1,40),
        (1,50),(1,60),(1,80),(1,100),(1,125),(1,160),(1,200),(1,250),(1,320),(1,400),(1,500),(1,640),(1,800),(1,1000),
        (1,1250),(1,1600),(1,2000),(1,2500),(1,3200),(1,4000),(1,5000),(1,6400),(1,8000)
    ];

    public MainPage()
    {
        InitializeComponent();
        BufferTypeBox.SelectionChanged += BufferTypeBox_SelectionChanged;
    }

    private void BufferTypeBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingFileFormat || BufferTypeBox.SelectedIndex is < 0 or > 2) return;
        _cameraFileFormat = BufferTypeBox.SelectedIndex;
        if (_camera is not null)
            QueueSettingUpdate("file-format", camera => camera.SetFileFormatAsync(_cameraFileFormat));
    }

    private async void Connect_Click(object sender, RoutedEventArgs e)
    {
        await RunUiAsync(async () =>
        {
            _camera?.Dispose();
            _camera = null;
            ConnectionText.Text = "Searching Windows drive letters for a Pentax camera…";
            ActivityText.Text = "Discovering camera…";
            Log("Scanning Windows drive letters for a Pentax camera.");
            _camera = CameraDevice.Create();
            _camera.ProgressChanged += Camera_ProgressChanged;
            try
            {
                await _camera.ConnectAsync();
                await _camera.SetProgressCallbackAsync();
            }
            catch
            {
                _camera.ProgressChanged -= Camera_ProgressChanged;
                _camera.Dispose();
                _camera = null;
                throw;
            }
            ConnectionText.Text = "Connected · Pentax camera ready";
            ActivityText.Text = "Connected. Ready to shoot or download a buffer.";
            SetConnected(true);
            Log("Connected. Loading camera state.");
            await RefreshStatusAsync();
        });
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e) => await RunUiAsync(RefreshStatusAsync);

    private async Task RefreshStatusAsync()
    {
        if (_camera is null) return;
        ActivityText.Text = "Reading camera status…";
        var s = await _camera.GetStatusAsync();
        _lastBufferMask = s.BufferMask;
        IsoText.Text = s.Iso.ToString();
        ShutterStateText.Text = FormatShutter(s.ShutterSpeed);
        ApertureText.Text = $"f/{s.Aperture.Value:0.0}";
        ExposureText.Text = $"{s.ExposureCompensation.Value:+0.0;-0.0;0.0} EV";
        ModeText.Text = $"{ExposureModeName(s.ExposureMode)} · {Friendly(s.DriveMode)}";
        FocusModeText.Text = $"{Friendly(s.FocusMode)} · WB mode {s.WhiteBalanceMode}";
        BufferStateText.Text = $"Available buffer mask: 0x{s.BufferMask:X4} · battery fields: {s.Battery1}, {s.Battery2}, {s.Battery3}, {s.Battery4}";

        try
        {
            var settings = await _camera.GetSettingsAsync();
            SettingsText.Text = "Camera options · " +
                $"Shake reduction: {Setting(settings.ShakeReduction)} · " +
                $"Bulb timer: {Setting(settings.BulbTimer)}" + (settings.BulbTimer.Value ? $" ({settings.BulbTimerSeconds.Value}s)" : "") + " · " +
                $"Bracketing: {Setting(settings.OnePushBracketing)} · " +
                $"Aperture ring: {Setting(settings.UsingApertureRing)} · " +
                $"Astrotracer: {Setting(settings.Astrotracer)} · " +
                $"Horizon correction: {Setting(settings.HorizonCorrection)}";
        }
        catch (Exception ex) { SettingsText.Text = $"Camera options unavailable: {ex.Message}"; }

        ActivityText.Text = "Camera state updated.";
        Log($"Status refreshed · ISO {s.Iso}, {FormatShutter(s.ShutterSpeed)}, f/{s.Aperture.Value:0.0}, buffers 0x{s.BufferMask:X4}.");
    }

    private async void Focus_Click(object sender, RoutedEventArgs e) => await RunUiAsync(async () =>
    {
        ActivityText.Text = "Focusing…";
        await RequireCamera().FocusAsync();
        ActivityText.Text = "Focus action completed.";
        Log("Focus action completed.");
    });

    private async void Shutter_Click(object sender, RoutedEventArgs e) => await RunUiAsync(async () =>
    {
        var camera = RequireCamera();
        ActivityText.Text = "Preparing camera buffer…";
        if ((_lastBufferMask & 1) != 0)
        {
            await camera.DeleteBufferAsync(0);
            Log("Cleared previous camera buffer 0 before capture.");
        }
        ActivityText.Text = "Requesting capture…";
        await camera.ShutterAsync();
        Log("Shutter action completed; waiting for the new camera buffer.");
        var ready = false;
        for (var attempt = 0; attempt < 20; attempt++)
        {
            await Task.Delay(250);
            var status = await camera.GetStatusAsync();
            _lastBufferMask = status.BufferMask;
            if ((status.BufferMask & 1) != 0) { ready = true; break; }
        }
        if (!ready) throw new InvalidOperationException("The camera did not report a new image buffer after capture.");
        await RefreshStatusAsync();
        await DownloadAsync(CameraBufferType.Preview, previewOnly: true);
        if (_autoSave && (_lastBufferMask & 1) != 0)
            await DownloadAsync(_cameraFileFormat switch { 0 => CameraBufferType.Pef, 1 => CameraBufferType.Dng, _ => CameraBufferType.JpegMax }, previewOnly: false);
    });

    private ushort _lastBufferMask;

    private async void CameraSettings_Click(object sender, RoutedEventArgs e) => await RunUiAsync(async () =>
    {
        ActivityText.Text = "Loading camera settings…";
        var state = await RequireCamera().GetCameraSettingsStateAsync();
        _cameraFileFormat = Math.Clamp(state.UserFileFormat, 0, 2);
        _syncingFileFormat = true;
        BufferTypeBox.SelectedIndex = _cameraFileFormat;
        _syncingFileFormat = false;
        var controls = CreateSettingsDialog(state);
        WireLiveSettings(state, controls);
        await controls.Dialog.ShowAsync();
        var pending = _pendingSettingUpdates.Values.Select(update => update.Task).ToArray();
        await Task.WhenAll(pending);
        _autoSave = controls.AutoSave.IsChecked == true;
        _autoDelete = controls.AutoDelete.IsChecked == true;
        _savePrefix = string.IsNullOrWhiteSpace(controls.Prefix.Text) ? "K5" : controls.Prefix.Text.Trim();
        _saveCounter = (int)controls.Counter.Value;
        _saveFolder = string.IsNullOrWhiteSpace(controls.Folder.Text) ? _saveFolder : controls.Folder.Text.Trim();
        _cameraFileFormat = controls.FileFormat.SelectedIndex;
        Directory.CreateDirectory(_saveFolder);
        await RefreshStatusAsync();
        ActivityText.Text = "Camera settings saved.";
        Log("Camera settings dialog closed.");
    });

    private sealed class SettingsDialogControls
    {
        public required ContentDialog Dialog { get; init; }
        public required ComboBox Mode { get; init; }
        public required Slider Aperture { get; init; }
        public required int[] ApertureValues { get; init; }
        public required Slider Shutter { get; init; }
        public required (int Numerator, int Denominator)[] ShutterValues { get; init; }
        public required Slider Iso { get; init; }
        public required int[] IsoValues { get; init; }
        public required Slider ExposureCompensation { get; init; }
        public required ComboBox Resolution { get; init; }
        public required ComboBox Quality { get; init; }
        public required ComboBox Tone { get; init; }
        public required Slider Saturation { get; init; }
        public required Slider Sharpness { get; init; }
        public required Slider Contrast { get; init; }
        public required Slider Hue { get; init; }
        public required ComboBox FileFormat { get; init; }
        public required Button SaveAs { get; init; }
        public required Button DeleteBuffer { get; init; }
        public required CheckBox AeLock { get; init; }
        public required CheckBox AutoSave { get; init; }
        public required CheckBox AutoDelete { get; init; }
        public required TextBox Prefix { get; init; }
        public required NumberBox Counter { get; init; }
        public required TextBox Folder { get; init; }
    }

    private sealed record SliderRow(Slider Slider, StackPanel View);
    private sealed record PendingSettingUpdate(CancellationTokenSource Cancellation, Task Task);

    private SettingsDialogControls CreateSettingsDialog(CameraSettingsState state)
    {
        var apertureMin = Math.Min(state.LensMinAperture.Value, state.LensMaxAperture.Value);
        var apertureMax = Math.Max(state.LensMinAperture.Value, state.LensMaxAperture.Value);
        var apertureValues = ApertureSteps.Where(value => value / 10d >= apertureMin - 0.05 && value / 10d <= apertureMax + 0.05).ToArray();
        if (apertureValues.Length == 0) apertureValues = [Math.Max(10, (int)Math.Round(state.SetAperture.Value * 10))];
        var shutterValues = ShutterSteps;
        var isoValues = IsoSteps.Where(value => value >= 80 && value <= 51200).ToArray();

        var mode = CreateCombo("USER mode", ["Green", "P", "Sv", "Tv", "Av", "TAv", "M", "B", "X"], (int)state.Status.ExposureMode);
        mode.IsEnabled = state.HasUserMode;
        var aperture = AddSlider("Aperture", 0, apertureValues.Length - 1, NearestIndex(apertureValues.Select(v => v / 10d), state.SetAperture.Value), 1, value => $"f/{apertureValues[(int)Math.Round(value)] / 10d:0.0}");
        var shutter = AddSlider("Shutter", 0, shutterValues.Length - 1, NearestIndex(shutterValues.Select(v => (double)v.Numerator / v.Denominator), state.SetShutterSpeed.Value), 1, value => FormatShutter(new CameraRational(shutterValues[(int)Math.Round(value)].Numerator, shutterValues[(int)Math.Round(value)].Denominator)));
        var isoIndex = NearestIndex(isoValues.Select(v => (double)v), state.Status.Iso);
        var iso = AddSlider("ISO", 0, isoValues.Length - 1, isoIndex, 1, value => isoValues[(int)Math.Round(value)].ToString());
        var ec = AddSlider("EC", -30, 30, Math.Clamp(Math.Round(state.Status.ExposureCompensation.Value * 10 / 3) * 3, -30, 30), 3, value => $"{value / 10d:+0.0;-0.0;0.0}");

        var resolutions = CreateCombo("Resolution", state.JpegResolutions.Select(value => $"{value}M").ToArray(), Array.IndexOf(state.JpegResolutions, state.JpegResolution));
        for (var i = 0; i < resolutions.Items.Count; i++) ((ComboBoxItem)resolutions.Items[i]).Tag = state.JpegResolutions[i];
        var qualityItems = Enumerable.Range(1, state.MaxJpegStars).Select(value => new string('*', value)).ToArray();
        var quality = CreateCombo("Quality", qualityItems, Math.Clamp(state.JpegQuality - 1, 0, qualityItems.Length - 1));
        for (var i = 0; i < quality.Items.Count; i++) ((ComboBoxItem)quality.Items[i]).Tag = i + 1;
        var toneNames = new[] { "Natural", "Bright", "Portrait", "Landscape", "Vibrant", "Monochrome", "Muted", "Reversal Film", "Bleach Bypass", "Radiant", "Cross Processing", "Flat", "Auto" };
        var toneCount = Math.Clamp(state.MaxImageTone + 1, 1, toneNames.Length);
        var tone = CreateCombo("Image Tone", toneNames.Take(toneCount).ToArray(), Math.Clamp(state.JpegTone, 0, toneCount - 1));
        for (var i = 0; i < tone.Items.Count; i++) ((ComboBoxItem)tone.Items[i]).Tag = i;

        var propShift = Math.Max(0, state.JpegPropertyShift);
        var saturation = AddSlider("Saturation", -propShift, propShift, state.JpegSaturation, 1, value => value.ToString("0"));
        var sharpness = AddSlider("Sharpness", -propShift, propShift, state.JpegSharpness, 1, value => value.ToString("0"));
        var contrast = AddSlider("Contrast", -propShift, propShift, state.JpegContrast, 1, value => value.ToString("0"));
        var hue = AddSlider("Hue", -propShift, propShift, state.JpegHue, 1, value => value.ToString("0"));
        hue.Slider.IsEnabled = state.HasJpegHue;

        var fileFormat = CreateCombo("", ["PEF", "DNG", "JPEG"], state.UserFileFormat);
        var saveAs = new Button { Content = "Save As" };
        saveAs.Click += async (_, _) =>
        {
            try { await SaveBufferAsAsync(); }
            catch (Exception ex) { ActivityText.Text = $"Save failed · {ex.Message}"; Log($"ERROR: {ex.Message}"); DownloadProgress.Visibility = Visibility.Collapsed; }
        };
        var deleteBuffer = new Button { Content = "Delete" };
        deleteBuffer.Click += async (_, _) =>
        {
            try
            {
                await RequireCamera().DeleteBufferAsync(0);
                ActivityText.Text = "Camera buffer 0 deleted.";
                Log("Deleted camera buffer 0.");
                await RefreshStatusAsync();
            }
            catch (Exception ex) { ActivityText.Text = $"Delete failed · {ex.Message}"; Log($"ERROR: {ex.Message}"); }
        };
        var aeLock = new CheckBox { Content = "AE Lock", IsChecked = state.AeLocked };
        var autoSave = new CheckBox { Content = "Auto save", IsChecked = _autoSave };
        var autoDelete = new CheckBox { Content = "Auto delete after download", IsChecked = _autoDelete };
        var prefix = new TextBox { Text = _savePrefix, PlaceholderText = "File name prefix" };
        var counter = new NumberBox { Value = _saveCounter, Minimum = 0, Maximum = 999999, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline };
        var folder = new TextBox { Text = _saveFolder, IsReadOnly = true, HorizontalAlignment = HorizontalAlignment.Stretch };
        var browse = new Button { Content = "Browse…", VerticalAlignment = VerticalAlignment.Bottom };
        browse.Click += async (_, _) =>
        {
            try { await PickSaveFolderAsync(folder); }
            catch (Exception ex) { Log($"Folder selection failed: {ex.Message}"); }
        };

        var exposurePanel = new StackPanel { Spacing = 4 };
        var jpegPanel = new StackPanel { Spacing = 4 };
        AddSection(exposurePanel, "Exposure");
        exposurePanel.Children.Add(mode);
        exposurePanel.Children.Add(aperture.View);
        exposurePanel.Children.Add(shutter.View);
        exposurePanel.Children.Add(iso.View);
        exposurePanel.Children.Add(ec.View);
        var shortcutRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var green = new Button { Content = "Green Button" };
        green.Click += async (_, _) =>
        {
            try { await RequireCamera().GreenButtonAsync(); await RefreshStatusAsync(); }
            catch (Exception ex) { ActivityText.Text = $"Green button failed · {ex.Message}"; Log($"ERROR: {ex.Message}"); }
        };
        shortcutRow.Children.Add(green);
        shortcutRow.Children.Add(aeLock);
        exposurePanel.Children.Add(shortcutRow);

        AddSection(jpegPanel, "JPEG Settings");
        jpegPanel.Children.Add(resolutions);
        jpegPanel.Children.Add(quality);
        jpegPanel.Children.Add(tone);
        jpegPanel.Children.Add(saturation.View);
        jpegPanel.Children.Add(sharpness.View);
        jpegPanel.Children.Add(contrast.View);
        jpegPanel.Children.Add(hue.View);

        var columns = new Grid { ColumnSpacing = 16, HorizontalAlignment = HorizontalAlignment.Stretch };
        columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var jpegCard = SectionCard(jpegPanel);
        jpegCard.HorizontalAlignment = HorizontalAlignment.Stretch;
        jpegCard.MinWidth = 0;
        Grid.SetColumn(jpegCard, 1);
        columns.Children.Add(jpegCard);

        var savePanel = new StackPanel { Spacing = 4 };
        AddSection(savePanel, "Save Settings");
        var saveActionRow = new Grid { ColumnSpacing = 6 };
        saveActionRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        saveActionRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        saveActionRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        saveActionRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        saveActionRow.Children.Add(new TextBlock { Text = "Type", VerticalAlignment = VerticalAlignment.Center });
        Grid.SetColumn(fileFormat, 1);
        saveActionRow.Children.Add(fileFormat);
        Grid.SetColumn(saveAs, 2);
        Grid.SetColumn(deleteBuffer, 3);
        saveActionRow.Children.Add(saveAs);
        saveActionRow.Children.Add(deleteBuffer);
        savePanel.Children.Add(saveActionRow);
        var optionsRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        optionsRow.Children.Add(autoSave);
        optionsRow.Children.Add(autoDelete);
        savePanel.Children.Add(optionsRow);
        var nameRow = new Grid { ColumnSpacing = 6 };
        nameRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Auto) });
        nameRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        nameRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Auto) });
        nameRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(72) });
        nameRow.Children.Add(new TextBlock { Text = "Name", VerticalAlignment = VerticalAlignment.Center });
        prefix.MaxWidth = 220;
        nameRow.Children.Add(prefix);
        Grid.SetColumn(prefix, 1);
        var counterLabel = new TextBlock { Text = "#", VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(counterLabel, 2);
        nameRow.Children.Add(counterLabel);
        Grid.SetColumn(counter, 3);
        nameRow.Children.Add(counter);
        savePanel.Children.Add(nameRow);
        var folderRow = new Grid { ColumnSpacing = 8 };
        folderRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        folderRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(folder, 0);
        Grid.SetColumn(browse, 1);
        folderRow.Children.Add(folder);
        folderRow.Children.Add(browse);
        savePanel.Children.Add(folderRow);

        var content = new StackPanel { Spacing = 4, HorizontalAlignment = HorizontalAlignment.Stretch };
        var exposureCard = SectionCard(exposurePanel);
        exposureCard.HorizontalAlignment = HorizontalAlignment.Stretch;
        exposureCard.MinWidth = 0;
        columns.Children.Add(exposureCard);
        content.Children.Add(columns);
        content.Children.Add(SectionCard(savePanel));
        var dialog = new ContentDialog
        {
            Title = "Camera Settings",
            Content = content,
            CloseButtonText = "Done",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = XamlRoot,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
            MinWidth = 760,
            Width = 900,
            MaxWidth = 900,
            MaxHeight = 1000
        };

        return new SettingsDialogControls
        {
            Dialog = dialog, Mode = mode, Aperture = aperture.Slider, ApertureValues = apertureValues,
            Shutter = shutter.Slider, ShutterValues = shutterValues, Iso = iso.Slider, IsoValues = isoValues,
            ExposureCompensation = ec.Slider, Resolution = resolutions, Quality = quality, Tone = tone,
            Saturation = saturation.Slider, Sharpness = sharpness.Slider, Contrast = contrast.Slider, Hue = hue.Slider,
            FileFormat = fileFormat, SaveAs = saveAs, DeleteBuffer = deleteBuffer, AeLock = aeLock, AutoSave = autoSave, AutoDelete = autoDelete,
            Prefix = prefix, Counter = counter, Folder = folder
        };
    }

    private static ComboBox CreateCombo(string header, string[] labels, int selectedIndex)
    {
        var combo = new ComboBox { Header = string.IsNullOrWhiteSpace(header) ? null : header, HorizontalAlignment = HorizontalAlignment.Stretch };
        for (var i = 0; i < labels.Length; i++) combo.Items.Add(new ComboBoxItem { Content = labels[i], Tag = i });
        if (combo.Items.Count > 0) combo.SelectedIndex = Math.Clamp(selectedIndex, 0, combo.Items.Count - 1);
        return combo;
    }

    private static SliderRow AddSlider(string label, double minimum, double maximum, double value, double step, Func<double, string> format)
    {
        var row = new StackPanel { Spacing = 1 };
        var heading = new Grid();
        heading.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        heading.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        heading.Children.Add(new TextBlock { Text = label });
        var valueText = new TextBlock { Text = format(value), HorizontalAlignment = HorizontalAlignment.Right };
        Grid.SetColumn(valueText, 1);
        heading.Children.Add(valueText);
        row.Children.Add(heading);
        var slider = new Slider
        {
            Minimum = minimum,
            Maximum = maximum,
            Value = Math.Clamp(value, minimum, maximum),
            StepFrequency = step,
            TickFrequency = step,
            Height = 24,
            MinHeight = 24,
            Margin = new Thickness(0, -4, 0, -4),
            IsThumbToolTipEnabled = false
        };
        slider.ValueChanged += (_, args) => valueText.Text = format(args.NewValue);
        row.Children.Add(slider);
        return new SliderRow(slider, row);
    }

    private static int NearestIndex(IEnumerable<double> values, double target)
    {
        var list = values.ToArray();
        if (list.Length == 0) return 0;
        var best = 0;
        for (var i = 1; i < list.Length; i++) if (Math.Abs(list[i] - target) < Math.Abs(list[best] - target)) best = i;
        return best;
    }

    private static void AddSection(StackPanel panel, string title) => panel.Children.Add(new TextBlock { Text = title, FontSize = 18 });

    private static Border SectionCard(UIElement content) => new()
    {
        BorderThickness = new Thickness(1),
        BorderBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(80, 128, 128, 128)),
        CornerRadius = new CornerRadius(8),
            Padding = new Thickness(6),
        Child = content
    };

    private void WireLiveSettings(CameraSettingsState state, SettingsDialogControls controls)
    {
        controls.Mode.SelectionChanged += (_, _) =>
        {
            var mode = controls.Mode.SelectedIndex;
            if (state.HasUserMode && mode >= 0) QueueSettingUpdate("mode", camera => camera.SetExposureModeAsync(mode));
        };
        controls.Aperture.ValueChanged += (_, _) =>
        {
            var value = controls.ApertureValues[Math.Clamp((int)Math.Round(controls.Aperture.Value), 0, controls.ApertureValues.Length - 1)];
            QueueSettingUpdate("aperture", camera => camera.SetApertureAsync(value));
        };
        controls.Shutter.ValueChanged += (_, _) =>
        {
            var value = controls.ShutterValues[Math.Clamp((int)Math.Round(controls.Shutter.Value), 0, controls.ShutterValues.Length - 1)];
            QueueSettingUpdate("shutter", camera => camera.SetShutterAsync(value.Numerator, value.Denominator));
        };
        controls.Iso.ValueChanged += (_, _) =>
        {
            var value = controls.IsoValues[Math.Clamp((int)Math.Round(controls.Iso.Value), 0, controls.IsoValues.Length - 1)];
            QueueSettingUpdate("iso", camera => camera.SetIsoAsync((uint)value));
        };
        controls.ExposureCompensation.ValueChanged += (_, _) =>
        {
            var value = (int)Math.Round(controls.ExposureCompensation.Value);
            QueueSettingUpdate("ec", camera => camera.SetExposureCompensationAsync(value));
        };
        controls.Resolution.SelectionChanged += (_, _) =>
        {
            if (controls.Resolution.SelectedItem is ComboBoxItem item && item.Tag is int value)
                QueueSettingUpdate("resolution", camera => camera.SetJpegResolutionAsync(value));
        };
        controls.Quality.SelectionChanged += (_, _) =>
        {
            if (controls.Quality.SelectedItem is ComboBoxItem item && item.Tag is int value)
                QueueSettingUpdate("quality", camera => camera.SetJpegQualityAsync(value));
        };
        controls.Tone.SelectionChanged += (_, _) =>
        {
            if (controls.Tone.SelectedItem is ComboBoxItem item && item.Tag is int value)
                QueueSettingUpdate("tone", camera => camera.SetJpegToneAsync(value));
        };
        void SetJpegProperties() => QueueSettingUpdate("jpeg-properties", camera => camera.SetJpegPropertiesAsync(
            (int)Math.Round(controls.Saturation.Value), (int)Math.Round(controls.Sharpness.Value),
            (int)Math.Round(controls.Contrast.Value), (int)Math.Round(controls.Hue.Value), state.HasJpegHue));
        controls.Saturation.ValueChanged += (_, _) => SetJpegProperties();
        controls.Sharpness.ValueChanged += (_, _) => SetJpegProperties();
        controls.Contrast.ValueChanged += (_, _) => SetJpegProperties();
        controls.Hue.ValueChanged += (_, _) => SetJpegProperties();
        controls.FileFormat.SelectionChanged += (_, _) =>
        {
            var format = controls.FileFormat.SelectedIndex;
            if (format >= 0)
            {
                _cameraFileFormat = format;
                _syncingFileFormat = true;
                BufferTypeBox.SelectedIndex = format;
                _syncingFileFormat = false;
                QueueSettingUpdate("file-format", camera => camera.SetFileFormatAsync(format));
            }
        };
        controls.AeLock.Checked += (_, _) => QueueSettingUpdate("ae-lock", camera => camera.SetAeLockAsync(true));
        controls.AeLock.Unchecked += (_, _) => QueueSettingUpdate("ae-lock", camera => camera.SetAeLockAsync(false));
    }

    private void QueueSettingUpdate(string key, Func<CameraDevice, Task> update)
    {
        if (_pendingSettingUpdates.TryGetValue(key, out var previous))
        {
            previous.Cancellation.Cancel();
            previous.Cancellation.Dispose();
        }
        var source = new CancellationTokenSource();
        var task = RunSettingUpdateAfterDelayAsync(key, update, source);
        _pendingSettingUpdates[key] = new PendingSettingUpdate(source, task);
    }

    private async Task RunSettingUpdateAfterDelayAsync(string key, Func<CameraDevice, Task> update, CancellationTokenSource source)
    {
        try
        {
            await Task.Delay(180, source.Token);
            var camera = _camera;
            if (camera is null) return;
            await update(camera);
            ActivityText.Text = "Camera setting updated.";
            Log($"Updated camera setting: {key}.");
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            ActivityText.Text = $"Could not update {key} · {ex.Message}";
            Log($"ERROR updating {key}: {ex.Message}");
        }
        finally
        {
            if (_pendingSettingUpdates.TryGetValue(key, out var current) && ReferenceEquals(current.Cancellation, source))
            {
                _pendingSettingUpdates.Remove(key);
                source.Dispose();
            }
        }
    }

    private async Task PickSaveFolderAsync(TextBox folderBox)
    {
        var picker = new FolderPicker();
        picker.FileTypeFilter.Add("*");
        if (Application.Current is not App app || app.MainWindow is null) return;
        InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(app.MainWindow));
        var selected = await picker.PickSingleFolderAsync();
        if (selected is not null) folderBox.Text = selected.Path;
    }

    private async Task SaveBufferAsAsync()
    {
        var typeName = (BufferTypeBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? nameof(CameraBufferType.JpegMax);
        if (!Enum.TryParse<CameraBufferType>(typeName, out var type)) return;
        var (extension, label) = type switch
        {
            CameraBufferType.Dng => (".dng", "DNG image"),
            CameraBufferType.Pef => (".pef", "PEF image"),
            CameraBufferType.Preview or CameraBufferType.Thumbnail => (".jpg", "JPEG preview"),
            _ => (".jpg", "JPEG image")
        };
        var picker = new FileSavePicker
        {
            SuggestedStartLocation = PickerLocationId.PicturesLibrary,
            SuggestedFileName = $"{_savePrefix}_{_saveCounter:0000}"
        };
        picker.FileTypeChoices.Add(label, new List<string> { extension });
        if (Application.Current is not App app || app.MainWindow is null) return;
        InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(app.MainWindow));
        var target = await picker.PickSaveFileAsync();
        if (target is null) return;

        DownloadProgress.Visibility = Visibility.Visible;
        DownloadProgress.IsIndeterminate = true;
        ActivityText.Text = $"Downloading buffer 0 · {type}…";
        var result = await RequireCamera().DownloadBufferAsync(0, type, type == CameraBufferType.Preview ? 4 : 0);
        await FileIO.WriteBytesAsync(target, result.Data);
        DownloadProgress.Visibility = Visibility.Collapsed;
        _saveCounter++;
        SavedText.Text = $"Saved {result.Length:N0} bytes · {target.Path}";
        if (type is CameraBufferType.Preview or CameraBufferType.Thumbnail) await ShowPreviewAsync(target.Path);
        if (_autoDelete) await RequireCamera().DeleteBufferAsync(0);
        ActivityText.Text = $"Save complete · {result.Length:N0} bytes";
        Log($"Saved camera buffer 0 ({type}), {result.Length:N0} bytes to {target.Path}.");
    }

    private async void Preview_Click(object sender, RoutedEventArgs e) => await RunUiAsync(async () =>
    {
        var camera = RequireCamera();
        var originalLabel = PreviewButton.Content;
        try
        {
            var status = await camera.GetStatusAsync();
            _lastBufferMask = status.BufferMask;
            if ((status.BufferMask & 1) != 0)
            {
                ActivityText.Text = "Clearing the previous image buffer. Press the camera shutter when prompted…";
                await camera.DeleteBufferAsync(0);
                Log("Cleared previous camera buffer 0 before waiting for a manual capture.");
            }

            PreviewButton.Content = "Waiting for camera shutter…";
            ActivityText.Text = "Waiting for a new camera image. Press the camera’s shutter now…";
            Log("Waiting for a new camera buffer from a manual shutter press (no shutter command sent).");
            var ready = false;
            for (var attempt = 0; attempt < 1200; attempt++)
            {
                await Task.Delay(100);
                status = await camera.GetStatusAsync();
                _lastBufferMask = status.BufferMask;
                if ((status.BufferMask & 1) != 0) { ready = true; break; }
            }
            if (!ready) throw new TimeoutException("No new camera image arrived within two minutes. Press Get preview from camera to try again.");

            await DownloadAsync(CameraBufferType.Preview, previewOnly: true);
            await camera.DeleteBufferAsync(0);
            _lastBufferMask = (await camera.GetStatusAsync()).BufferMask;
            BufferStateText.Text = $"Available buffer mask: 0x{_lastBufferMask:X4}";
            Log("Deleted camera buffer 0 after displaying the manually captured preview.");
        }
        finally
        {
            PreviewButton.Content = originalLabel;
        }
    });

    private async void Download_Click(object sender, RoutedEventArgs e)
    {
        var typeName = (BufferTypeBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? nameof(CameraBufferType.JpegMax);
        if (!Enum.TryParse<CameraBufferType>(typeName, out var type)) return;
        await RunUiAsync(async () => await DownloadAsync(type, previewOnly: type == CameraBufferType.Preview));
    }

    private async Task DownloadAsync(CameraBufferType type, bool previewOnly)
    {
        var camera = RequireCamera();
        DownloadProgress.Visibility = Visibility.Visible;
        DownloadProgress.IsIndeterminate = true;
        DownloadProgress.Value = 0;
        ActivityText.Text = $"Downloading buffer 0 · {type}…";
        Log($"Starting buffer 0 download ({type}).");

        var download = await camera.DownloadBufferAsync(0, type, type == CameraBufferType.Preview ? 4 : 0);
        DownloadProgress.Visibility = Visibility.Collapsed;

        if (previewOnly)
        {
            await ShowPreviewAsync(download.Data);
            ActivityText.Text = "Preview updated from camera buffer 0.";
            Log($"Displayed camera preview ({download.Length:N0} bytes) without saving a file.");
            return;
        }

        var folder = string.IsNullOrWhiteSpace(_saveFolder) ? IOPath.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Pentax K Tether") : _saveFolder;
        Directory.CreateDirectory(folder);
        var extension = type switch
        {
            CameraBufferType.JpegMax or CameraBufferType.JpegMaxM1 or CameraBufferType.JpegMaxM2 or CameraBufferType.JpegMaxM3 or CameraBufferType.Preview or CameraBufferType.Thumbnail => ".jpg",
            CameraBufferType.Dng => ".dng",
            _ => ".pef"
        };
        var path = IOPath.Combine(folder, $"{_savePrefix}_{_saveCounter:0000}_{DateTime.Now:yyyyMMdd-HHmmss}{extension}");
        await File.WriteAllBytesAsync(path, download.Data);
        _saveCounter++;
        SavedText.Text = $"Saved {download.Length:N0} bytes · {path}";

        if (type is CameraBufferType.Preview or CameraBufferType.Thumbnail)
            await ShowPreviewAsync(download.Data);
        else if (type == CameraBufferType.JpegMax || type == CameraBufferType.JpegMaxM1 || type == CameraBufferType.JpegMaxM2 || type == CameraBufferType.JpegMaxM3)
            await ShowPreviewAsync(download.Data);

        if (_autoDelete)
        {
            await RequireCamera().DeleteBufferAsync(0);
            Log("Deleted camera buffer 0 after successful save.");
        }
        ActivityText.Text = $"Download complete · {download.Length:N0} bytes";
        Log($"Downloaded buffer 0 ({type}), {download.Length:N0} bytes to {path}");
    }

    private async Task ShowPreviewAsync(string path)
    {
        var bytes = await File.ReadAllBytesAsync(path);
        await ShowPreviewAsync(bytes);
    }

    private async Task ShowPreviewAsync(byte[] bytes)
    {
        using var stream = new Windows.Storage.Streams.InMemoryRandomAccessStream();
        using (var writer = new Windows.Storage.Streams.DataWriter(stream))
        {
            writer.WriteBytes(bytes);
            await writer.StoreAsync();
            await writer.FlushAsync();
            writer.DetachStream();
        }
        stream.Seek(0);
        var bitmap = new BitmapImage();
        await bitmap.SetSourceAsync(stream);
        PreviewImage.Source = bitmap;
        ThumbnailImage.Source = bitmap;
        PreviewPlaceholder.Visibility = Visibility.Collapsed;
        ThumbnailPlaceholder.Visibility = Visibility.Collapsed;
        await ShowHistogramAsync(stream);
    }

    private async Task ShowHistogramAsync(Windows.Storage.Streams.IRandomAccessStream stream)
    {
        stream.Seek(0);
        var decoder = await BitmapDecoder.CreateAsync(stream);
        var pixels = await decoder.GetPixelDataAsync(BitmapPixelFormat.Rgba8, BitmapAlphaMode.Ignore,
            new BitmapTransform(), ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage);
        var data = pixels.DetachPixelData();
        var bins = new int[3, 256];
        for (var i = 0; i + 3 < data.Length; i += 4)
        {
            bins[0, data[i]]++;
            bins[1, data[i + 1]]++;
            bins[2, data[i + 2]]++;
        }

        HistogramCanvas.Children.Clear();
        var width = Math.Max(320, HistogramCanvas.ActualWidth);
        HistogramCanvas.Width = width;
        var max = Math.Max(1, Enumerable.Range(0, 256).SelectMany(x => Enumerable.Range(0, 3).Select(c => bins[c, x])).Max());
        var colors = new[]
        {
            Windows.UI.Color.FromArgb(255, 255, 70, 70),
            Windows.UI.Color.FromArgb(255, 40, 220, 80),
            Windows.UI.Color.FromArgb(255, 70, 120, 255)
        };
        for (var channel = 0; channel < 3; channel++)
        {
            var points = new PointCollection();
            for (var x = 0; x < 256; x++)
                points.Add(new Windows.Foundation.Point(x * (width - 1) / 255d, 98 - bins[channel, x] * 96d / max));
            HistogramCanvas.Children.Add(new Polyline { Points = points, Stroke = new SolidColorBrush(colors[channel]), StrokeThickness = 1.25 });
        }
        HistogramCanvas.Visibility = Visibility.Visible;
    }

    private async void Disconnect_Click(object sender, RoutedEventArgs e)
    {
        await RunUiAsync(async () =>
        {
            if (_camera is not null)
            {
                _camera.ProgressChanged -= Camera_ProgressChanged;
                await _camera.DisconnectAsync();
                _camera.Dispose();
                _camera = null;
            }
            ConnectionText.Text = "Disconnected · ready to discover and reconnect";
            ActivityText.Text = "Camera disconnected.";
            SetConnected(false);
            ClearStatus();
            _lastBufferMask = 0;
            Log("Disconnected cleanly.");
        });
    }

    public async Task ShutdownAsync()
    {
        foreach (var pending in _pendingSettingUpdates.Values) pending.Cancellation.Cancel();
        await Task.WhenAll(_pendingSettingUpdates.Values.Select(update => update.Task).ToArray());
        var camera = _camera;
        if (camera is null) return;
        _camera = null;
        camera.ProgressChanged -= Camera_ProgressChanged;
        try { await camera.DisconnectAsync(); }
        finally { camera.Dispose(); }
    }

    private async void StatusDetails_Click(object sender, RoutedEventArgs e) => await RunUiAsync(async () =>
    {
        ActivityText.Text = "Loading full camera status and settings…";
        var details = await RequireCamera().GetFullStatusInfoAsync();
        var lineCount = details.Count(character => character == '\n') + 1;
        ActivityText.Text = $"Full camera status loaded · {lineCount} lines.";
        Log($"Loaded full camera status and settings ({lineCount} lines).");
        await ShowTextDialogAsync("Status info", details);
    });

    private async void StatusHex_Click(object sender, RoutedEventArgs e) => await RunUiAsync(async () =>
    {
        var bytes = await RequireCamera().GetStatusBufferAsync();
        var lines = new List<string>();
        for (var offset = 0; offset < bytes.Length; offset += 16)
        {
            var chunk = bytes.Skip(offset).Take(16);
            lines.Add($"0x{offset:X4} | {string.Join(" ", chunk.Select(b => b.ToString("X2")))}");
        }
        await ShowTextDialogAsync("Status hexdump", string.Join(Environment.NewLine, lines));
    });

    private async Task ShowTextDialogAsync(string title, string text)
    {
        var box = new TextBox
        {
            AcceptsReturn = true,
            IsReadOnly = true,
            Text = text,
            TextWrapping = TextWrapping.NoWrap,
            FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Consolas"),
            FontSize = 15,
            Width = 760,
            Height = 500
        };
        var dialog = new ContentDialog
        {
            Title = title,
            Content = box,
            CloseButtonText = "Close",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = XamlRoot,
            MinWidth = 640,
            MinHeight = 560
        };
        await dialog.ShowAsync();
    }

    private void Camera_ProgressChanged(object? sender, CameraProgress progress)
    {
        _dispatcher.TryEnqueue(() =>
        {
            if (progress.Total == 0) return;
            DownloadProgress.IsIndeterminate = false;
            DownloadProgress.Maximum = progress.Total;
            DownloadProgress.Value = Math.Min(progress.Current, progress.Total);
            ActivityText.Text = $"Downloading · {progress.Current:N0} / {progress.Total:N0} bytes ({progress.Current * 100d / progress.Total:0}%)";
        });
    }

    private CameraDevice RequireCamera() => _camera ?? throw new InvalidOperationException("Connect to a camera first.");

    private async Task RunUiAsync(Func<Task> action)
    {
        if (_busy) return;
        _busy = true;
        SetBusy(true);
        try { await action(); }
        catch (Exception ex)
        {
            DownloadProgress.Visibility = Visibility.Collapsed;
            ActivityText.Text = $"Action failed · {ex.Message}";
            Log($"ERROR: {ex.Message}");
            if (ex is CameraInitializationException)
                ConnectionText.Text = "Camera not discovered · check USB Mass Storage mode, power, USB connection, and drive assignment";
        }
        finally { _busy = false; SetBusy(false); }
    }

    private void SetConnected(bool connected)
    {
        RefreshButton.IsEnabled = DisconnectButton.IsEnabled = FocusButton.IsEnabled = ShutterButton.IsEnabled = CameraSettingsButton.IsEnabled = DownloadButton.IsEnabled = PreviewButton.IsEnabled = StatusDetailsButton.IsEnabled = StatusHexButton.IsEnabled = connected;
        ConnectButton.IsEnabled = !connected;
    }

    private void SetBusy(bool busy)
    {
        ConnectButton.IsEnabled = !busy && _camera is null;
        RefreshButton.IsEnabled = DisconnectButton.IsEnabled = FocusButton.IsEnabled = ShutterButton.IsEnabled = CameraSettingsButton.IsEnabled = DownloadButton.IsEnabled = PreviewButton.IsEnabled = StatusDetailsButton.IsEnabled = StatusHexButton.IsEnabled = !busy && _camera is not null;
    }

    private void ClearStatus()
    {
        IsoText.Text = ShutterStateText.Text = ApertureText.Text = ExposureText.Text = ModeText.Text = FocusModeText.Text = "—";
        BufferStateText.Text = "Buffers: —";
        SettingsText.Text = "Camera settings will appear after connecting.";
    }

    private static string FormatShutter(CameraRational value) => value.Numerator == 0 ? "Bulb" : value.Numerator >= value.Denominator ? $"{value.Value:0.##} s" : $"{value.Denominator / Math.Max(1, value.Numerator)} s";
    private static string Friendly<T>(T value) where T : Enum => string.Concat(value.ToString().Select((c, i) => i > 0 && char.IsUpper(c) ? $" {c}" : c.ToString()));
    private static string ExposureModeName(CameraExposureMode mode) => (int)mode switch
    {
        0 => "Green", 1 => "P", 2 => "Sv", 3 => "Tv", 4 => "Av", 5 => "TAv", 6 => "M", 7 => "Bulb", 8 => "X",
        _ => Friendly(mode)
    };
    private static string Setting<T>(CameraSetting<T> value) => value.Status switch
    {
        CameraSettingStatus.NotAvailable => "not available",
        CameraSettingStatus.Unknown => "unknown",
        _ => value.Value?.ToString() ?? "unknown"
    };

    private void Log(string message) => LogBox.Text = $"[{DateTime.Now:HH:mm:ss}] {message}\n" + LogBox.Text;
}
