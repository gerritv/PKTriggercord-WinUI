# Changes

## 2026-12-15 — Capture preview workflow and main screen (Issue #7)

- Reworked the main screen around a large capture image, with the thumbnail, RGB histogram, and compact camera state in a right-side panel.
- Moved capture controls above the image and adjusted panel heights and spacing to make the main workspace fit better in full screen.
- Connected the main save-type selector to Camera Settings for PEF, DNG, and JPEG.
- Made Get preview from camera follow the no-shutter workflow: clear the previous camera buffer, wait for a new image from the physical shutter, display its preview without saving, and delete the downloaded buffer.
- Updated Take picture to wait for the new capture and display its preview. Display-only preview downloads no longer write a file.

## 2026-12-14 — WinUI camera interface

- Reorganized the page into shooting, camera state, capture preview, and download tasks.
- Added a preview image surface, JPEG/RAW/preview download selection, save feedback, and native byte progress reporting.
- Added live camera status fields and read-only availability indicators for camera options exposed by the current native bridge.
- Kept camera operations asynchronous and surfaced current operation progress and failures in the page.
- Added status info and raw status hexdump dialogs, plus an RGB histogram generated from the downloaded preview.
- Sized the hexdump view for multi-row output and allocate the full native status buffer before reading it.
- Added asynchronous camera disconnect during window close so the USB session is released on normal exit.
- Replaced the abbreviated status dialog with a managed full report built from every field in the native status and settings structs; this avoids a native struct-by-value call that returned only the first line.
- Added a camera settings dialog for exposure, JPEG controls, file format, save naming/folder, auto-save, auto-delete, save-as, and buffer deletion.
- Made camera setting changes live and corrected the aperture slider's lens f-number bounds.
- Compactly arranged exposure and JPEG controls in two columns and placed Save Settings beneath them so the full dialog fits a smaller viewport.
- Resized and compacted the camera settings dialog, keeping Exposure and JPEG controls in equal columns and fitting Save Settings, including the destination folder, above the footer.
- Capped the save-name field and widened the counter column so the name, counter, and spin buttons remain visible together.

## 2026-12-14 — K-5 proof of concept (Issue #3)

- Added a WinUI camera workflow for discovery, connection, status refresh, focus, shutter, buffer download, disconnect, and reconnect.
- Deployed the native camera DLL and settings JSON alongside the app, and enabled self-contained Windows App SDK deployment for normal desktop launch.
- Demonstrated the workflow with a Pentax K-5 on Windows 11 without UAC elevation. Downloaded buffer 0 as a 2,280,881-byte JPEG after the 13-second exposure completed.
- Verified a clean disconnect and subsequent rediscovery and reconnect. The x64 Debug build completed with zero warnings and errors.
