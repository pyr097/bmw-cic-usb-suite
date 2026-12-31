using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace CicUsbSuite
{
    /// <summary>The parts of WebView2 that are inside the exe, so that the user still gets one file.</summary>
    internal static class Parts
    {
        private static readonly Dictionary<string, Assembly> Loaded = new Dictionary<string, Assembly>();

        /// <summary>Before anything that uses WebView2.</summary>
        public static void Register() => AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
        {
            var name = new AssemblyName(e.Name).Name;
            if (!name.StartsWith("Microsoft.Web.WebView2.", StringComparison.Ordinal)) return null;
            lock (Loaded)
            {
                if (!Loaded.TryGetValue(name, out var found)) Loaded[name] = found = Assembly.Load(Read(name + ".dll"));
                return found;
            }
        };

        private static byte[] Read(string name)
        {
            using (var from = typeof(Parts).Assembly.GetManifestResourceStream(name))
            using (var to = new MemoryStream()) { from.CopyTo(to); return to.ToArray(); }
        }

        /// <summary>The loader is not .NET code, so Windows needs it as a file. The folder it is in.</summary>
        public static string Loader()
        {
            var kind = RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "arm64" : "x64";
            var folder = Path.Combine(Program.Folder, "loader", kind);
            var file = Path.Combine(folder, "WebView2Loader.dll");
            var data = Read("WebView2Loader." + kind + ".dll");
            if (!File.Exists(file) || !File.ReadAllBytes(file).SequenceEqual(data))
            {
                Directory.CreateDirectory(folder);
                File.WriteAllBytes(file, data);
            }
            return folder;
        }
    }

    /// <summary>The files of the web editor of Live Monitor. The website lists them after every change; the last ones stay for use without internet.</summary>
    internal static class Site
    {
        public const string Address = "https://pyr097.github.io/cic-live-monitor/";
        private const string List = "app.json";
        public static string Folder => Path.Combine(Program.Folder, "editor");

        [DataContract] internal sealed class Listed { [DataMember(Name = "files")] public Entry[] Files; }
        [DataContract] internal sealed class Entry
        {
            [DataMember(Name = "path")] public string Path;
            [DataMember(Name = "size")] public long Size;
            [DataMember(Name = "sha256")] public string Sha256;
        }

        internal static Entry[] Parse(byte[] json)
        {
            Entry[] files;
            using (var s = new MemoryStream(json)) files = ((Listed)new DataContractJsonSerializer(typeof(Listed)).ReadObject(s)).Files;
            if (files == null || files.Length == 0 || files.Length > 200 || !files.Any(f => f.Path == "editor.html")) throw new InvalidDataException(List);
            foreach (var f in files)
                if (string.IsNullOrEmpty(f.Path) || f.Sha256 == null || f.Size > 20000000 || f.Path.Any(c => !(c < 128 && char.IsLetterOrDigit(c)) && "/._-".IndexOf(c) < 0) || f.Path.Split('/').Any(p => p.Trim('.') == ""))
                    throw new InvalidDataException(f.Path);
            return files;
        }

        private static string Full(string folder, string path) => Path.Combine(folder, path.Replace('/', Path.DirectorySeparatorChar));
        private static bool Good(string file, Entry e) => File.Exists(file) && new FileInfo(file).Length == e.Size && GitHub.Sha256(file) == e.Sha256;

        /// <summary>The newest editor, or the last one when there is no internet.</summary>
        public static async Task<string> Update(CancellationToken stop)
        {
            var fresh = Folder + ".new";
            try
            {
                using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(40) })
                {
                    byte[] json;
                    using (var limit = CancellationTokenSource.CreateLinkedTokenSource(stop))
                    {
                        limit.CancelAfter(Directory.Exists(Folder) ? 6000 : 20000);
                        using (var answer = await http.GetAsync(Address + List + "?" + DateTime.UtcNow.Ticks, limit.Token).ConfigureAwait(false))
                            json = await answer.EnsureSuccessStatusCode().Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                    }
                    var files = Parse(json);
                    var changed = files.Where(f => !Good(Full(Folder, f.Path), f)).ToList();
                    if (changed.Count > 0)
                    {
                        if (Directory.Exists(fresh)) Directory.Delete(fresh, true);
                        foreach (var f in changed)
                        {
                            using (var answer = await http.GetAsync(Address + f.Path + "?" + f.Sha256.Substring(0, 12), stop).ConfigureAwait(false))
                            {
                                var data = await answer.EnsureSuccessStatusCode().Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                                Directory.CreateDirectory(Path.GetDirectoryName(Full(fresh, f.Path)));
                                File.WriteAllBytes(Full(fresh, f.Path), data);
                            }
                            if (!Good(Full(fresh, f.Path), f)) throw new InvalidDataException(f.Path);
                        }
                        // Everything is here and right: now it takes the place of the old one.
                        foreach (var f in changed)
                        {
                            Directory.CreateDirectory(Path.GetDirectoryName(Full(Folder, f.Path)));
                            File.Copy(Full(fresh, f.Path), Full(Folder, f.Path), true);
                        }
                        Directory.Delete(fresh, true);
                    }
                    File.WriteAllBytes(Path.Combine(Folder, List), json);
                }
            }
            catch (Exception e) when (!stop.IsCancellationRequested && (e is HttpRequestException || e is OperationCanceledException || e is IOException || e is InvalidDataException || e is SerializationException || e is UnauthorizedAccessException)) { }
            stop.ThrowIfCancellationRequested();
            return Whole() ? Folder : null;
        }

        private static bool Whole()
        {
            var list = Path.Combine(Folder, List);
            try { return File.Exists(list) && Parse(File.ReadAllBytes(list)).All(f => Good(Full(Folder, f.Path), f)); }
            catch (Exception e) when (e is IOException || e is InvalidDataException || e is SerializationException) { return false; }
        }
    }

    /// <summary>What the user has made in the editor. Kept on the PC, and put on the stick with Live Monitor.</summary>
    internal sealed class Screens
    {
        public string Text = "", Names = "";
        private static string File_ => Path.Combine(Program.Folder, "screens.txt");
        /// <summary>Where Live Monitor looks for them: Settings, Import screens from USB.</summary>
        public const string OnStick = "CFW_DATA/n57-monitor/screens.txt";

        public static Screens Load()
        {
            try { if (File.Exists(File_)) return Of(File.ReadAllText(File_, Encoding.UTF8)); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return new Screens();
        }

        public static Screens Of(string text)
        {
            var names = text.Split('\n').Select(l => l.Trim()).Where(l => l.StartsWith("page \"", StringComparison.Ordinal) && l.EndsWith("\"")).Select(l => l.Substring(6, l.Length - 7))
                .Concat(text.Split('\n').Select(l => l.Trim()).Where(l => l.StartsWith("stock ", StringComparison.Ordinal)).Select(l => char.ToUpperInvariant(l[6]) + l.Substring(7)));
            return new Screens { Text = text, Names = string.Join(", ", names) };
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Program.Folder);
                if (Text == "") File.Delete(File_);
                else File.WriteAllText(File_, Text, new UTF8Encoding(false));
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        public void Write(string root)
        {
            var file = Path.Combine(root, OnStick.Replace('/', Path.DirectorySeparatorChar));
            var data = new UTF8Encoding(false).GetBytes(Text);
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                using (var to = new FileStream(file, FileMode.Create, FileAccess.Write)) { to.Write(data, 0, data.Length); to.Flush(true); }
                using (var sha = System.Security.Cryptography.SHA256.Create())
                    if (!Raw.Sha256(file).SequenceEqual(sha.ComputeHash(data))) throw new SuiteException("The stick did not keep the files correctly. Try another stick.");
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                throw new SuiteException("The stick cannot be written. Is it still inserted, or write protected?", e);
            }
        }
    }

    /// <summary>The web editor of Live Monitor in the window of the app.</summary>
    internal sealed class Editor : Border, IDisposable
    {
        public enum State { Off, Opening, Ready, NoWebView, NoInternet, Broken }

        [DataContract] private sealed class Message
        {
            [DataMember(Name = "type")] public string Type { get; set; }
            [DataMember(Name = "text")] public string Text { get; set; }
            [DataMember(Name = "some")] public bool Some { get; set; }
        }

        private const string Host = "editor.usb-suite.example"; // a name that never exists on the internet
        public static string Data => Path.Combine(Program.Folder, "browser");
        private static uint process; // of the browser that was opened last
        private WebView2 Web;
        private TaskCompletionSource<string> asked;
        private string language;

        public State Now { get; internal set; }
        /// <summary>There is something to save, although it may still need a correction.</summary>
        public bool Some { get; internal set; }
        /// <summary>The state changed, or what the user is making: its text, null when nothing about it is new.</summary>
        public event Action<string> Changed;

        private void Set(State now) { Now = now; Changed?.Invoke(null); }

        public async Task Open(string lang, CancellationToken stop)
        {
            if (Now == State.Opening || Now == State.Ready) return;
            Set(State.Opening);
            try
            {
                CoreWebView2Environment.SetLoaderDllFolderPath(Parts.Loader());
                CoreWebView2Environment.GetAvailableBrowserVersionString();
                var folder = await Task.Run(() => Site.Update(stop));
                if (folder == null) { Set(State.NoInternet); return; }
                var environment = await CoreWebView2Environment.CreateAsync(null, Data);
                Close();
                Web = new WebView2 { DefaultBackgroundColor = Color.FromArgb(7, 17, 25) };
                Child = Web;
                await Web.EnsureCoreWebView2Async(environment);
                stop.ThrowIfCancellationRequested();
                var core = Web.CoreWebView2;
                process = core.BrowserProcessId;
                core.Settings.AreDevToolsEnabled = core.Settings.AreDefaultContextMenusEnabled = core.Settings.IsStatusBarEnabled = core.Settings.IsZoomControlEnabled =
                    core.Settings.AreBrowserAcceleratorKeysEnabled = core.Settings.IsPasswordAutosaveEnabled = core.Settings.IsGeneralAutofillEnabled = false;
                core.SetVirtualHostNameToFolderMapping(Host, folder, CoreWebView2HostResourceAccessKind.DenyCors);
                core.NavigationStarting += (s, e) => { if (!e.Uri.StartsWith("https://" + Host + "/", StringComparison.Ordinal)) e.Cancel = true; };
                core.NewWindowRequested += (s, e) => { e.Handled = true; if (e.Uri.StartsWith("https://", StringComparison.Ordinal)) Look.Open(e.Uri); };
                core.PermissionRequested += (s, e) => e.State = CoreWebView2PermissionState.Deny;
                core.ProcessFailed += (s, e) => { if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.BrowserProcessExited || e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited) Dispatcher.BeginInvoke(new Action(() => { Close(); Set(State.Broken); })); };
                core.WebMessageReceived += (s, e) => Take(e.WebMessageAsJson);
                language = lang;
                core.Navigate("https://" + Host + "/editor.html?app&lang=" + lang);
                // A page that is not shown rests, so only the time in view counts.
                for (var left = 30; left > 0 && Now == State.Opening;)
                {
                    await Task.Delay(1000, stop);
                    if (IsVisible) left--;
                }
                if (Now == State.Opening) { Close(); Set(State.Broken); }
            }
            catch (WebView2RuntimeNotFoundException) { Set(State.NoWebView); }
            catch (OperationCanceledException) { }
            catch (Exception e) when (e is COMException || e is IOException || e is UnauthorizedAccessException || e is InvalidOperationException || e is ArgumentException || e is DllNotFoundException) { Close(); Set(State.Broken); }
        }

        private void Take(string json)
        {
            Message m;
            using (var s = new MemoryStream(Encoding.UTF8.GetBytes(json))) m = (Message)new DataContractJsonSerializer(typeof(Message)).ReadObject(s);
            if (m.Type == "ready") Set(State.Ready);
            else if (m.Type == "file") asked?.TrySetResult(m.Text ?? "");
            else if (m.Type == "state")
            {
                Some = m.Some;
                // While something is missing the last complete version stays. Without anything there is nothing to keep.
                Changed?.Invoke(!m.Some ? "" : string.IsNullOrEmpty(m.Text) ? null : m.Text);
            }
        }

        /// <summary>The finished file. Empty when the editor shows the user what is still missing.</summary>
        public Task<string> Finished()
        {
            asked?.TrySetResult("");
            asked = new TaskCompletionSource<string>();
            Web.CoreWebView2.PostWebMessageAsJson("{\"type\":\"give\"}");
            return asked.Task;
        }

        public void Speak(string lang)
        {
            if (Now != State.Ready || Web == null || lang == language) return;
            language = lang;
            Web.CoreWebView2.PostWebMessageAsJson("{\"type\":\"language\",\"lang\":\"" + lang + "\"}");
        }

        /// <summary>For the tests: runs a script in the page.</summary>
        internal Task<string> Run(string script) => Web.CoreWebView2.ExecuteScriptAsync(script);

        private void Close()
        {
            Child = null;
            Web?.Dispose();
            Web = null;
        }

        public void Dispose() { Close(); Now = State.Off; }

        /// <summary>WebView2 fills its folder with things it can make again. Only what the web editor remembers stays.</summary>
        internal static void Tidy(string data)
        {
            var root = Path.Combine(data, "EBWebView");
            var profile = Path.Combine(root, "Default");
            if (!Directory.Exists(root)) return;
            try
            {
                // It still saves for a moment after the window is gone.
                if (process != 0)
                    using (var browser = System.Diagnostics.Process.GetProcessById((int)process))
                        if (!browser.WaitForExit(5000)) return;
            }
            catch (ArgumentException) { } // it has ended
            catch (InvalidOperationException) { }
            foreach (var item in Directory.GetFileSystemEntries(root).Concat(Directory.Exists(profile) ? Directory.GetFileSystemEntries(profile) : new string[0]))
            {
                if (item == profile || Stays.Contains(Path.GetFileName(item))) continue;
                try { if (Directory.Exists(item)) Directory.Delete(item, true); else File.Delete(item); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
        private static readonly string[] Stays = { "Local State", "Preferences", "Secure Preferences", "Local Storage" };
    }
}
