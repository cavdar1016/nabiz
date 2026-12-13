using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using Screen = System.Windows.Forms.Screen;

namespace Nabiz
{
    /// <summary>Her zaman üstte duran, odak çalmayan monitör penceresi.</summary>
    internal sealed class OverlayWindow : Window
    {
        /// <summary>Ekrandaki bir satır. GPU dışındaki her değer tek satırdır; her ekran kartı ayrı satır olur.</summary>
        private sealed class Row
        {
            public Metric Metric;
            public string Key, Name, ShortName, Style;
            public int Gpu = -1; // Snapshot.Gpus sırası; -1: kart satırı değil
            public readonly Run Number = new Run(), Unit = new Run(), Detail = new Run();
            public string UnitPrefix = " ", DetailPrefix = "";
            public TextBlock Value;
            public double Amount; // son ölçüm
            public bool Alert;
            public Glide Level;   // çizimin doluluğu
            public bool GraphMoves; // son ölçümde grafiğe yeni nokta eklendi
            public Color? Ink; // ısı kutusundaki yazının şu anki rengi
            public Meter Meter; // büyük rakamda ve grafiksiz satırda null
            public readonly List<TextBlock> OnHeat = new List<TextBlock>(); // ısı kutusunun üstündeki yazılar
        }

        private static readonly uint OwnPid = (uint)Process.GetCurrentProcess().Id;
        private const double Megabyte = 1024 * 1024;
        private const int HistoryLength = 120;
        private const double ValueFrameMs = 15, GraphFrameMs = 45;
        // Hareket ölçüm aralığından önce biter; kalan sürede ekran durur, göz yorulmaz.
        private const double GlideShare = 0.86, GraphShare = 0.75, MaxGlideMs = 1050;

        private readonly AppSettings _settings;
        private readonly Dictionary<string, Queue<double>> _history = new Dictionary<string, Queue<double>>();
        private List<Row> _rows = new List<Row>();
        private readonly Border _frame = new Border();
        private Snapshot _latest = new Snapshot();
        private Theme _theme;
        private Brush _valueBrush, _alertBrush, _labelBrush;
        private readonly Stopwatch _sinceUpdate = Stopwatch.StartNew();
        private double _lastFrame, _lastGraph;
        private bool _framing, _settled;
        private Glide[] _cores = new Glide[0];
        private IntPtr _hwnd, _hook;
        private Native.WinEventProc _foregroundChanged; // GC toplamasın diye alanda tutulur

        public event Action Moved, SettingsRequested, MenuRequested, GpusChanged;

        public Gpu[] Gpus => _latest.Gpus;

        public OverlayWindow(AppSettings settings, Gpu[] gpus)
        {
            _settings = settings;
            _latest.Gpus = gpus;
            Title = "Nabız";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            SizeToContent = SizeToContent.WidthAndHeight;
            UseLayoutRounding = true;
            FontFamily = new FontFamily("Segoe UI");
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            Content = _frame;

            BuildContent();

            SourceInitialized += OnSourceInitialized;
            IsVisibleChanged += (s, e) => { if (!IsVisible) StopFrames(); };
            Closed += (s, e) => { if (_hook != IntPtr.Zero) Native.UnhookWinEvent(_hook); };
            MouseLeftButtonDown += OnLeftDown;
            MouseRightButtonUp += (s, e) => MenuRequested?.Invoke();
        }

        // --- Pencere davranışı ---

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            ApplyWindowStyle();
            // Görev çubuğu gibi başka "üstte" pencereler öne geçince tekrar en üste çık.
            _foregroundChanged = (hook, ev, hwnd, obj, child, thread, time) => BringToTop();
            _hook = Native.SetWinEventHook(Native.EVENT_SYSTEM_FOREGROUND, Native.EVENT_SYSTEM_FOREGROUND,
                IntPtr.Zero, _foregroundChanged, 0, 0, 2 /* kendi sürecimizi atla */);
        }

