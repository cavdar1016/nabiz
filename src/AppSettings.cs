using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace Nabiz
{
    [DataContract]
    internal sealed class AppSettings
    {
        public const int MaxLimit = 999999;

        [DataMember(Order = 0)] public string Language; // Texts.Code
        [DataMember(Order = 1)] public string Theme;
        [DataMember(Order = 2)] public string CustomBackground;
        [DataMember(Order = 3)] public string CustomLabel;
        [DataMember(Order = 4)] public string CustomValue;
        [DataMember(Order = 5)] public string CustomAccent;
        [DataMember(Order = 10)] public string Layout; // "panel" | "bar"
        [DataMember(Order = 11)] public int Transparency;
        [DataMember(Order = 12)] public int BackgroundTransparency;
        [DataMember(Order = 13)] public int FontSize;
        [DataMember(Order = 14)] public bool ShowGraph;
        [DataMember(Order = 15)] public bool Animate;
        [DataMember(Order = 20)] public bool Cpu;
        [DataMember(Order = 21)] public bool Gpu;
        [DataMember(Order = 21)] public List<string> HiddenGpus; // yeni takılan kart kendiliğinden görünsün diye gizlenenler tutulur
        [DataMember(Order = 22)] public bool Ram;
        [DataMember(Order = 23)] public bool DiskRead;
        [DataMember(Order = 24)] public bool DiskWrite;
        [DataMember(Order = 25)] public bool NetDown;
        [DataMember(Order = 26)] public bool NetUp;
        [DataMember(Order = 30)] public int IntervalMs;
        [DataMember(Order = 30)] public bool NetInBits; // ağ hızı Mbps; değilse MB/sn
        [DataMember(Order = 31)] public bool AlertEnabled;
        [DataMember(Order = 32)] public int AlertPercent;
        [DataMember(Order = 40)] public bool Locked;
        [DataMember(Order = 41)] public int? X; // fiziksel piksel
        [DataMember(Order = 42)] public int? Y;
        [DataMember(Order = 50)] public string CpuStyle;
        [DataMember(Order = 51)] public string GpuStyle;
        [DataMember(Order = 52)] public string RamStyle;
        [DataMember(Order = 53)] public string DiskReadStyle;
        [DataMember(Order = 54)] public string DiskWriteStyle;
        [DataMember(Order = 55)] public string NetDownStyle;
        [DataMember(Order = 56)] public string NetUpStyle;
        [DataMember(Order = 60)] public int DownLimitMbps; // 0: otomatik
        [DataMember(Order = 61)] public int UpLimitMbps;
        [DataMember(Order = 62)] public int DiskLimitMB;

        public AppSettings()
        {
            SetDefaults(default);
            Language = Texts.ForWindows();
        }

        // Serileştirici kurucuyu çağırmaz; dosyada olmayan alanlar varsayılanını burada alır.
        [OnDeserializing]
        private void SetDefaults(StreamingContext _)
        {
            Language = "tr"; // dil seçimi olmayan sürümün dosyası: arayüz Türkçeydi, öyle kalsın
            Theme = "gece";
            CustomBackground = "#12161F"; CustomLabel = "#8C96A8"; CustomValue = "#EEF2F8"; CustomAccent = "#5AA9FF";
            Layout = "panel";
            Transparency = 0; BackgroundTransparency = 15; FontSize = 13; ShowGraph = true; Animate = true;
            Cpu = Gpu = Ram = DiskRead = DiskWrite = NetDown = NetUp = true;
            IntervalMs = 1000; NetInBits = true; AlertEnabled = true; AlertPercent = 90;
            HiddenGpus = new List<string>();
            CpuStyle = Styles.Gauge;
            GpuStyle = Styles.Gauge;
            RamStyle = Styles.Ring;
            DiskReadStyle = Styles.Line;
            DiskWriteStyle = Styles.Line;
            NetDownStyle = Styles.Line;
            NetUpStyle = Styles.Line;
            DownLimitMbps = UpLimitMbps = DiskLimitMB = 0;
        }

        /// <summary>Elle düzenlenmiş dosyadaki sınır dışı değerleri toparlar.</summary>
        public void Normalize()
        {
            if (!Texts.Exists(Language)) Language = Texts.ForWindows();
            if (!Themes.Exists(Theme)) Theme = "gece";
            if (Layout != "bar") Layout = "panel";
            if (HiddenGpus == null) HiddenGpus = new List<string>();
            var defaults = new AppSettings();
            foreach (Metric m in Enum.GetValues(typeof(Metric)))
                if (!Styles.Fits(StyleOf(m), m)) SetStyle(m, defaults.StyleOf(m));
            DownLimitMbps = Clamp(DownLimitMbps, 0, MaxLimit);
            UpLimitMbps = Clamp(UpLimitMbps, 0, MaxLimit);
            DiskLimitMB = Clamp(DiskLimitMB, 0, MaxLimit);
            Transparency = Clamp(Transparency, 0, 80);
            BackgroundTransparency = Clamp(BackgroundTransparency, 0, 100);
            FontSize = Clamp(FontSize, 10, 24);
            AlertPercent = Clamp(AlertPercent, 50, 100);
            if (IntervalMs != 500 && IntervalMs != 2000) IntervalMs = 1000;
        }

        public bool IsOn(Metric m)
        {
            switch (m)
            {
                case Metric.Cpu: return Cpu;
                case Metric.Gpu: return Gpu;
                case Metric.Ram: return Ram;
                case Metric.DiskRead: return DiskRead;
                case Metric.DiskWrite: return DiskWrite;
                case Metric.NetDown: return NetDown;
                default: return NetUp;
            }
        }

        public void SetOn(Metric m, bool on)
        {
            switch (m)
            {
                case Metric.Cpu: Cpu = on; break;
                case Metric.Gpu: Gpu = on; break;
                case Metric.Ram: Ram = on; break;
                case Metric.DiskRead: DiskRead = on; break;
                case Metric.DiskWrite: DiskWrite = on; break;
                case Metric.NetDown: NetDown = on; break;
                default: NetUp = on; break;
            }
        }

        public string StyleOf(Metric m)
        {
            switch (m)
            {
                case Metric.Cpu: return CpuStyle;
                case Metric.Gpu: return GpuStyle;
                case Metric.Ram: return RamStyle;
                case Metric.DiskRead: return DiskReadStyle;
                case Metric.DiskWrite: return DiskWriteStyle;
                case Metric.NetDown: return NetDownStyle;
                default: return NetUpStyle;
            }
        }

        public void SetStyle(Metric m, string style)
        {
            switch (m)
            {
                case Metric.Cpu: CpuStyle = style; break;
                case Metric.Gpu: GpuStyle = style; break;
                case Metric.Ram: RamStyle = style; break;
                case Metric.DiskRead: DiskReadStyle = style; break;
                case Metric.DiskWrite: DiskWriteStyle = style; break;
                case Metric.NetDown: NetDownStyle = style; break;
                default: NetUpStyle = style; break;
            }
        }

        /// <returns>Bayt/sn; 0 ise otomatik.</returns>
        public double LimitOf(Metric m)
        {
            switch (m)
            {
                case Metric.NetDown: return DownLimitMbps * 1e6 / 8;
                case Metric.NetUp: return UpLimitMbps * 1e6 / 8;
                case Metric.DiskRead:
                case Metric.DiskWrite: return DiskLimitMB * 1024.0 * 1024;
                default: return 0;
            }
        }

        public List<Metric> EnabledMetrics()
        {
            var list = new List<Metric>();
            foreach (Metric m in Enum.GetValues(typeof(Metric))) if (IsOn(m)) list.Add(m);
            return list;
        }

        private static int Clamp(int v, int min, int max) => Math.Max(min, Math.Min(max, v));
    }

    /// <summary>
    /// settings.json exe'nin yanında durur. Orası yazılamıyorsa (ör. Program Files) %APPDATA%\Nabiz kullanılır.
    /// </summary>
    internal static class SettingsStore
    {
        private const string FileName = "settings.json";
        private static readonly DataContractJsonSerializer Serializer = new DataContractJsonSerializer(typeof(AppSettings));

        public static readonly string Folder = ChooseFolder();
        public static string FilePath => Path.Combine(Folder, FileName);

        private static string ChooseFolder()
        {
            string beside = AppDomain.CurrentDomain.BaseDirectory;
            try
            {
                using (new FileStream(Path.Combine(beside, "nabiz-" + Guid.NewGuid().ToString("N") + ".tmp"),
                    FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose)) { }
                return beside;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                string roaming = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Nabiz");
                Directory.CreateDirectory(roaming);
                // Salt okunur klasörde hazır ayar varsa ilk açılışta onu devral.
                string source = Path.Combine(beside, FileName), target = Path.Combine(roaming, FileName);
                if (File.Exists(source) && !File.Exists(target)) File.WriteAllBytes(target, File.ReadAllBytes(source));
                return roaming;
            }
        }

        public static AppSettings Load()
        {
            AppSettings settings = null;
            if (File.Exists(FilePath))
            {
                try
                {
                    using (var stream = new MemoryStream(StripBom(File.ReadAllBytes(FilePath))))
                        settings = (AppSettings)Serializer.ReadObject(stream);
                }
                catch (SerializationException)
                {
                    File.Copy(FilePath, FilePath + ".bozuk", true); // elle düzenlenen dosya kaybolmasın
                }
            }
            settings = settings ?? new AppSettings();
            settings.Normalize();
            return settings;
        }

        // Not Defteri dosyaya BOM ekleyebilir; serileştirici bunu kabul etmez.
        private static byte[] StripBom(byte[] b)
        {
            if (b.Length < 3 || b[0] != 0xEF || b[1] != 0xBB || b[2] != 0xBF) return b;
            var rest = new byte[b.Length - 3];
            Buffer.BlockCopy(b, 3, rest, 0, rest.Length);
            return rest;
        }

        public static void Save(AppSettings settings)
        {
            string temp = FilePath + ".tmp";
            try
            {
                using (var stream = File.Create(temp))
                using (var writer = JsonReaderWriterFactory.CreateJsonWriter(stream, new UTF8Encoding(false), false, true, "  "))
                    Serializer.WriteObject(writer, settings);
                if (File.Exists(FilePath)) File.Replace(temp, FilePath, null);
                else File.Move(temp, FilePath);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // USB çıkarılmış ya da dosya kilitli olabilir; monitör çalışmaya devam etsin.
            }
        }
    }
}
