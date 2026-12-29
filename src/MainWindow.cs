using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using static CicUsbSuite.Lang;
using static CicUsbSuite.Look;
using Path = System.IO.Path;

namespace CicUsbSuite
{
    internal enum Page { Language, Install, Uninstall, About, Working, Ready, Failed }
    internal enum Update { None, Checking, Latest, Loading, Restart, Failed }

    internal sealed class MainWindow : Window
    {
        public const string Name_ = "BMW CIC USB Suite by pyr097";
        internal const double W = 880, H = 800;

        private readonly GitHub hub = new GitHub(Path.Combine(Program.Folder, "downloads"));
        private readonly CancellationTokenSource stop = new CancellationTokenSource();
        private readonly DispatcherTimer plugged = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
        private double scale = 1;
        private bool writing;

        // What the pages show. The tests set these to draw every page.
        internal Page Now;
        internal bool Monitor = true, XDrive = true, DeleteApps = true, Auto, AutoRemove, AutoLogs = true, EraseOk, Uninstalling, Loading, Unreachable;
        internal readonly Dictionary<string, Release> Releases = new Dictionary<string, Release>();
        internal List<UsbDrive> Drives = new List<UsbDrive>();
        internal UsbDrive Drive;
        internal int Step;
        internal double Percent;
        internal string Doing = "", Problem = "", Detail = "";
        internal Update Up;
        internal Release Newer;
        internal string NewExe;

        internal readonly Grid Surface = new Grid { Width = W, Height = H, Background = Back };
        internal FrameworkElement Body;
        private Gauge gauge;
        private TextBlock doing;

        public MainWindow()
        {
            Title = Name_;
            Icon = BitmapFrame.Create(new Uri("pack://application:,,,/BMW-CIC-USB-Suite;component/app.ico"));
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.CanMinimize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = Back;
            FontFamily = Look.Font;
            UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
            // The whole window gets smaller on a small screen, instead of being cut off.
            var area = SystemParameters.WorkArea;
            scale = Math.Min(1, Math.Min((area.Width - 16) / W, (area.Height - 16) / H));
            Width = W * scale;
            Height = H * scale;
            Content = new Viewbox { Child = Surface, Stretch = Stretch.Uniform };
            TextElement.SetFontFamily(Surface, Look.Font);

            Now = Chosen ? Page.Install : Page.Language;
            Render();

            plugged.Tick += (s, e) => { plugged.Stop(); if (Now == Page.Install || Now == Page.Uninstall) FindDrives(); };
            Loaded += (s, e) => { FindDrives(); FindReleases(); };
            SourceInitialized += (s, e) => ((HwndSource)PresentationSource.FromVisual(this)).AddHook(Hook);
            Closing += (s, e) => { if (writing) e.Cancel = true; else stop.Cancel(); };
        }

        /// <summary>Windows tells when a stick is inserted or removed.</summary>
        private IntPtr Hook(IntPtr window, int message, IntPtr w, IntPtr l, ref bool handled)
        {
            const int deviceChange = 0x219;
            if (message == deviceChange) { plugged.Stop(); plugged.Start(); }
            return IntPtr.Zero;
        }

        // ---- Work -------------------------------------------------------------------------------------------------

        private async void FindDrives()
        {
            var found = await Task.Run(() => UsbDrive.All());
            var same = Drive == null ? null : found.FirstOrDefault(d => d.Root == Drive.Root && d.Serial == Drive.Serial && d.Size == Drive.Size && d.Format == Drive.Format);
            Drives = found;
            if (same == null) { EraseOk = false; Drive = found.FirstOrDefault(); }
            else Drive = same;
            if (Now == Page.Install || Now == Page.Uninstall) Render();
        }

        private async void FindReleases()
        {
            Loading = true;
            Unreachable = false;
            Render();
            foreach (var repo in new[] { Product.Cfw.Repo, Product.Monitor.Repo, Product.XDrive.Repo, Product.AndroidAuto.Repo })
            {
                try { Releases[repo] = await hub.Latest(repo, true, stop.Token); }
                catch (SuiteException) { Unreachable = true; }
                catch (Exception e) when (e is OperationCanceledException || e is IOException || e is UnauthorizedAccessException) { Unreachable = true; }
            }
            Loading = false;
            if (Now == Page.Install || Now == Page.Uninstall) Render();
        }

