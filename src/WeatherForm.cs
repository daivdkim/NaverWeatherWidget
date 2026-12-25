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

        private readonly JavaScriptSerializer _json = new JavaScriptSerializer();
        private readonly CookieContainer _cookies = new CookieContainer();
        private readonly object _pendingLock = new object();
        private string _pendingPlace = null;
        private volatile bool _fetchBusy = false;
        private DateTime _lastFetchUtc = DateTime.MinValue;
        private string _lastWeatherJson = "";
        private string _lastWeatherSource = "naver";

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
                    if (src == "openmeteo" || src == "naver") _lastWeatherSource = src;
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
            if (string.IsNullOrEmpty(cfg.place)) cfg.place = (_app.Config.lang == "en") ? "Seoul" : "서울";

            this.Text = "NaverWeather WebView2";
            this.Bounds = new Rectangle(cfg.x, cfg.y, Math.Max(420, cfg.w), Math.Max(440, cfg.h));
            this.MinimumSize = new Size(420, 440);
            this.TopMost = cfg.topMost;

            InitWebViewControl();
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

        public void RefreshNow()
        {
            FetchWeatherAsync(_app.Config.weather.place, false, true, false);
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
            _app.Log("weather", "exit");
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

                FetchWeatherAsync(_app.Config.weather.place, false, true, true);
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
                    FetchWeatherAsync(_app.Config.weather.place, false, true, false);
                }
                else if (type == "autoRefresh")
                {
                    FetchWeatherAsync(_app.Config.weather.place, true, false, false);
                }
                else if (type == "setPlace")
                {
                    string p = msg.ContainsKey("place") ? Convert.ToString(msg["place"]).Trim() : "";
                    if (p.Length > 0 && p.Length <= 60)
                    {
                        _app.Log("weather", "set_place_req " + p);
                        FetchWeatherAsync(p, false, true, false);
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
                        else
                        {
                            url = "https://search.naver.com/search.naver?where=nexearch&query=" + Uri.EscapeDataString(_app.Config.weather.place + " 날씨");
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

                Dictionary<string, object> payload = new Dictionary<string, object>();
                payload["type"] = "state";
                payload["weather"] = weatherObj;
                payload["config"] = cfg;

                _webView.CoreWebView2.PostWebMessageAsJson(_json.Serialize(payload));
            }
            catch (Exception ex)
            {
                _app.Log("weather", "error push_state: " + ex.Message);
            }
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

        private Dictionary<string, object> HttpGetJson(string url)
        {
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "NaverWeatherWidget/1.0";
            req.Accept = "application/json";
            req.AutomaticDecompression = DecompressionMethods.GZip;
            req.Timeout = 12000;
            req.ReadWriteTimeout = 12000;
            req.KeepAlive = false;

            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (Stream stream = resp.GetResponseStream())
            {
                if (stream == null) return null;
                using (StreamReader sr = new StreamReader(stream, Encoding.UTF8))
                {
                    string body = sr.ReadToEnd();
                    return TryGetDict(_json.DeserializeObject(body));
                }
            }
        }

        private Dictionary<string, object> GeocodeOpenMeteo(string query, string lang)
        {
            string url = "https://geocoding-api.open-meteo.com/v1/search?name=" + Uri.EscapeDataString(query) + "&count=1&language=" + Uri.EscapeDataString(lang) + "&format=json";
            Dictionary<string, object> geo = HttpGetJson(url);
            object[] results = TryGetArray(geo, "results");
            if (results != null && results.Length > 0)
            {
                return results[0] as Dictionary<string, object>;
            }
            return null;
        }

        private Dictionary<string, object> FetchOpenMeteoWeather(string place)
        {
            string primaryLang = (_app.Config.lang == "ko") ? "ko" : "en";
            string altLang = (primaryLang == "ko") ? "en" : "ko";

            Dictionary<string, object> loc = GeocodeOpenMeteo(place, primaryLang);
            if (loc == null) loc = GeocodeOpenMeteo(place, altLang);
            if (loc == null && place.IndexOf(',') > 0)
            {
                string trimmed = place.Substring(0, place.IndexOf(',')).Trim();
                if (trimmed.Length > 0)
                {
                    loc = GeocodeOpenMeteo(trimmed, primaryLang);
                    if (loc == null) loc = GeocodeOpenMeteo(trimmed, altLang);
                }
            }
            if (loc == null)
            {
                _app.Log("weather", "error openmeteo_geocode_empty place=" + place);
                return null;
            }

            double lat, lon;
            if (!TryGetDoubleKey(loc, "latitude", out lat) || !TryGetDoubleKey(loc, "longitude", out lon))
            {
                _app.Log("weather", "error openmeteo_geocode_coords place=" + place);
                return null;
            }

            string locName = TryGetString(loc, "name");
            string country = TryGetString(loc, "country");
            string countryCode = TryGetString(loc, "country_code");
            string displayPlace = locName;
            if (string.IsNullOrEmpty(displayPlace)) displayPlace = place;
            if (_app.Config.lang == "ko" && !string.IsNullOrEmpty(country) && !string.Equals(country, displayPlace, StringComparison.Ordinal))
            {
                displayPlace = displayPlace + ", " + country;
            }
            else if (!string.IsNullOrEmpty(countryCode))
            {
                displayPlace = displayPlace + ", " + countryCode;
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

        private void FetchWeatherAsync(string targetPlace, bool isAuto, bool force, bool isStartup)
        {
            if (_fetchBusy)
            {
                if (!isAuto && !string.IsNullOrEmpty(targetPlace))
                {
                    lock (_pendingLock)
                    {
                        _pendingPlace = targetPlace;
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
            string place = string.IsNullOrEmpty(targetPlace) ? _app.Config.weather.place : targetPlace;
            string prov = _app.Config.provider;

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    Dictionary<string, object> wObj = null;

                    if (prov == "naver")
                    {
                        wObj = FetchNaverWeather(place);
                    }
                    else if (prov == "openmeteo")
                    {
                        wObj = FetchOpenMeteoWeather(place);
                    }
                    else
                    {
                        if (ContainsHangul(place))
                        {
                            try { wObj = FetchNaverWeather(place); }
                            catch (Exception ex) { _app.Log("weather", "warn naver_fallback: " + ex.Message); }
                            if (wObj == null)
                            {
                                wObj = FetchOpenMeteoWeather(place);
                            }
                        }
                        else
                        {
                            wObj = FetchOpenMeteoWeather(place);
                        }
                    }

                    if (wObj == null)
                    {
                        if (!isAuto) PostToast(_app.Config.lang == "en" ? ("Weather not found (" + place + ")") : ("날씨 정보를 찾지 못했어요 (" + place + ")"), true);
                        return;
                    }

                    string displayPlace = TryGetString(wObj, "displayPlace");
                    string tempStr = TryGetString(wObj, "temp");
                    string src = TryGetString(wObj, "source");
                    if (string.IsNullOrEmpty(src)) src = "naver";
                    _lastWeatherSource = src;

                    object hObj = wObj.ContainsKey("hourly") ? wObj["hourly"] : null;
                    object wArrObj = wObj.ContainsKey("weekly") ? wObj["weekly"] : null;
                    int hCount = (hObj is ICollection) ? ((ICollection)hObj).Count : 0;
                    int wCount = (wArrObj is ICollection) ? ((ICollection)wArrObj).Count : 0;

                    bool placeChanged = !string.Equals(_app.Config.weather.place, place, StringComparison.Ordinal);
                    if (placeChanged)
                    {
                        _app.Config.weather.place = place;
                        _app.SaveConfig();
                        _app.Log("weather", "set_place_ok " + place);
                    }

                    string serialized = _json.Serialize(wObj);
                    _lastWeatherJson = serialized;
                    try { File.WriteAllText(_cachePath, serialized, new UTF8Encoding(false)); } catch { }

                    _app.Log("weather", "fetch_ok src=" + src + " place=" + place + " temp=" + tempStr + " hourly=" + hCount + " weekly=" + wCount);
                    if (!this.IsDisposed && this.IsHandleCreated)
                    {
                        this.BeginInvoke((MethodInvoker)delegate { PushStateSnapshot(); });
                    }
                    if (!isAuto && !isStartup)
                    {
                        bool en = (_app.Config.lang == "en");
                        string okMsg = placeChanged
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
                    string nextPlace = null;
                    lock (_pendingLock)
                    {
                        if (!string.IsNullOrEmpty(_pendingPlace))
                        {
                            nextPlace = _pendingPlace;
                            _pendingPlace = null;
                        }
                    }
                    if (nextPlace != null)
                    {
                        FetchWeatherAsync(nextPlace, false, true, false);
                    }
                }
            });
        }
    }
}
