/* ============================================================
   Veigar K643 — Focus prototype logic
   Keyboard = real key.png with per-key glow behind + tint above.
   Geometry strictly from assets/layout JSON (VK_KEYS, 1:1).
   ============================================================ */
(function () {
  "use strict";

  const BOARD_W = window.VK_BOARD.width;
  const BOARD_H = window.VK_BOARD.height;

  // ---------------- State ----------------
  const state = {
    tool: "brush",
    color: "#6D8CFF",
    painted: new Map(),   // key -> hex
    recent: ["#6D8CFF", "#8B7BFF", "#E23A2E", "#31C48D"],
    isPainting: false,
  };

  // ---------------- DOM ----------------
  const board = document.getElementById("board");
  const glowLayer = document.getElementById("glowLayer");
  const tintLayer = document.getElementById("tintLayer");
  const hitLayer = document.getElementById("hitLayer");
  const rail = document.getElementById("rail");
  const toolTitle = document.getElementById("toolTitle");
  const colorSectionLabel = document.getElementById("colorSectionLabel");
  const modeLabel = document.getElementById("modeLabel");
  const modeHint = document.getElementById("modeHint");
  const sv = document.getElementById("sv");
  const svThumb = document.getElementById("svThumb");
  const hue = document.getElementById("hue");
  const colorPreview = document.getElementById("colorPreview");
  const hexInput = document.getElementById("hexInput");
  const recentEl = document.getElementById("recent");
  const profilePill = document.getElementById("profilePill");
  const profileMenu = document.getElementById("profileMenu");
  const profileName = document.getElementById("profileName");
  const profileDot = document.getElementById("profileDot");

  // ---------------- Build keyboard layers ----------------
  const keyEls = new Map(); // key -> { glow, tint, hit }

  function buildKeyboard() {
    const frag = { glow: document.createDocumentFragment(),
                   tint: document.createDocumentFragment(),
                   hit: document.createDocumentFragment() };

    window.VK_KEYS.forEach(def => {
      const pct = (v, total) => (v / total * 100) + "%";

      const glow = document.createElement("div");
      glow.className = "kglow";
      position(glow, def);
      frag.glow.appendChild(glow);

      const tint = document.createElement("div");
      tint.className = "ktint";
      position(tint, def);
      frag.tint.appendChild(tint);

      const hit = document.createElement("button");
      hit.type = "button";
      hit.className = "hit";
      hit.dataset.key = def.k;
      hit.title = def.k;
      position(hit, def);
      frag.hit.appendChild(hit);

      keyEls.set(def.k, { glow, tint, hit });
    });

    glowLayer.appendChild(frag.glow);
    tintLayer.appendChild(frag.tint);
    hitLayer.appendChild(frag.hit);
  }

  function position(el, def) {
    el.style.left = (def.x / BOARD_W * 100) + "%";
    el.style.top = (def.y / BOARD_H * 100) + "%";
    el.style.width = (def.w / BOARD_W * 100) + "%";
    el.style.height = (def.h / BOARD_H * 100) + "%";
  }

  // ---------------- Painting visuals ----------------
  function paintKey(key, color) {
    const els = keyEls.get(key);
    if (!els) return;
    if (color) {
      state.painted.set(key, color);
      els.glow.style.setProperty("--kc", color);
      els.tint.style.setProperty("--kc", color);
      els.glow.classList.add("on");
      els.tint.classList.add("on");
    } else {
      state.painted.delete(key);
      els.glow.classList.remove("on");
      els.tint.classList.remove("on");
    }
  }

  function applyToKey(hitEl) {
    if (!hitEl) return;
    const key = hitEl.dataset.key;
    switch (state.tool) {
      case "brush": paintKey(key, state.color); break;
      case "fill": paintRow(key, state.color); break;
      case "eraser": paintKey(key, null); break;
      case "eyedropper": {
        const c = state.painted.get(key);
        if (c) setColor(c);
        setStatus(c ? "Цвет снят: " + c : "Клавиша не закрашена");
        break;
      }
      case "select": /* selection demo: just a status */ setStatus("Выбрана: " + key); break;
      default: paintKey(key, state.color);
    }
  }

  // Fill = color the whole visual row of the key (demo approximation)
  function paintRow(key, color) {
    const row = rowOf(key);
    if (!row) { paintKey(key, color); return; }
    keyEls.forEach((_, k) => { if (rowOf(k) === row) paintKey(k, color); });
    setStatus("Залита группа: " + row);
  }

  function rowOf(key) {
    if (/^F\d+$|^Escape$|^PrtSc$|^Subtract$|^Add$/.test(key)) return "function";
    if (/^NumPad|^NumLock$|^Divide$|^Multiply$|^Decimal$/.test(key)) return "numpad";
    if (/^(D\d|Oem3|OemMinus|OemPlus|Back)$/.test(key)) return "digits";
    if (/^(Tab|Q|W|E|R|T|Y|U|I|O|P|OemOpenBrackets|Oem6|Oem5)$/.test(key)) return "qwerty";
    if (/^(Capital|A|S|D|F|G|H|J|K|L|Oem1|OemQuotes|Return)$/.test(key)) return "home";
    if (/^(LeftShift|Z|X|C|V|B|N|M|OemComma|OemPeriod|OemQuestion|RightShift)$/.test(key)) return "shift";
    if (/^(LeftCtrl|LWin|LeftAlt|Space|RightAlt|RightCtrl|Fn|Left|Down|Right|Up)$/.test(key)) return "bottom";
    return null;
  }

  // ---------------- Pointer painting ----------------
  function hitFrom(target) { return target && target.closest ? target.closest(".hit") : null; }

  board.addEventListener("pointerdown", e => {
    const hit = hitFrom(e.target);
    if (!hit) return;
    e.preventDefault();
    state.isPainting = true;
    applyToKey(hit);
    if (state.tool === "fill" || state.tool === "eyedropper" || state.tool === "select") state.isPainting = false;
  });
  board.addEventListener("pointerover", e => {
    if (!state.isPainting) return;
    if (state.tool === "brush" || state.tool === "eraser") {
      const hit = hitFrom(e.target);
      if (hit) applyToKey(hit);
    }
  });
  window.addEventListener("pointerup", () => { state.isPainting = false; });
  board.addEventListener("contextmenu", e => {
    const hit = hitFrom(e.target);
    if (!hit) return;
    e.preventDefault();
    paintKey(hit.dataset.key, null);
  });

  // ---------------- Tool rail + blob animation ----------------
  const TOOL_NAMES = { brush: "КИСТЬ", fill: "ЗАЛИВКА", select: "ВЫДЕЛЕНИЕ", eraser: "ЛАСТИК", eyedropper: "ПИПЕТКА", physical: "ФИЗ. ВВОД" };
  const TOOL_HINTS = {
    brush: "Клик или протяжка по клавишам — закрасить",
    fill: "Клик — залить всю группу клавиш",
    select: "Клик — выделить клавишу",
    eraser: "Клик или протяжка — стереть подсветку",
    eyedropper: "Клик по закрашенной клавише — взять её цвет",
    physical: "Подсветка в реальном времени с устройства",
  };

  const toolButtons = Array.from(document.querySelectorAll(".tbtn"));

  function moveBlobTo(btn, animate) {
    const railRect = rail.getBoundingClientRect();
    const btnRect = btn.getBoundingClientRect();
    const y = btnRect.top - railRect.top;
    const prevY = parseFloat(rail.dataset.blobY || "0");

    rail.dataset.blobY = String(y);
    rail.style.setProperty("--blob-y", y + "px");

    // tell the blob which way we travel so it stretches from the right origin
    rail.dataset.dir = y >= prevY ? "down" : "up";

    if (!animate) {
      rail.classList.remove("is-moving");
      return;
    }

    // restart the stretch keyframe (translate itself is CSS-transitioned)
    rail.classList.remove("is-moving");
    void rail.offsetWidth; // reflow to restart animation
    rail.classList.add("is-moving");
    clearTimeout(rail._settle);
    rail._settle = setTimeout(() => rail.classList.remove("is-moving"), 460);
  }

  function selectTool(tool, animate) {
    state.tool = tool;
    toolButtons.forEach(b => b.classList.toggle("is-active", b.dataset.tool === tool));
    const btn = toolButtons.find(b => b.dataset.tool === tool);
    if (btn) moveBlobTo(btn, animate);
    toolTitle.textContent = TOOL_NAMES[tool] || "ИНСТРУМЕНТ";
    modeLabel.textContent = "Режим: " + (TOOL_NAMES[tool] || "").toLowerCase();
    modeHint.textContent = TOOL_HINTS[tool] || "";
    colorSectionLabel.textContent = tool === "eraser" ? "ЛАСТИК"
      : tool === "eyedropper" ? "ПИПЕТКА"
      : tool === "select" ? "ВЫДЕЛЕНИЕ"
      : "ЦВЕТ";
  }

  toolButtons.forEach(btn => {
    btn.addEventListener("click", () => selectTool(btn.dataset.tool, true));
  });

  window.addEventListener("keydown", e => {
    if (e.target.tagName === "INPUT") return;
    const map = { b: "brush", g: "fill", v: "select", e: "eraser", i: "eyedropper" };
    const k = e.key.toLowerCase();
    if (map[k]) selectTool(map[k], true);
  });

  // ---------------- Color math ----------------
  const clamp = (n, lo, hi) => Math.min(hi, Math.max(lo, n));
  function hexToRgb(hex) {
    hex = hex.replace("#", "");
    if (hex.length === 3) hex = hex.split("").map(c => c + c).join("");
    const n = parseInt(hex, 16);
    return { r: (n >> 16) & 255, g: (n >> 8) & 255, b: n & 255 };
  }
  function rgbToHex(r, g, b) {
    return "#" + [r, g, b].map(v => clamp(Math.round(v), 0, 255).toString(16).padStart(2, "0")).join("").toUpperCase();
  }
  function rgbToHsv(r, g, b) {
    r /= 255; g /= 255; b /= 255;
    const max = Math.max(r, g, b), min = Math.min(r, g, b), d = max - min;
    let h = 0;
    if (d !== 0) {
      if (max === r) h = ((g - b) / d) % 6;
      else if (max === g) h = (b - r) / d + 2;
      else h = (r - g) / d + 4;
      h *= 60; if (h < 0) h += 360;
    }
    return { h, s: max === 0 ? 0 : d / max, v: max };
  }
  function hsvToRgb(h, s, v) {
    const c = v * s, x = c * (1 - Math.abs((h / 60) % 2 - 1)), m = v - c;
    let r = 0, g = 0, b = 0;
    if (h < 60) { r = c; g = x; }
    else if (h < 120) { r = x; g = c; }
    else if (h < 180) { g = c; b = x; }
    else if (h < 240) { g = x; b = c; }
    else if (h < 300) { r = x; b = c; }
    else { r = c; b = x; }
    return { r: (r + m) * 255, g: (g + m) * 255, b: (b + m) * 255 };
  }

  let svState = { s: 0.6, v: 1 };

  function renderSV(h) {
    sv.style.background =
      "linear-gradient(to top, #000, rgba(0,0,0,0))," +
      "linear-gradient(to right, #fff, hsl(" + h + ",100%,50%))";
  }
  function commitColor() {
    const { r, g, b } = hsvToRgb(Number(hue.value), svState.s, svState.v);
    const hex = rgbToHex(r, g, b);
    state.color = hex;
    svThumb.style.left = (svState.s * 100) + "%";
    svThumb.style.top = ((1 - svState.v) * 100) + "%";
    svThumb.style.background = hex;
    colorPreview.style.background = hex;
    hexInput.value = hex;
  }
  function setColor(hex, remember) {
    hex = hex.startsWith("#") ? hex : "#" + hex;
    if (!/^#([0-9a-fA-F]{3}|[0-9a-fA-F]{6})$/.test(hex)) return;
    const { r, g, b } = hexToRgb(hex);
    const { h, s, v } = rgbToHsv(r, g, b);
    hue.value = h;
    svState = { s, v };
    renderSV(h);
    commitColor();
    if (remember) addRecent(state.color);
  }

  let svDragging = false;
  function updateFromSV(e) {
    const rect = sv.getBoundingClientRect();
    svState.s = clamp((e.clientX - rect.left) / rect.width, 0, 1);
    svState.v = 1 - clamp((e.clientY - rect.top) / rect.height, 0, 1);
    commitColor();
  }
  sv.addEventListener("pointerdown", e => { svDragging = true; sv.setPointerCapture(e.pointerId); updateFromSV(e); });
  sv.addEventListener("pointermove", e => { if (svDragging) updateFromSV(e); });
  sv.addEventListener("pointerup", () => { svDragging = false; addRecent(state.color); });
  hue.addEventListener("input", () => { renderSV(Number(hue.value)); commitColor(); });
  hexInput.addEventListener("change", () => setColor(hexInput.value.trim(), true));
  hexInput.addEventListener("keydown", e => { if (e.key === "Enter") { setColor(hexInput.value.trim(), true); hexInput.blur(); } });

  // ---------------- Recent colors (nice chips) ----------------
  function addRecent(hex) {
    hex = hex.toUpperCase();
    state.recent = [hex, ...state.recent.filter(c => c.toUpperCase() !== hex)].slice(0, 6);
    renderRecent();
  }
  function renderRecent() {
    recentEl.innerHTML = "";
    if (!state.recent.length) {
      const p = document.createElement("div");
      p.className = "recent-empty"; p.textContent = "Пока пусто";
      recentEl.appendChild(p); return;
    }
    state.recent.forEach(hex => {
      const chip = document.createElement("button");
      chip.type = "button"; chip.className = "chip"; chip.title = "Применить " + hex;
      const sw = document.createElement("span");
      sw.className = "sw"; sw.style.background = hex;
      const code = document.createElement("span");
      code.className = "code"; code.textContent = hex;
      const name = document.createElement("span");
      name.className = "name"; name.textContent = colorName(hex);
      chip.append(sw, code, name);
      chip.addEventListener("click", () => setColor(hex));
      recentEl.appendChild(chip);
    });
  }
  function colorName(hex) {
    // tiny human label helper
    const { r, g, b } = hexToRgb(hex);
    const { h, s, v } = rgbToHsv(r, g, b);
    if (s < 0.12) return v > 0.75 ? "белый" : v < 0.25 ? "чёрный" : "серый";
    if (h < 15 || h >= 345) return "красный";
    if (h < 45) return "оранжевый";
    if (h < 70) return "жёлтый";
    if (h < 160) return "зелёный";
    if (h < 200) return "бирюзовый";
    if (h < 250) return "синий";
    if (h < 290) return "фиолетовый";
    return "розовый";
  }

  // ---------------- Profile menu (above everything) ----------------
  profilePill.addEventListener("click", e => { e.stopPropagation(); profileMenu.hidden = !profileMenu.hidden; });
  profilePill.addEventListener("keydown", e => { if (e.key === "Enter" || e.key === " ") { e.preventDefault(); profileMenu.hidden = !profileMenu.hidden; } });
  document.addEventListener("click", e => {
    if (!profileMenu.hidden && !profileMenu.contains(e.target) && !profilePill.contains(e.target)) profileMenu.hidden = true;
  });
  profileMenu.querySelectorAll(".pm-item[data-name]").forEach(item => {
    item.addEventListener("click", () => {
      profileName.textContent = item.dataset.name;
      const dot = item.querySelector(".dot");
      if (dot) profileDot.style.background = getComputedStyle(dot).backgroundColor;
      profileMenu.querySelectorAll(".pm-item").forEach(i => i.classList.toggle("is-active", i === item));
      profileMenu.hidden = true;
      setStatus("Профиль: " + item.dataset.name);
    });
  });
  profileMenu.querySelector('.pm-action[data-action="new"]').addEventListener("click", () => {
    profileMenu.hidden = true; setStatus("Создание профиля (демо)");
  });

  // ---------------- Status / actions ----------------
  let statusTimer;
  function setStatus(text) {
    modeLabel.textContent = text;
    clearTimeout(statusTimer);
    statusTimer = setTimeout(() => { modeLabel.textContent = "Режим: " + (TOOL_NAMES[state.tool] || "").toLowerCase(); }, 2600);
  }
  document.getElementById("undoBtn").addEventListener("click", () => setStatus("Отменить (демо)"));
  document.getElementById("redoBtn").addEventListener("click", () => setStatus("Повторить (демо)"));
  document.getElementById("clearBtn").addEventListener("click", () => {
    keyEls.forEach((els, k) => paintKey(k, null));
    setStatus("Подсветка очищена");
  });

  // ---------------- Seed a lively first look ----------------
  function seed() {
    const map = {
      W: "#6D8CFF", A: "#6D8CFF", S: "#6D8CFF", D: "#6D8CFF",
      Q: "#8B7BFF", E: "#8B7BFF",
      Space: "#E23A2E", LeftShift: "#E23A2E", LeftCtrl: "#E23A2E",
      F1: "#31C48D", F2: "#31C48D", F3: "#31C48D", F4: "#31C48D",
    };
    Object.entries(map).forEach(([k, c]) => paintKey(k, c));
  }

  // ---------------- Web Threads background (permanent, no intro replay) ----------------
  function initThreads() {
    const canvas = document.getElementById("threadsCanvas");
    if (!canvas || !window.WebThreads) return;
    window.WebThreads.create(canvas, {
      colors: ["#5227FF", "#FF9FFC", "#6D8CFF"],
      coreColor: "#FFFFFF",
      threadCount: 9,
      spread: 0.34,
      speed: 0.16,
      frequency: 3.4,
      taper: 1,
      position: 0.5,
      pinch: 0.5,
      angle: -9,
      glow: 0.05,
      falloff: 0.65,
      thickness: 2.2,
      brightness: 0.72,
      opacity: 0.85,
      grain: 0.05,
      mirror: true,
      fade: 0,
      mouseInteraction: true,
      mouseStrength: 0.4,
    });
  }

  // ---------------- Init ----------------
  buildKeyboard();
  renderRecent();
  initThreads();
  setColor("#6D8CFF", false);
  selectTool("brush", false);
  seed();
  // position blob once layout is ready
  requestAnimationFrame(() => {
    const active = toolButtons.find(b => b.classList.contains("is-active"));
    if (active) moveBlobTo(active, false);
  });
  window.addEventListener("resize", () => {
    const active = toolButtons.find(b => b.classList.contains("is-active"));
    if (active) moveBlobTo(active, false);
  });
})();
