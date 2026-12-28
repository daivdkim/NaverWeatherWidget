![NaverWeatherWidget 로고](assets/logo.png)

# NaverWeatherWidget
> WinForms와 Microsoft Edge WebView2로 만든 가볍고 깔끔한 Windows 데스크톱 날씨 위젯.

[English](README.md) | 한국어

NaverWeatherWidget은 현재 날씨, 시간별 기온 곡선, 미세먼지·초미세먼지·자외선·일출/일몰 배지, 10일 주간예보를 바탕화면에 깔끔하게 띄워주는 경량 위젯입니다. **한국(네이버 날씨·공식 기상청)**과 **해외 전 세계 도시(Open-Meteo)**를 지원하며, 영/한 언어 및 `°C`/`°F` 온도 단위 전환, 시스템 트레이 제어, 화면 가장자리 자석 스냅 기능을 제공합니다.

<table>
  <tr>
    <td align="center"><img src="docs/screenshot.png" alt="NaverWeatherWidget 한국어 모드 (네이버 날씨)" width="380" /><br /><sub>한국어 · 네이버 날씨 · °C</sub></td>
    <td align="center"><img src="docs/screenshot-en.png" alt="NaverWeatherWidget 글로벌 모드 (Open-Meteo)" width="380" /><br /><sub>English · Open-Meteo · °F</sub></td>
  </tr>
</table>

## 설치 및 시작하기 (Installing / Getting started)

