# Pentax K Tether Windows 11 / WinUI Roadmap

## Goal

Replace the GTK2 desktop interface with a modern Windows 11 app while retaining the proven Pentax camera control code where practical. The app should preserve the existing Pentax K Tether workflow and make useful features currently available only through the command line accessible in the GUI.

## Starting point

- Pentax K Tether currently works on the user's Windows 11 desktop with a Pentax K-5. Treat this as a confirmed hardware and operating-system baseline.
- Upstream PkTriggerCord separates much of its camera protocol logic from its GTK desktop UI. Its C API covers connection, status, camera settings, shutter/focus actions, and camera-buffer downloads.
- The upstream Windows transport uses Windows SCSI pass-through calls, and the Pentax protocol documentation describes operation in USB Mass Storage mode rather than PTP.
- The upstream project is licensed under LGPL-3.0. Keep license notices and comply with the license when modifying or redistributing its code.

References:

- [PkTriggerCord repository](https://github.com/asalamon74/pktriggercord)
- [Pentax SCSI protocol notes](https://github.com/asalamon74/pktriggercord/blob/master/pentax_scsi_protocol.md)
- [Windows SCSI transport](https://github.com/asalamon74/pktriggercord/blob/master/pslr_scsi_win.c)
- [C API](https://github.com/asalamon74/pktriggercord/blob/master/pslr.h)
- [GTK UI definition](https://github.com/asalamon74/pktriggercord/blob/master/pktriggercord.ui)
- [Camera support list](https://github.com/asalamon74/pktriggercord#cameras)
- [LGPL-3.0 license](https://github.com/asalamon74/pktriggercord/blob/master/COPYING)

## Recommended approach

Build a **C# WinUI 3 desktop app** and keep the existing C camera library behind a small, well-defined native interop layer. This avoids rewriting the camera-specific protocol and model logic up front, while making it possible to modernize or replace the transport later if needed.

The current Windows 11 + K-5 combination is the first acceptance baseline. The initial proof of concept should confirm that the existing camera behavior can be called reliably from the new app through the C#/C boundary.

| Option | Description | Assessment |
| --- | --- | --- |
| C# WinUI with existing C library | Build the camera code as a native DLL and call it from C# using P/Invoke. Replace GTK with WinUI. | Recommended starting point; retains the mature camera logic and Windows path. |
| C# WinUI with a focused C transport layer | Keep SCSI and protocol operations in C, exposing a small stable API to the app. | Useful if the native boundary or Windows transport needs cleanup. |
| Full C# rewrite | Reimplement transport, protocol commands, camera models, settings, and downloads. | Possible, but duplicates the most camera-specific code and increases the initial scope. |

## Phases

### 1. Establish the project layout

- Create a Visual Studio **C# Blank App, Packaged (WinUI 3 in Desktop)** project.
- Keep the WinUI app and the copied upstream source in separate folders.
- Record the upstream version or commit and preserve its license and notices.
- Choose x64 as the initial target to match the Windows 11 desktop baseline.

### 2. Build the native camera library

Status: **Complete for the x64 native build baseline.** Debug and Release DLLs build with Visual Studio 18 v145; the ABI probe runs in Release, and binary inspection confirms 85 named exports, x64 architecture, and a single KERNEL32.dll dependency. The measured ABI is pointer=8, pslr_status=256, pslr_settings=80, pslr_rational_t=8, and 4-byte enums. GTK is excluded. The probe also validates the Windows JSON compatibility parser against the included Pentax settings file.

- Separate the camera library build from the GTK application build.
- Produce a 64-bit Windows native DLL from the protocol, model, utility, and Windows transport sources.
- Verify exported symbols, calling conventions, structure layouts, and native dependencies.
- Keep upstream changes small and traceable.

### 3. Create the C# interop layer

Status: **Complete for the initial API surface.** The x64 WinUI project builds cleanly. The C# wrapper uses a safe native handle, copies/frees downloaded buffers in the DLL, models status/settings and native enum values, serializes calls per camera, and exposes asynchronous operations and progress callbacks. A hardware smoke check connected to the K-5, read status, and disconnected cleanly when run with raw-volume access. The bundled JSON settings table has no entry for the detected K-5 ID, so these settings currently report `Unknown`. Windows denied raw-volume access to the unelevated probe; the app's packaged launch/access model needs resolution during phase 4.

- Wrap native handles with deterministic disposal and safe lifetime management.
- Define C# representations for status, settings, enums, errors, callbacks, and downloaded buffers.
- Ensure long-running USB operations do not block the WinUI UI thread.
- Surface connection and camera errors in a form useful to the app and logs.

### 4. Deliver a K-5 proof of concept

Status: **Complete: live K-5 proof of concept demonstrated on Windows 11 without UAC elevation.** `CameraDevice.Create()` routes through `pslr_init(NULL, NULL)`, which scans drive letters using `get_drives()` and `get_drive_info()` in `pslr_scsi_win.c`, matching upstream PKTriggerCord. On 2026-12-14 the unpackaged x64 WinUI app discovered and connected to the K-5, read and refreshed status, completed focus and shutter actions, downloaded buffer 0 as a 2,280,881-byte JPEG to `Pictures\Pentax K Tether\K5-buffer0-20261214-120539.jpg`, disconnected cleanly, then rediscovered and reconnected. The first buffer read was attempted during a 13-second exposure and correctly failed while the buffer mask was empty; after refreshing status showed the exposure complete (`1/500 s`, buffer mask `0x0001`), the retry succeeded. The app did not launch with only the framework-dependent unpackaged output, so `<WindowsAppSDKSelfContained>true</WindowsAppSDKSelfContained>` was added; the self-contained app then launched from the normal desktop session with no elevation. The x64 Debug build succeeds with zero warnings and errors.

Using the user's Windows 11 desktop and Pentax K-5, demonstrate:

- Camera discovery and connection.
- Reading and refreshing camera status.
- Triggering focus and shutter actions.
- Downloading an image from the camera buffer and saving it locally.
- Disconnecting and reconnecting cleanly.

This validates the interop and packaging path against the already working Pentax K Tether setup.

### 5. Replace the GTK interface

- Recreate the existing GUI's useful controls and status displays in WinUI.
- Organize controls around common shooting tasks and camera state.
- Add image preview and download feedback.
- Keep camera communication asynchronous and report progress in the UI.

### 6. Expand GUI features from the CLI

- Inventory CLI commands and compare them with current GUI capabilities.
- Identify useful CLI-only operations and their parameter validation.
- Add those features through the shared camera API, extending the native wrapper only where needed.
- Track feature parity and document camera-model limitations for each operation.

### 7. Broaden hardware coverage and package

- Preserve the upstream camera support distinctions: supported, limited, untested, and known not working.
- Test additional camera models as hardware becomes available, while keeping the K-5 as the known-good baseline.
- Verify reconnect behavior, failures, image transfers, and repeated shooting sessions.
- Package the WinUI app and native DLL together; document USB Mass Storage mode and any Windows access requirements encountered.
- Consider ARM64 only after the x64 release path is stable.

## Main risks and decisions

- **Interop correctness:** Native callbacks, buffers, enum values, and handle ownership must be mapped correctly across the C/C# boundary.
- **Windows transport scope:** Existing Pentax K Tether operation on Windows 11 with the K-5 substantially reduces uncertainty for that setup. Other PCs, USB controllers, and camera models still need validation.
- **Feature surface:** The GTK UI is substantial, and CLI-only features may require API work in addition to new WinUI controls.
- **License compliance:** Review LGPL-3.0 requirements for modified library code and distributed binaries.

## First milestone

Build a minimal packaged WinUI app that connects to the K-5 through the existing native code, displays camera status, triggers a shot, downloads the resulting image, and reconnects after disconnect. Once that works, use the CLI-to-GUI inventory to prioritize the full interface.
