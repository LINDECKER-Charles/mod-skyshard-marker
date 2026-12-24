// Everything that follows the 3D camera: quest markers, compass, riddles, counters. A pure function of the film's time.
(() => {
  const { START, FPS, TRACKS, ART, COMPASS, HOLD_COLOURS, RIDDLES, TEXT, SCENARIO } = window.FILM;
  const canvas = document.getElementById("overlay");
  const ctx = canvas.getContext("2d");
  const PICTURE = { y: 138, w: 1920, h: 804 };
  const images = {};
  const load = (name) =>
    new Promise((done, fail) => {
      const im = new Image();
      im.onload = () => done((images[name] = im));
      im.onerror = () => fail(new Error(`missing assets/${name}.png`));
      im.src = `assets/${name}.png`;
    });

  const clamp = (v, a = 0, b = 1) => Math.min(b, Math.max(a, v));
  const smooth = (t, a, b) => { const k = clamp((t - a) / (b - a)); return k * k * (3 - 2 * k); };
  const backOut = (k) => { const c = 2.2; return 1 + (c + 1) * (k - 1) ** 3 + c * (k - 1) ** 2; };
  const between = (t, a, b, soft = 0.3) => smooth(t, a, a + soft) * (1 - smooth(t, b - soft, b));

  // Place of a Skyshard in the picture at film time t, interpolated between frames; null behind the camera.
  function spot(shot, t, i, offset = 0) {
    const track = TRACKS[shot];
    const f = clamp((t - START[shot] + offset) * FPS, 0, track.frames.length - 1);
    const a = track.frames[Math.floor(f)], b = track.frames[Math.min(Math.floor(f) + 1, track.frames.length - 1)];
    const k = f - Math.floor(f), j = track.index[i];
    if (a.x[j] === null || b.x[j] === null) return null;
    return { x: (a.x[j] + (b.x[j] - a.x[j]) * k) * PICTURE.w, y: PICTURE.y + (a.y[j] + (b.y[j] - a.y[j]) * k) * PICTURE.h, d: a.d[j] };
  }

  function glow(x, y, r, colour, alpha) {
    const g = ctx.createRadialGradient(x, y, 0, x, y, r);
    g.addColorStop(0, `rgba(${colour},${alpha})`);
    g.addColorStop(0.35, `rgba(${colour},${alpha * 0.32})`);
    g.addColorStop(1, `rgba(${colour},0)`);
    ctx.fillStyle = g;
    ctx.fillRect(x - r, y - r, 2 * r, 2 * r);
  }

  // The quest marker of the game, its point on (x, y). `age`: seconds since it appeared.
  function marker(x, y, height, age, { alpha = 1, art = "marker", colour = "150,210,255", ring = true } = {}) {
    if (age <= 0 || alpha <= 0) return;
    const im = images[art], k = age < 0.42 ? Math.max(0, backOut(age / 0.42)) : 1;
    const h = height * k, w = (h * im.width) / im.height;
    glow(x, y - h * 0.5, height * 1.5, colour, alpha * (0.22 + 0.75 * Math.exp(-age * 3.2)));
    if (ring && age < 0.75) {
      const r = age / 0.75;
      ctx.strokeStyle = `rgba(${colour},${alpha * (1 - r) ** 1.6})`;
      ctx.lineWidth = 3.5 * (1 - r) + 0.5;
      ctx.beginPath();
      ctx.ellipse(x, y, height * 1.25 * Math.sqrt(r), height * 0.5 * Math.sqrt(r), 0, 0, Math.PI * 2);
      ctx.stroke();
    }
    ctx.globalAlpha = alpha * clamp(age / 0.12);
    ctx.drawImage(im, x - w / 2, y - h * 0.985, w, h);
    ctx.globalAlpha = 1;
  }

  function text(s, x, y, size, { font = "Game Light", align = "left", colour = "242,243,241", alpha = 1, shadow = 14, spacing = 0 } = {}) {
    if (alpha <= 0) return;
    ctx.font = `${size}px "${font}"`;
    ctx.textAlign = align;
    ctx.textBaseline = "alphabetic";
    ctx.letterSpacing = `${spacing}px`;
    ctx.shadowColor = `rgba(0,6,14,${0.9 * alpha})`;
    ctx.shadowBlur = shadow;
    ctx.fillStyle = `rgba(${colour},${alpha})`;
    ctx.fillText(s, x, y);
    ctx.shadowBlur = 0;
    ctx.letterSpacing = "0px";
  }

  // Compass of the game's HUD: frame, scrolling letters and quest markers, laid out as its movie does.
  function compass(t, headingAt, bearings, alpha, slide) {
    if (alpha <= 0) return;
    const s = 0.92, k = 3 * s, cx = 960, cy = 69 - 60 * (1 - slide);
    const { north, ppd, x0, w } = COMPASS;
    const put = (name, x) => {
      const a = ART[name];
      ctx.drawImage(images[name], x - a.ox * s, cy - a.oy * s, a.w * s, a.h * s);
    };
    ctx.globalAlpha = alpha;
    put("compass-frame", cx + k);
    ctx.save();
    ctx.beginPath();
    ctx.rect(cx + x0 * k, 0, w * k, 138);
    ctx.clip();
    for (const turn of [-360, 0, 360]) put("compass-strip", cx - (north + (headingAt + turn) * ppd) * k);
    for (const { bearing, life } of bearings) {
      const x = cx + (((bearing - headingAt + 540) % 360) - 180) * ppd * k;
      if (life <= 0) continue;
      ctx.globalAlpha = alpha * life;
      glow(x, cy, 46, "150,210,255", 0.35 * life);
      put("compass-quest", x);
    }
    ctx.restore();
    ctx.globalAlpha = 1;
  }

  // ---------------------------------------------------------------- the riddles pile up
  // Eight rows, four above the title and four below; three riddles side by side on each, in a shuffled order.
  let pile = [];
  function layPile() {
    const all = RIDDLES.pile.map((riddle, i, list) => {
      const size = 35 + 4 * Math.sin(i * 4.3), row = [2, 5, 1, 6, 3, 4, 0, 7][i % 8];
      ctx.font = `${size}px "Game Hand"`;
      return { riddle, size, row, order: (row * 2 + (row > 3) + (i >> 3)) % 3, w: ctx.measureText(riddle).width, at: 7.7 + 5.9 * (i / (list.length - 1)) ** 0.72 };
    });
    for (let row = 0; row < 8; row++) {
      const line = all.filter((r) => r.row === row).sort((a, b) => a.order - b.order);
      const gap = Math.max(46, (1820 - line.reduce((sum, r) => sum + r.w, 0)) / line.length);
      let x = 960 - (line.reduce((sum, r) => sum + r.w, 0) + gap * (line.length - 1)) / 2 + 60 * Math.sin(row * 2.4);
      for (const r of line) {
        r.x = x + r.w / 2;
        r.y = (row < 4 ? 206 + 66 * row : 712 + 62 * (row - 4)) + 7 * Math.sin(r.x);
        x += r.w + gap;
      }
      const first = line.reduce((a, b) => (b.at < a.at ? b : a));  // the first one to appear is read in full
      const inside = Math.min(1850 - first.w / 2, Math.max(70 + first.w / 2, first.x)) - first.x;
      for (const r of line) r.x += inside;
    }
    pile = all;
  }
  function riddles(t) {
    if (t < 7.6 || t > 14.4) return;
    const out = 1 - smooth(t, 13.8, 14.25);
    for (const r of pile) {
      const age = t - r.at;
      if (age <= 0) continue;
      const alpha = smooth(age, 0, 0.25) * (0.42 + 0.5 * Math.exp(-age * 1.1)) * out;
      text(r.riddle, r.x + age * 6 * Math.sign(r.x - 960), r.y, r.size, { font: "Game Hand", align: "center", colour: "241,228,196", alpha });
    }
  }

  // ---------------------------------------------------------------- the crystal and its marker
  function hero(t) {
    if (t < 17.4 || t >= 23.4) return;
    const p = spot("shard", t, 0);
    if (!p) return;
    const fall = clamp((t - 17.55) / 0.45), landed = t - 18;
    const y = p.y - 26 - (1 - fall ** 2.6) * 620 + (landed > 0 ? 5 * Math.sin(landed * 2.2) : 0);
    const squash = landed > 0 ? 1 + 0.16 * Math.exp(-landed * 7) * Math.cos(landed * 26) : 1;
    const h = 168 * squash, w = (168 / squash) * (images.marker.width / images.marker.height);
    const alpha = smooth(t, 17.55, 17.75) * (1 - smooth(t, 23.1, 23.35));
    if (landed > 0 && landed < 1.3) {
      const r = landed / 1.3;
      ctx.strokeStyle = `rgba(170,220,255,${(1 - r) ** 1.8 * 0.9})`;
      ctx.lineWidth = 7 * (1 - r) + 0.5;
      ctx.beginPath();
      ctx.ellipse(p.x, p.y + 8, 560 * r ** 0.55, 120 * r ** 0.55, 0, 0, Math.PI * 2);
      ctx.stroke();
    }
    glow(p.x, y - h / 2, 270, "150,210,255", alpha * (0.3 + 0.6 * Math.exp(-Math.max(landed, 0) * 2.5)));
    ctx.globalAlpha = alpha;
    ctx.drawImage(images.marker, p.x - w / 2, y - h, w, h);
    ctx.globalAlpha = 1;
  }

  // ---------------------------------------------------------------- Whiterun: seventeen left
  function whiterun(t) {
    if (t < 28 || t >= 37.8) return;
    const born = TRACKS.whiterun.born;
    let count = 0;
    SCENARIO.whiterun.map((i) => ({ i, p: spot("whiterun", t, i), age: t - START.whiterun - born[TRACKS.whiterun.index[i]] }))
      .sort((a, b) => (b.p?.d ?? 0) - (a.p?.d ?? 0))
      .forEach(({ i, p, age }) => {
        if (age > 0) count += 1;
        if (p) marker(p.x, p.y, 58, age);
      });
    const alpha = between(t, 30.55, 35.1, 0.2);
    text(String(count), 214, 850, 210, { font: "Game", align: "center", alpha });
    text(TEXT.left, 330, 850, 58, { alpha });
    const summit = SCENARIO.summit, p = spot("whiterun", t, summit);
    if (p) text(RIDDLES.summit, Math.min(p.x + 40, 1800), p.y - 78, 38, { font: "Game Hand", align: "right", colour: "241,228,196", alpha: between(t, 35.4, 37.65) });
  }

  // ---------------------------------------------------------------- the river again, with the compass
  const BACK = 3.6, ABSORBED = 46.8;
  function hud(t) {
    if (t < 37.8 || t >= 48.6) return;
    const track = TRACKS.river, f = clamp((t - 37.8 + BACK) * FPS, 0, track.frames.length - 1);
    const a = track.frames[Math.floor(f)], b = track.frames[Math.min(Math.floor(f) + 1, track.frames.length - 1)], k = f - Math.floor(f);
    const turn = (p, q) => p + ((((q - p + 540) % 360) - 180) * k);
    const target = SCENARIO.shack, gone = 1 - smooth(t, ABSORBED, ABSORBED + 0.3);
    const marks = SCENARIO.eastmarch.map((i) => ({ bearing: turn(a.bearing[track.index[i]], b.bearing[track.index[i]]), life: i === target ? gone : 1 }));
    const slide = smooth(t, 38.3, 38.9);
    compass(t, turn(a.heading, b.heading), marks, slide * (1 - smooth(t, 48.3, 48.6)), slide);
  }
  function river(t) {
    if (t < 37.8 || t >= 48.6) return;
    const target = SCENARIO.shack, gone = 1 - smooth(t, ABSORBED, ABSORBED + 0.3);
    const p = spot("river", t, target, BACK - 37.8 + START.river);
    if (p) marker(p.x, p.y - clamp(34000 / p.d, 8, 120), 92, t - 38.4, { alpha: gone });
    if (p && t > ABSORBED && t < ABSORBED + 1) {
      const r = t - ABSORBED;
      ctx.strokeStyle = `rgba(170,220,255,${(1 - r) ** 1.6})`;
      ctx.lineWidth = 8 * (1 - r) + 0.5;
      ctx.beginPath();
      ctx.arc(p.x, p.y, 620 * Math.sqrt(r), 0, Math.PI * 2);
      ctx.stroke();
    }
  }

  // ---------------------------------------------------------------- a save already started, the switch
  function map(t) {
    if (t < 50.4 || t >= 57.15) return;
    const off = 54, on = 55.8;
    SCENARIO.save.forEach((i, n) => {
      const p = spot("map", t, i);
      if (!p) return;
      const age = t < on ? t - 50.4 - 0.06 * n : t - on - 0.02 * n;
      marker(p.x, p.y, 58, age, { alpha: t < on ? 1 - smooth(t, off, off + 0.2) : 1 - smooth(t, 56.8, 57.1) });
    });
    const box = between(t, 53.85, 57.05, 0.2);
    if (box > 0) {
      const checked = t < off + 0.05 || t >= on;
      ctx.font = '50px "Game"';
      const w = ctx.measureText(TEXT.option).width, x = 960 - (w + 74) / 2, y = 720, s = 40;
      ctx.fillStyle = `rgba(4,8,14,${0.62 * box})`;
      ctx.fillRect(x - 40, y - 62, w + 154, 92);
      text(TEXT.option, x, y, 50, { font: "Game", alpha: box });
      const bx = x + w + 34, by = y - s + 3;
      ctx.strokeStyle = `rgba(242,243,241,${box})`;
      ctx.lineWidth = 4;
      ctx.strokeRect(bx, by, s, s);
      if (checked) {
        ctx.beginPath();
        ctx.moveTo(bx + s * 0.2, by + s * 0.52);
        ctx.lineTo(bx + s * 0.43, by + s * 0.76);
        ctx.lineTo(bx + s * 0.82, by + s * 0.24);
        ctx.lineWidth = 6;
        ctx.stroke();
      }
    }
  }

  // The notification of the mod, where the game writes it: top left, here in the black bar.
  function notification(t) {
    for (const [a, b] of [[50.4, 53.8], [55.9, 57.1]])
      text(TEXT.restored, 96, 84, 42, { font: "Game", alpha: between(t, a, b, 0.25) });
  }

  // ---------------------------------------------------------------- the summit, then all of them
  function finale(t) {
    if (t < 57.5) return;
    const track = TRACKS.throat, after = t - START.throat, dim = 1 - 0.6 * smooth(t, 70.6, 71.6) - 0.4 * smooth(t, 78.2, 79.6);
    let count = 0;
    const near = 1 - smooth(t, 63.0, 65.6);
    track.index.map((_, i) => ({ i, p: spot("throat", t, i), age: after - track.born[i] }))
      .sort((a, b) => (b.p?.d ?? 0) - (a.p?.d ?? 0))
      .forEach(({ i, p, age }) => {
        if (age > 0) count += 1;
        if (!p || p.x < -40 || p.x > 1960) return;
        const hold = track.holds[i], size = 34 + 86 * near;
        marker(p.x, p.y - 6 * near, size, age, { art: `marker-${hold}`, colour: HOLD_COLOURS[hold], alpha: dim });
      });
    const alpha = between(t, 63.7, 70.6, 0.3);
    text(String(count), 940, 452, 230, { font: "Game", align: "right", alpha });
    text(TEXT.all, 976, 452, 74, { alpha });
  }

  function renderAt(t) {
    ctx.clearRect(0, 0, 1920, 1080);
    ctx.save();
    ctx.beginPath();
    ctx.rect(0, PICTURE.y, PICTURE.w, PICTURE.h);
    ctx.clip();
    for (const scene of [riddles, hero, whiterun, river, map, finale]) scene(t);
    ctx.restore();
    hud(t);
    notification(t);
  }

  let now = 0;
  const names = ["marker", "compass-frame", "compass-strip", "compass-quest", ...Object.keys(HOLD_COLOURS).map((h) => `marker-${h}`)];
  const fonts = ["Game", "Game Light", "Game Hand"].map((f) => document.fonts.load(`40px "${f}"`));
  const ready = Promise.all([...names.map(load), ...fonts]).then(() => {
    layPile();
    renderAt(now);
  });
  window.__hf = window.__hf || {};
  window.__hf.buildReady = window.__hf.buildReady || {};
  window.__hf.buildReady.overlay = ready;
  window.addEventListener("hf-seek", (e) => {
    now = e.detail.time;
    if (pile.length) renderAt(now);
    else e.detail.waitUntil?.(ready.then(() => renderAt(e.detail.time)));
  });
})();
