namespace PKTriggercord_WinUI.Interop;

public enum CameraBufferType { Pef, Dng, JpegMax, JpegMaxM1, JpegMaxM2, JpegMaxM3, Preview = 8, Thumbnail = 9 }
public enum CameraSettingStatus { Unknown, Read, Hardwired, NotAvailable }
public enum CameraExposureMode { Program = 0, Green = 1, Tv = 4, Av = 5, Manual = 8, Bulb = 9, AvOffAuto = 10, ManualOffAuto = 11, BulbOffAuto = 12, Tav = 13, Sv = 15, X = 16 }
public enum CameraDriveMode { Single, ContinuousHigh, SelfTimer12Seconds, SelfTimer2Seconds, Remote, Remote3Seconds, ContinuousLow }
public enum CameraFocusMode { Manual, AutoSingle, AutoContinuous, AutoSelect }
public enum CameraColorSpace { Srgb, AdobeRgb }
public enum CameraAfPointSelection { Auto5, Select, Spot, Auto11, Expanded }
public enum CameraImageFormat { Jpeg, Raw, RawPlus }
public enum CameraRawFormat { Pef, Dng }

public sealed record CameraRational(int Numerator, int Denominator)
{
    public double Value => Denominator == 0 ? double.NaN : (double)Numerator / Denominator;
}

public sealed record CameraStatus(
    ushort BufferMask, uint Iso, CameraRational ShutterSpeed, CameraRational Aperture,
    CameraRational ExposureCompensation, CameraExposureMode ExposureMode, CameraDriveMode DriveMode,
    CameraFocusMode FocusMode, uint WhiteBalanceMode, uint Battery1, uint Battery2, uint Battery3, uint Battery4);

public sealed record CameraSetting<T>(CameraSettingStatus Status, T Value);
public sealed record CameraSettings(
    CameraSetting<bool> OnePushBracketing, CameraSetting<bool> BulbModePressPress,
    CameraSetting<bool> BulbTimer, CameraSetting<ushort> BulbTimerSeconds,
    CameraSetting<bool> UsingApertureRing, CameraSetting<bool> ShakeReduction,
    CameraSetting<bool> Astrotracer, CameraSetting<ushort> AstrotracerTimerSeconds,
    CameraSetting<bool> HorizonCorrection, CameraSetting<bool> RemoteBulbModePressPress);

public sealed record CameraSettingsState(
    CameraStatus Status, CameraRational SetShutterSpeed, CameraRational SetAperture,
    CameraRational LensMinAperture, CameraRational LensMaxAperture,
    int JpegQuality, int JpegResolution, int JpegTone,
    int JpegSaturation, int JpegSharpness, int JpegContrast, int JpegHue,
    int[] JpegResolutions, int MaxJpegStars, int JpegPropertyShift, int MaxImageTone,
    bool HasJpegHue, bool HasUserMode, bool AeLocked, int UserFileFormat);

public sealed record CameraDownload(int BufferNumber, CameraBufferType Type, byte[] Data)
{
    public int Length => Data.Length;
}

public sealed class CameraException : Exception
{
    public string Operation { get; }
    public int NativeErrorCode { get; }
    public CameraException(string operation, int nativeErrorCode)
        : base($"Camera operation '{operation}' failed with native status {nativeErrorCode}.")
    { Operation = operation; NativeErrorCode = nativeErrorCode; }
}

public sealed class CameraInitializationException : Exception
{
    public string? Model { get; }
    public string? Device { get; }
    public CameraInitializationException(string? model, string? device)
        : base($"Could not open a Pentax camera (model: {model ?? "auto"}, device: {device ?? "auto"}). Check that the camera is on and in USB Mass Storage mode, then confirm Windows assigned it a drive letter accessible to this process.")
    { Model = model; Device = device; }
}

public sealed record CameraProgress(uint Current, uint Total);
