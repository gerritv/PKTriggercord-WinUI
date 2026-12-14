using System.Runtime.InteropServices;
using System.Text;

namespace PKTriggercord_WinUI.Interop;

/// <summary>Serialized, asynchronous access to one native camera handle.</summary>
public sealed class CameraDevice : IDisposable
{
    private readonly SafeCameraHandle _handle;
    private readonly SemaphoreSlim _operation = new(1, 1);
    private bool _connected;
    private bool _disposed;
    private NativeMethods.ProgressCallback? _nativeProgressCallback;

    private CameraDevice(SafeCameraHandle handle) => _handle = handle;
    public event Action<object?, CameraProgress>? ProgressChanged;

    public static CameraDevice Create(string? model = null, string? device = null)
    {
        if (model is not null) ArgumentException.ThrowIfNullOrWhiteSpace(model);
        if (device is not null) ArgumentException.ThrowIfNullOrWhiteSpace(device);
        var handle = NativeMethods.pslr_init(model, device);
        if (handle is null || handle.IsInvalid) { handle?.Dispose(); throw new CameraInitializationException(model, device); }
        return new CameraDevice(handle);
    }

    public Task ConnectAsync(CancellationToken cancellationToken = default) => RunAsync(() =>
    {
        if (_connected) return;
        Check("connect", NativeMethods.pslr_connect(_handle));
        _connected = true;
    }, cancellationToken);

    public Task DisconnectAsync(CancellationToken cancellationToken = default) => RunAsync(() =>
    {
        if (!_connected) return;
        Check("disconnect", NativeMethods.pslr_disconnect(_handle));
        _connected = false;
    }, cancellationToken);

    public Task FocusAsync(CancellationToken cancellationToken = default) => RunAsync(() => { EnsureConnected("focus"); Check("focus", NativeMethods.pslr_focus(_handle)); }, cancellationToken);
    public Task ShutterAsync(CancellationToken cancellationToken = default) => RunAsync(() => { EnsureConnected("shutter"); Check("shutter", NativeMethods.pslr_shutter(_handle)); }, cancellationToken);

    public async Task<CameraStatus> GetStatusAsync(CancellationToken cancellationToken = default) => await RunAsync(() =>
    {
        EnsureConnected("get status");
        Check("get status", NativeMethods.pslr_get_status(_handle, out var s));
        return new CameraStatus(s.BufferMask, s.CurrentIso, ToPublic(s.CurrentShutterSpeed), ToPublic(s.CurrentAperture),
            ToPublic(s.ExposureCompensation), (CameraExposureMode)s.ExposureMode, (CameraDriveMode)s.DriveMode, (CameraFocusMode)s.AfMode, s.WhiteBalanceMode,
            s.Battery1, s.Battery2, s.Battery3, s.Battery4);
    }, cancellationToken).ConfigureAwait(false);

    public async Task<byte[]> GetStatusBufferAsync(CancellationToken cancellationToken = default) => await RunAsync(() =>
    {
        EnsureConnected("get status buffer");
        // pslr_get_status_buffer always writes MAX_STATUS_BUF_SIZE bytes (456),
        // even when the model-specific display length is shorter or unspecified.
        var buffer = new byte[456];
        Check("get status buffer", NativeMethods.pslr_get_status_buffer(_handle, buffer));
        return buffer;
    }, cancellationToken).ConfigureAwait(false);