        private async void Make(bool uninstall)
        {
            var drive = Drive;
            var auto = uninstall ? AutoRemove : Auto;
            var products = new List<Product>();
            if (auto) products.Add(!uninstall ? Product.AndroidAuto : AutoLogs ? Product.AutoUninstaller : Product.AutoFullUninstaller);
            else products.Add(uninstall ? Product.Uninstaller : Product.Cfw);
            if (!uninstall && !auto && Monitor) products.Add(Product.Monitor);
            if (!uninstall && !auto && XDrive) products.Add(Product.XDrive);

            Uninstalling = uninstall;
            Now = Page.Working;
            lastStep = -1;
            Report(0, 0, T("Downloading {0}", products[0].Name));
            Render();
            try
            {
                var deleteApps = DeleteApps && !auto;
                var eraseOk = EraseOk;
                await Task.Run(() => Work(drive, products, uninstall, deleteApps, eraseOk));
                Now = Page.Ready;
            }
            catch (OperationCanceledException) { return; } // the window was closed
            catch (Exception e) { Fail(e); }
            finally { writing = false; }
            EraseOk = false;
            FindDrives();
            Render();
        }

        private async Task Work(UsbDrive drive, List<Product> products, bool uninstall, bool deleteApps, bool eraseOk)
        {
            var assets = new Dictionary<Product, Asset>();
            foreach (var product in products)
            {
                var release = await hub.Latest(product.Repo, true, stop.Token).ConfigureAwait(false);
                assets[product] = release.Find(product.File) ?? throw new SuiteException("The release on GitHub is not complete.");
                _ = Dispatcher.BeginInvoke(new Action(() => Releases[product.Repo] = release));
            }

            var zips = new List<KeyValuePair<Product, string>>();
            double all = assets.Values.Sum(a => a.Size), before = 0;
            foreach (var product in products)
            {
                var asset = assets[product];
                var start = before;
                Report(0, start / all, T("Downloading {0}", product.Name));
                var zip = await hub.Get(asset, n => Report(0, (start + n) / all, null), stop.Token).ConfigureAwait(false);
                hub.Forget(product.File, zip);
                zips.Add(new KeyValuePair<Product, string>(product, zip));
                before += asset.Size;
            }

            Report(1, 0, T("Checking the downloads"));
            var items = Stick.Plan(zips);
            var names = zips.ToDictionary(z => z.Value, z => z.Key.Name);

            if (!drive.StillThere()) throw new SuiteException("The stick was changed. Choose it again.");
            stop.Token.ThrowIfCancellationRequested();
            writing = true;
            if (!drive.Fat32)
            {
                if (!eraseOk) throw new SuiteException("The stick was changed. Choose it again.");
                Report(1, 0.5, T("Erasing the stick"));
                drive.Erase();
            }
            try
            {
                Stick.Write(drive.Root, items, uninstall, deleteApps, (item, done, total, comparing) =>
                    Report(comparing ? 3 : 2, (double)done / total, comparing ? T("Comparing with the originals") : T("Copying {0}", names[item.Zip])), CancellationToken.None);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                throw new SuiteException("The stick cannot be written. Is it still inserted, or write protected?", e);
            }
        }

        private static readonly double[] StepStart = { 0, 40, 45, 80, 100 };
        private int lastStep = -1;
        private double lastPercent;
        private string lastText;

