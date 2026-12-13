using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using Forms = System.Windows.Forms;

namespace Nabiz
{
    /// <summary>Her değişiklik anında monitöre yansır; ayrıca "Uygula" gerekmez.</summary>
    public partial class SettingsWindow : Window
    {
        private readonly AppSettings _settings;
        private readonly Func<Gpu[]> _gpus;
        private readonly Action _changed;
        private readonly Dictionary<Metric, CheckBox> _metricBoxes = new Dictionary<Metric, CheckBox>();
        private readonly Dictionary<Metric, ComboBox> _stylePickers = new Dictionary<Metric, ComboBox>();
        private bool _loading;

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        internal SettingsWindow(AppSettings settings, Func<Gpu[]> gpus, Action changed)
        {
            _settings = settings;
            _gpus = gpus;
            _changed = changed;
            InitializeComponent();
            MaxHeight = SystemParameters.WorkArea.Height - 20;
            SavedTo.Text = SettingsStore.FilePath;
            LanguagePicker.ItemsSource = Texts.All;
            LanguagePicker.SelectionChanged += (s, e) =>
            {
                if (_loading) return;
                _settings.Language = ((Texts)LanguagePicker.SelectedItem).Code;
                Texts.Use(_settings.Language);
                Refresh();
                Commit();
            };

            foreach (Metric m in Enum.GetValues(typeof(Metric)))
            {
                var box = new CheckBox();
                _metricBoxes[m] = box;
                var picker = new ComboBox { SelectedValuePath = "Key" };
                _stylePickers[m] = picker;
                picker.SelectionChanged += (s, e) =>
                {
                    if (_loading || picker.SelectedValue == null) return;
                    _settings.SetStyle(m, (string)picker.SelectedValue);
                    RefreshStyles();
                    Commit();
                };
                box.VerticalAlignment = VerticalAlignment.Center;
                var line = new DockPanel { Margin = new Thickness(0, 0, 0, 5) };
                DockPanel.SetDock(picker, Dock.Right);
                line.Children.Add(picker);
                line.Children.Add(box);
                MetricRows.Children.Add(line);
                OnToggle(box, on => { _settings.SetOn(m, on); if (m == Metric.Gpu) ShowGpuSection(); RefreshStyles(); });
            }
            AllStyles.SelectedValuePath = "Key";
            AllStyles.SelectionChanged += (s, e) =>
            {
                if (_loading || AllStyles.SelectedValue == null) return;
                foreach (Metric m in _stylePickers.Keys) _settings.SetStyle(m, (string)AllStyles.SelectedValue);
                RefreshStyles();
                Commit();
            };
            ValuesTab.Checked += (s, e) => ShowPage(ValuesPage);
            LookTab.Checked += (s, e) => ShowPage(LookPage);
            BehaviorTab.Checked += (s, e) => ShowPage(BehaviorPage);
            OnLimit(DownLimit, v => _settings.DownLimitMbps = v);
            OnLimit(UpLimit, v => _settings.UpLimitMbps = v);
            OnLimit(DiskLimit, v => _settings.DiskLimitMB = v);
            OnToggle(AnimateBox, on => _settings.Animate = on);
            OnToggle(GraphBox, on => _settings.ShowGraph = on);
            OnToggle(AlertBox, on => _settings.AlertEnabled = on);
            OnToggle(LockBox, on => _settings.Locked = on);
            OnToggle(StartupBox, SetAutostart);

            OnPick(PanelLayout, () => _settings.Layout = "panel");
            OnPick(BarLayout, () => _settings.Layout = "bar");
            OnPick(Fast, () => _settings.IntervalMs = 500);
            OnPick(Normal, () => _settings.IntervalMs = 1000);
            OnPick(Slow, () => _settings.IntervalMs = 2000);
            OnPick(NetBits, () => _settings.NetInBits = true);
            OnPick(NetBytes, () => _settings.NetInBits = false);

            OnSlide(FontSlider, v => _settings.FontSize = v);
            OnSlide(OpacitySlider, v => _settings.Transparency = v);
            OnSlide(BackSlider, v => _settings.BackgroundTransparency = v);
            OnSlide(AlertSlider, v => _settings.AlertPercent = v);

            CloseButton.Click += (s, e) => Close();
            ResetButton.Click += (s, e) => ResetToDefaults();
            SourceInitialized += (s, e) => DarkTitleBar();
            SizeChanged += (s, e) => KeepAboveTaskbar();
            Refresh();
        }

