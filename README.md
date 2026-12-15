# PKTriggercord WinUI

PKTriggercord WinUI is a Windows desktop GUI for controlling Pentax cameras, built around the upstream [pkTriggerCord](https://pktriggercord.melda.info/) project.

The WinUI GUI is in place, and camera operation has been tested successfully with a Pentax K-5 on Windows 11. The original pkTriggerCord source tree is included in `pktriggercord-master/`.

![image 20261215 123205](image_20261215_123205.png)

## Build

Open `PKTriggercord-WinUI.slnx` in Visual Studio, or build from a Developer PowerShell:

```powershell
dotnet build .\PKTriggercord-WinUI.slnx -c Debug -p:Platform=x64
```

See `pktriggercord-master/README.md` and `pktriggercord-master/Makefile` for information about the upstream project and its original build targets.

## Source

`pktriggercord-master/` is the upstream pkTriggerCord source distribution. Preserve its included copyright notices and license terms when modifying or redistributing that code.

## Windows installer

Build a self-contained x64 Windows Installer package (MSI) with:

```powershell
.\Package-Msi.ps1
```

The MSI installs the application, adds an all-users Start Menu shortcut for Windows Search, and installs the upstream `pktriggercord-master/COPYING` license. See [packaging/README.md](packaging/README.md) for versioning details.
