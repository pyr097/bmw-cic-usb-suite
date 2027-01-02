using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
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
using System.Windows.Shell;
using System.Windows.Threading;
using static CicUsbSuite.Lang;
using static CicUsbSuite.Look;
using Path = System.IO.Path;

namespace CicUsbSuite
{
    internal enum Page { Language, Install, Uninstall, Screens, About, Working, Ready, Failed }
    internal enum Update { None, Checking, Latest, Loading, Restart, Failed }

    internal sealed class MainWindow : Window
    {
        public const string Name_ = "BMW CIC USB Suite by pyr097";
        internal const double W = 1120, H = 680, SmallestW = 900, SmallestH = 620;

        internal static readonly string Downloads = Path.Combine(Program.Folder, "downloads");
        private readonly GitHub hub = new GitHub(Downloads);
        private readonly CancellationTokenSource stop = new CancellationTokenSource();
        private readonly DispatcherTimer plugged = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
        private bool writing;

        // What the pages show. The tests set these to draw every page.
        internal Page Now;
        internal bool Monitor = true, XDrive = true, DeleteApps = true, AutoLogs = true, EraseOk, Uninstalling, Loading, Unreachable;
        internal Project Adding, Removing;
        internal readonly Dictionary<string, Release> Releases = new Dictionary<string, Release>();
        internal List<UsbDrive> Drives = new List<UsbDrive>();
        internal UsbDrive Drive;
        internal int Step;
        internal double Percent;
        internal string Doing = "", Problem = "", Detail = "";
        internal Update Up;
        internal Release Newer;
        internal string NewExe;

        internal readonly Grid Surface = new Grid { Background = Back };
        /// <summary>The page is drawn anew all the time; the editor above it is not.</summary>
        internal readonly Grid Layer = new Grid();
        internal readonly Editor Editor = new Editor { Background = Back };
        internal Screens Mine = CicUsbSuite.Screens.Load();
        internal bool WithMine = true;
        internal string Saved = "", NotSaved = "";
        internal ScrollViewer Pages;
        private Page shown;
        private Gauge gauge;
        private TextBlock doing;

        public MainWindow()
        {
            Title = Name_;
            Icon = BitmapFrame.Create(new Uri("pack://application:,,,/BMW-CIC-USB-Suite;component/app.ico"));
            ResizeMode = ResizeMode.CanResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            // The app draws its own title bar. Windows still moves, resizes, snaps and maximizes the window.
            WindowChrome.SetWindowChrome(this, new WindowChrome
            {
                CaptionHeight = 40, ResizeBorderThickness = new Thickness(6), GlassFrameThickness = new Thickness(0), CornerRadius = new CornerRadius(0), UseAeroCaptionButtons = false
            });
            Background = Back;
            FontFamily = Look.Font;
            UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
            // On a small screen the window starts smaller, and the page scrolls.
            var area = SystemParameters.WorkArea;
            Width = Math.Min(W, area.Width - 16);
            Height = Math.Min(H, area.Height - 16);
            MinWidth = Math.Min(SmallestW, Width);
            MinHeight = Math.Min(SmallestH, Height);
            Surface.Children.Add(Layer);
            Surface.Children.Add(Editor);
            Editor.Changed += EditorChanged;
            Content = Surface;
            TextElement.SetFontFamily(Surface, Look.Font);

            Now = Chosen ? Page.Install : Page.Language;
            Render();

            plugged.Tick += (s, e) => { plugged.Stop(); if (Now == Page.Install || Now == Page.Uninstall || Now == Page.Screens) FindDrives(); };
            Loaded += (s, e) => { FindDrives(); FindReleases(); };
            SourceInitialized += (s, e) => ((HwndSource)PresentationSource.FromVisual(this)).AddHook(Hook);
            StateChanged += (s, e) => { if (WindowState != WindowState.Minimized) Render(); };
            Closing += (s, e) => { if (writing) e.Cancel = true; else stop.Cancel(); };
            Closed += (s, e) => Editor.Dispose();
        }

        /// <summary>Windows tells when a stick is inserted or removed.</summary>
        private IntPtr Hook(IntPtr window, int message, IntPtr w, IntPtr l, ref bool handled)
        {
            const int deviceChange = 0x219;
            if (message == deviceChange) { plugged.Stop(); plugged.Start(); }
            return IntPtr.Zero;
        }

        /// <summary>Windows lets a maximized window stick out of the screen by its frame. This keeps the page inside.</summary>
        private Thickness Outside()
        {
            if (WindowState != WindowState.Maximized) return new Thickness(0);
            var dots = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformToDevice ?? Matrix.Identity;
            const int frameWidth = 32, frameHeight = 33, paddedBorder = 92;
            double x = (GetSystemMetrics(frameWidth) + GetSystemMetrics(paddedBorder)) / dots.M11, y = (GetSystemMetrics(frameHeight) + GetSystemMetrics(paddedBorder)) / dots.M22;
            return new Thickness(x, y, x, y);
        }