        /// <summary>From any thread. Draws only what changed enough to see.</summary>
        private void Report(int step, double part, string text)
        {
            var percent = StepStart[step] + (StepStart[step + 1] - StepStart[step]) * Math.Max(0, Math.Min(1, part));
            if (step == lastStep && Math.Abs(percent - lastPercent) < 0.5 && (text == null || text == lastText)) return;
            lastStep = step;
            lastPercent = percent;
            lastText = text ?? lastText;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                var newStep = step != Step;
                Step = step;
                Percent = percent;
                if (text != null) Doing = text;
                if (Now != Page.Working) return;
                if (newStep) Render();
                if (doing != null) doing.Text = Doing;
                gauge?.BeginAnimation(Gauge.ValueProperty, new DoubleAnimation(Percent, TimeSpan.FromMilliseconds(180)));
            }));
        }

        private void Fail(Exception e)
        {
            Now = Page.Failed;
            Problem = e is SuiteException ? e.Message : "Something unexpected went wrong.";
            Detail = e is SuiteException ? e.InnerException?.Message ?? "" : e.Message;
        }

        /// <summary>One press looks for a newer release, downloads it and leaves only the restart to the user.</summary>
        private async void CheckForUpdate()
        {
            Up = Update.Checking;
            Problem = "";
            Render();
            try
            {
                Newer = await Updater.Check(hub, stop.Token);
                if (Newer == null) Up = Update.Latest;
                else
                {
                    Up = Update.Loading;
                    Percent = 0;
                    Render();
                    NewExe = await Updater.Download(hub, Newer, (n, all) =>
                    {
                        var percent = Math.Floor(100.0 * n / all);
                        Dispatcher.BeginInvoke(new Action(() =>
                        {
                            if (Up != Update.Loading || percent <= Percent) return;
                            Percent = percent;
                            if (Now == Page.About) Render();
                        }));
                    }, stop.Token);
                    Up = Update.Restart;
                }
            }
            catch (OperationCanceledException) { return; }
            catch (Exception e) { Up = Update.Failed; Problem = e is SuiteException ? e.Message : "Something unexpected went wrong."; }
            if (Now == Page.About) Render();
        }

        private void Restart()
        {
            try { Updater.Apply(NewExe); }
            catch (SuiteException e) { Up = Update.Failed; Problem = e.Message; Render(); return; }
            Close();
        }

        // ---- Pages ------------------------------------------------------------------------------------------------

        private void Go(Page page) { Now = page; Render(); }

        internal void Render()
        {
            var focused = (Keyboard.FocusedElement as Tile)?.Tag as string;
            gauge = null;
            doing = null;

            var page = new DockPanel { LastChildFill = true };
            var bar = TitleBar();
            DockPanel.SetDock(bar, Dock.Top);
            page.Children.Add(bar);
            if (Now != Page.Language)
            {
                var tabs = Tabs();
                DockPanel.SetDock(tabs, Dock.Top);
                page.Children.Add(tabs);
            }

            var bottom = Bottom();
            var inside = new DockPanel { Margin = new Thickness(44, 22, 44, 38) };
            if (bottom != null)
            {
                DockPanel.SetDock(bottom, Dock.Bottom);
                inside.Children.Add(bottom);
            }
            Body = Middle();
            Body.VerticalAlignment = VerticalAlignment.Top;
            inside.Children.Add(Body);
            page.Children.Add(inside);

            Surface.Children.Clear();
            Surface.Children.Add(new Border { BorderBrush = Edge, BorderThickness = new Thickness(1), Child = page });

            if (focused == null) return;
            Surface.UpdateLayout();
            Find<Tile>(Surface).FirstOrDefault(t => Equals(t.Tag, focused) && t.IsEnabled)?.Focus();
        }

        internal static IEnumerable<TKind> Find<TKind>(DependencyObject from) where TKind : DependencyObject
        {
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(from); i++)
            {
                var child = VisualTreeHelper.GetChild(from, i);
                if (child is TKind hit) yield return hit;
                foreach (var deeper in Find<TKind>(child)) yield return deeper;
            }
        }

        private FrameworkElement TitleBar()
        {
            var g = new Grid { Height = 40, Background = Back };
            var name = Say(Name_, 13, Muted);
            name.Margin = new Thickness(44, 0, 0, 0);
            g.Children.Add(name);
            g.Children.Add(new StackPanel
            {
                Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
                Children = { Corner("minimize", T("Minimize"), "M0,6 L12,6", () => WindowState = WindowState.Minimized), Corner("close", T("Close"), "M0,0 L12,12 M12,0 L0,12", Close) }
            });
            g.MouseLeftButtonDown += (s, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
            return g;
        }

        private static Tile Corner(string key, string name, string shape, Action press) =>
            new Tile(key, name, Shape(shape, 12, 12, Muted, 1.4), Tile.Kind.Tab, press, 40) { Width = 52, IsTabStop = false };

        private static UIElement Shape(string data, double width, double height, Brush colour, double line) => new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse(data), Stroke = colour, StrokeThickness = line, Width = width, Height = height,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
        };

        private FrameworkElement Tabs()
        {
            var open = Now == Page.About ? Page.About : Now == Page.Uninstall || (Now != Page.Install && Uninstalling) ? Page.Uninstall : Page.Install;
            var g = new UniformGrid { Rows = 1, Margin = new Thickness(38, 6, 38, 0) };
            foreach (var tab in new[] { Page.Install, Page.Uninstall, Page.About })
            {
                var name = T(tab.ToString());
                var label = Spaced(name, 16, tab == open ? Look.Text : Muted);
                label.HorizontalAlignment = HorizontalAlignment.Center;
                g.Children.Add(new Tile("tab" + tab, name, label, tab == open ? Tile.Kind.TabOpen : Tile.Kind.Tab,
                    Now == Page.Working ? null : (Action)(() => Go(tab)), 46) { Margin = new Thickness(6, 0, 6, 0) });
            }
            return g;
        }

        private FrameworkElement Middle()
        {
            switch (Now)
            {
                case Page.Language: return ChooseLanguage();
                case Page.Install: return Install();
                case Page.Uninstall: return Uninstall();
                case Page.About: return About();
                case Page.Working: return Working();
                case Page.Ready: return Ready();
                default: return Failed();
            }
        }

        private FrameworkElement Bottom()
        {
            switch (Now)
            {
                case Page.Language: return Tile.Button("continue", T("Continue"), Tile.Kind.Selected, () => { Save(); Go(Page.Install); });
                case Page.Install: return MakeButton(false);
                case Page.Uninstall: return MakeButton(true);
                case Page.About: return License();
                case Page.Ready: return Pair(Tile.Button("close2", T("Close"), Tile.Kind.Selected, Close), Tile.Button("again", T("Make another"), Tile.Kind.Plain, Start));
                case Page.Failed: return Pair(Tile.Button("retry", T("Try again"), Tile.Kind.Selected, Start), Tile.Button("about", T("Check for updates"), Tile.Kind.Plain, () => { Go(Page.About); CheckForUpdate(); }));
                default: return null;
            }
        }

        private void Start() { Go(Uninstalling ? Page.Uninstall : Page.Install); FindDrives(); FindReleases(); }

        private FrameworkElement ChooseLanguage()
        {
            var rows = Names.Select((name, i) => (UIElement)new Tile("language" + i, name, Say(name), i == Index ? Tile.Kind.Selected : Tile.Kind.Plain, () => { Lang.Show(i); Render(); })).ToArray();
            var left = (rows.Length + 1) / 2;
            return Down(0, Head("BMW CIC USB Suite", ""), Group(T("Language"), "", true), Pair(Down(10, rows.Take(left).ToArray()), Down(10, rows.Skip(left).ToArray())),
                new Border { Margin = new Thickness(0, 18, 0, 0), Child = Note(T("You can change it later in About.")) });
        }

        /// <summary>A stick is for CFW or for Android Auto, never both: the car runs only one installer.</summary>
        private UIElement Projects(string key, bool auto, Action<bool> pick) => Pair(
            new Tile(key + "Cfw", T("CFW and plugins"), Say(T("CFW and plugins")), auto ? Tile.Kind.Plain : Tile.Kind.Selected, () => { pick(false); Render(); }, 50),
            new Tile(key + "Auto", "Android Auto", Say("Android Auto"), auto ? Tile.Kind.Selected : Tile.Kind.Plain, () => { pick(true); Render(); }, 50));

        private string VersionOf(Product p) => Releases.TryGetValue(p.Repo, out var r) ? r.Label : Loading ? "..." : "-";

        private Tile App(Product p, string note, bool on, Action flip) => new Tile("app" + p.Name, p.Name + ", " + (on ? "on" : "off"),
            Sides(Named(p.Name, note), Across(16, Say(VersionOf(p), 17, Muted), Switch(on))), Tile.Kind.Plain, () => { flip(); Render(); });

        private string Status()
        {
            if (Loading && Releases.Count == 0) return T("Getting the versions...");
            if (Drive == null) return T("Insert a USB stick");
            if (!Drive.Fat32) return T("Wrong format");
            if (Unreachable) return T("No internet");
            return T(Releases.Values.Any(r => r.Offline) ? "No internet, using the saved copies" : "Ready");
        }

        private FrameworkElement Install() => Down(0,
            Head(T("Make a stick"), Status()),
            Group(T("Project"), "", true), Projects("install", Auto, on => Auto = on),
            Group(T("Apps")),
            Auto ? Down(14, Row(Say("Android Auto"), Say(VersionOf(Product.AndroidAuto), 17, Muted)),
                Note(T("Needs a CIC HIGH. Wireless is experimental and needs a TP-Link Archer T2UB Nano."))) :
            Down(10, Row(Say("CFW"), Say(VersionOf(Product.Cfw), 17, Muted)),
                App(Product.Monitor, "", Monitor, () => Monitor = !Monitor),
                App(Product.XDrive, T("only for cars with xDrive"), XDrive, () => XDrive = !XDrive)),
            StickRows());

        private FrameworkElement Uninstall() => Down(0,
            Head(T("Make an uninstall stick"), Status()),
            Group(T("Remove"), "", true), Projects("remove", AutoRemove, on => AutoRemove = on),
            Group(T("Uninstaller")),
            AutoRemove ? AutoUninstallers() : Down(14, Down(10, Row(Say("CFW"), Say(VersionOf(Product.Cfw), 17, Muted)),
                new Tile("deleteApps", T("Also delete apps, settings, data and logs") + ", " + (DeleteApps ? "on" : "off"),
                    Sides(Say(T("Also delete apps, settings, data and logs")), Switch(DeleteApps)), Tile.Kind.Plain, () => { DeleteApps = !DeleteApps; Render(); })),
                Note(T("When this is off, they stay in the car and come back if you install CFW again."))),
            StickRows());

        private UIElement AutoUninstallers()
        {
            Func<string, string, string, bool, Tile> one = (key, name, note, logs) => new Tile(key, name + ", " + note,
                Sides(Named(name, note), Say(VersionOf(Product.AndroidAuto), 17, Muted)), AutoLogs == logs ? Tile.Kind.Selected : Tile.Kind.Plain, () => { AutoLogs = logs; Render(); });
            return Down(14, Down(10, one("autoLogs", T("Uninstaller"), T("copies the logs to the stick"), true), one("autoFull", T("Full uninstaller"), T("deletes the logs"), false)),
                Note(T("Both remove Android Auto, its settings and its certificate from the car.")));
        }

        private UIElement StickRows()
        {
            var text = Drive?.ToString() ?? T("No USB stick found");
            Tile list = null;
            list = new Tile("stick", T("USB stick") + ", " + text, Sides(Say(text, 17, Drive == null ? Muted : Look.Text), Drives.Count > 1 ? Arrow() : null), Tile.Kind.Plain,
                Drives.Count > 1 ? () => Choose(list, Drives.Select(d => d.ToString()).ToArray(), Drives.IndexOf(Drive), i => { if (Drive != Drives[i]) EraseOk = false; Drive = Drives[i]; Render(); }) : (Action)null);
            var refresh = Tile.Button("refresh", T("Refresh"), Tile.Kind.Plain, () => { FindDrives(); FindReleases(); });

            UIElement erase = null;
            if (Drive != null && !Drive.Fat32)
            {
                var warning = T("The car needs FAT32. Erase everything on {0} and format it.", Drive.Letter);
                erase = new Tile("erase", warning + " " + (EraseOk ? "on" : "off"), Sides(Say(warning, 16), Switch(EraseOk)), Tile.Kind.Danger, () => { EraseOk = !EraseOk; Render(); });
            }
            return Down(0, Group(T("USB stick"), Drive != null && Drive.Fat32 ? T("Your other files stay on it") : ""), Down(12, Pair(list, refresh, 170), erase));
        }

        private static UIElement Arrow() => Shape("M0,0 L6,6 L12,0", 12, 7, Look.Text, 2);

        /// <summary>A list under the row, with rows like the page itself.</summary>
        private void Choose(Tile under, string[] names, int selected, Action<int> pick)
        {
            var popup = new Popup { PlacementTarget = under, Placement = PlacementMode.Bottom, StaysOpen = false, AllowsTransparency = true, VerticalOffset = 4 };
            var rows = names.Select((name, i) => (UIElement)new Tile("choice" + i, name, Say(name), i == selected ? Tile.Kind.Selected : Tile.Kind.Plain, () => { popup.IsOpen = false; pick(i); })).ToArray();
            var box = new Border
            {
                Background = Back, BorderBrush = Look.Focus, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Padding = new Thickness(6),
                Width = under.ActualWidth, Child = Down(6, rows), LayoutTransform = new ScaleTransform(scale, scale)
            };
            TextElement.SetFontFamily(box, Look.Font);
            box.PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) { popup.IsOpen = false; under.Focus(); e.Handled = true; } };
            KeyboardNavigation.SetDirectionalNavigation(box, KeyboardNavigationMode.Cycle);
            popup.Child = box;
            popup.Opened += (s, e) => Find<Tile>(box).ElementAtOrDefault(Math.Max(selected, 0))?.Focus();
            popup.IsOpen = true;
        }

        private FrameworkElement MakeButton(bool uninstall)
        {
            var erase = Drive != null && !Drive.Fat32;
            var can = Drive != null && (!erase || EraseOk);
            var text = erase ? "Erase and make stick" : uninstall ? "Make uninstall stick" : "Make stick";
            return Tile.Button("make", T(text), erase ? Tile.Kind.Danger : Tile.Kind.Selected, can ? () => Make(uninstall) : (Action)null, 52);
        }

        private FrameworkElement Working()
        {
            gauge = new Gauge { Value = Percent };
            doing = Say(Doing, 21, null, true);
            AutomationProperties.SetLiveSetting(doing, AutomationLiveSetting.Polite);
            var top = new Grid { Margin = new Thickness(0, 18, 0, 38) };
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            top.ColumnDefinitions.Add(new ColumnDefinition());
            top.Children.Add(new Viewbox { Width = 210, Height = 182, Child = gauge });
            var words = Down(8, doing, Say(T("Leave the stick in until this is finished."), 15, Muted, true));
            words.VerticalAlignment = VerticalAlignment.Center;
            words.Margin = new Thickness(40, 0, 0, 0);
            Grid.SetColumn(words, 1);
            top.Children.Add(words);

            var names = new[] { "Download the latest versions", "Check the downloads", "Copy to the stick", "Read back and compare" };
            var rows = names.Select((name, i) => (UIElement)Row(Say(T(name), 17, i <= Step ? Look.Text : Muted),
                Say(i < Step ? T("Done") : i == Step ? T("Working") : "", 17, i == Step ? Caption : Muted))).ToArray();
            return Down(0, Head(T(Uninstalling ? "Making the uninstall stick" : "Making the stick"), T("Working...")), top, Down(10, rows));
        }

        private FrameworkElement Ready()
        {
            string start = T("Turn on the ignition and wait until iDrive has fully started (2-3 minutes at most).");
            if (Uninstalling && AutoRemove)
                return Down(0, Head(T("Uninstall stick ready"), T("You can take it out")), Group(T("It removes"), "", true),
                    Row(Say(T(AutoLogs ? "Android Auto and its settings" : "Android Auto, its settings and the logs")), Say(T("Checked"), 17, Caption)),
                    Group(T("In the car")), Steps(start, T(AutoLogs ? "Insert the stick. It first saves the logs to the stick, then removes Android Auto. There is no progress screen."
                        : "Insert the stick. It removes Android Auto and deletes the logs. There is no progress screen."), T("Leave it in until the screen restarts by itself.")),
                    Group(T("Good to know")), Note(T("Keep this stick apart from the install stick, so that you do not remove Android Auto by mistake.")));
            if (Uninstalling)
                return Down(0, Head(T("Uninstall stick ready"), T("You can take it out")), Group(T("It removes"), "", true),
                    Row(Say(T(DeleteApps ? "CFW, the apps, their data and logs" : "CFW only, the apps and data stay")), Say(T("Checked"), 17, Caption)),
                    Group(T("In the car")), Steps(start, T("Insert the stick. It first saves the logs to the stick, then removes CFW."), T("Leave it in until the screen restarts by itself.")),
                    Group(T("Good to know")), Note(T("Keep this stick apart from the install stick, so that you do not remove CFW by mistake.")));

            string insert = T("Insert the stick. A progress screen appears."), leave = T("Leave it in until the screen restarts by itself. If everything was up to date, it does not restart.");
            if (Auto)
                return Down(0, Head(T("Stick ready"), T("You can take it out")), Group(T("On the stick"), "", true), Row(Say("Android Auto"), Say(T("Checked"), 17, Caption)),
                    Group(T("In the car")), Steps(start, insert, leave, T("Take the stick out and connect the phone with a cable. Open Multimedia > Android Auto and choose Connect.")),
                    Group(T("Good to know")), Down(8, Note(T("No Android Auto in the menu? The car needs REMOTE_HMI coded to active. This stick cannot change coding.")),
                        Note(T("Needs a CIC HIGH. Wireless is experimental and needs a TP-Link Archer T2UB Nano."))));

            var names = new List<string> { "CFW" };
            if (Monitor) names.Add("Live Monitor");
            if (XDrive) names.Add("xDrive");
            var what = names.Count == 1 ? names[0] : T("{0} and {1}", string.Join(", ", names.Take(names.Count - 1)), names.Last());
            return Down(0, Head(T("Stick ready"), T("You can take it out")), Group(T("On the stick"), "", true), Row(Say(what), Say(T("Checked"), 17, Caption)),
                Group(T("In the car")), Steps(start, insert, leave, T("Open Settings > CFW to see your apps.")),
                Group(T("Good to know")), Down(8, Note(T("No CFW menu? The car needs REMOTE_HMI coded to active. This stick cannot change coding.")),
                    XDrive ? Note(T("xDrive 0.9 already in the car? Its number is higher, so install this one from Settings > CFW.")) : null));
        }

        private FrameworkElement Failed()
        {
            var message = Say(T(Problem), 17, null, true);
            return Down(0, Head(T("Stick not finished"), ""), Group(T("What happened"), "", true),
                new Border { CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1), BorderBrush = Danger, Background = DangerBack, Padding = new Thickness(18, 16, 18, 16), Child = message },
                new Border { Margin = new Thickness(0, 18, 0, 0), Child = Down(10, Note(T("Do not use this stick in the car until it is finished.")), string.IsNullOrEmpty(Detail) ? null : Note(Detail)) });
        }

        private FrameworkElement About()
        {
            var version = Updater.Current.ToString();
            string status = "", button = T("Check for updates");
            Action press = CheckForUpdate;
            if (Up == Update.Checking) { status = T("Checking..."); button = T("Checking..."); press = null; }
            if (Up == Update.Latest) status = T("Up to date");
            if (Up == Update.Loading) { status = T("Update available"); button = T("Downloading {0}", Percent + "%"); press = null; }
            if (Up == Update.Restart) { status = T("Restart to finish the update"); button = T("Restart now"); press = Restart; }
            if (Up == Update.Failed) status = T("Update failed");
            var newer = Newer != null && (Up == Update.Loading || Up == Update.Restart);
            if (newer) version += "  >  " + Newer.Label;

            Tile language = null;
            language = new Tile("language", T("Language") + ", " + Names[Index], Sides(Say(T("Language")), Across(14, Say(Names[Index], 17, Caption), Arrow())), Tile.Kind.Plain,
                () => Choose(language, Names, Index, i => { Lang.Show(i); Save(); Render(); }));

            const string me = "https://github.com/pyr097/", original = "https://github.com/josemalm32/";
            var gap = "    ";
            return Down(0, Head(T("About"), status),
                Group(T("Updates"), "", true),
                Down(10, Pair(Row(Say(T("Version")), Say(version, 17, newer ? Caption : Muted)), Tile.Button("update", button, Up == Update.Restart ? Tile.Kind.Selected : Tile.Kind.Plain, press), 270),
                    Up == Update.Failed ? Note(T(Problem)) : null),
                Group(T("Language")), language,
                Group(T("Credits")),
                Down(6,
                    Credit(T("original projects"), new Inline[] { Link("josemalm32", original.TrimEnd('/')) }, Link("CFW", original + "cic-plugin-framework"), new Run(gap), Link("Live Monitor", original + "cic-live-monitor"),
                        new Run(gap), Link("xDrive", original + "cic-xdrive"), new Run(gap), Link("BMW Diagnostics", original + "cic-bmw-diagnostics"), new Run(gap), Link("Android Auto", original + "bmw-cic-androidauto")),
                    Credit(T("these versions and this app"), new Inline[] { Link("pyr097", me.TrimEnd('/')) }, Link("CFW", me + "cic-plugin-framework"), new Run(gap), Link("Live Monitor", me + "cic-live-monitor"),
                        new Run(gap), Link("xDrive", me + "cic-xdrive"), new Run(gap), Link("Android Auto", me + "bmw-cic-androidauto"), new Run(gap), Link("USB Suite", me + Updater.Repo)),
                    Credit(T("by Anthropic"), new Inline[] { Link("Claude", "https://claude.ai") }, new Run(T("Code, design and translations"))),
                    Credit("", new Inline[] { Link("AdamOnDrive", "https://github.com/AdamOnDrive"), new Run(", "), Link("Pandza", "https://github.com/Pandza") }, new Run(T("Reviews of the original CFW"))),
                    Credit("", new Inline[] { Link("dertechnikfrea", "https://github.com/dertechnikfrea"), new Run(", "), Link("fcischele", "https://github.com/fcischele"), new Run(", "), Link("mjoliver", "https://github.com/mjoliver"),
                        new Run(", "), Link("wdijahah", "https://github.com/wdijahah") }, Link("Android Auto", me + "bmw-cic-androidauto/blob/main/CREDITS.md")),
                    Credit("", new Inline[] { Link("LVGL", "https://lvgl.io"), new Run(", "), Link("Montserrat", "https://github.com/JulietaUla/Montserrat") }, new Run(T("Graphics library and font")))));
        }

        private static UIElement Credit(string note, Inline[] who, params Inline[] what)
        {
            var name = Links(17, who);
            var left = note == "" ? (UIElement)name : Across(10, name, new Border { Child = Say(note, 14, Muted), Padding = new Thickness(0, 2, 0, 0) });
            var row = Row(left, Links(15, what));
            row.Height = 40;
            return row;
        }

        private static FrameworkElement License()
        {
            var parts = T("Free for noncommercial use under the {0}. Plugins: Copyright (c) 2026 josemalm32. Not made or approved by BMW. BMW is a trademark of BMW AG.").Split(new[] { "{0}" }, StringSplitOptions.None);
            var t = Links(13, new Run(parts[0]), Link("PolyForm Noncommercial License 1.0.0", "https://polyformproject.org/licenses/noncommercial/1.0.0/"), new Run(parts[1]));
            t.TextWrapping = TextWrapping.Wrap;
            t.TextTrimming = TextTrimming.None;
            t.LineHeight = 19;
            t.Margin = new Thickness(2, 0, 2, 0);
            return t;
        }
    }
}