    public async Task<string> GetFullStatusInfoAsync(CancellationToken cancellationToken = default) => await RunAsync(() =>
    {
        EnsureConnected("get full status info");
        Check("get status", NativeMethods.pslr_get_status(_handle, out var status));
        Check("get settings", NativeMethods.pslr_get_settings_json(_handle, out var settings));
        var lines = new List<string>
        {
            Info("current iso", status.CurrentIso),
            Info("current shutter speed", Rational(status.CurrentShutterSpeed)),
            Info("camera max shutter speed", Rational(status.MaxShutterSpeed)),
            Info("current aperture", Rational(status.CurrentAperture)),
            Info("lens max aperture", Rational(status.LensMaxAperture)),
            Info("lens min aperture", Rational(status.LensMinAperture)),
            Info("set shutter speed", Rational(status.SetShutterSpeed)),
            Info("set aperture", Rational(status.SetAperture)),
            Info("fixed iso", status.FixedIso),
            Info("auto iso", $"{status.AutoIsoMin}-{status.AutoIsoMax}"),
            Info("jpeg quality", status.JpegQuality),
            Info("jpeg resolution code", status.JpegResolution),
            Info("jpeg image tone code", status.JpegImageTone),
            Info("jpeg saturation", status.JpegSaturation),
            Info("jpeg contrast", status.JpegContrast),
            Info("jpeg sharpness", status.JpegSharpness),
            Info("jpeg hue", status.JpegHue),
            Info("zoom", $"{RationalValue(status.Zoom):0.00} mm"),
            Info("focus", status.Focus),
            Info("color space code", status.ColorSpace),
            Info("image format code", status.ImageFormat),
            Info("raw format code", status.RawFormat),
            Info("light meter flags", status.LightMeterFlags),
            Info("exposure compensation", $"{RationalValue(status.ExposureCompensation):0.00} EV"),
            Info("custom ev steps", status.CustomEvSteps),
            Info("custom sensitivity steps", status.CustomSensitivitySteps),
            Info("exposure mode", status.ExposureMode),
            Info("scene mode", status.SceneMode),
            Info("user mode flag", status.UserModeFlag),
            Info("ae metering mode", status.AeMeteringMode),
            Info("af mode", status.AfMode),
            Info("af point selection", status.AfPointSelect),
            Info("selected af point", status.SelectedAfPoint),
            Info("focused af point", status.FocusedAfPoint),
            Info("drive mode", status.DriveMode),
            Info("auto bracket mode", status.AutoBracketMode),
            Info("auto bracket picture count", status.AutoBracketPictureCount),
            Info("auto bracket picture counter", status.AutoBracketPictureCounter),
            Info("auto bracket ev", Rational(status.AutoBracketEv)),
            Info("shake reduction", status.ShakeReduction),
            Info("white balance mode", status.WhiteBalanceMode),
            Info("white balance adjustment Mg/Ba", $"{status.WhiteBalanceAdjustMg}/{status.WhiteBalanceAdjustBa}"),
            Info("flash mode", status.FlashMode),
            Info("flash exposure compensation", status.FlashExposureCompensation / 256d),
            Info("manual mode ev", status.ManualModeEv / 10d),
            Info("lens id", $"{status.LensId1:X8}:{status.LensId2:X8}"),
            Info("battery", $"{status.Battery1 / 100d:0.00}V {status.Battery2 / 100d:0.00}V {status.Battery3 / 100d:0.00}V {status.Battery4 / 100d:0.00}V"),
            Info("buffer mask", $"0x{status.BufferMask:X4}")
        };

        lines.Add("");
        lines.Add("Camera settings");
        lines.Add(Info("one push bracketing", Setting(Bool(settings.OnePushBracketing))));
        lines.Add(Info("bulb mode press-press", Setting(Bool(settings.BulbModePressPress))));
        lines.Add(Info("bulb timer", Setting(Bool(settings.BulbTimer))));
        lines.Add(Info("bulb timer seconds", Setting(UInt16(settings.BulbTimerSeconds))));
        lines.Add(Info("using aperture ring", Setting(Bool(settings.UsingApertureRing))));
        lines.Add(Info("shake reduction setting", Setting(Bool(settings.ShakeReduction))));
        lines.Add(Info("astrotracer", Setting(Bool(settings.Astrotracer))));
        lines.Add(Info("astrotracer timer seconds", Setting(UInt16(settings.AstrotracerTimerSeconds))));
        lines.Add(Info("horizon correction", Setting(Bool(settings.HorizonCorrection))));
        lines.Add(Info("remote bulb press-press", Setting(Bool(settings.RemoteBulbModePressPress))));
        return string.Join(Environment.NewLine, lines);
    }, cancellationToken).ConfigureAwait(false);

    public async Task<CameraSettings> GetSettingsAsync(CancellationToken cancellationToken = default) => await RunAsync(() =>
    {
        EnsureConnected("get settings");
        Check("get settings", NativeMethods.pslr_get_settings_json(_handle, out var s));
        return new CameraSettings(Bool(s.OnePushBracketing), Bool(s.BulbModePressPress), Bool(s.BulbTimer), UInt16(s.BulbTimerSeconds),
            Bool(s.UsingApertureRing), Bool(s.ShakeReduction), Bool(s.Astrotracer), UInt16(s.AstrotracerTimerSeconds),
            Bool(s.HorizonCorrection), Bool(s.RemoteBulbModePressPress));
    }, cancellationToken).ConfigureAwait(false);

