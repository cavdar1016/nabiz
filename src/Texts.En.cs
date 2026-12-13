using System.Globalization;

namespace Nabiz
{
    internal sealed class EnglishTexts : Texts
    {
        public override string Code => "en";
        public override string LanguageName => "English";
        public override CultureInfo Culture { get; } = CultureInfo.GetCultureInfo("en-US");
        public override string LanguageLabel => "Language";

        public override string Percent(int value) => value + "%";
        public override string PerSecond => "/s";

        public override string MetricName(Metric m)
        {
            switch (m)
            {
                case Metric.Cpu: return "CPU";
                case Metric.Gpu: return "GPU";
                case Metric.Ram: return "RAM";
                case Metric.DiskRead: return "Disk read";
                case Metric.DiskWrite: return "Disk write";
                case Metric.NetDown: return "Download";
                default: return "Upload";
            }
        }

        public override string ShortMetricName(Metric m)
        {
            switch (m)
            {
                case Metric.DiskRead: return "Disk R";
                case Metric.DiskWrite: return "Disk W";
                case Metric.NetDown: return "Net ↓";
                case Metric.NetUp: return "Net ↑";
                default: return MetricName(m);
            }
        }

        public override string NothingSelected => "No values selected";
        public override string UnnamedGpu => "Graphics card";
        public override string MenuSettings => "Settings";
        public override string MenuLock => "Lock";
        public override string MenuShow => "Show monitor";
        public override string MenuExit => "Exit";
        public override string Crashed => "Nabız closed because of an unexpected error.";

        public override string SettingsTitle => "Nabız settings";
        public override string ValuesTab => "Values";
        public override string LookTab => "Appearance";
        public override string BehaviorTab => "Behavior";
        public override string Close => "Close";
        public override string Reset => "Reset to defaults";
        public override string SettingsFile(string path) => "Settings file: " + path;

        public override string ValuesHeading => "Values to show and how to display them";
        public override string ApplyToAll => "Apply to all";
        public override string StyleOfAll => "Display style for all";
        public override string StyleOf(string metric) => metric + " display style";
        public override string Mixed => "Mixed";
        public override string GpuHeading => "Graphics cards";

        public override string StyleName(string key)
        {
            switch (key)
            {
                case Styles.Line: return "Row";
                case Styles.Gauge: return "Gauge";
                case Styles.Ring: return "Ring";
                case Styles.Column: return "Vertical bar";
                case Styles.Bar: return "Horizontal bar";
                case Styles.Led: return "LED segments";
                case Styles.Digits: return "Large number";
                case Styles.Area: return "Area graph";
                case Styles.Heat: return "Heat box";
                case Styles.Cores: return "Core bars";
                default: return key;
            }
        }

        public override string ThemeHeading => "Theme";

        public override string ThemeName(string key)
        {
            switch (key)
            {
                case "gece": return "Night";
                case "oled": return "OLED";
                case "terminal": return "Terminal";
                case "kehribar": return "Amber";
                case "murdum": return "Plum";
                case "gunduz": return "Day";
                case Themes.CustomKey: return "Custom";
                default: return key;
            }
        }

        public override string ThemeLabel(string name) => name + " theme";
        public override string ColorBackground => "Background";
        public override string ColorLabel => "Label";
        public override string ColorValue => "Value";
        public override string ColorAccent => "Graph";
        public override string PickColor(string name) => "Choose color: " + name;
        public override string LayoutHeading => "Layout";
        public override string LayoutLabel => "Arrangement";
        public override string LayoutPanel => "Vertical panel";
        public override string LayoutBar => "Horizontal strip";
        public override string FontSizeLabel => "Font size";
        public override string TransparencyLabel => "Transparency";
        public override string BackTransparencyLabel => "Background transparency";
        public override string AnimateLabel => "Smooth animation";
        public override string GraphLabel => "Show a mini graph in the Row style";

        public override string MeasureHeading => "Measurement";
        public override string IntervalLabel => "Refresh interval";
        public override string HalfSecond => "0.5 s";
        public override string OneSecond => "1 s";
        public override string TwoSeconds => "2 s";
        public override string NetUnitLabel => "Network speed unit";
        public override string NetBitsHint => "Megabits: the unit used for internet plans";
        public override string NetBytesHint => "Megabytes: the unit shown when downloading files (100 Mbps ≈ 12 MB/s)";
        public override string AlertLabel => "Color alert level";
        public override string AlertHint => "The color changes when CPU, GPU or RAM reaches this percentage";
        public override string AlertSliderName => "Alert level";
        public override string LimitHeading => "Speed that counts as full";
        public override string LimitDown => "Download";
        public override string LimitUp => "Upload";
        public override string LimitDownName => "Download limit";
        public override string LimitUpName => "Upload limit";
        public override string LimitDiskName => "Disk limit";
        public override string LimitHint => "Gauges, rings and bars are full at this speed. Leave empty to scale automatically to the highest recent speed.";
        public override string LimitInvalid => "Enter a whole number, or leave empty for automatic.";
        public override string BehaviorHeading => "Behavior";
        public override string LockLabel => "Lock: let clicks pass through to the window below";
        public override string LockHint => "While locked, open settings from the tray icon or by running Nabiz.exe again.";
        public override string StartupLabel => "Start with Windows";
        public override string StartupFailed(string reason) => "Could not change the Start with Windows setting: " + reason;
    }
}
