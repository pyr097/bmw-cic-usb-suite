# BMW CIC USB Suite

- The user gets **one exe** and nothing else: no installer, no extra files, no runtime to install (.NET Framework 4.8 is in Windows).
- A release is made by GitHub when `<Version>` in `src/BMW-CIC-USB-Suite.csproj` goes up in `main`. Add the section of that version
  to `CHANGELOG.md` in the same commit; it becomes the text of the release.
- Keep the name `BMW-CIC-USB-Suite.exe` in the releases. The updater of older versions looks for it.
- The ZIP names of the plugins are in `src/Stick.cs`. `copie_scr.sh` is written last, so that an unfinished stick does nothing in the car.
- Making a stick always erases and formats it (FAT32, MBR, one partition), only after the user ticked the box. Never list or format a drive that is not
  removable. **Save to the stick** in Screens only adds `CFW_DATA/n57-monitor/screens.txt` and erases nothing.
- The Screens tab shows `editor.html?app` of the Live Monitor site. Change the editor there, not here: the app downloads it from `app.json`. WebView2 stays
  inside the exe, and the page may not go anywhere else.
- Every text goes through `Lang.T` and is translated to es, de, fr, it, nl, pt, pl and ru. The tests check that, and that nothing is cut off.
- The design follows the forks of CFW, Live Monitor and xDrive: colours, spaces and parts are in `src/Look.cs`. One layout for all sizes of the
  window: two halves side by side, and a bar with the main button at the bottom. Every page has to work from 900 x 620.
- A stick holds CFW, Android Auto **or** CarPlay, never two: each ZIP has its own `copie_scr.sh`. The files of the others are taken off.
- Android Auto has two uninstallers. The normal one copies the logs to the stick, the full one deletes them. Never swap them.
- CarPlay comes from `bmw-cic-mmi`: `cic_cpl-<version>.zip` installs and `cic_cpl-recovery.zip` removes. Keep these names in its releases.
- The tests use virtual disks on GitHub. That is not a test on a real stick or in a car. Say which one it was.
