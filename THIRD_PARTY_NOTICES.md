# Third-Party Notices

This project uses or distributes the following third-party components and original assets.

## Microsoft Edge WebView2 SDK

- **Package**: `Microsoft.Web.WebView2` (`1.0.4402.50`)
- **Source**: https://www.nuget.org/packages/Microsoft.Web.WebView2/
- **Files (downloaded by `scripts/setup-deps.ps1` and included in release archives)**:
  - `Microsoft.Web.WebView2.Core.dll`
  - `Microsoft.Web.WebView2.WinForms.dll`
  - `WebView2Loader.dll`
- **License**: Microsoft Edge WebView2 SDK License (BSD-style redistribution terms provided inside the NuGet package `LICENSE.txt` and at https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.4402.50/License)
- **Copyright**: Copyright (c) Microsoft Corporation. All rights reserved.

## Open-Meteo Weather & Air Quality APIs

- **Service**: [Open-Meteo](https://open-meteo.com/) (used for global cities and automatic fallback when Naver Weather results are unavailable)
- **Endpoints**:
  - Geocoding API: `https://geocoding-api.open-meteo.com/`
  - Weather Forecast API: `https://api.open-meteo.com/`
  - Air Quality API: `https://air-quality-api.open-meteo.com/`
- **License**: Weather data provided by Open-Meteo.com under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/).

## Korea Meteorological Administration (KMA)

- **Service**: [KMA Weather Nuri](https://www.weather.go.kr/) (optional Korean weather source `provider: "kma"`)
- **Endpoints**: Public village-search, current-weather, 1-hour XML forecast RSS, and 10-day forecast endpoints on `https://www.weather.go.kr/`.
- **Notice**: Unofficial client integration for personal and educational use; not affiliated with or endorsed by KMA.

## Project Artwork & Weather Icons

- **Files**:
  - `assets/app.ico`
  - `assets/logo.png`
  - `www/weather/assets/icons/*.svg`
- **License**: Original artwork created for NaverWeatherWidget and released under the [MIT License](LICENSE).
