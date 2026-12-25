![NaverWeatherWidget logo](assets/logo.png)

# NaverWeatherWidget
> A lightweight, borderless Windows desktop weather widget built with WinForms and Microsoft Edge WebView2.

English | [한국어](README.ko.md)

NaverWeatherWidget displays current weather conditions, hourly temperature trends, air quality/UV/sunrise-sunset badges, and a 10-day weekly forecast right on your Windows desktop. It stays out of the way in the system tray, snaps magnetically to screen edges, and switches cleanly between Korean and English (including Hangul place-name romanization).

![NaverWeatherWidget screenshot](docs/screenshot.png)

## Installing / Getting started

Download the latest portable archive from [GitHub Releases](https://github.com/daivdkim/NaverWeatherWidget/releases), extract it to any folder, and run `launch.cmd` (or `bin\NaverWeatherWidget.exe`).

```powershell
Expand-Archive .\NaverWeatherWidget-v1.0.0-win-x64.zip -DestinationPath .\NaverWeatherWidget
cd .\NaverWeatherWidget
.\launch.cmd
```

On launch, the widget appears near the bottom-right corner of your primary monitor, adds an icon to the Windows system tray, and fetches weather for Seoul (`서울`). Click the location name at the top-left to switch to any Korean district, city, or neighborhood.

### Initial Configuration

- **Operating System**: Windows 10 or Windows 11 (x64)
- **Runtime**: .NET Framework 4.x (preinstalled on Windows 10/11) and [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/en-us/microsoft-edge/webview2/) (preinstalled on Windows 11 and most Windows 10 systems)
- **First launch**: `bin\config.json` and `bin\weather_cache.json` are generated automatically. No API keys or login credentials are required.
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

To produce a clean, distributable release archive without personal configuration, logs, or WebView2 profile data:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\package-release.ps1 -Version 1.0.0
```

This builds `bin\NaverWeatherWidget.exe` if missing and creates `dist\NaverWeatherWidget-v1.0.0-win-x64.zip` containing the executable, WebView2 DLLs, `www\`, `assets\app.ico`, `launch.cmd`, `LICENSE`, `THIRD_PARTY_NOTICES.md`, and README files. Upload this zip as a GitHub Release asset.

## Features

* **Current weather hero**: Temperature, comparison against yesterday, feels-like temperature, humidity, wind direction and speed, and crisp original SVG icons.
* **Status badges**: Color-coded PM10, PM2.5, UV index, and sunrise/sunset pills.
* **Scrollable hourly forecast**: SVG temperature curve with color-coded day transitions, mouse-wheel scrolling, and automatic horizontal alignment on resize.
* **10-day weekly forecast**: Compact 2-column layout with AM/PM precipitation probabilities, icons, and aligned low/high temperatures.
* **Korean / English toggle**: Switch instantly from the `⋮` menu or tray icon; English mode translates conditions, wind directions, labels, and romanizes Hangul place names.
* **Safe location switching & rate-limit friendly refresh**: Keeps the previous valid location until parsing succeeds, queues rapid location changes, maintains session cookies, and refreshes automatically every 10 minutes (5-minute focus cooldown).
* **Borderless rounded card & magnetic snapping**: Draggable, resizable window that snaps to screen working-area edges and sibling widget windows (hold `Ctrl` or `Shift` to bypass snapping).
* **System tray integration**: Show/hide toggle, Always on Top, Start with Windows, language switch, and screen-relative position presets (Bottom Right, Top Right, Center Screen).

## Configuration

Settings are stored automatically in `bin\config.json` when you move, resize, or change options in the widget.

#### `lang`
Type: `String` (`"ko"` | `"en"`)  
Default: `"ko"`

Controls the UI language for both the widget and the system tray menu. Setting `"en"` also romanizes Korean place names.

#### `weather.place`
Type: `String`  
Default: `"서울"`

Location query sent to Naver Weather (for example `"서울"`, `"강남구"`, or `"부산"`).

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

Example `bin\config.json`:
```json
{
  "lang": "ko",
  "weather": {
    "place": "서울",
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

## Disclaimer

NaverWeatherWidget is an unofficial, independent desktop widget created for personal and educational use. It is **not** affiliated with, endorsed by, or sponsored by NAVER Corp. Weather data is retrieved by parsing public Naver search result pages, so upstream HTML changes or rate limits may temporarily affect availability.

## Licensing

The code and original artwork in this project are licensed under the MIT License. See [LICENSE](LICENSE) for full details and [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) for third-party component notices.
