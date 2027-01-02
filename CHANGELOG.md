# Changelog

The section of a version becomes the text of its release on GitHub.

## 1.5.5

- **The pages stand in the middle of the window** instead of at its top, in every window size.
- The steps for the car say **Settings > CIC Plugins**, the new name of CFW in the BMW menu from CFW 0.12.7 Release 6 on. Earlier versions of CFW are
  still under **Settings > CFW**.

## 1.5.4

- **Live Monitor is three plugins now**: Performance (the one called Live Monitor until now), Diagnostics and Service, all in one ZIP from 0.9.7 Release 11 on.
  With Live Monitor chosen, all three go on the stick. Earlier versions of this app copy only the first one.
- The texts about your own screens say **Performance**, its new name in the car.

## 1.5.3

- **Keeps no downloads on the PC**: the ZIPs are deleted when the app closes, also those of earlier versions.
- **New setting in About: Keep the downloads.** Turn it on to make a stick without internet, with the ZIPs you used last. It is off at first.
- The folder `browser`, which WebView2 uses for the **Screens** tab, is emptied when the app closes. Only the settings and your work in the editor stay.

## 1.5.2

- For the new CarPlay uninstaller (CarPlay 2026.12.30.2): its **progress screen** goes on the stick too, and the steps for the car say that it appears.
- Android Auto: the second Wi-Fi adapter that works for wireless, the TP-Link Archer T600UB Nano, is named too. Both adapters also work with CarPlay.

## 1.5.1

- CarPlay: the steps for the car say that a progress screen appears while it installs, as it does from CarPlay 2026.12.30.1 on.
- The uninstall pages of Android Auto and CarPlay say what happens to the other one: it stays in the car, and installing it again afterwards is
  recommended, but not required.

## 1.5.0

- **New: Apple CarPlay**, next to CFW and Android Auto. The app downloads the latest release of [bmw-cic-mmi](https://github.com/pyr097/bmw-cic-mmi), makes
  the stick and shows the steps for the car.
- **Uninstall stick for CarPlay**: it copies the logs to the stick, then removes CarPlay with its settings and paired phones. Android Auto stays.
- Android Auto and CarPlay can be in the same car, each from its own stick. Only one of them runs at a time.
- The app says before erasing when a stick holds logs of CarPlay.

CarPlay needs a CIC HIGH with a [supported software version](https://github.com/pyr097/bmw-cic-mmi/blob/main/cpl/README.md#supported-hmimain-builds) and `REMOTE_HMI` coded to active.

## 1.4.1

- The red warning about erasing the stick now has a **box to tick** instead of a switch, and says that you agree to it. **Erase and make stick** works
  only after you tick it.

## 1.4.0

- **New Screens tab**: design your own pages for Live Monitor inside the app, with the web editor. **Save to the stick** adds them to a FAT32
  stick without erasing it, and **Save as a file** keeps a copy. In the car, open **Live Monitor > Settings > Import screens from USB**.
- **My screens** in Install puts them on a new stick together with Live Monitor.
- The editor is in all nine languages, updates itself, and works without internet after the first time. It uses WebView2, which Windows 11 and most
  PCs with Windows 10 have.
- **The stick is now always erased and formatted as FAT32**, with one partition. Before, the app kept your files and formatted only
  if needed. **Everything on the stick is lost**, also logs and backups of CFW: copy them to the PC first. The app says so in red, and starts only after
  you turn that on.
- Sticks up to 8 GB are recommended, and the app now says so. On sticks larger than 32 GB, the first 32 GB are used.
- The smallest size of the window is 900 x 620.

## 1.3.1

- Fixed: after a click, a square stayed around tabs, rows and buttons. The mark now only appears when you move with the keyboard, and on a tab
  it is a blue line under the name.
- Tidies up when it closes: downloads that were cut off and the exe of an update are deleted. The latest ZIPs stay, so that you can make a stick
  without internet, and so does the language.

## 1.3.0

- **Wider window that you can resize**: drag the edges, maximize it, or snap it to a side of the screen. It opens at 1120 x 680 (before: 880 x 800,
  fixed). The smallest size is 900 x 600.
- **Cleaner pages**: the project and the stick are on the left, the apps on the right, with the same spaces everywhere. The apps are in one panel,
  with the version under the name.
- The main button is always at the bottom right. Next to it you see what goes on which stick, or what it removes.
- The text keeps its size when the window changes. On a small screen the page scrolls instead of getting smaller.
- What the app does with the stick is the same.

## 1.2.0

- **Android Auto**: choose it under **Project** to make its install stick, always with the latest release.
- **Two uninstall sticks for Android Auto**: the **Uninstaller** copies the logs to the stick, the **Full uninstaller** deletes them.
- A stick holds CFW **or** Android Auto. Choosing one takes the files of the other off the stick; your own files, settings and logs stay.
- The steps for the car, the notes and the credits match what you chose, in all nine languages.

## 1.1.0

- **Four new languages: Dutch, Portuguese, Polish and Russian.** Change the language in **About**.
- Everything else is the same.

## 1.0.0

First version.

- Makes the USB stick for **CFW** alone, or with **Live Monitor**, **xDrive** or both.
- Makes the **uninstall stick** for CFW, with or without deleting the apps, their settings, data and logs.
- Always uses the latest releases on GitHub, checks every download and keeps a copy for use without internet.
- Compares every file on the stick with the original. Your other files, `CFWLOGS` and `CFWBACKUP` stay.
- Erases and formats a stick that is not FAT32, only after you allow it.
- Shows what to do in the car.
- **Check for updates** in About downloads the new version and restarts into it.
- English, Spanish, German, French and Italian. The first start asks for the language.
- Android Auto is shown, but not available yet.

One file, nothing to install: download **BMW-CIC-USB-Suite.exe** and open it. Windows 10 or 11.
