using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace CicUsbSuite
{
    /// <summary>Colours, font and parts of the CFW, Live Monitor and xDrive screens.</summary>
    internal static class Look
    {
        public static readonly Brush Back = Hex("#071119"), Panel = Hex("#0c1d2b"), Edge = Hex("#1d4a66"), Select = Hex("#14384f"), Focus = Hex("#7fd4ff"),
            Hot = Hex("#ff2a2a"), Caption = Hex("#5fc8f5"), Text = Hex("#eafaff"), Muted = Hex("#8fb4c8"), Danger = Hex("#ff6a5c"), DangerBack = Hex("#2a1416"),
            Over = Hex("#122c41"), Line = Hex("#102a3c"), Foot = Hex("#0a1721"), Good = Hex("#58d68d");

        public static readonly FontFamily Font =
            new FontFamily(new Uri("pack://application:,,,/BMW-CIC-USB-Suite;component/fonts/"), "./#Montserrat Medium");

        /// <summary>The same distances on every page: the edge of the window, between groups, between a title and its panel.</summary>
        public const double Edge_ = 40, Between = 36, Under = 14, RowHeight = 72, ButtonHeight = 52;

        public static Brush Hex(string colour)
        {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(colour));
            b.Freeze();
            return b;
        }

        public static TextBlock Say(string text, double size = 16, Brush colour = null, bool wrap = false) => new TextBlock
        {
            Text = text, FontSize = size, Foreground = colour ?? Text, VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap, TextTrimming = wrap ? TextTrimming.None : TextTrimming.CharacterEllipsis
        };

        /// <summary>Something on the left, something on the right.</summary>
        public static Grid Sides(UIElement left, UIElement right)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.Children.Add(left);
            if (right != null) { Grid.SetColumn(right, 1); g.Children.Add(right); }
            return g;
        }

        public static StackPanel Across(double gap, params UIElement[] parts) => Stack(Orientation.Horizontal, gap, parts);
        public static StackPanel Down(double gap, params UIElement[] parts) => Stack(Orientation.Vertical, gap, parts);

        private static StackPanel Stack(Orientation way, double gap, UIElement[] parts)
        {
            var s = new StackPanel { Orientation = way };
            foreach (var part in parts)
            {
                if (part == null) continue;
                var box = new Border { Child = part };
                if (s.Children.Count > 0) box.Margin = way == Orientation.Horizontal ? new Thickness(gap, 0, 0, 0) : new Thickness(0, gap, 0, 0);
                s.Children.Add(box);
            }
            return s;
        }

        /// <summary>The two halves of a page. The right one is as wide as the left one, times the given share.</summary>
        public static Grid Halves(UIElement left, UIElement right, double share = 1)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(48) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(share, GridUnitType.Star) });
            g.Children.Add(left);
            Grid.SetColumn(right, 2);
            g.Children.Add(right);
            return g;
        }

        /// <summary>A title and what belongs to it.</summary>
        public static UIElement Group(string title, params UIElement[] parts)
        {
            var all = new List<UIElement> { Say(title, 15, Caption, true) };
            all.AddRange(parts);
            return Down(Under, all.ToArray());
        }

        /// <summary>One panel with a thin line between its rows.</summary>
        public static Border Card(params UIElement[] rows)
        {
            rows = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Where(rows, r => r != null));
            var s = new StackPanel();
            for (var i = 0; i < rows.Length; i++)
            {
                if (rows[i] is Tile tile) tile.Round(i == 0, i == rows.Length - 1);
                s.Children.Add(i == 0 ? rows[i] : new Border { BorderBrush = Back, BorderThickness = new Thickness(0, 1, 0, 0), Child = rows[i] });
            }
            return new Border { Background = Panel, CornerRadius = new CornerRadius(8), Child = s };
        }

        public static Border Row(UIElement left, UIElement right = null, double height = RowHeight) =>
            new Border { MinHeight = height, Padding = new Thickness(20, 12, 20, 12), Child = Sides(left, Apart(right)) };

        /// <summary>A name with a smaller line under it.</summary>
        public static UIElement Named(string name, string note, Brush colour = null)
        {
            var s = Down(4, Say(name, 16, colour, true), string.IsNullOrEmpty(note) ? null : Say(note, 14, Muted, true));
            s.VerticalAlignment = VerticalAlignment.Center;
            return s;
        }

        /// <summary>Keeps the right side of a row away from the left side.</summary>
        public static UIElement Apart(UIElement right) => right == null ? null : new Border { Margin = new Thickness(20, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Child = right };

        public static UIElement Switch(bool on) => new Border
        {
            Width = 46, Height = 24, CornerRadius = new CornerRadius(12), Background = on ? Hot : Edge, VerticalAlignment = VerticalAlignment.Center,
            Child = new Border
            {
                Width = 20, Height = 20, CornerRadius = new CornerRadius(10), Background = Text, Margin = new Thickness(2),
                HorizontalAlignment = on ? HorizontalAlignment.Right : HorizontalAlignment.Left
            }
        };

        /// <summary>A box to tick, for something the user has to agree to, with its text at the right.</summary>
        public static UIElement Agree(bool on, UIElement text)
        {
            var box = new Border
            {
                Width = 28, Height = 28, CornerRadius = new CornerRadius(5), BorderBrush = Danger, BorderThickness = new Thickness(2), Background = on ? Danger : Back,
                Margin = new Thickness(0, 0, 18, 0), VerticalAlignment = VerticalAlignment.Center
            };
            if (on) box.Child = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M1.500,7 L6.500,12 L16,1.500"), Stroke = DangerBack, StrokeThickness = 3, Width = 18, Height = 14,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            };
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            Grid.SetColumn(text, 1);
            g.Children.Add(box);
            g.Children.Add(text);
            return g;
        }

        /// <summary>One of several: only one is on.</summary>
        public static UIElement Choice(bool on) => new Border
        {
            Width = 22, Height = 22, CornerRadius = new CornerRadius(11), BorderBrush = on ? Hot : Muted, BorderThickness = new Thickness(on ? 7 : 2), VerticalAlignment = VerticalAlignment.Center
        };

        public static UIElement Steps(params string[] lines)
        {
            var rows = new UIElement[lines.Length];
            for (var i = 0; i < lines.Length; i++)
            {
                var g = new Grid { Margin = new Thickness(20, 16, 20, 16) };
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
                g.ColumnDefinitions.Add(new ColumnDefinition());
                var n = Say((i + 1).ToString(), 16, Caption);
                n.VerticalAlignment = VerticalAlignment.Top;
                g.Children.Add(n);
                var t = Say(lines[i], 16, null, true);
                t.LineHeight = 23;
                Grid.SetColumn(t, 1);
                g.Children.Add(t);
                rows[i] = g;
            }
            return Card(rows);
        }

        public static TextBlock Note(string text)
        {
            var t = Say(text, 14, Muted, true);
            t.LineHeight = 21;
            return t;
        }

        /// <summary>The space of a page: the same edge everywhere, and in the middle of a very wide window.</summary>
        public static Border Space(UIElement content, double above, double below) =>
            new Border { MaxWidth = 1280, Padding = new Thickness(Edge_, above, Edge_, below), Child = content };

        /// <summary>A page that scrolls when the window is low, with a thin bar in the colours of the app.</summary>
        public static ScrollViewer Scroll(UIElement content)
        {
            var v = new ScrollViewer
            {
                Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Focusable = false, PanningMode = PanningMode.VerticalOnly
            };
            v.Resources.Add(typeof(System.Windows.Controls.Primitives.ScrollBar), BarStyle);
            return v;
        }

        private static readonly Style BarStyle = (Style)System.Windows.Markup.XamlReader.Parse(
            "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ScrollBar'>" +
            "<Setter Property='Width' Value='12'/><Setter Property='MinWidth' Value='12'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>" +
            "<Grid Background='Transparent'><Track x:Name='PART_Track' IsDirectionReversed='True'>" +
            "<Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0' Focusable='False'/></Track.DecreaseRepeatButton>" +
            "<Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0' Focusable='False'/></Track.IncreaseRepeatButton>" +
            "<Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'><Border Background='Transparent'><Border Background='#1d4a66' CornerRadius='3' Margin='3,4'/></Border>" +
            "</ControlTemplate></Thumb.Template></Thumb></Track.Thumb></Track></Grid></ControlTemplate></Setter.Value></Setter></Style>");

        public static Hyperlink Link(string text, string address)
        {
            var link = new Hyperlink(new Run(text)) { NavigateUri = new Uri(address), Foreground = Caption, TextDecorations = null };
            link.RequestNavigate += (s, e) => Open(e.Uri.AbsoluteUri);
            link.MouseEnter += (s, e) => link.Foreground = Text;
            link.MouseLeave += (s, e) => link.Foreground = Caption;
            return link;
        }

        public static TextBlock Links(double size, params Inline[] parts)
        {
            var t = Say("", size, Muted, true);
            t.LineHeight = size * 1.5;
            t.Inlines.Clear();
            t.Inlines.AddRange(parts);
            return t;
        }

        public static void Open(string address)
        {
            try { Process.Start(new ProcessStartInfo(address) { UseShellExecute = true }); }
            catch (System.ComponentModel.Win32Exception) { } // no browser
        }
    }

    /// <summary>A row or button that can be pressed, drawn like the ones in the car.</summary>
    internal sealed class Tile : Button
    {
        /// <summary>Line: a row of a panel. Part and PartOn: one of two halves. Main: the button of the page.</summary>
        public enum Kind { Line, Part, PartOn, Plain, Main, Danger, Tab, TabOpen, Corner }

        private static readonly ControlTemplate Bare = new ControlTemplate(typeof(Tile)) { VisualTree = new FrameworkElementFactory(typeof(ContentPresenter)) };

        private readonly Border box;
        private readonly Brush fill, edge, lineColour;
        private readonly Border line;

        /// <summary>The mark is for who uses the keyboard. A click also gives the focus, but it needs no mark.</summary>
        internal bool Marked { get; private set; }

        /// <param name="key">Finds the same tile again after the page is drawn anew, to keep the keyboard focus.</param>
        public Tile(string key, string name, UIElement content, Kind kind, Action press, double height = Look.RowHeight)
        {
            Tag = key;
            Template = Bare;
            FocusVisualStyle = null;
            HorizontalContentAlignment = HorizontalAlignment.Stretch;
            VerticalContentAlignment = VerticalAlignment.Stretch;
            AutomationProperties.SetName(this, name);
            IsEnabled = press != null;
            Cursor = press != null ? System.Windows.Input.Cursors.Hand : null;

            var on = kind == Kind.PartOn || kind == Kind.Main;
            fill = kind == Kind.Danger ? Look.DangerBack : on || kind == Kind.Plain ? Look.Select : Brushes.Transparent;
            edge = on ? Look.Focus : Brushes.Transparent;

            var inner = new Grid();
            if (kind == Kind.Tab || kind == Kind.TabOpen)
            {
                line = new Border { Height = 3, Background = kind == Kind.TabOpen ? Look.Hot : Brushes.Transparent, VerticalAlignment = VerticalAlignment.Bottom };
                lineColour = line.Background;
                inner.Children.Add(line);
            }
            var side = kind == Kind.Tab || kind == Kind.TabOpen || kind == Kind.Corner ? 0 : kind == Kind.Part || kind == Kind.PartOn ? 4 : 19;
            inner.Children.Add(new Border { Padding = new Thickness(side, kind == Kind.Line || kind == Kind.Danger ? 11 : 0, side, kind == Kind.Line || kind == Kind.Danger ? 11 : 0), Child = content });
            box = new Border
            {
                MinHeight = height, Background = fill, BorderBrush = edge, BorderThickness = new Thickness(kind == Kind.Tab || kind == Kind.TabOpen || kind == Kind.Corner ? 0 : 1),
                CornerRadius = new CornerRadius(kind == Kind.Line || kind == Kind.Corner ? 0 : kind == Kind.Danger ? 8 : 6), Child = inner
            };
            Content = box;
            if (press != null) Click += (s, e) => press();
        }

        /// <summary>The first and the last row follow the corners of their panel.</summary>
        public void Round(bool top, bool bottom) => box.CornerRadius = new CornerRadius(top ? 8 : 0, top ? 8 : 0, bottom ? 8 : 0, bottom ? 8 : 0);
        public void RoundSide(bool left) => box.CornerRadius = left ? new CornerRadius(8, 0, 0, 8) : new CornerRadius(0, 8, 8, 0);

        public static Tile Button(string key, string text, Kind kind, Action press, double height = Look.ButtonHeight)
        {
            var colour = press == null || kind == Kind.Part ? Look.Muted : kind == Kind.Danger ? Look.Danger : Look.Text;
            var label = Look.Say(text, 16, colour);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            var tile = new Tile(key, text, label, press == null && kind == Kind.Main ? Kind.Plain : kind, press, height);
            if (kind == Kind.Danger) tile.box.CornerRadius = new CornerRadius(6);
            return tile;
        }

        protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
        {
            base.OnPropertyChanged(e);
            if (box == null || !(e.Property == IsMouseOverProperty || e.Property == IsKeyboardFocusedProperty)) return;
            if (e.Property == IsKeyboardFocusedProperty)
                Marked = IsKeyboardFocused && System.Windows.Input.InputManager.Current.MostRecentInputDevice is System.Windows.Input.KeyboardDevice;
            if (line != null) { line.Background = Marked ? Look.Focus : lineColour; return; }
            box.Background = IsMouseOver && fill == Brushes.Transparent ? Look.Over : fill;
            box.BorderBrush = Marked ? Look.Focus : edge;
        }
    }

    /// <summary>The dial of the Live Monitor, from 0 to 100 percent: 250 degrees, starting at 145.</summary>
    internal sealed class Gauge : FrameworkElement
    {
        public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(nameof(Value), typeof(double), typeof(Gauge),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

        public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }

        private const double Middle = 130;
        private static readonly Brush Band = MakeBand();
        private static readonly Pen Ghost = Pen("#1a0b0e", 54), Full = Freeze(new Pen(Band, 54)), Rim = Pen("#ff7a68", 2), Small = Pen("#ff9a8a", 1),
            Large = Pen("#ff7462", 2), Needle = Pen("#fff3ea", 4), Shade = Pen("#071119", 5);

        public Gauge() { Width = 260; Height = 226; }

        private static Pen Pen(string colour, double width) => Freeze(new Pen(Look.Hex(colour), width));
        private static Pen Freeze(Pen p) { p.LineJoin = PenLineJoin.Round; p.Freeze(); return p; }

        private static Brush MakeBand()
        {
            var b = new RadialGradientBrush { MappingMode = BrushMappingMode.Absolute, Center = new Point(Middle, Middle), GradientOrigin = new Point(Middle, Middle), RadiusX = 115, RadiusY = 115 };
            foreach (var stop in new Dictionary<double, string> { [0.52] = "#2a0806", [0.76] = "#4a100c", [1] = "#b52a1e" })
                b.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(stop.Value), stop.Key));
            b.Freeze();
            return b;
        }

        private static Point At(double percent, double radius)
        {
            var a = (145 + percent * 2.5) * Math.PI / 180;
            return new Point(Middle + radius * Math.Cos(a), Middle + radius * Math.Sin(a));
        }

        private static Geometry Arc(double percent, double radius)
        {
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(At(0, radius), false, false);
                c.ArcTo(At(percent, radius), new Size(radius, radius), 0, percent * 2.5 > 180, SweepDirection.Clockwise, true, false);
            }
            g.Freeze();
            return g;
        }

        protected override void OnRender(DrawingContext d)
        {
            var v = Math.Max(0, Math.Min(100, Value));
            d.DrawGeometry(null, Ghost, Arc(100, 88));
            if (v > 0) d.DrawGeometry(null, Full, Arc(v, 88));
            d.DrawGeometry(null, Rim, Arc(100, 115));
            for (var i = 0; i <= 50; i++) d.DrawLine(Small, At(i * 2, 108), At(i * 2, 113));
            for (var i = 0; i <= 100; i += 25) d.DrawLine(Large, At(i, 62), At(i, 114));
            d.DrawLine(Needle, At(v, 62), At(v, 114));
            for (var i = 0; i <= 100; i += 25)
            {
                var t = Letters(i.ToString(), 17);
                var p = At(i, 86);
                var o = t.BuildGeometry(new Point(p.X - t.Width / 2, p.Y - t.Height / 2));
                d.DrawGeometry(null, Shade, o);
                d.DrawGeometry(Look.Text, null, o);
            }
            var n = Letters(Math.Floor(v).ToString(CultureInfo.InvariantCulture) + "%", 34);
            d.DrawText(n, new Point(Middle - n.Width / 2, Middle - n.Height / 2));
        }

        private static FormattedText Letters(string text, double size) => new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(Look.Font, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), size, Look.Text, 1);
    }
}
