(function () {
  "use strict";

  const wv = window.chrome && window.chrome.webview;
  function postHost(msg) {
    if (wv) wv.postMessage(msg);
  }

  // DOM refs
  const placeBtn = document.getElementById("placeBtn");
  const placeName = document.getElementById("placeName");
  const dragArea = document.getElementById("dragArea");
  const moreBtn = document.getElementById("moreBtn");
  const updateDot = document.getElementById("updateDot");
  const moreMenu = document.getElementById("moreMenu");
  const menuUpdateBanner = document.getElementById("menuUpdateBanner");
  const menuUpdateOpen = document.getElementById("menuUpdateOpen");
  const menuUpdateText = document.getElementById("menuUpdateText");
  const menuUpdateSkip = document.getElementById("menuUpdateSkip");
  const menuRefresh = document.getElementById("menuRefresh");
  const menuPlace = document.getElementById("menuPlace");
  const menuOpenNaver = document.getElementById("menuOpenNaver");
  const menuCheckUpdate = document.getElementById("menuCheckUpdate");
  const menuCheckUpdateLabel = document.getElementById("menuCheckUpdateLabel");
  const menuAppVersion = document.getElementById("menuAppVersion");
  const lblMenuSource = document.getElementById("lblMenuSource");
  const lblMenuUnit = document.getElementById("lblMenuUnit");
  const lblMenuLang = document.getElementById("lblMenuLang");
  const selSourceBtn = document.getElementById("selSourceBtn");
  const selSourceVal = document.getElementById("selSourceVal");
  const popSource = document.getElementById("popSource");
  const selUnitBtn = document.getElementById("selUnitBtn");
  const selUnitVal = document.getElementById("selUnitVal");
  const popUnit = document.getElementById("popUnit");
  const selLangBtn = document.getElementById("selLangBtn");
  const selLangVal = document.getElementById("selLangVal");
  const popLang = document.getElementById("popLang");
  const menuTopMost = document.getElementById("menuTopMost");
  const menuTopMostLabel = document.getElementById("menuTopMostLabel");
  const menuOpenMeteo = document.getElementById("menuOpenMeteo");
  const menuExit = document.getElementById("menuExit");
  const lblPM10 = document.getElementById("lblPM10");
  const lblPM25 = document.getElementById("lblPM25");
  const lblUV = document.getElementById("lblUV");
  const hourlyTitle = document.getElementById("hourlyTitle");
  const weeklyTitle = document.getElementById("weeklyTitle");
  const placePopTitle = document.getElementById("placePopTitle");

  const curIcon = document.getElementById("curIcon");
  const curTemp = document.getElementById("curTemp");
  const curDeg = document.getElementById("curDeg");
  const condLine = document.getElementById("condLine");
  const metaLine = document.getElementById("metaLine");

  const badgePM10 = document.getElementById("badgePM10");
  const valPM10 = document.getElementById("valPM10");
  const badgePM25 = document.getElementById("badgePM25");
  const valPM25 = document.getElementById("valPM25");
  const badgeUV = document.getElementById("badgeUV");
  const valUV = document.getElementById("valUV");
  const lblSun = document.getElementById("lblSun");
  const valSun = document.getElementById("valSun");

  const hourlyViewport = document.getElementById("hourlyViewport");
  const hourlyTrack = document.getElementById("hourlyTrack");
  const hourlyPrev = document.getElementById("hourlyPrev");
  const hourlyNext = document.getElementById("hourlyNext");
  const weeklyGrid = document.getElementById("weeklyGrid");

  const backdrop = document.getElementById("backdrop");
  const placePopover = document.getElementById("placePopover");
  const placeCloseX = document.getElementById("placeCloseX");
  const placeInput = document.getElementById("placeInput");
  const placeSuggest = document.getElementById("placeSuggest");
  const placeCancelBtn = document.getElementById("placeCancelBtn");
  const placeSaveBtn = document.getElementById("placeSaveBtn");

  const updateBackdrop = document.getElementById("updateBackdrop");
  const updateModal = document.getElementById("updateModal");
  const updBadge = document.getElementById("updBadge");
  const updTitle = document.getElementById("updTitle");
  const updCloseX = document.getElementById("updCloseX");
  const updCurVer = document.getElementById("updCurVer");
  const updNewVer = document.getElementById("updNewVer");
  const updDesc = document.getElementById("updDesc");
  const updSkipBtn = document.getElementById("updSkipBtn");
  const updLaterBtn = document.getElementById("updLaterBtn");
  const updOpenBtn = document.getElementById("updOpenBtn");

  const snackEl = document.getElementById("snack");
  const snackText = document.getElementById("snackText");
  const gTip = document.getElementById("gTip");
  const resizeLeft = document.getElementById("resizeLeft");
  const resizeRight = document.getElementById("resizeRight");
  const resizeBottom = document.getElementById("resizeBottom");
  const resizeCornerBL = document.getElementById("resizeCornerBL");
  const resizeCorner = document.getElementById("resizeCorner");

  // Material 3 Tooltip
  let tipTimer = null;
  let tipTarget = null;
  function hideTip() {
    if (tipTimer) { clearTimeout(tipTimer); tipTimer = null; }
    tipTarget = null;
    gTip.classList.remove("show");
    gTip.setAttribute("aria-hidden", "true");
  }
  function showTipFor(el) {
    const text = el && el.dataset && el.dataset.tip;
    if (!text) return;
    gTip.textContent = text;
    gTip.classList.add("show");
    gTip.setAttribute("aria-hidden", "false");
    const r = el.getBoundingClientRect();
    const tw = gTip.offsetWidth;
    const th = gTip.offsetHeight;
    let left = Math.round(r.left + r.width / 2 - tw / 2);
    left = Math.max(8, Math.min(window.innerWidth - tw - 8, left));
    let top = Math.round(r.bottom + 6);
    if (top + th > window.innerHeight - 6) top = Math.round(r.top - th - 6);
    gTip.style.left = left + "px";
    gTip.style.top = top + "px";
  }
  document.addEventListener("mouseover", function (e) {
    const el = e.target && e.target.closest ? e.target.closest("[data-tip]") : null;
    if (!el || tipTarget === el) return;
    hideTip();
    tipTarget = el;
    tipTimer = setTimeout(function () {
      if (tipTarget === el) showTipFor(el);
    }, 300);
  });
  document.addEventListener("mouseout", function (e) {
    if (!tipTarget) return;
    if (!e.relatedTarget || !tipTarget.contains(e.relatedTarget)) hideTip();
  });
  document.addEventListener("mousedown", hideTip);
  document.addEventListener("keydown", hideTip);

  // State & i18n
  let lang = "en";
  let provider = "auto";
  let unit = "c";
  let currentSource = "naver";
  let updateState = { current: "", latest: "", url: "", hasUpdate: false, skipped: false };
  function isEn() { return lang === "en"; }
  let currentPlace = "Seoul";
  const ICON_MAP = {
    wt1: "clear-day",
    wt2: "clear-night",
    wt3: "partly-cloudy-day",
    wt4: "partly-cloudy-night",
    wt5: "mostly-cloudy-day",
    wt6: "mostly-cloudy-night",
    wt7: "overcast",
    wt8: "drizzle",
    wt9: "rain",
    wt10: "heavy-rain",
    wt11: "light-snow",
    wt12: "snow",
    wt13: "snow",
    wt14: "sleet",
    wt15: "rain-day",
    wt16: "snow",
    wt17: "fog-day",
    wt18: "thunderstorm",
    wt19: "hail",
    wt20: "dust-day",
    wt21: "sleet",
    wt22: "rain-day",
    wt23: "snow-day",
    wt24: "sleet-day",
    wt25: "partly-cloudy-day",
    wt26: "thunderstorm-day",
    wt27: "rain-day",
    wt28: "snow-day",
    wt29: "rain-day",
    wt30: "snow-day",
    wt31: "rain-night",
    wt32: "snow-night",
    wt33: "sleet-night",
    wt34: "partly-cloudy-night",
    wt35: "thunderstorm-night",
    wt36: "rain-night",
    wt37: "snow-night",
    wt38: "rain-night",
    wt39: "snow-night",
    wt40: "fog-night",
    wt41: "dust-night",
    wt42: "rain-night"
  };
  function resolveIconSrc(code) {
    const key = String(code || "").trim();
    if (ICON_MAP[key]) return "assets/icons/" + ICON_MAP[key] + ".svg";
    if (/^[a-z0-9-]+$/.test(key)) return "assets/icons/" + key + ".svg";
    return "assets/icons/overcast.svg";
  }

  function formatTempVal(val, isDecimal) {
    if (val === "" || val == null) return isDecimal ? "--" : "-";
    const c = Number(val);
    if (!isFinite(c)) return String(val);
    const out = (unit === "f") ? (c * 9 / 5 + 32) : c;
    return isDecimal ? out.toFixed(1) : String(Math.round(out));
  }

  function formatTempDiff(diffStr) {
    const raw = String(diffStr || "").trim();
    if (!raw) return "";
    if (unit !== "f") return raw;
    const m = /^([\d.]+)/.exec(raw);
    if (!m) return raw;
    const d = Number(m[1]);
    if (!isFinite(d)) return raw;
    return (d * 9 / 5).toFixed(1) + "°";
  }

  function formatFeel(feelStr) {
    const raw = String(feelStr || "").trim();
    if (!raw || raw === "-") return "-";
    if (unit !== "f") return raw;
    const m = /^(-?[\d.]+)/.exec(raw);
    if (!m) return raw;
    const c = Number(m[1]);
    if (!isFinite(c)) return raw;
    return (c * 9 / 5 + 32).toFixed(1) + "°";
  }
  let lastWeatherData = null;
  let placeOpen = false;
  let placeComposing = false;
  let suggestItems = [];
  let activeSuggestIdx = -1;
  let searchTimer = null;
  let searchSeq = 0;
  let snackTimer = null;
  let lastAutoRefreshAt = 0;
  let lastHourlyData = [];
  let lastRenderedPlace = "";
  let resizeTimer = null;

  function translateCond(s) {
    const raw = (s || "").trim();
    if (!isEn() || !raw) return raw || "-";
    const map = {
      "맑음": "Clear",
      "구름많음": "Mostly Cloudy",
      "구름조금": "Partly Cloudy",
      "흐림": "Cloudy",
      "비": "Rain",
      "눈": "Snow",
      "소나기": "Showers",
      "비/눈": "Rain/Snow",
      "눈/비": "Snow/Rain",
      "진눈깨비": "Sleet",
      "천둥번개": "Thunderstorm",
      "안개": "Fog",
      "황사": "Yellow Dust",
      "흐리고 비": "Cloudy & Rain",
      "흐리고 눈": "Cloudy & Snow",
      "구름많고 비": "Cloudy & Rain",
      "구름많고 눈": "Cloudy & Snow",
      "가끔 비": "Occasional Rain",
      "가끔 눈": "Occasional Snow",
      "한때 비": "Brief Rain",
      "한때 눈": "Brief Snow",
      "흐리고 한때 비": "Brief Rain",
      "흐리고 가끔 비": "Occasional Rain",
      "흐리고 비/눈": "Rain/Snow",
      "구름많고 비/눈": "Rain/Snow",
      "소낙눈": "Snow Showers",
      "약한 비": "Light Rain",
      "약한 눈": "Light Snow"
    };
    if (map[raw]) return map[raw];
    return raw
      .replace(/흐리고/g, "Cloudy,")
      .replace(/구름많고/g, "Cloudy,")
      .replace(/가끔/g, "Light")
      .replace(/한때/g, "Brief")
      .replace(/비\/눈/g, "Rain/Snow")
      .replace(/맑음/g, "Clear")
      .replace(/흐림/g, "Cloudy")
      .replace(/소나기/g, "Showers")
      .replace(/비/g, "Rain")
      .replace(/눈/g, "Snow")
      .replace(/안개/g, "Fog");
  }

  function translateWindDir(s) {
    const raw = (s || "").trim();
    if (!isEn() || !raw) return raw;
    const map = {
      "북풍": "N", "북북동풍": "NNE", "북동풍": "NE", "동북동풍": "ENE",
      "동풍": "E", "동남동풍": "ESE", "남동풍": "SE", "남남동풍": "SSE",
      "남풍": "S", "남남서풍": "SSW", "남서풍": "SW", "서남서풍": "WSW",
      "서풍": "W", "서북서풍": "WNW", "북서풍": "NW", "북북서풍": "NNW"
    };
    return map[raw] || raw;
  }

  function translateAqVal(s) {
    const raw = (s || "").trim();
    if (!isEn() || !raw) return raw || "-";
    const map = {
      "좋음": "Good", "보통": "Fair", "한때나쁨": "Sensitive",
      "나쁨": "Bad", "매우나쁨": "Very Bad",
      "낮음": "Low", "높음": "High", "매우높음": "Very High", "위험": "Extreme"
    };
    return map[raw] || raw;
  }

  function translateSunTitle(s) {
    const raw = (s || "").trim();
    if (!isEn()) return raw || "일출";
    if (raw === "일몰") return "Sunset";
    return "Sunrise";
  }

  function translateHourlyLabel(s) {
    const raw = (s || "").trim();
    if (!isEn()) return raw;
    if (raw === "내일") return "Tmrw";
    if (raw === "모레") return "Day 2";
    const dm = /^(\d{1,2})일$/.exec(raw);
    if (dm) return "D" + dm[1];
    const m = /^(\d{1,2})시$/.exec(raw);
    if (m) return m[1] + "h";
    return raw;
  }

  function translateWeeklyDay(s) {
    const raw = (s || "").trim();
    if (!isEn()) return raw;
    const map = {
      "오늘": "Today", "내일": "Tmrw",
      "일": "Sun", "월": "Mon", "화": "Tue", "수": "Wed", "목": "Thu", "금": "Fri", "토": "Sat"
    };
    return map[raw] || raw;
  }

  const RR_INI = ["g","kk","n","d","tt","r","m","b","pp","s","ss","","j","jj","ch","k","t","p","h"];
  const RR_MED = ["a","ae","ya","yae","eo","e","yeo","ye","o","wa","wae","oe","yo","u","wo","we","wi","yu","eu","ui","i"];
  const RR_FIN = ["","k","k","k","n","n","n","t","l","k","m","l","l","l","p","l","m","p","p","t","t","ng","t","t","k","t","p","t"];
  const PLACE_EXACT = {
    "서울특별시": "Seoul", "서울시": "Seoul", "서울": "Seoul",
    "부산광역시": "Busan", "부산시": "Busan", "부산": "Busan",
    "인천광역시": "Incheon", "인천시": "Incheon", "인천": "Incheon",
    "대구광역시": "Daegu", "대구시": "Daegu", "대구": "Daegu",
    "대전광역시": "Daejeon", "대전시": "Daejeon", "대전": "Daejeon",
    "광주광역시": "Gwangju", "광주시": "Gwangju",
    "울산광역시": "Ulsan", "울산시": "Ulsan", "울산": "Ulsan",
    "세종특별자치시": "Sejong", "세종시": "Sejong", "세종": "Sejong",
    "제주특별자치도": "Jeju", "제주도": "Jeju", "제주": "Jeju",
    "경기도": "Gyeonggi-do", "강원특별자치도": "Gangwon-do", "강원도": "Gangwon-do",
    "충청북도": "Chungbuk", "충청남도": "Chungnam",
    "전북특별자치도": "Jeonbuk", "전라북도": "Jeonbuk", "전라남도": "Jeonnam",
    "경상북도": "Gyeongbuk", "경상남도": "Gyeongnam"
  };
  const ADMIN_SUFFIX = {
    "시": "-si", "구": "-gu", "군": "-gun", "동": "-dong",
    "읍": "-eup", "면": "-myeon", "리": "-ri", "가": "-ga", "로": "-ro"
  };

  function romanizeHangul(str) {
    let out = "";
    for (let i = 0; i < str.length; i++) {
      const code = str.charCodeAt(i);
      if (code >= 0xAC00 && code <= 0xD7A3) {
        const s = code - 0xAC00;
        const ini = Math.floor(s / 588);
        const med = Math.floor((s % 588) / 28);
        const fin = s % 28;
        out += RR_INI[ini] + RR_MED[med] + RR_FIN[fin];
      } else {
        out += str[i];
      }
    }
    return out;
  }

  function romanizeKoToken(tok) {
    if (PLACE_EXACT[tok]) return PLACE_EXACT[tok];
    if (!/[\uAC00-\uD7A3]/.test(tok)) return tok;
    const last = tok[tok.length - 1];
    let suffix = "";
    let stem = tok;
    if (tok.length >= 2 && ADMIN_SUFFIX[last]) {
      stem = tok.slice(0, -1);
      suffix = ADMIN_SUFFIX[last];
    }
    const rom = romanizeHangul(stem);
    const cap = rom ? (rom.charAt(0).toUpperCase() + rom.slice(1)) : rom;
    return cap + suffix;
  }

  function translatePlace(raw) {
    const s = (raw || "").trim();
    if (!isEn() || !s) return s;
    return s.split(/\s+/).map(romanizeKoToken).join(" ");
  }

  let openSelectKey = null;
  let lastTopMost = false;

  function closeSelectPopovers() {
    openSelectKey = null;
    if (popSource) popSource.classList.add("hidden");
    if (popUnit) popUnit.classList.add("hidden");
    if (popLang) popLang.classList.add("hidden");
    if (selSourceBtn) selSourceBtn.setAttribute("aria-expanded", "false");
    if (selUnitBtn) selUnitBtn.setAttribute("aria-expanded", "false");
    if (selLangBtn) selLangBtn.setAttribute("aria-expanded", "false");
  }

  function toggleSelectPopover(key) {
    const wasOpen = (openSelectKey === key);
    closeSelectPopovers();
    if (wasOpen) return;
    openSelectKey = key;
    if (key === "source" && popSource && selSourceBtn) {
      popSource.classList.remove("hidden");
      selSourceBtn.setAttribute("aria-expanded", "true");
    } else if (key === "unit" && popUnit && selUnitBtn) {
      popUnit.classList.remove("hidden");
      selUnitBtn.setAttribute("aria-expanded", "true");
    } else if (key === "lang" && popLang && selLangBtn) {
      popLang.classList.remove("hidden");
      selLangBtn.setAttribute("aria-expanded", "true");
    }
  }

  function syncSelectControls() {
    const en = isEn();
    if (selSourceVal) {
      selSourceVal.textContent = provider === "openmeteo"
        ? "Open-Meteo"
        : (provider === "kma" ? (en ? "KMA" : "기상청") : (provider === "naver" ? (en ? "Naver" : "네이버") : (en ? "Auto" : "자동")));
    }
    if (selUnitVal) selUnitVal.textContent = (unit === "f") ? "°F" : "°C";
    if (selLangVal) selLangVal.textContent = en ? "English" : "한국어";

    const optLabels = {
      source: {
        auto: en ? "Auto (Korea / Global)" : "자동 (한국/해외)",
        naver: en ? "Naver (Korea)" : "네이버 (한국)",
        kma: en ? "KMA (Korea)" : "기상청 (한국)",
        openmeteo: en ? "Open-Meteo (Global)" : "Open-Meteo (해외)"
      },
      unit: {
        c: en ? "Celsius (°C)" : "섭씨 (°C)",
        f: en ? "Fahrenheit (°F)" : "화씨 (°F)"
      },
      lang: {
        en: "English",
        ko: "한국어"
      }
    };
    const currentVals = { source: provider, unit: unit, lang: lang };

    document.querySelectorAll(".ln-opt").forEach(function (btn) {
      const ctrl = btn.dataset.ctrl;
      const val = btn.dataset.val;
      if (!ctrl || !val || !currentVals[ctrl]) return;
      const selected = (currentVals[ctrl] === val);
      btn.classList.toggle("sel", selected);
      const labelSpan = btn.querySelector("span:first-child");
      if (labelSpan && optLabels[ctrl] && optLabels[ctrl][val]) {
        labelSpan.textContent = optLabels[ctrl][val];
      }
      const chkSpan = btn.querySelector(".ln-opt-chk");
      if (chkSpan) chkSpan.textContent = selected ? "✓" : "";
    });

    if (menuTopMost) {
      menuTopMost.setAttribute("aria-checked", lastTopMost ? "true" : "false");
      menuTopMost.setAttribute("aria-label", en ? "Always on top" : "항상 위에 고정");
    }
  }

  function syncUpdateUi() {
    const en = isEn();
    const hasUpd = !!(updateState && updateState.hasUpdate && updateState.latest);
    const skipped = !!(updateState && updateState.skipped);
    if (updateDot) updateDot.classList.toggle("hidden", !hasUpd || skipped);
    if (menuUpdateBanner) menuUpdateBanner.classList.toggle("hidden", !hasUpd);
    if (menuUpdateText && hasUpd) {
      menuUpdateText.textContent = en
        ? ("New version " + updateState.latest + " ↗")
        : ("새 버전 " + updateState.latest + " 업데이트 ↗");
    }
    if (menuUpdateSkip) {
      menuUpdateSkip.textContent = en ? "Skip" : "건너뛰기";
      menuUpdateSkip.classList.toggle("hidden", skipped);
    }
    if (menuCheckUpdateLabel) {
      menuCheckUpdateLabel.textContent = en ? "Check for Updates" : "업데이트 확인";
    }
    if (menuAppVersion) {
      menuAppVersion.textContent = (updateState && updateState.current) ? ("v" + updateState.current) : "";
    }
    if (updBadge) updBadge.textContent = en ? "Update" : "업데이트";
    if (updTitle) {
      updTitle.textContent = en
        ? ("New version " + (updateState.latest || ""))
        : ("새 버전 " + (updateState.latest || "") + " 출시");
    }
    if (updCurVer) updCurVer.textContent = updateState.current ? ("v" + updateState.current) : "-";
    if (updNewVer) updNewVer.textContent = updateState.latest || "-";
    if (updDesc) {
      updDesc.textContent = en
        ? "A new release is available on GitHub. Installing over your current version keeps your settings."
        : "새 버전이 GitHub에 올라왔습니다. 설치 파일을 받아 덮어 설치하면 기존 설정이 그대로 유지됩니다.";
    }
    if (updSkipBtn) {
      updSkipBtn.textContent = en ? "Skip" : "건너뛰기";
      updSkipBtn.classList.toggle("hidden", skipped);
    }
    if (updLaterBtn) updLaterBtn.textContent = en ? "Later" : "나중에";
    if (updOpenBtn) updOpenBtn.textContent = en ? "Download ↗" : "다운로드 ↗";
    if (updCloseX) updCloseX.setAttribute("aria-label", en ? "Close" : "닫기");
  }

  function applyI18n() {
    const en = isEn();
    document.documentElement.lang = en ? "en" : "ko";
    document.title = en ? "Naver Weather" : "네이버 날씨";
    menuRefresh.textContent = en ? "Refresh" : "새로고침";
    menuPlace.textContent = en ? "Change Location" : "지역 변경";
    menuOpenNaver.textContent = currentSource === "openmeteo"
      ? (en ? "Open Weather on Web ↗" : "웹에서 날씨 보기 ↗")
      : (currentSource === "kma"
        ? (en ? "Open KMA Weather ↗" : "기상청 날씨누리 열기 ↗")
        : (en ? "Open Naver Weather ↗" : "네이버 날씨 열기 ↗"));
    if (lblMenuSource) lblMenuSource.textContent = en ? "Weather source" : "날씨 소스";
    if (lblMenuUnit) lblMenuUnit.textContent = en ? "Temperature unit" : "온도 단위";
    if (lblMenuLang) lblMenuLang.textContent = en ? "Language" : "언어";
    menuTopMostLabel.textContent = en ? "Always on top" : "항상 위에 고정";
    if (menuOpenMeteo) menuOpenMeteo.textContent = "Open-Meteo.com ↗";
    menuExit.textContent = en ? "Hide" : "숨기기";
    moreBtn.dataset.tip = en ? "Options" : "옵션 보기";
    lblPM10.textContent = en ? "PM10" : "미세먼지";
    lblPM25.textContent = en ? "PM2.5" : "초미세먼지";
    lblUV.textContent = en ? "UV" : "자외선";
    hourlyTitle.textContent = en ? "Hourly Forecast" : "시간별 예보";
    weeklyTitle.textContent = en ? "Weekly Forecast" : "주간예보";
    placePopTitle.textContent = en ? "Change Location" : "지역 변경";
    placeInput.placeholder = en ? "e.g., New York, London, Tokyo, Seoul" : "예: 서울, 부산, New York, Tokyo";
    placeCancelBtn.textContent = en ? "Cancel" : "취소";
    placeSaveBtn.textContent = en ? "Apply" : "적용";
    syncSelectControls();
    syncUpdateUi();
  }

  function showToast(text, isError, ms) {
    if (snackTimer) clearTimeout(snackTimer);
    snackText.textContent = text;
    snackEl.classList.toggle("error", !!isError);
    snackEl.classList.remove("hidden");
    snackTimer = setTimeout(function () {
      snackEl.classList.add("hidden");
    }, ms || 2600);
  }

  function aqClass(val) {
    const s = (val || "").trim();
    if (/^(좋음|낮음)/.test(s)) return "aq-good";
    if (/^보통/.test(s)) return "aq-normal";
    if (/^한때/.test(s)) return "aq-mid";
    if (/^(나쁨|높음)/.test(s)) return "aq-bad";
    if (/^(매우|위험)/.test(s)) return "aq-worst";
    return "aq-none";
  }

  function setBadge(el, valEl, val, liveLevel) {
    let cls = "";
    if (liveLevel && /^level[0-4]$/.test(liveLevel)) {
      cls = liveLevel === "level0" ? "aq-none" : ("aq-" + liveLevel);
    } else {
      cls = aqClass(val);
    }
    el.className = "aq-pill " + cls;
    valEl.textContent = translateAqVal(val);
  }

  function escHtml(s) {
    return String(s || "")
      .replace(/&/g, "&amp;")
      .replace(/</g, "&lt;")
      .replace(/>/g, "&gt;")
      .replace(/"/g, "&quot;");
  }

  function updateScrollArrows() {
    const maxScroll = Math.max(0, hourlyViewport.scrollWidth - hourlyViewport.clientWidth);
    hourlyPrev.classList.toggle("hidden", hourlyViewport.scrollLeft <= 2);
    hourlyNext.classList.toggle("hidden", maxScroll <= 2 || hourlyViewport.scrollLeft >= maxScroll - 2);
  }

  function renderHourly(hourly, preserveScroll) {
    const prevLeft = preserveScroll ? hourlyViewport.scrollLeft : 0;
    hourlyTrack.innerHTML = "";
    if (!Array.isArray(hourly) || hourly.length === 0) {
      hourlyTrack.style.width = "100%";
      updateScrollArrows();
      return;
    }

    const viewW = Math.max(460, hourlyViewport.clientWidth || 488);
    const stepX = Math.max(38, Math.floor((viewW / 12) * 10) / 10);
    const padLeft = stepX / 2;
    const totalW = Math.max(viewW, hourly.length * stepX);
    hourlyTrack.style.width = totalW + "px";

    const temps = hourly.map(function (h) { return Number(h.temp); });
    const mx = Math.max.apply(null, temps);
    const mn = Math.min.apply(null, temps);
    const rg = Math.max(1, mx - mn);

    const dayColors = ["#737373", "#7A59F1", "#45C1E0", "#45C1E0"];
    let dayIdx = 0;
    const dayIxArr = [];
    for (let i = 0; i < hourly.length; i++) {
      if (!/시$/.test(hourly[i].label || "")) dayIdx++;
      dayIxArr.push(dayIdx);
    }

    const pts = hourly.map(function (h, i) {
      const x = padLeft + i * stepX;
      const y = 22 + 16 * (mx - Number(h.temp)) / rg;
      return { x: x, y: y };
    });

    // SVG polyline + drop lines + dots
    const svgNS = "http://www.w3.org/2000/svg";
    const svg = document.createElementNS(svgNS, "svg");
    svg.setAttribute("class", "hourly-svg");
    svg.setAttribute("width", String(totalW));
    svg.setAttribute("height", "68");
    svg.setAttribute("viewBox", "0 0 " + totalW + " 68");

    let d = "M 0 " + pts[0].y.toFixed(1);
    for (let i = 0; i < pts.length; i++) {
      d += " L " + pts[i].x.toFixed(1) + " " + pts[i].y.toFixed(1);
    }
    d += " L " + totalW + " " + pts[pts.length - 1].y.toFixed(1);

    const path = document.createElementNS(svgNS, "path");
    path.setAttribute("d", d);
    path.setAttribute("fill", "none");
    path.setAttribute("stroke", "#CFD5DD");
    path.setAttribute("stroke-width", "2");
    path.setAttribute("stroke-linejoin", "round");
    path.setAttribute("stroke-linecap", "round");
    svg.appendChild(path);

    for (let i = 0; i < pts.length; i++) {
      const isDayChange = i > 0 && dayIxArr[i] !== dayIxArr[i - 1];
      const dc = dayColors[Math.min(3, dayIxArr[i])];
      const line = document.createElementNS(svgNS, "line");
      line.setAttribute("x1", pts[i].x.toFixed(1));
      line.setAttribute("y1", (pts[i].y + 3).toFixed(1));
      line.setAttribute("x2", pts[i].x.toFixed(1));
      line.setAttribute("y2", "66");
      line.setAttribute("stroke", isDayChange ? dc : "#E5E9EF");
      line.setAttribute("stroke-width", "1");
      svg.appendChild(line);

      const dot = document.createElementNS(svgNS, "circle");
      dot.setAttribute("cx", pts[i].x.toFixed(1));
      dot.setAttribute("cy", pts[i].y.toFixed(1));
      dot.setAttribute("r", isDayChange ? "3.8" : "2.8");
      dot.setAttribute("fill", isDayChange ? dc : "#E2E6EB");
      svg.appendChild(dot);
    }

    hourlyTrack.appendChild(svg);

    const frag = document.createDocumentFragment();
    for (let i = 0; i < hourly.length; i++) {
      const h = hourly[i];
      const dc = dayColors[Math.min(3, dayIxArr[i])];
      const item = document.createElement("div");
      item.className = "hourly-item";
      item.style.left = (i * stepX) + "px";
      item.style.width = stepX + "px";

      const tEl = document.createElement("div");
      tEl.className = "h-temp";
      tEl.style.width = stepX + "px";
      tEl.style.top = Math.max(0, Math.round(pts[i].y - 19)) + "px";
      tEl.textContent = formatTempVal(h.temp, false) + "°";
      item.appendChild(tEl);

      const img = document.createElement("img");
      img.className = "h-icon";
      img.style.left = Math.round((stepX - 25) / 2) + "px";
      img.src = resolveIconSrc(h.icon);
      img.alt = "";
      item.appendChild(img);

      const lbl = document.createElement("div");
      const dispLbl = translateHourlyLabel(h.label || "");
      const isBadge = !/^\d/.test(h.label || "");
      lbl.className = "h-label" + (isBadge ? " badge" : "");
      if (isBadge) {
        lbl.style.left = Math.round(stepX / 2) + "px";
      } else {
        lbl.style.width = stepX + "px";
      }
      lbl.style.color = dc;
      lbl.textContent = dispLbl;
      item.appendChild(lbl);

      frag.appendChild(item);
    }
    hourlyTrack.appendChild(frag);
    hourlyViewport.scrollLeft = prevLeft;
    requestAnimationFrame(updateScrollArrows);
  }

  function renderWeekly(weekly) {
    weeklyGrid.innerHTML = "";
    if (!Array.isArray(weekly) || weekly.length === 0) return;

    const frag = document.createDocumentFragment();
    const count = Math.min(10, weekly.length);
    // Naver Weather 2-column order: left col = index 0,2,4,6,8; right col = 1,3,5,7,9
    // CSS grid flows row by row automatically!
    for (let k = 0; k < count; k++) {
      const d = weekly[k];
      const r = Math.floor(k / 2);
      const isToday = (typeof d.isToday === "boolean") ? d.isToday : (k === 0 || d.day === "오늘");
      const isHoliday = (typeof d.isHoliday === "boolean") ? d.isHoliday : (d.day === "일");

      const row = document.createElement("div");
      row.className = "wk-row"
        + (isToday ? " is-today" : "")
        + (r < 4 && !isToday ? " has-div" : "");

      const dateCol = document.createElement("div");
      dateCol.className = "wk-date-col";
      const dayEl = document.createElement("span");
      dayEl.className = "wk-day" + (isHoliday ? " hol" : "");
      dayEl.textContent = translateWeeklyDay(d.day || "");
      const dtEl = document.createElement("span");
      dtEl.className = "wk-dt" + (isHoliday ? " hol" : "");
      dtEl.textContent = d.date || "";
      dateCol.appendChild(dayEl);
      dateCol.appendChild(dtEl);

      const halves = [
        { pop: d.amPop, icon: d.amIcon, lbl: isEn() ? "AM" : "오전" },
        { pop: d.pmPop, icon: d.pmIcon, lbl: isEn() ? "PM" : "오후" }
      ];
      const halfEls = halves.map(function (hf) {
        const wrap = document.createElement("div");
        wrap.className = "wk-half";
        const popCol = document.createElement("div");
        popCol.className = "wk-pop-col";
        if (r === 0) {
          const ap = document.createElement("span");
          ap.className = "wk-ampm";
          ap.textContent = hf.lbl;
          popCol.appendChild(ap);
        }
        const pp = document.createElement("span");
        pp.className = "wk-pop";
        pp.textContent = (hf.pop != null ? hf.pop : "0") + "%";
        popCol.appendChild(pp);

        const ico = document.createElement("img");
        ico.className = "wk-ico";
        ico.src = resolveIconSrc(hf.icon);
        ico.alt = "";
        wrap.appendChild(popCol);
        wrap.appendChild(ico);
        return wrap;
      });

      const tempsCol = document.createElement("div");
      tempsCol.className = "wk-temps";
      const lo = document.createElement("span");
      lo.className = "wk-lo";
      lo.textContent = (d.low !== "" && d.low != null ? formatTempVal(d.low, false) : "-") + "°";
      const sl = document.createElement("span");
      sl.className = "wk-slash";
      sl.textContent = "/";
      const hi = document.createElement("span");
      hi.className = "wk-hi";
      hi.textContent = (d.high !== "" && d.high != null ? formatTempVal(d.high, false) : "-") + "°";
      tempsCol.appendChild(lo);
      tempsCol.appendChild(sl);
      tempsCol.appendChild(hi);

      row.appendChild(dateCol);
      row.appendChild(halfEls[0]);
      row.appendChild(halfEls[1]);
      row.appendChild(tempsCol);
      if (d.day === "오늘") row.dataset.tip = isEn() ? "Today's forecast" : "오늘 예보";
      else if (d.day === "내일") row.dataset.tip = isEn() ? "Tomorrow's forecast" : "내일 예보";
      frag.appendChild(row);
    }
    weeklyGrid.appendChild(frag);
  }

  function renderWeather(w) {
    if (!w) return;
    lastWeatherData = w;
    currentPlace = w.place || currentPlace;
    placeName.textContent = translatePlace(w.displayPlace || currentPlace);
    placeBtn.dataset.tip = (isEn() ? "Change Location" : "지역 변경") + (w.upd ? ((isEn() ? " (Updated " : " (최근 갱신 ") + w.upd + ")") : "");
    curIcon.src = resolveIconSrc(w.icon);
    curTemp.textContent = (w.temp !== "" && w.temp != null) ? formatTempVal(w.temp, true) : "--";
    if (curDeg) curDeg.textContent = (unit === "f") ? "°F" : "°";

    let cmpHtml = "";
    if (isEn()) {
      if (w.cmpDiff) {
        cmpHtml += '<b class="cmp-num">' + escHtml(formatTempDiff(w.cmpDiff)) + '</b>';
        if (w.cmpDir === "up") cmpHtml += ' <span class="cmp-up">↑</span>';
        else if (w.cmpDir === "down") cmpHtml += ' <span class="cmp-down">↓</span>';
        cmpHtml += ' <span class="sub-lbl">vs. yday</span>';
      } else {
        cmpHtml += '<span class="sub-lbl">vs. yday</span> ' + escHtml(w.cmpVal || "-");
      }
    } else {
      cmpHtml = '<span class="sub-lbl">어제보다</span> ';
      if (w.cmpDiff) {
        cmpHtml += '<b class="cmp-num">' + escHtml(formatTempDiff(w.cmpDiff)) + '</b>';
        if (w.cmpDir === "up") cmpHtml += ' <span class="cmp-up">↑</span>';
        else if (w.cmpDir === "down") cmpHtml += ' <span class="cmp-down">↓</span>';
      } else {
        cmpHtml += escHtml(w.cmpVal || "-");
      }
    }
    condLine.innerHTML = cmpHtml +
      '<span class="slash-sep">/</span>' +
      '<span class="cond-bold">' + escHtml(translateCond(w.cond || "-")) + '</span>';

    let metaHtml =
      '<span class="sub-lbl">' + (isEn() ? "Feels" : "체감") + '</span> <b>' + escHtml(formatFeel(w.feel)) + '</b>' +
      '<span class="dot-sep">·</span>' +
      '<span class="sub-lbl">' + (isEn() ? "Humidity" : "습도") + '</span> <b>' + escHtml(w.hum || "-") + '</b>';
    if (w.windDir && w.windSpd) {
      metaHtml += '<span class="dot-sep">·</span>' +
        '<span class="sub-lbl">' + escHtml(translateWindDir(w.windDir)) + '</span> <b>' + escHtml(w.windSpd) + '</b>';
    }
    metaLine.innerHTML = metaHtml;

    setBadge(badgePM10, valPM10, w.pm10, w.pm10Level);
    setBadge(badgePM25, valPM25, w.pm25, w.pm25Level);
    setBadge(badgeUV, valUV, w.uv, w.uvLevel);
    lblSun.textContent = translateSunTitle(w.sunTitle);
    valSun.textContent = w.sunVal || "-";

    const samePlace = (lastRenderedPlace === (w.place || currentPlace));
    lastRenderedPlace = w.place || currentPlace;
    lastHourlyData = w.hourly || [];
    renderHourly(lastHourlyData, samePlace);
    renderWeekly(w.weekly || []);
  }

  // Place Popover & City Autocomplete
  function hideSuggestions() {
    if (searchTimer) { clearTimeout(searchTimer); searchTimer = null; }
    suggestItems = [];
    activeSuggestIdx = -1;
    if (placeSuggest) {
      placeSuggest.innerHTML = "";
      placeSuggest.classList.add("hidden");
    }
  }
  function updateActiveSuggestion() {
    if (!placeSuggest) return;
    const rows = placeSuggest.querySelectorAll(".ps-item");
    for (let i = 0; i < rows.length; i++) {
      rows[i].classList.toggle("active", i === activeSuggestIdx);
      if (i === activeSuggestIdx && rows[i].scrollIntoView) {
        rows[i].scrollIntoView({ block: "nearest" });
      }
    }
  }
  function selectSuggestion(item) {
    if (!item) return;
    const label = item.display || item.name || "";
    const isKr = String(item.countryCode || "").toUpperCase() === "KR";
    closePlacePopover();
    if (isKr && provider !== "openmeteo") {
      const placeNameOnly = String(item.name || label).trim();
      showToast(isEn() ? ("Loading " + placeNameOnly + "…") : (placeNameOnly + " 날씨 불러오는 중…"), false, 2000);
      postHost({
        type: "setPlace",
        place: placeNameOnly
      });
      return;
    }
    showToast(isEn() ? ("Loading " + label + "…") : (label + " 날씨 불러오는 중…"), false, 2000);
    postHost({
      type: "setPlace",
      place: label,
      lat: item.lat,
      lon: item.lon,
      displayName: label
    });
  }
  function renderSuggestions(items) {
    if (!placeSuggest) return;
    suggestItems = Array.isArray(items) ? items : [];
    activeSuggestIdx = -1;
    placeSuggest.innerHTML = "";
    if (!placeOpen || suggestItems.length === 0) {
      placeSuggest.classList.add("hidden");
      return;
    }
    const frag = document.createDocumentFragment();
    for (let i = 0; i < suggestItems.length; i++) {
      const it = suggestItems[i];
      const btn = document.createElement("button");
      btn.type = "button";
      btn.className = "ps-item";
      btn.setAttribute("role", "option");

      const main = document.createElement("div");
      main.className = "ps-main";
      const nm = document.createElement("span");
      nm.className = "ps-name";
      nm.textContent = it.name || it.display || "";
      main.appendChild(nm);
      if (it.sub) {
        const sub = document.createElement("span");
        sub.className = "ps-sub";
        sub.textContent = it.sub;
        main.appendChild(sub);
      }
      btn.appendChild(main);

      if (it.countryCode) {
        const code = document.createElement("span");
        code.className = "ps-code";
        code.textContent = it.countryCode;
        btn.appendChild(code);
      }

      (function (idx, itemObj) {
        btn.addEventListener("mouseenter", function () {
          activeSuggestIdx = idx;
          updateActiveSuggestion();
        });
        btn.addEventListener("mousedown", function (e) {
          e.preventDefault();
          selectSuggestion(itemObj);
        });
      })(i, it);

      frag.appendChild(btn);
    }
    placeSuggest.appendChild(frag);
    placeSuggest.classList.remove("hidden");
  }
  function scheduleSearch() {
    if (searchTimer) { clearTimeout(searchTimer); searchTimer = null; }
    if (!placeOpen || placeComposing || provider === "naver" || provider === "kma") {
      hideSuggestions();
      return;
    }
    const val = (placeInput.value || "").trim();
    if (val.length < 2) {
      hideSuggestions();
      return;
    }
    const reqId = ++searchSeq;
    searchTimer = setTimeout(function () {
      if (!placeOpen || reqId !== searchSeq) return;
      postHost({ type: "searchPlaces", query: val, reqId: reqId });
    }, 260);
  }
  function openUpdateModal() {
    moreMenu.classList.add("hidden");
    closeSelectPopovers();
    closePlacePopover();
    if (updateBackdrop) updateBackdrop.classList.remove("hidden");
    if (updateModal) updateModal.classList.remove("hidden");
  }
  function closeUpdateModal() {
    if (updateBackdrop) updateBackdrop.classList.add("hidden");
    if (updateModal) updateModal.classList.add("hidden");
  }
  function openPlacePopover() {
    closeUpdateModal();
    moreMenu.classList.add("hidden");
    hideSuggestions();
    placeInput.value = currentPlace;
    backdrop.classList.remove("hidden");
    placePopover.classList.remove("hidden");
    placeOpen = true;
    requestAnimationFrame(function () {
      placeInput.focus();
      placeInput.select();
    });
  }
  function closePlacePopover() {
    hideSuggestions();
    backdrop.classList.add("hidden");
    placePopover.classList.add("hidden");
    placeOpen = false;
  }
  function submitPlace() {
    if (activeSuggestIdx >= 0 && activeSuggestIdx < suggestItems.length) {
      selectSuggestion(suggestItems[activeSuggestIdx]);
      return;
    }
    const val = (placeInput.value || "").trim();
    if (!val) {
      placeInput.focus();
      return;
    }
    closePlacePopover();
    showToast(isEn() ? ("Loading " + val + "…") : (val + " 날씨 불러오는 중…"), false, 2000);
    postHost({ type: "setPlace", place: val });
  }

  // Hourly Scrolling
  hourlyViewport.addEventListener("scroll", updateScrollArrows);
  hourlyViewport.addEventListener("wheel", function (e) {
    if (Math.abs(e.deltaY) > Math.abs(e.deltaX)) {
      e.preventDefault();
      hourlyViewport.scrollLeft += e.deltaY * 1.4;
    }
  }, { passive: false });
  hourlyPrev.addEventListener("click", function () {
    hourlyViewport.scrollLeft -= 264;
  });
  hourlyNext.addEventListener("click", function () {
    hourlyViewport.scrollLeft += 264;
  });
  window.addEventListener("resize", function () {
    if (resizeTimer) clearTimeout(resizeTimer);
    resizeTimer = setTimeout(function () {
      if (lastHourlyData.length > 0) renderHourly(lastHourlyData, true);
      else updateScrollArrows();
    }, 80);
  });

  // Header & Menu bindings
  placeBtn.addEventListener("click", openPlacePopover);
  moreBtn.addEventListener("click", function (e) {
    e.stopPropagation();
    const opening = moreMenu.classList.contains("hidden");
    closeSelectPopovers();
    moreMenu.classList.toggle("hidden", !opening);
  });
  menuRefresh.addEventListener("click", function () {
    closeSelectPopovers();
    moreMenu.classList.add("hidden");
    lastAutoRefreshAt = Date.now();
    postHost({ type: "refresh" });
    showToast(isEn() ? "Refreshing weather…" : "날씨 새로고침 중…", false, 1600);
  });
  menuPlace.addEventListener("click", function () {
    closeSelectPopovers();
    openPlacePopover();
  });
  menuOpenNaver.addEventListener("click", function () {
    closeSelectPopovers();
    moreMenu.classList.add("hidden");
    postHost({ type: "openNaver" });
  });
  if (menuCheckUpdate) {
    menuCheckUpdate.addEventListener("click", function () {
      closeSelectPopovers();
      moreMenu.classList.add("hidden");
      postHost({ type: "checkUpdate" });
      showToast(isEn() ? "Checking for updates…" : "업데이트 확인 중…", false, 1600);
    });
  }
  if (menuUpdateOpen) {
    menuUpdateOpen.addEventListener("click", function () {
      closeSelectPopovers();
      moreMenu.classList.add("hidden");
      postHost({ type: "openUpdate" });
    });
  }
  if (menuUpdateSkip) {
    menuUpdateSkip.addEventListener("click", function (e) {
      e.stopPropagation();
      postHost({ type: "skipUpdate" });
    });
  }
  if (selSourceBtn) {
    selSourceBtn.addEventListener("click", function (e) {
      e.stopPropagation();
      toggleSelectPopover("source");
    });
  }
  if (selUnitBtn) {
    selUnitBtn.addEventListener("click", function (e) {
      e.stopPropagation();
      toggleSelectPopover("unit");
    });
  }
  if (selLangBtn) {
    selLangBtn.addEventListener("click", function (e) {
      e.stopPropagation();
      toggleSelectPopover("lang");
    });
  }
  document.querySelectorAll(".ln-opt").forEach(function (btn) {
    btn.addEventListener("click", function (e) {
      e.stopPropagation();
      const ctrl = btn.dataset.ctrl;
      const val = btn.dataset.val;
      closeSelectPopovers();
      if (ctrl === "source") {
        if (val !== provider) {
          provider = val;
          syncSelectControls();
          postHost({ type: "setProvider", provider: val });
          showToast(isEn() ? "Switching weather source…" : "날씨 소스 전환 중…", false, 1600);
        }
      } else if (ctrl === "unit") {
        if (val !== unit) {
          unit = val;
          syncSelectControls();
          postHost({ type: "setUnit", unit: val });
        }
      } else if (ctrl === "lang") {
        if (val !== lang) {
          lang = val;
          applyI18n();
          postHost({ type: "setLang", lang: val });
        }
      }
    });
  });
  menuTopMost.addEventListener("click", function (e) {
    e.stopPropagation();
    closeSelectPopovers();
    postHost({ type: "toggleTopMost" });
  });
  if (menuOpenMeteo) {
    menuOpenMeteo.addEventListener("click", function () {
      closeSelectPopovers();
      moreMenu.classList.add("hidden");
      postHost({ type: "openOpenMeteo" });
    });
  }
  menuExit.addEventListener("click", function () {
    closeSelectPopovers();
    moreMenu.classList.add("hidden");
    postHost({ type: "exit" });
  });

  if (updateBackdrop) updateBackdrop.addEventListener("click", closeUpdateModal);
  if (updCloseX) updCloseX.addEventListener("click", closeUpdateModal);
  if (updLaterBtn) updLaterBtn.addEventListener("click", closeUpdateModal);
  if (updSkipBtn) {
    updSkipBtn.addEventListener("click", function () {
      closeUpdateModal();
      postHost({ type: "skipUpdate" });
    });
  }
  if (updOpenBtn) {
    updOpenBtn.addEventListener("click", function () {
      closeUpdateModal();
      postHost({ type: "openUpdate" });
    });
  }

  backdrop.addEventListener("click", closePlacePopover);
  placeCloseX.addEventListener("click", closePlacePopover);
  placeCancelBtn.addEventListener("click", closePlacePopover);
  placeSaveBtn.addEventListener("click", submitPlace);

  placeInput.addEventListener("compositionstart", function () { placeComposing = true; });
  placeInput.addEventListener("compositionend", function () { placeComposing = false; scheduleSearch(); });
  placeInput.addEventListener("input", scheduleSearch);
  placeInput.addEventListener("keydown", function (e) {
    if (e.key === "ArrowDown" && suggestItems.length > 0) {
      e.preventDefault();
      activeSuggestIdx = (activeSuggestIdx + 1) % suggestItems.length;
      updateActiveSuggestion();
    } else if (e.key === "ArrowUp" && suggestItems.length > 0) {
      e.preventDefault();
      activeSuggestIdx = (activeSuggestIdx <= 0) ? (suggestItems.length - 1) : (activeSuggestIdx - 1);
      updateActiveSuggestion();
    } else if (e.key === "Enter" && !placeComposing && e.keyCode !== 229) {
      e.preventDefault();
      submitPlace();
    } else if (e.key === "Escape") {
      e.preventDefault();
      closePlacePopover();
    }
  });

  document.addEventListener("mousedown", function (e) {
    if (openSelectKey && !e.target.closest(".ln-select-wrap")) {
      closeSelectPopovers();
    }
    if (!moreMenu.classList.contains("hidden") && !moreMenu.contains(e.target) && !moreBtn.contains(e.target)) {
      closeSelectPopovers();
      moreMenu.classList.add("hidden");
    }
  });
  document.addEventListener("keydown", function (e) {
    if (e.key === "Escape") {
      if (openSelectKey) {
        closeSelectPopovers();
      } else {
        moreMenu.classList.add("hidden");
        closePlacePopover();
        closeUpdateModal();
      }
    }
  });

  // Drag & Resize
  dragArea.addEventListener("mousedown", function (e) {
    if (e.button === 0) postHost({ type: "drag" });
  });
  resizeLeft.addEventListener("mousedown", function (e) {
    if (e.button === 0) postHost({ type: "resize", edge: "left" });
  });
  resizeRight.addEventListener("mousedown", function (e) {
    if (e.button === 0) postHost({ type: "resize", edge: "right" });
  });
  resizeBottom.addEventListener("mousedown", function (e) {
    if (e.button === 0) postHost({ type: "resize", edge: "bottom" });
  });
  resizeCornerBL.addEventListener("mousedown", function (e) {
    if (e.button === 0) postHost({ type: "resize", edge: "bl" });
  });
  resizeCorner.addEventListener("mousedown", function (e) {
    if (e.button === 0) postHost({ type: "resize", edge: "br" });
  });

  // Silent Auto-Refresh (10m interval + focus 5m cooldown)
  function requestAutoRefresh() {
    if (placeOpen) return;
    if (Date.now() - lastAutoRefreshAt < 300000) return;
    lastAutoRefreshAt = Date.now();
    postHost({ type: "autoRefresh" });
  }
  setInterval(function () {
    if (placeOpen) return;
    lastAutoRefreshAt = Date.now();
    postHost({ type: "autoRefresh" });
  }, 600000);
  window.addEventListener("focus", requestAutoRefresh);

  // Host messages
  if (wv) {
    wv.addEventListener("message", function (e) {
      const msg = e.data;
      if (!msg) return;
      if (msg.type === "state") {
        if (msg.config) {
          if (msg.config.lang === "en" || msg.config.lang === "ko") lang = msg.config.lang;
          if (msg.config.provider === "auto" || msg.config.provider === "naver" || msg.config.provider === "kma" || msg.config.provider === "openmeteo") {
            provider = msg.config.provider;
          }
          if (msg.config.unit === "c" || msg.config.unit === "f") unit = msg.config.unit;
          if (typeof msg.config.topMost === "boolean") {
            lastTopMost = msg.config.topMost;
          }
          if (msg.config.place) {
            currentPlace = msg.config.place;
            placeName.textContent = translatePlace(currentPlace);
          }
        }
        if (msg.weather && msg.weather.source) {
          currentSource = msg.weather.source;
        } else {
          currentSource = (provider === "openmeteo") ? "openmeteo" : ((provider === "kma") ? "kma" : "naver");
        }
        if (msg.update) {
          updateState = msg.update;
        }
        applyI18n();
        if (msg.weather) renderWeather(msg.weather);
        else if (lastWeatherData) renderWeather(lastWeatherData);
      } else if (msg.type === "placeSuggestions") {
        if (placeOpen && msg.reqId === searchSeq) {
          renderSuggestions(msg.items);
        }
      } else if (msg.type === "showUpdateModal") {
        updateState = {
          current: msg.current || updateState.current || "",
          latest: msg.latest || "",
          url: msg.url || "",
          hasUpdate: !!msg.latest,
          skipped: !!msg.skipped
        };
        syncUpdateUi();
        openUpdateModal();
      } else if (msg.type === "toast") {
        showToast(msg.text || "", !!msg.isError, 3000);
      }
    });
    postHost({ type: "ready" });
  }
})();
