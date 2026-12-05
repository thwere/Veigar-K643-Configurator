/* ============================================================
   Web Threads — vanilla WebGL2 port of the React/GLSL component.
   Runs as a continuous, permanently-alive background loop
   (the one-time intro is intentionally disabled).
   Mounted inside .scene, behind the keyboard, pointer-events:none.
   ============================================================ */
(function () {
  "use strict";

  const VERT = `#version 300 es
  in vec2 aPos;
  void main() { gl_Position = vec4(aPos, 0.0, 1.0); }`;

  const FRAG = `#version 300 es
  precision highp float;
  out vec4 fragColor;

  uniform vec2  uRes;
  uniform float uTime;
  uniform vec2  uMouse;
  uniform float uMouseStrength;
  uniform vec3  uColors[6];
  uniform vec3  uCore;
  uniform float uThreadCount;
  uniform float uSpread;
  uniform float uTaper;
  uniform float uPosition;
  uniform float uPinch;
  uniform float uAngle;
  uniform float uFreq;
  uniform float uGlow;
  uniform float uFalloff;
  uniform float uThickness;
  uniform float uBrightness;
  uniform float uOpacity;
  uniform float uGrain;
  uniform float uFade;
  uniform float uMirror;

  float hash(vec2 p) {
    return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453123);
  }

  // vertical position of thread i at horizontal x
  float threadY(float x, float i, float t) {
    float seed = i * 12.9898 + 4.1414;
    float r1 = fract(sin(seed) * 43758.5453);
    float r2 = fract(sin(seed * 1.7) * 24634.6345);
    float r3 = fract(sin(seed * 2.3) * 12753.1234);
    float r4 = fract(sin(seed * 3.9) * 9137.7743);

    float base = uPosition + (r1 - 0.5) * uSpread * 2.0;
    float drift = sin(t * (0.09 + r2 * 0.12) + r3 * 6.2831) * uSpread * 0.35;
    base += drift;

    float edge = abs(x - 0.5) * 2.0;              // 0 center .. 1 edge
    float amp  = (0.018 + 0.072 * uTaper) * (0.5 + edge * 1.2) * (0.55 + r4 * 0.9);

    float speed = 0.35 + r2 * 0.6;
    float phase = r3 * 6.2831 + t * speed;
    float pin   = uPinch * 0.028 * sin((x - 0.5) * 6.2831 * 2.0 + phase * 0.6);

    float wob = sin(x * uFreq * 6.2831 + phase) * 0.72
              + sin(x * uFreq * 2.4 - phase * 0.8 + r1 * 6.2831) * 0.28;

    return base + amp * wob + pin;
  }

  void main() {
    vec2 uv = gl_FragCoord.xy / uRes;
    vec2 p = uv;
    p.x = fract(p.x * 1.0);

    float t = uTime * 0.16;
    // gentle rotation of the whole web
    float a = uAngle * 0.0174533;
    vec2 q = p - 0.5;
    q = mat2(cos(a), -sin(a), sin(a), cos(a)) * q;
    q.y = mix(q.y, abs(q.y), uMirror);
    vec2 sp = q + 0.5;

    float mx = uMouse.x;
    float myFac = (uMouse.y - 0.5) * uMouseStrength * 0.09;

    vec3 acc = vec3(0.0);
    for (int i = 0; i < 12; i++) {
      if (float(i) >= uThreadCount) break;
      float fi = float(i);

      float seed = fi * 12.9898 + 4.1414;
      float r1 = fract(sin(seed) * 43758.5453);
      float r2 = fract(sin(seed * 1.7) * 24634.6345);

      float yy = threadY(sp.x, fi, t);
      // pointer pulls threads toward the cursor
      yy += myFac * exp(-abs(sp.x - mx) * 5.0);

      float d = abs(sp.y - yy);
      float wt = uThickness * (0.55 + r1 * 0.85);
      float w = 0.0012 + 0.0055 * wt * (0.55 + 0.75 * abs(sp.x - 0.5));
      float core = w / (d + w);
      core = pow(core, 3.0);
      float halo = exp(-d * (7.0 + 9.0 * (1.0 - uFalloff)));

      float mixv = fract(fi / max(uThreadCount, 1.0) + sp.x * 0.35 + t * 0.05);
      vec3 c = mix(uColors[int(mod(fi, 6.0))], uColors[int(mod(fi + 1.0, 6.0))], mixv);
      if (uThreadCount < 1.5) c = uColors[0];

      // light pulse running along the thread
      float pulsePos = fract(t * (0.06 + r2 * 0.09) + r1);
      float pdist = abs(sp.x - pulsePos);
      pdist = min(pdist, 1.0 - pdist);
      float pulse = exp(-pdist * 22.0);

      acc += c * (core * 1.5 + halo * (0.22 + uGlow * 10.0));
      acc += c * core * pulse * 1.8;
    }

    acc = acc / max(uThreadCount, 1.0) * uBrightness * 2.0;
    // hot core along the brightest centre line
    acc += uCore * pow(max(acc.r, max(acc.g, acc.b)), 3.0) * 0.45;

    // vignette + edge fade
    float vig = smoothstep(0.95, 0.25, length((uv - 0.5) * vec2(1.15, 1.55)));
    float fadeY = mix(1.0, smoothstep(0.0, 0.35, uv.y) * smoothstep(1.0, 0.72, uv.y), uFade);
    acc *= vig * fadeY;

    // subtle film grain
    float g = hash(gl_FragCoord.xy + fract(uTime) * 91.7) - 0.5;
    acc += g * uGrain * 0.12;

    float luma = max(acc.r, max(acc.g, acc.b));
    fragColor = vec4(acc, clamp(luma * 1.15, 0.0, 1.0) * uOpacity);
  }`;

  const DEFAULTS = {
    colors: ["#5227FF", "#FF9FFC"],
    coreColor: "#FFFFFF",
    threadCount: 6,
    spread: 0.18,
    speed: 0.2,
    frequency: 5,
    taper: 1,
    position: 0.5,
    pinch: 0.5,
    angle: 0,
    glow: 0.02,
    falloff: 0.6,
    thickness: 1.1,
    brightness: 0.6,
    opacity: 1,
    mirror: true,
    grain: 0.05,
    fade: 0,
    mouseInteraction: true,
    mouseStrength: 0.5,
  };

  function hexToRgb(hex) {
    const h = hex.replace("#", "");
    const n = parseInt(h.length === 3 ? h.split("").map(c => c + c).join("") : h, 16);
    return [((n >> 16) & 255) / 255, ((n >> 8) & 255) / 255, (n & 255) / 255];
  }

  function create(canvas, opts) {
    const o = Object.assign({}, DEFAULTS, opts || {});
    const gl = canvas.getContext("webgl2", {
      alpha: true, premultipliedAlpha: true, antialias: false,
      powerPreference: "low-power",
    });
    if (!gl) return null;

    function compile(type, src) {
      const sh = gl.createShader(type);
      gl.shaderSource(sh, src);
      gl.compileShader(sh);
      if (!gl.getShaderParameter(sh, gl.COMPILE_STATUS)) {
        console.warn("[web-threads]", gl.getShaderInfoLog(sh));
        return null;
      }
      return sh;
    }

    const vs = compile(gl.VERTEX_SHADER, VERT);
    const fs = compile(gl.FRAGMENT_SHADER, FRAG);
    if (!vs || !fs) return null;

    const prog = gl.createProgram();
    gl.attachShader(prog, vs);
    gl.attachShader(prog, fs);
    gl.linkProgram(prog);
    if (!gl.getProgramParameter(prog, gl.LINK_STATUS)) {
      console.warn("[web-threads]", gl.getProgramInfoLog(prog));
      return null;
    }
    gl.useProgram(prog);

    // fullscreen triangle
    const buf = gl.createBuffer();
    gl.bindBuffer(gl.ARRAY_BUFFER, buf);
    gl.bufferData(gl.ARRAY_BUFFER, new Float32Array([-1, -1, 3, -1, -1, 3]), gl.STATIC_DRAW);
    const loc = gl.getAttribLocation(prog, "aPos");
    gl.enableVertexAttribArray(loc);
    gl.vertexAttribPointer(loc, 2, gl.FLOAT, false, 0, 0);

    const U = {};
    ["uRes", "uTime", "uMouse", "uMouseStrength", "uColors", "uCore", "uThreadCount",
      "uSpread", "uTaper", "uPosition", "uPinch", "uAngle", "uFreq", "uGlow",
      "uFalloff", "uThickness", "uBrightness", "uOpacity", "uGrain", "uFade", "uMirror"]
      .forEach(n => { U[n] = gl.getUniformLocation(prog, n); });

    // palette -> 6 slots so the shader can interpolate smoothly
    const rgb = o.colors.map(hexToRgb);
    const palette = new Float32Array(18);
    for (let i = 0; i < 6; i++) {
      const c = rgb[i % rgb.length];
      palette[i * 3] = c[0]; palette[i * 3 + 1] = c[1]; palette[i * 3 + 2] = c[2];
    }
    const core = hexToRgb(o.coreColor);

    gl.uniform3fv(U.uColors, palette);
    gl.uniform3fv(U.uCore, core);
    gl.uniform1f(U.uThreadCount, o.threadCount);
    gl.uniform1f(U.uSpread, o.spread);
    gl.uniform1f(U.uTaper, o.taper);
    gl.uniform1f(U.uPosition, o.position);
    gl.uniform1f(U.uPinch, o.pinch);
    gl.uniform1f(U.uAngle, o.angle);
    gl.uniform1f(U.uFreq, o.frequency);
    gl.uniform1f(U.uGlow, o.glow);
    gl.uniform1f(U.uFalloff, o.falloff);
    gl.uniform1f(U.uThickness, o.thickness);
    gl.uniform1f(U.uBrightness, o.brightness);
    gl.uniform1f(U.uOpacity, o.opacity);
    gl.uniform1f(U.uGrain, o.grain);
    gl.uniform1f(U.uFade, o.fade);
    gl.uniform1f(U.uMirror, o.mirror ? 1 : 0);
    gl.uniform1f(U.uMouseStrength, o.mouseInteraction ? o.mouseStrength : 0);

    const dpr = Math.min(window.devicePixelRatio || 1, 2);
    let w = 1, h = 1;

    function resize() {
      const r = canvas.getBoundingClientRect();
      w = Math.max(1, Math.round(r.width * dpr));
      h = Math.max(1, Math.round(r.height * dpr));
      if (canvas.width !== w || canvas.height !== h) {
        canvas.width = w; canvas.height = h;
      }
      gl.viewport(0, 0, w, h);
      gl.uniform2f(U.uRes, w, h);
    }
    resize();
    if (typeof ResizeObserver !== "undefined") {
      new ResizeObserver(resize).observe(canvas);
    } else {
      window.addEventListener("resize", resize);
    }

    // pointer (in uv space, y up)
    const mouse = { x: 0.5, y: 0.5 };
    if (o.mouseInteraction) {
      const scene = canvas.parentElement;
      scene.addEventListener("pointermove", e => {
        const r = canvas.getBoundingClientRect();
        mouse.x = (e.clientX - r.left) / r.width;
        mouse.y = 1 - (e.clientY - r.top) / r.height;
        gl.uniform2f(U.uMouse, mouse.x, mouse.y);
      });
    }
    gl.uniform2f(U.uMouse, 0.5, 0.5);

    const reduced = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
    let time = 0, last = performance.now(), raf = 0, visible = true;

    function frame(now) {
      const dt = Math.min((now - last) / 1000, 0.05);
      last = now;
      if (!reduced) time += dt * (0.5 + o.speed * 2.5);
      gl.uniform1f(U.uTime, time);
      gl.drawArrays(gl.TRIANGLES, 0, 3);
      if (visible) raf = requestAnimationFrame(frame);
    }

    // never freeze forever: keep a single loop, pause only when hidden
    document.addEventListener("visibilitychange", () => {
      visible = !document.hidden;
      if (visible) {
        last = performance.now();
        cancelAnimationFrame(raf);
        raf = requestAnimationFrame(frame);
      } else {
        cancelAnimationFrame(raf);
      }
    });

    raf = requestAnimationFrame(frame);
    return { canvas, gl, resize };
  }

  window.WebThreads = { create };
})();
