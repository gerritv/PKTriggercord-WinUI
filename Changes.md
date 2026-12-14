# Changes

## 2026-12-14 — K-5 proof of concept (Issue #3)

- Added a WinUI camera workflow for discovery, connection, status refresh, focus, shutter, buffer download, disconnect, and reconnect.
- Deployed the native camera DLL and settings JSON alongside the app, and enabled self-contained Windows App SDK deployment for normal desktop launch.
- Demonstrated the workflow with a Pentax K-5 on Windows 11 without UAC elevation. Downloaded buffer 0 as a 2,280,881-byte JPEG after the 13-second exposure completed.
- Verified a clean disconnect and subsequent rediscovery and reconnect. The x64 Debug build completed with zero warnings and errors.
