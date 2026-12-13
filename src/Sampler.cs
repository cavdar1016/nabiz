using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace Nabiz
{
    internal enum Metric { Cpu, Gpu, Ram, DiskRead, DiskWrite, NetDown, NetUp }

    internal enum ReadingState { Waiting, Ok, Unavailable }

    internal struct Reading
    {
        public ReadingState State;
        public double Value;      // yüzde ya da bayt/sn
        public double UsedBytes;  // yalnızca RAM

        public static Reading Of(double value) => new Reading { State = ReadingState.Ok, Value = value };
        public static readonly Reading None = new Reading { State = ReadingState.Unavailable };
    }

    internal sealed class Snapshot
    {
        public readonly Dictionary<Metric, Reading> Values = new Dictionary<Metric, Reading>();
        /// <summary>Kart listesi değişmedikçe aynı dizi nesnesidir. Kartlar listelenemezse boştur.</summary>
        public Gpu[] Gpus = new Gpu[0];
        /// <summary><see cref="Gpus"/> ile aynı sırada.</summary>
        public Reading[] GpuLoads = new Reading[0];
        /// <summary>Mantıksal çekirdek yüzdeleri; istenmediyse ya da henüz ölçülmediyse null.</summary>
        public double[] Cores;
    }

    /// <summary>Seçili değerleri kendi iş parçacığında ölçer; arayüzü hiç bekletmez.</summary>
    internal sealed class Sampler : IDisposable
    {
        private readonly Action<Snapshot> _publish;
        private readonly AutoResetEvent _wake = new AutoResetEvent(false);
        private readonly Thread _thread;
        private volatile HashSet<Metric> _enabled = new HashSet<Metric>();
        private volatile int _intervalMs = 1000;
        private volatile bool _wantCores;
        private volatile bool _stop;

        private readonly CounterGroup _cpu = new CounterGroup(
            @"\Processor Information(_Total)\% Processor Utility", @"\Processor(_Total)\% Processor Time");
        private readonly CounterGroup _cores = new CounterGroup(
            @"\Processor Information(*)\% Processor Utility", @"\Processor(*)\% Processor Time");
        private readonly CounterGroup _gpu = new CounterGroup(@"\GPU Engine(*)\Utilization Percentage");
        private readonly CounterGroup _diskRead = new CounterGroup(@"\PhysicalDisk(_Total)\Disk Read Bytes/sec");
        private readonly CounterGroup _diskWrite = new CounterGroup(@"\PhysicalDisk(_Total)\Disk Write Bytes/sec");
        private readonly NetworkMeter _net = new NetworkMeter();

        private const int GpuRescanMs = 5000;
        private Gpu[] _gpus = new Gpu[0];
        private HashSet<string> _knownLuids = new HashSet<string>();
        private Stopwatch _sinceGpuScan;

        public Sampler(Action<Snapshot> publish)
        {
            _publish = publish;
            ScanGpus(); // pencere ilk açıldığında satır sayısı belli olsun
            _thread = new Thread(Run) { IsBackground = true, Name = "Nabiz ölçüm" };
        }

        /// <summary>Start çağrılmadan önce okunur; sonrasında liste Snapshot ile gelir.</summary>
        public Gpu[] InitialGpus => _gpus;

        public void Start() => _thread.Start();

        public void Configure(AppSettings settings)
        {
            var next = new HashSet<Metric>(settings.EnabledMetrics());
            int intervalMs = settings.IntervalMs;
            bool cores = settings.Cpu && settings.CpuStyle == Styles.Cores;
            if (cores == _wantCores && intervalMs == _intervalMs && next.SetEquals(_enabled)) return;
            _enabled = next;
            _intervalMs = intervalMs;
            _wantCores = cores;
            _wake.Set();
        }

        private void Run()
        {
            while (!_stop)
            {
                var started = Stopwatch.StartNew();
                var result = Measure(_enabled);
                if (_stop) break;
                _publish(result);
                _wake.WaitOne(Math.Max(50, _intervalMs - (int)started.ElapsedMilliseconds));
            }
            _cpu.Close(); _cores.Close(); _gpu.Close(); _diskRead.Close(); _diskWrite.Close();
        }

        private Snapshot Measure(HashSet<Metric> on)
        {
            var snapshot = new Snapshot();
            if (on.Contains(Metric.Gpu)) ReadGpus(snapshot); else _gpu.Close();
            snapshot.Gpus = _gpus;
            var r = snapshot.Values;
            ReadInto(r, on, Metric.Cpu, _cpu, items => Math.Min(100, First(items)));
            if (_wantCores) snapshot.Cores = ReadCores(); else _cores.Close();
            ReadInto(r, on, Metric.DiskRead, _diskRead, First);
            ReadInto(r, on, Metric.DiskWrite, _diskWrite, First);
            if (on.Contains(Metric.Ram)) r[Metric.Ram] = Memory();
            if (on.Contains(Metric.NetDown) || on.Contains(Metric.NetUp))
            {
                _net.Read(out var down, out var up);
                if (on.Contains(Metric.NetDown)) r[Metric.NetDown] = down;
                if (on.Contains(Metric.NetUp)) r[Metric.NetUp] = up;
            }
            else _net.Reset();
            return snapshot;
        }

        private static void ReadInto(Dictionary<Metric, Reading> r, HashSet<Metric> on, Metric metric,
            CounterGroup group, Func<List<KeyValuePair<string, double>>, double> reduce)
        {
            if (!on.Contains(metric)) { group.Close(); return; }
            var state = group.Read(out var items);
            r[metric] = state == ReadingState.Ok ? Reading.Of(Math.Max(0, reduce(items))) : new Reading { State = state };
        }

        private static double First(List<KeyValuePair<string, double>> items) => items[0].Value;

        // Örnek adlar: "0,0" "0,1" … "0,_Total" "_Total" (eski sayaçta "0" "1" … "_Total")
        private double[] ReadCores()
        {
            if (_cores.Read(out var items) != ReadingState.Ok) return null;
            return items.Where(i => !i.Key.Contains("_Total"))
                .OrderBy(i => i.Key.Split(',').Aggregate(0, (n, part) => n * 1000 + (int.TryParse(part, out int v) ? v : 0)))
                .Select(i => Math.Max(0, Math.Min(100, i.Value))).ToArray();
        }

        private void ReadGpus(Snapshot snapshot)
        {
            var state = _gpu.Read(out var items);
            // Sürücü yenilenince veya harici kart takılınca kart yeni bir LUID ile gelir.
            if (state == ReadingState.Ok && _sinceGpuScan.ElapsedMilliseconds > GpuRescanMs
                && items.Any(i => !_knownLuids.Contains(LuidOf(i.Key)))) ScanGpus();

            Reading Load(string luid) => state == ReadingState.Ok ? Reading.Of(BusiestEngine(items, luid)) : new Reading { State = state };
            snapshot.GpuLoads = _gpus.Select(g => Load(g.Luid)).ToArray();
            if (_gpus.Length == 0) snapshot.Values[Metric.Gpu] = Load("luid_"); // liste alınamadı: hepsinin en yoğunu
        }

        private void ScanGpus()
        {
            _sinceGpuScan = Stopwatch.StartNew();
            var found = GpuList.Read(out _knownLuids);
            if (!found.Select(g => g.Id + g.Luid).SequenceEqual(_gpus.Select(g => g.Id + g.Luid))) _gpus = found;
        }

        // Örnek ad: pid_812_luid_0x00000000_0x0000C5D4_phys_0_eng_0_engtype_3D
        private static string LuidOf(string instance)
        {
            int from = instance.IndexOf("luid_", StringComparison.OrdinalIgnoreCase);
            int to = instance.IndexOf("_phys", StringComparison.OrdinalIgnoreCase);
            return from >= 0 && to > from ? instance.Substring(from, to - from) : "";
        }

        /// <summary>Görev Yöneticisi ile aynı hesap: her motorun yükü süreçler arasında toplanır, en yoğun motor gösterilir.</summary>
        private static double BusiestEngine(List<KeyValuePair<string, double>> items, string luid)
        {
            var perEngine = new Dictionary<string, double>();
            foreach (var item in items)
            {
                int from = item.Key.IndexOf(luid, StringComparison.OrdinalIgnoreCase);
                if (from < 0) continue;
                string engine = item.Key.Substring(from);
                perEngine.TryGetValue(engine, out double sum);
                perEngine[engine] = sum + item.Value;
            }
            double max = 0;
            foreach (double v in perEngine.Values) max = Math.Max(max, v);
            return Math.Max(0, Math.Min(100, max));
        }

        private static Reading Memory()
        {
            var m = new Native.MEMORYSTATUSEX { Length = (uint)Marshal.SizeOf(typeof(Native.MEMORYSTATUSEX)) };
            if (!Native.GlobalMemoryStatusEx(ref m) || m.TotalPhys == 0) return Reading.None;
            double used = m.TotalPhys - m.AvailPhys;
            return new Reading { State = ReadingState.Ok, Value = 100.0 * used / m.TotalPhys, UsedBytes = used };
        }

        public void Dispose()
        {
            _stop = true;
            _wake.Set();
            if (_thread.IsAlive) _thread.Join(1000);
        }
    }

    /// <summary>Tek bir PDH sayacı. İlk çalışan yol kullanılır; sayaç yoksa arada bir yeniden denenir.</summary>
    internal sealed class CounterGroup
    {
        private const uint FormatDoubleNoCap = 0x200 | 0x8000;
        private const uint MoreData = 0x800007D2;
        private const int ItemSize = 24, StatusOffset = 8, ValueOffset = 16; // x86 ve x64'te aynı
        private const int RetryMs = 30000;

        private readonly string[] _paths;
        private IntPtr _query, _counter;
        private int _failures;
        private bool _primed;
        private Stopwatch _sinceFailure;

        public CounterGroup(params string[] paths) { _paths = paths; }

        public ReadingState Read(out List<KeyValuePair<string, double>> items)
        {
            items = null;
            if (_query == IntPtr.Zero)
            {
                if (_sinceFailure != null && _sinceFailure.ElapsedMilliseconds < RetryMs) return ReadingState.Unavailable;
                if (!Open()) { _sinceFailure = Stopwatch.StartNew(); return ReadingState.Unavailable; }
            }

            bool collected = Native.PdhCollectQueryData(_query) == 0;
            if (collected && !_primed) { _primed = true; return ReadingState.Waiting; } // hız sayaçları iki örnek ister
            if (collected) items = Format();
            if (items != null && items.Count > 0) { _failures = 0; return ReadingState.Ok; }

            // Tek seferlik boş okuma olağandır; sürerse sorguyu baştan kur.
            if (++_failures < 5) return ReadingState.Waiting;
            Close();
            _sinceFailure = Stopwatch.StartNew();
            return ReadingState.Unavailable;
        }

        private bool Open()
        {
            foreach (string path in _paths)
            {
                if (Native.PdhOpenQueryW(null, IntPtr.Zero, out _query) != 0) { _query = IntPtr.Zero; return false; }
                if (Native.PdhAddEnglishCounterW(_query, path, IntPtr.Zero, out _counter) == 0) return true;
                Close();
            }
            return false;
        }

        private List<KeyValuePair<string, double>> Format()
        {
            uint size = 0;
            uint status = Native.PdhGetFormattedCounterArrayW(_counter, FormatDoubleNoCap, ref size, out _, IntPtr.Zero);
            if (status != MoreData || size == 0) return null;
            IntPtr buffer = Marshal.AllocHGlobal((int)size);
            try
            {
                if (Native.PdhGetFormattedCounterArrayW(_counter, FormatDoubleNoCap, ref size, out uint count, buffer) != 0) return null;
                var list = new List<KeyValuePair<string, double>>((int)count);
                for (int i = 0; i < count; i++)
                {
                    IntPtr item = IntPtr.Add(buffer, i * ItemSize);
                    if ((uint)Marshal.ReadInt32(item, StatusOffset) > 1) continue; // geçerli: 0 ve 1
                    double value = BitConverter.Int64BitsToDouble(Marshal.ReadInt64(item, ValueOffset));
                    list.Add(new KeyValuePair<string, double>(Marshal.PtrToStringUni(Marshal.ReadIntPtr(item)), value));
                }
                return list;
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }

        public void Close()
        {
            if (_query != IntPtr.Zero) Native.PdhCloseQuery(_query);
            _query = _counter = IntPtr.Zero;
            _failures = 0;
            _primed = false;
            _sinceFailure = null;
        }
    }

    /// <summary>Fiziksel ağ kartlarının toplam hızı. VPN ve sanal kartlar aynı trafiği ikinci kez saydıracağı için atlanır.</summary>
    internal sealed class NetworkMeter
    {
        // MIB_IF_ROW2 yerleşimi (x86 ve x64'te aynı)
        private const int FirstRow = 8, RowSize = 1352, FlagsOffset = 1152, InOffset = 1208, OutOffset = 1280;
        private const int HardwareFlag = 1, FilterFlag = 2;

        private Dictionary<long, long[]> _last;
        private readonly Stopwatch _clock = new Stopwatch();

        public void Reset() => _last = null;

        public void Read(out Reading down, out Reading up)
        {
            down = up = Reading.None;
            if (Native.GetIfTable2(out IntPtr table) != 0) { _last = null; return; }
            var now = new Dictionary<long, long[]>();
            try
            {
                int count = Marshal.ReadInt32(table);
                for (int i = 0; i < count; i++)
                {
                    IntPtr row = IntPtr.Add(table, FirstRow + i * RowSize);
                    int flags = Marshal.ReadByte(row, FlagsOffset);
                    if ((flags & HardwareFlag) == 0 || (flags & FilterFlag) != 0) continue;
                    now[Marshal.ReadInt64(row)] = new[] { Marshal.ReadInt64(row, InOffset), Marshal.ReadInt64(row, OutOffset) };
                }
            }
            finally { Native.FreeMibTable(table); }

            double seconds = _clock.Elapsed.TotalSeconds;
            _clock.Restart();
            var last = _last;
            _last = now;
            if (last == null || seconds <= 0) { down = up = new Reading { State = ReadingState.Waiting }; return; }

            double inBytes = 0, outBytes = 0;
            foreach (var pair in now)
            {
                if (!last.TryGetValue(pair.Key, out long[] before)) continue;
                inBytes += Math.Max(0, pair.Value[0] - before[0]); // sürücü sıfırlanınca eksiye düşmesin
                outBytes += Math.Max(0, pair.Value[1] - before[1]);
            }
            down = Reading.Of(inBytes / seconds);
            up = Reading.Of(outBytes / seconds);
        }
    }
}
