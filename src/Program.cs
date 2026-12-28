using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;
using Microsoft.Web.WebView2.Core;

[assembly: AssemblyTitle("NaverWeatherWidget")]
[assembly: AssemblyProduct("NaverWeatherWidget")]
[assembly: AssemblyVersion("1.2.1.0")]
[assembly: AssemblyFileVersion("1.2.1.0")]

namespace NaverWeatherWidget
{
    public class WidgetRectConfig
    {
        public int x;
        public int y;
        public int w;
        public int h;
        public bool topMost = false;
        public bool visible = true;
    }

    public class WeatherConfig : WidgetRectConfig
    {
        public string place = "Seoul";
        public bool hasCoords = false;
        public double lat = 0;
        public double lon = 0;
        public string displayName = "";
        public WeatherConfig()
        {
            w = 540;
            h = 605;
            try
            {
                Rectangle wa = Screen.PrimaryScreen.WorkingArea;
                x = Math.Max(wa.Left, wa.Right - w);
                y = Math.Max(wa.Top, wa.Bottom - h);
            }
            catch
            {
                x = 300;
                y = 120;
            }
        }
    }

    public class WeatherAppConfig
    {
        public string lang = "en"; // "en" | "ko"
        public string provider = "auto"; // "auto" | "naver" | "kma" | "openmeteo"
        public string unit = "c"; // "c" | "f"
        public string skippedUpdateVersion = "";
        public string lastUpdateCheckUtc = "";
        public string availableUpdateVersion = "";
        public string promptedUpdateVersion = "";
        public WeatherConfig weather = new WeatherConfig();
    }

    static class Program
    {
        private static Mutex _mutex;

        [DllImport("user32.dll")]
        private static extern bool SetProcessDpiAwarenessContext(IntPtr value);