        /// <summary>Tüm denetimleri ayarlardan yeniden doldurur.</summary>
        public void Refresh()
        {
            _loading = true;
            ApplyLanguage();
            foreach (var pair in _metricBoxes) pair.Value.IsChecked = _settings.IsOn(pair.Key);
            RefreshStyles();
            _loading = true;
            DownLimit.Text = LimitText(_settings.DownLimitMbps);
            UpLimit.Text = LimitText(_settings.UpLimitMbps);
            DiskLimit.Text = LimitText(_settings.DiskLimitMB);
            AnimateBox.IsChecked = _settings.Animate;
            GraphBox.IsChecked = _settings.ShowGraph;
            AlertBox.IsChecked = _settings.AlertEnabled;
            LockBox.IsChecked = _settings.Locked;
            StartupBox.IsChecked = Autostart.IsEnabled;
            PanelLayout.IsChecked = _settings.Layout == "panel";
            BarLayout.IsChecked = _settings.Layout == "bar";
            Fast.IsChecked = _settings.IntervalMs == 500;
            Normal.IsChecked = _settings.IntervalMs == 1000;
            Slow.IsChecked = _settings.IntervalMs == 2000;
            NetBits.IsChecked = _settings.NetInBits;
            NetBytes.IsChecked = !_settings.NetInBits;
            FontSlider.Value = _settings.FontSize;
            OpacitySlider.Value = _settings.Transparency;
            BackSlider.Value = _settings.BackgroundTransparency;
            AlertSlider.Value = _settings.AlertPercent;
            RefreshTexts();
            BuildGpus();
            BuildSwatches();
            BuildCustomColors();
            _loading = false;
        }

        /// <summary>XAML'deki metinler DataContext'ten, koddan kurulanlar buradan ve Build… yöntemlerinden gelir.</summary>
        private void ApplyLanguage()
        {
            Texts t = Texts.Now;
            DataContext = t;
            LanguagePicker.SelectedItem = t;
            SavedTo.ToolTip = t.SettingsFile(SettingsStore.FilePath);
            foreach (Metric m in _metricBoxes.Keys)
            {
                _metricBoxes[m].Content = t.MetricName(m);
                _stylePickers[m].ItemsSource = StyleChoices(st => Styles.Fits(st, m));
                AutomationProperties.SetName(_stylePickers[m], t.StyleOf(t.MetricName(m)));
            }
            AllStyles.ItemsSource = StyleChoices(st => st != Styles.Cores);
        }

        private static KeyValuePair<string, string>[] StyleChoices(Func<string, bool> fits) =>
            Styles.All.Where(fits).Select(st => new KeyValuePair<string, string>(st, Texts.Now.StyleName(st))).ToArray();

        private void RefreshStyles()
        {
            _loading = true;
            foreach (var pair in _stylePickers)
            {
                pair.Value.SelectedValue = _settings.StyleOf(pair.Key);
                pair.Value.IsEnabled = _settings.IsOn(pair.Key);
                pair.Value.Opacity = pair.Value.IsEnabled ? 1 : 0.4;
            }
            var used = _stylePickers.Keys.Select(_settings.StyleOf).Distinct().ToList();
            AllStyles.SelectedValue = used.Count == 1 ? used[0] : null; // farklıysa "karışık" yazar
            _loading = false;
        }

        private void ShowPage(UIElement page)
        {
            foreach (UIElement p in new UIElement[] { ValuesPage, LookPage, BehaviorPage })
                p.Visibility = p == page ? Visibility.Visible : Visibility.Hidden;
        }

        private static string LimitText(int limit) => limit == 0 ? "" : limit.ToString();

        private void OnLimit(TextBox box, Action<int> set)
        {
            box.TextChanged += (s, e) =>
            {
                string text = box.Text.Trim();
                int value = 0;
                bool valid = text.Length == 0 || int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value > 0;
                if (valid) box.ClearValue(ForegroundProperty); else box.Foreground = Brushes.Salmon; // odaktayken çerçeve rengi görünmez
                box.ToolTip = valid ? null : Texts.Now.LimitInvalid;
                if (!valid || _loading) return;
                set(value);
                Commit();
            };
        }

