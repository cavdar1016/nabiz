using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace Nabiz
{
    internal sealed class Program
    {
        private readonly AppSettings _settings = SettingsStore.Load();
        private readonly Application _app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        private readonly DispatcherTimer _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        private readonly Forms.ContextMenuStrip _menu = new Forms.ContextMenuStrip();
        private OverlayWindow _overlay;
        private SettingsWindow _settingsWindow;
        private Sampler _sampler;
        private Action _nameMenu; // menüyü seçili dilde yazar

        [STAThread]
        private static void Main()
        {
            using (var mutex = new Mutex(true, @"Local\Nabiz.TekKopya", out bool first))
            using (var openSettings = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\Nabiz.AyarlariAc"))
            {
                if (!first) { openSettings.Set(); return; } // zaten çalışıyor: onun ayarlarını aç
                try { new Program().Run(openSettings); }
                catch (Exception e)
                {
                    Forms.MessageBox.Show(Texts.Now.Crashed + "\n\n" + e, "Nabız",
                        Forms.MessageBoxButtons.OK, Forms.MessageBoxIcon.Error);
                }
                GC.KeepAlive(mutex);
            }
        }

        private void Run(EventWaitHandle openSettings)
        {
            Texts.Use(_settings.Language);
            Forms.Application.EnableVisualStyles();
            try { Autostart.RepairPath(); }
            catch (Exception e) when (e is UnauthorizedAccessException || e is System.Security.SecurityException || e is IOException) { }

            _sampler = new Sampler(Publish);
            _overlay = new OverlayWindow(_settings, _sampler.InitialGpus);
            _overlay.Moved += ScheduleSave;
            _overlay.SettingsRequested += ShowSettings;
            _overlay.MenuRequested += ShowMenuAtCursor;
            _overlay.GpusChanged += () => _settingsWindow?.Refresh();
            _saveTimer.Tick += (s, e) => { _saveTimer.Stop(); SettingsStore.Save(_settings); };

            BuildMenu();
            using (var icon = LoadIcon())
            using (var tray = new Forms.NotifyIcon { Icon = icon, Text = "Nabız", ContextMenuStrip = _menu, Visible = true })
            using (_sampler)
            {
                tray.DoubleClick += (s, e) => ShowSettings();
                var wait = ThreadPool.RegisterWaitForSingleObject(openSettings,
                    (s, timedOut) => _app.Dispatcher.BeginInvoke(new Action(ShowSettings)), null, Timeout.Infinite, false);
                EventHandler displayChanged = (s, e) => _app.Dispatcher.BeginInvoke(new Action(_overlay.RestorePosition));
                SystemEvents.DisplaySettingsChanged += displayChanged;

                _sampler.Configure(_settings);
                _sampler.Start();
                _overlay.Show();
                _overlay.RestorePosition(); // pencere boyutu ancak Show'dan sonra belli
                _app.Run();

                SystemEvents.DisplaySettingsChanged -= displayChanged;
                wait.Unregister(null);
                tray.Visible = false;
                SettingsStore.Save(_settings);
            }
        }

        private void Publish(Snapshot snapshot) =>
            _app.Dispatcher.BeginInvoke(new Action(() => _overlay.Update(snapshot)));

        private void SettingsChanged()
        {
            _sampler.Configure(_settings);
            _overlay.ApplySettings();
            _nameMenu();
            ScheduleSave();
        }

        private void ScheduleSave()
        {
            _saveTimer.Stop();
            _saveTimer.Start();
        }

        private void ShowSettings()
        {
            if (_settingsWindow == null)
            {
                _settingsWindow = new SettingsWindow(_settings, () => _overlay.Gpus, SettingsChanged);
                _settingsWindow.Closed += (s, e) => _settingsWindow = null;
                _settingsWindow.Show();
            }
            if (_settingsWindow.WindowState == WindowState.Minimized) _settingsWindow.WindowState = WindowState.Normal;
            if (!_overlay.IsVisible) _overlay.Show();
            _settingsWindow.Activate();
        }

        private void BuildMenu()
        {
            var settings = new Forms.ToolStripMenuItem("", null, (s, e) => ShowSettings());
            settings.Font = new System.Drawing.Font(settings.Font, System.Drawing.FontStyle.Bold);
            var locked = new Forms.ToolStripMenuItem("", null, (s, e) =>
            {
                _settings.Locked = !_settings.Locked;
                SettingsChanged();
                _settingsWindow?.Refresh();
            });
            var visible = new Forms.ToolStripMenuItem("", null, (s, e) =>
            {
                if (_overlay.IsVisible) _overlay.Hide(); else _overlay.Show();
            });
            _menu.Items.Add(settings);
            _menu.Items.Add(locked);
            _menu.Items.Add(visible);
            _menu.Items.Add(new Forms.ToolStripSeparator());
            var exit = new Forms.ToolStripMenuItem("", null, (s, e) => _app.Shutdown());
            _menu.Items.Add(exit);
            _nameMenu = () =>
            {
                settings.Text = Texts.Now.MenuSettings;
                locked.Text = Texts.Now.MenuLock;
                visible.Text = Texts.Now.MenuShow;
                exit.Text = Texts.Now.MenuExit;
            };
            _nameMenu();
            _menu.Opening += (s, e) => { locked.Checked = _settings.Locked; visible.Checked = _overlay.IsVisible; };
        }

        private void ShowMenuAtCursor()
        {
            _menu.Show(Forms.Cursor.Position);
            Native.SetForegroundWindow(_menu.Handle); // dışarı tıklayınca kapanabilsin
        }

        private static System.Drawing.Icon LoadIcon()
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("nabiz.ico"))
                return new System.Drawing.Icon(stream, Forms.SystemInformation.SmallIconSize);
        }
    }
}
