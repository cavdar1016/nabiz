using System.Globalization;

namespace Nabiz
{
    internal sealed class TurkishTexts : Texts
    {
        public override string Code => "tr";
        public override string LanguageName => "Türkçe";
        public override CultureInfo Culture { get; } = CultureInfo.GetCultureInfo("tr-TR");
        public override string LanguageLabel => "Dil";

        public override string Percent(int value) => "%" + value;
        public override string PerSecond => "/sn";

        public override string MetricName(Metric m)
        {
            switch (m)
            {
                case Metric.Cpu: return "CPU";
                case Metric.Gpu: return "GPU";
                case Metric.Ram: return "RAM";
                case Metric.DiskRead: return "Disk okuma";
                case Metric.DiskWrite: return "Disk yazma";
                case Metric.NetDown: return "Ağ indirme";
                default: return "Ağ yükleme";
            }
        }

        public override string ShortMetricName(Metric m)
        {
            switch (m)
            {
                case Metric.DiskRead: return "Disk R";
                case Metric.DiskWrite: return "Disk W";
                case Metric.NetDown: return "Ağ ↓";
                case Metric.NetUp: return "Ağ ↑";
                default: return MetricName(m);
            }
        }

        public override string NothingSelected => "Seçili değer yok";
        public override string UnnamedGpu => "Ekran kartı";
        public override string MenuSettings => "Ayarlar";
        public override string MenuLock => "Kilitle";
        public override string MenuShow => "Monitörü göster";
        public override string MenuExit => "Çıkış";
        public override string Crashed => "Nabız beklenmeyen bir hatayla kapandı.";

        public override string SettingsTitle => "Nabız ayarları";
        public override string ValuesTab => "Değerler";
        public override string LookTab => "Görünüm";
        public override string BehaviorTab => "Ölçüm ve davranış";
        public override string Close => "Kapat";
        public override string Reset => "Varsayılanlara dön";
        public override string SettingsFile(string path) => "Ayar dosyası: " + path;

        public override string ValuesHeading => "Görüntülenecek değerler ve gösterim şekli";
        public override string ApplyToAll => "Hepsine birden uygula";
        public override string StyleOfAll => "Tümünün gösterimi";
        public override string StyleOf(string metric) => metric + " gösterimi";
        public override string Mixed => "Karışık";
        public override string GpuHeading => "Ekran kartları";

        public override string StyleName(string key)
        {
            switch (key)
            {
                case Styles.Line: return "Satır";
                case Styles.Gauge: return "Hız kadranı";
                case Styles.Ring: return "Halka";
                case Styles.Column: return "Dikey bar";
                case Styles.Bar: return "Yatay bar";
                case Styles.Led: return "LED segment";
                case Styles.Digits: return "Büyük rakam";
                case Styles.Area: return "Alan grafiği";
                case Styles.Heat: return "Isı kutusu";
                case Styles.Cores: return "Çekirdek barları";
                default: return key;
            }
        }

        public override string ThemeHeading => "Tema";

        public override string ThemeName(string key)
        {
            switch (key)
            {
                case "gece": return "Gece";
                case "oled": return "OLED";
                case "terminal": return "Terminal";
                case "kehribar": return "Kehribar";
                case "murdum": return "Mürdüm";
                case "gunduz": return "Gündüz";
                case Themes.CustomKey: return "Özel";
                default: return key;
            }
        }

        public override string ThemeLabel(string name) => name + " teması";
        public override string ColorBackground => "Arka plan";
        public override string ColorLabel => "Etiket";
        public override string ColorValue => "Değer";
        public override string ColorAccent => "Grafik";
        public override string PickColor(string name) => name + " rengini seç";
        public override string LayoutHeading => "Yerleşim";
        public override string LayoutLabel => "Düzen";
        public override string LayoutPanel => "Dikey panel";
        public override string LayoutBar => "Yatay şerit";
        public override string FontSizeLabel => "Yazı boyutu";
        public override string TransparencyLabel => "Şeffaflık";
        public override string BackTransparencyLabel => "Arka plan şeffaflığı";
        public override string AnimateLabel => "Akıcı geçiş animasyonu";
        public override string GraphLabel => "Satır stilinde mini grafik göster";

        public override string MeasureHeading => "Ölçüm";
        public override string IntervalLabel => "Yenileme aralığı";
        public override string HalfSecond => "0,5 sn";
        public override string OneSecond => "1 sn";
        public override string TwoSeconds => "2 sn";
        public override string NetUnitLabel => "Ağ hızı birimi";
        public override string NetBitsHint => "Megabit: internet paketlerindeki birim";
        public override string NetBytesHint => "Megabayt: dosya indirirken görünen birim (100 Mbps ≈ 12 MB/sn)";
        public override string AlertLabel => "Renkli uyarı eşiği";
        public override string AlertHint => "CPU, GPU veya RAM bu yüzdeye ulaşınca renk değişir";
        public override string AlertSliderName => "Uyarı eşiği";
        public override string LimitHeading => "Tam dolu sayılan hız";
        public override string LimitDown => "İndirme";
        public override string LimitUp => "Yükleme";
        public override string LimitDownName => "İndirme sınırı";
        public override string LimitUpName => "Yükleme sınırı";
        public override string LimitDiskName => "Disk sınırı";
        public override string LimitHint => "Kadran, halka ve barlar bu hızda tam dolar. Boş bırakırsan son dönemin en yüksek hızına göre kendi ayarlanır.";
        public override string LimitInvalid => "Yalnızca tam sayı yaz ya da otomatik için boş bırak.";
        public override string BehaviorHeading => "Davranış";
        public override string LockLabel => "Kilitle: tıklamalar alttaki pencereye geçsin";
        public override string LockHint => "Kilitliyken ayarları tepsi ikonundan ya da Nabiz.exe'yi tekrar çalıştırarak açarsın.";
        public override string StartupLabel => "Windows ile başlat";
        public override string StartupFailed(string reason) => "Windows ile başlatma ayarı değiştirilemedi: " + reason;
    }
}