[GitHub Releases](https://github.com/daivdkim/NaverWeatherWidget/releases)에서 최신 버전을 다운로드하세요.

### 방법 1: Windows 설치 파일 (`setup.exe`, 권장)

`NaverWeatherWidget-v1.2.1-setup.exe`를 받아 실행합니다.

- 관리자 권한 없이 현재 사용자 폴더(`%LOCALAPPDATA%\Programs\NaverWeatherWidget`)에 설치됩니다.
- 시작 메뉴 바로가기를 기본 생성하며, 바탕화면 바로가기 및 설치 후 바로 실행 옵션을 선택할 수 있습니다.
- **한국어/영어** 설치 화면을 지원하고, WebView2 런타임이 없으면 공식 다운로드 페이지를 안내하며, 새 버전으로 덮어 설치해도 `bin\config.json`과 `userdata\`를 유지합니다.
- 삭제 시 설정 파일도 함께 지울지 물어보며, 기본값은 **아니요(남기기)**입니다.

> [!NOTE]
> 공개 배포 파일에는 코드 서명이 없으므로 실행 시 **Windows Defender SmartScreen** 경고("Windows의 PC 보호")가 뜰 수 있습니다. **추가 정보** → **실행**을 눌러 계속 진행하세요.

### 방법 2: 포터블 ZIP

`NaverWeatherWidget-v1.2.1-win-x64.zip`을 받아 원하는 폴더에 압축을 푼 뒤 `launch.cmd`(또는 `bin\NaverWeatherWidget.exe`)를 실행하세요.

```powershell
Expand-Archive .\NaverWeatherWidget-v1.2.1-win-x64.zip -DestinationPath .\NaverWeatherWidget
cd .\NaverWeatherWidget
.\launch.cmd
```

- **ZIP 버전 업데이트**: 트레이 메뉴에서 실행 중인 위젯을 먼저 종료한 뒤, 새 ZIP을 기존에 쓰던 폴더에 덮어씌워 압축을 풀면 `bin\config.json`과 `userdata\`가 유지됩니다.
- **ZIP에서 설치용(`setup.exe`)으로 옮기기**: 위젯을 종료한 뒤 `setup.exe`로 설치하고(마지막에 실행됐으면 다시 종료), 기존 ZIP 폴더의 `bin\config.json`을 `%LOCALAPPDATA%\Programs\NaverWeatherWidget\bin\config.json`으로 복사하세요(필요하면 `userdata\` 폴더도 함께 복사).

실행하면 주 모니터 우측 하단 근처에 위젯이 나타나고 시스템 트레이 아이콘이 등록되며, 기본 지역(`Seoul`, 최초 설치 시 영어 기본값)의 날씨를 불러옵니다. 좌측 상단 지역명을 클릭하면 국내 시·구·동이나 해외 도시를 검색할 수 있으며, 자동완성 드롭다운(최대 5개, 주·국가 표시) 또는 `Portland, ME`·`London, CA`처럼 쉼표를 붙인 검색으로 동명이인 도시도 정확하게 선택할 수 있습니다.

### 초기 설정 (Initial Configuration)

- **운영체제**: Windows 10 또는 Windows 11 (x64)
- **런타임**: .NET Framework 4.x (Windows 기본 내장) 및 [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/en-us/microsoft-edge/webview2/) (Windows 11 및 대부분의 Windows 10 환경에 기본 포함)
- **최초 실행 기본값**: `bin\config.json`과 `bin\weather_cache.json`이 자동 생성되며 별도의 API 키나 로그인 설정은 필요 없습니다.
  - OS 언어와 무관하게 최초 실행 기본값은 **영어(`lang: "en"`)**, 지역 **`"Seoul"`**입니다(`⋮` 메뉴 또는 트레이에서 한국어로 즉시 전환 가능).
  - 온도 단위는 미국 지역 Windows에서 **`"f"`**, 그 외 지역에서는 **`"c"`**로 시작합니다.
- **자동 실행**: 트레이 아이콘 우클릭 메뉴의 **Windows 시작 시 자동 실행** 항목으로 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` 등록/해제를 전환할 수 있습니다.

## 개발 (Developing)

저장소를 클론하고 WebView2 SDK DLL을 내려받습니다:

```powershell
git clone https://github.com/daivdkim/NaverWeatherWidget.git
cd NaverWeatherWidget
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\setup-deps.ps1
```

`setup-deps.ps1`은 NuGet에서 `Microsoft.Web.WebView2` (`1.0.4402.50`) 패키지를 임시 폴더에 내려받은 뒤 `Microsoft.Web.WebView2.Core.dll`, `Microsoft.Web.WebView2.WinForms.dll`, `WebView2Loader.dll`을 `bin\`에 복사하고 임시 파일을 삭제합니다.

개발 시 참고 사항:
- Windows 기본 .NET Framework 4.0 `csc.exe`로 빌드하므로 **`src\*.cs` 코드는 반드시 C# 5 문법만 사용**해야 합니다 (`?.`, `$""`, expression-bodied 멤버, `nameof()` 사용 금지).
- 실행 시 `--devtools` 인자(`bin\NaverWeatherWidget.exe --devtools`)를 넘기면 WebView2 개발자 도구를 활성화할 수 있습니다.
- `www\weather\`(`index.html`, `style.css`, `app.js`)만 수정한 경우 재빌드 없이 위젯만 재시작하면 즉시 반영됩니다.

### 빌드 (Building)

저장소 루트에서 `build.cmd`를 실행합니다:

```cmd
build.cmd
```

`bin\`에 WebView2 DLL 3종 중 하나라도 없으면 `scripts\setup-deps.ps1`을 자동으로 먼저 실행한 뒤, `assets\app.ico`를 `bin\app.ico`로 복사하고 `src\Program.cs`, `src\SnapWidgetForm.cs`, `src\WeatherForm.cs`를 x64 최적화 옵션으로 `bin\NaverWeatherWidget.exe`에 컴파일합니다.

### 배포 / 패키징 (Deploying / Publishing)

개인 설정, 로그, WebView2 프로필이 제외된 깨끗한 설치 파일(`setup.exe`)과 포터블 `.zip`을 만들려면 아래 스크립트를 실행합니다:

**Windows 설치 파일 ([Inno Setup 6](https://jrsoftware.org/isinfo.php) 필요):**
```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\package-installer.ps1
```

`bin\NaverWeatherWidget.exe` 파일 버전에서 버전을 자동으로 읽어(없으면 `build.cmd` 실행), 포함 파일 목록을 검증한 뒤 `installer\WeatherWidget.iss`로 `dist\NaverWeatherWidget-v1.2.1-setup.exe`를 만들고 SHA-256 해시를 출력합니다.

**포터블 ZIP:**
```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\package-release.ps1 -Version 1.2.1
```

실행 파일이 없으면 `build.cmd`를 먼저 호출하고, `dist\NaverWeatherWidget-v1.2.1-win-x64.zip`을 생성합니다. 두 파일을 GitHub Releases에 첨부하면 됩니다.

## 주요 기능 (Features)

* **현재 날씨 카드**: 현재 기온, 어제 대비 기온 차, 체감온도, 습도, 풍향/풍속 및 자체 제작 27종 스위스 플랫(Swiss Flat) SVG 날씨 아이콘 제공.
* **상태 배지**: 미세먼지(PM10), 초미세먼지(PM2.5), 자외선(UV), 일출/일몰 색상 구분 배지.
* **시간별 예보**: SVG 기온 곡선, 날짜 전환 색상 표시, 마우스 휠 가로 스크롤 및 창 크기 조절 시 자동 정렬.
* **10일 주간예보**: 오전/오후 강수확률·아이콘과 두 자리 영하 기온까지 정렬되는 2열 레이아웃.
* **날씨 소스 3종 지원 (국내 + 공식 기상청 + 해외)**: `자동` 모드에서는 한글 지역명과 영문 한국 도시명(`"Seoul"`, `"Busan"`, `"Jeju"` 등)을 **네이버 날씨 → 기상청 → Open-Meteo** 순서로 자동 조회하고, 해외 도시명이나 국내 결과가 없는 지역은 [Open-Meteo](https://open-meteo.com/)로 전환합니다. `⋮` 메뉴나 트레이에서 **네이버**, **기상청(`www.weather.go.kr`, 한국 지역 전용, API 키 불필요)**, **Open-Meteo**를 직접 선택할 수도 있습니다.
* **해외 도시 자동완성 & 동명이인 구분**: 지역 변경 팝업에서 최대 5개 검색 후보(도시·주/지역·국가 코드 배지, `↑`/`↓`/`Enter` 키보드 선택)를 제공하며, `Portland, ME`·`London, CA`·`London, UK` 같은 쉼표 필터링과 선택 좌표 저장으로 동일 이름 도시를 정확히 유지합니다.
* **°C / °F 온도 단위 전환**: 재조회 없이 섭씨·화씨를 즉시 전환합니다(어제 대비 기온 차, 체감온도, 시간별·주간 예보 모두 반영).
* **한/영 전환**: `⋮` 메뉴 또는 트레이에서 즉시 전환. 영어 모드에서는 날씨 상태·풍향·항목명 번역과 한글 지역명 로마자 변환을 지원합니다.
* **안전한 지역 변경 및 요청 보호**: 파싱 성공 전에는 기존 지역을 덮어쓰지 않고, 연속 입력은 큐로 처리합니다. 쿠키 세션을 유지하며 자동 갱신 10분 / 포커스 쿨다운 5분으로 차단 위험을 낮췄습니다.
* **테두리 없는 둥근 카드 & 자석 스냅**: 화면 작업 영역 가장자리와 인접 위젯 창에 스냅되며, `Ctrl` 또는 `Shift`를 누른 채 드래그하면 스냅을 일시 해제합니다.
* **시스템 트레이 & 컴팩트 리니어 설정 메뉴**: 위젯 `⋮` 메뉴에 Linear 스타일 드롭다운(`날씨 소스`, `온도 단위`, `언어`), `항상 위에 고정` 토글 스위치, 하단 푸터(`Open-Meteo.com ↗` 출처 링크 및 `숨기기` 버튼)를 제공합니다. 시스템 트레이 메뉴에서 표시/숨김, Windows 시작 시 자동 실행, 위치 초기화 프리셋(우측 하단, 우측 상단, 화면 중앙)을 제어할 수 있습니다.
* **가벼운 새 버전 업데이트 알림**: 6시간 주기 타이머(24시간 쿨다운)로 GitHub Releases 최신 태그를 확인(API 키·레이트 리밋 없음)하고, 찾은 새 버전을 설정에 저장해 재실행해도 `⋮` 배지·배너가 유지되도록 합니다. 팝업창은 버전당 한 번만 자동 표시하며 `건너뛰기`와 `⋮`·트레이 수동 확인을 지원합니다.

## 설정 (Configuration)

위젯의 위치·크기·옵션을 변경하면 `bin\config.json`에 자동 저장됩니다.

#### `lang`
Type: `String` (`"en"` | `"ko"`)  
Default: `"en"`

위젯과 시스템 트레이 메뉴의 언어를 지정합니다. `"en"`으로 설정하면 한글 지역명도 로마자로 표시됩니다.

#### `provider`
Type: `String` (`"auto"` | `"naver"` | `"kma"` | `"openmeteo"`)  
Default: `"auto"`

날씨 데이터 소스를 선택합니다:
- `"auto"`: 한글 지역명과 영문 한국 도시명(`"Seoul"`, `"Busan"`, `"Jeju"` 등)은 **네이버 날씨 → 기상청 → Open-Meteo** 순서로 조회합니다. 그 외 해외 도시명은 Open-Meteo로 바로 조회합니다.
- `"naver"`: 네이버 날씨만 사용합니다.
- `"kma"`: 공식 기상청 날씨누리(`www.weather.go.kr`)를 사용합니다 (한국 지역 전용, API 키 불필요, 1시간 예보 XML + 10일 예보 + 대기질).
- `"openmeteo"`: 전 세계 Open-Meteo API만 사용합니다.

#### `unit`
Type: `String` (`"c"` | `"f"`)  
Default: 미국 지역 Windows `"f"`, 그 외 `"c"`

표시 온도 단위(`°C` 또는 `°F`)를 지정합니다.

#### `weather.place`
Type: `String`  
Default: `"Seoul"`

검색할 지역명입니다 (국내 `"서울"`, `"강남구"`, `"부산"` 또는 해외 `"New York"`, `"Portland, ME"`, `"London, CA"`, `"Tokyo"`, `"뉴욕"` 등).

#### `weather.hasCoords`, `weather.lat`, `weather.lon`, `weather.displayName`
Type: `Boolean`, `Number`, `Number`, `String`  
Default: `false`, `0`, `0`, `""`

Open-Meteo 자동완성 드롭다운에서 **사용자가 도시를 직접 선택했을 때만** 자동으로 저장되는 좌표 고정 필드입니다. 임시 폴백으로 인해 국내 지역이 Open-Meteo에 영구 고정되는 것을 방지하면서, 동명이인 도시(`Portland, ME` vs `Portland, OR` 등)를 정확히 유지합니다. 네이버 날씨 지역으로 전환하거나 일반 텍스트로 검색하면 자동으로 초기화됩니다.

#### `weather.x`, `weather.y`, `weather.w`, `weather.h`
Type: `Number`  
Default: 주 모니터 작업 영역 우측 하단, `540 × 605`

창 위치와 크기(px)입니다. 최소 크기는 `420 × 440`입니다.

#### `weather.topMost`
Type: `Boolean`  
Default: `false`

`true`이면 위젯을 항상 다른 일반 창 위에 고정합니다.

#### `weather.visible`
Type: `Boolean`  
Default: `true`

앱 시작 시 위젯 창 표시 여부입니다.

#### `availableUpdateVersion`, `promptedUpdateVersion`, `skippedUpdateVersion`, `lastUpdateCheckUtc`
Type: `String`, `String`, `String`, `String`  
Default: `""`, `""`, `""`, `""`

업데이트 알림이 자동으로 관리하는 선택 필드입니다. `availableUpdateVersion`은 찾은 새 버전 태그를 재실행 후에도 유지해 `⋮` 배지·배너를 표시하며(업데이트 후 자동 삭제), `promptedUpdateVersion`은 팝업을 버전당 한 번만 자동 표시하도록 기록합니다. `skippedUpdateVersion`은 **건너뛰기**를 누른 태그, `lastUpdateCheckUtc`는 마지막으로 정상 확인된 시각(6시간 타이머 + 24시간 쿨다운)을 저장합니다.

`bin\config.json` 예시:
```json
{
  "lang": "ko",
  "provider": "auto",
  "unit": "c",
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

## 기여하기 (Contributing)

기여를 원하시면 저장소를 포크(Fork)하고 기능 브랜치에서 작업한 뒤 Pull Request를 보내주세요.

- `src\` 아래 C# 코드는 **C# 5 문법**(`.NET Framework 4.0 csc.exe` 호환)을 유지해 주세요.
- `bin\`, `userdata\`, `dist\`, `config.json`, 로그 파일 등 런타임 산출물은 커밋하지 말아 주세요.
- 새 아이콘이나 서드파티 자산을 추가할 경우 라이선스를 확인하고 `THIRD_PARTY_NOTICES.md`에 반영해 주세요.

## 링크 (Links)

- 저장소: https://github.com/daivdkim/NaverWeatherWidget
- 이슈 트래커: https://github.com/daivdkim/NaverWeatherWidget/issues
- 릴리스: https://github.com/daivdkim/NaverWeatherWidget/releases
- Microsoft Edge WebView2 Runtime: https://developer.microsoft.com/en-us/microsoft-edge/webview2/
- Open-Meteo (전 세계 날씨·대기질 데이터): https://open-meteo.com/
- 기상청 날씨누리 (공식 한국 날씨 데이터): https://www.weather.go.kr/

## 면책 조항 (Disclaimer)

NaverWeatherWidget은 개인 및 학습 목적으로 제작된 **비공식 독립 프로젝트**이며, 네이버(NAVER Corp.) 및 대한민국 기상청(KMA)과 무관합니다. 네이버 날씨와 기상청 데이터는 공개 웹페이지 및 RSS에서 조회하므로 구조 변경이나 요청 제한에 따라 일시적으로 동작이 중단될 수 있습니다. 해외 날씨·지오코딩·대기질 데이터는 [Open-Meteo.com](https://open-meteo.com/)에서 [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) 라이선스로 제공합니다.

## 라이선스 (Licensing)

이 프로젝트의 코드와 자체 제작 아트워크는 MIT 라이선스를 따릅니다. 자세한 내용은 [LICENSE](LICENSE)를 참고하시고, 서드파티 구성 요소 고지는 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)를 확인하세요.