        [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);

        // ---- Work -------------------------------------------------------------------------------------------------

        private async void FindDrives()
        {
            var found = await Task.Run(() => UsbDrive.All());
            var same = Drive == null ? null : found.FirstOrDefault(d => d.Root == Drive.Root && d.Serial == Drive.Serial && d.Size == Drive.Size && d.Format == Drive.Format);
            Drives = found;
            if (same == null) { EraseOk = false; Drive = found.FirstOrDefault(); }
            else Drive = same;
            if (same == null) Saved = NotSaved = "";
            if (Now == Page.Install || Now == Page.Uninstall || Now == Page.Screens) Render();
        }

        private async void FindReleases()
        {
            Loading = true;
            Unreachable = false;
            Render();
            foreach (var repo in new[] { Product.Cfw.Repo, Product.Monitor.Repo, Product.XDrive.Repo, Product.AndroidAuto.Repo, Product.CarPlay.Repo })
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
            var project = uninstall ? Removing : Adding;
            var products = new List<Product>();
            if (project == Project.CarPlay) products.Add(uninstall ? Product.CarPlayUninstaller : Product.CarPlay);
            else if (project == Project.AndroidAuto) products.Add(!uninstall ? Product.AndroidAuto : AutoLogs ? Product.AutoUninstaller : Product.AutoFullUninstaller);
            else products.Add(uninstall ? Product.Uninstaller : Product.Cfw);
            if (!uninstall && project == Project.Cfw && Monitor) products.Add(Product.Monitor);
            if (!uninstall && project == Project.Cfw && XDrive) products.Add(Product.XDrive);

            Uninstalling = uninstall;
            Now = Page.Working;
            lastStep = -1;
            Report(0, 0, T("Downloading {0}", products[0].Name));
            Render();
            try
            {
                var deleteApps = DeleteApps && project == Project.Cfw;
                var eraseOk = EraseOk;
                var mine = PutMine && !uninstall ? Mine : null;
                await Task.Run(() => Work(drive, products, uninstall, deleteApps, eraseOk, mine));
                Now = Page.Ready;
            }
            catch (OperationCanceledException) { return; } // the window was closed
            catch (Exception e) { Fail(e); }
            finally { writing = false; }
            EraseOk = false;
            FindDrives();
            Render();
        }

        private async Task Work(UsbDrive drive, List<Product> products, bool uninstall, bool deleteApps, bool eraseOk, Screens mine)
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
            if (!eraseOk) throw new SuiteException("The stick was changed. Choose it again.");
            Report(1, 0.5, T("Erasing the stick"));
            drive.Erase();
            try
            {
                mine?.Write(drive.Root);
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
            Action<UIElement, Dock> put = (part, side) => { DockPanel.SetDock(part, side); page.Children.Add(part); };
            put(TitleBar(), Dock.Top);
            if (Now != Page.Language) put(Tabs(), Dock.Top);
            var bottom = Bottom();
            if (bottom != null) put(new Border { Background = Foot, BorderBrush = Line, BorderThickness = new Thickness(0, 1, 0, 0), Child = Space(bottom, 18, 18) }, Dock.Bottom);

            // The same page stays where it was scrolled to.
            var at = Pages != null && shown == Now ? Pages.VerticalOffset : 0;
            shown = Now;
            var middle = Middle();
            // In the middle between the bars. What is higher than the window begins at the top and scrolls.
            var whole = Space(middle, Between, Between);
            whole.VerticalAlignment = VerticalAlignment.Center;
            Pages = Scroll(whole);
            page.Children.Add(Pages);

            Layer.Children.Clear();
            Layer.Children.Add(new Border { Margin = Outside(), BorderBrush = Edge, BorderThickness = new Thickness(WindowState == WindowState.Maximized ? 0 : 1), Child = page });
            if (at > 0) Pages.ScrollToVerticalOffset(at);
            PlaceEditor();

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
            var large = WindowState == WindowState.Maximized;
            var g = new Grid { Height = 40, Background = Back };
            var name = Say(Name_, 13, Muted);
            name.Margin = new Thickness(Edge_, 0, 0, 0);
            g.Children.Add(name);
            g.Children.Add(new StackPanel
            {
                Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
                Children =
                {
                    Corner("minimize", T("Minimize"), "M0,6 L12,6", () => WindowState = WindowState.Minimized),
                    large ? Corner("maximize", T("Restore"), "M1,4 L8,4 L8,11 L1,11 Z M4,4 L4,1 L11,1 L11,8 L8,8", () => WindowState = WindowState.Normal)
                        : Corner("maximize", T("Maximize"), "M1,1 L11,1 L11,11 L1,11 Z", () => WindowState = WindowState.Maximized),
                    Corner("close", T("Close"), "M0,0 L12,12 M12,0 L0,12", Close)
                }
            });
            return g;
        }

