using System.IO;
using System.Reflection;
using Microsoft.Win32;

namespace Nabiz
{
    /// <summary>Kullanıcıya özel "Windows ile başlat" kaydı; yönetici izni istemez.</summary>
    internal static class Autostart
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
        private const string ValueName = "Nabiz";

        private static string Command => "\"" + Assembly.GetExecutingAssembly().Location + "\"";

        public static bool IsEnabled
        {
            get
            {
                if (Registered() == null) return false;
                // Görev Yöneticisi'nden kapatılmışsa ilk bayt tek sayıdır.
                using (var key = Registry.CurrentUser.OpenSubKey(ApprovedKey))
                    return !(key?.GetValue(ValueName) is byte[] state && state.Length > 0 && (state[0] & 1) == 1);
            }
            set
            {
                using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (value) key.SetValue(ValueName, Command);
                    else key.DeleteValue(ValueName, false);
                }
                using (var key = Registry.CurrentUser.OpenSubKey(ApprovedKey, true)) key?.DeleteValue(ValueName, false);
            }
        }

        /// <summary>Exe başka klasöre taşındıysa eski kaydı yeni yola çevirir.</summary>
        public static void RepairPath()
        {
            string old = Registered();
            if (old == null || old == Command || File.Exists(old.Trim('"'))) return;
            using (var key = Registry.CurrentUser.CreateSubKey(RunKey)) key.SetValue(ValueName, Command);
        }

        private static string Registered()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(RunKey)) return key?.GetValue(ValueName) as string;
        }
    }
}
