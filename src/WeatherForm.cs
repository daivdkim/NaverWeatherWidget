using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

namespace NaverWeatherWidget
{
    public class WeatherForm : SnapWidgetForm
    {
        private readonly NaverWeatherApp _app;
        private readonly string _wwwDir;
        private readonly string _cachePath;

        private class PlaceRequest
        {
            public string Place;
            public bool HasCoords;
            public double Lat;
            public double Lon;
            public string DisplayName;
        }

        private static readonly Dictionary<string, string> US_STATE_MAP = BuildUsStateMap();
        private static readonly Dictionary<string, string> US_STATE_ABBR = BuildUsStateAbbr();

        private static Dictionary<string, string> BuildUsStateMap()
        {
            Dictionary<string, string> m = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            m["AL"] = "Alabama"; m["AK"] = "Alaska"; m["AZ"] = "Arizona"; m["AR"] = "Arkansas";
            m["CA"] = "California"; m["CO"] = "Colorado"; m["CT"] = "Connecticut"; m["DE"] = "Delaware";
            m["DC"] = "District of Columbia"; m["FL"] = "Florida"; m["GA"] = "Georgia"; m["HI"] = "Hawaii";
            m["ID"] = "Idaho"; m["IL"] = "Illinois"; m["IN"] = "Indiana"; m["IA"] = "Iowa";
            m["KS"] = "Kansas"; m["KY"] = "Kentucky"; m["LA"] = "Louisiana"; m["ME"] = "Maine";
            m["MD"] = "Maryland"; m["MA"] = "Massachusetts"; m["MI"] = "Michigan"; m["MN"] = "Minnesota";
            m["MS"] = "Mississippi"; m["MO"] = "Missouri"; m["MT"] = "Montana"; m["NE"] = "Nebraska";
            m["NV"] = "Nevada"; m["NH"] = "New Hampshire"; m["NJ"] = "New Jersey"; m["NM"] = "New Mexico";
            m["NY"] = "New York"; m["NC"] = "North Carolina"; m["ND"] = "North Dakota"; m["OH"] = "Ohio";
            m["OK"] = "Oklahoma"; m["OR"] = "Oregon"; m["PA"] = "Pennsylvania"; m["RI"] = "Rhode Island";
            m["SC"] = "South Carolina"; m["SD"] = "South Dakota"; m["TN"] = "Tennessee"; m["TX"] = "Texas";
            m["UT"] = "Utah"; m["VT"] = "Vermont"; m["VA"] = "Virginia"; m["WA"] = "Washington";
            m["WV"] = "West Virginia"; m["WI"] = "Wisconsin"; m["WY"] = "Wyoming";
            return m;
        }

        private static Dictionary<string, string> BuildUsStateAbbr()
        {
            Dictionary<string, string> r = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, string> kv in US_STATE_MAP)
            {
                r[kv.Value] = kv.Key;
            }
            return r;
        }

        private readonly JavaScriptSerializer _json = new JavaScriptSerializer();
        private readonly CookieContainer _cookies = new CookieContainer();
        private readonly object _pendingLock = new object();
        private PlaceRequest _pendingReq = null;
        private volatile int _latestSearchReqId = 0;
        private const string RELEASES_LATEST_URL = "https://github.com/daivdkim/NaverWeatherWidget/releases/latest";
        private const string RELEASES_TAG_PREFIX = "https://github.com/daivdkim/NaverWeatherWidget/releases/tag/";
        private volatile bool _fetchBusy = false;
        private volatile bool _updateCheckBusy = false;
        private string _availableUpdateTag = "";
        private string _availableUpdateUrl = "";
        private System.Windows.Forms.Timer _startupUpdateTimer;
        private System.Windows.Forms.Timer _updateTimer;
        private DateTime _lastFetchUtc = DateTime.MinValue;
        private string _lastWeatherJson = "";
        private string _lastWeatherSource = "naver";
        private string _lastKmaDongCode = "";

        private static readonly Dictionary<string, string> KMA_EN_CITY_MAP = BuildKmaEnCityMap();

        private static Dictionary<string, string> BuildKmaEnCityMap()
        {
            Dictionary<string, string> m = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            m["Seoul"] = "서울"; m["Busan"] = "부산"; m["Incheon"] = "인천";
            m["Daegu"] = "대구"; m["Daejeon"] = "대전"; m["Gwangju"] = "광주";
            m["Ulsan"] = "울산"; m["Jeju"] = "제주"; m["Sejong"] = "세종";
            m["Suwon"] = "수원"; m["Gwangmyeong"] = "광명"; m["Seongnam"] = "성남";
            m["Goyang"] = "고양"; m["Yongin"] = "용인"; m["Changwon"] = "창원";
            m["Gangnam"] = "강남"; m["Cheongju"] = "청주"; m["Jeonju"] = "전주";
            m["Pohang"] = "포항"; m["Gimhae"] = "김해"; m["Cheonan"] = "천안";
            m["Chuncheon"] = "춘천"; m["Gangneung"] = "강릉"; m["Wonju"] = "원주";
            m["Ansan"] = "안산"; m["Anyang"] = "안양"; m["Bucheon"] = "부천";
            m["Hwaseong"] = "화성"; m["Pyeongtaek"] = "평택"; m["Namyangju"] = "남양주";
            m["Paju"] = "파주"; m["Uijeongbu"] = "의정부"; m["Yeosu"] = "여수";
            m["Mokpo"] = "목포"; m["Gyeongju"] = "경주"; m["Gimpo"] = "김포";
            m["Siheung"] = "시흥"; m["Bundang"] = "분당"; m["Songdo"] = "송도";
            return m;
        }

        public WeatherForm(NaverWeatherApp app)
        {
            _app = app;
            _json.MaxJsonLength = 8 * 1024 * 1024;
            _wwwDir = Path.Combine(_app.WwwDir, "weather");
            _cachePath = Path.Combine(_app.BinDir, "weather_cache.json");

            try
            {
                if (File.Exists(_cachePath))
                {
                    _lastWeatherJson = File.ReadAllText(_cachePath, Encoding.UTF8);
                    Dictionary<string, object> cached = TryGetDict(_json.DeserializeObject(_lastWeatherJson));
                    string src = TryGetString(cached, "source");
                    if (src == "openmeteo" || src == "kma" || src == "naver") _lastWeatherSource = src;
                    string dc = TryGetString(cached, "dongCode");
                    if (!string.IsNullOrEmpty(dc)) _lastKmaDongCode = dc;
                }
            }
            catch { }

            InsetX = 2;
            InsetY = 9;
            CornerRadius = 16f;
            CardFillColor = Color.White;
            CardBorderColor = Color.FromArgb(255, 229, 229, 229);
            WebBgColor = Color.White;

            WeatherConfig cfg = _app.Config.weather;
            if (string.IsNullOrEmpty(cfg.place)) cfg.place = (_app.Config.lang == "ko") ? "서울" : "Seoul";

            this.Text = "NaverWeather WebView2";
            this.Bounds = new Rectangle(cfg.x, cfg.y, Math.Max(420, cfg.w), Math.Max(440, cfg.h));
            this.MinimumSize = new Size(420, 440);
            this.TopMost = cfg.topMost;

            InitWebViewControl();
            RestoreSavedUpdateState();
            InitUpdateTimers();
            _app.Log("weather", "init x=" + this.Left + " y=" + this.Top + " w=" + this.Width + " h=" + this.Height + " place=" + cfg.place + " topMost=" + this.TopMost + " lang=" + _app.Config.lang + " provider=" + _app.Config.provider + " unit=" + _app.Config.unit);

            this.Load += OnWidgetLoad;
        }

        public void OnLanguageChanged()
        {
            PushStateSnapshot();
        }

        public void OnProviderChanged()
        {
            PushStateSnapshot();
            RefreshNow();
        }

        public void OnUnitChanged()
        {
            PushStateSnapshot();
        }

        private PlaceRequest CreateSavedPlaceRequest()
        {
            WeatherConfig cfg = _app.Config.weather;
            PlaceRequest r = new PlaceRequest();
            r.Place = cfg.place;
            r.HasCoords = cfg.hasCoords;
            r.Lat = cfg.lat;
            r.Lon = cfg.lon;
            r.DisplayName = cfg.displayName;
            return r;
        }

        public void RefreshNow()
        {
            FetchWeatherAsync(CreateSavedPlaceRequest(), false, true, false);
        }

        public void SetTopMost(bool value)
        {
            _app.Config.weather.topMost = value;
            this.TopMost = value;
            PushStateSnapshot();
        }

        public void ApplyBounds(int x, int y, int w, int h)
        {
            this.Bounds = new Rectangle(x, y, w, h);
            _app.Config.weather.x = x;
            _app.Config.weather.y = y;
            _app.Config.weather.w = w;
            _app.Config.weather.h = h;
            _app.SaveConfig();
            LayoutWebView();
            this.Invalidate();
        }

        protected override void OnBoundsLiveChanged()
        {
            if (this.WindowState == FormWindowState.Normal)
            {
                _app.Config.weather.x = this.Left;
                _app.Config.weather.y = this.Top;
                if (this.Width >= 420) _app.Config.weather.w = this.Width;
                if (this.Height >= 440) _app.Config.weather.h = this.Height;
            }
        }

        protected override void OnBoundsCommitted()
        {
            if (this.WindowState == FormWindowState.Normal)
            {
                OnBoundsLiveChanged();
                _app.SaveConfig();
            }
        }

        protected override void OnHiddenByUser()
        {
            _app.Config.weather.visible = false;
            _app.SaveConfig();
            _app.SyncTrayChecks();
        }