        private static Tile Corner(string key, string name, string shape, Action press)
        {
            var tile = new Tile(key, name, Shape(shape, 12, 12, Muted, 1.4), Tile.Kind.Corner, press, 40) { Width = 48, IsTabStop = false };
            WindowChrome.SetIsHitTestVisibleInChrome(tile, true);
            return tile;
        }

        private static UIElement Shape(string data, double width, double height, Brush colour, double line) => new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse(data), Stroke = colour, StrokeThickness = line, Width = width, Height = height,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
        };

        private FrameworkElement Tabs()
        {
            var open = Now == Page.About || Now == Page.Screens ? Now : Now == Page.Uninstall || (Now != Page.Install && Uninstalling) ? Page.Uninstall : Page.Install;
            var tabs = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var tab in new[] { Page.Install, Page.Uninstall, Page.Screens, Page.About })
            {
                var name = T(tab.ToString());
                tabs.Children.Add(new Tile("tab" + tab, name, Say(name, 17, tab == open ? Look.Text : Muted), tab == open ? Tile.Kind.TabOpen : Tile.Kind.Tab,
                    Now == Page.Working ? null : (Action)(() => Go(tab)), 56) { Margin = new Thickness(0, 0, Between, 0) });
            }
            var status = Status(out var colour);
            var side = status == "" ? null : Across(10, new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(4), Background = colour, VerticalAlignment = VerticalAlignment.Center }, Say(status, 15));
            if (side != null) side.VerticalAlignment = VerticalAlignment.Center;
            return new Border { BorderBrush = Line, BorderThickness = new Thickness(0, 0, 0, 1), Child = Space(Sides(tabs, side), 0, 0) };
        }

        /// <summary>One line at the top right: what the app is doing or waiting for.</summary>
        private string Status(out Brush colour)
        {
            colour = Caption;
            if (Now == Page.Working) return T("Working...");
            colour = Good;
            if (Now == Page.Ready) return T("You can take it out");
            if (Now == Page.Screens) return Saved != "" ? T("Saved to the stick") : "";
            if (Now != Page.Install && Now != Page.Uninstall) return "";
            colour = Caption;
            if (Loading && Releases.Count == 0) return T("Getting the versions...");
            if (Drive == null) return T("Insert a USB stick");
            colour = Danger;
            if (Unreachable) return T("No internet");
            colour = Good;
            if (!Releases.Values.Any(r => r.Offline)) return T("Ready");
            colour = Caption;
            return T("No internet, using the saved copies");
        }

        private FrameworkElement Middle()
        {
            switch (Now)
            {
                case Page.Language: return ChooseLanguage();
                case Page.Install: return Install();
                case Page.Uninstall: return Uninstall();
                case Page.Screens: return OpeningEditor();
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
                case Page.Language: return Sides(new Grid(), First("continue", T("Continue"), () => { Save(); Go(Page.Install); }));
                case Page.Install: return Sides(Note(What()), MakeButton(false));
                case Page.Uninstall: return Sides(Note(What()), MakeButton(true));
                case Page.Screens:
                    var ready = Editor.Now == CicUsbSuite.Editor.State.Ready && Editor.Some;
                    var note = Note(NotSaved != "" ? T(NotSaved) : Saved != "" ? T("In the car, open Performance > Settings > Import screens from USB.")
                        : Drive == null ? T("Insert a USB stick") : !Drive.Fat32 ? T("Make this stick first, in Install.") : T("{0} on {1}", T("My screens"), Drive.Letter + " " + Drive.Name));
                    if (NotSaved != "") note.Foreground = Danger;
                    var buttons = Across(12, Second("saveFile", T("Save as a file"), ready ? SaveFile : (Action)null), First("saveStick", T("Save to the stick"), ready && Drive != null && Drive.Fat32 ? SaveStick : (Action)null));
                    buttons.Margin = new Thickness(24, 0, 0, 0);
                    return Sides(note, buttons);
                case Page.Ready: return Sides(new Grid(), Across(12, Second("again", T("Make another"), Start), First("close2", T("Close"), Close)));
                case Page.Failed: return Sides(new Grid(), Across(12, Second("about", T("Check for updates"), () => { Go(Page.About); CheckForUpdate(); }), First("retry", T("Try again"), Start)));
                default: return null;
            }
        }

        private static Tile First(string key, string text, Action press) { var t = Tile.Button(key, text, Tile.Kind.Main, press); t.MinWidth = 240; return t; }
        private static Tile Second(string key, string text, Action press) { var t = Tile.Button(key, text, Tile.Kind.Plain, press); t.MinWidth = 200; return t; }
        private static TextBlock Big(string text) => Say(text, 24, null, true);

        private void Start() { Go(Uninstalling ? Page.Uninstall : Page.Install); FindDrives(); FindReleases(); }

        private FrameworkElement ChooseLanguage()
        {
            const int across = 3;
            var g = new Grid();
            for (var c = 0; c < across; c++) g.ColumnDefinitions.Add(new ColumnDefinition());
            for (var i = 0; i < Names.Length; i++)
            {
                var n = i;
                if (i % across == 0) g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var tile = Tile.Button("language" + i, Names[i], i == Index ? Tile.Kind.PartOn : Tile.Kind.Part, () => { Lang.Show(n); Render(); }, 56);
                var box = new Border { Background = Look.Panel, CornerRadius = new CornerRadius(6), Child = tile, Margin = new Thickness(i % across == 0 ? 0 : 6, 0, i % across == across - 1 ? 0 : 6, 12) };
                Grid.SetColumn(box, i % across);
                Grid.SetRow(box, i / across);
                g.Children.Add(box);
            }
            return Down(Between, Big("BMW CIC USB Suite"), Group(T("Language"), g, Note(T("You can change it later in About."))));
        }

        /// <summary>One stick, one project.</summary>
        private UIElement Projects(string key, Project picked, Action<Project> pick)
        {
            var g = new Grid();
            foreach (var one in new Dictionary<Project, string> { [Project.Cfw] = "CFW + Plugins", [Project.AndroidAuto] = "Android Auto", [Project.CarPlay] = "CarPlay" })
            {
                if (g.Children.Count > 0) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(4) });
                // As wide as the names, so that all three fit in the smallest window.
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(one.Key == Project.Cfw ? 14 : one.Key == Project.AndroidAuto ? 12.5 : 8.5, GridUnitType.Star) });
                var tile = Tile.Button(key + one.Key, one.Value, picked == one.Key ? Tile.Kind.PartOn : Tile.Kind.Part, () => { pick(one.Key); Render(); }, 48);
                Grid.SetColumn(tile, g.ColumnDefinitions.Count - 1);
                g.Children.Add(tile);
            }
            return new Border { Background = Look.Panel, CornerRadius = new CornerRadius(8), Padding = new Thickness(4), Child = g };
        }

        private string VersionOf(Product p) => Releases.TryGetValue(p.Repo, out var r) ? r.Label : Loading ? "..." : "-";

        private Tile App(Product p, string note, bool on, Action flip) => new Tile("app" + p.Name, p.Name + ", " + (on ? "on" : "off"),
            Sides(Named(p.Name, VersionOf(p) + (note == "" ? "" : ", " + note)), Apart(Switch(on))), Tile.Kind.Line, () => { flip(); Render(); });

        private FrameworkElement Install() => Halves(
            Down(Between, Group(T("Project"), Projects("install", Adding, p => Adding = p)), StickGroup()),
            Adding == Project.CarPlay ? Group(T("Apps"), Card(Row(Named("CarPlay", VersionOf(Product.CarPlay)))), Note(T(CarPlayNeeds))) :
            Adding == Project.AndroidAuto ? Group(T("Apps"), Card(Row(Named("Android Auto", VersionOf(Product.AndroidAuto)))),
                Note(T("Needs a CIC HIGH. Wireless is experimental and needs a TP-Link Archer T2UB Nano or T600UB Nano."))) :
            Group(T("Apps"), Card(Row(Named("CFW", VersionOf(Product.Cfw)), Say(T("Always included"), 14, Muted)),
                App(Product.Monitor, "", Monitor, () => Monitor = !Monitor),
                App(Product.XDrive, T("only for cars with xDrive"), XDrive, () => XDrive = !XDrive),
                Monitor && Mine.Text != "" ? new Tile("mine", T("My screens") + ", " + (WithMine ? "on" : "off"), Sides(Named(T("My screens"), Mine.Names == "" ? T("for Performance") : Mine.Names), Apart(Switch(WithMine))),
                    Tile.Kind.Line, () => { WithMine = !WithMine; Render(); }) : null)));

        private const string Other = "If {0} is installed too, it stays in the car. Installing it again afterwards is recommended, but not required.";
        private const string CarPlayNeeds = "Needs a CIC HIGH with a supported software version. Wireless needs a TP-Link Archer T2UB Nano or T600UB Nano.";

        private bool PutMine => Adding == Project.Cfw && Monitor && WithMine && Mine.Text != "";

        // ---- The screen editor --------------------------------------------------------------------------------------

        /// <summary>Between the tabs and the bar with the buttons. Small and out of the way until it has something to show.</summary>
        private void PlaceEditor()
        {
            var here = Now == Page.Screens;
            if (here && Editor.Now == CicUsbSuite.Editor.State.Off && IsLoaded) _ = Editor.Open(Codes[Index], stop.Token);
            Editor.Speak(Codes[Index]);
            var ready = Editor.Now == CicUsbSuite.Editor.State.Ready;
            var outside = Outside();
            // The edges of the window stay free, to resize it there.
            Editor.Margin = new Thickness(outside.Left + 7, outside.Top + 98, outside.Right + 7, outside.Bottom + 91);
            Editor.Width = Editor.Height = ready ? double.NaN : 1;
            Editor.HorizontalAlignment = ready ? HorizontalAlignment.Stretch : HorizontalAlignment.Left;
            Editor.VerticalAlignment = ready ? VerticalAlignment.Stretch : VerticalAlignment.Top;
            Editor.Visibility = here && (ready || Editor.Now == CicUsbSuite.Editor.State.Opening) ? Visibility.Visible : Visibility.Hidden;
        }

        private void EditorChanged(string text)
        {
            if (text != null && text != Mine.Text)
            {
                Mine = CicUsbSuite.Screens.Of(text);
                Mine.Save();
                Saved = NotSaved = "";
            }
            if (Now == Page.Screens) Render();
        }

        private async void SaveStick()
        {
            var text = await Editor.Finished();
            var drive = Drive;
            if (text == "" || drive == null) return;
            Saved = NotSaved = "";
            try
            {
                await Task.Run(() =>
                {
                    if (!drive.StillThere()) throw new SuiteException("The stick was changed. Choose it again.");
                    CicUsbSuite.Screens.Of(text).Write(drive.Root);
                });
                Saved = drive.Root;
            }
            catch (SuiteException e) { NotSaved = e.Message; }
            Render();
        }

        private async void SaveFile()
        {
            var text = await Editor.Finished();
            if (text == "") return;
            var ask = new Microsoft.Win32.SaveFileDialog { FileName = "screens.txt", DefaultExt = ".txt", Filter = "screens.txt|*.txt" };
            if (ask.ShowDialog(this) != true) return;
            NotSaved = "";
            try { File.WriteAllText(ask.FileName, text, new System.Text.UTF8Encoding(false)); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { NotSaved = "The file could not be saved. Try another folder."; Render(); }
        }

        private FrameworkElement OpeningEditor()
        {
            string title = T("Opening the editor..."), text = "";
            var buttons = new List<UIElement>();
            Action again = () => { _ = Editor.Open(Codes[Index], stop.Token); };
            switch (Editor.Now)
            {
                case CicUsbSuite.Editor.State.Ready: return new Grid();
                case CicUsbSuite.Editor.State.NoWebView:
                    title = T("The editor needs WebView2");
                    text = T("It is a free part of Windows from Microsoft that this PC does not have. Install it and try again, or use the editor in the browser.");
                    buttons.Add(Second("getWebView", T("Get WebView2"), () => Look.Open("https://developer.microsoft.com/microsoft-edge/webview2/")));
                    break;
                case CicUsbSuite.Editor.State.NoInternet:
                    title = T("No internet");
                    text = T("The editor is downloaded the first time. After that it also works without internet.");
                    break;
                case CicUsbSuite.Editor.State.Broken:
                    title = T("The editor could not be opened");
                    text = T("Try again, or use the editor in the browser.");
                    break;
            }
            if (text == "") return Down(Under, Big(title));
            buttons.Add(Second("browser", T("Open in the browser"), () => Look.Open(CicUsbSuite.Site.Address + "editor.html")));
            buttons.Add(First("editorAgain", T("Try again"), again));
            var page = Down(Between, Down(Under, Big(title), Note(text)), Across(12, buttons.ToArray()));
            page.HorizontalAlignment = HorizontalAlignment.Center;
            return page;
        }


        private FrameworkElement Uninstall() => Halves(
            Down(Between, Group(T("Remove"), Projects("remove", Removing, p => Removing = p)), StickGroup()),
            Removing == Project.CarPlay ? Group(T("Uninstaller"), Card(Row(Named("CarPlay", VersionOf(Product.CarPlay)))), Note(T("It copies the logs to the stick first.")), Note(T(Other, "Android Auto"))) :
            Removing == Project.AndroidAuto ? AutoUninstallers() : Group(T("Uninstaller"), Card(Row(Named("CFW", VersionOf(Product.Cfw))),
                new Tile("deleteApps", T("Also delete apps, settings, data and logs") + ", " + (DeleteApps ? "on" : "off"),
                    Sides(Named(T("Also delete apps, settings, data and logs"), T("When this is off, they stay in the car and come back if you install CFW again.")), Apart(Switch(DeleteApps))),
                    Tile.Kind.Line, () => { DeleteApps = !DeleteApps; Render(); }))));

        private UIElement AutoUninstallers()
        {
            Func<string, string, string, bool, Tile> one = (key, name, note, logs) => new Tile(key, name + ", " + note + ", " + (AutoLogs == logs ? "on" : "off"),
                Sides(Named(name, VersionOf(Product.AndroidAuto) + ", " + note), Apart(Choice(AutoLogs == logs))), Tile.Kind.Line, () => { AutoLogs = logs; Render(); });
            return Group(T("Uninstaller"), Card(one("autoLogs", T("Uninstaller"), T("copies the logs to the stick"), true), one("autoFull", T("Full uninstaller"), T("deletes the logs"), false)),
                Note(T("Both remove Android Auto, its settings and its certificate from the car.")), Note(T(Other, "CarPlay")));
        }

        private UIElement StickGroup()
        {
            Tile list = null;
            var name = Drive == null ? Named(T("No USB stick found"), T("Insert a USB stick"), Muted) : Named(Drive.Name, Drive.Letter + "  " + Drive.Kind);
            list = new Tile("stick", T("USB stick") + ", " + (Drive?.ToString() ?? T("No USB stick found")), Sides(name, Drives.Count > 1 ? Apart(Arrow()) : null), Tile.Kind.Line,
                Drives.Count > 1 ? () => Choose(list, Drives.Select(d => d.ToString()).ToArray(), Drives.IndexOf(Drive), i => { if (Drive != Drives[i]) EraseOk = false; Drive = Drives[i]; Render(); }) : (Action)null);
            var refresh = new Tile("refresh", T("Refresh"), Shape("M17,8 A7.5,7.5 0 1 0 15,14.5 M17.500,2 L17.500,8.500 L11,8.500", 19, 18, Look.Text, 2), Tile.Kind.Line, () => { FindDrives(); FindReleases(); })
                { Width = 64, ToolTip = T("Refresh") };
            list.RoundSide(true);
            refresh.RoundSide(false);
            var g = Sides(list, new Border { BorderBrush = Back, BorderThickness = new Thickness(1, 0, 0, 0), Child = refresh });
            var box = new Border { Background = Look.Panel, CornerRadius = new CornerRadius(8), Child = g };

            var title = Sides(Say(T("USB stick"), 15, Caption), Say(T("Up to 8 GB recommended"), 14, Muted));
            if (Drive == null) return Down(Under, title, box);
            var warning = T("I agree that everything on {0} will be erased and the stick formatted as FAT32.", Drive.Letter + " " + Drive.Name);
            return Down(Under, title, box, new Tile("erase", warning + " " + (EraseOk ? "on" : "off"), Agree(EraseOk, Say(warning, 16, null, true)), Tile.Kind.Danger,
                () => { EraseOk = !EraseOk; Render(); }, 64), Drive.FromCar ? Note(T("It holds logs or backups from the car. Copy them to the PC first if you want to keep them.")) : null);
        }

        /// <summary>The apps that go on the stick, as a sentence.</summary>
        private string AppNames()
        {
            if (Adding != Project.Cfw) return Adding == Project.CarPlay ? "CarPlay" : "Android Auto";
            var names = new List<string> { "CFW" };
            if (Monitor) names.Add("Live Monitor");
            if (XDrive) names.Add("xDrive");
            if (PutMine) names.Add(T("My screens"));
            return names.Count == 1 ? names[0] : T("{0} and {1}", string.Join(", ", names.Take(names.Count - 1)), names.Last());
        }

        private string Removed() => Removing == Project.CarPlay ? T("CarPlay, its settings and paired phones") : Removing == Project.AndroidAuto ? T(AutoLogs ? "Android Auto and its settings" : "Android Auto, its settings and the logs")
            : T(DeleteApps ? "CFW, the apps, their data and logs" : "CFW only, the apps and data stay");

        /// <summary>Next to the button: what it is about to do.</summary>
        private string What()
        {
            if (Now == Page.Uninstall) return T("It removes") + ": " + Removed();
            return Drive == null ? AppNames() : T("{0} on {1}", AppNames(), Drive.Letter + " " + Drive.Name);
        }

        private static UIElement Arrow() => Shape("M0,0 L6,6 L12,0", 12, 7, Look.Text, 2);

        /// <summary>A list under the row, with rows like the page itself.</summary>
        private void Choose(Tile under, string[] names, int selected, Action<int> pick)
        {
            var popup = new Popup { PlacementTarget = under, Placement = PlacementMode.Bottom, StaysOpen = false, AllowsTransparency = true, VerticalOffset = 4 };
            var rows = names.Select((name, i) => (UIElement)new Tile("choice" + i, name, Say(name), i == selected ? Tile.Kind.PartOn : Tile.Kind.Line, () => { popup.IsOpen = false; pick(i); }, 48)).ToArray();
            var box = new Border
            {
                Background = Back, BorderBrush = Look.Focus, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(6),
                Width = under.ActualWidth, Child = Down(4, rows)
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
            // Ticking the box is the permission to erase.
            var button = Tile.Button("make", T(uninstall ? "Erase and make uninstall stick" : "Erase and make stick"), Tile.Kind.Danger, Drive != null && EraseOk ? () => Make(uninstall) : (Action)null);
            button.MinWidth = 240;
            button.Margin = new Thickness(24, 0, 0, 0);
            return button;
        }

        private FrameworkElement Working()
        {
            gauge = new Gauge { Value = Percent };
            doing = Say(Doing, 22, null, true);
            doing.TextAlignment = TextAlignment.Center;
            AutomationProperties.SetLiveSetting(doing, AutomationLiveSetting.Polite);
            var wait = Note(T("Leave the stick in until this is finished."));
            wait.TextAlignment = TextAlignment.Center;
            var left = Down(12, new Viewbox { Width = 300, Height = 261, Child = gauge }, doing, wait);

            var names = new[] { "Download the latest versions", "Check the downloads", "Copy to the stick", "Read back and compare" };
            var rows = names.Select((name, i) => (UIElement)Row(Say(T(name), 16, i <= Step ? Look.Text : Muted, true),
                Say(i < Step ? T("Done") : i == Step ? T("Working") : "", 15, i == Step ? Caption : Muted), 64)).ToArray();
            var right = Card(rows);
            right.VerticalAlignment = VerticalAlignment.Center;
            return Halves(left, right);
        }

        private FrameworkElement Ready()
        {
            string start = T("Turn on the ignition and wait until iDrive has fully started (2-3 minutes at most).");
            if (Uninstalling && Removing == Project.CarPlay)
                return Finished(T("Uninstall stick ready"), T("It removes"), Removed(),
                    new[] { start, T("Insert the stick in the USB port of the glovebox. It first saves the logs to the stick, then removes CarPlay. A progress screen appears."), T("Leave it in until the screen restarts by itself.") },
                    T("Keep this stick apart from the install stick, so that you do not remove CarPlay by mistake."));
            if (Uninstalling && Removing == Project.AndroidAuto)
                return Finished(T("Uninstall stick ready"), T("It removes"), Removed(),
                    new[] { start, T(AutoLogs ? "Insert the stick. It first saves the logs to the stick, then removes Android Auto. There is no progress screen."
                        : "Insert the stick. It removes Android Auto and deletes the logs. There is no progress screen."), T("Leave it in until the screen restarts by itself.") },
                    T("Keep this stick apart from the install stick, so that you do not remove Android Auto by mistake."));
            if (Uninstalling)
                return Finished(T("Uninstall stick ready"), T("It removes"), Removed(),
                    new[] { start, T("Insert the stick. It first saves the logs to the stick, then removes CFW."), T("Leave it in until the screen restarts by itself.") },
                    T("Keep this stick apart from the install stick, so that you do not remove CFW by mistake."));

            string insert = T("Insert the stick. A progress screen appears."), leave = T("Leave it in until the screen restarts by itself. If everything was up to date, it does not restart.");
            if (Adding == Project.CarPlay)
                return Finished(T("Stick ready"), T("On the stick"), AppNames(),
                    new[] { start, T("Insert the stick in the USB port of the glovebox. A progress screen appears."), leave,
                        T("Take the stick out and connect the iPhone with a data cable. Open Multimedia > Apple CarPlay and choose Connect.") },
                    T("No CarPlay in the menu? The car needs REMOTE_HMI coded to active. For calls and Siri it also needs SVS. This stick cannot change coding."),
                    T(CarPlayNeeds), T("Android Auto can be in the same car, from its own stick. Only one of them runs at a time."));
            if (Adding == Project.AndroidAuto)
                return Finished(T("Stick ready"), T("On the stick"), AppNames(),
                    new[] { start, insert, leave, T("Take the stick out and connect the phone with a cable. Open Multimedia > Android Auto and choose Connect.") },
                    T("No Android Auto in the menu? The car needs REMOTE_HMI coded to active. This stick cannot change coding."),
                    T("Needs a CIC HIGH. Wireless is experimental and needs a TP-Link Archer T2UB Nano or T600UB Nano."));
            return Finished(T("Stick ready"), T("On the stick"), AppNames(),
                new[] { start, insert, leave, T("Open Settings > CIC Plugins to see your apps."), PutMine ? T("For your screens, open Performance > Settings > Import screens from USB.") : null }.Where(l => l != null).ToArray(),
                T("No CIC Plugins in the settings? The car needs REMOTE_HMI coded to active. This stick cannot change coding."),
                XDrive ? T("xDrive 0.9 already in the car? Its number is higher, so install this one from Settings > CIC Plugins.") : null);
        }

        private static FrameworkElement Finished(string title, string group, string what, string[] steps, params string[] notes) => Halves(
            Down(Between, Big(title), Group(group, Card(Row(Say(what, 16, null, true), Say(T("Checked"), 15, Caption)))),
                Group(T("Good to know"), notes.Where(n => n != null).Select(n => (UIElement)Note(n)).ToArray())),
            Group(T("In the car"), Steps(steps)));

        private FrameworkElement Failed()
        {
            var message = new Border { CornerRadius = new CornerRadius(8), Background = DangerBack, Padding = new Thickness(20, 18, 20, 18), Child = Say(T(Problem), 16, null, true) };
            var page = Down(Between, Big(T("Stick not finished")), Group(T("What happened"), message,
                Note(T("Do not use this stick in the car until it is finished.")), string.IsNullOrEmpty(Detail) ? null : Note(Detail)));
            page.MaxWidth = 720;
            page.HorizontalAlignment = HorizontalAlignment.Center;
            return page;
        }

        private FrameworkElement About()
        {
            var version = T("Version") + "\u00A0" + Updater.Current;
            string status = "", button = T("Check for updates");
            Action press = CheckForUpdate;
            if (Up == Update.Checking) { status = T("Checking..."); button = T("Checking..."); press = null; }
            if (Up == Update.Latest) status = T("Up to date");
            if (Up == Update.Loading) { status = T("Update available"); button = T("Downloading {0}", Percent + "%"); press = null; }
            if (Up == Update.Restart) { status = T("Restart to finish the update"); button = T("Restart now"); press = Restart; }
            if (Up == Update.Failed) status = T("Update failed");
            var newer = Newer != null && (Up == Update.Loading || Up == Update.Restart);
            if (newer) version += "  >  " + Newer.Label;

            var update = Tile.Button("update", button, Up == Update.Restart ? Tile.Kind.Main : Tile.Kind.Plain, press, 48);
            var updates = new Border { MinHeight = RowHeight, Padding = new Thickness(20, 12, 12, 12), Child = Sides(Named(version, status, newer ? Caption : null), Apart(update)) };

            Tile language = null;
            language = new Tile("language", T("Language") + ", " + Names[Index], Sides(Named(T("Language"), Names[Index]), Apart(Arrow())), Tile.Kind.Line,
                () => Choose(language, Names, Index, i => { Lang.Show(i); Save(); Render(); }), 60);
            var keep = new Tile("keep", T("Keep the downloads") + ", " + (Keep.On ? "on" : "off"),
                Sides(Named(T("Keep the downloads"), T("To make a stick without internet. Otherwise they are deleted when the app closes.")), Apart(Switch(Keep.On))),
                Tile.Kind.Line, () => { Keep.On = !Keep.On; Render(); });

            const string me = "https://github.com/pyr097/", original = "https://github.com/josemalm32/";
            return Halves(
                Down(Between, Group(T("Updates"), Card(updates), Up == Update.Failed ? Note(T(Problem)) : null), Group(T("Settings"), Card(language, keep)), License()),
                Group(T("Credits"), Card(
                    Credit(new Inline[] { Link("josemalm32", original.TrimEnd('/')) }, T("original projects"), Link("CFW", original + "cic-plugin-framework"), Link("Live Monitor", original + "cic-live-monitor"),
                        Link("xDrive", original + "cic-xdrive"), Link("BMW Diagnostics", original + "cic-bmw-diagnostics"), Link("Android Auto", original + "bmw-cic-androidauto")),
                    Credit(new Inline[] { Link("pyr097", me.TrimEnd('/')) }, T("these versions and this app"), Link("CFW", me + "cic-plugin-framework"), Link("Live Monitor", me + "cic-live-monitor"),
                        Link("xDrive", me + "cic-xdrive"), Link("Android Auto", me + "bmw-cic-androidauto"), Link("CarPlay", me + "bmw-cic-mmi"), Link("USB Suite", me + Updater.Repo)),
                    Credit(new Inline[] { Link("Claude", "https://claude.ai"), new Run(" " + T("by Anthropic")) }, T("Code, design and translations")),
                    Credit(new Inline[] { Link("AdamOnDrive", "https://github.com/AdamOnDrive"), new Run(", "), Link("Pandza", "https://github.com/Pandza") }, T("Reviews of the original CFW")),
                    Credit(new Inline[] { Link("dertechnikfrea", "https://github.com/dertechnikfrea"), new Run(", "), Link("fcischele", "https://github.com/fcischele"), new Run(", "), Link("mjoliver", "https://github.com/mjoliver"),
                        new Run(", "), Link("wdijahah", "https://github.com/wdijahah"),
                        new Run(", "), Link("frvnzz", "https://github.com/frvnzz") }, "", Link("Android Auto", me + "bmw-cic-androidauto/blob/main/CREDITS.md"), Link("CarPlay", me + "bmw-cic-mmi#credits")),
                    Credit(new Inline[] { Link("LVGL", "https://lvgl.io"), new Run(", "), Link("Montserrat", "https://github.com/JulietaUla/Montserrat") }, T("Graphics library and font")))),
                1.1);
        }

        /// <summary>Who, and under it for what, with the links to it.</summary>
        private static UIElement Credit(Inline[] who, string note, params Hyperlink[] links)
        {
            var under = new List<Inline>();
            if (note != "") under.Add(new Run(note.Substring(0, 1).ToUpper() + note.Substring(1) + (links.Length > 0 ? ": " : "")));
            for (var i = 0; i < links.Length; i++)
            {
                if (i > 0) under.Add(new Run(", "));
                under.Add(links[i]);
            }
            return new Border { Padding = new Thickness(20, 10, 20, 10), Child = Down(2, Links(16, who), Links(14, under.ToArray())) };
        }

        private static FrameworkElement License()
        {
            var parts = T("Free for noncommercial use under the {0}. Plugins: Copyright (c) 2026 josemalm32. Not made or approved by BMW. BMW is a trademark of BMW AG.").Split(new[] { "{0}" }, StringSplitOptions.None);
            var t = Links(13, new Run(parts[0]), Link("PolyForm Noncommercial License 1.0.0", "https://polyformproject.org/licenses/noncommercial/1.0.0/"), new Run(parts[1]));
            return t;
        }
    }
}
