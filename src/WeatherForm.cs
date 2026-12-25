using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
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
            if (string.IsNullOrEmpty(cfg.place)) cfg.place = "서울";

            this.Text = "NaverWeather WebView2";
            this.Bounds = new Rectangle(cfg.x, cfg.y, Math.Max(420, cfg.w), Math.Max(440, cfg.h));
            this.MinimumSize = new Size(420, 440);
            this.TopMost = cfg.topMost;

            InitWebViewControl();
            _app.Log("weather", "init x=" + this.Left + " y=" + this.Top + " w=" + this.Width + " h=" + this.Height + " place=" + cfg.place + " topMost=" + this.TopMost + " lang=" + _app.Config.lang);

            this.Load += OnWidgetLoad;
        }

        public void OnLanguageChanged()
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
                    if (p.Length > 0 && p.Length <= 40)
                    {
                        _app.Log("weather", "set_place_req " + p);
                        FetchWeatherAsync(p, false, true, false);
                    }
                }
                else if (type == "openNaver")
                {
                    try
                    {
                        string url = "https://search.naver.com/search.naver?where=nexearch&query=" + Uri.EscapeDataString(_app.Config.weather.place + " 날씨");
                        ProcessStartInfo psi = new ProcessStartInfo(url);
                        psi.UseShellExecute = true;
                        Process.Start(psi);
                    }
                    catch (Exception ex)
                    {
                        _app.Log("weather", "error open_naver: " + ex.Message);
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

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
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
                        if (!isAuto) PostToast(_app.Config.lang == "en" ? ("Weather not found (" + place + ")") : ("날씨 정보를 찾지 못했어요 (" + place + ")"), true);
                        return;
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
                            if (!int.TryParse(hm.Groups[3].Value, out tv)) continue;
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
                        if (!isAuto) PostToast(_app.Config.lang == "en" ? "Failed to read temperature" : "기온 정보를 읽지 못했어요", true);
                        return;
                    }

                    string displayPlace = MatchGroup(html, @"<h2 class=""title"">([^<]+)</h2>", 1);
                    if (string.IsNullOrEmpty(displayPlace)) displayPlace = place;

                    Dictionary<string, object> wObj = new Dictionary<string, object>();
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

                    _app.Log("weather", "fetch_ok place=" + place + " temp=" + temp + " hourly=" + hourly.Count + " weekly=" + weekly.Count);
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