        [STAThread]
        static void Main()
        {
            try { SetProcessDpiAwarenessContext((IntPtr)(-4)); } catch { }
            bool createdNew;
            _mutex = new Mutex(true, "Local\\NaverWeatherWidgetSingle", out createdNew);
            if (!createdNew)
            {
                return;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                Application.Run(new NaverWeatherApp());
            }
            catch (Exception ex)
            {
                try
                {
                    string logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "widget.log");
                    File.AppendAllText(logPath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " [app] FATAL " + ex.ToString() + Environment.NewLine, Encoding.UTF8);
                }
                catch { }
            }
            finally
            {
                if (_mutex != null)
                {
                    try { _mutex.ReleaseMutex(); } catch { }
                    _mutex.Dispose();
                }
            }
        }
    }

    public class NaverWeatherApp : ApplicationContext
    {
        public readonly string BinDir;
        public readonly string RootDir;
        public readonly string WwwDir;
        public readonly string UserDataDir;
        public readonly string LogPath;
        public readonly string ConfigPath;
        public readonly WeatherAppConfig Config;
        public readonly bool DevToolsEnabled;

        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "NaverWeatherWidget";

        private readonly object _logLock = new object();
        private readonly object _cfgLock = new object();
        private readonly object _envLock = new object();
        private readonly JavaScriptSerializer _json = new JavaScriptSerializer();
        private Task<CoreWebView2Environment> _envTask = null;

        private WeatherForm _weatherForm;

        private NotifyIcon _trayIcon;
        private Icon _trayIconObj;
        private Icon _formIconObj;
        private ToolStripMenuItem _miWeather;
        private ToolStripMenuItem _miBringFront;
        private ToolStripMenuItem _miRefresh;
        private ToolStripMenuItem _miCheckUpdate;
        private ToolStripMenuItem _miTopMost;
        private ToolStripMenuItem _miAutoStart;
        private ToolStripMenuItem _miLang;
        private ToolStripMenuItem _miLangKo;
        private ToolStripMenuItem _miLangEn;
        private ToolStripMenuItem _miProvider;
        private ToolStripMenuItem _miProvAuto;
        private ToolStripMenuItem _miProvNaver;
        private ToolStripMenuItem _miProvKma;
        private ToolStripMenuItem _miProvOpenMeteo;
        private ToolStripMenuItem _miUnit;
        private ToolStripMenuItem _miUnitC;
        private ToolStripMenuItem _miUnitF;
        private ToolStripMenuItem _miPos;
        private ToolStripMenuItem _miPosBottomRight;
        private ToolStripMenuItem _miPosTopRight;
        private ToolStripMenuItem _miPosCenter;
        private ToolStripMenuItem _miExit;
        private bool _syncingChecks = false;
        private bool _exiting = false;

        public NaverWeatherApp()
        {
            _json.MaxJsonLength = 8 * 1024 * 1024;
            BinDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
            DirectoryInfo parent = Directory.GetParent(BinDir);
            RootDir = parent != null ? parent.FullName : BinDir;
            WwwDir = Path.Combine(RootDir, "www");
            UserDataDir = Path.Combine(RootDir, "userdata");
            LogPath = Path.Combine(BinDir, "widget.log");
            ConfigPath = Path.Combine(BinDir, "config.json");

            Config = LoadConfig();
            bool devTools = false;
            try
            {
                string[] args = Environment.GetCommandLineArgs();
                for (int i = 1; i < args.Length; i++)
                {
                    if (string.Equals(args[i], "--devtools", StringComparison.OrdinalIgnoreCase))
                    {
                        devTools = true;
                        break;
                    }
                }
            }
            catch { }
            DevToolsEnabled = devTools;
            Log("app", "start standalone weather v1.2.1 root=" + RootDir + " devtools=" + DevToolsEnabled);

            _formIconObj = LoadAppIcon(SystemInformation.IconSize);
            _trayIconObj = LoadAppIcon(SystemInformation.SmallIconSize);

            _weatherForm = new WeatherForm(this);
            if (_formIconObj != null) _weatherForm.Icon = _formIconObj;

            InitTray();

            if (Config.weather.visible) _weatherForm.Show();

            SyncTrayChecks();
        }

        public Task<CoreWebView2Environment> GetWebViewEnvAsync()
        {
            lock (_envLock)
            {
                if (_envTask == null)
                {
                    Directory.CreateDirectory(UserDataDir);
                    _envTask = CoreWebView2Environment.CreateAsync(null, UserDataDir);
                }
                return _envTask;
            }
        }

        private void InitTray()
        {
            ContextMenuStrip menu = new ContextMenuStrip();

            _miWeather = new ToolStripMenuItem("날씨 (Weather)");
            _miWeather.CheckOnClick = true;
            _miWeather.Click += delegate
            {
                if (_syncingChecks) return;
                SetWidgetVisible(_miWeather.Checked);
            };

            _miBringFront = new ToolStripMenuItem("앞으로 가져오기");
            _miBringFront.Click += delegate { BringToFront(true); };

            _miRefresh = new ToolStripMenuItem("새로고침");
            _miRefresh.Click += delegate
            {
                Log("app", "refresh");
                if (_weatherForm != null && !_weatherForm.IsDisposed) _weatherForm.RefreshNow();
            };

            _miCheckUpdate = new ToolStripMenuItem("업데이트 확인");
            _miCheckUpdate.Click += delegate
            {
                Log("app", "check_update_manual");
                if (_weatherForm != null && !_weatherForm.IsDisposed) _weatherForm.CheckForUpdatesNow(true);
            };

            _miTopMost = new ToolStripMenuItem("항상 위에 고정");
            _miTopMost.CheckOnClick = true;
            _miTopMost.Click += delegate
            {
                if (_syncingChecks) return;
                bool tm = _miTopMost.Checked;
                if (_weatherForm != null && !_weatherForm.IsDisposed) _weatherForm.SetTopMost(tm);
                SaveConfig();
                Log("app", "topmost " + tm);
                SyncTrayChecks();
            };

            _miAutoStart = new ToolStripMenuItem("Windows 시작 시 자동 실행");
            _miAutoStart.CheckOnClick = true;
            _miAutoStart.Click += delegate
            {
                if (_syncingChecks) return;
                SetAutoStart(_miAutoStart.Checked);
                SyncTrayChecks();
            };

            _miLang = new ToolStripMenuItem("언어 (Language)");
            _miLangKo = new ToolStripMenuItem("한국어");
            _miLangKo.CheckOnClick = false;
            _miLangKo.Click += delegate { SetLanguage("ko"); };
            _miLangEn = new ToolStripMenuItem("English");
            _miLangEn.CheckOnClick = false;
            _miLangEn.Click += delegate { SetLanguage("en"); };
            _miLang.DropDownItems.Add(_miLangKo);
            _miLang.DropDownItems.Add(_miLangEn);

            _miProvider = new ToolStripMenuItem("날씨 소스 (Source)");
            _miProvAuto = new ToolStripMenuItem("자동 (한국/해외)");
            _miProvAuto.CheckOnClick = false;
            _miProvAuto.Click += delegate { SetProvider("auto"); };
            _miProvNaver = new ToolStripMenuItem("네이버 날씨 (한국)");
            _miProvNaver.CheckOnClick = false;
            _miProvNaver.Click += delegate { SetProvider("naver"); };
            _miProvKma = new ToolStripMenuItem("기상청 (한국)");
            _miProvKma.CheckOnClick = false;
            _miProvKma.Click += delegate { SetProvider("kma"); };
            _miProvOpenMeteo = new ToolStripMenuItem("Open-Meteo (전 세계)");
            _miProvOpenMeteo.CheckOnClick = false;
            _miProvOpenMeteo.Click += delegate { SetProvider("openmeteo"); };
            _miProvider.DropDownItems.Add(_miProvAuto);
            _miProvider.DropDownItems.Add(_miProvNaver);
            _miProvider.DropDownItems.Add(_miProvKma);
            _miProvider.DropDownItems.Add(_miProvOpenMeteo);

            _miUnit = new ToolStripMenuItem("온도 단위 (Unit)");
            _miUnitC = new ToolStripMenuItem("섭씨 (°C)");
            _miUnitC.CheckOnClick = false;
            _miUnitC.Click += delegate { SetUnit("c"); };
            _miUnitF = new ToolStripMenuItem("화씨 (°F)");
            _miUnitF.CheckOnClick = false;
            _miUnitF.Click += delegate { SetUnit("f"); };
            _miUnit.DropDownItems.Add(_miUnitC);
            _miUnit.DropDownItems.Add(_miUnitF);

            _miPos = new ToolStripMenuItem("위치·크기 초기화");
            _miPosBottomRight = new ToolStripMenuItem("우측 하단");
            _miPosBottomRight.Click += delegate { SetWidgetVisible(true); ApplyPresetBounds("bottomRight"); };
            _miPosTopRight = new ToolStripMenuItem("우측 상단");
            _miPosTopRight.Click += delegate { SetWidgetVisible(true); ApplyPresetBounds("topRight"); };
            _miPosCenter = new ToolStripMenuItem("화면 중앙");
            _miPosCenter.Click += delegate { SetWidgetVisible(true); ApplyPresetBounds("center"); };
            _miPos.DropDownItems.Add(_miPosBottomRight);
            _miPos.DropDownItems.Add(_miPosTopRight);
            _miPos.DropDownItems.Add(_miPosCenter);

            _miExit = new ToolStripMenuItem("종료");
            _miExit.Click += delegate { ExitApp(); };

            menu.Items.Add(_miWeather);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(_miBringFront);
            menu.Items.Add(_miRefresh);
            menu.Items.Add(_miCheckUpdate);
            menu.Items.Add(_miTopMost);
            menu.Items.Add(_miAutoStart);
            menu.Items.Add(_miLang);
            menu.Items.Add(_miProvider);
            menu.Items.Add(_miUnit);
            menu.Items.Add(_miPos);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(_miExit);

            _trayIcon = new NotifyIcon();
            _trayIcon.Text = "네이버 날씨";
            _trayIcon.Icon = _trayIconObj ?? SystemIcons.Application;
            _trayIcon.ContextMenuStrip = menu;
            _trayIcon.Visible = true;
            _trayIcon.DoubleClick += delegate { BringToFront(true); };
            ApplyTrayLanguage();
        }

        public void SetLanguage(string lang)
        {
            string norm = (lang == "en") ? "en" : "ko";
            Config.lang = norm;
            SaveConfig();
            Log("app", "lang=" + norm);
            ApplyTrayLanguage();
            SyncTrayChecks();
            if (_weatherForm != null && !_weatherForm.IsDisposed) _weatherForm.OnLanguageChanged();
        }

        public void SetProvider(string provider)
        {
            string norm = "auto";
            if (provider == "naver") norm = "naver";
            else if (provider == "kma") norm = "kma";
            else if (provider == "openmeteo") norm = "openmeteo";
            if (Config.provider == norm) return;
            Config.provider = norm;
            SaveConfig();
            Log("app", "provider=" + norm);
            SyncTrayChecks();
            if (_weatherForm != null && !_weatherForm.IsDisposed) _weatherForm.OnProviderChanged();
        }

        public void SetUnit(string unit)
        {
            string norm = (unit == "f") ? "f" : "c";
            if (Config.unit == norm) return;
            Config.unit = norm;
            SaveConfig();
            Log("app", "unit=" + norm);
            SyncTrayChecks();
            if (_weatherForm != null && !_weatherForm.IsDisposed) _weatherForm.OnUnitChanged();
        }

        public Rectangle GetPresetBounds(string preset)
        {
            const int defaultW = 540;
            const int defaultH = 605;
            Rectangle wa;
            try
            {
                Screen scr = (_weatherForm != null && !_weatherForm.IsDisposed && _weatherForm.IsHandleCreated)
                    ? Screen.FromControl(_weatherForm)
                    : Screen.PrimaryScreen;
                wa = scr.WorkingArea;
            }
            catch
            {
                return new Rectangle(300, 120, defaultW, defaultH);
            }

            int x = wa.Left + Math.Max(0, (wa.Width - defaultW) / 2);
            int y = wa.Top + Math.Max(0, (wa.Height - defaultH) / 2);
            if (preset == "bottomRight")
            {
                x = Math.Max(wa.Left, wa.Right - defaultW);
                y = Math.Max(wa.Top, wa.Bottom - defaultH);
            }
            else if (preset == "topRight")
            {
                x = Math.Max(wa.Left, wa.Right - defaultW);
                y = wa.Top;
            }
            return new Rectangle(x, y, defaultW, defaultH);
        }

        public void ApplyPresetBounds(string preset)
        {
            if (_weatherForm == null || _weatherForm.IsDisposed) return;
            Rectangle r = GetPresetBounds(preset);
            _weatherForm.ApplyBounds(r.X, r.Y, r.Width, r.Height);
            Log("app", "preset_bounds " + preset + " " + r.X + "," + r.Y + "," + r.Width + "," + r.Height);
        }

        private string GetStartupShortcutPath()
        {
            try
            {
                string startup = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
                return Path.Combine(startup, "NaverWeatherWidget.lnk");
            }
            catch
            {
                return "";
            }
        }

        public bool IsAutoStartEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                {
                    if (key != null)
                    {
                        object val = key.GetValue(RunValueName);
                        if (val != null && !string.IsNullOrEmpty(Convert.ToString(val))) return true;
                    }
                }
            }
            catch { }
            try
            {
                string lnk = GetStartupShortcutPath();
                if (!string.IsNullOrEmpty(lnk) && File.Exists(lnk)) return true;
            }
            catch { }
            return false;
        }

        public void SetAutoStart(bool enable)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (key != null)
                    {
                        if (enable)
                        {
                            key.SetValue(RunValueName, "\"" + Application.ExecutablePath + "\"");
                        }
                        else
                        {
                            key.DeleteValue(RunValueName, false);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log("app", "error autostart_reg: " + ex.Message);
            }

            if (!enable)
            {
                try
                {
                    string lnk = GetStartupShortcutPath();
                    if (!string.IsNullOrEmpty(lnk) && File.Exists(lnk)) File.Delete(lnk);
                }
                catch (Exception ex)
                {
                    Log("app", "error autostart_lnk: " + ex.Message);
                }
            }
            Log("app", "autostart=" + enable);
        }

        private void ApplyTrayLanguage()
        {
            if (_miWeather == null) return;
            bool en = (Config.lang == "en");
            _miWeather.Text = en ? "Weather" : "날씨 (Weather)";
            _miBringFront.Text = en ? "Bring to Front" : "앞으로 가져오기";
            _miRefresh.Text = en ? "Refresh" : "새로고침";
            if (_miCheckUpdate != null) _miCheckUpdate.Text = en ? "Check for Updates" : "업데이트 확인";
            _miTopMost.Text = en ? "Always on Top" : "항상 위에 고정";
            _miAutoStart.Text = en ? "Start with Windows" : "Windows 시작 시 자동 실행";
            _miLang.Text = en ? "Language" : "언어 (Language)";
            if (_miProvider != null) _miProvider.Text = en ? "Weather Source" : "날씨 소스 (Source)";
            if (_miProvAuto != null) _miProvAuto.Text = en ? "Auto (Korea / Global)" : "자동 (한국/해외)";
            if (_miProvNaver != null) _miProvNaver.Text = en ? "Naver Weather (Korea)" : "네이버 날씨 (한국)";
            if (_miProvKma != null) _miProvKma.Text = en ? "KMA (Korea)" : "기상청 (한국)";
            if (_miProvOpenMeteo != null) _miProvOpenMeteo.Text = en ? "Open-Meteo (Global)" : "Open-Meteo (전 세계)";
            if (_miUnit != null) _miUnit.Text = en ? "Temperature Unit" : "온도 단위 (Unit)";
            if (_miUnitC != null) _miUnitC.Text = en ? "Celsius (°C)" : "섭씨 (°C)";
            if (_miUnitF != null) _miUnitF.Text = en ? "Fahrenheit (°F)" : "화씨 (°F)";
            _miPos.Text = en ? "Reset Position / Size" : "위치·크기 초기화";
            _miPosBottomRight.Text = en ? "Bottom Right" : "우측 하단";
            _miPosTopRight.Text = en ? "Top Right" : "우측 상단";
            _miPosCenter.Text = en ? "Center Screen" : "화면 중앙";
            _miExit.Text = en ? "Quit" : "종료";
            if (_trayIcon != null) _trayIcon.Text = en ? "Naver Weather" : "네이버 날씨";
        }

        public string GetCurrentVersionString()
        {
            try
            {
                Version v = Assembly.GetExecutingAssembly().GetName().Version;
                if (v != null)
                {
                    return v.Major.ToString(CultureInfo.InvariantCulture) + "."
                        + v.Minor.ToString(CultureInfo.InvariantCulture) + "."
                        + Math.Max(0, v.Build).ToString(CultureInfo.InvariantCulture);
                }
            }
            catch { }
            return "1.2.1";
        }

        public void ShowTrayNotice(string title, string text)
        {
            try
            {
                if (_trayIcon != null)
                {
                    _trayIcon.ShowBalloonTip(4000, title, text, ToolTipIcon.Info);
                }
            }
            catch { }
        }

        public void SetWidgetVisible(bool visible)
        {
            Config.weather.visible = visible;
            if (visible) { _weatherForm.Show(); _weatherForm.BringToFront(); }
            else { _weatherForm.Hide(); }
            SaveConfig();
            Log("app", "visible=" + visible);
            SyncTrayChecks();
        }

        private void BringToFront(bool showIfHidden)
        {
            if (!Config.weather.visible && showIfHidden)
            {
                SetWidgetVisible(true);
                return;
            }
            if (Config.weather.visible && !_weatherForm.IsDisposed)
            {
                _weatherForm.Show();
                _weatherForm.BringToFront();
            }
        }

        public void SyncTrayChecks()
        {
            if (_miWeather == null) return;
            _syncingChecks = true;
            try
            {
                _miWeather.Checked = Config.weather.visible;
                _miTopMost.Checked = Config.weather.topMost;
                if (_miAutoStart != null) _miAutoStart.Checked = IsAutoStartEnabled();
                if (_miLangKo != null) _miLangKo.Checked = (Config.lang != "en");
                if (_miLangEn != null) _miLangEn.Checked = (Config.lang == "en");
                if (_miProvAuto != null) _miProvAuto.Checked = (Config.provider != "naver" && Config.provider != "kma" && Config.provider != "openmeteo");
                if (_miProvNaver != null) _miProvNaver.Checked = (Config.provider == "naver");
                if (_miProvKma != null) _miProvKma.Checked = (Config.provider == "kma");
                if (_miProvOpenMeteo != null) _miProvOpenMeteo.Checked = (Config.provider == "openmeteo");
                if (_miUnitC != null) _miUnitC.Checked = (Config.unit != "f");
                if (_miUnitF != null) _miUnitF.Checked = (Config.unit == "f");
            }
            finally
            {
                _syncingChecks = false;
            }
        }

        public void ExitApp()
        {
            if (_exiting) return;
            _exiting = true;
            Log("app", "exit_app");
            SaveConfig();

            if (_weatherForm != null && !_weatherForm.IsDisposed)
            {
                _weatherForm.AllowClose = true;
                try { _weatherForm.Close(); } catch { }
                try { _weatherForm.Dispose(); } catch { }
            }
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                _trayIcon = null;
            }
            if (_trayIconObj != null && _trayIconObj != SystemIcons.Application)
            {
                _trayIconObj.Dispose();
                _trayIconObj = null;
            }
            if (_formIconObj != null && _formIconObj != SystemIcons.Application)
            {
                _formIconObj.Dispose();
                _formIconObj = null;
            }
            ExitThread();
        }

        private Icon LoadAppIcon(Size preferredSize)
        {
            try
            {
                string icoPath = Path.Combine(BinDir, "app.ico");
                if (File.Exists(icoPath)) return new Icon(icoPath, preferredSize);
            }
            catch { }
            try
            {
                Icon assoc = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (assoc != null) return assoc;
            }
            catch { }
            return SystemIcons.Application;
        }

        private static WeatherAppConfig CreateDefaultConfig()
        {
            WeatherAppConfig cfg = new WeatherAppConfig();
            cfg.lang = "en";
            cfg.provider = "auto";
            cfg.weather.place = "Seoul";
            try
            {
                if (string.Equals(RegionInfo.CurrentRegion.TwoLetterISORegionName, "US", StringComparison.OrdinalIgnoreCase))
                {
                    cfg.unit = "f";
                }
            }
            catch { }
            return cfg;
        }

        private WeatherAppConfig LoadConfig()
        {
            try
            {
                if (File.Exists(ConfigPath))
                {
                    string raw = File.ReadAllText(ConfigPath, Encoding.UTF8);
                    WeatherAppConfig cfg = _json.Deserialize<WeatherAppConfig>(raw);
                    if (cfg != null)
                    {
                        if (cfg.lang != "ko") cfg.lang = "en";
                        if (cfg.provider != "naver" && cfg.provider != "kma" && cfg.provider != "openmeteo") cfg.provider = "auto";
                        if (cfg.unit != "f") cfg.unit = "c";
                        if (cfg.skippedUpdateVersion == null) cfg.skippedUpdateVersion = "";
                        if (cfg.lastUpdateCheckUtc == null) cfg.lastUpdateCheckUtc = "";
                        if (cfg.availableUpdateVersion == null) cfg.availableUpdateVersion = "";
                        if (cfg.promptedUpdateVersion == null) cfg.promptedUpdateVersion = "";
                        if (cfg.weather == null) cfg.weather = new WeatherConfig();
                        if (cfg.weather.displayName == null) cfg.weather.displayName = "";
                        if (string.IsNullOrEmpty(cfg.weather.place)) cfg.weather.place = (cfg.lang == "ko") ? "서울" : "Seoul";
                        return cfg;
                    }
                }
            }
            catch { }
            return CreateDefaultConfig();
        }

        public void SaveConfig()
        {
            lock (_cfgLock)
            {
                try
                {
                    string raw = _json.Serialize(Config);
                    File.WriteAllText(ConfigPath, raw, Encoding.UTF8);
                }
                catch { }
            }
        }

        public void Log(string tag, string msg)
        {
            lock (_logLock)
            {
                try
                {
                    File.AppendAllText(
                        LogPath,
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " [" + tag + "] " + msg + Environment.NewLine,
                        Encoding.UTF8
                    );
                }
                catch { }
            }
        }
    }
}
