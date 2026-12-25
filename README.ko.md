![NaverWeatherWidget 로고](assets/logo.png)

# NaverWeatherWidget
> WinForms와 Microsoft Edge WebView2로 만든 가볍고 깔끔한 Windows 데스크톱 네이버 날씨 위젯.

[English](README.md) | 한국어

NaverWeatherWidget은 현재 날씨, 시간별 기온 곡선, 미세먼지·초미세먼지·자외선·일출/일몰 배지, 10일 주간예보를 바탕화면에 깔끔하게 띄워주는 경량 위젯입니다. 시스템 트레이에서 간편하게 제어할 수 있고, 화면 가장자리에 자석처럼 스냅되며, 한국어/영어 전환(한글 지역명 로마자 변환 포함)을 지원합니다.

![NaverWeatherWidget 스크린샷](docs/screenshot.png)

## 설치 및 시작하기 (Installing / Getting started)

[GitHub Releases](https://github.com/daivdkim/NaverWeatherWidget/releases)에서 최신 포터블 `.zip` 파일을 받아 원하는 폴더에 압축을 푼 뒤 `launch.cmd`(또는 `bin\NaverWeatherWidget.exe`)를 실행하세요.

```powershell
Expand-Archive .\NaverWeatherWidget-v1.0.0-win-x64.zip -DestinationPath .\NaverWeatherWidget
cd .\NaverWeatherWidget
.\launch.cmd
```

실행하면 주 모니터 우측 하단 근처에 위젯이 나타나고 시스템 트레이 아이콘이 등록되며, 기본 지역(`서울`)의 날씨를 불러옵니다. 좌측 상단 지역명을 클릭하면 원하는 시·구·동으로 바로 변경할 수 있습니다.

### 초기 설정 (Initial Configuration)

- **운영체제**: Windows 10 또는 Windows 11 (x64)
- **런타임**: .NET Framework 4.x (Windows 기본 내장) 및 [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/en-us/microsoft-edge/webview2/) (Windows 11 및 대부분의 Windows 10 환경에 기본 포함)
- **최초 실행**: `bin\config.json`과 `bin\weather_cache.json`이 자동 생성됩니다. 별도의 API 키나 로그인 설정은 필요 없습니다.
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

개인 설정, 로그, WebView2 프로필이 제외된 깨끗한 배포용 `.zip`을 만들려면 아래 스크립트를 실행합니다:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\package-release.ps1 -Version 1.0.0
```

실행 파일이 없으면 `build.cmd`를 먼저 호출하고, `dist\NaverWeatherWidget-v1.0.0-win-x64.zip`을 생성합니다. 이 파일을 GitHub Releases에 첨부하면 사용자가 빌드 없이 바로 실행할 수 있습니다.

## 주요 기능 (Features)

* **현재 날씨 카드**: 현재 기온, 어제 대비 기온 차, 체감온도, 습도, 풍향/풍속 및 자체 제작 SVG 날씨 아이콘 제공.
* **상태 배지**: 미세먼지(PM10), 초미세먼지(PM2.5), 자외선(UV), 일출/일몰 색상 구분 배지.
* **시간별 예보**: SVG 기온 곡선, 날짜 전환 색상 표시, 마우스 휠 가로 스크롤 및 창 크기 조절 시 자동 정렬.
* **10일 주간예보**: 오전/오후 강수확률·아이콘과 두 자리 영하 기온까지 정렬되는 2열 레이아웃.
* **한/영 전환**: `⋮` 메뉴 또는 트레이에서 즉시 전환. 영어 모드에서는 날씨 상태·풍향·항목명 번역과 한글 지역명 로마자 변환을 지원합니다.
* **안전한 지역 변경 및 요청 보호**: 파싱 성공 전에는 기존 지역을 덮어쓰지 않고, 연속 입력은 큐로 처리합니다. 쿠키 세션을 유지하며 자동 갱신 10분 / 포커스 쿨다운 5분으로 차단 위험을 낮췄습니다.
* **테두리 없는 둥근 카드 & 자석 스냅**: 화면 작업 영역 가장자리와 인접 위젯 창에 스냅되며, `Ctrl` 또는 `Shift`를 누른 채 드래그하면 스냅을 일시 해제합니다.
* **시스템 트레이 제어**: 표시/숨김, 항상 위에 고정, Windows 시작 시 자동 실행, 언어 전환, 화면 기준 위치 프리셋(우측 하단, 우측 상단, 화면 중앙).

## 설정 (Configuration)

위젯의 위치·크기·옵션을 변경하면 `bin\config.json`에 자동 저장됩니다.

#### `lang`
Type: `String` (`"ko"` | `"en"`)  
Default: `"ko"`

위젯과 시스템 트레이 메뉴의 언어를 지정합니다. `"en"`으로 설정하면 한글 지역명도 로마자로 표시됩니다.

#### `weather.place`
Type: `String`  
Default: `"서울"`

네이버 날씨 검색에 사용할 지역명입니다 (예: `"서울"`, `"강남구"`, `"부산"`).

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

`bin\config.json` 예시:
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

## 면책 조항 (Disclaimer)

NaverWeatherWidget은 개인 및 학습 목적으로 제작된 **비공식 독립 프로젝트**이며, 네이버(NAVER Corp.)와 무관합니다. 공개 검색 결과 HTML을 파싱하여 동작하므로 네이버 페이지 구조 변경이나 요청 제한에 따라 일시적으로 동작이 중단될 수 있습니다.

## 라이선스 (Licensing)

이 프로젝트의 코드와 자체 제작 아트워크는 MIT 라이선스를 따릅니다. 자세한 내용은 [LICENSE](LICENSE)를 참고하시고, 서드파티 구성 요소 고지는 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)를 확인하세요.
