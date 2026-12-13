# Native camera library

This project builds the PkTriggerCord camera/protocol sources as a 64-bit Windows DLL for the WinUI application. GTK sources and GTK dependencies are intentionally excluded; the desktop UI is the C# WinUI project.

## Build

Open PKTriggercord-WinUI.slnx in Visual Studio and select **x64**. Build PKTriggerCord.Native or the full solution.

The Visual Studio installation needs the **Desktop development with C++** workload, including the MSVC x64 toolchain and a Windows 10/11 SDK. The native project uses the Visual Studio 18 v145 toolset.

The DLL and its PDB are written to:

artifacts/native/x64/<Configuration>/

pentax_settings.json is copied beside the DLL for native settings support. The app will need to deploy that data file beside the native DLL or arrange an appropriate settings path when the interop layer is added.

## ABI

- The initial native target is x64 only.
- Sources compile as C, using the C calling convention (__cdecl). C# imports should specify CallingConvention.Cdecl.
- Implemented camera API functions are listed in PKTriggerCord.Native.def; GTK and command-line entry points are not exported. The upstream pslr_model declaration has no implementation in the copied source and is intentionally not exported.
- pslr_handle_t remains an opaque pointer-sized native handle. Use the exported pktriggercord_free helper for any heap buffer returned by an upstream API, so the allocation is released by the DLL's own CRT.
- On 64-bit Windows the SCSI device handle is a Windows HANDLE. The upstream Windows transport previously narrowed it to int, which truncates a 64-bit handle. The small upstream change keeps the native handle width end to end.
- The ABI probe has compile-time layout assertions and prints pointer=8, pslr_status=256 (current_iso offset 4; current_shutter_speed offset 8), pslr_settings=80, pslr_rational_t=8, and enum widths of 4 bytes. Run it from its output folder so it can read the copied Pentax settings file. The C# layer can use these measurements when defining interop structs.

The Windows timing, POSIX file-call, and JSON parser compatibility implementations live under compat/; they are selected only for this MSVC build. The GNU-only js0n implementation is replaced by a small Windows C implementation for this build, leaving its upstream source unchanged.
