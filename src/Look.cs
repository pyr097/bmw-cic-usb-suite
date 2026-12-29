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
        public static readonly Brush Back = Hex("#071119"), Panel = Hex("#0e2233"), Edge = Hex("#1d4a66"), Select = Hex("#14384f"), Focus = Hex("#7fd4ff"),
            Hot = Hex("#ff2a2a"), Caption = Hex("#5fc8f5"), Text = Hex("#eafaff"), Muted = Hex("#8fb4c8"), Danger = Hex("#ff6a5c"), DangerBack = Hex("#2a1416"),
            Over = Hex("#122c41"), Line = Hex("#102a3c");

        public static readonly FontFamily Font =
            new FontFamily(new Uri("pack://application:,,,/BMW-CIC-USB-Suite;component/fonts/"), "./#Montserrat Medium");

        public const double RowHeight = 48;

        public static Brush Hex(string colour)
        {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(colour));
            b.Freeze();
            return b;
        }

        public static TextBlock Say(string text, double size = 17, Brush colour = null, bool wrap = false) => new TextBlock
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

        /// <summary>Two parts side by side. Width 0 shares the space equally.</summary>
        public static Grid Pair(UIElement left, UIElement right, double rightWidth = 0)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = rightWidth > 0 ? new GridLength(rightWidth) : new GridLength(1, GridUnitType.Star) });
            g.Children.Add(left);
            Grid.SetColumn(right, 2);
            g.Children.Add(right);
            return g;
        }

        public static UIElement Head(string title, string status)
        {
            var g = Sides(Say(title, 21, Caption), Say(status, 15));
            g.Height = 44;
            return g;
        }

        public static UIElement Group(string title, string hint = "", bool first = false)
        {
            var g = Sides(Spaced(title, 14, Caption), Say(hint, 14, Muted));
            g.Margin = new Thickness(2, first ? 8 : 30, 2, 12);
            return g;
        }

        /// <summary>Capitals with a little space between the letters, as in the car.</summary>
        public static TextBlock Spaced(string text, double size, Brush colour) =>
            Say(string.Join("\u200A", text.ToUpper(CultureInfo.InvariantCulture).ToCharArray()), size, colour);

        public static Border Row(UIElement left, UIElement right, bool dim = false) => new Border
        {
            Height = RowHeight, CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1), BorderBrush = Edge, Background = Panel,
            Padding = new Thickness(18, 0, 16, 0), Child = Sides(left, right)
        };

        public static UIElement Named(string name, string note) =>
            string.IsNullOrEmpty(note) ? (UIElement)Say(name) : Across(10, Say(name), new Border { Child = Say(note, 14, Muted), Padding = new Thickness(0, 2, 0, 0) });

        public static UIElement Switch(bool on) => new Border
        {
            Width = 46, Height = 24, CornerRadius = new CornerRadius(12), Background = on ? Hot : Edge, VerticalAlignment = VerticalAlignment.Center,
            Child = new Border
            {
                Width = 20, Height = 20, CornerRadius = new CornerRadius(10), Background = Text, Margin = new Thickness(2),
                HorizontalAlignment = on ? HorizontalAlignment.Right : HorizontalAlignment.Left
            }
        };

        public static UIElement Steps(params string[] lines)
        {
            var s = new StackPanel();
            for (var i = 0; i < lines.Length; i++)
            {
                var g = new Grid { Margin = new Thickness(14, 13, 8, 13) };
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26) });
                g.ColumnDefinitions.Add(new ColumnDefinition());
                var n = Say((i + 1).ToString(), 16, Caption);
                n.VerticalAlignment = VerticalAlignment.Top;
                g.Children.Add(n);
                var t = Say(lines[i], 16, null, true);
                Grid.SetColumn(t, 1);
                g.Children.Add(t);
                s.Children.Add(new Border { BorderBrush = Line, BorderThickness = new Thickness(0, 0, 0, 1), Child = g });
            }
            return s;
        }

        public static UIElement Note(string text)
        {
            var t = Say(text, 15, Muted, true);
            t.Margin = new Thickness(18, 0, 18, 0);
            return t;
        }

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
            var t = Say("", size, Muted);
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
        public enum Kind { Plain, Selected, Danger, Tab, TabOpen }

        private static readonly ControlTemplate Bare = new ControlTemplate(typeof(Tile)) { VisualTree = new FrameworkElementFactory(typeof(ContentPresenter)) };

        private readonly Border box;
        private readonly Brush fill, edge;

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

            var tab = kind == Kind.Tab || kind == Kind.TabOpen;
            var on = kind == Kind.Selected || kind == Kind.TabOpen;
            fill = kind == Kind.Tab ? Brushes.Transparent : kind == Kind.Danger ? Look.DangerBack : on ? Look.Select : Look.Panel;
            edge = kind == Kind.Tab ? Brushes.Transparent : kind == Kind.Selected ? Look.Focus : Look.Edge;

            var inner = new Grid();
            if (kind == Kind.Selected)
                inner.Children.Add(new Border { Width = 5, Background = Look.Hot, CornerRadius = new CornerRadius(3, 0, 0, 3), HorizontalAlignment = HorizontalAlignment.Left });
            if (kind == Kind.TabOpen)
                inner.Children.Add(new Border { Height = 3, Background = Look.Hot, VerticalAlignment = VerticalAlignment.Bottom });
            inner.Children.Add(new Border { Padding = new Thickness(18, 0, 16, 0), Child = content });
            box = new Border
            {
                Height = height, Background = fill, BorderBrush = edge, BorderThickness = new Thickness(1),
                CornerRadius = tab ? new CornerRadius(4, 4, 0, 0) : new CornerRadius(4), Child = inner
            };
            Content = box;
            if (press != null) Click += (s, e) => press();
        }

        public static Tile Button(string key, string text, Kind kind, Action press, double height = Look.RowHeight)
        {
            var colour = press == null ? Look.Muted : kind == Kind.Danger ? Look.Danger : Look.Text;
            var label = Look.Say(text, 17, colour);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            return new Tile(key, text, label, press == null && kind == Kind.Selected ? Kind.Plain : kind, press, height);
        }

        protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
        {
            base.OnPropertyChanged(e);
            if (box == null || !(e.Property == IsMouseOverProperty || e.Property == IsKeyboardFocusedProperty)) return;
            box.Background = IsMouseOver && (fill == Look.Panel || fill == Brushes.Transparent) ? Look.Over : fill;
            box.BorderBrush = IsKeyboardFocused ? Look.Focus : edge;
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