        private void BuildGpus()
        {
            GpuBoxes.Children.Clear();
            Gpu[] gpus = _gpus();
            for (int i = 0; i < gpus.Length; i++)
            {
                string id = gpus[i].Id;
                var box = new CheckBox { Content = $"GPU {i}: {gpus[i].Name ?? Texts.Now.UnnamedGpu}", Margin = new Thickness(0, 4, 18, 4), IsChecked = !_settings.HiddenGpus.Contains(id) };
                OnToggle(box, on => { _settings.HiddenGpus.Remove(id); if (!on) _settings.HiddenGpus.Add(id); });
                GpuBoxes.Children.Add(box);
            }
            ShowGpuSection();
        }

        // Tek kartlı bilgisayarda seçecek bir şey yok; üstteki GPU kutusu yeterli.
        private void ShowGpuSection() =>
            GpuSection.Visibility = _settings.Gpu && GpuBoxes.Children.Count > 1 ? Visibility.Visible : Visibility.Collapsed;

        private void RefreshTexts()
        {
            FontText.Text = _settings.FontSize + " px";
            OpacityText.Text = Texts.Now.Percent(_settings.Transparency);
            BackText.Text = Texts.Now.Percent(_settings.BackgroundTransparency);
            AlertText.Text = Texts.Now.Percent(_settings.AlertPercent);
            AlertSlider.IsEnabled = _settings.AlertEnabled;
            AlertSlider.Opacity = AlertText.Opacity = _settings.AlertEnabled ? 1 : 0.4;
        }

        private void Commit()
        {
            RefreshTexts();
            _changed();
        }

        private void OnToggle(CheckBox box, Action<bool> set)
        {
            RoutedEventHandler handler = (s, e) => { if (_loading) return; set(box.IsChecked == true); Commit(); };
            box.Checked += handler;
            box.Unchecked += handler;
        }

        private void OnPick(RadioButton button, Action set) =>
            button.Checked += (s, e) => { if (_loading) return; set(); Commit(); };

        private void OnSlide(Slider slider, Action<int> set) =>
            slider.ValueChanged += (s, e) => { if (_loading) return; set((int)Math.Round(slider.Value)); Commit(); };

        private void SetAutostart(bool on)
        {
            try { Autostart.IsEnabled = on; }
            catch (Exception e) when (e is UnauthorizedAccessException || e is System.Security.SecurityException || e is System.IO.IOException)
            {
                MessageBox.Show(this, Texts.Now.StartupFailed(e.Message), "Nabız", MessageBoxButton.OK, MessageBoxImage.Warning);
                _loading = true;
                StartupBox.IsChecked = Autostart.IsEnabled;
                _loading = false;
            }
        }

        private void ResetToDefaults()
        {
            var d = new AppSettings();
            foreach (Metric m in _metricBoxes.Keys) { _settings.SetOn(m, d.IsOn(m)); _settings.SetStyle(m, d.StyleOf(m)); }
            _settings.DownLimitMbps = d.DownLimitMbps;
            _settings.UpLimitMbps = d.UpLimitMbps;
            _settings.DiskLimitMB = d.DiskLimitMB;
            _settings.HiddenGpus.Clear();
            _settings.Theme = d.Theme;
            _settings.CustomBackground = d.CustomBackground;
            _settings.CustomLabel = d.CustomLabel;
            _settings.CustomValue = d.CustomValue;
            _settings.CustomAccent = d.CustomAccent;
            _settings.Layout = d.Layout;
            _settings.Transparency = d.Transparency;
            _settings.BackgroundTransparency = d.BackgroundTransparency;
            _settings.FontSize = d.FontSize;
            _settings.ShowGraph = d.ShowGraph;
            _settings.Animate = d.Animate;
            _settings.IntervalMs = d.IntervalMs;
            _settings.NetInBits = d.NetInBits;
            _settings.AlertEnabled = d.AlertEnabled;
            _settings.AlertPercent = d.AlertPercent;
            _settings.Locked = d.Locked;
            // Dil, konum ve Windows ile başlatma bilerek korunur.
            Refresh();
            Commit();
        }

        // --- Tema ---

        private void BuildSwatches()
        {
            Swatches.Children.Clear();
            foreach (Theme theme in Themes.BuiltIn) Swatches.Children.Add(MakeSwatch(theme));
            Swatches.Children.Add(MakeSwatch(Themes.Custom(_settings)));
            CustomColors.Visibility = _settings.Theme == Themes.CustomKey ? Visibility.Visible : Visibility.Collapsed;
        }

