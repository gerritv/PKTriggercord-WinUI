# MSI packaging

Build a self-contained x64 MSI for Pentax K Tether from the repository root in PowerShell:

```powershell
.\Package-Msi.ps1
```

The script publishes the app for `win-x64`, then builds a per-machine MSI with an all-users Start Menu shortcut. The installer places the upstream `pktriggercord-master/COPYING` license in the application install folder as `COPYING`.

To set the MSI version, pass a four-part Windows Installer version:

```powershell
.\Package-Msi.ps1 -Version 1.2.0.0
```

The MSI is written to `artifacts/installer/Pentax-K-Tether-x64.msi`. The WiX Toolset SDK is restored through NuGet on the first build.
