using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace CicUsbSuite
{
    /// <summary>A ZIP of one of the releases, and what of it belongs on a stick.</summary>
    internal sealed class Product
    {
        public string Name, Repo;
        public Regex File;
        /// <summary>The only paths that are copied: whole files, folders ending in a slash, or the start of a name and a star.</summary>
        public string[] Paths;
        /// <summary>Without these the ZIP is not the right one.</summary>
        public string[] Needs;

        private static Regex Zip(string pattern) => new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static readonly Product Cfw = new Product
        {
            Name = "CFW", Repo = "cic-plugin-framework", File = Zip(@"^CFW-.*-usb\.zip$"),
            Paths = new[] { "copie_scr.sh", "README.txt", "CFW/" },
            Needs = new[] { "copie_scr.sh", "CFW/cfwtool", "CFW/runtime.so" }
        };
        public static readonly Product Monitor = new Product
        {
            Name = "Live Monitor", Repo = "cic-live-monitor", File = Zip(@"^Monitor-.*-plugin\.zip$"),
            // Diagnostics and Service come in the same ZIP from 0.9.7 Release 11 on.
            Paths = new[] { "plugins/n57-monitor/", "plugins/n57-diagnostics/", "plugins/n57-service/" }, Needs = new[] { "plugins/n57-monitor/plugin.ini" }
        };
        public static readonly Product XDrive = new Product
        {
            Name = "xDrive", Repo = "cic-xdrive", File = Zip(@"^xDrive-\d.*\d\.zip$"),
            Paths = new[] { "plugins/cic-xdrive/" }, Needs = new[] { "plugins/cic-xdrive/plugin.ini" }
        };
        public static readonly Product Uninstaller = new Product
        {
            Name = "CFW", Repo = "cic-plugin-framework", File = Zip(@"^CFW-Uninstaller.*\.zip$"),
            Paths = new[] { "copie_scr.sh", "README.txt", "CFW/" },
            Needs = new[] { "copie_scr.sh", "CFW/cfwtool", "CFW/uninstall" }
        };

        /// <summary>Texts in the root of the Android Auto ZIP: licenses, and the source of its GPL part.</summary>
        internal static readonly string[] AutoTexts = { "AAPLUGIN-*", "AAWIFI-*", "MBEDTLS-*", "LICENCE.*" };

        public static readonly Product AndroidAuto = new Product
        {
            Name = "Android Auto", Repo = "bmw-cic-androidauto", File = Zip(@"^AAPlugin-\d.*\.zip$"),
            Paths = new[] { "copie_scr.sh", "AAP/", "AAHU.CRT", "AAHU.KEY" }.Concat(AutoTexts).ToArray(),
            Needs = new[] { "copie_scr.sh", "AAP/AAPlugin.so", "AAP/libcicaa.so", "AAP/cicaalive" }
        };
        /// <summary>Copies the logs to the stick before it removes Android Auto.</summary>
        public static readonly Product AutoUninstaller = new Product
        {
            Name = "Android Auto", Repo = "bmw-cic-androidauto", File = Zip(@"^AAPlugin-Uninstaller-.*\.zip$"),
            Paths = new[] { "copie_scr.sh", "AAPUNINST/" }, Needs = new[] { "copie_scr.sh", "AAPUNINST/README.txt" }
        };
        /// <summary>Deletes the logs too.</summary>
        public static readonly Product AutoFullUninstaller = new Product
        {
            Name = "Android Auto", Repo = "bmw-cic-androidauto", File = Zip(@"^AAPlugin-Full-Uninstaller-.*\.zip$"),
            Paths = new[] { "copie_scr.sh", "AAPUNINST/" }, Needs = new[] { "copie_scr.sh", "AAPUNINST/README.txt" }
        };

        public static readonly Product CarPlay = new Product
        {
            Name = "CarPlay", Repo = "bmw-cic-mmi", File = Zip(@"^cic_cpl-\d.*\.zip$"),
            Paths = new[] { "copie_scr.sh", "VERSION", "CPL/", "CPLSET/", "ICONS/", "MFI/", "LICENSE", "NOTICE", "AAPLUGIN-*", "LICENCE.*" },
            Needs = new[] { "copie_scr.sh", "CPL/install.sh", "CPL/dspload", "CPL/CPPlugin.so", "CPL/libcicplay.so" }
        };
        /// <summary>Copies the logs to the stick before it removes CarPlay.</summary>
        public static readonly Product CarPlayUninstaller = new Product
        {
            Name = "CarPlay", Repo = "bmw-cic-mmi", File = Zip(@"^cic_cpl-recovery\.zip$"),
            Paths = new[] { "copie_scr.sh", "CPL/", "LICENSE", "AAPLUGIN-*" }, Needs = new[] { "copie_scr.sh", "CPL/cplsplash" }
        };
    }

    /// <summary>What a stick is for. Never two at once: the car runs only one installer.</summary>
    internal enum Project { Cfw, AndroidAuto, CarPlay }

    /// <summary>Puts the releases on a stick. Everything else on the stick is left alone.</summary>
    internal static class Stick
    {
        /// <summary>The CIC runs this file, so it is removed first and written last: an unfinished stick does nothing.</summary>
        private const string Start = "copie_scr.sh";
        private const string DeleteApps = "CFW/uninstall_apps";
        private const string Connector = "CFW/connector.txt";
        private const string Readme = "README.txt";

        internal sealed class Item
        {
            public string Path, Zip, Entry;
            public long Size;
            public byte[] Hash;
        }

        /// <summary>The files of the ZIPs that go on the stick. Throws when a ZIP is not the expected one.</summary>
        public static List<Item> Plan(IEnumerable<KeyValuePair<Product, string>> zips)
        {
            var items = new Dictionary<string, Item>(StringComparer.OrdinalIgnoreCase);
            foreach (var pair in zips)
            {
                var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    using (var zip = ZipFile(pair.Value))
                        foreach (var entry in zip.Entries)
                        {
                            var path = entry.FullName.Replace('\\', '/');
                            if (path.EndsWith("/") || !pair.Key.Paths.Any(p => Belongs(path, p))) continue;
                            if (path.Split('/').Any(part => part.Length == 0 || part == "." || part == ".." || part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0))
                                throw new InvalidDataException(path);
                            found.Add(path);
                            items[path] = new Item { Path = path, Zip = pair.Value, Entry = entry.FullName, Size = entry.Length };
                        }
                }
                catch (InvalidDataException e) { throw new SuiteException("The download is damaged. Try again.", e); }
                if (!pair.Key.Needs.All(found.Contains)) throw new SuiteException("The release on GitHub is not complete.");
            }
            return items.Values.OrderBy(i => i.Path, StringComparer.Ordinal).ToList();
        }

        private static ZipArchive ZipFile(string path)
        {
            var file = File.OpenRead(path);
            try { return new ZipArchive(file, ZipArchiveMode.Read); }
            catch { file.Dispose(); throw; }
        }

        private static bool Belongs(string path, string rule) => rule.EndsWith("/")
            ? path.StartsWith(rule, StringComparison.OrdinalIgnoreCase)
            : rule.EndsWith("*") ? path.IndexOf('/') < 0 && path.StartsWith(rule.TrimEnd('*'), StringComparison.OrdinalIgnoreCase)
            : path.Equals(rule, StringComparison.OrdinalIgnoreCase);

        /// <param name="root">Root of the stick.</param>
        /// <param name="uninstall">The stick removes CFW.</param>
        /// <param name="deleteApps">With uninstall: also the apps, their data and logs.</param>
        /// <param name="progress">Item, bytes done, bytes in all, and true while comparing.</param>
        public static void Write(string root, List<Item> items, bool uninstall, bool deleteApps, Action<Item, long, long, bool> progress, CancellationToken stop)
        {
            var total = items.Sum(i => i.Size);
            var old = Ours(root).Sum(f => new FileInfo(f).Length);
            // Every file fills whole clusters; FAT32 has at most 64 KiB in one.
            var need = items.Sum(i => i.Size + 64 * 1024);
            if (Free(root) + old < need) throw new SuiteException("There is not enough space on the stick.");
            stop.ThrowIfCancellationRequested();

            var connector = Read(root, Connector);
            var foreignReadme = File.Exists(Full(root, Readme)) && !OurReadme(root);
            Clear(root);

            var files = items.Where(i => !(foreignReadme && Same(i.Path, Readme)) && !Same(i.Path, DeleteApps)).ToList();
            var start = files.Single(i => Same(i.Path, Start));
            files.Remove(start);

            KeepCertificate(root, files);

            long done = 0;
            foreach (var group in files.GroupBy(i => i.Zip))
                using (var zip = ZipFile(group.Key))
                    foreach (var item in group)
                    {
                        progress(item, done, total, false);
                        Copy(zip, item, Full(root, item.Path));
                        done += item.Size;
                    }
            // Files the user can add by hand to an install stick; the plugin id has to survive an update of the stick.
            if (!uninstall && connector != null && items.Any(i => Belongs(i.Path, "CFW/"))) Put(Full(root, Connector), connector);
            if (uninstall && deleteApps && items.Any(i => Belongs(i.Path, "CFW/"))) Put(Full(root, DeleteApps), new byte[0]);

            done = 0;
            foreach (var item in files)
            {
                progress(item, done, total, true);
                Compare(root, item);
                done += item.Size;
            }
            using (var zip = ZipFile(start.Zip)) Copy(zip, start, Full(root, start.Path));
            Compare(root, start);
            progress(start, total, total, true);
        }

        /// <summary>A certificate of the user makes room for the one of the release, but is not lost.</summary>
        private static void KeepCertificate(string root, List<Item> files)
        {
            foreach (var item in files.Where(i => Same(i.Path, "AAHU.CRT") || Same(i.Path, "AAHU.KEY")))
            {
                var file = Full(root, item.Path);
                if (!File.Exists(file)) continue;
                using (var zip = ZipFile(item.Zip))
                using (var from = zip.GetEntry(item.Entry).Open())
                using (var bytes = new MemoryStream())
                {
                    from.CopyTo(bytes);
                    if (bytes.ToArray().SequenceEqual(File.ReadAllBytes(file))) continue;
                }
                var old = file + ".old";
                for (var n = 2; File.Exists(old); n++) old = file + ".old" + n;
                File.Move(file, old);
            }
        }

        private static bool Same(string a, string b) => a.Equals(b, StringComparison.OrdinalIgnoreCase);

        private static string Full(string root, string path) => Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar));

        private static long Free(string root)
        {
            try { return new DriveInfo(Path.GetPathRoot(Path.GetFullPath(root))).AvailableFreeSpace; }
            catch (IOException e) { throw new SuiteException("The stick cannot be written. Is it still inserted, or write protected?", e); }
        }

        private static byte[] Read(string root, string path) => File.Exists(Full(root, path)) ? File.ReadAllBytes(Full(root, path)) : null;

        private static bool OurReadme(string root)
        {
            using (var reader = new StreamReader(Full(root, Readme), Encoding.ASCII)) return (reader.ReadLine() ?? "").StartsWith("CFW ", StringComparison.Ordinal);
        }

        /// <summary>What an earlier stick maker or ZIP left: the installer, CFW and its two apps, Android Auto. Logs, backups and settings are not in here.</summary>
        private static IEnumerable<string> Ours(string root)
        {
            foreach (var name in new[] { Start, Readme })
                if (File.Exists(Full(root, name)) && (name != Readme || OurReadme(root))) yield return Full(root, name);
            foreach (var file in Directory.EnumerateFiles(root))
                if (Product.AutoTexts.Any(rule => Belongs(Path.GetFileName(file), rule))) yield return file;
            foreach (var name in Folders)
                if (Directory.Exists(Full(root, name)))
                    foreach (var file in Directory.EnumerateFiles(Full(root, name), "*", SearchOption.AllDirectories)) yield return file;
        }

        private static readonly string[] Folders = { "CFW", "plugins/n57-monitor", "plugins/n57-diagnostics", "plugins/n57-service", "plugins/cic-xdrive", "AAP", "AAPUNINST", "CPL", "CPLSET", "ICONS", "MFI" };

        private static void Clear(string root)
        {
            foreach (var file in Ours(root).ToList())
            {
                File.SetAttributes(file, FileAttributes.Normal);
                File.Delete(file);
            }
            foreach (var name in Folders)
                if (Directory.Exists(Full(root, name))) Directory.Delete(Full(root, name), true);
        }

        private static void Copy(ZipArchive zip, Item item, string to)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(to));
            try
            {
                using (var sha = SHA256.Create())
                using (var from = zip.GetEntry(item.Entry).Open())
                using (var file = new FileStream(to, FileMode.Create, FileAccess.Write, FileShare.None, 64 * 1024))
                {
                    var buffer = new byte[64 * 1024];
                    int n;
                    while ((n = from.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        file.Write(buffer, 0, n);
                        sha.TransformBlock(buffer, 0, n, null, 0);
                    }
                    sha.TransformFinalBlock(buffer, 0, 0);
                    item.Hash = sha.Hash;
                    file.Flush(true);
                }
            }
            catch (InvalidDataException e) { throw new SuiteException("The download is damaged. Try again.", e); }
        }

        private static void Put(string file, byte[] data)
        {
            using (var f = new FileStream(file, FileMode.Create, FileAccess.Write))
            {
                f.Write(data, 0, data.Length);
                f.Flush(true);
            }
        }

        private static void Compare(string root, Item item)
        {
            if (!Raw.Sha256(Full(root, item.Path)).SequenceEqual(item.Hash))
                throw new SuiteException("The stick did not keep the files correctly. Try another stick.");
        }
    }
}
