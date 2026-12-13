using System.Runtime.InteropServices;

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

    public async Task<CameraSettings> GetSettingsAsync(CancellationToken cancellationToken = default) => await RunAsync(() =>
    {
        EnsureConnected("get settings");
        Check("get settings", NativeMethods.pslr_get_settings_json(_handle, out var s));
        return new CameraSettings(Bool(s.OnePushBracketing), Bool(s.BulbModePressPress), Bool(s.BulbTimer), UInt16(s.BulbTimerSeconds),
            Bool(s.UsingApertureRing), Bool(s.ShakeReduction), Bool(s.Astrotracer), UInt16(s.AstrotracerTimerSeconds),
            Bool(s.HorizonCorrection), Bool(s.RemoteBulbModePressPress));
    }, cancellationToken).ConfigureAwait(false);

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
