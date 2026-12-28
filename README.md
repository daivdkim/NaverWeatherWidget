![NaverWeatherWidget logo](assets/logo.png)

# NaverWeatherWidget
> A lightweight, borderless Windows desktop weather widget built with WinForms and Microsoft Edge WebView2.

English | [한국어](README.ko.md)

NaverWeatherWidget displays current weather conditions, hourly temperature trends, air quality/UV/sunrise-sunset badges, and a 10-day weekly forecast right on your Windows desktop. It supports both **Korea (Naver Weather & official KMA)** and **worldwide cities (Open-Meteo)** with automatic routing, switches cleanly between English/Korean and `°C`/`°F`, stays out of the way in the system tray, and snaps magnetically to screen edges.

<table>
  <tr>
    <td align="center"><img src="docs/screenshot.png" alt="NaverWeatherWidget Korean mode (Naver Weather)" width="380" /><br /><sub>Korean · Naver Weather · °C</sub></td>
    <td align="center"><img src="docs/screenshot-en.png" alt="NaverWeatherWidget Global mode (Open-Meteo)" width="380" /><br /><sub>English · Open-Meteo · °F</sub></td>
  </tr>
</table>

## Installing / Getting started

Download the latest release from [GitHub Releases](https://github.com/daivdkim/NaverWeatherWidget/releases).

### Option 1: Windows Installer (`setup.exe`, recommended)

Download `NaverWeatherWidget-v1.2.1-setup.exe` and run it.

- Installs per-user under `%LOCALAPPDATA%\Programs\NaverWeatherWidget` (no administrator privileges required).
- Creates a Start Menu shortcut by default, with optional Desktop shortcut and launch-after-install checkboxes.
- Supports **English** and **Korean**, checks for Microsoft Edge WebView2 Runtime, and keeps `bin\config.json` and `userdata\` intact when upgrading.
- On uninstall, you are asked whether to delete saved settings (**No / keep** is the default).

> [!NOTE]
> Release binaries are not code-signed, so **Windows Defender SmartScreen** may show a warning ("Windows protected your PC"). Click **More info** → **Run anyway** to continue.

### Option 2: Portable ZIP

Download `NaverWeatherWidget-v1.2.1-win-x64.zip`, extract it to any folder, and run `launch.cmd` (or `bin\NaverWeatherWidget.exe`).

```powershell
Expand-Archive .\NaverWeatherWidget-v1.2.1-win-x64.zip -DestinationPath .\NaverWeatherWidget
cd .\NaverWeatherWidget
.\launch.cmd
```

- **Updating the portable ZIP**: Quit the running widget first (from the system tray menu), then extract and overwrite the new ZIP into your existing folder so `bin\config.json` and `userdata\` are preserved.
- **Migrating from ZIP to `setup.exe`**: Quit the widget, install `setup.exe` (close it if launched at the end), then copy your old `bin\config.json` to `%LOCALAPPDATA%\Programs\NaverWeatherWidget\bin\config.json` (you can also copy `userdata\` if you want to keep browser profile data).

On launch, the widget appears near the bottom-right corner of your primary monitor, adds an icon to the Windows system tray, and fetches weather for `Seoul` in English by default. Click the location name at the top-left to search and switch to any Korean district or global city—an autocomplete dropdown lists up to 5 matching cities with state/region and country, and comma disambiguation (e.g., `Portland, ME`, `London, CA`) works when pressing `Enter` directly.

### Initial Configuration

- **Operating System**: Windows 10 or Windows 11 (x64)
- **Runtime**: .NET Framework 4.x (preinstalled on Windows 10/11) and [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/en-us/microsoft-edge/webview2/) (preinstalled on Windows 11 and most Windows 10 systems)
- **First launch & defaults**: `bin\config.json` and `bin\weather_cache.json` are generated automatically with no API keys or login credentials required.
  - Default language is **English (`lang: "en"`)** and default location is **`"Seoul"`** regardless of Windows OS language (switchable anytime to Korean via the `⋮` menu or tray).
  - Default temperature unit is **`"f"`** on US-region Windows, otherwise **`"c"`**.
- **Auto-start**: Right-click the tray icon and toggle **Start with Windows** to register or remove the `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` entry.

## Developing

Clone the repository and fetch the WebView2 SDK assemblies:

```powershell
git clone https://github.com/daivdkim/NaverWeatherWidget.git
cd NaverWeatherWidget
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\setup-deps.ps1
```

`setup-deps.ps1` downloads `Microsoft.Web.WebView2` (`1.0.4402.50`) from NuGet into a temporary folder, extracts `Microsoft.Web.WebView2.Core.dll`, `Microsoft.Web.WebView2.WinForms.dll`, and `WebView2Loader.dll` into `bin\`, and cleans up temporary files.

Notes for developers:
- The project compiles with the built-in .NET Framework 4.0 `csc.exe`, so **C# source files (`src\*.cs`) must stay compatible with C# 5** (avoid `?.`, string interpolation `$""`, expression-bodied members, and `nameof()`).
- Pass `--devtools` on the command line (e.g., `bin\NaverWeatherWidget.exe --devtools`) to enable WebView2 DevTools.
- When editing only frontend files under `www\weather\` (`index.html`, `style.css`, `app.js`), restart the widget—no rebuild is needed.

### Building

Run `build.cmd` from the repository root:

```cmd
build.cmd
```

If any of the three WebView2 DLLs is missing from `bin\`, `build.cmd` automatically runs `scripts\setup-deps.ps1` first. It then copies `assets\app.ico` to `bin\app.ico` and compiles `src\Program.cs`, `src\SnapWidgetForm.cs`, and `src\WeatherForm.cs` into `bin\NaverWeatherWidget.exe` (x64, optimized).

### Deploying / Publishing

To produce a clean, distributable Windows installer (`setup.exe`) and portable archive without personal configuration, logs, or WebView2 profile data:

**Windows Installer (requires [Inno Setup 6](https://jrsoftware.org/isinfo.php)):**
```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\package-installer.ps1
```

This reads the version directly from `bin\NaverWeatherWidget.exe` (building it if missing), audits the staged files, compiles `installer\WeatherWidget.iss`, creates `dist\NaverWeatherWidget-v1.2.1-setup.exe`, and prints its SHA-256 hash.

**Portable ZIP:**
```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\package-release.ps1 -Version 1.2.1
```

This builds `bin\NaverWeatherWidget.exe` if missing and creates `dist\NaverWeatherWidget-v1.2.1-win-x64.zip` containing the executable, WebView2 DLLs, `www\`, `assets\app.ico`, `launch.cmd`, `LICENSE`, `THIRD_PARTY_NOTICES.md`, and README files. Upload both assets to GitHub Releases.

## Features

* **Current weather hero**: Temperature, comparison against yesterday, feels-like temperature, humidity, wind direction and speed, and 27 original Swiss Flat SVG weather icons.
* **Status badges**: Color-coded PM10, PM2.5, UV index, and sunrise/sunset pills.
* **Scrollable hourly forecast**: SVG temperature curve with color-coded day transitions, mouse-wheel scrolling, and automatic horizontal alignment on resize.
* **10-day weekly forecast**: Compact 2-column layout with AM/PM precipitation probabilities, icons, and aligned low/high temperatures.
* **3 weather providers (Korea + Global)**: `Auto` routes Korean locations (including mapped English names like `"Seoul"`, `"Busan"`, `"Jeju"`) through **Naver Weather → KMA → Open-Meteo**, and routes global cities (or overseas Hangul names) to [Open-Meteo](https://open-meteo.com/). You can also pick **Naver**, **KMA** (official Korea Meteorological Administration `www.weather.go.kr`, South Korea only, no API key required), or **Open-Meteo** directly from the `⋮` menu or tray.
* **Global city autocomplete & disambiguation**: The Change Location popover offers a live dropdown (up to 5 candidates with state/region and country badge, keyboard `↑`/`↓`/`Enter` support), smart comma filtering (`Portland, ME`, `London, CA`, `London, UK`), and saved coordinates so duplicate city names stay pinned across refreshes.
* **°C / °F temperature unit toggle**: Switch between Celsius and Fahrenheit instantly without re-fetching data (including temperature difference vs. yesterday and feels-like values).
* **Korean / English toggle**: Switch instantly from the `⋮` menu or tray icon; English mode translates conditions, wind directions, labels, and romanizes Hangul place names.
* **Safe location switching & rate-limit friendly refresh**: Keeps the previous valid location until parsing succeeds, queues rapid location changes, maintains session cookies, and refreshes automatically every 10 minutes (5-minute focus cooldown).
* **Borderless rounded card & magnetic snapping**: Draggable, resizable window that snaps to screen working-area edges and sibling widget windows (hold `Ctrl` or `Shift` to bypass snapping).
* **System tray integration & compact Linear settings menu**: The `⋮` menu uses crisp Linear-style dropdown selects (`Weather source`, `Temperature unit`, `Language`), an `Always on top` toggle switch, and a footer with an `Open-Meteo.com ↗` attribution link and `Hide` action. The tray menu adds show/hide, `Start with Windows`, and screen-relative position reset presets (Bottom Right, Top Right, Center Screen).
* **Lightweight update notifications**: Checks the latest GitHub Releases redirect on a 6-hour timer with a 24-hour cooldown (no API key or rate limit), persists discovered updates across restarts for the `⋮` dot badge and banner, shows an in-widget update popup modal once per version with a `Skip` option, and supports manual checks from `⋮` or the system tray.

## Configuration

Settings are stored automatically in `bin\config.json` when you move, resize, or change options in the widget.

#### `lang`
Type: `String` (`"en"` | `"ko"`)  
Default: `"en"`

Controls the UI language for both the widget and the system tray menu. Setting `"en"` also romanizes Korean place names.

#### `provider`
Type: `String` (`"auto"` | `"naver"` | `"kma"` | `"openmeteo"`)  
Default: `"auto"`

Selects the weather data source:
- `"auto"`: For Korean queries (Hangul or mapped English names like `"Seoul"`, `"Busan"`, `"Jeju"`), tries **Naver Weather → KMA → Open-Meteo** in order; routes non-Korean global cities directly to Open-Meteo (e.g., `"New York"`, `"London"`, `"Tokyo"`).
- `"naver"`: Forces Naver Weather.
- `"kma"`: Forces the official Korea Meteorological Administration (`www.weather.go.kr`) forecast (South Korea only, 1-hour XML + 10-day forecast + current AQ, no API key required).
- `"openmeteo"`: Forces Open-Meteo worldwide.

#### `unit`
Type: `String` (`"c"` | `"f"`)  
Default: `"f"` on US-region Windows, `"c"` otherwise

Controls the displayed temperature unit (`°C` or `°F`).

#### `weather.place`
Type: `String`  
Default: `"Seoul"`

Location query (Korean districts such as `"서울"` / `"강남구"` / `"부산"`, or global cities such as `"New York"` / `"Portland, ME"` / `"London, CA"` / `"Tokyo"` / `"뉴욕"`).

#### `weather.hasCoords`, `weather.lat`, `weather.lon`, `weather.displayName`
Type: `Boolean`, `Number`, `Number`, `String`  
Default: `false`, `0`, `0`, `""`

Optional coordinate pinning managed automatically **only when you explicitly select an Open-Meteo city from the autocomplete dropdown**. Ensures duplicate city names (for example, `Portland, ME` vs. `Portland, OR`) remain exact across refreshes and restarts without locking Korean locations to Open-Meteo after a temporary fallback. Cleared automatically when switching to a Naver Weather location or submitting a plain-text search.

#### `weather.x`, `weather.y`, `weather.w`, `weather.h`
Type: `Number`  
Default: Bottom-right corner of the primary screen working area, `540 × 605`

Window position and size in pixels (minimum size: `420 × 440`).

#### `weather.topMost`
Type: `Boolean`  
Default: `false`

When `true`, keeps the widget window above other normal windows.

#### `weather.visible`
Type: `Boolean`  
Default: `true`

Controls whether the widget window is shown on startup.

#### `availableUpdateVersion`, `promptedUpdateVersion`, `skippedUpdateVersion`, `lastUpdateCheckUtc`
Type: `String`, `String`, `String`, `String`  
Default: `""`, `""`, `""`, `""`

Optional update-checker state managed automatically: `availableUpdateVersion` keeps a discovered newer tag across restarts so the `⋮` badge and banner stay visible (cleared after upgrading), `promptedUpdateVersion` ensures the popup modal opens automatically only once per version, `skippedUpdateVersion` stores a release tag dismissed with **Skip**, and `lastUpdateCheckUtc` records the last successful check timestamp (24-hour cooldown checked by a 6-hour timer).

Example `bin\config.json`:
```json
{
  "lang": "en",
  "provider": "auto",
  "unit": "f",
  "weather": {
    "place": "New York",
    "x": 1380,
    "y": 435,
    "w": 540,
    "h": 605,
    "topMost": false,
    "visible": true
  }
}
```

## Contributing

If you'd like to contribute, please fork the repository and use a feature branch. Pull requests are warmly welcome.

- Keep all C# code in `src\` compatible with **C# 5** (`.NET Framework 4.0 csc.exe`).
- Avoid committing runtime artifacts (`bin\`, `userdata\`, `dist\`, `config.json`, or logs).
- Keep any new icons or assets permissively licensed and update `THIRD_PARTY_NOTICES.md` if adding third-party code.

## Links

- Repository: https://github.com/daivdkim/NaverWeatherWidget
- Issue tracker: https://github.com/daivdkim/NaverWeatherWidget/issues
- Releases: https://github.com/daivdkim/NaverWeatherWidget/releases
- Microsoft Edge WebView2 Runtime: https://developer.microsoft.com/en-us/microsoft-edge/webview2/
- Open-Meteo (global weather & air quality data): https://open-meteo.com/
- Korea Meteorological Administration (KMA Weather Nuri): https://www.weather.go.kr/

## Disclaimer

NaverWeatherWidget is an unofficial, independent desktop widget created for personal and educational use. It is **not** affiliated with, endorsed by, or sponsored by NAVER Corp. or the Korea Meteorological Administration (KMA). Naver Weather and KMA data are retrieved from public web pages/RSS endpoints, so upstream structure changes or rate limits may temporarily affect availability. Global weather, geocoding, and air quality data are provided by [Open-Meteo.com](https://open-meteo.com/) under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/).

## Licensing

The code and original artwork in this project are licensed under the MIT License. See [LICENSE](LICENSE) for full details and [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) for third-party component notices.
