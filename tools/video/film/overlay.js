// Everything that follows the 3D camera: quest markers and compass. A pure function of the film's time.
(() => {
  const { FPS, TRACKS, ART, COMPASS, CUES, CLIPS, MAP, SCENARIO } = window.FILM;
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
  // Place of a Skyshard in the picture, `s` seconds into a shot, interpolated between frames; null behind the camera.
  // `top`: that of a point 80 units above its foot, over the crystal.
  function spot(shot, s, i) {
    const track = TRACKS[shot];
    const f = clamp(s * FPS, 0, track.frames.length - 1);
    const a = track.frames[Math.floor(f)], b = track.frames[Math.min(Math.floor(f) + 1, track.frames.length - 1)];
    const k = f - Math.floor(f), j = track.index[i];
    if (a.x[j] === null || b.x[j] === null) return null;
    const y = PICTURE.y + (a.y[j] + (b.y[j] - a.y[j]) * k) * PICTURE.h, d = a.d[j] + (b.d[j] - a.d[j]) * k;
    return { x: (a.x[j] + (b.x[j] - a.x[j]) * k) * PICTURE.w, y, d, top: y - (80 * track.lens * PICTURE.w) / 36 / d };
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
  function marker(x, y, height, age, alpha = 1) {
    if (age <= 0 || alpha <= 0) return;
    const colour = "150,210,255", im = images.marker, k = age < 0.42 ? Math.max(0, backOut(age / 0.42)) : 1;
    const h = height * k, w = (h * im.width) / im.height;
    glow(x, y - h * 0.5, height * 1.5, colour, alpha * (0.22 + 0.75 * Math.exp(-age * 3.2)));
    if (age < 0.75) {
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

  // The clip on screen at film time t.
  const clipAt = (t) => CLIPS.find((c) => t >= c.at && t < c.until);
  const ripple = (x, y, age, reach) => {
    if (age <= 0 || age >= 1) return;
    ctx.strokeStyle = `rgba(170,220,255,${(1 - age) ** 1.6})`;
    ctx.lineWidth = 8 * (1 - age) + 0.5;
    ctx.beginPath();
    ctx.ellipse(x, y, reach * Math.sqrt(age), reach * 0.36 * Math.sqrt(age), 0, 0, Math.PI * 2);
    ctx.stroke();
  };
  const nearestLast = (shot, s, list) =>
    list.map((i, n) => ({ i, n, p: spot(shot, s, i) })).filter((m) => m.p).sort((a, b) => b.p.d - a.p.d);

  // The marker falls from the sky onto the crystal, then floats.
  function hero(t, s) {
    const p = spot("hero", s, SCENARIO.hero), landed = t - CUES.marker;
    if (!p || landed < -0.45) return;
    const fall = clamp((landed + 0.45) / 0.45);
    const y = p.top - 14 - (1 - fall ** 2.6) * 560 + (landed > 0 ? 5 * Math.sin(landed * 2.2) : 0);
    const squash = landed > 0 ? 1 + 0.16 * Math.exp(-landed * 7) * Math.cos(landed * 26) : 1;
    const h = 150 * squash, w = (150 / squash) * (images.marker.width / images.marker.height);
    ripple(p.x, p.y, landed / 1.3, 620);
    glow(p.x, y - h / 2, 240, "150,210,255", smooth(landed, -0.45, -0.25) * (0.3 + 0.6 * Math.exp(-Math.max(landed, 0) * 2.5)));
    ctx.globalAlpha = smooth(landed, -0.45, -0.25);
    ctx.drawImage(images.marker, p.x - w / 2, y - h, w, h);
    ctx.globalAlpha = 1;
  }

  // On the way to a Skyshard, with those left in the hold: the game shows their markers through the hills.
  const gone = (t) => 1 - smooth(t, CUES.absorbed, CUES.absorbed + 0.3);
  function walk(t, s) {
    for (const { p, n } of nearestLast("walk", s, SCENARIO.left)) marker(p.x, p.top, 44, t - CUES.compass - 0.5 - 0.03 * n, 0.85);
    const p = spot("walk", s, SCENARIO.target);
    if (!p) return;
    marker(p.x, p.top - 8, 92, t - CUES.compass - 0.2, gone(t));
    ripple(p.x, p.y, t - CUES.absorbed, 900);
  }
  function hud(t, s) {
    const track = TRACKS.walk, f = clamp(s * FPS, 0, track.frames.length - 1);
    const a = track.frames[Math.floor(f)], b = track.frames[Math.min(Math.floor(f) + 1, track.frames.length - 1)], k = f - Math.floor(f);
    const turn = (p, q) => p + ((((q - p + 540) % 360) - 180) * k);
    const mark = (i, life) => ({ bearing: turn(a.bearing[track.index[i]], b.bearing[track.index[i]]), life });
    const slide = smooth(t, CUES.compass - 0.2, CUES.compass + 0.4), end = clipAt(t).until;
    compass(t, turn(a.heading, b.heading), [...SCENARIO.left.map((i) => mark(i, 1)), mark(SCENARIO.target, gone(t))],
      slide * (1 - smooth(t, end - 0.25, end)), slide);
  }

  // Those left in Whiterun, one every MAP.step, joined after MAP.others by the other holds, spread over MAP.spread.
  function map(t, s) {
    for (const { p, n } of nearestLast("map", s, SCENARIO.others)) marker(p.x, p.y, 40, t - CUES.markers - MAP.others - (MAP.spread * n) / SCENARIO.others.length);
    for (const { p, n } of nearestLast("map", s, SCENARIO.left)) marker(p.x, p.y, 50, t - CUES.markers - MAP.step * n);
  }

  // The places of the opening, and two more, each with its marker.
  function place(t, s, clip) {
    if (t < CUES.markers) return;
    const p = spot(clip.shot, s, SCENARIO.places[clip.shot]);
    if (p) marker(p.x, p.top - 8, 104, t - clip.at - 0.12);
  }

  function summit(t, s, clip) {
    const card = smooth(t, CUES.card - 0.3, CUES.card + 0.3);
    const dim = 1 - 0.35 * card - 0.65 * smooth(t, clip.until - 1, clip.until - 0.2);
    const words = (p) => smooth(p.x, 380, 460) * smooth(p.x, 1540, 1460) * smooth(p.y, 290, 330) * smooth(p.y, 700, 660);
    for (const { p, n } of nearestLast("summit", s, SCENARIO.horizon))
      marker(p.x, p.y, 40, t - clip.at - 0.6 - (1.3 * n) / SCENARIO.horizon.length, dim * (1 - card * words(p)));
    const p = spot("summit", s, SCENARIO.summit);
    if (p) marker(p.x, p.top - 8, 104, t - clip.at - 0.15, 1 - card);
  }

  function renderAt(t) {
    ctx.clearRect(0, 0, 1920, 1080);
    ctx.save();
    ctx.beginPath();
    ctx.rect(0, PICTURE.y, PICTURE.w, PICTURE.h);
    ctx.clip();
    const clip = clipAt(t), scenes = { hero, walk, map, summit };
    if (clip) (scenes[clip.shot] ?? place)(t, t - clip.at + clip.from, clip);
    ctx.restore();
    if (clip?.shot === "walk") hud(t, t - clip.at + clip.from);
  }

  let now = 0;
  const names = ["marker", "compass-frame", "compass-strip", "compass-quest"];
  let loaded = false;
  const ready = Promise.all(names.map(load)).then(() => {
    loaded = true;
    renderAt(now);
  });
  window.__hf = window.__hf || {};
  window.__hf.buildReady = window.__hf.buildReady || {};
  window.__hf.buildReady.overlay = ready;
  window.addEventListener("hf-seek", (e) => {
    now = e.detail.time;
    if (loaded) renderAt(now);
    else e.detail.waitUntil?.(ready.then(() => renderAt(e.detail.time)));
  });
})();
