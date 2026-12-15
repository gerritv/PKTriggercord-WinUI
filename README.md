# PKTriggercord WinUI

Visual Studio solution for the WinUI application shell, alongside the upstream pkTriggerCord source tree in `pktriggercord-master/`.

## Build

Open `PKTriggercord-WinUI.slnx` in Visual Studio, or build from a Developer PowerShell:

```powershell
dotnet build .\PKTriggercord-WinUI.slnx -c Debug -p:Platform=x64
```

The WinUI project currently builds as a starter shell. The upstream C application remains under `pktriggercord-master/`; its GTK based desktop UI and C backend are not yet integrated into the WinUI app. See that directory's `README.md` and `Makefile` for its original build targets and dependencies.

## Source

`pktriggercord-master/` is the upstream pkTriggerCord source distribution. Preserve its included copyright notices and license terms when modifying or redistributing that code.

## Windows installer

Build a self-contained x64 Windows Installer package (MSI) with:

```powershell
.\Package-Msi.ps1
```

The MSI installs the application, adds an all-users Start Menu shortcut for Windows Search, and installs the upstream `pktriggercord-master/COPYING` license. See [packaging/README.md](packaging/README.md) for versioning details.
