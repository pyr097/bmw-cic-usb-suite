# BMW CIC USB Suite

**Make the USB stick for the BMW CIC plugins in a few clicks**: [CFW](https://github.com/pyr097/cic-plugin-framework),
[Live Monitor](https://github.com/pyr097/cic-live-monitor) and [xDrive](https://github.com/pyr097/cic-xdrive),
[Android Auto](https://github.com/pyr097/bmw-cic-androidauto), or [Apple CarPlay](https://github.com/pyr097/bmw-cic-mmi). No ZIP files to extract and nothing to install on the PC.

### [Download BMW-CIC-USB-Suite.exe](https://github.com/pyr097/bmw-cic-usb-suite/releases/latest/download/BMW-CIC-USB-Suite.exe)

One file for Windows 10 and 11. Download it and open it.

![Make a stick](docs/images/install.png)

## Highlights

- **Always the latest versions**, straight from the releases on GitHub. Turn on **Keep the downloads** in About to make a stick without internet too.
- **Choose what you want**: CFW alone, or with Live Monitor (the plugins Performance, Diagnostics and Service), xDrive or both, Android Auto, or CarPlay.
- **Uninstall stick** for CFW, with or without deleting the apps, their settings, data and logs, and **two for Android Auto**: one saves
  the logs, the other deletes them. **One for CarPlay**, which saves the logs.
- **Checked twice**: every download against the checksum of GitHub, and every file on the stick against the original.
- **Always a clean FAT32 stick**: the app erases and formats it every time, after you agree to it. **Everything on the stick is lost.**
- **Design your own screens** for Live Monitor in the **Screens** tab: the web editor, inside the app.
- **Updates itself** with one press.
- **A window that you can resize**: drag its edges, maximize it or snap it to a side of the screen.
- A stick holds CFW, Android Auto **or** CarPlay, never two of them, because the car runs one installer per stick.
- English, Spanish, German, French, Italian, Dutch, Portuguese, Polish and Russian.

## How to use it

1. Open **BMW-CIC-USB-Suite.exe**. The first start asks for the language.
2. Choose **CFW + Plugins**, **Android Auto** or **CarPlay**. With CFW, turn **Live Monitor** and **xDrive** on or off.
3. Insert a USB stick, up to 8 GB recommended, and choose it. **Copy what you want to keep to the PC first**, because the whole stick is erased.
4. Tick the red box to agree to that, and press **Erase and make stick** at the bottom right. Windows asks for permission to format. Wait until
   the app says that the stick is ready.
5. Follow the steps for the car on the last page.

| Making the stick | Ready for the car |
| --- | --- |
| ![Progress while copying](docs/images/working.png) | ![Steps in the car](docs/images/ready.png) |
| **Uninstall stick** | **About** |
| ![Make an uninstall stick](docs/images/uninstall.png) | ![Updates, language and credits](docs/images/about.png) |
| **Android Auto** | **Its two uninstallers** |
| ![Make an Android Auto stick](docs/images/android-auto.png) | ![Choose an Android Auto uninstaller](docs/images/android-auto-uninstall.png) |
| **CarPlay** | **Its steps in the car** |
| ![Make a CarPlay stick](docs/images/carplay.png) | ![Steps in the car for CarPlay](docs/images/carplay-ready.png) |
| **Nine languages** | **In Russian** |
| ![Choice of the language](docs/images/languages.png) | ![Make a stick, in Russian](docs/images/russian.png) |

The smallest size of the window, 900 x 620. On a smaller screen the page scrolls:

![Make a stick in the smallest window](docs/images/small.png)

*The pictures are drawn by the app itself, with a sample stick.*

**Windows says it protected your PC?** The exe is not signed, because a certificate costs money. Press **More info > Run anyway**. The
exe of every release is built by GitHub from the source in this repository.

## Design your screens

![The screen editor](docs/images/screens.png)

The **Screens** tab has the [web editor](https://pyr097.github.io/cic-live-monitor/editor.html) of Live Monitor.

1. Choose your engine and a design, and change what you like. The app remembers your work.
2. Press **Save to the stick**. It only adds one file and erases nothing, but the stick has to be FAT32. **Save as a file** keeps a copy on the PC.
   Or make a new stick: with Live Monitor on, **Install** has a **My screens** switch that puts them on it.
3. In the car, open **Performance > Settings > Import screens from USB**.

The editor is downloaded the first time and updates itself. After that it also works without internet. It needs **WebView2** from Microsoft, which
Windows 11 and most PCs with Windows 10 have. If it is missing, the tab says where to get it; the rest of the app works without it.

Not every engine gives every value: the editor marks what yours does not have. Alerts are for Performance too, and are saved with the screens.

## In the car

1. Turn on the ignition and wait until iDrive has fully started (2-3 minutes at most).
2. Insert the stick. A progress screen appears. Use the USB port of the glovebox.
3. Leave it in until the screen restarts by itself. If everything was up to date, it does not restart.
4. **CFW:** open **Settings > CIC Plugins** to see your apps. Before CFW 0.12.7 Release 6 it is called **Settings > CFW**.
   **Android Auto:** take the stick out, connect the phone with a cable, open **Multimedia > Android Auto** and choose **Connect**.
   **CarPlay:** take the stick out, connect the iPhone with a data cable, open **Multimedia > Apple CarPlay** and choose **Connect**.

The car needs a **CIC HIGH** with `REMOTE_HMI` coded to active. Without it the CIC shows no plugin menus. The stick cannot change coding.

## Which cars can do what

The apps do not offer the same on every car. They hide what a car does not have, or say so on the screen.

| | Works on |
| --- | --- |
| [**CFW**](https://github.com/pyr097/cic-plugin-framework) | CIC HIGH with `REMOTE_HMI` active: see [the requirements](https://github.com/pyr097/cic-plugin-framework/blob/main/docs/user/install.md#requirements) |
| [**Live Monitor**](https://github.com/pyr097/cic-live-monitor) | 85 engine control units, not all with the same values: see [what works on which engine](https://github.com/pyr097/cic-live-monitor#what-works-on-which-engine) |
| [**xDrive**](https://github.com/pyr097/cic-xdrive) | only cars with xDrive, and switching only with some controllers. On X1 E84 and X5 E70 40d only as a workshop function, never on public roads: see [which cars can do what](https://github.com/pyr097/cic-xdrive#which-cars-can-do-what) |
| [**Android Auto**](https://github.com/pyr097/bmw-cic-androidauto) | CIC HIGH with `REMOTE_HMI` active and a supported CIC software: see [compatibility](https://github.com/pyr097/bmw-cic-androidauto#compatibility). NBT, NBT EVO, CIC MID and CCC are not supported. **Wireless is experimental** and needs a [TP-Link Archer T2UB Nano or T600UB Nano](https://github.com/pyr097/bmw-cic-androidauto/blob/main/docs/guide/wireless.md) |
| [**CarPlay**](https://github.com/pyr097/bmw-cic-mmi) | CIC HIGH with `REMOTE_HMI` active and a supported CIC software: see [supported builds](https://github.com/pyr097/bmw-cic-mmi/blob/main/cpl/README.md#supported-hmimain-builds). Calls and Siri need [more coding](https://github.com/pyr097/bmw-cic-mmi#required-cic-coding). NBT, NBT EVO, CIC MID and CCC are not supported. Wireless needs a TP-Link Archer T2UB Nano or T600UB Nano |

**Android Auto and CarPlay** can be in the same car: make a stick for each and install one after the other. Only one of them runs at a time. See
[how to switch between them](https://github.com/pyr097/bmw-cic-mmi#android-auto-and-carplay-together).

## The stick

- **Sticks up to 8 GB are recommended.**
- **It is always erased and formatted as FAT32**, because the CIC reads nothing else. Photos, documents, the logs and backups from the car
  (`CFWLOGS`, `CFWBACKUP`, `AALOGS`, `CPLOGS`, `CPLRECOVERY`) and [settings files](https://github.com/pyr097/bmw-cic-androidauto/blob/main/docs/guide/settings.md) of
  Android Auto are lost too, so copy them to the PC first.
- The stick gets one FAT32 partition with an MBR table. On a stick larger than 32 GB, only the first 32 GB are used.
- Only removable drives are listed, never the disks of the PC. Before it erases, the app checks that it is still the same stick.
- Turning an app off does not remove it **from the car**. Do that in **Settings > CIC Plugins**.
- If something goes wrong halfway, the stick does nothing in the car, because the file that starts the installer is written last.
- **xDrive 0.9.1 or 0.9.2 in the car?** The current version has a lower number, and the installer never goes back by itself. Install it from
  **Settings > CIC Plugins** with the stick inserted.

## Uninstall

Choose first what to remove.

**CFW + Plugins:** the stick removes any version of CFW. **Also delete apps, settings, data and logs** is on at first. When it is
off, they stay in the car and come back if you install CFW again. The logs are always copied to the stick first.

**Android Auto** has two uninstallers. Both remove the plugin, its settings and its certificate, and show no progress screen:

| | Logs |
| --- | --- |
| **Uninstaller** | copied to the stick, in `AALOGS` |
| **Full uninstaller** | **deleted** |

**CarPlay** has one uninstaller. It copies the logs to the stick, in `CPLRECOVERY`, and removes CarPlay with its settings and paired phones. A
progress screen appears in the car.

**Android Auto and CarPlay in the same car?** Removing one leaves the other in the car. Installing the other one again afterwards is
**recommended, but not required**.

Keep an uninstall stick apart from the install stick.

## Updates

**About > Check for updates** looks at the [releases](https://github.com/pyr097/bmw-cic-usb-suite/releases). If there is a newer version, the app
downloads it, checks it and asks only for a restart. A new version of CFW, of a plugin, of Android Auto or of CarPlay needs no new version of this app.

## How well it is tested

GitHub builds and tests every change on Windows: the current releases are written to a virtual FAT32 disk and compared, virtual disks are
erased and formatted, also from exFAT, NTFS, GPT and two partitions, every page is drawn in every language and three
sizes, and the real window is resized and maximized. In the real editor a design is chosen and saved to a virtual disk. **The app is also tested with real sticks and in a car**, a BMW E92 330d from 2010 with CIC HIGH.

## What it keeps on the PC

The language, your screens and, once you open **Screens**, the editor (about 1 MB) and what it remembers, in
`%LOCALAPPDATA%\BMW CIC USB Suite`. The downloads (about 9 MB)
and the temporary files of WebView2 are deleted when the app closes. With **About > Keep the downloads** on, the latest ZIPs stay, for use without internet. To remove everything, delete that folder and the exe. The app
only connects to GitHub. WebView2 is part of Windows, and may contact Microsoft by itself.

## Building

GitHub does it: see [build.yml](.github/workflows/build.yml). To make a release, raise `<Version>` in
[the project file](src/BMW-CIC-USB-Suite.csproj) and add a section for it to [CHANGELOG.md](CHANGELOG.md) in `main`. The release with the exe
appears by itself after a few minutes.

On your own PC, with the [.NET SDK](https://dotnet.microsoft.com/download) 8 or later:

```powershell
dotnet build src/BMW-CIC-USB-Suite.csproj -c Release -o out
dotnet run --project tests/Tests.csproj -- pictures
```

| Source | Responsibility |
| --- | --- |
| [src/MainWindow.cs](src/MainWindow.cs) | The pages and what the buttons do |
| [src/Look.cs](src/Look.cs) | Colours, spaces, panels, buttons and the gauge |
| [src/Lang.cs](src/Lang.cs) | All texts in the nine languages |
| [src/GitHub.cs](src/GitHub.cs) | Releases, downloads and checksums |
| [src/Stick.cs](src/Stick.cs) | What goes on the stick, writing and comparing |
| [src/Drives.cs](src/Drives.cs) | Finding and reading sticks |
| [src/Format.cs](src/Format.cs) | Erasing and formatting |
| [src/Editor.cs](src/Editor.cs) | The Screens tab: WebView2, the files of the editor and your screens |
| [src/Program.cs](src/Program.cs) | Start and self-update |
| [tests/Tests.cs](tests/Tests.cs) | Tests |

## License

The app is available under the [PolyForm Noncommercial License 1.0.0](LICENSE.md): use, change and share it for free, but not commercially.
CFW, its plugins and Android Auto have the same license from [josemalm32](https://github.com/josemalm32), who also gives separate licenses for
commercial use of them. The wireless part of Android Auto, `aawifi`, is a separate GPL-3.0 program; its source goes on the stick too.
CarPlay is mostly GPL-3.0, with parts under the PolyForm license: see [its licences](https://github.com/pyr097/bmw-cic-mmi#licences). See [NOTICE.md](NOTICE.md).

This project is not made or approved by BMW, Apple or Google. BMW is a trademark of BMW AG, CarPlay of Apple Inc. and Android Auto of Google LLC. You use the plugins at your own risk.

## Credits

- Original projects: [CFW](https://github.com/josemalm32/cic-plugin-framework),
  [Live Monitor](https://github.com/josemalm32/cic-live-monitor), [xDrive](https://github.com/josemalm32/cic-xdrive),
  [BMW Diagnostics](https://github.com/josemalm32/cic-bmw-diagnostics) and
  [Android Auto](https://github.com/josemalm32/bmw-cic-androidauto) by [josemalm32](https://github.com/josemalm32).
- The versions on the stick and this app: [pyr097](https://github.com/pyr097), with [Claude](https://claude.ai) by Anthropic.
- The Android Auto version includes work of [dertechnikfrea](https://github.com/dertechnikfrea), [fcischele](https://github.com/fcischele),
  [mjoliver](https://github.com/mjoliver), [wdijahah](https://github.com/wdijahah) and many more: see
  [its credits](https://github.com/pyr097/bmw-cic-androidauto/blob/main/CREDITS.md).
- CarPlay is by [wdijahah](https://github.com/wdijahah/bmw-cic-mmi) and contributors, with fixes and features by
  [frvnzz](https://github.com/frvnzz) and others: see [its credits](https://github.com/pyr097/bmw-cic-mmi#credits).
- [AdamOnDrive](https://github.com/AdamOnDrive) and [Pandza](https://github.com/Pandza) reviewed the original CFW.
- Font: [Montserrat](https://github.com/JulietaUla/Montserrat). Graphics in the car: [LVGL](https://lvgl.io). The editor is shown with [WebView2](https://developer.microsoft.com/microsoft-edge/webview2/) by
  Microsoft.
