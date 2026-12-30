# BMW CIC USB Suite

- The user gets **one exe** and nothing else: no installer, no extra files, no runtime to install (.NET Framework 4.8 is in Windows).
- A release is made by GitHub when `<Version>` in `src/BMW-CIC-USB-Suite.csproj` goes up in `main`. Add the section of that version
  to `CHANGELOG.md` in the same commit; it becomes the text of the release.
- Keep the name `BMW-CIC-USB-Suite.exe` in the releases. The updater of older versions looks for it.
- The ZIP names of the plugins are in `src/Stick.cs`. `copie_scr.sh` is written last, so that an unfinished stick does nothing in the car.
- Never touch other files on the stick, and never list or format a drive that is not removable.
- Every text goes through `Lang.T` and is translated to es, de, fr, it, nl, pt, pl and ru. The tests check that, and that nothing is cut off.
- The design follows the forks of CFW, Live Monitor and xDrive: colours, spaces and parts are in `src/Look.cs`. One layout for all sizes of the
  window: two halves side by side, and a bar with the main button at the bottom. Every page has to work from 900 x 600.
- A stick holds CFW **or** Android Auto, never both: each ZIP has its own `copie_scr.sh`. The files of the other one are taken off.
- Android Auto has two uninstallers. The normal one copies the logs to the stick, the full one deletes them. Never swap them.
- The tests use virtual disks on GitHub. That is not a test on a real stick or in a car. Say which one it was.
