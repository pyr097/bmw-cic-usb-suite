using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace CicUsbSuite
{
    internal static class Program
    {
        public static readonly string Folder =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BMW CIC USB Suite");

        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Length > 0 && args[0] == Format.Command) return Format.FromArguments(args);
            Parts.Register();
            return Show(args);
        }

        /// <summary>Apart from Main, because .NET looks for the parts of a method before it runs.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int Show(string[] args)
        {
            // After an update the earlier process may need a moment to end.
            var wait = args.Length > 0 && args[0] == Updater.Restarted ? TimeSpan.FromSeconds(10) : TimeSpan.Zero;
            using (var single = new Mutex(false, @"Local\BMW-CIC-USB-Suite"))
            {
                bool mine;
                try { mine = single.WaitOne(wait); }
                catch (AbandonedMutexException) { mine = true; }
                Lang.Load();
                if (!mine)
                {
                    MessageBox.Show(Lang.T("The app is already open."), MainWindow.Name_, MessageBoxButton.OK, MessageBoxImage.Information);
                    return 0;
                }
                Updater.CleanUp();
                new Application().Run(new MainWindow());
                Updater.Tidy(MainWindow.Downloads, Keep.On, 10);
                Editor.Tidy(Editor.Data);
                single.ReleaseMutex();
            }
            return 0;
        }
    }

    /// <summary>Replaces the exe with the one of the latest release.</summary>
    internal static class Updater
    {
        public const string Restarted = "--updated";
        public const string Repo = "bmw-cic-usb-suite";
        public static readonly Regex File_ = new Regex(@"^BMW-CIC-USB-Suite.*\.exe$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static Version Current
        {
            get { var v = Assembly.GetExecutingAssembly().GetName().Version; return new Version(v.Major, v.Minor, v.Build); }
        }

        private static string Exe => Process.GetCurrentProcess().MainModule.FileName;
        private static string Old => Exe + ".old";

        /// <summary>The newer release, or null when this is the latest version.</summary>
        public static async Task<Release> Check(GitHub hub, CancellationToken stop)
        {
            var release = await hub.Latest(Repo, false, stop);
            return IsNewer(release.Version, Current) ? release : null;
        }

        internal static bool IsNewer(Version there, Version here) =>
            new Version(there.Major, there.Minor, Math.Max(there.Build, 0)) > here;

        public static Task<string> Download(GitHub hub, Release release, Action<long, long> received, CancellationToken stop)
        {
            var asset = release.Find(File_);
            // An exe is only run when GitHub gives its checksum.
            if (asset?.Sha256 == null) throw new SuiteException("The release on GitHub is not complete.");
            return hub.Get(asset, n => received(n, asset.Size), stop);
        }

        /// <summary>Windows lets a running exe be renamed, not overwritten.</summary>
        public static void Apply(string downloaded)
        {
            try
            {
                Swap(downloaded, Exe);
                Process.Start(new ProcessStartInfo(Exe, Restarted) { UseShellExecute = false });
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is System.ComponentModel.Win32Exception)
            {
                throw new SuiteException("The app cannot replace itself in this folder. Move it to another folder, such as Downloads, and try again.", e);
            }
        }

        internal static void Swap(string downloaded, string exe)
        {
            string next = exe + ".new", old = exe + ".old";
            File.Copy(downloaded, next, true);
            File.Delete(old);
            File.Move(exe, old);
            try { File.Move(next, exe); }
            catch { File.Move(old, exe); throw; }
        }

        public static void CleanUp()
        {
            // What an earlier run could not take away, for example because the PC was turned off.
            Tidy(MainWindow.Downloads, Keep.On, 1);
            var left = new[] { Old, Exe + ".new" }.Where(File.Exists).ToArray();
            if (left.Length > 0) Task.Run(() => { foreach (var file in left) Delete(file, 10, 500); });
        }

        /// <summary>Takes away the downloads. If the user keeps them, only those that were cut off and the exe of an update.</summary>
        internal static void Tidy(string downloads, bool keep, int tries)
        {
            if (!Directory.Exists(downloads)) return;
            foreach (var file in Directory.GetFiles(downloads))
                if (!keep || file.EndsWith(".part", StringComparison.OrdinalIgnoreCase) || File_.IsMatch(Path.GetFileName(file))) Delete(file, tries, 100);
            if (keep) return;
            try { Directory.Delete(downloads); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        /// <summary>A file that was in use a moment ago may need another try.</summary>
        private static void Delete(string file, int tries, int wait)
        {
            for (var i = 0; i < tries; i++)
            {
                try { File.Delete(file); return; }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                if (i < tries - 1) Thread.Sleep(wait);
            }
        }
    }
}