        private RadioButton MakeSwatch(Theme theme)
        {
            string name = Texts.Now.ThemeName(theme.Key);
            var sample = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            sample.Children.Add(new TextBlock { Text = Texts.Now.Percent(42), FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(theme.Value), HorizontalAlignment = HorizontalAlignment.Center });
            sample.Children.Add(new Border { Width = 24, Height = 3, CornerRadius = new CornerRadius(1.5), Background = new SolidColorBrush(theme.Accent), Margin = new Thickness(0, 2, 0, 0) });
            var content = new StackPanel { Width = 48 };
            content.Children.Add(new Border
            {
                Height = 36, CornerRadius = new CornerRadius(4), Child = sample,
                Background = new SolidColorBrush(theme.Background),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x3A, 0x45, 0x59)), BorderThickness = new Thickness(1),
            });
            content.Children.Add(new TextBlock { Text = name, FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 3, 0, 0) });

            var button = new RadioButton
            {
                Style = (Style)FindResource("Swatch"), GroupName = "Theme", Content = content,
                IsChecked = _settings.Theme == theme.Key,
            };
            AutomationProperties.SetName(button, Texts.Now.ThemeLabel(name));
            OnPick(button, () =>
            {
                _settings.Theme = theme.Key;
                CustomColors.Visibility = theme.Key == Themes.CustomKey ? Visibility.Visible : Visibility.Collapsed;
            });
            return button;
        }

        private void BuildCustomColors()
        {
            CustomColors.Children.Clear();
            Theme custom = Themes.Custom(_settings);
            AddColor(Texts.Now.ColorBackground, custom.Background, hex => _settings.CustomBackground = hex);
            AddColor(Texts.Now.ColorLabel, custom.Label, hex => _settings.CustomLabel = hex);
            AddColor(Texts.Now.ColorValue, custom.Value, hex => _settings.CustomValue = hex);
            AddColor(Texts.Now.ColorAccent, custom.Accent, hex => _settings.CustomAccent = hex);
        }

        private void AddColor(string name, Color color, Action<string> set)
        {
            var content = new StackPanel { Orientation = Orientation.Horizontal };
            content.Children.Add(new Border
            {
                Width = 14, Height = 14, CornerRadius = new CornerRadius(3), Background = new SolidColorBrush(color),
                BorderBrush = (Brush)FindResource("ControlBorder"), BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 7, 0),
            });
            content.Children.Add(new TextBlock { Text = name });
            var button = new Button { Content = content, Margin = new Thickness(0, 0, 6, 0) };
            AutomationProperties.SetName(button, Texts.Now.PickColor(name));
            button.Click += (s, e) =>
            {
                using (var dialog = new Forms.ColorDialog { FullOpen = true, Color = System.Drawing.Color.FromArgb(color.R, color.G, color.B) })
                {
                    var owner = new Forms.NativeWindow();
                    owner.AssignHandle(new WindowInteropHelper(this).Handle);
                    try { if (dialog.ShowDialog(owner) != Forms.DialogResult.OK) return; }
                    finally { owner.ReleaseHandle(); }
                    set(Themes.Hex(Color.FromRgb(dialog.Color.R, dialog.Color.G, dialog.Color.B)));
                }
                Refresh();
                Commit();
            };
            CustomColors.Children.Add(button);
        }

        /// <summary>İçerik uzayınca alt düğmeler görev çubuğunun arkasında kalmasın.</summary>
        private void KeepAboveTaskbar()
        {
            Rect area = SystemParameters.WorkArea;
            bool onPrimary = Left >= area.Left && Left < area.Right && Top >= area.Top && Top < area.Bottom;
            if (onPrimary && Top + ActualHeight > area.Bottom) Top = Math.Max(area.Top, area.Bottom - ActualHeight);
        }

        private void DarkTitleBar()
        {
            // Desteklemeyen Windows sürümleri hata kodu döner, pencere normal başlıkla açılır.
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            int on = 1;
            if (DwmSetWindowAttribute(hwnd, 20, ref on, 4) != 0) DwmSetWindowAttribute(hwnd, 19, ref on, 4);
        }
    }
}
