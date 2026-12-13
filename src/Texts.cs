using System;
using System.Globalization;
using System.Linq;

namespace Nabiz
{
    /// <summary>
    /// Arayüzdeki bütün metinler. Yeni dil: bu sınıftan türet, <see cref="All"/> listesine ekle;
    /// eksik kalan metni derleyici söyler. SettingsWindow.xaml özelliklere adlarıyla bağlanır.
    /// </summary>
    internal abstract class Texts
    {
        public static readonly Texts[] All = { new TurkishTexts(), new EnglishTexts() };

        /// <summary>Şu an kullanılan dil.</summary>
        public static Texts Now { get; private set; } = Find(ForWindows());

        public static bool Exists(string code) => All.Any(t => t.Code == code);

        public static void Use(string code) => Now = Find(code);

        /// <summary>Windows'un görüntü dili destekleniyorsa o, değilse İngilizce.</summary>
        public static string ForWindows()
        {
            string code = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            return Exists(code) ? code : "en";
        }

        private static Texts Find(string code) => All.First(t => t.Code == code);

        // Dil
        public abstract string Code { get; } // settings.json'a yazılır
        public abstract string LanguageName { get; } // kendi dilinde
        public abstract CultureInfo Culture { get; }
        public abstract string LanguageLabel { get; }
        public override string ToString() => LanguageName;

        // Sayılar
        public abstract string Percent(int value);
        public abstract string PerSecond { get; }
        public string MegabytesPerSecond => "MB" + PerSecond;

        // Monitör ve menü
        public abstract string MetricName(Metric m);
        public abstract string ShortMetricName(Metric m);
        public abstract string NothingSelected { get; }
        public abstract string UnnamedGpu { get; }
        public abstract string MenuSettings { get; }
        public abstract string MenuLock { get; }
        public abstract string MenuShow { get; }
        public abstract string MenuExit { get; }
        public abstract string Crashed { get; }

        // Ayarlar penceresi
        public abstract string SettingsTitle { get; }
        public abstract string ValuesTab { get; }
        public abstract string LookTab { get; }
        public abstract string BehaviorTab { get; }
        public abstract string Close { get; }
        public abstract string Reset { get; }
        public abstract string SettingsFile(string path);

        // Değerler
        public abstract string ValuesHeading { get; }
        public abstract string ApplyToAll { get; }
        public abstract string StyleOfAll { get; }
        public abstract string StyleOf(string metric);
        public abstract string Mixed { get; }
        public abstract string GpuHeading { get; }
        public abstract string StyleName(string key);

        // Görünüm
        public abstract string ThemeHeading { get; }
        public abstract string ThemeName(string key);
        public abstract string ThemeLabel(string name);
        public abstract string ColorBackground { get; }
        public abstract string ColorLabel { get; }
        public abstract string ColorValue { get; }
        public abstract string ColorAccent { get; }
        public abstract string PickColor(string name);
        public abstract string LayoutHeading { get; }
        public abstract string LayoutLabel { get; }
        public abstract string LayoutPanel { get; }
        public abstract string LayoutBar { get; }
        public abstract string FontSizeLabel { get; }
        public abstract string TransparencyLabel { get; }
        public abstract string BackTransparencyLabel { get; }
        public abstract string AnimateLabel { get; }
        public abstract string GraphLabel { get; }

        // Ölçüm ve davranış
        public abstract string MeasureHeading { get; }
        public abstract string IntervalLabel { get; }
        public abstract string HalfSecond { get; }
        public abstract string OneSecond { get; }
        public abstract string TwoSeconds { get; }
        public abstract string NetUnitLabel { get; }
        public abstract string NetBitsHint { get; }
        public abstract string NetBytesHint { get; }
        public abstract string AlertLabel { get; }
        public abstract string AlertHint { get; }
        public abstract string AlertSliderName { get; }
        public abstract string LimitHeading { get; }
        public abstract string LimitDown { get; }
        public abstract string LimitUp { get; }
        public abstract string LimitDownName { get; }
        public abstract string LimitUpName { get; }
        public abstract string LimitDiskName { get; }
        public abstract string LimitHint { get; }
        public abstract string LimitInvalid { get; }
        public abstract string BehaviorHeading { get; }
        public abstract string LockLabel { get; }
        public abstract string LockHint { get; }
        public abstract string StartupLabel { get; }
        public abstract string StartupFailed(string reason);
    }
}