        protected override void OnWidgetShutdown()
        {
            StopUpdateTimers();
            _app.Log("weather", "exit");
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                StopUpdateTimers();
            }
            base.Dispose(disposing);
        }

        private async void OnWidgetLoad(object sender, EventArgs e)
        {
            EnableDwmTransparency();
            try
            {
                CoreWebView2Environment env = await _app.GetWebViewEnvAsync();
                await _webView.EnsureCoreWebView2Async(env);

                CoreWebView2 core = _webView.CoreWebView2;
                core.Settings.AreDefaultContextMenusEnabled = false;
                core.Settings.IsZoomControlEnabled = false;
                core.Settings.IsStatusBarEnabled = false;
                core.Settings.AreDevToolsEnabled = _app.DevToolsEnabled;

                core.SetVirtualHostNameToFolderMapping("naverweather.local", _wwwDir, CoreWebView2HostResourceAccessKind.Allow);
                core.WebMessageReceived += OnWebMessageReceived;
                core.NavigationCompleted += delegate(object s, CoreWebView2NavigationCompletedEventArgs args)
                {
                    _app.Log("weather", "nav_completed ok=" + args.IsSuccess + " status=" + args.WebErrorStatus);
                    if (args.IsSuccess && _jsReady)
                    {
                        PushStateSnapshot();
                    }
                };

                _webReady = true;
                _app.Log("weather", "webview_ready version=" + core.Environment.BrowserVersionString);
                core.Navigate("https://naverweather.local/index.html");

                FetchWeatherAsync(CreateSavedPlaceRequest(), false, true, true);
            }
            catch (Exception ex)
            {
                _app.Log("weather", "error webview_init: " + ex.ToString());
                MessageBox.Show("Weather WebView2 초기화 실패:\n" + ex.Message, "네이버 날씨", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OnWebMessageReceived(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            try
            {
                string raw = e.WebMessageAsJson;
                Dictionary<string, object> msg = _json.Deserialize<Dictionary<string, object>>(raw);
                if (msg == null || !msg.ContainsKey("type")) return;
                string type = Convert.ToString(msg["type"]);

                if (type == "ready")
                {
                    _jsReady = true;
                    _app.Log("weather", "js_ready");
                    PushStateSnapshot();
                }
                else if (type == "refresh")
                {
                    FetchWeatherAsync(CreateSavedPlaceRequest(), false, true, false);
                }
                else if (type == "autoRefresh")
                {
                    FetchWeatherAsync(CreateSavedPlaceRequest(), true, false, false);
                }
                else if (type == "searchPlaces")
                {
                    string q = msg.ContainsKey("query") ? Convert.ToString(msg["query"]).Trim() : "";
                    int reqId = 0;
                    if (msg.ContainsKey("reqId"))
                    {
                        try { reqId = Convert.ToInt32(msg["reqId"], CultureInfo.InvariantCulture); } catch { reqId = 0; }
                    }
                    _latestSearchReqId = reqId;
                    if (q.Length >= 2 && q.Length <= 60)
                    {
                        ThreadPool.QueueUserWorkItem(delegate
                        {
                            try
                            {
                                List<Dictionary<string, object>> items = SearchOpenMeteoPlaces(q, 5);
                                if (reqId == _latestSearchReqId)
                                {
                                    PostPlaceSuggestions(reqId, q, items);
                                }
                            }
                            catch (Exception ex)
                            {
                                _app.Log("weather", "warn search_places: " + ex.Message);
                            }
                        });
                    }
                    else
                    {
                        PostPlaceSuggestions(reqId, q, new List<Dictionary<string, object>>());
                    }
                }
                else if (type == "setPlace")
                {
                    string p = msg.ContainsKey("place") ? Convert.ToString(msg["place"]).Trim() : "";
                    if (p.Length > 0 && p.Length <= 60)
                    {
                        PlaceRequest req = new PlaceRequest();
                        req.Place = p;
                        req.DisplayName = msg.ContainsKey("displayName") ? Convert.ToString(msg["displayName"]).Trim() : "";
                        double reqLat = 0, reqLon = 0;
                        bool hasLat = msg.ContainsKey("lat") && TryGetDouble(msg["lat"], out reqLat);
                        bool hasLon = msg.ContainsKey("lon") && TryGetDouble(msg["lon"], out reqLon);
                        if (hasLat && hasLon && reqLat >= -90.0 && reqLat <= 90.0 && reqLon >= -180.0 && reqLon <= 180.0)
                        {
                            req.HasCoords = true;
                            req.Lat = reqLat;
                            req.Lon = reqLon;
                            if (string.IsNullOrEmpty(req.DisplayName)) req.DisplayName = p;
                        }
                        _app.Log("weather", "set_place_req " + p + (req.HasCoords ? (" coords=" + req.Lat.ToString("0.####", CultureInfo.InvariantCulture) + "," + req.Lon.ToString("0.####", CultureInfo.InvariantCulture)) : ""));
                        FetchWeatherAsync(req, false, true, false);
                    }
                }
                else if (type == "openOpenMeteo")
                {
                    try
                    {
                        ProcessStartInfo psi = new ProcessStartInfo("https://open-meteo.com/");
                        psi.UseShellExecute = true;
                        Process.Start(psi);
                    }
                    catch (Exception ex)
                    {
                        _app.Log("weather", "error open_openmeteo: " + ex.Message);
                    }
                }
                else if (type == "checkUpdate")
                {
                    CheckForUpdatesAsync(true);
                }
                else if (type == "openUpdate")
                {
                    try
                    {
                        string targetUrl = !string.IsNullOrEmpty(_availableUpdateUrl) ? _availableUpdateUrl : RELEASES_LATEST_URL;
                        ProcessStartInfo psi = new ProcessStartInfo(targetUrl);
                        psi.UseShellExecute = true;
                        Process.Start(psi);
                    }
                    catch (Exception ex)
                    {
                        _app.Log("weather", "error open_update: " + ex.Message);
                    }
                }
                else if (type == "skipUpdate")
                {
                    if (!string.IsNullOrEmpty(_availableUpdateTag))
                    {
                        _app.Config.skippedUpdateVersion = _availableUpdateTag;
                        _app.Config.promptedUpdateVersion = _availableUpdateTag;
                        _app.SaveConfig();
                        _app.Log("weather", "skip_update " + _availableUpdateTag);
                        PushStateSnapshot();
                        bool en = (_app.Config.lang == "en");
                        PostToast(en ? ("Skipped " + _availableUpdateTag) : (_availableUpdateTag + " 알림을 건너뛰었어요"), false);
                    }
                }
                else if (type == "openNaver" || type == "openWeb")
                {
                    try
                    {
                        string url;
                        if (_lastWeatherSource == "openmeteo")
                        {
                            url = "https://www.google.com/search?q=" + Uri.EscapeDataString(_app.Config.weather.place + " weather");
                        }
                        else if (_lastWeatherSource == "kma")
                        {
                            url = !string.IsNullOrEmpty(_lastKmaDongCode)
                                ? ("https://www.weather.go.kr/w/weather/forecast/short-term.do#dong/" + _lastKmaDongCode)
                                : "https://www.weather.go.kr/w/index.do";
                        }
                        else
                        {
                            url = "https://search.naver.com/search.naver?where=nexearch&query=" + Uri.EscapeDataString(MapKmaQuery(_app.Config.weather.place) + " 날씨");
                        }
                        ProcessStartInfo psi = new ProcessStartInfo(url);
                        psi.UseShellExecute = true;
                        Process.Start(psi);
                    }
                    catch (Exception ex)
                    {
                        _app.Log("weather", "error open_web: " + ex.Message);
                    }
                }
                else if (type == "drag")
                {
                    BeginNativeDrag();
                }
                else if (type == "resize")
                {
                    string edge = msg.ContainsKey("edge") ? Convert.ToString(msg["edge"]) : "bottom";
                    BeginNativeResize(edge);
                }
                else if (type == "toggleTopMost")
                {
                    bool tm = !_app.Config.weather.topMost;
                    SetTopMost(tm);
                    _app.SaveConfig();
                    _app.SyncTrayChecks();
                    _app.Log("weather", "toggle_topmost " + tm);
                }
                else if (type == "snapBottomRight")
                {
                    _app.ApplyPresetBounds("bottomRight");
                }
                else if (type == "resetPos")
                {
                    _app.ApplyPresetBounds("center");
                }
                else if (type == "setLang")
                {
                    string l = msg.ContainsKey("lang") ? Convert.ToString(msg["lang"]) : "ko";
                    _app.SetLanguage(l);
                }
                else if (type == "setProvider")
                {
                    string p = msg.ContainsKey("provider") ? Convert.ToString(msg["provider"]) : "auto";
                    _app.SetProvider(p);
                }
                else if (type == "setUnit")
                {
                    string u = msg.ContainsKey("unit") ? Convert.ToString(msg["unit"]) : "c";
                    _app.SetUnit(u);
                }
                else if (type == "exit")
                {
                    _app.SetWidgetVisible(false);
                }
                else if (type == "log")
                {
                    string text = msg.ContainsKey("text") ? Convert.ToString(msg["text"]) : "";
                    _app.Log("weather", "js: " + text);
                }
            }
            catch (Exception ex)
            {
                _app.Log("weather", "error web_msg: " + ex.Message);
            }
        }

        private void PushStateSnapshot()
        {
            if (!_webReady || _webView == null || _webView.CoreWebView2 == null) return;
            try
            {
                object weatherObj = null;
                if (!string.IsNullOrEmpty(_lastWeatherJson))
                {
                    try { weatherObj = _json.DeserializeObject(_lastWeatherJson); } catch { }
                }

                Dictionary<string, object> cfg = new Dictionary<string, object>();
                cfg["topMost"] = _app.Config.weather.topMost;
                cfg["place"] = _app.Config.weather.place;
                cfg["lang"] = _app.Config.lang;
                cfg["provider"] = _app.Config.provider;
                cfg["unit"] = _app.Config.unit;

                string curVer = _app.GetCurrentVersionString();
                bool hasUpd = !string.IsNullOrEmpty(_availableUpdateTag);
                bool skippedUpd = hasUpd && string.Equals(_app.Config.skippedUpdateVersion, _availableUpdateTag, StringComparison.OrdinalIgnoreCase);
                Dictionary<string, object> upd = new Dictionary<string, object>();
                upd["current"] = curVer;
                upd["latest"] = _availableUpdateTag;
                upd["url"] = _availableUpdateUrl;
                upd["hasUpdate"] = hasUpd;
                upd["skipped"] = skippedUpd;

                Dictionary<string, object> payload = new Dictionary<string, object>();
                payload["type"] = "state";
                payload["weather"] = weatherObj;
                payload["config"] = cfg;
                payload["update"] = upd;

                _webView.CoreWebView2.PostWebMessageAsJson(_json.Serialize(payload));
            }
            catch (Exception ex)
            {
                _app.Log("weather", "error push_state: " + ex.Message);
            }
        }

        private void PostPlaceSuggestions(int reqId, string query, List<Dictionary<string, object>> items)
        {
            if (this.IsDisposed || !this.IsHandleCreated) return;
            try
            {
                this.BeginInvoke((MethodInvoker)delegate
                {
                    if (!_webReady || _webView == null || _webView.CoreWebView2 == null) return;
                    Dictionary<string, object> msg = new Dictionary<string, object>();
                    msg["type"] = "placeSuggestions";
                    msg["reqId"] = reqId;
                    msg["query"] = query;
                    msg["items"] = items ?? new List<Dictionary<string, object>>();
                    _webView.CoreWebView2.PostWebMessageAsJson(_json.Serialize(msg));
                });
            }
            catch { }
        }

        private void PostToast(string text, bool isError)
        {
            if (this.IsDisposed || !this.IsHandleCreated) return;
            try
            {
                this.BeginInvoke((MethodInvoker)delegate
                {
                    if (!_webReady || _webView == null || _webView.CoreWebView2 == null) return;
                    Dictionary<string, object> msg = new Dictionary<string, object>();
                    msg["type"] = "toast";
                    msg["text"] = text;
                    msg["isError"] = isError;
                    _webView.CoreWebView2.PostWebMessageAsJson(_json.Serialize(msg));
                });
            }
            catch { }
        }

        private static string MatchGroup(string text, string pattern, int groupIndex)
        {
            Match m = Regex.Match(text, pattern);
            if (!m.Success || groupIndex >= m.Groups.Count) return "";
            return WebUtility.HtmlDecode(m.Groups[groupIndex].Value).Trim();
        }

        private static bool ContainsHangul(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            for (int i = 0; i < s.Length; i++)
            {
                char ch = s[i];
                if (ch >= '\uAC00' && ch <= '\uD7A3') return true;
            }
            return false;
        }

        private static Dictionary<string, object> TryGetDict(object obj)
        {
            return obj as Dictionary<string, object>;
        }

        private static object[] TryGetArray(Dictionary<string, object> dict, string key)
        {
            if (dict == null || !dict.ContainsKey(key) || dict[key] == null) return null;
            object raw = dict[key];
            object[] arr = raw as object[];
            if (arr != null) return arr;
            ArrayList list = raw as ArrayList;
            if (list != null) return list.ToArray();
            return null;
        }

        private static string TryGetString(Dictionary<string, object> dict, string key)
        {
            if (dict == null || !dict.ContainsKey(key) || dict[key] == null) return "";
            return Convert.ToString(dict[key], CultureInfo.InvariantCulture);
        }

        private static bool TryGetDouble(object val, out double result)
        {
            result = 0;
            if (val == null) return false;
            try
            {
                if (val is double) { result = (double)val; return !double.IsNaN(result) && !double.IsInfinity(result); }
                if (val is float) { result = (float)val; return !double.IsNaN(result) && !double.IsInfinity(result); }
                if (val is decimal) { result = (double)(decimal)val; return true; }
                if (val is int) { result = (int)val; return true; }
                if (val is long) { result = (long)val; return true; }
                return double.TryParse(Convert.ToString(val, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out result);
            }
            catch
            {
                return false;
            }
        }

        private static bool TryGetDoubleKey(Dictionary<string, object> dict, string key, out double result)
        {
            result = 0;
            if (dict == null || !dict.ContainsKey(key)) return false;
            return TryGetDouble(dict[key], out result);
        }

        private static bool TryGetIntAt(object[] arr, int index, out int result)
        {
            result = 0;
            if (arr == null || index < 0 || index >= arr.Length) return false;
            double d;
            if (!TryGetDouble(arr[index], out d)) return false;
            result = (int)Math.Round(d, MidpointRounding.AwayFromZero);
            return true;
        }

        private static bool TryGetDoubleAt(object[] arr, int index, out double result)
        {
            result = 0;
            if (arr == null || index < 0 || index >= arr.Length) return false;
            return TryGetDouble(arr[index], out result);
        }

        private static string TryGetStringAt(object[] arr, int index)
        {
            if (arr == null || index < 0 || index >= arr.Length || arr[index] == null) return "";
            return Convert.ToString(arr[index], CultureInfo.InvariantCulture);
        }

        private static string DegreesToWindDirKo(double deg)
        {
            string[] dirs = new string[] {
                "북풍", "북북동풍", "북동풍", "동북동풍",
                "동풍", "동남동풍", "남동풍", "남남동풍",
                "남풍", "남남서풍", "남서풍", "서남서풍",
                "서풍", "서북서풍", "북서풍", "북북서풍"
            };
            double norm = deg % 360.0;
            if (norm < 0) norm += 360.0;
            int idx = (int)Math.Round(norm / 22.5, MidpointRounding.AwayFromZero) % 16;
            return dirs[idx];
        }

        private static string WmoToCondKo(int code)
        {
            switch (code)
            {
                case 0: return "맑음";
                case 1: return "구름조금";
                case 2: return "구름많음";
                case 3: return "흐림";
                case 45:
                case 48: return "안개";
                case 51:
                case 53:
                case 55:
                case 56:
                case 57: return "약한 비";
                case 61:
                case 63:
                case 65: return "비";
                case 66:
                case 67: return "비/눈";
                case 71: return "약한 눈";
                case 73:
                case 75:
                case 77: return "눈";
                case 80:
                case 81:
                case 82: return "소나기";
                case 85:
                case 86: return "소낙눈";
                case 95:
                case 96:
                case 99: return "천둥번개";
                default: return "흐림";
            }
        }

        private static string WmoToIcon(int code, bool isDay)
        {
            switch (code)
            {
                case 0: return isDay ? "clear-day" : "clear-night";
                case 1: return isDay ? "partly-cloudy-day" : "partly-cloudy-night";
                case 2: return isDay ? "mostly-cloudy-day" : "mostly-cloudy-night";
                case 3: return "overcast";
                case 45:
                case 48: return isDay ? "fog-day" : "fog-night";
                case 51:
                case 53:
                case 55:
                case 56:
                case 57: return "drizzle";
                case 61:
                case 63: return "rain";
                case 65: return "heavy-rain";
                case 66:
                case 67: return "sleet";
                case 71: return "light-snow";
                case 73:
                case 75:
                case 77: return "snow";
                case 80:
                case 81:
                case 82: return isDay ? "rain-day" : "rain-night";
                case 85:
                case 86: return isDay ? "snow-day" : "snow-night";
                case 95:
                case 96:
                case 99: return "thunderstorm";
                default: return "overcast";
            }
        }

        private static string DayOfWeekKo(DayOfWeek dow)
        {
            switch (dow)
            {
                case DayOfWeek.Sunday: return "일";
                case DayOfWeek.Monday: return "월";
                case DayOfWeek.Tuesday: return "화";
                case DayOfWeek.Wednesday: return "수";
                case DayOfWeek.Thursday: return "목";
                case DayOfWeek.Friday: return "금";
                case DayOfWeek.Saturday: return "토";
                default: return "";
            }
        }

        private static string ExtractTimeHHmm(string iso)
        {
            if (string.IsNullOrEmpty(iso)) return "";
            int tIdx = iso.IndexOf('T');
            if (tIdx >= 0 && iso.Length >= tIdx + 6)
            {
                return iso.Substring(tIdx + 1, 5);
            }
            return iso;
        }

        private string HttpGetText(string url, string accept)
        {
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/141.0.0.0 Safari/537.36";
            req.Accept = string.IsNullOrEmpty(accept) ? "*/*" : accept;
            req.AutomaticDecompression = DecompressionMethods.GZip;
            req.Timeout = 12000;
            req.ReadWriteTimeout = 12000;
            req.KeepAlive = false;

            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (Stream stream = resp.GetResponseStream())
            {
                if (stream == null) return "";
                using (StreamReader sr = new StreamReader(stream, Encoding.UTF8))
                {
                    return sr.ReadToEnd();
                }
            }
        }

        private Dictionary<string, object> HttpGetJson(string url)
        {
            string body = HttpGetText(url, "application/json");
            if (string.IsNullOrEmpty(body)) return null;
            return TryGetDict(_json.DeserializeObject(body));
        }

        private static string KmaSkyPtyToIcon(int sky, int pty, bool isDay)
        {
            if (pty == 1 || pty == 5) return isDay ? "rain" : "rain-night";
            if (pty == 2 || pty == 6) return isDay ? "sleet" : "sleet-night";
            if (pty == 3 || pty == 7) return isDay ? "snow" : "snow-night";
            if (pty == 4) return isDay ? "rain-day" : "rain-night";
            if (sky == 1) return isDay ? "clear-day" : "clear-night";
            if (sky == 2) return isDay ? "partly-cloudy-day" : "partly-cloudy-night";
            if (sky == 3) return isDay ? "mostly-cloudy-day" : "mostly-cloudy-night";
            return "overcast";
        }

        private static string KmaTextToIcon(string txt)
        {
            string s = (txt ?? "").Trim();
            if (s.Contains("천둥") || s.Contains("번개")) return "thunderstorm";
            if (s.Contains("비/눈") || s.Contains("눈/비") || s.Contains("진눈깨비")) return "sleet";
            if (s.Contains("소나기")) return "rain-day";
            if (s.Contains("눈") && s.Contains("비")) return "sleet";
            if (s.Contains("눈")) return s.Contains("한때") || s.Contains("날림") ? "light-snow" : "snow";
            if (s.Contains("비")) return s.Contains("약한") || s.Contains("한때") || s.Contains("빗방울") ? "drizzle" : "rain";
            if (s.Contains("안개")) return "fog-day";
            if (s.Contains("황사")) return "dust-day";
            if (s.Contains("흐림") || s.Contains("흐리")) return "overcast";
            if (s.Contains("구름많")) return "mostly-cloudy-day";
            if (s.Contains("구름조금")) return "partly-cloudy-day";
            return "clear-day";
        }

        private static bool TryMapKoreanCityEn(string place, out string koQuery)
        {
            koQuery = "";
            string q = (place ?? "").Trim();
            if (string.IsNullOrEmpty(q)) return false;
            int commaIdx = q.IndexOf(',');
            string head = q;
            if (commaIdx > 0)
            {
                head = q.Substring(0, commaIdx).Trim();
                string tail = q.Substring(commaIdx + 1).Trim();
                if (!string.IsNullOrEmpty(tail)
                    && !string.Equals(tail, "KR", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(tail, "Korea", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(tail, "South Korea", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(tail, "Republic of Korea", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }
            string mapped;
            if (KMA_EN_CITY_MAP.TryGetValue(head, out mapped))
            {
                koQuery = mapped;
                return true;
            }
            return false;
        }

        private static string MapKmaQuery(string place)
        {
            string q = (place ?? "").Trim();
            if (string.IsNullOrEmpty(q)) return "서울";
            string mapped;
            if (TryMapKoreanCityEn(q, out mapped)) return mapped;
            return q;
        }

        private static string NormalizeKmaAddrToken(string tok)
        {
            string t = (tok ?? "").Trim();
            if (t == "서울특별시" || t == "서울시") return "서울";
            if (t == "부산광역시" || t == "부산시") return "부산";
            if (t == "인천광역시" || t == "인천시") return "인천";
            if (t == "대구광역시" || t == "대구시") return "대구";
            if (t == "대전광역시" || t == "대전시") return "대전";
            if (t == "광주광역시" || t == "광주시") return "광주";
            if (t == "울산광역시" || t == "울산시") return "울산";
            if (t == "세종특별자치시" || t == "세종시") return "세종";
            if (t == "제주특별자치도" || t == "제주도") return "제주";
            if (t == "경기도") return "경기";
            if (t == "강원특별자치도" || t == "강원도") return "강원";
            if (t == "충청북도") return "충북";
            if (t == "충청남도") return "충남";
            if (t == "전북특별자치도" || t == "전라북도") return "전북";
            if (t == "전라남도") return "전남";
            if (t == "경상북도") return "경북";
            if (t == "경상남도") return "경남";
            return t;
        }

        private static bool KmaAddressMatchesQuery(string address, string query)
        {
            if (string.IsNullOrEmpty(address) || string.IsNullOrEmpty(query)) return false;
            string[] tokens = query.Split(new char[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length == 0) return false;
            for (int i = 0; i < tokens.Length; i++)
            {
                string norm = NormalizeKmaAddrToken(tokens[i]);
                if (norm.Length == 0) continue;
                if (address.IndexOf(norm, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    return false;
                }
            }
            return true;
        }

        private Dictionary<string, object> FetchKmaWeather(string place, out bool koreaOnly, out bool notFound)
        {
            koreaOnly = false;
            notFound = false;
            string query = MapKmaQuery(place);
            if (!ContainsHangul(query))
            {
                _app.Log("weather", "error kma_korea_only place=" + place);
                koreaOnly = true;
                notFound = true;
                return null;
            }
            string searchUrl = "https://www.weather.go.kr/w/renew2021/rest/main/place-search.do?query=" + Uri.EscapeDataString(query) + "&start=1&src=A2";
            string searchBody = HttpGetText(searchUrl, "application/json");
            if (string.IsNullOrEmpty(searchBody))
            {
                _app.Log("weather", "error kma_search_empty place=" + place);
                return null;
            }

            object parsedSearch = _json.DeserializeObject(searchBody);
            object[] arr = parsedSearch as object[];
            if (arr == null && parsedSearch is ArrayList) arr = ((ArrayList)parsedSearch).ToArray();
            if (arr == null || arr.Length == 0)
            {
                _app.Log("weather", "error kma_no_place place=" + place);
                notFound = true;
                return null;
            }

            string dongCode = "";
            string fallbackAddr = "";
            for (int i = 0; i < arr.Length; i++)
            {
                Dictionary<string, object> it = arr[i] as Dictionary<string, object>;
                if (it == null) continue;
                string dc = TryGetString(it, "dongCode").Trim();
                if (dc.Length != 10) continue;
                string addr = TryGetString(it, "address").Trim();
                if (KmaAddressMatchesQuery(addr, query))
                {
                    dongCode = dc;
                    fallbackAddr = addr;
                    break;
                }
            }
            if (dongCode.Length != 10)
            {
                _app.Log("weather", "error kma_addr_mismatch place=" + place);
                notFound = true;
                return null;
            }

            // 1. Current weather + AQ + sunrise/sunset
            string curUrl = "https://www.weather.go.kr/w/wnuri-fct2021/main/current-weather.do?code=" + dongCode + "&unit=m%2Fs&aws=N";
            string curHtml = HttpGetText(curUrl, "text/html");

            string temp = MatchGroup(curHtml, @"<span class=""tmp"">(-?\d+(?:\.\d+)?)", 1);
            if (string.IsNullOrEmpty(temp))
            {
                _app.Log("weather", "error kma_empty_temp code=" + dongCode);
                return null;
            }

            string feelNum = MatchGroup(curHtml, @"체감\((-?\d+(?:\.\d+)?)", 1);
            string feel = string.IsNullOrEmpty(feelNum) ? "-" : (feelNum + "°");

            string cmpVal = "-";
            string cmpDiff = "";
            string cmpDir = "";
            Match cm = Regex.Match(curHtml, @"어제보다\s*<strong>([\d.]+)℃</strong>\s*(높|낮|같)");
            if (cm.Success)
            {
                cmpDiff = cm.Groups[1].Value + "°";
                string dw = cm.Groups[2].Value;
                if (dw == "높") { cmpDir = "up"; cmpVal = cmpDiff + " ↑"; }
                else if (dw == "낮") { cmpDir = "down"; cmpVal = cmpDiff + " ↓"; }
                else { cmpVal = "0°"; cmpDiff = "0°"; }
            }
            else if (curHtml.IndexOf("어제와 같", StringComparison.Ordinal) >= 0)
            {
                cmpDiff = "0°";
                cmpVal = "0°";
            }

            string humNum = MatchGroup(curHtml, @"(?s)습도.{0,90}?class=""val"">(\d+)", 1);
            string hum = string.IsNullOrEmpty(humNum) ? "-" : (humNum + "%");

            string windDir = "";
            string windSpd = "";
            Match wm = Regex.Match(curHtml, @"(?s)바람.{0,90}?class=""val"">([가-힣]+)\s*([\d.]+)");
            if (wm.Success)
            {
                windDir = wm.Groups[1].Value.Trim();
                if (!windDir.EndsWith("풍", StringComparison.Ordinal)) windDir = windDir + "풍";
                windSpd = wm.Groups[2].Value.Trim() + " m/s";
            }

            string srTime = MatchGroup(curHtml, @"일출</span>\s*<span>(\d{2}:\d{2})</span>", 1);
            string ssTime = MatchGroup(curHtml, @"일몰</span>\s*<span>(\d{2}:\d{2})</span>", 1);
            string sunTitle = "일출";
            string sunVal = "-";
            string nowHHmm = DateTime.Now.ToString("HH:mm", CultureInfo.InvariantCulture);
            int srHour = 6, ssHour = 18;
            if (!string.IsNullOrEmpty(srTime)) int.TryParse(srTime.Substring(0, 2), NumberStyles.Integer, CultureInfo.InvariantCulture, out srHour);
            if (!string.IsNullOrEmpty(ssTime)) int.TryParse(ssTime.Substring(0, 2), NumberStyles.Integer, CultureInfo.InvariantCulture, out ssHour);
            if (!string.IsNullOrEmpty(srTime) && string.Compare(nowHHmm, srTime, StringComparison.Ordinal) < 0)
            {
                sunTitle = "일출";
                sunVal = srTime;
            }
            else if (!string.IsNullOrEmpty(ssTime) && string.Compare(nowHHmm, ssTime, StringComparison.Ordinal) < 0)
            {
                sunTitle = "일몰";
                sunVal = ssTime;
            }
            else if (!string.IsNullOrEmpty(srTime))
            {
                sunTitle = "일출";
                sunVal = srTime;
            }

            string pm25 = "-", pm25Level = "";
            Match p25m = Regex.Match(curHtml, @"(?s)초미세먼지.{0,280}?air-lvv-([1-4]).{0,160}?class=""air-lvt""[^>]*>([^<]+)");
            if (p25m.Success)
            {
                pm25Level = "level" + p25m.Groups[1].Value;
                pm25 = WebUtility.HtmlDecode(p25m.Groups[2].Value).Trim();
            }

            string pm10 = "-", pm10Level = "";
            Match p10m = Regex.Match(curHtml, @"(?s)(?<!초)미세먼지.{0,280}?air-lvv-([1-4]).{0,160}?class=""air-lvt""[^>]*>([^<]+)");
            if (p10m.Success)
            {
                pm10Level = "level" + p10m.Groups[1].Value;
                pm10 = WebUtility.HtmlDecode(p10m.Groups[2].Value).Trim();
            }

            // 2. Official 1-hour XML forecast RSS
            string rssUrl = "https://www.weather.go.kr/w/rss/dfs/hr1-forecast.do?zone=" + dongCode;
            string rssXml = HttpGetText(rssUrl, "application/xml,text/xml,*/*");

            string displayPlace = MatchGroup(rssXml, @"<category>([^<]+)</category>", 1);
            if (string.IsNullOrEmpty(displayPlace)) displayPlace = !string.IsNullOrEmpty(fallbackAddr) ? fallbackAddr : place;
            string[] addrToks = displayPlace.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (addrToks.Length >= 3)
            {
                displayPlace = addrToks[addrToks.Length - 2] + " " + addrToks[addrToks.Length - 1];
            }

            List<Dictionary<string, object>> hourly = new List<Dictionary<string, object>>();
            string cond = "맑음";
            int nowHour = DateTime.Now.Hour;
            bool isDayNow = (nowHour >= srHour && nowHour < ssHour);
            string curIcon = isDayNow ? "clear-day" : "clear-night";

            MatchCollection dMatches = Regex.Matches(rssXml, @"(?s)<data seq=""\d+"">(.*?)</data>");
            for (int i = 0; i < dMatches.Count && hourly.Count < 64; i++)
            {
                string blk = dMatches[i].Groups[1].Value;
                int hRaw = 0, dRaw = 0, sky = 1, pty = 0;
                double tVal = 0;
                if (!int.TryParse(MatchGroup(blk, @"<hour>(\d+)</hour>", 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out hRaw)) continue;
                int.TryParse(MatchGroup(blk, @"<day>(\d+)</day>", 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out dRaw);
                if (!double.TryParse(MatchGroup(blk, @"<temp>(-?\d+(?:\.\d+)?)</temp>", 1), NumberStyles.Float, CultureInfo.InvariantCulture, out tVal)) continue;
                int.TryParse(MatchGroup(blk, @"<sky>(\d+)</sky>", 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out sky);
                int.TryParse(MatchGroup(blk, @"<pty>(\d+)</pty>", 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out pty);
                string wfKor = MatchGroup(blk, @"<wfKor>([^<]+)</wfKor>", 1);

                int effHour = hRaw;
                int effDay = dRaw;
                if (effHour >= 24) { effHour = 0; effDay = effDay + 1; }

                bool hIsDay = (effHour >= srHour && effHour < ssHour);
                string hIcon = KmaSkyPtyToIcon(sky, pty, hIsDay);

                if (i == 0)
                {
                    if (!string.IsNullOrEmpty(wfKor)) cond = wfKor;
                    curIcon = KmaSkyPtyToIcon(sky, pty, isDayNow);
                }

                string lbl;
                if (effHour == 0 && i > 0)
                {
                    if (effDay == 1) lbl = "내일";
                    else if (effDay == 2) lbl = "모레";
                    else lbl = DateTime.Today.AddDays(effDay).Day.ToString(CultureInfo.InvariantCulture) + "일";
                }
                else
                {
                    lbl = effHour.ToString(CultureInfo.InvariantCulture) + "시";
                }

                Dictionary<string, object> hi = new Dictionary<string, object>();
                hi["label"] = lbl;
                hi["icon"] = hIcon;
                hi["temp"] = (int)Math.Round(tVal, MidpointRounding.AwayFromZero);
                hourly.Add(hi);
            }

            // 3. Official 10-day weekly forecast HTML
            List<Dictionary<string, object>> weekly = new List<Dictionary<string, object>>();
            try
            {
                string dfUrl = "https://www.weather.go.kr/w/wnuri-fct2021/main/digital-forecast.do?code=" + dongCode + "&unit=m%2Fs&hr1=Y";
                string dfHtml = HttpGetText(dfUrl, "text/html");
                string[] slides = Regex.Split(dfHtml, @"<div class=""dfs-daily-slide""");
                for (int i = 1; i < slides.Length && weekly.Count < 10; i++)
                {
                    string sl = slides[i];
                    string ds = MatchGroup(sl, @"data-date=""(\d{4}-\d{2}-\d{2})""", 1);
                    DateTime dtObj;
                    if (!DateTime.TryParseExact(ds, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out dtObj)) continue;

                    int offset = weekly.Count;
                    string dayLbl = (offset == 0) ? "오늘" : ((offset == 1) ? "내일" : DayOfWeekKo(dtObj.DayOfWeek));
                    string dateStr = dtObj.Month.ToString(CultureInfo.InvariantCulture) + "." + dtObj.Day.ToString("00", CultureInfo.InvariantCulture) + ".";

                    string lo = MatchGroup(sl, @"최저\s*:\s*</strong>\s*<span>(-?\d+)", 1);
                    string hi = MatchGroup(sl, @"최고\s*:\s*</strong>\s*<span>(-?\d+)", 1);

                    string popAll = MatchGroup(sl, @"(?s)daily-pop-allday.{0,120}?<span>(\d+)%", 1);
                    string pa = MatchGroup(sl, @"(?s)daily-pop-am.{0,120}?<span>(\d+)%", 1);
                    string pb = MatchGroup(sl, @"(?s)daily-pop-pm.{0,120}?<span>(\d+)%", 1);
                    if (string.IsNullOrEmpty(pa)) pa = string.IsNullOrEmpty(popAll) ? "0" : popAll;
                    if (string.IsNullOrEmpty(pb)) pb = string.IsNullOrEmpty(popAll) ? pa : popAll;

                    string txtAll = MatchGroup(sl, @"(?s)daily-weather-allday.{0,220}?<span class=""wic[^""]*"">([^<]+)</span>", 1);
                    string txtAm = MatchGroup(sl, @"(?s)daily-weather-am.{0,220}?<span class=""wic[^""]*"">([^<]+)</span>", 1);
                    string txtPm = MatchGroup(sl, @"(?s)daily-weather-pm.{0,220}?<span class=""wic[^""]*"">([^<]+)</span>", 1);
                    if (string.IsNullOrEmpty(txtAm)) txtAm = txtAll;
                    if (string.IsNullOrEmpty(txtPm)) txtPm = string.IsNullOrEmpty(txtAll) ? txtAm : txtAll;

                    Dictionary<string, object> wd = new Dictionary<string, object>();
                    wd["day"] = dayLbl;
                    wd["date"] = dateStr;
                    wd["amPop"] = pa;
                    wd["pmPop"] = pb;
                    wd["amIcon"] = KmaTextToIcon(txtAm);
                    wd["pmIcon"] = KmaTextToIcon(txtPm);
                    wd["low"] = lo;
                    wd["high"] = hi;
                    wd["isToday"] = (offset == 0);
                    wd["isHoliday"] = (dtObj.DayOfWeek == DayOfWeek.Sunday);
                    weekly.Add(wd);
                }
            }
            catch (Exception ex)
            {
                _app.Log("weather", "warn kma_weekly: " + ex.Message);
            }

            Dictionary<string, object> wObj = new Dictionary<string, object>();
            wObj["source"] = "kma";
            wObj["dongCode"] = dongCode;
            wObj["place"] = place;
            wObj["displayPlace"] = displayPlace;
            wObj["upd"] = DateTime.Now.ToString("HH:mm");
            wObj["cond"] = cond;
            wObj["temp"] = temp;
            wObj["cmpVal"] = cmpVal;
            wObj["cmpDiff"] = cmpDiff;
            wObj["cmpDir"] = cmpDir;
            wObj["feel"] = feel;
            wObj["hum"] = hum;
            wObj["windDir"] = windDir;
            wObj["windSpd"] = windSpd;
            wObj["icon"] = curIcon;
            wObj["sunTitle"] = sunTitle;
            wObj["sunVal"] = sunVal;
            wObj["pm10"] = string.IsNullOrEmpty(pm10) ? "-" : pm10;
            wObj["pm25"] = string.IsNullOrEmpty(pm25) ? "-" : pm25;
            wObj["uv"] = "-";
            wObj["pm10Level"] = pm10Level;
            wObj["pm25Level"] = pm25Level;
            wObj["uvLevel"] = "";
            wObj["hourly"] = hourly;
            wObj["weekly"] = weekly;
            return wObj;
        }

        private object[] GeocodeOpenMeteoList(string query, string lang, int count)
        {
            string url = "https://geocoding-api.open-meteo.com/v1/search?name=" + Uri.EscapeDataString(query) + "&count=" + count.ToString(CultureInfo.InvariantCulture) + "&language=" + Uri.EscapeDataString(lang) + "&format=json";
            Dictionary<string, object> geo = HttpGetJson(url);
            return TryGetArray(geo, "results");
        }

        private static string GetUsStateAbbr(string admin1)
        {
            if (string.IsNullOrEmpty(admin1)) return "";
            string abbr;
            if (US_STATE_ABBR.TryGetValue(admin1.Trim(), out abbr)) return abbr;
            return "";
        }

        private static int ScoreGeoCandidate(Dictionary<string, object> loc, string filterRaw, string filterExpanded)
        {
            if (string.IsNullOrEmpty(filterRaw)) return 1;
            string cc = TryGetString(loc, "country_code");
            string country = TryGetString(loc, "country");
            string admin1 = TryGetString(loc, "admin1");

            if (string.Equals(cc, filterRaw, StringComparison.OrdinalIgnoreCase)) return 100;
            if (!string.IsNullOrEmpty(filterExpanded) && string.Equals(cc, filterExpanded, StringComparison.OrdinalIgnoreCase)) return 100;
            if (string.Equals(admin1, filterRaw, StringComparison.OrdinalIgnoreCase)) return 95;
            if (!string.IsNullOrEmpty(filterExpanded) && string.Equals(admin1, filterExpanded, StringComparison.OrdinalIgnoreCase)) return 95;
            if (string.Equals(country, filterRaw, StringComparison.OrdinalIgnoreCase)) return 90;
            if (!string.IsNullOrEmpty(filterExpanded) && string.Equals(country, filterExpanded, StringComparison.OrdinalIgnoreCase)) return 90;

            if (!string.IsNullOrEmpty(admin1) && admin1.IndexOf(filterRaw, StringComparison.OrdinalIgnoreCase) >= 0) return 60;
            if (!string.IsNullOrEmpty(country) && country.IndexOf(filterRaw, StringComparison.OrdinalIgnoreCase) >= 0) return 55;
            if (!string.IsNullOrEmpty(filterExpanded))
            {
                if (!string.IsNullOrEmpty(admin1) && admin1.IndexOf(filterExpanded, StringComparison.OrdinalIgnoreCase) >= 0) return 50;
                if (!string.IsNullOrEmpty(country) && country.IndexOf(filterExpanded, StringComparison.OrdinalIgnoreCase) >= 0) return 45;
            }
            return 0;
        }

        private List<Dictionary<string, object>> SearchOpenMeteoPlaces(string query, int maxCount)
        {
            List<Dictionary<string, object>> output = new List<Dictionary<string, object>>();
            if (string.IsNullOrEmpty(query)) return output;

            string cityPart = query.Trim();
            string filterPart = "";
            int commaIdx = cityPart.IndexOf(',');
            if (commaIdx > 0)
            {
                filterPart = cityPart.Substring(commaIdx + 1).Trim();
                cityPart = cityPart.Substring(0, commaIdx).Trim();
            }
            if (string.IsNullOrEmpty(cityPart)) return output;

            string filterExpanded = "";
            if (!string.IsNullOrEmpty(filterPart))
            {
                string stateFull;
                if (US_STATE_MAP.TryGetValue(filterPart, out stateFull))
                {
                    filterExpanded = stateFull;
                }
                else if (string.Equals(filterPart, "UK", StringComparison.OrdinalIgnoreCase))
                {
                    filterExpanded = "GB";
                }
            }

            string primaryLang = (_app.Config.lang == "ko") ? "ko" : "en";
            string altLang = (primaryLang == "ko") ? "en" : "ko";

            object[] results = GeocodeOpenMeteoList(cityPart, primaryLang, 10);
            if (results == null || results.Length == 0)
            {
                results = GeocodeOpenMeteoList(cityPart, altLang, 10);
            }
            if (results == null || results.Length == 0) return output;

            List<Dictionary<string, object>> ranked = new List<Dictionary<string, object>>();
            List<int> scores = new List<int>();
            bool hasFilterMatch = false;

            for (int i = 0; i < results.Length; i++)
            {
                Dictionary<string, object> loc = results[i] as Dictionary<string, object>;
                if (loc == null) continue;
                int sc = ScoreGeoCandidate(loc, filterPart, filterExpanded);
                if (!string.IsNullOrEmpty(filterPart) && sc > 0) hasFilterMatch = true;
                ranked.Add(loc);
                scores.Add(sc);
            }

            // Sort indices stably by score descending when filterPart is specified
            List<int> order = new List<int>();
            for (int i = 0; i < ranked.Count; i++)
            {
                if (!string.IsNullOrEmpty(filterPart) && hasFilterMatch && scores[i] <= 0) continue;
                order.Add(i);
            }
            order.Sort(delegate(int a, int b)
            {
                int cmp = scores[b].CompareTo(scores[a]);
                if (cmp != 0) return cmp;
                return a.CompareTo(b);
            });

            // Count duplicate names to decide whether admin1 should be included in ko display
            Dictionary<string, int> nameCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < order.Count; i++)
            {
                string nm = TryGetString(ranked[order[i]], "name");
                if (!nameCounts.ContainsKey(nm)) nameCounts[nm] = 0;
                nameCounts[nm] = nameCounts[nm] + 1;
            }

            for (int i = 0; i < order.Count && output.Count < maxCount; i++)
            {
                Dictionary<string, object> loc = ranked[order[i]];
                double lat, lon;
                if (!TryGetDoubleKey(loc, "latitude", out lat) || !TryGetDoubleKey(loc, "longitude", out lon)) continue;

                string name = TryGetString(loc, "name");
                string admin1 = TryGetString(loc, "admin1");
                string country = TryGetString(loc, "country");
                string countryCode = TryGetString(loc, "country_code");

                string sub = "";
                if (!string.IsNullOrEmpty(admin1) && !string.Equals(admin1, name, StringComparison.OrdinalIgnoreCase))
                {
                    sub = admin1;
                }
                if (!string.IsNullOrEmpty(country) && !string.Equals(country, name, StringComparison.OrdinalIgnoreCase) && !string.Equals(country, admin1, StringComparison.OrdinalIgnoreCase))
                {
                    sub = string.IsNullOrEmpty(sub) ? country : (sub + ", " + country);
                }

                string display = name;
                if (_app.Config.lang == "ko")
                {
                    bool dup = nameCounts.ContainsKey(name) && nameCounts[name] > 1;
                    if (dup && !string.IsNullOrEmpty(admin1) && !string.Equals(admin1, name, StringComparison.OrdinalIgnoreCase))
                    {
                        display = name + ", " + admin1;
                    }
                    else if (!string.IsNullOrEmpty(country) && !string.Equals(country, name, StringComparison.OrdinalIgnoreCase))
                    {
                        display = name + ", " + country;
                    }
                }
                else
                {
                    if (string.Equals(countryCode, "US", StringComparison.OrdinalIgnoreCase))
                    {
                        string abbr = GetUsStateAbbr(admin1);
                        if (!string.IsNullOrEmpty(abbr)) display = name + ", " + abbr;
                        else display = name + ", US";
                    }
                    else if (!string.IsNullOrEmpty(countryCode))
                    {
                        display = name + ", " + countryCode;
                    }
                }

                Dictionary<string, object> item = new Dictionary<string, object>();
                item["name"] = name;
                item["admin1"] = admin1;
                item["country"] = country;
                item["countryCode"] = countryCode;
                item["sub"] = sub;
                item["display"] = display;
                item["lat"] = lat;
                item["lon"] = lon;
                output.Add(item);
            }
            return output;
        }

        private Dictionary<string, object> FetchOpenMeteoWeather(string place, bool useCoords, double explicitLat, double explicitLon, string explicitDisplay)
        {
            double lat, lon;
            string displayPlace;

            if (useCoords)
            {
                lat = explicitLat;
                lon = explicitLon;
                displayPlace = !string.IsNullOrEmpty(explicitDisplay) ? explicitDisplay : place;
            }
            else
            {
                List<Dictionary<string, object>> matches = SearchOpenMeteoPlaces(place, 1);
                if (matches.Count == 0)
                {
                    _app.Log("weather", "error openmeteo_geocode_empty place=" + place);
                    return null;
                }
                Dictionary<string, object> best = matches[0];
                if (!TryGetDoubleKey(best, "lat", out lat) || !TryGetDoubleKey(best, "lon", out lon))
                {
                    _app.Log("weather", "error openmeteo_geocode_coords place=" + place);
                    return null;
                }
                displayPlace = TryGetString(best, "display");
                if (string.IsNullOrEmpty(displayPlace)) displayPlace = place;
            }

            string latStr = lat.ToString("0.#####", CultureInfo.InvariantCulture);
            string lonStr = lon.ToString("0.#####", CultureInfo.InvariantCulture);

            string fcUrl = "https://api.open-meteo.com/v1/forecast?latitude=" + latStr + "&longitude=" + lonStr
                + "&current=temperature_2m,relative_humidity_2m,apparent_temperature,is_day,weather_code,wind_speed_10m,wind_direction_10m"
                + "&hourly=temperature_2m,weather_code,is_day,precipitation_probability"
                + "&daily=weather_code,temperature_2m_max,temperature_2m_min,sunrise,sunset,precipitation_probability_max"
                + "&past_days=1&forecast_days=10&wind_speed_unit=ms&timezone=auto";

            Dictionary<string, object> fc = HttpGetJson(fcUrl);
            Dictionary<string, object> cur = TryGetDict(fc != null && fc.ContainsKey("current") ? fc["current"] : null);
            Dictionary<string, object> hr = TryGetDict(fc != null && fc.ContainsKey("hourly") ? fc["hourly"] : null);
            Dictionary<string, object> dl = TryGetDict(fc != null && fc.ContainsKey("daily") ? fc["daily"] : null);
            if (cur == null || hr == null || dl == null)
            {
                _app.Log("weather", "error openmeteo_forecast_missing place=" + place);
                return null;
            }

            double curTemp;
            if (!TryGetDoubleKey(cur, "temperature_2m", out curTemp))
            {
                _app.Log("weather", "error openmeteo_temp_missing place=" + place);
                return null;
            }

            double curFeel = curTemp;
            TryGetDoubleKey(cur, "apparent_temperature", out curFeel);
            double curHum = 0;
            TryGetDoubleKey(cur, "relative_humidity_2m", out curHum);
            double curWindSpd = 0;
            TryGetDoubleKey(cur, "wind_speed_10m", out curWindSpd);
            double curWindDeg = 0;
            TryGetDoubleKey(cur, "wind_direction_10m", out curWindDeg);
            double curCodeD = 3;
            TryGetDoubleKey(cur, "weather_code", out curCodeD);
            int curCode = (int)Math.Round(curCodeD, MidpointRounding.AwayFromZero);
            double curIsDayD = 1;
            TryGetDoubleKey(cur, "is_day", out curIsDayD);
            bool curIsDay = curIsDayD >= 0.5;
            string curTime = TryGetString(cur, "time");

            object[] hTimes = TryGetArray(hr, "time");
            object[] hTemps = TryGetArray(hr, "temperature_2m");
            object[] hCodes = TryGetArray(hr, "weather_code");
            object[] hIsDays = TryGetArray(hr, "is_day");
            object[] hPops = TryGetArray(hr, "precipitation_probability");

            int curIdx = -1;
            if (hTimes != null && curTime.Length >= 13)
            {
                string prefix = curTime.Substring(0, 13);
                for (int i = 0; i < hTimes.Length; i++)
                {
                    string ht = TryGetStringAt(hTimes, i);
                    if (ht.StartsWith(prefix, StringComparison.Ordinal))
                    {
                        curIdx = i;
                        break;
                    }
                }
            }
            if (curIdx < 0) curIdx = (hTimes != null && hTimes.Length > 24) ? 24 : 0;

            string cmpVal = "-";
            string cmpDiff = "";
            string cmpDir = "";
            int ydayIdx = curIdx - 24;
            double ydayTemp;
            if (ydayIdx >= 0 && TryGetDoubleAt(hTemps, ydayIdx, out ydayTemp))
            {
                double diff = curTemp - ydayTemp;
                double absDiff = Math.Abs(diff);
                if (absDiff < 0.05)
                {
                    cmpDiff = "0°";
                    cmpVal = "0°";
                }
                else if (diff > 0)
                {
                    cmpDiff = absDiff.ToString("0.#", CultureInfo.InvariantCulture) + "°";
                    cmpDir = "up";
                    cmpVal = cmpDiff + " ↑";
                }
                else
                {
                    cmpDiff = absDiff.ToString("0.#", CultureInfo.InvariantCulture) + "°";
                    cmpDir = "down";
                    cmpVal = cmpDiff + " ↓";
                }
            }

            List<Dictionary<string, object>> hourly = new List<Dictionary<string, object>>();
            if (hTimes != null && hTemps != null)
            {
                DateTime curDate = DateTime.MinValue;
                if (curTime.Length >= 10)
                {
                    DateTime.TryParseExact(curTime.Substring(0, 10), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out curDate);
                }

                for (int i = curIdx; i < hTimes.Length && hourly.Count < 60; i++)
                {
                    string ht = TryGetStringAt(hTimes, i);
                    double tv;
                    if (!TryGetDoubleAt(hTemps, i, out tv)) continue;
                    int hc = 3;
                    TryGetIntAt(hCodes, i, out hc);
                    int hd = 1;
                    if (hIsDays != null) TryGetIntAt(hIsDays, i, out hd);

                    string lbl = "";
                    int hourNum = 0;
                    if (ht.Length >= 16)
                    {
                        int.TryParse(ht.Substring(11, 2), NumberStyles.Integer, CultureInfo.InvariantCulture, out hourNum);
                        if (hourNum == 0 && i > curIdx)
                        {
                            DateTime hDate;
                            if (curDate != DateTime.MinValue && DateTime.TryParseExact(ht.Substring(0, 10), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out hDate))
                            {
                                int dOff = (hDate.Date - curDate.Date).Days;
                                if (dOff == 1) lbl = "내일";
                                else if (dOff == 2) lbl = "모레";
                                else lbl = hDate.Day.ToString(CultureInfo.InvariantCulture) + "일";
                            }
                            else
                            {
                                lbl = "0시";
                            }
                        }
                        else
                        {
                            lbl = hourNum.ToString(CultureInfo.InvariantCulture) + "시";
                        }
                    }

                    Dictionary<string, object> item = new Dictionary<string, object>();
                    item["label"] = lbl;
                    item["icon"] = WmoToIcon(hc, hd != 0);
                    item["temp"] = (int)Math.Round(tv, MidpointRounding.AwayFromZero);
                    hourly.Add(item);
                }
            }

            // Build lookup maps for hourly AM (06-11) and PM (12-17) per date
            Dictionary<string, int> amMaxPop = new Dictionary<string, int>();
            Dictionary<string, int> pmMaxPop = new Dictionary<string, int>();
            Dictionary<string, int> amCode = new Dictionary<string, int>();
            Dictionary<string, int> pmCode = new Dictionary<string, int>();
            Dictionary<string, bool> amHasCode = new Dictionary<string, bool>();
            Dictionary<string, bool> pmHasCode = new Dictionary<string, bool>();

            if (hTimes != null)
            {
                for (int i = 0; i < hTimes.Length; i++)
                {
                    string ht = TryGetStringAt(hTimes, i);
                    if (ht.Length < 13) continue;
                    string ds = ht.Substring(0, 10);
                    int hh;
                    if (!int.TryParse(ht.Substring(11, 2), NumberStyles.Integer, CultureInfo.InvariantCulture, out hh)) continue;
                    int pop = 0;
                    TryGetIntAt(hPops, i, out pop);
                    int code = 3;
                    TryGetIntAt(hCodes, i, out code);

                    if (hh >= 6 && hh <= 11)
                    {
                        if (!amMaxPop.ContainsKey(ds) || pop > amMaxPop[ds]) amMaxPop[ds] = pop;
                        if (hh == 9 || !amHasCode.ContainsKey(ds)) { amCode[ds] = code; amHasCode[ds] = true; }
                    }
                    else if (hh >= 12 && hh <= 17)
                    {
                        if (!pmMaxPop.ContainsKey(ds) || pop > pmMaxPop[ds]) pmMaxPop[ds] = pop;
                        if (hh == 15 || !pmHasCode.ContainsKey(ds)) { pmCode[ds] = code; pmHasCode[ds] = true; }
                    }
                }
            }

            object[] dTimes = TryGetArray(dl, "time");
            object[] dCodes = TryGetArray(dl, "weather_code");
            object[] dMaxs = TryGetArray(dl, "temperature_2m_max");
            object[] dMins = TryGetArray(dl, "temperature_2m_min");
            object[] dSunrises = TryGetArray(dl, "sunrise");
            object[] dSunsets = TryGetArray(dl, "sunset");
            object[] dPops = TryGetArray(dl, "precipitation_probability_max");

            // Sunrise / sunset next event
            string sunTitle = "일출";
            string sunVal = "-";
            if (dTimes != null && dTimes.Length > 1)
            {
                string srToday = TryGetStringAt(dSunrises, 1);
                string ssToday = TryGetStringAt(dSunsets, 1);
                string srTmrw = dTimes.Length > 2 ? TryGetStringAt(dSunrises, 2) : "";

                if (!string.IsNullOrEmpty(srToday) && string.Compare(curTime, srToday, StringComparison.Ordinal) < 0)
                {
                    sunTitle = "일출";
                    sunVal = ExtractTimeHHmm(srToday);
                }
                else if (!string.IsNullOrEmpty(ssToday) && string.Compare(curTime, ssToday, StringComparison.Ordinal) < 0)
                {
                    sunTitle = "일몰";
                    sunVal = ExtractTimeHHmm(ssToday);
                }
                else if (!string.IsNullOrEmpty(srTmrw))
                {
                    sunTitle = "일출";
                    sunVal = ExtractTimeHHmm(srTmrw);
                }
            }

            List<Dictionary<string, object>> weekly = new List<Dictionary<string, object>>();
            if (dTimes != null)
            {
                // index 0 is yesterday (past_days=1); start at 1 for today..+9
                int startDay = (dTimes.Length > 1) ? 1 : 0;
                for (int d = startDay; d < dTimes.Length && weekly.Count < 10; d++)
                {
                    string ds = TryGetStringAt(dTimes, d);
                    DateTime dtObj;
                    if (!DateTime.TryParseExact(ds, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out dtObj)) continue;

                    int offset = weekly.Count;
                    string dayLbl;
                    if (offset == 0) dayLbl = "오늘";
                    else if (offset == 1) dayLbl = "내일";
                    else dayLbl = DayOfWeekKo(dtObj.DayOfWeek);

                    string dateStr = dtObj.Month.ToString(CultureInfo.InvariantCulture) + "." + dtObj.Day.ToString("00", CultureInfo.InvariantCulture) + ".";
                    int dc = 3;
                    TryGetIntAt(dCodes, d, out dc);
                    int dPop = 0;
                    TryGetIntAt(dPops, d, out dPop);

                    int pa = amMaxPop.ContainsKey(ds) ? amMaxPop[ds] : dPop;
                    int pb = pmMaxPop.ContainsKey(ds) ? pmMaxPop[ds] : dPop;
                    int iaCode = amCode.ContainsKey(ds) ? amCode[ds] : dc;
                    int ibCode = pmCode.ContainsKey(ds) ? pmCode[ds] : dc;

                    double loVal = 0, hiVal = 0;
                    string loStr = TryGetDoubleAt(dMins, d, out loVal) ? ((int)Math.Round(loVal, MidpointRounding.AwayFromZero)).ToString(CultureInfo.InvariantCulture) : "";
                    string hiStr = TryGetDoubleAt(dMaxs, d, out hiVal) ? ((int)Math.Round(hiVal, MidpointRounding.AwayFromZero)).ToString(CultureInfo.InvariantCulture) : "";

                    Dictionary<string, object> wd = new Dictionary<string, object>();
                    wd["day"] = dayLbl;
                    wd["date"] = dateStr;
                    wd["amPop"] = pa.ToString(CultureInfo.InvariantCulture);
                    wd["pmPop"] = pb.ToString(CultureInfo.InvariantCulture);
                    wd["amIcon"] = WmoToIcon(iaCode, true);
                    wd["pmIcon"] = WmoToIcon(ibCode, true);
                    wd["low"] = loStr;
                    wd["high"] = hiStr;
                    wd["isToday"] = (offset == 0);
                    wd["isHoliday"] = (dtObj.DayOfWeek == DayOfWeek.Sunday);
                    weekly.Add(wd);
                }
            }

            // Best-effort Air Quality & UV
            string pm10 = "-", pm25 = "-", uv = "-";
            string pm10Level = "", pm25Level = "", uvLevel = "";
            try
            {
                string aqUrl = "https://air-quality-api.open-meteo.com/v1/air-quality?latitude=" + latStr + "&longitude=" + lonStr + "&current=pm10,pm2_5,uv_index&timezone=auto";
                Dictionary<string, object> aq = HttpGetJson(aqUrl);
                Dictionary<string, object> aqCur = TryGetDict(aq != null && aq.ContainsKey("current") ? aq["current"] : null);
                if (aqCur != null)
                {
                    double v;
                    if (TryGetDoubleKey(aqCur, "pm10", out v))
                    {
                        if (v <= 30.0) { pm10 = "좋음"; pm10Level = "level1"; }
                        else if (v <= 80.0) { pm10 = "보통"; pm10Level = "level2"; }
                        else if (v <= 150.0) { pm10 = "나쁨"; pm10Level = "level3"; }
                        else { pm10 = "매우나쁨"; pm10Level = "level4"; }
                    }
                    if (TryGetDoubleKey(aqCur, "pm2_5", out v))
                    {
                        if (v <= 15.0) { pm25 = "좋음"; pm25Level = "level1"; }
                        else if (v <= 35.0) { pm25 = "보통"; pm25Level = "level2"; }
                        else if (v <= 75.0) { pm25 = "나쁨"; pm25Level = "level3"; }
                        else { pm25 = "매우나쁨"; pm25Level = "level4"; }
                    }
                    if (TryGetDoubleKey(aqCur, "uv_index", out v))
                    {
                        if (v < 3.0) { uv = "낮음"; uvLevel = "level1"; }
                        else if (v < 6.0) { uv = "보통"; uvLevel = "level2"; }
                        else if (v < 8.0) { uv = "높음"; uvLevel = "level3"; }
                        else if (v < 11.0) { uv = "매우높음"; uvLevel = "level4"; }
                        else { uv = "위험"; uvLevel = "level4"; }
                    }
                }
            }
            catch (Exception ex)
            {
                _app.Log("weather", "warn openmeteo_aq: " + ex.Message);
            }

            Dictionary<string, object> wObj = new Dictionary<string, object>();
            wObj["source"] = "openmeteo";
            wObj["place"] = place;
            wObj["displayPlace"] = displayPlace;
            wObj["hasCoords"] = true;
            wObj["lat"] = lat;
            wObj["lon"] = lon;
            wObj["upd"] = DateTime.Now.ToString("HH:mm");
            wObj["cond"] = WmoToCondKo(curCode);
            wObj["temp"] = curTemp.ToString("0.0", CultureInfo.InvariantCulture);
            wObj["cmpVal"] = cmpVal;
            wObj["cmpDiff"] = cmpDiff;
            wObj["cmpDir"] = cmpDir;
            wObj["feel"] = curFeel.ToString("0.#", CultureInfo.InvariantCulture) + "°";
            wObj["hum"] = ((int)Math.Round(curHum, MidpointRounding.AwayFromZero)).ToString(CultureInfo.InvariantCulture) + "%";
            wObj["windDir"] = DegreesToWindDirKo(curWindDeg);
            wObj["windSpd"] = curWindSpd.ToString("0.#", CultureInfo.InvariantCulture) + " m/s";
            wObj["icon"] = WmoToIcon(curCode, curIsDay);
            wObj["sunTitle"] = sunTitle;
            wObj["sunVal"] = sunVal;
            wObj["pm10"] = pm10;
            wObj["pm25"] = pm25;
            wObj["uv"] = uv;
            wObj["pm10Level"] = pm10Level;
            wObj["pm25Level"] = pm25Level;
            wObj["uvLevel"] = uvLevel;
            wObj["hourly"] = hourly;
            wObj["weekly"] = weekly;
            return wObj;
        }

        private Dictionary<string, object> FetchNaverWeather(string place)
        {
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
            string url = "https://search.naver.com/search.naver?where=nexearch&query=" + Uri.EscapeDataString(place + " 날씨");
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/141.0.0.0 Safari/537.36";
            req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8";
            req.Headers.Add("Accept-Language", "ko-KR,ko;q=0.9,en-US;q=0.8");
            req.Referer = "https://www.naver.com/";
            req.CookieContainer = _cookies;
            req.KeepAlive = false;
            req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            req.Timeout = 12000;
            req.ReadWriteTimeout = 12000;

            string html = "";
            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (Stream stream = resp.GetResponseStream())
            {
                if (stream != null)
                {
                    using (StreamReader sr = new StreamReader(stream, Encoding.UTF8))
                    {
                        html = sr.ReadToEnd();
                    }
                }
            }

            int idx = html.IndexOf("오늘의 날씨", StringComparison.Ordinal);
            if (idx < 0)
            {
                _app.Log("weather", "error fetch_parse: marker_missing place=" + place);
                return null;
            }

            int curLen = Math.Min(6000, html.Length - idx);
            string curHtml = html.Substring(idx, curLen);
            string t = Regex.Replace(curHtml, "<[^>]+>", "|");
            t = Regex.Replace(t, @"\s+", " ");
            t = Regex.Replace(t, @"(\| ?)+", "|");

            string cond = MatchGroup(t, @"오늘의 날씨\|([^|]+)", 1);
            string temp = MatchGroup(t, @"현재 온도\|([\d.\-]+)", 1);
            string cmpRaw = MatchGroup(t, @"어제보다 ?\|([^|]+\|[^|]+)", 1).Replace("|", " ");
            string cmpVal = "-";
            string cmpDiff = "";
            string cmpDir = "";
            Match cm = Regex.Match(cmpRaw, @"([\d.]+°)\s*([가-힣]+)");
            if (cm.Success)
            {
                cmpDiff = cm.Groups[1].Value;
                string arrow = "";
                string dirWord = cm.Groups[2].Value;
                if (dirWord.Contains("높")) { arrow = "↑"; cmpDir = "up"; }
                else if (dirWord.Contains("낮")) { arrow = "↓"; cmpDir = "down"; }
                cmpVal = cmpDiff + (arrow.Length > 0 ? " " + arrow : "");
            }

            string feel = MatchGroup(t, @"체감\|([^|]+)", 1);
            string hum = MatchGroup(t, @"습도\|([^|]+)", 1);
            string windDir = "";
            string windSpd = "";
            Match wm = Regex.Match(t, @"\|([가-힣]+풍)\|([\d.]+ ?m/s)");
            if (wm.Success)
            {
                windDir = wm.Groups[1].Value.Trim();
                windSpd = wm.Groups[2].Value.Trim();
            }

            string iconNum = MatchGroup(html.Substring(idx, Math.Min(4000, html.Length - idx)), @"ico_wt(\d+)", 1);
            string icon = iconNum.Length > 0 ? ("wt" + iconNum) : "wt7";

            string sunTitle = "일출";
            string sunVal = "-";
            Match sm = Regex.Match(html, @"(?s)type_sun.*?class=""title"">([^<]+)</strong>\s*<span class=""txt"">([^<]+)");
            if (sm.Success)
            {
                sunTitle = WebUtility.HtmlDecode(sm.Groups[1].Value).Trim();
                sunVal = WebUtility.HtmlDecode(sm.Groups[2].Value).Trim();
            }

            string pm10 = MatchGroup(t, @"\|미세먼지\|([^|]+)", 1);
            string pm25 = MatchGroup(t, @"초미세먼지\|([^|]+)", 1);
            string uv = MatchGroup(t, @"자외선\|([^|]+)", 1);
            string pm10Level = "";
            string pm25Level = "";
            string uvLevel = "";
            int rcIdx = html.IndexOf("today_chart_list", StringComparison.Ordinal);
            if (rcIdx >= 0)
            {
                string rcSeg = html.Substring(rcIdx, Math.Min(3500, html.Length - rcIdx));
                MatchCollection rcms = Regex.Matches(rcSeg, @"(?s)<li class=""(item_today[^""]*)"".{0,350}?class=""title"">([^<]+).{0,120}?class=""txt"">([^<]+)");
                foreach (Match rm in rcms)
                {
                    string rcls = rm.Groups[1].Value;
                    string rtitle = WebUtility.HtmlDecode(rm.Groups[2].Value).Trim();
                    Match lm = Regex.Match(rcls, @"\b(level[0-4])\b");
                    string lvl = lm.Success ? lm.Groups[1].Value : "";
                    if (rtitle == "미세먼지") pm10Level = lvl;
                    else if (rtitle == "초미세먼지") pm25Level = lvl;
                    else if (rtitle == "자외선") uvLevel = lvl;
                }
            }

            List<Dictionary<string, object>> hourly = new List<Dictionary<string, object>>();
            int hIdx = html.IndexOf("_hourly_weather", StringComparison.Ordinal);
            if (hIdx >= 0)
            {
                string hSeg = html.Substring(hIdx, Math.Min(60000, html.Length - hIdx));
                MatchCollection hms = Regex.Matches(hSeg, @"(?s)<dt class=""time""><em>([^<]+)</em>.*?ico_wt(\d+).*?class=""num"">(-?\d+)");
                foreach (Match hm in hms)
                {
                    int tv;
                    if (!int.TryParse(hm.Groups[3].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out tv)) continue;
                    Dictionary<string, object> item = new Dictionary<string, object>();
                    item["label"] = WebUtility.HtmlDecode(hm.Groups[1].Value).Trim();
                    item["icon"] = "wt" + hm.Groups[2].Value;
                    item["temp"] = tv;
                    hourly.Add(item);
                }
            }

            List<Dictionary<string, object>> weekly = new List<Dictionary<string, object>>();
            int wIdx = html.IndexOf("week_list", StringComparison.Ordinal);
            if (wIdx >= 0)
            {
                string wSeg = html.Substring(wIdx, Math.Min(60000, html.Length - wIdx));
                string[] parts = Regex.Split(wSeg, @"<li class=""week_item");
                for (int i = 1; i < parts.Length && weekly.Count < 10; i++)
                {
                    string it = parts[i];
                    int clsEnd = it.IndexOf('>');
                    string clsAttr = clsEnd > 0 ? it.Substring(0, clsEnd) : "";
                    bool isTodayCls = clsAttr.Contains("today");
                    bool isHolidayCls = clsAttr.Contains("holiday");
                    string day = MatchGroup(it, @"class=""day"">([^<]+)", 1);
                    if (string.IsNullOrEmpty(day)) continue;
                    string dt = MatchGroup(it, @"class=""date"">([^<]+)", 1).TrimEnd('.') + ".";

                    MatchCollection rfs = Regex.Matches(it, @"class=""rainfall"">(\d+)%");
                    string pa = rfs.Count > 0 ? rfs[0].Groups[1].Value : "0";
                    string pb = rfs.Count > 1 ? rfs[1].Groups[1].Value : pa;

                    MatchCollection ics = Regex.Matches(it, @"ico_wt(\d+)");
                    string ia = ics.Count > 0 ? ("wt" + ics[0].Groups[1].Value) : "wt1";
                    string ib = ics.Count > 1 ? ("wt" + ics[1].Groups[1].Value) : ia;

                    string lo = MatchGroup(it, @"최저기온</span>(-?\d+)", 1);
                    string hi = MatchGroup(it, @"최고기온</span>(-?\d+)", 1);

                    Dictionary<string, object> wd = new Dictionary<string, object>();
                    wd["day"] = day;
                    wd["date"] = dt;
                    wd["amPop"] = pa;
                    wd["pmPop"] = pb;
                    wd["amIcon"] = ia;
                    wd["pmIcon"] = ib;
                    wd["low"] = lo;
                    wd["high"] = hi;
                    wd["isToday"] = isTodayCls;
                    wd["isHoliday"] = isHolidayCls;
                    weekly.Add(wd);
                }
            }

            if (string.IsNullOrEmpty(temp))
            {
                _app.Log("weather", "error fetch_parse: empty_temp place=" + place);
                return null;
            }

            string displayPlace = MatchGroup(html, @"<h2 class=""title"">([^<]+)</h2>", 1);
            if (string.IsNullOrEmpty(displayPlace)) displayPlace = place;

            Dictionary<string, object> wObj = new Dictionary<string, object>();
            wObj["source"] = "naver";
            wObj["place"] = place;
            wObj["displayPlace"] = displayPlace;
            wObj["upd"] = DateTime.Now.ToString("HH:mm");
            wObj["cond"] = cond;
            wObj["temp"] = temp;
            wObj["cmpVal"] = cmpVal;
            wObj["cmpDiff"] = cmpDiff;
            wObj["cmpDir"] = cmpDir;
            wObj["feel"] = feel;
            wObj["hum"] = hum;
            wObj["windDir"] = windDir;
            wObj["windSpd"] = windSpd;
            wObj["icon"] = icon;
            wObj["sunTitle"] = sunTitle;
            wObj["sunVal"] = sunVal;
            wObj["pm10"] = string.IsNullOrEmpty(pm10) ? "-" : pm10;
            wObj["pm25"] = string.IsNullOrEmpty(pm25) ? "-" : pm25;
            wObj["uv"] = string.IsNullOrEmpty(uv) ? "-" : uv;
            wObj["pm10Level"] = pm10Level;
            wObj["pm25Level"] = pm25Level;
            wObj["uvLevel"] = uvLevel;
            wObj["hourly"] = hourly;
            wObj["weekly"] = weekly;
            return wObj;
        }

        private void RestoreSavedUpdateState()
        {
            string curVer = _app.GetCurrentVersionString();
            bool dirty = false;
            string savedAvail = (_app.Config.availableUpdateVersion ?? "").Trim();
            if (!string.IsNullOrEmpty(savedAvail))
            {
                if (IsNewerVersion(curVer, savedAvail))
                {
                    _availableUpdateTag = savedAvail;
                    _availableUpdateUrl = RELEASES_TAG_PREFIX + Uri.EscapeDataString(savedAvail);
                }
                else
                {
                    _app.Config.availableUpdateVersion = "";
                    dirty = true;
                }
            }
            string savedPrompted = (_app.Config.promptedUpdateVersion ?? "").Trim();
            if (!string.IsNullOrEmpty(savedPrompted) && !IsNewerVersion(curVer, savedPrompted))
            {
                _app.Config.promptedUpdateVersion = "";
                dirty = true;
            }
            if (dirty) _app.SaveConfig();
        }

        private void InitUpdateTimers()
        {
            StopUpdateTimers();
            _startupUpdateTimer = new System.Windows.Forms.Timer();
            _startupUpdateTimer.Interval = 4000;
            _startupUpdateTimer.Tick += delegate
            {
                System.Windows.Forms.Timer t = _startupUpdateTimer;
                _startupUpdateTimer = null;
                if (t != null)
                {
                    try { t.Stop(); t.Dispose(); } catch { }
                }
                if (!this.IsDisposed) CheckForUpdatesAsync(false);
            };
            _startupUpdateTimer.Start();

            _updateTimer = new System.Windows.Forms.Timer();
            _updateTimer.Interval = 6 * 60 * 60 * 1000;
            _updateTimer.Tick += delegate
            {
                if (!this.IsDisposed) CheckForUpdatesAsync(false);
            };
            _updateTimer.Start();
        }

        private void StopUpdateTimers()
        {
            if (_startupUpdateTimer != null)
            {
                System.Windows.Forms.Timer t = _startupUpdateTimer;
                _startupUpdateTimer = null;
                try { t.Stop(); t.Dispose(); } catch { }
            }
            if (_updateTimer != null)
            {
                System.Windows.Forms.Timer t = _updateTimer;
                _updateTimer = null;
                try { t.Stop(); t.Dispose(); } catch { }
            }
        }

        public void CheckForUpdatesNow(bool isManual)
        {
            CheckForUpdatesAsync(isManual);
        }

        private static bool TryParseSemVer3(string raw, out int major, out int minor, out int patch)
        {
            major = 0;
            minor = 0;
            patch = 0;
            if (string.IsNullOrEmpty(raw)) return false;
            string s = raw.Trim();
            if (s.StartsWith("v", StringComparison.OrdinalIgnoreCase)) s = s.Substring(1);
            int cut = s.IndexOfAny(new char[] { '-', '+' });
            if (cut >= 0) s = s.Substring(0, cut);
            string[] parts = s.Split('.');
            if (parts.Length < 2) return false;
            if (!int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out major)) return false;
            if (!int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out minor)) return false;
            if (parts.Length >= 3)
            {
                if (!int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out patch)) return false;
            }
            return major >= 0 && minor >= 0 && patch >= 0;
        }

        private static bool IsNewerVersion(string currentRaw, string latestRaw)
        {
            int cmaj, cmin, cpat;
            int lmaj, lmin, lpat;
            if (!TryParseSemVer3(currentRaw, out cmaj, out cmin, out cpat)) return false;
            if (!TryParseSemVer3(latestRaw, out lmaj, out lmin, out lpat)) return false;
            if (lmaj != cmaj) return lmaj > cmaj;
            if (lmin != cmin) return lmin > cmin;
            return lpat > cpat;
        }

        private string FetchLatestReleaseTag()
        {
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(RELEASES_LATEST_URL);
            req.Method = "HEAD";
            req.AllowAutoRedirect = false;
            req.UserAgent = "NaverWeatherWidget/" + _app.GetCurrentVersionString();
            req.Timeout = 8000;
            req.ReadWriteTimeout = 8000;
            req.KeepAlive = false;

            string location = "";
            try
            {
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                {
                    location = resp.Headers["Location"] ?? "";
                }
            }
            catch (WebException wex)
            {
                HttpWebResponse errResp = wex.Response as HttpWebResponse;
                if (errResp != null)
                {
                    try { location = errResp.Headers["Location"] ?? ""; }
                    finally { errResp.Close(); }
                }
                if (string.IsNullOrEmpty(location)) throw;
            }

            if (string.IsNullOrEmpty(location)) return "";
            const string marker = "/releases/tag/";
            int idx = location.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (idx < 0) return "";
            string tag = location.Substring(idx + marker.Length);
            int qIdx = tag.IndexOfAny(new char[] { '?', '#' });
            if (qIdx >= 0) tag = tag.Substring(0, qIdx);
            return Uri.UnescapeDataString(tag.Trim().TrimEnd('/'));
        }

        private void PostShowUpdateModal(string currentVer, string latestTag, string url, bool skipped)
        {
            if (this.IsDisposed || !this.IsHandleCreated) return;
            try
            {
                this.BeginInvoke((MethodInvoker)delegate
                {
                    if (!_webReady || _webView == null || _webView.CoreWebView2 == null) return;
                    Dictionary<string, object> msg = new Dictionary<string, object>();
                    msg["type"] = "showUpdateModal";
                    msg["current"] = currentVer;
                    msg["latest"] = latestTag;
                    msg["url"] = url;
                    msg["skipped"] = skipped;
                    _webView.CoreWebView2.PostWebMessageAsJson(_json.Serialize(msg));
                });
            }
            catch { }
        }

        private void NotifyUpdateMessage(string text, bool isError, bool isManual)
        {
            if (this.Visible && !this.IsDisposed && _jsReady)
            {
                PostToast(text, isError);
            }
            else if (isManual)
            {
                bool en = (_app.Config.lang == "en");
                _app.ShowTrayNotice(en ? "Naver Weather" : "네이버 날씨", text);
            }
        }

        private void CheckForUpdatesAsync(bool isManual)
        {
            if (_updateCheckBusy) return;
            if (!isManual && !string.IsNullOrEmpty(_app.Config.lastUpdateCheckUtc))
            {
                DateTime lastUtc;
                if (DateTime.TryParseExact(_app.Config.lastUpdateCheckUtc, "yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out lastUtc))
                {
                    if ((DateTime.UtcNow - lastUtc).TotalHours < 24.0) return;
                }
            }
            _updateCheckBusy = true;

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    string curVer = _app.GetCurrentVersionString();
                    string latestTag = FetchLatestReleaseTag();
                    int lmaj, lmin, lpat;
                    if (string.IsNullOrEmpty(latestTag) || !TryParseSemVer3(latestTag, out lmaj, out lmin, out lpat))
                    {
                        _app.Log("weather", "warn update_check_empty_tag raw=" + (latestTag ?? ""));
                        if (isManual)
                        {
                            bool enErr = (_app.Config.lang == "en");
                            NotifyUpdateMessage(enErr ? "Could not check for updates" : "업데이트를 확인할 수 없어요", true, true);
                        }
                        return;
                    }

                    _app.Config.lastUpdateCheckUtc = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

                    bool newer = IsNewerVersion(curVer, latestTag);
                    _app.Log("weather", "update_check_ok current=" + curVer + " latest=" + latestTag + " newer=" + newer + " manual=" + isManual);

                    bool en = (_app.Config.lang == "en");
                    if (newer)
                    {
                        _availableUpdateTag = latestTag;
                        _availableUpdateUrl = RELEASES_TAG_PREFIX + Uri.EscapeDataString(latestTag);
                        _app.Config.availableUpdateVersion = latestTag;
                        if (isManual && string.Equals(_app.Config.skippedUpdateVersion, latestTag, StringComparison.OrdinalIgnoreCase))
                        {
                            _app.Config.skippedUpdateVersion = "";
                        }
                        _app.SaveConfig();
                        if (!this.IsDisposed && this.IsHandleCreated)
                        {
                            this.BeginInvoke((MethodInvoker)delegate { PushStateSnapshot(); });
                        }
                        bool skipped = string.Equals(_app.Config.skippedUpdateVersion, latestTag, StringComparison.OrdinalIgnoreCase);
                        bool alreadyPrompted = string.Equals(_app.Config.promptedUpdateVersion, latestTag, StringComparison.OrdinalIgnoreCase);
                        if (isManual || (!skipped && !alreadyPrompted))
                        {
                            if (this.Visible && !this.IsDisposed && _jsReady)
                            {
                                _app.Config.promptedUpdateVersion = latestTag;
                                _app.SaveConfig();
                                PostShowUpdateModal(curVer, latestTag, _availableUpdateUrl, skipped);
                            }
                            else if (isManual)
                            {
                                string msg = en
                                    ? ("New version " + latestTag + " available")
                                    : ("새 버전 " + latestTag + "이 있습니다");
                                _app.ShowTrayNotice(en ? "Naver Weather" : "네이버 날씨", msg);
                            }
                        }
                    }
                    else
                    {
                        _availableUpdateTag = "";
                        _availableUpdateUrl = "";
                        _app.Config.availableUpdateVersion = "";
                        if (!string.IsNullOrEmpty(_app.Config.promptedUpdateVersion) && !IsNewerVersion(curVer, _app.Config.promptedUpdateVersion))
                        {
                            _app.Config.promptedUpdateVersion = "";
                        }
                        _app.SaveConfig();
                        if (!this.IsDisposed && this.IsHandleCreated)
                        {
                            this.BeginInvoke((MethodInvoker)delegate { PushStateSnapshot(); });
                        }
                        if (isManual)
                        {
                            string okMsg = en
                                ? ("You're up to date (v" + curVer + ")")
                                : ("최신 버전입니다 (v" + curVer + ")");
                            NotifyUpdateMessage(okMsg, false, true);
                        }
                    }
                }
                catch (Exception ex)
                {
                    _app.Log("weather", "warn update_check: " + ex.Message);
                    if (isManual)
                    {
                        bool en = (_app.Config.lang == "en");
                        NotifyUpdateMessage(en ? "Could not check for updates" : "업데이트를 확인할 수 없어요", true, true);
                    }
                }
                finally
                {
                    _updateCheckBusy = false;
                }
            });
        }

        private void FetchWeatherAsync(PlaceRequest targetReq, bool isAuto, bool force, bool isStartup)
        {
            if (_fetchBusy)
            {
                if (!isAuto && targetReq != null && !string.IsNullOrEmpty(targetReq.Place))
                {
                    lock (_pendingLock)
                    {
                        _pendingReq = targetReq;
                    }
                }
                return;
            }
            if (!force)
            {
                double minGap = isAuto ? 60.0 : 1.5;
                if ((DateTime.UtcNow - _lastFetchUtc).TotalSeconds < minGap) return;
            }
            _fetchBusy = true;
            _lastFetchUtc = DateTime.UtcNow;
            PlaceRequest req = (targetReq != null && !string.IsNullOrEmpty(targetReq.Place)) ? targetReq : CreateSavedPlaceRequest();
            string place = req.Place;
            string prov = _app.Config.provider;

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    Dictionary<string, object> wObj = null;
                    bool kmaKoreaOnly = false;
                    bool kmaNotFound = false;

                    if (prov == "naver")
                    {
                        string naverQuery;
                        if (!TryMapKoreanCityEn(place, out naverQuery)) naverQuery = place;
                        wObj = FetchNaverWeather(naverQuery);
                    }
                    else if (prov == "kma")
                    {
                        wObj = FetchKmaWeather(place, out kmaKoreaOnly, out kmaNotFound);
                    }
                    else if (prov == "openmeteo")
                    {
                        wObj = FetchOpenMeteoWeather(place, req.HasCoords, req.Lat, req.Lon, req.DisplayName);
                    }
                    else
                    {
                        string koreanQuery = "";
                        bool isKoreanQuery = false;
                        if (!req.HasCoords)
                        {
                            if (ContainsHangul(place))
                            {
                                koreanQuery = place;
                                isKoreanQuery = true;
                            }
                            else if (TryMapKoreanCityEn(place, out koreanQuery))
                            {
                                isKoreanQuery = true;
                            }
                        }

                        if (isKoreanQuery)
                        {
                            try { wObj = FetchNaverWeather(koreanQuery); }
                            catch (Exception ex) { _app.Log("weather", "warn auto_naver_fallback: " + ex.Message); }
                            if (wObj == null)
                            {
                                try
                                {
                                    bool dummyKoOnly, dummyNotFound;
                                    wObj = FetchKmaWeather(koreanQuery, out dummyKoOnly, out dummyNotFound);
                                }
                                catch (Exception ex) { _app.Log("weather", "warn auto_kma_fallback: " + ex.Message); }
                            }
                            if (wObj == null)
                            {
                                wObj = FetchOpenMeteoWeather(place, false, 0, 0, "");
                            }
                        }
                        else
                        {
                            wObj = FetchOpenMeteoWeather(place, req.HasCoords, req.Lat, req.Lon, req.DisplayName);
                        }
                    }

                    if (wObj == null)
                    {
                        if (!isAuto)
                        {
                            bool enErr = (_app.Config.lang == "en");
                            string errMsg;
                            if (prov == "kma" && kmaKoreaOnly)
                            {
                                errMsg = enErr
                                    ? ("KMA only supports South Korea (" + place + ")")
                                    : ("기상청은 한국 지역만 지원해요 (" + place + ")");
                            }
                            else if (prov == "kma" && kmaNotFound)
                            {
                                errMsg = enErr
                                    ? ("Not found in KMA · South Korea only (" + place + ")")
                                    : ("기상청에서 찾지 못했어요 · 한국 지역만 지원해요 (" + place + ")");
                            }
                            else
                            {
                                errMsg = enErr
                                    ? ("Weather not found (" + place + ")")
                                    : ("날씨 정보를 찾지 못했어요 (" + place + ")");
                            }
                            PostToast(errMsg, true);
                        }
                        return;
                    }
                    wObj["place"] = place;

                    string displayPlace = TryGetString(wObj, "displayPlace");
                    string tempStr = TryGetString(wObj, "temp");
                    string src = TryGetString(wObj, "source");
                    if (string.IsNullOrEmpty(src)) src = "naver";
                    _lastWeatherSource = src;
                    if (src == "kma")
                    {
                        string dc = TryGetString(wObj, "dongCode");
                        if (!string.IsNullOrEmpty(dc)) _lastKmaDongCode = dc;
                    }

                    object hObj = wObj.ContainsKey("hourly") ? wObj["hourly"] : null;
                    object wArrObj = wObj.ContainsKey("weekly") ? wObj["weekly"] : null;
                    int hCount = (hObj is ICollection) ? ((ICollection)hObj).Count : 0;
                    int wCount = (wArrObj is ICollection) ? ((ICollection)wArrObj).Count : 0;

                    bool newHasCoords = false;
                    double newLat = 0, newLon = 0;
                    string newDisplayName = "";
                    if (src == "openmeteo" && req.HasCoords && TryGetDoubleKey(wObj, "lat", out newLat) && TryGetDoubleKey(wObj, "lon", out newLon))
                    {
                        newHasCoords = true;
                        newDisplayName = displayPlace;
                    }

                    bool placeChanged = !string.Equals(_app.Config.weather.place, place, StringComparison.Ordinal);
                    bool coordChanged = (_app.Config.weather.hasCoords != newHasCoords)
                        || (newHasCoords && (Math.Abs(_app.Config.weather.lat - newLat) > 0.0001 || Math.Abs(_app.Config.weather.lon - newLon) > 0.0001))
                        || !string.Equals(_app.Config.weather.displayName ?? "", newDisplayName ?? "", StringComparison.Ordinal);

                    if (placeChanged || coordChanged)
                    {
                        _app.Config.weather.place = place;
                        _app.Config.weather.hasCoords = newHasCoords;
                        _app.Config.weather.lat = newLat;
                        _app.Config.weather.lon = newLon;
                        _app.Config.weather.displayName = newDisplayName;
                        _app.SaveConfig();
                        if (placeChanged) _app.Log("weather", "set_place_ok " + place);
                    }

                    string serialized = _json.Serialize(wObj);
                    _lastWeatherJson = serialized;
                    try { File.WriteAllText(_cachePath, serialized, new UTF8Encoding(false)); } catch { }

                    _app.Log("weather", "fetch_ok src=" + src + " place=" + place + " display=" + displayPlace + " temp=" + tempStr + " hourly=" + hCount + " weekly=" + wCount);
                    if (!this.IsDisposed && this.IsHandleCreated)
                    {
                        this.BeginInvoke((MethodInvoker)delegate { PushStateSnapshot(); });
                    }
                    if (!isAuto && !isStartup)
                    {
                        bool en = (_app.Config.lang == "en");
                        string okMsg = (placeChanged || coordChanged)
                            ? (en ? ("Switched to " + displayPlace) : (displayPlace + " 날씨로 변경했어요"))
                            : (en ? "Weather updated" : "날씨를 업데이트했어요");
                        PostToast(okMsg, false);
                    }
                }
                catch (Exception ex)
                {
                    _app.Log("weather", "error fetch_weather: " + ex.Message);
                    if (!isAuto) PostToast(_app.Config.lang == "en" ? "Weather refresh failed" : "날씨 새로고침 실패", true);
                }
                finally
                {
                    _fetchBusy = false;
                    PlaceRequest nextReq = null;
                    lock (_pendingLock)
                    {
                        if (_pendingReq != null)
                        {
                            nextReq = _pendingReq;
                            _pendingReq = null;
                        }
                    }
                    if (nextReq != null)
                    {
                        FetchWeatherAsync(nextReq, false, true, false);
                    }
                }
            });
        }
    }
}
