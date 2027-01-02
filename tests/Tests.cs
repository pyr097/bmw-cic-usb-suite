using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace CicUsbSuite.Tests
{
    /// <summary>
    /// Tests.exe [folder for pictures] [drive to write] [drive to format].
    /// The drives are virtual disks that the GitHub workflow makes. Never give it a drive with something on it.
    /// </summary>
    internal static class Tests
    {
        private static int failed;

        [STAThread]
        private static int Main(string[] args)
        {
            Parts.Register();
            return All(args);
        }

        private static int All(string[] args)
        {
            var source = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "..", "src"));
            Run("releases", Releases);
            Run("translations", () => Translations(source));
            Run("zip checks", ZipChecks);
            Run("writing keeps other files", Writing);
            Run("replacing the exe", Replacing);
            Run("tidying up", Tidying);
            Run("my screens", MyScreens);
            if (args.Length > 0) Run("pages", () => Pages(args[0]));
            if (args.Length > 0) Run("resizing the window", Resizing);
            if (args.Length > 1) Run("the screen editor", () => Editing(args[0], args[1]));
            if (args.Length > 1) Run("real releases on a FAT32 drive", () => Real(args[1]));
            foreach (var root in args.Skip(2)) Run("formatting " + root, () => Formatting(root));
            Console.WriteLine(failed == 0 ? "ALL PASSED" : failed + " FAILED");
            return failed == 0 ? 0 : 1;
        }

        private static void Run(string name, Action test)
        {
            try { test(); Console.WriteLine("ok      " + name); }
            catch (Exception e) { failed++; Console.WriteLine("FAILED  " + name + "\n" + e); }
        }

        private static void Check(bool ok, string what) { if (!ok) throw new Exception(what); }

        private static void Throws(string message, Action action)
        {
            try { action(); }
            catch (SuiteException e) { Check(e.Message == message, "other message: " + e.Message); return; }
            throw new Exception("nothing thrown, expected: " + message);
        }

        private static string Temp()
        {
            var d = Path.Combine(Path.GetTempPath(), "suite-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(d);
            return d;
        }

        private static void Releases()
        {
            var r = GitHub.Parse(Encoding.UTF8.GetBytes("{\"tag_name\":\"v.0.12.4r1\",\"name\":\"v.0.12.4 Release 1\",\"draft\":false,\"assets\":[" +
                "{\"name\":\"CFW-0.12.4-usb.zip\",\"browser_download_url\":\"https://x/a\",\"size\":5,\"digest\":\"sha256:" + new string('A', 64) + "\"}," +
                "{\"name\":\"CFW-Uninstaller-0.12.4.zip\",\"browser_download_url\":\"https://x/b\",\"size\":6,\"digest\":null}]}"));
            Check(r.Label == "0.12.4 Release 1", r.Label);
            Check(r.Version == new Version(0, 12, 4), r.Version.ToString());
            Check(r.Find(Product.Cfw.File).Sha256 == new string('a', 64), "digest");
            Check(r.Find(Product.Uninstaller.File).Name == "CFW-Uninstaller-0.12.4.zip" && r.Find(Product.Uninstaller.File).Sha256 == null, "uninstaller");
            foreach (var name in new[] { "CFW-0.12.0r3-usb.zip", "CFW-0.12.4-usb.zip" }) Check(Product.Cfw.File.IsMatch(name) && !Product.Uninstaller.File.IsMatch(name), name);
            Check(Product.Uninstaller.File.IsMatch("CFW-uninstaller.zip"), "old uninstaller name");
            Check(Product.Monitor.File.IsMatch("Monitor-0.9.5.1-plugin.zip"), "monitor");
            Check(Product.XDrive.File.IsMatch("xDrive-0.8.3.1.zip") && !Product.XDrive.File.IsMatch("xDrive-0.8.3.1-source.zip"), "xdrive");
            foreach (var pair in new Dictionary<string, Product> { ["AAPlugin-1.1.4-rc8-wifi4.zip"] = Product.AndroidAuto,
                ["AAPlugin-Uninstaller-1.1.4-rc8-wifi4.zip"] = Product.AutoUninstaller, ["AAPlugin-Full-Uninstaller-1.1.4-rc8-wifi4.zip"] = Product.AutoFullUninstaller })
                foreach (var p in new[] { Product.AndroidAuto, Product.AutoUninstaller, Product.AutoFullUninstaller }) Check(p.File.IsMatch(pair.Key) == (p == pair.Value), pair.Key);
            Check(Updater.File_.IsMatch("BMW-CIC-USB-Suite.exe"), "exe");
            Check(Updater.IsNewer(new Version(1, 0, 1), new Version(1, 0, 0)) && Updater.IsNewer(new Version(1, 1), new Version(1, 0, 9)), "newer");
            Check(!Updater.IsNewer(new Version(1, 0), new Version(1, 0, 0)) && !Updater.IsNewer(new Version(0, 9, 9), new Version(1, 0, 0)), "not newer");
        }

        private static void Translations(string source)
        {
            var all = string.Join("\n", Directory.GetFiles(source, "*.cs").Where(f => !f.EndsWith("Lang.cs")).Select(File.ReadAllText));
            var used = Regex.Matches(all, "\\bT\\(\"((?:[^\"\\\\]|\\\\.)*)\"").Cast<Match>().Concat(Regex.Matches(all, "SuiteException\\(\"([^\"]*)\"").Cast<Match>()).Select(m => m.Groups[1].Value).Distinct().ToList();
            var missing = used.Where(k => !Lang.Table.ContainsKey(k)).ToList();
            Check(used.Count > 40 && missing.Count == 0, "not translated: " + string.Join(" | ", missing));
            // Every text in the table has all languages, the same placeholders, and is really used.
            foreach (var row in Lang.Table)
            {
                Check(row.Value.Length == Lang.Codes.Length - 1 && row.Value.All(v => v.Trim().Length > 0), "languages: " + row.Key);
                foreach (var hole in new[] { "{0}", "{1}" }) Check(row.Value.All(v => v.Contains(hole) == row.Key.Contains(hole)), "placeholder: " + row.Key);
                Check(all.Contains("\"" + row.Key + "\"") || Enum.GetNames(typeof(Page)).Contains(row.Key), "not used: " + row.Key);
            }
        }

        private static string Zip(string folder, string name, params string[] files)
        {
            var path = Path.Combine(folder, name);
            using (var zip = new ZipArchive(File.Create(path), ZipArchiveMode.Create))
                foreach (var file in files)
                    using (var w = new StreamWriter(zip.CreateEntry(file).Open())) w.Write(file.EndsWith("README.txt") ? "CFW 1: read me" : "new " + file);
            return path;
        }

        private static KeyValuePair<Product, string> With(Product p, string zip) => new KeyValuePair<Product, string>(p, zip);

        private static void ZipChecks()
        {
            var t = Temp();
            var good = Zip(t, "a.zip", "plugins/cic-xdrive/plugin.ini", "plugins/cic-xdrive/xdrive.so", "receipt.json", "plugins/other/x");
            Check(string.Join(",", Stick.Plan(new[] { With(Product.XDrive, good) }).Select(i => i.Path)) == "plugins/cic-xdrive/plugin.ini,plugins/cic-xdrive/xdrive.so", "only its own folder");
            Throws("The release on GitHub is not complete.", () => Stick.Plan(new[] { With(Product.Monitor, good) }));
            Throws("The download is damaged. Try again.", () => Stick.Plan(new[] { With(Product.XDrive, Zip(t, "b.zip", "plugins/cic-xdrive/plugin.ini", "plugins/cic-xdrive/../../evil")) }));
            File.WriteAllText(Path.Combine(t, "c.zip"), "no zip");
            Throws("The download is damaged. Try again.", () => Stick.Plan(new[] { With(Product.XDrive, Path.Combine(t, "c.zip")) }));
            var car = Zip(t, "d.zip", "copie_scr.sh", "VERSION", "CPL/install.sh", "CPL/dspload", "CPL/CPPlugin.so", "CPL/libcicplay.so", "CPLSET/name.txt", "MFI/x", "LICENSE", "AAP/AAPlugin.so", "other.txt");
            Check(Stick.Plan(new[] { With(Product.CarPlay, car) }).Count == 9, "CarPlay stick");
            foreach (var p in new[] { Product.CarPlay, Product.CarPlayUninstaller })
                Check(p.File.IsMatch("cic_cpl-2026.12.30.zip") == (p == Product.CarPlay) && p.File.IsMatch("cic_cpl-recovery.zip") == (p == Product.CarPlayUninstaller), "names of the CarPlay files");
            Directory.Delete(t, true);
        }

        private static string Put(string root, string path, string text)
        {
            var full = Path.Combine(root, path);
            Directory.CreateDirectory(Path.GetDirectoryName(full));
            File.WriteAllText(full, text);
            return full;
        }

        private static bool Has(string root, string path) => File.Exists(Path.Combine(root, path));

        private static void Writing()
        {
            string zips = Temp(), root = Temp();
            var cfw = Zip(zips, "cfw.zip", "copie_scr.sh", "README.txt", "CFW/cfwtool", "CFW/runtime.so");
            var monitor = Zip(zips, "monitor.zip", "plugins/n57-monitor/plugin.ini", "plugins/n57-monitor/app.so", "plugins/n57-diagnostics/app.so", "plugins/n57-service/app.so", "receipt.json");
            var remove = Zip(zips, "remove.zip", "copie_scr.sh", "README.txt", "CFW/cfwtool", "CFW/uninstall", "CFW/uninstall_apps"); // from CFW 0.12.4 Release 2 on the ZIP asks for it itself

            Put(root, "photo.jpg", "mine");
            Put(root, "CFWBACKUP/1/CFW.so", "backup");
            Put(root, "CFWLOGS/framework.log", "log");
            Put(root, "plugins/my-app/plugin.ini", "mine");
            Put(root, "plugins/cic-xdrive/plugin.ini", "old");
            Put(root, "CFW/uninstall", "");
            Put(root, "CFW/uninstall_apps", "");
            Put(root, "CFW/connector.txt", "150");
            File.SetAttributes(Put(root, "copie_scr.sh", "old"), FileAttributes.ReadOnly);

            var seen = new List<string>();
            var install = Stick.Plan(new[] { With(Product.Cfw, cfw), With(Product.Monitor, monitor) });
            Stick.Write(root, install, false, true, (i, done, all, compare) => { Check(done <= all, "progress"); if (!compare) seen.Add(i.Path); Check(!Has(root, "copie_scr.sh") || done == all, "start file too early"); }, CancellationToken.None);
            Check(File.ReadAllText(Path.Combine(root, "copie_scr.sh")) == "new copie_scr.sh", "installer");
            Check(Has(root, "CFW/runtime.so") && Has(root, "plugins/n57-monitor/app.so") && Has(root, "plugins/n57-diagnostics/app.so") && Has(root, "plugins/n57-service/app.so") && Has(root, "README.txt"), "new files");
            Check(!Has(root, "CFW/uninstall") && !Has(root, "CFW/uninstall_apps"), "an uninstall stick became an install stick");
            Check(!Directory.Exists(Path.Combine(root, "plugins/cic-xdrive")), "xDrive was not chosen");
            Check(File.ReadAllText(Path.Combine(root, "CFW/connector.txt")) == "150", "connector id");
            Check(!Has(root, "receipt.json") && seen.Count == 7, "files: " + string.Join(",", seen));

            var plan = Stick.Plan(new[] { With(Product.Uninstaller, remove) });
            Stick.Write(root, plan, true, true, (a, b, c, d) => { }, CancellationToken.None);
            Check(Has(root, "CFW/uninstall") && Has(root, "CFW/uninstall_apps") && !Has(root, "CFW/runtime.so") && !Has(root, "CFW/connector.txt"), "uninstall with apps");
            Check(!Directory.Exists(Path.Combine(root, "plugins/n57-monitor")) && !Directory.Exists(Path.Combine(root, "plugins/n57-service")), "apps left on the uninstall stick");
            File.WriteAllText(Path.Combine(root, "README.txt"), "My own notes");
            Stick.Write(root, plan, true, false, (a, b, c, d) => { }, CancellationToken.None);
            Check(Has(root, "CFW/uninstall") && !Has(root, "CFW/uninstall_apps"), "uninstall without apps");
            Check(File.ReadAllText(Path.Combine(root, "README.txt")) == "My own notes", "README of the user");

            foreach (var mine in new[] { "photo.jpg", "CFWBACKUP/1/CFW.so", "CFWLOGS/framework.log", "plugins/my-app/plugin.ini" }) Check(Has(root, mine), "lost " + mine);

            // Android Auto and CFW take turns on the same stick. Settings and a certificate of the user stay.
            var auto = Zip(zips, "auto.zip", "copie_scr.sh", "AAP/AAPlugin.so", "AAP/libcicaa.so", "AAP/cicaalive", "AAP/fw/x.bin", "AAHU.CRT", "AAHU.KEY", "AAPLUGIN-LICENSE.md", "AAWIFI-SOURCE.zip", "other.txt");
            var gone = Zip(zips, "gone.zip", "copie_scr.sh", "AAPUNINST/dspload", "AAPUNINST/README.txt");
            Put(root, "connector.txt", "124");
            Put(root, "AAHU.KEY", "my own key");
            Put(root, "CFW/connector.txt", "150");
            var autoPlan = Stick.Plan(new[] { With(Product.AndroidAuto, auto) });
            for (var i = 0; i < 2; i++) Stick.Write(root, autoPlan, false, true, (a, b, c, d) => { }, CancellationToken.None);
            Check(Has(root, "AAP/fw/x.bin") && Has(root, "AAWIFI-SOURCE.zip") && !Has(root, "other.txt") && !Directory.Exists(Path.Combine(root, "CFW")), "Android Auto stick");
            Check(File.ReadAllText(Path.Combine(root, "AAHU.KEY")) == "new AAHU.KEY" && File.ReadAllText(Path.Combine(root, "AAHU.KEY.old")) == "my own key" && !Has(root, "AAHU.KEY.old2") && !Has(root, "AAHU.CRT.old"), "certificate");
            Stick.Write(root, Stick.Plan(new[] { With(Product.AutoFullUninstaller, gone) }), true, true, (a, b, c, d) => { }, CancellationToken.None);
            Check(Has(root, "AAPUNINST/dspload") && !Directory.Exists(Path.Combine(root, "AAP")) && !Directory.Exists(Path.Combine(root, "CFW")) && !Has(root, "AAPLUGIN-LICENSE.md"), "Android Auto uninstall stick");
            Stick.Write(root, install, false, false, (a, b, c, d) => { }, CancellationToken.None);
            Check(!Directory.Exists(Path.Combine(root, "AAPUNINST")) && Has(root, "CFW/runtime.so") && File.ReadAllText(Path.Combine(root, "connector.txt")) == "124", "back to CFW");

            // Interrupted: the CIC has nothing to run.
            try { Stick.Write(root, install, false, false, (i, done, all, compare) => { if (compare) throw new IOException("pulled out"); }, CancellationToken.None); }
            catch (IOException) { }
            Check(!Has(root, "copie_scr.sh"), "an unfinished stick can start");
            File.SetAttributes(root, FileAttributes.Directory);
            Directory.Delete(root, true);
            Directory.Delete(zips, true);
        }

        private static void Replacing()
        {
            var t = Temp();
            string exe = Put(t, "app.exe", "old"), next = Put(t, "download", "new");
            Put(t, "app.exe.old", "older");
            using (File.Open(exe, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete)) Updater.Swap(next, exe);
            Check(File.ReadAllText(exe) == "new" && File.ReadAllText(exe + ".old") == "old" && !File.Exists(exe + ".new"), "swap");
            Directory.Delete(t, true);
        }

        private static void Real(string root)
        {
            var folder = Temp();
            var hub = new GitHub(folder, Environment.GetEnvironmentVariable("GITHUB_TOKEN"));
            Func<Product, KeyValuePair<Product, string>> get = p =>
            {
                var release = hub.Latest(p.Repo, false, CancellationToken.None).Result;
                var asset = release.Find(p.File);
                Check(asset?.Sha256 != null, p.Name + ": no file or no checksum");
                Console.WriteLine("        " + p.Name + " " + release.Label + "  " + asset.Name);
                long got = 0;
                var zip = hub.Get(asset, n => got = n, CancellationToken.None).Result;
                Check(got == asset.Size, "size");
                return With(p, zip);
            };
            var info = new DriveInfo(root);
            Check(info.DriveFormat == "FAT32", info.DriveFormat);
            var items = Stick.Plan(new[] { get(Product.Cfw), get(Product.Monitor), get(Product.XDrive) });
            Stick.Write(root, items, false, false, (a, b, c, d) => { }, CancellationToken.None);
            Check(items.All(i => new FileInfo(Path.Combine(root, i.Path)).Length == i.Size), "sizes");
            Console.WriteLine("        " + items.Count + " files, " + items.Sum(i => i.Size) / 1024 + " KB");
            var drive = UsbDrive.Read(info);
            Check(drive.Serial != 0 && drive.StillThere() && drive.Fat32, "drive");
            Stick.Write(root, Stick.Plan(new[] { get(Product.Uninstaller) }), true, true, (a, b, c, d) => { }, CancellationToken.None);
            Check(Has(root, "CFW/uninstall_apps") && Has(root, "copie_scr.sh") && !Directory.Exists(Path.Combine(root, "plugins/n57-monitor")), "uninstall stick");
            var auto = Stick.Plan(new[] { get(Product.AndroidAuto) });
            Stick.Write(root, auto, false, false, (a, b, c, d) => { }, CancellationToken.None);
            Check(auto.All(i => new FileInfo(Path.Combine(root, i.Path)).Length == i.Size) && Has(root, "AAHU.CRT") && !Directory.Exists(Path.Combine(root, "CFW")), "Android Auto stick");
            Console.WriteLine("        " + auto.Count + " files, " + auto.Sum(i => i.Size) / 1024 + " KB");
            var scripts = new List<string>();
            foreach (var p in new[] { Product.AutoUninstaller, Product.AutoFullUninstaller })
            {
                Stick.Write(root, Stick.Plan(new[] { get(p) }), true, true, (a, b, c, d) => { }, CancellationToken.None);
                Check(Has(root, "AAPUNINST/dspload") && !Directory.Exists(Path.Combine(root, "AAP")), "Android Auto uninstall stick");
                scripts.Add(GitHub.Sha256(Path.Combine(root, "copie_scr.sh")));
            }
            Check(scripts[0] != scripts[1], "the two uninstallers are the same");
            var car = Stick.Plan(new[] { get(Product.CarPlay) });
            Stick.Write(root, car, false, false, (a, b, c, d) => { }, CancellationToken.None);
            Check(car.All(i => new FileInfo(Path.Combine(root, i.Path)).Length == i.Size) && Has(root, "CPLSET/name.txt") && !Directory.Exists(Path.Combine(root, "AAPUNINST")), "CarPlay stick");
            Console.WriteLine("        " + car.Count + " files, " + car.Sum(i => i.Size) / 1024 + " KB");
            var installer = GitHub.Sha256(Path.Combine(root, "copie_scr.sh"));
            Stick.Write(root, Stick.Plan(new[] { get(Product.CarPlayUninstaller) }), true, true, (a, b, c, d) => { }, CancellationToken.None);
            Check(!Has(root, "CPL/CPPlugin.so") && !Directory.Exists(Path.Combine(root, "MFI")) && Has(root, "CPL/cplsplash") && GitHub.Sha256(Path.Combine(root, "copie_scr.sh")) != installer, "CarPlay uninstall stick");
            File.WriteAllText(Path.Combine(folder, "x.bin"), "damaged");
            Throws("There is no release on GitHub yet.", () => { try { hub.Latest("no-such-repo", true, CancellationToken.None).Wait(); } catch (AggregateException e) { throw e.InnerException; } });
            Directory.Delete(folder, true);
        }

        private static string Shown(UsbDrive d) { var t = Format.Read(d.Letter); return t == null ? "no table" : (t.Mbr ? "MBR" : "other table") + $", {t.Count} partition, type {t.Type:X2}, {t.Length / 1048576} MB"; }

        private static void Formatting(string root)
        {
            var before = UsbDrive.Read(new DriveInfo(root));
            Check(before != null && !Format.Good(before.Letter), "the drive to format should not be ready yet");
            Console.WriteLine("        " + before + ", " + Shown(before));
            before.Erase();
            var after = UsbDrive.Read(new DriveInfo(root));
            Console.WriteLine("        " + after + ", " + Shown(after));
            Check(after.Fat32 && after.Label == "CIC" && Format.Good(after.Letter), after + "\n" + Format.Log);
            Check(!before.StillThere(), "a changed stick has to be noticed");
            // Once more, now as a stick that is already right: it is still erased.
            File.WriteAllText(Path.Combine(root, "mine.txt"), "x");
            after.Erase();
            Check(Format.Good(after.Letter) && !File.Exists(Path.Combine(root, "mine.txt")), "second time\n" + Format.Log);
            Check(Format.FromArguments(new[] { Format.Command, after.Letter, "1", "2" }) == Format.NotRemovable, "a disk that is not removable");
        }

        // ---- Pictures of every page in every language, and nothing cut off ------------------------------------------

        private static void Pages(string folder)
        {
            Directory.CreateDirectory(folder);
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            var problems = new List<string>();
            var stick = new UsbDrive { Root = "E:\\", Label = "KINGSTON", Format = "FAT32", Size = 15900000000 };
            var other = new UsbDrive { Root = "E:\\", Label = "SANDISK", Format = "exFAT", Size = 30800000000 };
            Func<string, string, Release> release = (tag, name) => new Release { Tag = tag, Name = name };

            for (var l = 0; l < Lang.Codes.Length; l++)
            {
                Lang.Show(l);
                Action<string, Action<MainWindow>> shot = (name, set) =>
                {
                    var w = new MainWindow { Drive = stick, Drives = { stick, other } };
                    w.Releases[Product.Cfw.Repo] = release("v.0.12.7r6", "v.0.12.7 Release 6");
                    w.Releases[Product.Monitor.Repo] = release("v.0.9.7r12", "v.0.9.7 Release 12");
                    w.Releases[Product.XDrive.Repo] = release("v.0.8.7r3", "v.0.8.7 Release 3");
                    w.Releases[Product.AndroidAuto.Repo] = release("v.1.1.4rc8-wifi6", "v.1.1.4rc8-wifi6");
                    w.Releases[Product.CarPlay.Repo] = release("2026.12.30.2", "2026.12.30.2");
                    set(w);
                    w.Render();
                    w.Content = null;
                    var s = w.Surface;
                    var host = new Border { Child = s }; // WPF lays out nothing that has no parent any more
                    foreach (var size in new[] { new Size(MainWindow.W, MainWindow.H), new Size(MainWindow.SmallestW, MainWindow.SmallestH), new Size(1720, 940) })
                    {
                        host.Measure(size);
                        host.Arrange(new Rect(size));
                        s.UpdateLayout();
                        var id = Lang.Codes[l] + "-" + name + (size.Width == MainWindow.W ? "" : "-" + size.Width);
                        Look_(w, id, w.Now == Page.Install || w.Now == Page.Uninstall || w.Now == Page.Working || w.Now == Page.Language || (l == 0 && size.Width == MainWindow.W), problems);
                        if (l > 0 && size.Width != MainWindow.W) continue;
                        var bitmap = new RenderTargetBitmap((int)size.Width, (int)size.Height, 96, 96, PixelFormats.Pbgra32);
                        bitmap.Render(s);
                        var png = new PngBitmapEncoder { Frames = { BitmapFrame.Create(bitmap) } };
                        using (var f = File.Create(Path.Combine(folder, id + ".png"))) png.Save(f);
                    }
                };
                shot("language", w => w.Now = Page.Language);
                shot("install", w => w.Now = Page.Install);
                shot("install-none", w => { w.Now = Page.Install; w.Drive = null; w.Drives.Clear(); w.Releases.Clear(); w.Unreachable = true; w.XDrive = false; });
                shot("erase", w => { w.Now = Page.Install; w.Drive = other; w.EraseOk = true; });
                shot("uninstall", w => w.Now = Page.Uninstall);
                shot("install-auto", w => { w.Now = Page.Install; w.Adding = Project.AndroidAuto; w.Drive = other; });
                shot("uninstall-auto", w => { w.Now = Page.Uninstall; w.Removing = Project.AndroidAuto; w.Drive = other; });
                shot("ready-auto", w => { w.Now = Page.Ready; w.Adding = Project.AndroidAuto; });
                shot("removed-auto", w => { w.Now = Page.Ready; w.Uninstalling = true; w.Removing = Project.AndroidAuto; });
                shot("removed-auto-full", w => { w.Now = Page.Ready; w.Uninstalling = true; w.Removing = Project.AndroidAuto; w.AutoLogs = false; });
                shot("install-carplay", w => { w.Now = Page.Install; w.Adding = Project.CarPlay; });
                shot("uninstall-carplay", w => { w.Now = Page.Uninstall; w.Removing = Project.CarPlay; });
                shot("ready-carplay", w => { w.Now = Page.Ready; w.Adding = Project.CarPlay; });
                shot("removed-carplay", w => { w.Now = Page.Ready; w.Uninstalling = true; w.Removing = Project.CarPlay; });
                shot("uninstall-erase", w => { w.Now = Page.Uninstall; w.Drive = other; });
                shot("working", w => { w.Now = Page.Working; w.Step = 2; w.Percent = 62; w.Doing = Lang.T("Copying {0}", "Live Monitor"); });
                shot("working-remove", w => { w.Now = Page.Working; w.Uninstalling = true; w.Step = 3; w.Percent = 88; w.Doing = Lang.T("Comparing with the originals"); });
                shot("ready", w => w.Now = Page.Ready);
                shot("removed", w => { w.Now = Page.Ready; w.Uninstalling = true; });
                shot("failed", w => { w.Now = Page.Failed; w.Problem = "The stick cannot be written. Is it still inserted, or write protected?"; w.Detail = "The device is not ready."; });
                shot("install-mine", w => { w.Now = Page.Install; w.Mine = Screens.Of("LIVESCREENS 1\npage \"Sport\"\npage \"Long drive\"\n"); });
                shot("ready-mine", w => { w.Now = Page.Ready; w.Mine = Screens.Of("LIVESCREENS 1\npage \"Sport\"\n"); });
                foreach (var state in new[] { Editor.State.Opening, Editor.State.NoWebView, Editor.State.NoInternet, Editor.State.Broken })
                    shot("screens-" + state.ToString().ToLowerInvariant(), w => { w.Now = Page.Screens; w.Editor.Now = state; });
                shot("screens-saved", w => { w.Now = Page.Screens; w.Editor.Now = Editor.State.Ready; w.Editor.Some = true; w.Saved = "E:\\"; });
                shot("screens-ready", w => { w.Now = Page.Screens; w.Editor.Now = Editor.State.Ready; w.Editor.Some = true; });
                shot("screens-ntfs", w => { w.Now = Page.Screens; w.Drive = other; w.Editor.Now = Editor.State.Ready; w.Editor.Some = true; });
                shot("about", w => w.Now = Page.About);
                shot("about-latest", w => { w.Now = Page.About; w.Up = Update.Latest; });
                shot("about-loading", w => { w.Now = Page.About; w.Up = Update.Loading; w.Percent = 40; w.Newer = release("v1.1.0", "1.1.0"); });
                shot("about-restart", w => { w.Now = Page.About; w.Up = Update.Restart; w.Newer = release("v1.1.0", "1.1.0"); });
                shot("about-failed", w => { w.Now = Page.About; w.Up = Update.Failed; w.Problem = "The app cannot replace itself in this folder. Move it to another folder, such as Downloads, and try again."; });
            }
            Check(problems.Count == 0, "cut off:\n" + string.Join("\n", problems));
        }

        private static void MyScreens()
        {
            var mine = Screens.Of("LIVESCREENS 1\r\npage \"Sport\"\r\ngauge rpm 0 0 4 5\npage \"Long drive\"\nstock engine\n");
            Check(mine.Names == "Sport, Long drive, Engine", mine.Names);
            var t = Temp();
            mine.Write(t);
            mine.Write(t);
            Check(File.ReadAllText(Path.Combine(t, "CFW_DATA", "n57-monitor", "screens.txt")) == mine.Text, "the file on the stick");
            Directory.Delete(t, true);
            Func<string, byte[]> list = path => Encoding.UTF8.GetBytes("{\"version\":1,\"files\":[{\"path\":\"editor.html\",\"size\":1,\"sha256\":\"ab\"},{\"path\":\"" + path + "\",\"size\":1,\"sha256\":\"ab\"}]}");
            Check(Site.Parse(list("web/editor.js")).Length == 2, "list");
            foreach (var bad in new[] { "../x", "a/../../x", "/x", "C:/x", "a//b", "a b", "" })
            {
                try { Site.Parse(list(bad)); }
                catch (InvalidDataException) { continue; }
                throw new Exception("accepted: " + bad);
            }
        }

        // ---- The real editor from the website, in the real window ---------------------------------------------------

        private static void Editing(string pictures, string root)
        {
            Lang.Show(0);
            SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext());
            var info = new DriveInfo(root);
            var w = new MainWindow { Now = Page.Screens, Mine = new Screens() };
            Action<string, Func<bool>, int> until = (what, done, seconds) =>
            {
                for (var end = DateTime.UtcNow.AddSeconds(seconds); !done();)
                {
                    if (DateTime.UtcNow > end) throw new Exception("waited for: " + what + ", the editor is " + w.Editor.Now);
                    w.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                    Thread.Sleep(20);
                }
            };
            Func<string, string> run = script => { var t = w.Editor.Run(script); until("a script", () => t.IsCompleted, 20); return t.Result; };
            Action<string> press = selector => { until(selector, () => run("!!document.querySelector('" + selector + "')") == "true", 20); run("document.querySelector('" + selector + "').click()"); };
            Action<string> picture = name =>
            {
                var end = DateTime.UtcNow.AddSeconds(2);
                until("a moment", () => DateTime.UtcNow > end, 5);
                GetWindowRect(new System.Windows.Interop.WindowInteropHelper(w).Handle, out var b);
                using (var image = new System.Drawing.Bitmap(b.Right - b.Left, b.Bottom - b.Top))
                using (var g = System.Drawing.Graphics.FromImage(image))
                {
                    g.CopyFromScreen(b.Left, b.Top, 0, 0, image.Size);
                    image.Save(Path.Combine(pictures, name + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                }
            };
            Func<string, Tile> tile = key => MainWindow.Find<Tile>(w.Surface).First(t => Equals(t.Tag, key));
            w.Show();
            w.Activate();
            until("the editor", () => w.Editor.Now != Editor.State.Opening && w.Editor.Now != Editor.State.Off, 120);
            Check(w.Editor.Now == Editor.State.Ready, "the editor is " + w.Editor.Now);
            Check(!tile("saveStick").IsEnabled, "nothing to save yet");
            picture("en-screens-start");
            press("#dialog .engine:nth-of-type(2)");
            press("#dialog .design");
            until("the page", () => w.Mine.Text != "", 20);
            Console.WriteLine("        " + w.Mine.Names + ", " + w.Mine.Text.Length + " characters, editor " + w.Editor.ActualWidth + "x" + w.Editor.ActualHeight);
            picture("en-screens");
            press("#grid .box");
            picture("en-screens-edit");

            w.Drive = UsbDrive.Read(info);
            w.Drives = new List<UsbDrive> { w.Drive };
            w.Render();
            Check(tile("saveStick").IsEnabled, "it can be saved");
            var file = Path.Combine(root, "CFW_DATA", "n57-monitor", "screens.txt");
            tile("saveStick").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            until("the file on the stick", () => w.Saved != "" || w.NotSaved != "", 20);
            Check(w.NotSaved == "" && File.ReadAllText(file) == w.Mine.Text && w.Mine.Text.StartsWith("LIVESCREENS 1"), "saved: " + w.NotSaved);
            picture("en-screens-saved");

            // Another language without losing anything, another tab and back.
            var text = w.Mine.Text;
            Lang.Show(1);
            w.Render();
            until("Spanish", () => run("document.documentElement.lang") == "\"es\"", 20);
            Lang.Show(0);
            w.Now = Page.About;
            w.Render();
            Check(w.Editor.Visibility == Visibility.Hidden, "the editor covers another page");
            w.Now = Page.Screens;
            w.Render();
            Check(w.Editor.Visibility == Visibility.Visible && w.Mine.Text == text, "back on the page");
            Check(run("location.href='https://example.com/'; 1") == "1" && run("location.host") != "\"example.com\"", "it left the editor");
            w.Close();
            File.Delete(Path.Combine(Program.Folder, "screens.txt"));

            // Without internet the last editor opens.
            Check(Directory.Exists(Site.Folder) && !Directory.Exists(Site.Folder + ".new"), "the editor on the PC");
            Directory.Delete(Path.Combine(root, "CFW_DATA"), true);
        }

        private static void Tidying()
        {
            var folder = Temp();
            foreach (var name in new[] { "CFW-0.12.4-usb.zip", "CFW-0.12.4-usb.zip.part", "BMW-CIC-USB-Suite.exe", "BMW-CIC-USB-Suite.exe.part", "cic-xdrive.json" }) File.WriteAllText(Path.Combine(folder, name), "x");
            Updater.Tidy(folder, true, 1);
            var stays = string.Join(" ", Directory.GetFiles(folder).Select(Path.GetFileName).OrderBy(n => n, StringComparer.Ordinal));
            Check(stays == "CFW-0.12.4-usb.zip cic-xdrive.json", stays);
            Updater.Tidy(folder, false, 1);
            Check(!Directory.Exists(folder), "the downloads are still there");
            Updater.Tidy(folder, false, 1);
            var was = Keep.On;
            Keep.On = true;
            Check(Keep.On, "the setting stays on");
            Keep.On = false;
            Check(!Keep.On, "the setting stays off");
            Keep.On = was;

            folder = Temp();
            foreach (var name in new[] { "Local State", "ShaderCache/a", "Default/Preferences", "Default/Local Storage/leveldb/1.log", "Default/Cache/b", "Default/History" })
            {
                var file = Path.Combine(folder, "EBWebView", name);
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllText(file, "x");
            }
            Editor.Tidy(folder);
            var left = string.Join(", ", Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Select(Path.GetFileName).OrderBy(n => n, StringComparer.Ordinal));
            Check(left == "1.log, Local State, Preferences", left);
            Editor.Tidy(Path.Combine(folder, "none"));
            Directory.Delete(folder, true);
        }

        // ---- The real window: Windows moves, resizes and maximizes it, although the app draws the title bar ----------

        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out Box box);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
        [DllImport("user32.dll")] private static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")] private static extern void mouse_event(uint what, int x, int y, uint data, IntPtr extra);
        [DllImport("user32.dll")] private static extern void keybd_event(byte key, byte scan, uint what, IntPtr extra);
        [StructLayout(LayoutKind.Sequential)] private struct Box { public int Left, Top, Right, Bottom; public override string ToString() => $"{Left},{Top} {Right - Left}x{Bottom - Top}"; }

        private static void Resizing()
        {
            Lang.Show(0);
            var w = new MainWindow { Now = Page.Install };
            Action settle = () => { for (var i = 0; i < 20; i++) { w.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle); Thread.Sleep(10); } };
            w.Show();
            settle();
            var window = new System.Windows.Interop.WindowInteropHelper(w).Handle;
            Func<Box> box = () => { GetWindowRect(window, out var b); return b; };
            Func<int, int, int> hit = (x, y) => (int)SendMessage(window, 0x84, IntPtr.Zero, (IntPtr)((y << 16) | (x & 0xffff)));
            var start = box();
            Console.WriteLine("        starts at " + start + ", work area " + SystemParameters.WorkArea);
            Check(hit(start.Right - 2, (start.Top + start.Bottom) / 2) == 11, "right edge: " + hit(start.Right - 2, (start.Top + start.Bottom) / 2));
            Check(hit((start.Left + start.Right) / 2, start.Bottom - 2) == 15, "bottom edge");
            Check(hit(start.Right - 2, start.Bottom - 2) == 17, "corner");
            Check(hit(start.Left + 300, start.Top + 20) == 2, "title bar");
            foreach (var x in new[] { 24, 72, 120 }) Check(hit(start.Right - x, start.Top + 20) == 1, "button in the title bar");
            Check(hit(start.Left + 300, start.Top + 300) == 1, "page");

            // A click leaves no mark around what was clicked, the Tab key does.
            w.Activate();
            settle();
            Func<string, Tile> tile = key => MainWindow.Find<Tile>(w.Surface).First(t => Equals(t.Tag, key));
            foreach (var key in new[] { "tabAbout", "language", "tabUninstall", "deleteApps", "tabInstall", "installCfw" })
            {
                var t = tile(key);
                var middle = t.PointToScreen(new Point(t.ActualWidth / 2, t.ActualHeight / 2));
                SetCursorPos((int)middle.X, (int)middle.Y);
                settle();
                mouse_event(2, 0, 0, 0, IntPtr.Zero);
                mouse_event(4, 0, 0, 0, IntPtr.Zero);
                settle();
                if (key == "language") { keybd_event(0x1b, 0, 0, IntPtr.Zero); keybd_event(0x1b, 0, 2, IntPtr.Zero); settle(); continue; }
                t = tile(key);
                Check(t.IsKeyboardFocused, key + " was not clicked");
                Check(!t.Marked, key + " is marked after a click");
            }
            keybd_event(9, 0, 0, IntPtr.Zero);
            keybd_event(9, 0, 2, IntPtr.Zero);
            settle();
            Check(MainWindow.Find<Tile>(w.Surface).Count(t => t.Marked) == 1, "the Tab key shows no mark");

            SetWindowPos(window, IntPtr.Zero, 0, 0, 300, 200, 0x16);
            settle();
            var small = box();
            Console.WriteLine("        smallest " + small);
            Check(Math.Abs(small.Right - small.Left - w.MinWidth) <= 1 && Math.Abs(small.Bottom - small.Top - w.MinHeight) <= 1, "smallest size: " + small);
            Check(Math.Abs(w.Surface.ActualWidth - w.MinWidth) <= 1, "the page is " + w.Surface.ActualWidth + " wide");

            w.WindowState = WindowState.Maximized;
            settle();
            var large = box();
            var area = SystemParameters.WorkArea;
            Console.WriteLine("        maximized " + large);
            var page = (FrameworkElement)w.Layer.Children[0];
            Point from = page.PointToScreen(new Point(0, 0)), to = page.PointToScreen(new Point(page.ActualWidth, page.ActualHeight));
            Check(Math.Abs(from.X - area.Left) <= 1 && Math.Abs(from.Y - area.Top) <= 1 && Math.Abs(to.X - area.Right) <= 1 && Math.Abs(to.Y - area.Bottom) <= 1, "maximized page: " + from + " to " + to);
            Check(hit((int)area.Right - 24, (int)area.Top + 20) == 1, "close button of the maximized window");
            w.WindowState = WindowState.Normal;
            settle();
            Check(box().ToString() == small.ToString(), "restored: " + box());
            w.Close();
        }

        /// <param name="whole">The page has to fit without scrolling.</param>
        private static void Look_(MainWindow w, string id, bool whole, List<string> problems)
        {
            if (whole && w.Pages.ScrollableHeight > 0) problems.Add($"{id}: page is {w.Pages.ScrollableHeight:0} too high");
            foreach (var t in MainWindow.Find<TextBlock>(w.Surface))
            {
                if (t.TextWrapping != TextWrapping.NoWrap) continue;
                var width = t.ActualWidth;
                var free = new FormattedText(new System.Windows.Documents.TextRange(t.ContentStart, t.ContentEnd).Text, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    new Typeface(Look.Font, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), t.FontSize, Brushes.Black, 1).WidthIncludingTrailingWhitespace;
                if (free > width + 1.5) problems.Add($"{id}: \"{t.Text}\" needs {free:0}, has {width:0}");
            }
            var font = new Typeface(Look.Font, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
            if (!font.TryGetGlyphTypeface(out var glyphs) || !glyphs.FamilyNames.Values.Any(n => n.StartsWith("Montserrat"))) problems.Add(id + ": the font is missing");
        }
    }
}