    public async Task<CameraSettingsState> GetCameraSettingsStateAsync(CancellationToken cancellationToken = default) => await RunAsync(() =>
    {
        EnsureConnected("get camera settings");
        Check("get status", NativeMethods.pslr_get_status(_handle, out var s));
        var status = ToPublic(s);
        var propertyShift = Math.Max(0, (NativeMethods.pslr_get_model_jpeg_property_levels(_handle) - 1) / 2);
        var resolutionsPointer = NativeMethods.pslr_get_model_jpeg_resolutions(_handle);
        if (resolutionsPointer == IntPtr.Zero) throw new InvalidDataException("The camera did not report its JPEG resolution options.");
        var resolutions = Enumerable.Range(0, 4).Select(i => Marshal.ReadInt32(resolutionsPointer, i * sizeof(int))).Where(value => value > 0).ToArray();
        var maxStars = Math.Max(1, NativeMethods.pslr_get_model_max_jpeg_stars(_handle));
        return new CameraSettingsState(status, ToPublic(s.SetShutterSpeed), ToPublic(s.SetAperture),
            ToPublic(s.LensMinAperture), ToPublic(s.LensMaxAperture), (int)s.JpegQuality,
            NativeMethods.pslr_get_jpeg_resolution(_handle, (int)s.JpegResolution), (int)s.JpegImageTone,
            (int)s.JpegSaturation - propertyShift, (int)s.JpegSharpness - propertyShift,
            (int)s.JpegContrast - propertyShift, (int)s.JpegHue - propertyShift,
            resolutions, maxStars, propertyShift, NativeMethods.pslr_get_model_max_supported_image_tone(_handle),
            NativeMethods.pslr_get_model_has_jpeg_hue(_handle), s.UserModeFlag != 0,
            (s.LightMeterFlags & 0x8) != 0, s.ImageFormat == (uint)CameraImageFormat.Jpeg ? 2 : s.RawFormat == (uint)CameraRawFormat.Pef ? 0 : 1);
    }, cancellationToken).ConfigureAwait(false);

    public Task SetExposureModeAsync(int mode, CancellationToken cancellationToken = default) => SetCameraValueAsync("set exposure mode", () => NativeMethods.pslr_set_exposure_mode(_handle, mode), cancellationToken);
    public Task SetIsoAsync(uint value, CancellationToken cancellationToken = default) => SetCameraValueAsync("set ISO", () => NativeMethods.pslr_set_iso(_handle, value, 0, 0), cancellationToken);
    public Task SetApertureAsync(int tenths, CancellationToken cancellationToken = default) => SetCameraValueAsync("set aperture", () => NativeMethods.pslr_set_aperture(_handle, new NativeRational { Numerator = tenths, Denominator = 10 }), cancellationToken);
    public Task SetShutterAsync(int numerator, int denominator, CancellationToken cancellationToken = default) => SetCameraValueAsync("set shutter speed", () => NativeMethods.pslr_set_shutter(_handle, new NativeRational { Numerator = numerator, Denominator = denominator }), cancellationToken);
    public Task SetExposureCompensationAsync(int tenths, CancellationToken cancellationToken = default) => SetCameraValueAsync("set exposure compensation", () => NativeMethods.pslr_set_expose_compensation(_handle, new NativeRational { Numerator = tenths, Denominator = 10 }), cancellationToken);
    public Task SetJpegQualityAsync(int stars, CancellationToken cancellationToken = default) => SetCameraValueAsync("set JPEG quality", () => NativeMethods.pslr_set_jpeg_stars(_handle, stars), cancellationToken);
    public Task SetJpegResolutionAsync(int megapixels, CancellationToken cancellationToken = default) => SetCameraValueAsync("set JPEG resolution", () => NativeMethods.pslr_set_jpeg_resolution(_handle, megapixels), cancellationToken);
    public Task SetJpegToneAsync(int tone, CancellationToken cancellationToken = default) => SetCameraValueAsync("set JPEG image tone", () => NativeMethods.pslr_set_jpeg_image_tone(_handle, tone), cancellationToken);
    public Task SetJpegPropertiesAsync(int saturation, int sharpness, int contrast, int hue, bool setHue, CancellationToken cancellationToken = default) => RunAsync(() =>
    {
        EnsureConnected("set JPEG properties");
        Check("set JPEG saturation", NativeMethods.pslr_set_jpeg_saturation(_handle, saturation));
        Check("set JPEG sharpness", NativeMethods.pslr_set_jpeg_sharpness(_handle, sharpness));
        Check("set JPEG contrast", NativeMethods.pslr_set_jpeg_contrast(_handle, contrast));
        if (setHue) Check("set JPEG hue", NativeMethods.pslr_set_jpeg_hue(_handle, hue));
    }, cancellationToken);
    public Task SetFileFormatAsync(int format, CancellationToken cancellationToken = default) => SetCameraValueAsync("set file format", () => NativeMethods.pslr_set_user_file_format(_handle, format), cancellationToken);
    public Task DeleteBufferAsync(int bufferNumber, CancellationToken cancellationToken = default) => SetCameraValueAsync("delete buffer", () => NativeMethods.pslr_delete_buffer(_handle, bufferNumber), cancellationToken);
    public Task GreenButtonAsync(CancellationToken cancellationToken = default) => SetCameraValueAsync("green button", () => NativeMethods.pslr_green_button(_handle), cancellationToken);
    public Task SetAeLockAsync(bool locked, CancellationToken cancellationToken = default) => SetCameraValueAsync("AE lock", () => NativeMethods.pslr_ae_lock(_handle, locked), cancellationToken);

