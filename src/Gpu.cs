using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace Nabiz
{
    internal sealed class Gpu
    {
        /// <summary>Ayar dosyasında kullanılan kimlik. LUID her açılışta değiştiği için ada dayanır.</summary>
        public string Id;
        /// <summary>Sürücü ad bildirmiyorsa null.</summary>
        public string Name;
        /// <summary>GPU Engine sayaç adlarındaki "luid_0x…_0x…" parçası.</summary>
        public string Luid;
    }

    /// <summary>Ekran kartlarını çekirdekten listeler; üretici sürücüsüne veya yönetici iznine ihtiyaç duymaz.</summary>
    internal static class GpuList
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct AdapterInfo { public uint Handle, LuidLow; public int LuidHigh; public uint Sources; public int Precise; }

        [StructLayout(LayoutKind.Sequential)]
        private struct EnumAdapters { public uint Count; public IntPtr Adapters; }

        [StructLayout(LayoutKind.Sequential)]
        private struct QueryInfo { public uint Handle; public int Type; public IntPtr Data; public uint Size; }

        [DllImport("gdi32.dll")] private static extern int D3DKMTEnumAdapters2(ref EnumAdapters args);
        [DllImport("gdi32.dll")] private static extern int D3DKMTQueryAdapterInfo(ref QueryInfo args);
        [DllImport("gdi32.dll")] private static extern int D3DKMTCloseAdapter(ref uint handle);

        private const int RegistryInfo = 8, AdapterType = 15;
        private const int NameChars = 260, RegistryInfoSize = NameChars * 2 * 4;
        private const int RenderSupported = 1, SoftwareDevice = 4;

        /// <param name="allLuids">Yazılımsal olanlar dahil görülen tüm bağdaştırıcılar.</param>
        public static Gpu[] Read(out HashSet<string> allLuids)
        {
            allLuids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var list = new List<Gpu>();
            // Görev Yöneticisi GPU 0, GPU 1… numaralarını LUID sırasıyla verir.
            foreach (var adapter in Enumerate().OrderBy(a => ((long)a.LuidHigh << 32) | a.LuidLow))
            {
                uint handle = adapter.Handle;
                try
                {
                    string luid = $"luid_0x{adapter.LuidHigh:X8}_0x{adapter.LuidLow:X8}";
                    if (!allLuids.Add(luid)) continue;
                    int type = Query(handle, AdapterType, 4, p => Marshal.ReadInt32(p));
                    if ((type & RenderSupported) == 0 || (type & SoftwareDevice) != 0) continue;
                    string name = Query(handle, RegistryInfo, RegistryInfoSize, p => Marshal.PtrToStringUni(p));
                    name = string.IsNullOrWhiteSpace(name) ? null : name.Trim();
                    string id = name ?? "Ekran kartı"; // settings.json'a yazılır, dile göre değişmemeli
                    int same = list.Count(g => g.Name == name);
                    list.Add(new Gpu { Name = name, Id = same == 0 ? id : id + " #" + (same + 1), Luid = luid });
                }
                finally { D3DKMTCloseAdapter(ref handle); }
            }
            return list.ToArray();
        }

        private static AdapterInfo[] Enumerate()
        {
            const int max = 64;
            int size = Marshal.SizeOf(typeof(AdapterInfo));
            IntPtr buffer = Marshal.AllocHGlobal(max * size);
            try
            {
                var args = new EnumAdapters { Count = max, Adapters = buffer };
                if (D3DKMTEnumAdapters2(ref args) != 0) return new AdapterInfo[0];
                return Enumerable.Range(0, (int)args.Count)
                    .Select(i => (AdapterInfo)Marshal.PtrToStructure(IntPtr.Add(buffer, i * size), typeof(AdapterInfo))).ToArray();
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }

        private static T Query<T>(uint handle, int type, int size, Func<IntPtr, T> read)
        {
            IntPtr data = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.Copy(new byte[size], 0, data, size);
                var args = new QueryInfo { Handle = handle, Type = type, Data = data, Size = (uint)size };
                return D3DKMTQueryAdapterInfo(ref args) == 0 ? read(data) : default;
            }
            finally { Marshal.FreeHGlobal(data); }
        }
    }
}
