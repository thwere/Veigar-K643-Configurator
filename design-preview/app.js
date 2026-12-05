/* ============================================================
   Veigar K643 Configurator — Design Preview logic
   Pure vanilla JS. No dependencies.
   ============================================================ */
(function () {
  "use strict";

  // ---------------- Theme metadata ----------------
  const THEMES = {
    a: {
      name: "A · Obsidian",
      desc: "Холодный графит с синим акцентом. Текущее направление проекта, но с вычищенной сеткой, типографикой и радиус-шкалой.",
      tokens: { accent: "#6d8cff", bg: "#14161c", panel: "#1c1f27" },
      list: [
        "Акцент #6D8CFF — узнаваемый «софтовый» синий, не конкурирует с подсветкой клавиш.",
        "Плоские поверхности, тонкие бордеры, минимум свечения.",
        "Активный инструмент — заливка акцентом (как в текущем билде).",
        "Радиусы: 6 / 10 / 16 px.",
      ],
    },
    b: {
      name: "B · Crimson",
      desc: "Бренд-красный Redragon как основной акцент на тёплом графите. Более «геймерский» характер, ближе к упаковке бренда.",
      tokens: { accent: "#e23a2e", bg: "#17130f", panel: "#1f1915" },
      list: [
        "Акцент #E23A2E — бренд-красный, согласован с логотипом.",
        "Тёплые нейтрали вместо холодного графита.",
        "Хорошо читается в тёмной комнате, но красный акцент менее нейтрален для длительной работы.",
        "Радиусы: 6 / 10 / 16 px.",
      ],
    },
    c: {
      name: "C · Studio",
      desc: "Почти чёрный графит + янтарный акцент. Профессиональный «студийный» вид, сильнее контраст между панелями и сценой.",
      tokens: { accent: "#f0a929", bg: "#0f1115", panel: "#15181e" },
      list: [
        "Акцент #F0A929 — тёплый янтарь, отлично отделяет активные элементы от холодных клавиш.",
        "Самый тёмный фон и самый высокий контраст панелей.",
        "Чуть крупнее радиусы (8 / 12 / 18 px) — мягче, «продуктовее».",
        "Риск: янтарь может спорить с жёлтой подсветкой клавиш.",
      ],
    },
    d: {
      name: "D · Porcelain",
      desc: "Светлая тема. Чистый «бумажный» интерфейс для дневной работы и презентаций. Проверка, что дизайн держится и в свете.",
      tokens: { accent: "#3d6bff", bg: "#eef0f4", panel: "#ffffff" },
      list: [
        "Светлые поверхности, синий акцент, мягкие тени.",
        "Клавиши — белые с тонким бордером; подсветка читается как реальная.",
        "Проверяет контраст типографики и состояний вне тёмной темы.",
        "Не обязательна для релиза, но полезна как стресс-тест системы токенов.",
      ],
    },
  };

  // ---------------- Key labels (compact, RU-friendly) ----------------
  const LABELS = {
    Escape: "Esc", Back: "⌫", Tab: "Tab", Capital: "Caps", Return: "Enter",
    LeftShift: "Shift", RightShift: "Shift", LeftCtrl: "Ctrl", RightCtrl: "Ctrl",
    LWin: "Win", LeftAlt: "Alt", RightAlt: "Alt", Space: "Пробел", Fn: "Fn",
    Up: "↑", Down: "↓", Left: "←", Right: "→",
    Oem3: "`", OemMinus: "-", OemPlus: "=", OemOpenBrackets: "[", Oem6: "]",
    Oem5: "\\", Oem1: ";", OemQuotes: "'", OemComma: ",", OemPeriod: ".",
    OemQuestion: "/", PrtSc: "PrtSc", Subtract: "−", Add: "+",
    Divide: "÷", Multiply: "×", Decimal: ".", NumLock: "Num",
    D0: "0", D1: "1", D2: "2", D3: "3", D4: "4", D5: "5", D6: "6",
    D7: "7", D8: "8", D9: "9",
  };
  for (let i = 1; i <= 9; i++) LABELS["NumPad" + i] = String(i);
  LABELS.NumPad0 = "0";

  function labelFor(k) {
    if (LABELS[k]) return LABELS[k];
    if (/^NumPad/.test(k)) return k.replace("NumPad", "");
    if (/^F\d+$/.test(k)) return k;
    return k.length === 1 ? k : k;
  }

  // ---------------- State ----------------
  const state = {
    tool: "brush",
    color: "#6D8CFF",
    glow: 14,
    painted: new Map(),   // key -> color
    recent: ["#6D8CFF", "#E23A2E", "#B36DE8", "#31C48D", "#F0A929"],
    quick: ["#D51E25", "#6D8CFF", "#8B7BFF", "#31C48D", "#F0A929", "#22B8CF", "#E85D9E", "#FFFFFF"],
    isPainting: false,
    theme: "a",
  };

  // ---------------- DOM refs ----------------
  const board = document.getElementById("board");
  const panel = document.getElementById("panel");
  const panelToggle = document.getElementById("panelToggle");
  const toolTitle = document.getElementById("toolTitle");
  const colorSectionLabel = document.getElementById("colorSectionLabel");
  const modeLabel = document.getElementById("modeLabel");
  const statusEl = document.getElementById("status");
  const sv = document.getElementById("sv");
  const svThumb = document.getElementById("svThumb");
  const hue = document.getElementById("hue");
  const colorPreview = document.getElementById("colorPreview");
  const hexInput = document.getElementById("hexInput");
  const recentEl = document.getElementById("recent");
  const quickEl = document.getElementById("quick");
  const profilePill = document.getElementById("profilePill");
  const profileMenu = document.getElementById("profileMenu");
  const profileName = document.getElementById("profileName");
  const profileDot = document.getElementById("profileDot");

  // ---------------- Color helpers ----------------
  function clamp(n, lo, hi) { return Math.min(hi, Math.max(lo, n)); }

  function hexToRgb(hex) {
    hex = hex.replace("#", "");
    if (hex.length === 3) hex = hex.split("").map(c => c + c).join("");
    const n = parseInt(hex, 16);
    return { r: (n >> 16) & 255, g: (n >> 8) & 255, b: n & 255 };
  }
  function rgbToHex(r, g, b) {
    return "#" + [r, g, b].map(v => clamp(Math.round(v), 0, 255).toString(16).padStart(2, "0")).join("");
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
  function looksLight(hex) {
    const { r, g, b } = hexToRgb(hex);
    return (0.299 * r + 0.587 * g + 0.114 * b) > 170;
  }

  // ---------------- Build the keyboard ----------------
  function buildBoard() {
    board.innerHTML = "";
    const W = window.VK_BOARD.width, H = window.VK_BOARD.height;
    window.VK_KEYS.forEach(def => {
      const el = document.createElement("button");
      el.type = "button";
      el.className = "key";
      el.dataset.key = def.k;
      el.style.left = (def.x / W * 100) + "%";
      el.style.top = (def.y / H * 100) + "%";
      el.style.width = (def.w / W * 100) + "%";
      el.style.height = (def.h / H * 100) + "%";
      el.textContent = labelFor(def.k);
      el.title = def.k;
      board.appendChild(el);
    });
  }

  // ---------------- Painting ----------------
  function keyAt(el) {
    return el && el.closest ? el.closest(".key") : null;
  }

  function paintKey(el, color) {
    if (!el) return;
    const k = el.dataset.key;
    if (color) {
      state.painted.set(k, color);
      el.classList.add("painted");
      if (looksLight(color)) el.classList.add("light-key");
      else el.classList.remove("light-key");
      el.style.setProperty("--kc", color);
      el.style.setProperty("--kglow", state.glow);
    } else {
      state.painted.delete(k);
      el.classList.remove("painted", "light-key", "sel");
      el.style.removeProperty("--kc");
    }
  }

  function applyTool(el) {
    if (!el) return;
    switch (state.tool) {
      case "brush": paintKey(el, state.color); break;
      case "fill": paintGroup(el, state.color); break;
      case "eraser": paintKey(el, null); break;
      case "eyedropper": {
        const c = state.painted.get(el.dataset.key);
        if (c) setColor(c); 
        setStatus(c ? "Цвет снят: " + c : "Клавиша не закрашена");
        break;
      }
      case "select": toggleSelect(el); break;
      default: paintKey(el, state.color);
    }
  }

  // Simple "fill" = whole keyboard of same key family row for demo feel
  function paintGroup(el, color) {
    const key = el.dataset.key;
    const row = rowOf(key);
    if (!row) { paintKey(el, color); return; }
    board.querySelectorAll(".key").forEach(k => {
      if (rowOf(k.dataset.key) === row) paintKey(k, color);
    });
    setStatus("Залита группа: " + row);
  }

  function rowOf(key) {
    if (/^F\d+$|^Escape$|^PrtSc$|^Subtract$|^Add$/.test(key)) return "function-row";
    if (/^NumPad|^NumLock$|^Divide$|^Multiply$|^Decimal$/.test(key)) return "numpad";
    if (/^(D\d|Oem3|OemMinus|OemPlus|Back)$/.test(key)) return "digits";
    if (/^(Tab|Q|W|E|R|T|Y|U|I|O|P|OemOpenBrackets|Oem6|Oem5)$/.test(key)) return "qwerty";
    if (/^(Capital|A|S|D|F|G|H|J|K|L|Oem1|OemQuotes|Return)$/.test(key)) return "home";
    if (/^(LeftShift|Z|X|C|V|B|N|M|OemComma|OemPeriod|OemQuestion|RightShift)$/.test(key)) return "shift";
    if (/^(LeftCtrl|LWin|LeftAlt|Space|RightAlt|RightCtrl|Fn|Left|Down|Right|Up)$/.test(key)) return "bottom";
    return null;
  }

  function toggleSelect(el) {
    el.classList.toggle("sel");
    const n = board.querySelectorAll(".key.sel").length;
    setStatus(n ? ("Выделено клавиш: " + n) : "Выделение снято");
  }

  // Pointer events (paint on drag)
  board.addEventListener("pointerdown", e => {
    const el = keyAt(e.target);
    if (!el) return;
    e.preventDefault();
    state.isPainting = true;
    if (state.tool === "fill" || state.tool === "eyedropper" || state.tool === "select") {
      applyTool(el);
      state.isPainting = false;
      return;
    }
    applyTool(el);
  });
  board.addEventListener("pointerover", e => {
    if (!state.isPainting) return;
    if (state.tool === "brush" || state.tool === "eraser") {
      const el = keyAt(e.target);
      if (el) applyTool(el);
    }
  });
  window.addEventListener("pointerup", () => { state.isPainting = false; });
  board.addEventListener("contextmenu", e => {
    const el = keyAt(e.target);
    if (!el) return;
    e.preventDefault();
    paintKey(el, null);
  });

  // ---------------- Tools ----------------
  const TOOL_NAMES = { brush: "КИСТЬ", fill: "ЗАЛИВКА", select: "ВЫДЕЛЕНИЕ", eraser: "ЛАСТИК", eyedropper: "ПИПЕТКА", physical: "ФИЗ. ВВОД" };
  const TOOL_HINTS = {
    brush: "Клик или протяжка по клавишам — закрасить",
    fill: "Клик — залить всю группу клавиш",
    select: "Клик — выделить/снять клавишу",
    eraser: "Клик или протяжка — стереть подсветку",
    eyedropper: "Клик по закрашенной клавише — взять её цвет",
    physical: "Подсветка в реальном времени с устройства",
  };

  document.querySelectorAll(".tbtn").forEach(btn => {
    btn.addEventListener("click", () => {
      state.tool = btn.dataset.tool;
      document.querySelectorAll(".tbtn").forEach(b => b.classList.toggle("is-active", b === btn));
      toolTitle.textContent = TOOL_NAMES[state.tool] || "ИНСТРУМЕНТ";
      modeLabel.textContent = "Режим: " + (TOOL_NAMES[state.tool] || "").toLowerCase();
      const cap = document.querySelector(".bc-hint");
      if (cap) cap.textContent = TOOL_HINTS[state.tool] || "";
      colorSectionLabel.textContent = state.tool === "eraser" ? "ЛАСТИК"
        : state.tool === "eyedropper" ? "ПИПЕТКА"
        : state.tool === "select" ? "ВЫДЕЛЕНИЕ"
        : "ЦВЕТ КИСТИ";
      setStatus("Инструмент: " + (TOOL_NAMES[state.tool] || ""));
    });
  });

  // Keyboard shortcuts
  window.addEventListener("keydown", e => {
    if (e.target.tagName === "INPUT") return;
    const map = { b: "brush", g: "fill", v: "select", e: "eraser", i: "eyedropper" };
    const k = e.key.toLowerCase();
    if (map[k]) {
      const btn = document.querySelector('.tbtn[data-tool="' + map[k] + '"]');
      if (btn) btn.click();
    }
    if (k === "escape") {
      board.querySelectorAll(".key.sel").forEach(e2 => e2.classList.remove("sel"));
      setStatus("Выделение снято");
    }
  });

  // ---------------- Color UI ----------------
  function setColor(hex, remember) {
    hex = hex.startsWith("#") ? hex : "#" + hex;
    if (!/^#([0-9a-fA-F]{3}|[0-9a-fA-F]{6})$/.test(hex)) return;
    state.color = hex.toUpperCase();
    const { r, g, b } = hexToRgb(hex);
    const { h, s, v } = rgbToHsv(r, g, b);
    hue.value = h;
    svState.s = s;
    svState.v = v;
    renderSV(h);
    positionThumb(s, v);
    colorPreview.style.background = hex;
    hexInput.value = hex.toUpperCase();
    if (remember) addRecent(state.color);
  }

  function renderSV(h) {
    sv.style.background =
      "linear-gradient(to top, #000, rgba(0,0,0,0))," +
      "linear-gradient(to right, #fff, hsl(" + h + ",100%,50%))";
  }

  function positionThumb(s, v) {
    svThumb.style.left = (s * 100) + "%";
    svThumb.style.top = ((1 - v) * 100) + "%";
    svThumb.style.background = state.color;
  }

  let svDragging = false;
  let svState = { s: 0.6, v: 1 }; // current saturation/value

  function commitColor() {
    const { r, g, b } = hsvToRgb(Number(hue.value), svState.s, svState.v);
    const hex = rgbToHex(r, g, b);
    state.color = hex;
    positionThumb(svState.s, svState.v);
    colorPreview.style.background = hex;
    hexInput.value = hex;
  }

  function updateFromSV(e) {
    const rect = sv.getBoundingClientRect();
    svState.s = clamp((e.clientX - rect.left) / rect.width, 0, 1);
    svState.v = 1 - clamp((e.clientY - rect.top) / rect.height, 0, 1);
    commitColor();
  }
  sv.addEventListener("pointerdown", e => { svDragging = true; sv.setPointerCapture(e.pointerId); updateFromSV(e); });
  sv.addEventListener("pointermove", e => { if (svDragging) updateFromSV(e); });
  sv.addEventListener("pointerup", () => { svDragging = false; addRecent(state.color); });
  hue.addEventListener("input", () => {
    renderSV(Number(hue.value));
    commitColor();
  });
  hexInput.addEventListener("change", () => setColor(hexInput.value.trim(), true));
  hexInput.addEventListener("keydown", e => { if (e.key === "Enter") { setColor(hexInput.value.trim(), true); hexInput.blur(); } });

  function addRecent(hex) {
    state.recent = [hex, ...state.recent.filter(c => c.toUpperCase() !== hex.toUpperCase())].slice(0, 8);
    renderRecent();
  }
  function renderRecent() {
    recentEl.innerHTML = "";
    state.recent.forEach(c => {
      const d = document.createElement("button");
      d.type = "button";
      d.className = "rc";
      d.style.background = c;
      d.title = c;
      d.addEventListener("click", () => setColor(c));
      recentEl.appendChild(d);
    });
  }
  function renderQuick() {
    quickEl.innerHTML = "";
    state.quick.forEach(c => {
      const d = document.createElement("button");
      d.type = "button";
      d.className = "qs";
      d.style.background = c;
      d.title = c;
      d.addEventListener("click", () => setColor(c, true));
      quickEl.appendChild(d);
    });
  }

  // ---------------- Panel collapse ----------------
  panelToggle.addEventListener("click", () => {
    panel.classList.toggle("collapsed");
    panelToggle.textContent = panel.classList.contains("collapsed") ? "‹" : "›";
  });

  // ---------------- Profile menu ----------------
  profilePill.addEventListener("click", e => {
    if (e.target.closest(".profile-more")) return;
    profileMenu.hidden = !profileMenu.hidden;
  });
  document.querySelector(".profile-more").addEventListener("click", e => {
    e.stopPropagation();
    profileMenu.hidden = !profileMenu.hidden;
  });
  document.addEventListener("click", e => {
    if (!profileMenu.contains(e.target) && !profilePill.contains(e.target)) profileMenu.hidden = true;
  });
  profileMenu.querySelectorAll(".pm-item[data-name]").forEach(item => {
    item.addEventListener("click", () => {
      profileName.textContent = item.dataset.name;
      const dot = item.querySelector(".dot");
      if (dot) profileDot.style.background = dot.style.background;
      profileMenu.querySelectorAll(".pm-item").forEach(i => i.classList.toggle("is-active", i === item));
      profileMenu.hidden = true;
      setStatus("Профиль: " + item.dataset.name);
    });
  });
  profileMenu.querySelector('.pm-action[data-action="new"]').addEventListener("click", () => {
    profileMenu.hidden = true;
    setStatus("Создание профиля (демо)");
  });

  // ---------------- Status ----------------
  let statusTimer;
  function setStatus(text) {
    statusEl.textContent = text;
    clearTimeout(statusTimer);
    statusTimer = setTimeout(() => { statusEl.textContent = "Готово"; }, 2600);
  }

  // ---------------- Undo / clear (demo) ----------------
  document.getElementById("undoBtn").addEventListener("click", () => setStatus("Отменить (демо)"));
  document.getElementById("redoBtn").addEventListener("click", () => setStatus("Повторить (демо)"));
  document.getElementById("clearBtn").addEventListener("click", () => {
    state.painted.clear();
    board.querySelectorAll(".key").forEach(k => k.classList.remove("painted", "light-key", "sel"));
    setStatus("Подсветка очищена");
  });

  // ---------------- Themes ----------------
  const notes = document.getElementById("notes");
  const notesTitle = document.getElementById("notesTitle");
  const notesDesc = document.getElementById("notesDesc");
  const notesList = document.getElementById("notesList");
  const tkAccent = document.getElementById("tkAccent");
  const tkBg = document.getElementById("tkBg");
  const tkPanel = document.getElementById("tkPanel");
  const tkAccentHex = document.getElementById("tkAccentHex");
  const tkBgHex = document.getElementById("tkBgHex");
  const tkPanelHex = document.getElementById("tkPanelHex");

  function applyTheme(id) {
    state.theme = id;
    document.documentElement.setAttribute("data-theme", id);
    document.querySelectorAll(".variant-btn").forEach(b => b.classList.toggle("is-active", b.dataset.theme === id));
    // Re-apply key labels color for light theme clarity handled by CSS
    renderNotes();
  }

  function renderNotes() {
    const t = THEMES[state.theme];
    notesTitle.textContent = t.name;
    notesDesc.textContent = t.desc;
    notesList.innerHTML = "";
    t.list.forEach(x => { const li = document.createElement("li"); li.textContent = x; notesList.appendChild(li); });
    tkAccent.style.background = t.tokens.accent; tkAccentHex.textContent = t.tokens.accent;
    tkBg.style.background = t.tokens.bg; tkBgHex.textContent = t.tokens.bg;
    tkPanel.style.background = t.tokens.panel; tkPanelHex.textContent = t.tokens.panel;
  }

  document.querySelectorAll(".variant-btn").forEach(b => {
    b.addEventListener("click", () => applyTheme(b.dataset.theme));
  });
  document.getElementById("notesToggle").addEventListener("click", () => { notes.hidden = false; renderNotes(); });
  document.getElementById("notesClose").addEventListener("click", () => { notes.hidden = true; });
  notes.addEventListener("click", e => { if (e.target === notes) notes.hidden = true; });

  // ---------------- Seed a few painted keys for a lively first look ----------------
  function seed() {
    const seedMap = {
      W: "#6D8CFF", A: "#6D8CFF", S: "#6D8CFF", D: "#6D8CFF",
      Q: "#8B7BFF", E: "#8B7BFF",
      Space: "#E23A2E", LeftShift: "#E23A2E", LeftCtrl: "#E23A2E",
      F1: "#31C48D", F2: "#31C48D", F3: "#31C48D", F4: "#31C48D",
    };
    Object.entries(seedMap).forEach(([k, c]) => {
      const el = board.querySelector('.key[data-key="' + k + '"]');
      if (el) paintKey(el, c);
    });
  }

  // ---------------- Init ----------------
  buildBoard();
  renderRecent();
  renderQuick();
  setColor("#6D8CFF", false);
  applyTheme("a");
  seed();
  setStatus("Готово");
})();