    public async Task<CameraDownload> DownloadBufferAsync(int bufferNumber, CameraBufferType type, int resolution = 0, CancellationToken cancellationToken = default)
    {
        return await RunAsync(() =>
        {
            EnsureConnected("download buffer");
            var result = NativeMethods.pslr_get_buffer(_handle, bufferNumber, (NativeBufferType)type, resolution, out var pointer, out var length);
            if (result != 0) { if (pointer != IntPtr.Zero) NativeMethods.pktriggercord_free(pointer); Check("download buffer", result); }
            if (length > int.MaxValue) { NativeMethods.pktriggercord_free(pointer); throw new InvalidDataException($"Native buffer length {length} exceeds the supported managed array size."); }
            try
            {
                var bytes = new byte[(int)length];
                if (length != 0) Marshal.Copy(pointer, bytes, 0, bytes.Length);
                return new CameraDownload(bufferNumber, type, bytes);
            }
            finally { if (pointer != IntPtr.Zero) NativeMethods.pktriggercord_free(pointer); }
        }, cancellationToken).ConfigureAwait(false);
    }

    public Task SetProgressCallbackAsync(CancellationToken cancellationToken = default) => RunAsync(() =>
    {
        _nativeProgressCallback = (current, total) => ProgressChanged?.Invoke(this, new CameraProgress(current, total));
        Check("set progress callback", NativeMethods.pslr_set_progress_callback(_handle, _nativeProgressCallback, UIntPtr.Zero));
    }, cancellationToken);

    private async Task RunAsync(Action action, CancellationToken token)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await _operation.WaitAsync(token).ConfigureAwait(false);
        try { ObjectDisposedException.ThrowIf(_disposed, this); await Task.Run(action, token).ConfigureAwait(false); }
        finally { _operation.Release(); }
    }

    private Task SetCameraValueAsync(string operation, Func<int> nativeAction, CancellationToken cancellationToken) => RunAsync(() =>
    {
        EnsureConnected(operation);
        Check(operation, nativeAction());
    }, cancellationToken);

    private async Task<T> RunAsync<T>(Func<T> action, CancellationToken token)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await _operation.WaitAsync(token).ConfigureAwait(false);
        try { ObjectDisposedException.ThrowIf(_disposed, this); return await Task.Run(action, token).ConfigureAwait(false); }
        finally { _operation.Release(); }
    }

    private void EnsureConnected(string operation)
    {
        if (!_connected) throw new InvalidOperationException($"Cannot {operation}: camera is not connected.");
    }
    private static void Check(string operation, int result) { if (result != 0) throw new CameraException(operation, result); }
    private static CameraRational ToPublic(NativeRational r) => new(r.Numerator, r.Denominator);
    private static CameraSetting<bool> Bool(NativeBoolSetting s) => new((CameraSettingStatus)s.Status, s.Value);
    private static CameraSetting<ushort> UInt16(NativeUInt16Setting s) => new((CameraSettingStatus)s.Status, s.Value);
    private static CameraStatus ToPublic(NativeStatus s) => new(s.BufferMask, s.CurrentIso, ToPublic(s.CurrentShutterSpeed), ToPublic(s.CurrentAperture),
        ToPublic(s.ExposureCompensation), (CameraExposureMode)s.ExposureMode, (CameraDriveMode)s.DriveMode, (CameraFocusMode)s.AfMode,
        s.WhiteBalanceMode, s.Battery1, s.Battery2, s.Battery3, s.Battery4);
    private static string Info(string name, object? value) => $"{name,-32}: {value}";
    private static string Rational(NativeRational value) => value.Denominator == 0
        ? $"{value.Numerator}/{value.Denominator}"
        : $"{value.Numerator}/{value.Denominator} ({(double)value.Numerator / value.Denominator:0.###})";
    private static double RationalValue(NativeRational value) => value.Denominator == 0 ? double.NaN : (double)value.Numerator / value.Denominator;
    private static string Setting<T>(CameraSetting<T> setting) => setting.Status switch
    {
        CameraSettingStatus.NotAvailable => "N/A",
        CameraSettingStatus.Unknown => "Unknown",
        _ => setting.Value?.ToString() ?? "Unknown"
    };

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        // Native calls are synchronous; wait for any in-flight worker before releasing its handle.
        _operation.Wait();
        try
        {
            if (_connected) { NativeMethods.pslr_disconnect(_handle); _connected = false; }
            _nativeProgressCallback = null;
            _handle.Dispose();
        }
        finally { _operation.Release(); _operation.Dispose(); }
        GC.SuppressFinalize(this);
    }
}
