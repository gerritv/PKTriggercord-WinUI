using System.Runtime.InteropServices;

namespace PKTriggercord_WinUI.Interop;

internal static class NativeMethods
{
    internal const string LibraryName = "PKTriggerCord.Native.dll";

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
    internal static extern SafeCameraHandle pslr_init(string? model, string? device);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] internal static extern int pslr_connect(SafeCameraHandle handle);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] internal static extern int pslr_disconnect(SafeCameraHandle handle);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] internal static extern int pslr_shutdown(IntPtr handle);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] internal static extern int pslr_shutter(SafeCameraHandle handle);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] internal static extern int pslr_focus(SafeCameraHandle handle);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] internal static extern int pslr_get_status(SafeCameraHandle handle, out NativeStatus status);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] internal static extern int pslr_get_model_status_buffer_size(SafeCameraHandle handle);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] internal static extern int pslr_get_status_buffer(SafeCameraHandle handle, [Out] byte[] statusBuffer);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] internal static extern int pslr_get_settings_json(SafeCameraHandle handle, out NativeSettings settings);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] internal static extern int pslr_get_buffer(SafeCameraHandle handle, int bufferNumber, NativeBufferType type, int resolution, out IntPtr data, out uint length);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] internal static extern void pktriggercord_free(IntPtr memory);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] internal static extern int pslr_set_progress_callback(SafeCameraHandle handle, ProgressCallback? callback, UIntPtr userData);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] internal static extern int pslr_set_exposure_mode(SafeCameraHandle handle, int mode);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] internal static extern int pslr_set_iso(SafeCameraHandle handle, uint value, uint autoMin, uint autoMax);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] internal static extern int pslr_set_aperture(SafeCameraHandle handle, NativeRational value);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] internal static extern int pslr_set_shutter(SafeCameraHandle handle, NativeRational value);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] internal static extern int pslr_set_expose_compensation(SafeCameraHandle handle, NativeRational value);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] internal static extern int pslr_set_jpeg_stars(SafeCameraHandle handle, int stars);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] internal static extern int pslr_set_jpeg_resolution(SafeCameraHandle handle, int megapixels);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] internal static extern int pslr_set_jpeg_image_tone(SafeCameraHandle handle, int tone);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] internal static extern int pslr_set_jpeg_saturation(SafeCameraHandle handle, int value);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] internal static extern int pslr_set_jpeg_sharpness(SafeCameraHandle handle, int value);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] internal static extern int pslr_set_jpeg_contrast(SafeCameraHandle handle, int value);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] internal static extern int pslr_set_jpeg_hue(SafeCameraHandle handle, int value);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] internal static extern int pslr_set_user_file_format(SafeCameraHandle handle, int format);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] internal static extern int pslr_delete_buffer(SafeCameraHandle handle, int bufferNumber);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] internal static extern int pslr_green_button(SafeCameraHandle handle);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] internal static extern int pslr_ae_lock(SafeCameraHandle handle, [MarshalAs(UnmanagedType.I1)] bool locked);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] internal static extern int pslr_get_model_max_jpeg_stars(SafeCameraHandle handle);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] internal static extern int pslr_get_model_jpeg_property_levels(SafeCameraHandle handle);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] internal static extern int pslr_get_model_max_supported_image_tone(SafeCameraHandle handle);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] [return: MarshalAs(UnmanagedType.I1)] internal static extern bool pslr_get_model_has_jpeg_hue(SafeCameraHandle handle);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] internal static extern IntPtr pslr_get_model_jpeg_resolutions(SafeCameraHandle handle);
    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)] internal static extern int pslr_get_jpeg_resolution(SafeCameraHandle handle, int resolutionCode);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    internal delegate void ProgressCallback(uint current, uint total);
}

internal sealed class SafeCameraHandle : SafeHandle
{
    private SafeCameraHandle() : base(IntPtr.Zero, true) { }
    public override bool IsInvalid => handle == IntPtr.Zero;
    protected override bool ReleaseHandle() => NativeMethods.pslr_shutdown(handle) == 0;
}

[StructLayout(LayoutKind.Sequential)]
internal struct NativeRational { public int Numerator; public int Denominator; }

// ABI is documented and probed as 256 bytes on x64.
[StructLayout(LayoutKind.Sequential)]
internal struct NativeStatus
{
    public ushort BufferMask;
    public uint CurrentIso;
    public NativeRational CurrentShutterSpeed, CurrentAperture, LensMaxAperture, LensMinAperture;
    public NativeRational SetShutterSpeed, SetAperture, MaxShutterSpeed;
    public uint AutoBracketMode;
    public NativeRational AutoBracketEv;
    public uint AutoBracketPictureCount, AutoBracketPictureCounter, FixedIso;
    public uint JpegResolution, JpegSaturation, JpegQuality, JpegContrast, JpegSharpness, JpegImageTone, JpegHue;
    public NativeRational Zoom;
    public int Focus;
    public uint ImageFormat, RawFormat, LightMeterFlags;
    public NativeRational ExposureCompensation;
    public uint CustomEvSteps, CustomSensitivitySteps, ExposureMode, SceneMode, UserModeFlag;
    public uint AeMeteringMode, AfMode, AfPointSelect, SelectedAfPoint, FocusedAfPoint;
    public uint AutoIsoMin, AutoIsoMax, DriveMode, ShakeReduction, WhiteBalanceMode, WhiteBalanceAdjustMg, WhiteBalanceAdjustBa;
    public uint FlashMode;
    public int FlashExposureCompensation, ManualModeEv;
    public uint ColorSpace, LensId1, LensId2, Battery1, Battery2, Battery3, Battery4;
}

[StructLayout(LayoutKind.Sequential)]
internal struct NativeBoolSetting { public int Status; [MarshalAs(UnmanagedType.I1)] public bool Value; }
[StructLayout(LayoutKind.Sequential)]
internal struct NativeUInt16Setting { public int Status; public ushort Value; }
[StructLayout(LayoutKind.Sequential)]
internal struct NativeSettings
{
    public NativeBoolSetting OnePushBracketing, BulbModePressPress, BulbTimer;
    public NativeUInt16Setting BulbTimerSeconds;
    public NativeBoolSetting UsingApertureRing, ShakeReduction, Astrotracer;
    public NativeUInt16Setting AstrotracerTimerSeconds;
    public NativeBoolSetting HorizonCorrection, RemoteBulbModePressPress;
}

internal enum NativeBufferType { Pef, Dng, JpegMax, JpegMaxM1, JpegMaxM2, JpegMaxM3, Preview = 8, Thumbnail = 9 }