        private void ApplyWindowStyle()
        {
            if (_hwnd == IntPtr.Zero) return;
            int style = Native.GetWindowLong(_hwnd, Native.GWL_EXSTYLE) | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE;
            style = _settings.Locked ? style | Native.WS_EX_TRANSPARENT : style & ~Native.WS_EX_TRANSPARENT;
            Native.SetWindowLong(_hwnd, Native.GWL_EXSTYLE, style);
        }

        private void BringToTop()
        {
            if (IsVisible)
                Native.SetWindowPos(_hwnd, Native.HWND_TOPMOST, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
        }

        /// <summary>
        /// Başka bir "hep üstte" pencere, odak değişmeden de üstümüze açılabilir. Menü ve ipuçları geçici
        /// olduğundan onların önüne geçilmez.
        /// </summary>
        private bool IsCovered()
        {
            Native.GetWindowRect(_hwnd, out var me);
            var name = new StringBuilder(64);
            for (IntPtr w = Native.GetWindow(_hwnd, Native.GW_HWNDPREV); w != IntPtr.Zero; w = Native.GetWindow(w, Native.GW_HWNDPREV))
            {
                if (!Native.IsWindowVisible(w) || !Native.GetWindowRect(w, out var r)) continue;
                if (r.Left >= me.Right || r.Right <= me.Left || r.Top >= me.Bottom || r.Bottom <= me.Top) continue;
                Native.GetWindowThreadProcessId(w, out uint pid);
                if (pid == OwnPid) continue;
                Native.GetClassNameW(w, name, name.Capacity);
                string cls = name.ToString();
                if (cls != "#32768" && cls != "tooltips_class32") return true;
            }
            return false;
        }

        private void OnLeftDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2) { SettingsRequested?.Invoke(); return; }
            DragMove();
            StorePosition();
        }

        private void StorePosition()
        {
            Native.GetWindowRect(_hwnd, out var r);
            if (_settings.X == r.Left && _settings.Y == r.Top) return;
            _settings.X = r.Left;
            _settings.Y = r.Top;
            Moved?.Invoke();
        }

        /// <summary>Kayıtlı konuma gider; kayıt yoksa ana ekranın sağ üstüne yerleşir.</summary>
        public void RestorePosition()
        {
            if (_hwnd == IntPtr.Zero) return;
            Native.GetWindowRect(_hwnd, out var r);
            if (_settings.X is int x && _settings.Y is int y) { MoveInside(x, y); return; }
            var area = Screen.PrimaryScreen.WorkingArea;
            MoveInside(area.Right - (r.Right - r.Left) - 16, area.Top + 16);
        }

        /// <summary>Verilen noktaya taşır; ekran dışında kalıyorsa (monitör çıkarılmış vb.) en yakın ekrana çeker.</summary>
        private void MoveInside(int x, int y)
        {
            Native.GetWindowRect(_hwnd, out var r);
            int w = r.Right - r.Left, h = r.Bottom - r.Top;
            var screen = Screen.FromRectangle(new System.Drawing.Rectangle(x, y, w, h)).Bounds;
            x = Math.Max(screen.Left, Math.Min(x, screen.Right - w));
            y = Math.Max(screen.Top, Math.Min(y, screen.Bottom - h));
            Native.SetWindowPos(_hwnd, IntPtr.Zero, x, y, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
        }

        // --- Ayarlar ---

        /// <summary>Ayar değişikliğini uygular. Boyut değişirse pencere yakın olduğu ekran kenarında kalır.</summary>
        public void ApplySettings()
        {
            Native.GetWindowRect(_hwnd, out var before);
            ApplyWindowStyle();
            BuildContent();
            if (_hwnd == IntPtr.Zero) return;
            UpdateLayout();
            Native.GetWindowRect(_hwnd, out var after);

            var screen = Screen.FromHandle(_hwnd).Bounds;
            int x = before.Left, y = before.Top;
            if (before.Left + before.Right > screen.Left + screen.Right) x = before.Right - (after.Right - after.Left);
            if (before.Top + before.Bottom > screen.Top + screen.Bottom) y = before.Bottom - (after.Bottom - after.Top);
            MoveInside(x, y);
            if (_settings.X != null) StorePosition();
        }

        private void BuildContent()
        {
            _theme = Themes.Resolve(_settings);
            _valueBrush = Frozen(_theme.Value);
            _alertBrush = Frozen(_theme.Alert);
            _labelBrush = Frozen(_theme.Label);

            FontSize = _settings.FontSize;
            _frame.Opacity = 1 - _settings.Transparency / 100.0;
            // Alfa 0 olan yer fare tıklamasını almaz; tam şeffafken de sürüklenebilsin diye en az 1.
            byte alpha = (byte)Math.Max(1, Math.Round(255 * (1 - _settings.BackgroundTransparency / 100.0)));
            var bg = _theme.Background;
            _frame.Background = Frozen(Color.FromArgb(alpha, bg.R, bg.G, bg.B));
            _frame.CornerRadius = new CornerRadius(FontSize * 0.45);

            bool bar = _settings.Layout == "bar";
            _frame.Padding = bar
                ? new Thickness(FontSize * 0.8, FontSize * 0.25, FontSize * 0.8, FontSize * 0.3)
                : new Thickness(FontSize * 0.85, FontSize * 0.55, FontSize * 0.85, FontSize * 0.6);

            var before = _rows;
            _rows = ChooseRows();
            foreach (string gone in _history.Keys.Except(_rows.Select(r => r.Key)).ToList()) _history.Remove(gone);
            foreach (Row row in _rows) if (!_history.ContainsKey(row.Key)) _history[row.Key] = new Queue<double>();
            UIElement content = _rows.Count == 0
                ? new TextBlock { Text = Texts.Now.NothingSelected, Foreground = _labelBrush }
                : bar ? BuildBar() : BuildPanel();
            // Arka plan silikleşince yazı, altındaki pencereden gölgeyle ayrılır.
            content.Effect = _settings.BackgroundTransparency >= 50
                ? new DropShadowEffect { Color = bg, BlurRadius = 4, ShadowDepth = 0, Opacity = 1 }
                : null;
            _frame.Child = content;

            // Ayar değişince değerler sıfırdan başlamasın, kaldığı yerden sürsün.
            foreach (Row row in _rows)
            {
                Row old = before.FirstOrDefault(r => r.Key == row.Key);
                if (old == null) continue;
                row.Amount = old.Amount;
                row.Level.JumpTo(FractionOf(row));
            }
            WriteTexts();
            DrawMeters(1, 1);
        }

        private List<Row> ChooseRows()
        {
            var rows = new List<Row>();
            foreach (Metric m in _settings.EnabledMetrics())
            {
                string style = _settings.StyleOf(m);
                if (m != Metric.Gpu || _latest.Gpus.Length == 0)
                {
                    rows.Add(new Row { Metric = m, Key = m.ToString(), Style = style, Name = Texts.Now.MetricName(m), ShortName = Texts.Now.ShortMetricName(m) });
                    continue;
                }
                for (int i = 0; i < _latest.Gpus.Length; i++)
                {
                    Gpu gpu = _latest.Gpus[i];
                    if (_latest.Gpus.Length > 1 && _settings.HiddenGpus.Contains(gpu.Id)) continue;
                    string name = _latest.Gpus.Length > 1 ? "GPU " + i : "GPU";
                    rows.Add(new Row { Metric = m, Key = "Gpu:" + gpu.Id, Gpu = i, Style = style, Name = name, ShortName = name });
                }
            }
            return rows;
        }

        // --- Dikey panel: kutucuklar yan yana, diğer stiller boydan boya ---

        private UIElement BuildPanel()
        {
            var stack = new StackPanel();
            Grid.SetIsSharedSizeScope(stack, true); // satırların sütunları hizalı kalsın
            for (int i = 0; i < _rows.Count;)
            {
                if (!Styles.IsTile(_rows[i].Style)) { stack.Children.Add(BuildWide(_rows[i++])); continue; }
                var tiles = new List<Row>();
                while (i < _rows.Count && Styles.IsTile(_rows[i].Style)) tiles.Add(_rows[i++]);
                foreach (FrameworkElement line in BuildTiles(tiles))
                {
                    bool first = stack.Children.Count == 0;
                    stack.Children.Add(line);
                    line.Margin = new Thickness(0, first ? FontSize * 0.15 : FontSize * 0.45, 0, 0);
                }
                if (i < _rows.Count) ((FrameworkElement)stack.Children[stack.Children.Count - 1]).Margin =
                    new Thickness(0, stack.Children.Count == 1 ? FontSize * 0.15 : FontSize * 0.45, 0, FontSize * 0.45);
            }
            return stack;
        }

        private UIElement BuildWide(Row row)
        {
            bool tall = row.Style == Styles.Area || row.Style == Styles.Cores;
            var label = Label(row.Name, 1);
            label.Margin = new Thickness(0, 0, FontSize * 0.9, 0);
            var value = ValueCell(row);

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, SharedSizeGroup = "Etiket" });
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, SharedSizeGroup = "Deger" });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Place(grid, label, 0, 0);
            Place(grid, value, 0, 2);

            if (row.Style == Styles.Line && !_settings.ShowGraph) return grid;
            Meter meter = AddMeter(row);
            meter.MinWidth = FontSize * 5;
            if (tall)
            {
                meter.Height = FontSize * 2.6;
                meter.Margin = new Thickness(0, FontSize * 0.15, 0, FontSize * 0.4);
                Grid.SetColumnSpan(meter, 3);
                Place(grid, meter, 1, 0);
            }
            else
            {
                meter.Margin = new Thickness(0, 2, FontSize * 0.7, 2);
                if (row.Style != Styles.Line) { meter.Height = FontSize * (row.Style == Styles.Led ? 0.8 : 0.6); meter.VerticalAlignment = VerticalAlignment.Center; }
                Place(grid, meter, 0, 1);
            }
            return grid;
        }

        /// <summary>Kutucukları, her satırda birbirine yakın sayıda olacak şekilde böler.</summary>
        private IEnumerable<FrameworkElement> BuildTiles(List<Row> tiles)
        {
            double widest = tiles.Max(t => TileWidth(t.Style));
            int fit = Math.Max(1, (int)(20 / widest));
            int lines = (tiles.Count + fit - 1) / fit, perLine = (tiles.Count + lines - 1) / lines;
            for (int start = 0; start < tiles.Count; start += perLine)
            {
                var line = new UniformGrid { Rows = 1 };
                foreach (Row row in tiles.Skip(start).Take(perLine))
                {
                    FrameworkElement tile = BuildTile(row, perLine <= 2);
                    tile.MinWidth = FontSize * TileWidth(row.Style);
                    tile.VerticalAlignment = VerticalAlignment.Bottom;
                    line.Children.Add(tile);
                }
                yield return line;
            }
        }

        /// <summary>Yazı boyutu cinsinden; en geniş değer bu genişliğe sığar, rakam değiştikçe pencere oynamaz.</summary>
        private static double TileWidth(string style)
        {
            switch (style)
            {
                case Styles.Gauge: return 6.6;
                case Styles.Ring: return 6.2;
                case Styles.Digits: return 6.4;
                case Styles.Heat: return 4.9;
                default: return 3.9;
            }
        }

        private FrameworkElement BuildTile(Row row, bool large)
        {
            bool rate = !IsPercent(row.Metric);
            var stack = new StackPanel();
            TextBlock number;
            Meter meter;
            switch (row.Style)
            {
                case Styles.Gauge:
                    meter = AddMeter(row);
                    meter.Width = FontSize * (large ? 7.6 : 6);
                    meter.Height = meter.Width * 0.75;
                    number = Number(row, 1.1, 0.7, false);
                    number.Margin = new Thickness(0, -FontSize * 1.05, 0, 0); // kadranın altındaki boşluğa otursun
                    stack.Children.Add(meter);
                    stack.Children.Add(number);
                    stack.Children.Add(CaptionWithUnit(row, number));
                    break;
                case Styles.Ring:
                    meter = AddMeter(row);
                    meter.Width = meter.Height = FontSize * (large ? 6.2 : 5.2);
                    number = Number(row, 1.1, 0.7, rate);
                    number.VerticalAlignment = VerticalAlignment.Center;
                    var ring = new Grid();
                    ring.Children.Add(meter);
                    ring.Children.Add(number);
                    stack.Children.Add(ring);
                    var below = Caption(row, row.Name);
                    below.Margin = new Thickness(0, FontSize * 0.15, 0, 0);
                    stack.Children.Add(below);
                    break;
                case Styles.Column:
                    meter = AddMeter(row);
                    meter.Width = FontSize * 1.7;
                    meter.Height = FontSize * 5;
                    meter.Margin = new Thickness(0, FontSize * 0.2, 0, FontSize * 0.15);
                    stack.Children.Add(Centered(Label(row.ShortName, 0.85)));
                    stack.Children.Add(meter);
                    stack.Children.Add(Number(row, 1, 0.75, true));
                    break;
                case Styles.Digits:
                    number = Number(row, 2.2, 1, false);
                    stack.Children.Add(number);
                    stack.Children.Add(CaptionWithUnit(row, number));
                    break;
                default: // ısı kutusu
                    meter = AddMeter(row);
                    row.OnHeat.Add(Label(row.ShortName, 0.85));
                    row.OnHeat.Add(Number(row, 1.15, 0.65, true));
                    foreach (TextBlock text in row.OnHeat) stack.Children.Add(Centered(text));
                    stack.VerticalAlignment = VerticalAlignment.Center;
                    var box = new Grid { Height = FontSize * 4.2 };
                    box.Children.Add(meter);
                    box.Children.Add(stack);
                    return new Border { Padding = new Thickness(FontSize * 0.15), Child = box };
            }
            return stack;
        }

        // --- Yatay bar: her değer "etiket, küçük çizim, sayı" ---

        private UIElement BuildBar()
        {
            var stack = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (Row row in _rows)
            {
                var label = Label(row.ShortName, 1);
                label.Margin = new Thickness(stack.Children.Count == 0 ? 0 : FontSize * 1.2, 0, FontSize * 0.45, 0);
                stack.Children.Add(label);
                if (row.Style != Styles.Digits && (row.Style != Styles.Line || _settings.ShowGraph))
                {
                    Meter meter = AddMeter(row);
                    Size size = MiniSize(row.Style);
                    meter.Width = FontSize * size.Width;
                    meter.Height = FontSize * size.Height;
                    meter.VerticalAlignment = VerticalAlignment.Center;
                    meter.Margin = new Thickness(0, 0, FontSize * 0.35, 0);
                    stack.Children.Add(meter);
                }
                stack.Children.Add(ValueCell(row, row.Style == Styles.Digits ? 1.5 : 1));
            }
            return stack;
        }

        private Size MiniSize(string style)
        {
            switch (style)
            {
                case Styles.Gauge: return new Size(2.6, 1.95);
                case Styles.Ring: return new Size(1.6, 1.6);
                case Styles.Column: return new Size(0.6, 1.5);
                case Styles.Bar: return new Size(4.5, 0.6);
                case Styles.Led: return new Size(5, 0.8);
                case Styles.Cores: return new Size(Math.Max(3.5, Math.Min(12, Environment.ProcessorCount * 0.5)), 1.4);
                case Styles.Area: return new Size(5.5, 1.4);
                case Styles.Heat: return new Size(1.4, 1.2);
                default: return new Size(2.8, 1.2);
            }
        }

        // --- Ortak parçalar ---

        private Meter AddMeter(Row row)
        {
            bool percent = IsPercent(row.Metric);
            row.Meter = Meter.Create(row.Style, _theme, _history[row.Key], percent ? 100 : Megabyte);
            row.Meter.IsRate = !percent;
            if (percent && _settings.AlertEnabled) row.Meter.AlertFrom = _settings.AlertPercent / 100.0;
            return row.Meter;
        }

        private TextBlock Label(string text, double scale) => new TextBlock
        {
            Text = text, Foreground = _labelBrush, FontSize = FontSize * scale, VerticalAlignment = VerticalAlignment.Center,
        };

        private static TextBlock Centered(TextBlock text)
        {
            text.HorizontalAlignment = HorizontalAlignment.Center;
            text.TextAlignment = TextAlignment.Center;
            return text;
        }

        /// <summary>Kutucuğun alt yazısı; RAM'de kullanılan miktar da yazar.</summary>
        private TextBlock Caption(Row row, string name)
        {
            var caption = Centered(Label("", 0.85));
            caption.Inlines.Add(new Run(name));
            if (row.Metric == Metric.Ram) { row.DetailPrefix = " "; caption.Inlines.Add(row.Detail); }
            return caption;
        }

        /// <summary>Birim sayının yanına sığmadığında onu alt yazıya taşır: "Ağ ↓ MB/sn".</summary>
        private TextBlock CaptionWithUnit(Row row, TextBlock number)
        {
            if (IsPercent(row.Metric)) return Caption(row, row.Name);
            TextBlock caption = Caption(row, row.ShortName);
            number.Inlines.Remove(row.Unit);
            row.Unit.FontSize = caption.FontSize;
            row.Unit.FontWeight = FontWeights.Normal;
            caption.Inlines.Add(row.Unit);
            return caption;
        }

        private TextBlock Number(Row row, double scale, double unitScale, bool unitBelow)
        {
            var text = Centered(new TextBlock { FontWeight = FontWeights.SemiBold, FontSize = FontSize * scale });
            row.Unit.FontSize = FontSize * scale * unitScale;
            row.UnitPrefix = unitBelow ? "" : " ";
            text.Inlines.Add(row.Number);
            if (unitBelow && !IsPercent(row.Metric)) text.Inlines.Add(new LineBreak());
            text.Inlines.Add(row.Unit);
            row.Value = text;
            return text;
        }

        private FrameworkElement ValueCell(Row row, double scale = 1)
        {
            var cell = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            if (row.Metric == Metric.Ram)
            {
                var detail = Label("", 1);
                detail.Inlines.Add(row.Detail);
                detail.Margin = new Thickness(0, 0, FontSize * 0.5, 0);
                cell.Children.Add(detail);
            }
            cell.Children.Add(Number(row, scale, 1, false));
            // En geniş metne göre yer ayır ki rakam değiştikçe pencere titremesin.
            var holder = new Grid { MinWidth = WidestValue(row.Metric, scale), VerticalAlignment = VerticalAlignment.Center };
            holder.Children.Add(cell);
            return holder;
        }

        private double WidestValue(Metric m, double scale)
        {
            double Measure(string text, FontWeight weight, double size)
            {
                var t = new TextBlock { Text = text, FontFamily = FontFamily, FontSize = size, FontWeight = weight };
                TextOptions.SetTextFormattingMode(t, TextFormattingMode.Display);
                t.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                return Math.Ceiling(t.DesiredSize.Width) + 1;
            }
            if (!IsPercent(m)) return Measure(Rate(m, InBits(m) ? 88.8e6 / 8 : 88.8 * Megabyte, out string unit) + " " + unit, FontWeights.SemiBold, FontSize * scale);
            double percent = Measure(Texts.Now.Percent(100), FontWeights.SemiBold, FontSize * scale);
            return m == Metric.Ram ? percent + FontSize * 0.5 + Measure(Gigabytes(88.8 * 1024 * Megabyte), FontWeights.Normal, FontSize) : percent;
        }

        private static void Place(Grid grid, UIElement child, int row, int column)
        {
            Grid.SetRow(child, row);
            Grid.SetColumn(child, column);
            grid.Children.Add(child);
        }

        // --- Değerler ---

        public void Update(Snapshot snapshot)
        {
            bool gpusChanged = snapshot.Gpus != _latest.Gpus;
            _latest = snapshot;
            if (gpusChanged) { ApplySettings(); GpusChanged?.Invoke(); }
            double reached = GlideProgress();
            foreach (Row row in _rows)
            {
                var r = ReadingOf(row);
                row.GraphMoves = r.State == ReadingState.Ok;
                if (row.GraphMoves)
                {
                    var history = _history[row.Key];
                    history.Enqueue(r.Value);
                    while (history.Count > HistoryLength) history.Dequeue();
                }
                row.Amount = row.GraphMoves ? r.Value : 0;
                row.Level.Retarget(FractionOf(row), reached);
                (row.Meter as Sparkline)?.Advance();
            }
            int coreCount = snapshot.Cores?.Length ?? 0;
            if (_cores.Length != coreCount) _cores = new Glide[coreCount];
            for (int i = 0; i < coreCount; i++) _cores[i].Retarget(snapshot.Cores[i] / 100, reached);

            _sinceUpdate.Restart();
            WriteTexts();
            if (_settings.Animate && IsVisible) StartFrames();
            else { StopFrames(); DrawMeters(1, 1); }
            if (IsVisible && IsCovered()) BringToTop();
        }

        // --- Animasyon: iki ölçüm arasını doldurur, işi bitince ekran çizimini tamamen bırakır ---

        private double GlideProgress() => !_settings.Animate ? 1
            : Math.Min(1, _sinceUpdate.Elapsed.TotalMilliseconds / Math.Min(MaxGlideMs, _settings.IntervalMs * GlideShare));

        private void StartFrames()
        {
            _settled = false;
            _lastFrame = _lastGraph = -1000;
            if (_framing) return;
            _framing = true;
            CompositionTarget.Rendering += OnFrame;
        }

        private void StopFrames()
        {
            if (!_framing) return;
            _framing = false;
            CompositionTarget.Rendering -= OnFrame;
        }

        private void OnFrame(object sender, EventArgs e)
        {
            double now = _sinceUpdate.Elapsed.TotalMilliseconds;
            // Değerler oturduktan sonra yalnızca grafikler yavaşça kayar; ona daha az kare yeter.
            if (now - _lastFrame < (_settled ? GraphFrameMs : ValueFrameMs)) return;
            _lastFrame = now;

            double graph = Math.Min(1, now / (_settings.IntervalMs * GraphShare));
            bool moveGraphs = now - _lastGraph >= GraphFrameMs || graph >= 1;
            if (moveGraphs) _lastGraph = now;
            if (!_settled)
            {
                double t = GlideProgress();
                DrawMeters(t, moveGraphs ? graph : (double?)null);
                _settled = t >= 1;
            }
            else if (moveGraphs) foreach (Row row in _rows) (row.Meter as Sparkline)?.Scroll(row.GraphMoves ? graph : 1);

            if (_settled && (graph >= 1 || !_rows.Any(r => r.Meter is Sparkline))) StopFrames();
        }

        /// <summary>Henüz ölçülmemişse State = Waiting.</summary>
        private Reading ReadingOf(Row row)
        {
            if (row.Gpu >= 0) return row.Gpu < _latest.GpuLoads.Length ? _latest.GpuLoads[row.Gpu] : default;
            _latest.Values.TryGetValue(row.Metric, out var r);
            return r;
        }

        private double FractionOf(Row row) => row.Amount / (IsPercent(row.Metric) ? 100 : Ceiling(row));

        /// <summary>Yazılar animasyonsuzdur: ölçüm gelince doğrudan yeni değeri gösterir.</summary>
        private void WriteTexts()
        {
            foreach (Row row in _rows)
            {
                var r = ReadingOf(row);
                bool ok = r.State == ReadingState.Ok, percent = IsPercent(row.Metric);
                string number = r.State == ReadingState.Unavailable ? "N/A" : "–", unit = "";
                if (ok && percent) number = Texts.Now.Percent((int)Math.Round(r.Value));
                else if (ok) number = Rate(row.Metric, r.Value, out unit);
                row.Number.Text = number;
                row.Unit.Text = unit.Length > 0 ? row.UnitPrefix + unit : "";
                if (row.Metric == Metric.Ram)
                    row.Detail.Text = ok ? row.DetailPrefix + Gigabytes(r.UsedBytes) : "";

                row.Alert = ok && percent && _settings.AlertEnabled && Math.Round(r.Value) >= _settings.AlertPercent;
                if (row.OnHeat.Count == 0) row.Value.Foreground = row.Alert ? _alertBrush : _valueBrush;
            }
        }

        /// <param name="glide">Çizimlerin eski değerden yeni değere ilerlemesi, 0–1.</param>
        /// <param name="graph">Grafiklerin yeni noktaya kayması, 0–1; null ise bu karede grafik çizilmez.</param>
        private void DrawMeters(double glide, double? graph)
        {
            foreach (Row row in _rows)
            {
                if (row.Meter is Sparkline line)
                {
                    if (graph == null) continue;
                    line.Show(0, row.Alert);
                    line.Scroll(row.GraphMoves ? graph.Value : 1);
                    continue;
                }
                row.Meter?.Show(row.Level.At(glide), row.Alert);
                if (row.Meter is CoreMeter cores) cores.SetCores(_cores.Select(c => c.At(glide) * 100).ToArray());
                if (row.Meter is HeatMeter heat && row.OnHeat.Count > 0 && row.Ink != heat.TextColor)
                {
                    row.Ink = heat.TextColor; // kutunun o anki renginde okunur kalsın
                    foreach (TextBlock text in row.OnHeat) text.Foreground = Frozen(heat.TextColor);
                }
            }
        }

        /// <summary>Hızlarda "tam dolu" sayılan nokta: kullanıcının yazdığı sınır, yoksa son dönemin en yükseği.</summary>
        private double Ceiling(Row row)
        {
            double limit = _settings.LimitOf(row.Metric);
            if (limit > 0) return limit;
            var history = _history[row.Key];
            double peak = history.Count == 0 ? 0 : history.Max() / Megabyte;
            // 1, 2, 5, 10, 20, 50… basamakları: tavan her ölçümde değil, ancak basamak değişince oynar.
            double step = 1;
            for (int i = 0; step < peak; i++) step *= i % 3 == 1 ? 2.5 : 2;
            return step * Megabyte;
        }

        private bool InBits(Metric m) => _settings.NetInBits && (m == Metric.NetDown || m == Metric.NetUp);

        private string Rate(Metric m, double bytes, out string unit)
        {
            if (InBits(m))
            {
                // İnternet paketleri gibi ondalık: 1 Mbps = 1.000.000 bit/sn.
                double kilobits = bytes * 8 / 1000;
                unit = kilobits < 999.5 ? "Kbps" : kilobits < 999500 ? "Mbps" : "Gbps";
                return Short(unit == "Kbps" ? kilobits : unit == "Mbps" ? kilobits / 1e3 : kilobits / 1e6, unit == "Kbps");
            }
            double value = bytes / 1024;
            string size = "KB";
            if (value >= 999.5) { value /= 1024; size = "MB"; }
            if (value >= 999.5) { value /= 1024; size = "GB"; }
            unit = size + Texts.Now.PerSecond;
            return Short(value, size == "KB");
        }

        private static string Short(double value, bool whole) =>
            value.ToString(whole || value >= 99.95 ? "0" : "0.0", Texts.Now.Culture);

        private static string Gigabytes(double bytes) => (bytes / (1024 * Megabyte)).ToString("0.0", Texts.Now.Culture) + " GB";

        private static bool IsPercent(Metric m) => m == Metric.Cpu || m == Metric.Gpu || m == Metric.Ram;

        private static Brush Frozen(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }
    }
}
