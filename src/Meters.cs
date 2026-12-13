using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Nabiz
{
    /// <summary>Bir değerin ekranda nasıl gösterileceği. Anahtarlar settings.json'a yazılır.</summary>
    internal static class Styles
    {
        public const string Line = "satir", Gauge = "kadran", Ring = "halka", Column = "dikey", Bar = "yatay",
            Led = "led", Cores = "cekirdek", Digits = "rakam", Area = "alan", Heat = "isi";

        /// <summary>Ayarlar listesindeki sırayla.</summary>
        public static readonly string[] All = { Line, Gauge, Ring, Column, Bar, Led, Digits, Area, Heat, Cores };

        /// <summary>Çekirdek barları yalnızca CPU için anlamlı.</summary>
        public static bool Fits(string style, Metric metric) =>
            All.Contains(style) && (style != Cores || metric == Metric.Cpu);

        /// <summary>Panelde yan yana dizilen kutucuklar; diğerleri satırı boydan boya kaplar.</summary>
        public static bool IsTile(string style) =>
            style == Gauge || style == Ring || style == Column || style == Digits || style == Heat;
    }

    /// <summary>0–1 arası bir doluluğu çizen parça.</summary>
    internal abstract class Meter : FrameworkElement
    {
        protected Theme Theme { get; private set; }
        protected Brush Main { get; private set; }
        protected Brush Track { get; private set; }
        protected double Fraction { get; private set; }
        protected bool Alerting { get; private set; }

        private bool _shown;

        /// <summary>Uyarı bölgesinin başladığı doluluk; yoksa NaN.</summary>
        public double AlertFrom = double.NaN;
        /// <summary>Hız değeri: yüksek olması kötü demek değildir, kırmızıya boyanmaz.</summary>
        public bool IsRate;

        /// <returns>Stilin çizimi yoksa (büyük rakam) null.</returns>
        public static Meter Create(string style, Theme theme, Queue<double> history, double minimumScale)
        {
            Meter m;
            switch (style)
            {
                case Styles.Gauge: m = new GaugeMeter(); break;
                case Styles.Ring: m = new RingMeter(); break;
                case Styles.Column: m = new BarMeter(true); break;
                case Styles.Bar: m = new BarMeter(false); break;
                case Styles.Led: m = new LedMeter(); break;
                case Styles.Cores: m = new CoreMeter(); break;
                case Styles.Heat: m = new HeatMeter(); break;
                case Styles.Digits: return null;
                default: m = new Sparkline(history, minimumScale); break;
            }
            m.Theme = theme;
            m.Track = Solid(Color.FromArgb(60, theme.Label.R, theme.Label.G, theme.Label.B));
            m.Main = Solid(theme.Accent);
            return m;
        }

        public void Show(double fraction, bool alerting)
        {
            fraction = double.IsNaN(fraction) ? 0 : Math.Max(0, Math.Min(1, fraction));
            if (_shown && alerting == Alerting && Math.Abs(fraction - Fraction) < 0.0005) return; // gözle görülmez, boşuna çizme
            _shown = true;
            Fraction = fraction;
            if (alerting != Alerting) Main = Solid(alerting ? Theme.Alert : Theme.Accent);
            Alerting = alerting;
            InvalidateVisual();
        }

        protected static SolidColorBrush Solid(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        protected static Color Mix(Color a, Color b, double t) => Color.FromRgb(
            (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));

        protected static Point OnCircle(Point center, double radius, double degrees)
        {
            double rad = degrees * Math.PI / 180;
            return new Point(center.X + radius * Math.Cos(rad), center.Y + radius * Math.Sin(rad));
        }

        protected static void Arc(DrawingContext dc, Brush brush, double thickness, Point center, double radius, double from, double sweep)
        {
            if (sweep <= 0.1 || radius <= 0) return;
            var pen = new Pen(brush, thickness);
            pen.Freeze();
            if (sweep >= 359.9) { dc.DrawEllipse(null, pen, center, radius, radius); return; }
            var shape = new StreamGeometry();
            using (var g = shape.Open())
            {
                g.BeginFigure(OnCircle(center, radius, from), false, false);
                g.ArcTo(OnCircle(center, radius, from + sweep), new Size(radius, radius), 0, sweep > 180, SweepDirection.Clockwise, true, false);
            }
            shape.Freeze();
            dc.DrawGeometry(null, pen, shape);
        }
    }

    /// <summary>İbreli hız kadranı. Yüksekliği genişliğinin 3/4'ü kadardır.</summary>
    internal sealed class GaugeMeter : Meter
    {
        private const double From = 150, Sweep = 240; // derece; sol alttan sağ alta

        protected override void OnRender(DrawingContext dc)
        {
            double size = Math.Min(ActualWidth, ActualHeight / 0.75);
            if (size < 4) return;
            double thickness = Math.Max(2, size * 0.075), radius = size / 2 - thickness / 2;
            var center = new Point(ActualWidth / 2, size / 2);
            bool detailed = size > 45;

            Arc(dc, Track, thickness, center, radius, From, Sweep);
            Arc(dc, Main, thickness, center, radius, From, Sweep * Fraction);
            if (!double.IsNaN(AlertFrom) && AlertFrom < 1)
                Arc(dc, Solid(Theme.Alert), Math.Max(1, thickness * 0.3), center, radius - thickness * 0.95, From + Sweep * AlertFrom, Sweep * (1 - AlertFrom));
            if (detailed)
            {
                var tick = new Pen(Solid(Theme.Label), 1);
                tick.Freeze();
                for (int i = 0; i <= 10; i++)
                {
                    double angle = From + Sweep * i / 10, outer = radius - thickness * 1.3;
                    dc.DrawLine(tick, OnCircle(center, outer, angle), OnCircle(center, outer - size * (i % 5 == 0 ? 0.07 : 0.035), angle));
                }
            }
            double needleAngle = From + Sweep * Fraction, hub = Math.Max(1.5, size * 0.045);
            Brush needle = Solid(Alerting ? Theme.Alert : Theme.Value);
            var shape = new StreamGeometry();
            using (var g = shape.Open())
            {
                g.BeginFigure(OnCircle(center, radius - thickness * 0.8, needleAngle), true, true);
                g.LineTo(OnCircle(center, hub * 0.75, needleAngle + 90), false, false);
                g.LineTo(OnCircle(center, hub * 0.75, needleAngle - 90), false, false);
            }
            shape.Freeze();
            dc.DrawGeometry(needle, null, shape);
            dc.DrawEllipse(needle, null, center, hub, hub);
        }
    }

    internal sealed class RingMeter : Meter
    {
        protected override void OnRender(DrawingContext dc)
        {
            double size = Math.Min(ActualWidth, ActualHeight);
            if (size < 4) return;
            double thickness = Math.Max(2, size * 0.1), radius = (size - thickness) / 2;
            var center = new Point(ActualWidth / 2, ActualHeight / 2);
            Arc(dc, Track, thickness, center, radius, -90, 360);
            Arc(dc, Main, thickness, center, radius, -90, 360 * Fraction);
        }
    }

    internal sealed class BarMeter : Meter
    {
        private readonly bool _vertical;
        public BarMeter(bool vertical) { _vertical = vertical; }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight;
            if (w < 1 || h < 1) return;
            double round = Math.Min(3, Math.Min(w, h) / 2);
            dc.DrawRoundedRectangle(Track, null, new Rect(0, 0, w, h), round, round);
            var fill = _vertical ? new Rect(0, h * (1 - Fraction), w, h * Fraction) : new Rect(0, 0, w * Fraction, h);
            dc.PushClip(new RectangleGeometry(new Rect(0, 0, w, h), round, round));
            dc.DrawRectangle(Main, null, fill);
            if (!double.IsNaN(AlertFrom) && AlertFrom < 1)
            {
                Brush mark = Solid(Theme.Alert);
                dc.DrawRectangle(mark, null, _vertical ? new Rect(0, h * (1 - AlertFrom), w, 1) : new Rect(w * AlertFrom, 0, 1, h));
            }
            dc.Pop();
        }
    }

    internal sealed class LedMeter : Meter
    {
        private const int Count = 10;
        private static readonly Color Green = Color.FromRgb(0x35, 0xC7, 0x6B), Yellow = Color.FromRgb(0xF2, 0xB7, 0x2B), Red = Color.FromRgb(0xF0, 0x50, 0x45);

        protected override void OnRender(DrawingContext dc)
        {
            double gap = Math.Max(1, ActualWidth * 0.018), width = (ActualWidth - gap * (Count - 1)) / Count;
            if (width <= 0) return;
            for (int i = 0; i < Count; i++)
            {
                Color c = IsRate ? Theme.Accent : i < 6 ? Green : i < 8 ? Yellow : Red;
                // Sıradaki LED, doluluğu kadar yanar.
                c.A = (byte)(50 + 205 * Math.Max(0, Math.Min(1, Fraction * Count - i)));
                dc.DrawRoundedRectangle(Solid(c), null, new Rect(i * (width + gap), 0, width, ActualHeight), 1, 1);
            }
        }
    }

    /// <summary>Her mantıksal çekirdek için bir dikey bar.</summary>
    internal sealed class CoreMeter : Meter
    {
        private double[] _cores = new double[0];

        /// <param name="percents">0–100; henüz ölçülmediyse null.</param>
        public void SetCores(double[] percents)
        {
            percents = percents ?? new double[0];
            if (percents.SequenceEqual(_cores)) return;
            _cores = percents;
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            int n = _cores.Length;
            if (n == 0 || ActualWidth <= 0) return;
            double slot = ActualWidth / n, gap = Math.Min(3, slot * 0.25);
            Brush normal = Solid(Theme.Accent), alert = Solid(Theme.Alert);
            for (int i = 0; i < n; i++)
            {
                double load = Math.Max(0, Math.Min(1, _cores[i] / 100)), x = i * slot + gap / 2, height = Math.Max(1, ActualHeight * load);
                dc.DrawRectangle(Track, null, new Rect(x, 0, slot - gap, ActualHeight));
                dc.DrawRectangle(load >= AlertFrom ? alert : normal, null, new Rect(x, ActualHeight - height, slot - gap, height));
            }
        }
    }

    /// <summary>Yüke göre renk değiştiren kutu. Yazısını üstüne koyan taraf <see cref="TextColor"/> kullanır.</summary>
    internal sealed class HeatMeter : Meter
    {
        private static readonly Color Cool = Color.FromRgb(0x1F, 0x8A, 0x4C), Warm = Color.FromRgb(0xE3, 0xB0, 0x23), Hot = Color.FromRgb(0xC9, 0x2A, 0x2A);

        private Color Fill => IsRate ? Mix(Mix(Theme.Background, Theme.Accent, 0.2), Theme.Accent, Fraction)
            : Fraction < 0.5 ? Mix(Cool, Warm, Fraction * 2) : Mix(Warm, Hot, Fraction * 2 - 1);

        public Color TextColor
        {
            get
            {
                // WCAG göreli parlaklığı: siyah ve beyazdan karşıtlığı yüksek olanı seç.
                double Linear(byte v) { double s = v / 255.0; return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4); }
                Color c = Fill;
                double luminance = 0.2126 * Linear(c.R) + 0.7152 * Linear(c.G) + 0.0722 * Linear(c.B);
                return luminance > 0.179 ? Color.FromRgb(0x0B, 0x0E, 0x14) : Colors.White;
            }
        }

        protected override void OnRender(DrawingContext dc)
        {
            double round = Math.Min(5, ActualHeight * 0.2);
            dc.DrawRoundedRectangle(Solid(Fill), null, new Rect(0, 0, ActualWidth, ActualHeight), round, round);
        }
    }

    /// <summary>Ayarlar penceresindeki stil listesinde görünen küçük örnek.</summary>
    public sealed class StyleIcon : Decorator
    {
        public static readonly DependencyProperty StyleKeyProperty = DependencyProperty.Register(
            nameof(StyleKey), typeof(string), typeof(StyleIcon), new PropertyMetadata(null, (d, e) => ((StyleIcon)d).Build((string)e.NewValue)));

        public string StyleKey { get => (string)GetValue(StyleKeyProperty); set => SetValue(StyleKeyProperty, value); }

        private void Build(string key)
        {
            if (key == null) { Child = null; return; }
            Theme theme = Themes.BuiltIn[0];
            var sample = new Queue<double>(new double[] { 20, 35, 25, 60, 45, 80, 55, 62 });
            Meter meter = Meter.Create(key, theme, sample, 100);
            if (meter == null)
            {
                Child = new TextBlock
                {
                    Text = "62", FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(theme.Accent),
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                };
                return;
            }
            if (meter is Sparkline line) line.Points = sample.Count;
            if (meter is CoreMeter cores) cores.SetCores(new double[] { 35, 90, 50, 20, 70, 40 });
            if (meter is BarMeter && key == Styles.Column) meter.Width = 8;
            if (key == Styles.Bar) meter.Height = 7;
            if (key == Styles.Led) meter.Height = 9;
            if (key == Styles.Line) meter.Height = 10;
            if (key == Styles.Heat) meter.Width = 20;
            meter.Show(0.62, false);
            Child = meter;
        }
    }
}
