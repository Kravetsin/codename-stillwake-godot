// The lamp drone's look (docs/plans/inventor-toys.md, step C): the two picked cards, «Стрекоза» and «Латунный шар», painted raw by
// GPT in our ink and watercolour and shrunk by area to the game's hd size, hovering by the game's own hero in a dark hold: idle by
// the head, the light following the pointer over a wall, the hero turning and the drone easing round to his other side, its wings
// beating or its thruster puffing. An art-pick page on tools/pick-kit; the pictures are refs/toys/*.png (uncommitted).
// node tools/pick-kit/build.js tools/pick-kit/pages/toy-lamp.js <out-dir> [--break <name>]
module.exports = {
  title: 'Дрон-фонарь',
  heading: 'Дрон-фонарь: какой вид',
  window: false,
  kitBars: ['speedMode', 'playMode'],
  lead: `
<p class="lead">Две карточки, которые ты выбрал, перерисованы GPT в нашей туши и акварели и <b>ужаты до размера игры</b>: точка картинки — четверть пикселя мира, рядом герой из игровых картинок. Дрон висит сзади над головой, как сейчас в игре, и светит туда, куда указываешь; герой поворачивается к указателю, и дрон перелетает на другую сторону. Наведи мышь на картинку — свет пойдёт за ней.</p>
<p class="lead">Слева вверху — значок в сумке, справа вверху — дрон крупно, ×3, той же ужатой картинкой, без темноты.</p>
<p class="miss">Не показано: свет Godot (здесь тёмная маска с вырезом луча и пятна, тени не падают); голова героя не поворачивается за указателем; бег, прыжок и полёт; крылья Стрекозы машут кодом — картинка одна, крылья поворачиваются у корня; шар поворачивается целиком; звук.</p>`,
  toggles: [],
  pick: { doc: 'picks/toyLamp', subject: 'Дрон-фонарь, вид', what: ['картинку', 'картинкой'] },
  pictures: {
    body: 'tools/pick-kit/refs/toys/hero-body.png', head: 'tools/pick-kit/refs/toys/head-helmet.png', collar: 'tools/pick-kit/refs/toys/collar-helmet.png',
    arm: 'tools/pick-kit/refs/toys/hero-arm.png', hand0: 'tools/pick-kit/refs/toys/hero-hand0.png',
    dfly: 'tools/pick-kit/refs/toys/dfly.png', sphere: 'tools/pick-kit/refs/toys/sphere.png', dflyIcon: 'tools/pick-kit/refs/toys/dflyIcon.png', sphereIcon: 'tools/pick-kit/refs/toys/sphereIcon.png',
    puff0: 'tools/pick-kit/refs/toys/puff0.png', puff1: 'tools/pick-kit/refs/toys/puff1.png', puff2: 'tools/pick-kit/refs/toys/puff2.png', puff3: 'tools/pick-kit/refs/toys/puff3.png',
  },

  page() {
    const TAU = Math.PI * 2;
    // the hero's pictures (refs/toys/hero-*.png, from the game's hd parts placed as Figure.cs places them): the feet at (64, 192)
    // of the body's box, the shoulder 102 px above the feet, the near arm's at (12, 12) of its box, a hand's wrist at (24, 20)
    const BODY = [64, 192], SHO = [0, -102], WRIST = 44, ARM_AT = [12, 12], HAND_AT = [24, 20];
    const FEET = [430, FLOOR_Y];
    // Figure.cs: the head's middle about 25 px over the neck (119 px over the feet), 4 ahead; the drone 7 world px behind it and 11
    // above (LampDroneFromHead), bobbing 1.2 px over 0.45 s a radian, easing to its place at 12 a second (LampDroneFollow)
    const HEAD = [4, -144], FROM_HEAD = [-7 * Z, -11 * Z], BOB = { a: 1.2 * Z, w: 1 / .45 }, FOLLOW = 12;
    // the pointer leans the drone toward it, at most LEAN px: a page's own touch
    const LEAN = 6;
    // with no pointer the lamp shines where the head looks: ahead and a little down
    const IDLE_AIM = .3;
    const LAMP_RGB = [255, 214, 150];
    // each look: its picture's size, the point at its place by the head (the lamp, picture px), the lamp's pivot and glass, and the turn
    // the lamp may take (rad, down +)
    const cands = [
      { id: 'dragonfly', name: 'Стрекоза', idea: 'Тонкие крылья стрекозы над ступицей, фонарь висит под ними на коленчатом рычаге и поворачивается за указателем; крылья всё время машут.',
        time: 'Картинка 64×38 точек: размах 16 пикселей мира, шлем 13.', pic: 'dfly', icon: 'dflyIcon', size: [64, 38], at: [38, 30], pivot: [33, 17], glass: [45, 32], turn: [-.9, 1.25] },
      { id: 'sphere', name: 'Латунный шар', idea: 'Клёпаный латунный шар с окошком фонаря и шторками, висит на слабой струйке пара снизу; поворачивается окошком за указателем.',
        time: 'Картинка 38×40 точек: шар 8 пикселей мира, шлем 13.', pic: 'sphere', icon: 'sphereIcon', size: [38, 40], at: [15, 23], pivot: [15, 23], glass: [31, 22], turn: [-.7, 1] },
    ];
    // the pointer's path over the wall: none, then through these points (s, page px), then none
    const PATH = [[2.5, [700, 240]], [4, [640, 410]], [5.5, [540, 150]], [6.7, [270, 165]], [7.9, [170, 360]], [9.5, [720, 300]]];
    const L = 12;
    const INSET = { x: 722, y: 16, w: 258, h: 190, k: 3 };
    const rot = (p, a) => [p[0] * Math.cos(a) - p[1] * Math.sin(a), p[0] * Math.sin(a) + p[1] * Math.cos(a)];
    const add = (a, b) => [a[0] + b[0], a[1] + b[1]], sub = (a, b) => [a[0] - b[0], a[1] - b[1]];
    const pic = (c, k, x, y) => { if (ready(IMG[k])) c.drawImage(IMG[k], x, y); };

    function ghost(t) {
      if (t < PATH[0][0] || t >= PATH[PATH.length - 1][0]) return null;
      for (let i = 0; i < PATH.length - 1; i++) { const [a, p] = PATH[i], [b, q] = PATH[i + 1]; if (t < b) return lerp2(p, q, sm((t - a) / (b - a))); }
      return null;
    }
    const pointerOf = T => T.real ? T.ptr : ghost(((T.time % L) + L) % L);
    // Pose.FaceOf: the hero faces the pointer, half a cell either side of the neck kept
    function face(T, P) { if (P && Math.abs(P[0] - FEET[0]) > Z * 4) T.face = Math.sign(P[0] - FEET[0]); }
    const headAt = f => [FEET[0] + f * HEAD[0], FEET[1] + HEAD[1]];
    function home(T, P) {
      const h = headAt(T.face), b = Math.sin(T.time * BOB.w) * BOB.a;
      let p = [h[0] + T.face * FROM_HEAD[0], h[1] + FROM_HEAD[1] + b];
      if (P) { const d = sub(P, p), n = Math.hypot(d[0], d[1]) || 1; p = add(p, [d[0] / n * LEAN, d[1] / n * LEAN]); }
      return p;
    }
    // the lamp's turn (rad, down +, in the drone's own frame, which faces the hero's way) and its glass on the page
    // the glass moves as the lamp turns about its pivot, so the turn is found again from where the glass went, six times
    function lampOf(cand, at, f, P) {
      const pv = add(at, [f * (cand.pivot[0] - cand.at[0]), cand.pivot[1] - cand.at[1]]);
      const glassAt = turn => { const gl = rot([cand.glass[0] - cand.pivot[0], cand.glass[1] - cand.pivot[1]], turn); return add(pv, [f * gl[0], gl[1]]); };
      let a = IDLE_AIM, turn = IDLE_AIM, glass = glassAt(0);
      for (let i = 0; i < 6; i++) {
        if (P) { const d = sub(P, glass); a = Math.atan2(d[1], d[0] * f); }
        turn = clamp(a, cand.turn[0], cand.turn[1]); glass = glassAt(turn);
      }
      return { turn, glass, dir: [f * Math.cos(turn), Math.sin(turn)], aim: a };
    }

    // ---------- drawing ----------
    function wall(c) {
      c.fillStyle = '#1c2027'; c.fillRect(0, 0, LW, FLOOR_Y);
      const r = rng(9);
      for (let y = 0; y < FLOOR_Y; y += 96) for (let x = (y / 96) % 2 ? -60 : 0; x < LW; x += 120) {
        c.fillStyle = r() < .5 ? '#232830' : '#20242b'; c.fillRect(x + 2, y + 2, 116, 92);
        c.fillStyle = 'rgba(0,0,0,.45)'; c.fillRect(x, y, 120, 2); c.fillRect(x, y, 2, 96);
        c.fillStyle = '#3a404a'; for (const [px, py] of [[8, 8], [110, 8], [8, 86], [110, 86]]) c.fillRect(x + px, y + py, 3, 3);
        if (r() < .3) { c.fillStyle = 'rgba(104,64,40,.55)'; c.fillRect(x + 20 + r() * 60, y + 30 + r() * 40, 10 + r() * 14, 4 + r() * 6); }
      }
      c.fillStyle = '#2b3038'; c.fillRect(0, 118, LW, 12); c.fillStyle = 'rgba(0,0,0,.4)'; c.fillRect(0, 128, LW, 3);
      c.fillStyle = '#262a31'; c.fillRect(0, 146, LW, 7);
      c.fillStyle = '#2f3138'; c.fillRect(0, FLOOR_Y, LW, LH - FLOOR_Y); c.fillStyle = '#4f525b'; c.fillRect(0, FLOOR_Y, LW, 3);
      c.fillStyle = 'rgba(0,0,0,.35)'; c.fillRect(0, FLOOR_Y + 3, LW, 3);
      for (let x = 0; x < LW + 32; x += 32) { c.fillStyle = 'rgba(0,0,0,.4)'; c.fillRect(x, FLOOR_Y + 6, 2, LH - FLOOR_Y - 6); }
    }
    function hero(c, f) {
      c.save(); c.translate(FEET[0], FEET[1]); c.scale(f, 1);
      pic(c, 'body', -BODY[0], -BODY[1]); pic(c, 'head', -BODY[0], -BODY[1]);
      c.save(); c.translate(SHO[0], SHO[1]); pic(c, 'arm', -ARM_AT[0], -ARM_AT[1]); pic(c, 'hand0', -HAND_AT[0], WRIST - HAND_AT[1]); c.restore();
      pic(c, 'collar', -BODY[0], -BODY[1]);
      c.restore();
    }
    // the drone at `at`, facing f, its lamp turned; the dragonfly's wings turn at their roots, its arm and lamp about the arm's joint
    function drone(c, T, cand, at, f, lamp) {
      const im = IMG[cand.pic]; if (!ready(im)) return;
      c.save(); c.translate(at[0], at[1]); c.scale(f, 1); c.translate(-cand.at[0], -cand.at[1]);
      if (cand.id === 'dragonfly') {
        // a part of the picture inside the polygon poly (picture px), turned by a about o
        const part = (poly, o, a) => { c.save(); c.translate(o[0], o[1]); c.rotate(a); c.translate(-o[0], -o[1]); c.beginPath(); poly.forEach((q, i) => i ? c.lineTo(q[0], q[1]) : c.moveTo(q[0], q[1])); c.closePath(); c.clip(); c.drawImage(im, 0, 0); c.restore(); };
        const box = (x, y, w, h) => [[x, y], [x + w, y], [x + w, y + h], [x, y + h]];
        const beat = t => .3 * Math.sin(t * TAU * 9);
        for (const [lag, al] of [[.018, .35], [0, 1]]) {
          c.globalAlpha = al;
          part(box(0, 0, 26, 21), [26, 10], beat(T.time - lag)); part(box(40, 0, 24, 21), [40, 10], -beat(T.time - lag));
        }
        c.globalAlpha = 1;
        part(box(26, 0, 14, 17), [0, 0], 0);
        // the jointed arm and its lamp, clear of the wings' tips
        part([[26, 17], [40, 17], [40, 24], [52, 24], [52, 38], [26, 38]], cand.pivot, lamp.turn);
      } else {
        // the thruster's puff under the ball, frames at 10 a second, never turning
        const k = Math.floor(T.time * 10) % 4, pf = IMG['puff' + k];
        if (ready(pf)) { c.save(); c.globalAlpha = .5 + .15 * Math.sin(T.time * 23); c.drawImage(pf, cand.at[0] - pf.naturalWidth / 2, cand.at[1] + 13); c.restore(); }
        c.save(); c.translate(cand.pivot[0], cand.pivot[1]); c.rotate(lamp.turn); c.translate(-cand.pivot[0], -cand.pivot[1]); c.drawImage(im, 0, 0); c.restore();
      }
      c.restore();
    }
    // the dark: everything under a mask with the beam, the spot where it lands and the drone's own spill cut out of it
    function dark(T, lamp, P) {
      const d = T.dk; if (!d) return;
      const g = d.getContext('2d'), far = P ? Math.max(40, Math.hypot(P[0] - lamp.glass[0], P[1] - lamp.glass[1])) : 260, spot = add(lamp.glass, [lamp.dir[0] * far, lamp.dir[1] * far]);
      g.setTransform(T.S, 0, 0, T.S, 0, 0); g.globalAlpha = 1; g.globalCompositeOperation = 'source-over';
      g.clearRect(0, 0, LW, LH); g.fillStyle = 'rgba(3,5,9,.84)'; g.fillRect(0, 0, LW, LH);
      g.globalCompositeOperation = 'destination-out';
      const cut = (x, y, r, a) => { const q = g.createRadialGradient(x, y, 0, x, y, r); q.addColorStop(0, `rgba(0,0,0,${a})`); q.addColorStop(1, 'rgba(0,0,0,0)'); g.fillStyle = q; g.beginPath(); g.arc(x, y, r, 0, TAU); g.fill(); };
      // the beam: a cone from the glass to the spot
      const half = .3, a = Math.atan2(lamp.dir[1], lamp.dir[0]), q = g.createRadialGradient(lamp.glass[0], lamp.glass[1], 0, lamp.glass[0], lamp.glass[1], far + 30);
      q.addColorStop(0, 'rgba(0,0,0,.75)'); q.addColorStop(.75, 'rgba(0,0,0,.45)'); q.addColorStop(1, 'rgba(0,0,0,0)');
      g.fillStyle = q; g.beginPath(); g.moveTo(lamp.glass[0], lamp.glass[1]);
      for (let i = 0; i <= 8; i++) { const b = a - half + 2 * half * i / 8; g.lineTo(lamp.glass[0] + Math.cos(b) * (far + 30), lamp.glass[1] + Math.sin(b) * (far + 30)); }
      g.closePath(); g.fill();
      cut(spot[0], spot[1], 30 + far * .3, 1);
      cut(lamp.glass[0], lamp.glass[1], 64, .6);
      return spot;
    }
    function bagSlot(c, cand) {
      rr(c, 16.5, 16.5, 44, 44, 2); c.fillStyle = 'rgba(20,32,50,.85)'; c.fill(); c.strokeStyle = 'rgba(140,196,255,.4)'; c.lineWidth = 1; c.stroke();
      if (ready(IMG[cand.icon])) c.drawImage(IMG[cand.icon], 20, 20, 36, 36);
      c.font = '12px system-ui,"Segoe UI",sans-serif'; c.fillStyle = 'rgba(214,226,240,.7)'; c.textBaseline = 'middle'; c.fillText('в сумке', 68, 38);
    }

    function step(T, dt) {
      const P = pointerOf(T);
      face(T, P);
      const h = home(T, P);
      if (!T.dp) T.dp = h.slice();
      else { const k = Math.min(1, FOLLOW * dt); T.dp = lerp2(T.dp, h, k); }
      T.lamp = lampOf(T.cand, T.dp, T.face, P);
      T.P = P;
    }
    return {
      cands,
      expose: { L, ghost, lampOf, headAt, FROM_HEAD, LEAN, BOB, PATH },
      init(T) { T.face = 1; T.dp = null; T.dk = null; },
      onScale(T) { const d = document.createElement('canvas'); d.width = Math.ceil(LW * T.S); d.height = Math.ceil(LH * T.S); T.dk = d; },
      scene(T, dt) {
        step(T, dt);
        const c = T.c, cand = T.cand, P = T.P, lamp = T.lamp;
        world(T); wall(c); hero(c, T.face);
        const spot = dark(T, lamp, P);
        world(T); if (T.dk) c.drawImage(T.dk, 0, 0, LW, LH);
        // the warm of the light on what it lands on
        if (spot) { halo(c, spot[0], spot[1], 70, LAMP_RGB, .16); halo(c, lamp.glass[0], lamp.glass[1], 36, LAMP_RGB, .22); }
        world(T); drone(c, T, cand, T.dp, T.face, lamp);
        halo(c, lamp.glass[0], lamp.glass[1], 7, LAMP_RGB, .5);
        if (P && !T.real) drawCursor(c, P[0], P[1]);
        // the drone again, ×3, lit
        const I = INSET;
        world(T); c.save(); rr(c, I.x, I.y, I.w, I.h, 6); c.fillStyle = '#10141a'; c.fill(); c.clip();
        c.translate(I.x + I.w / 2, I.y + I.h / 2 + 8); c.scale(I.k, I.k); c.translate(-T.dp[0], -T.dp[1]);
        wall(c); hero(c, T.face); c.fillStyle = 'rgba(0,0,0,.35)'; c.fillRect(T.dp[0] - 60, T.dp[1] - 60, 120, 120);
        drone(c, T, cand, T.dp, T.face, lamp); c.restore();
        world(T); rr(c, I.x + .5, I.y + .5, I.w - 1, I.h - 1, 6); c.strokeStyle = 'rgba(140,196,255,.35)'; c.lineWidth = 1; c.stroke();
        c.font = '12px system-ui,"Segoe UI",sans-serif'; c.fillStyle = 'rgba(214,226,240,.75)'; c.textBaseline = 'alphabetic'; c.fillText('×3', I.x + 8, I.y + I.h - 8);
        bagSlot(c, cand);
        c.font = '13px system-ui,"Segoe UI",sans-serif'; c.fillStyle = 'rgba(214,226,240,.8)'; c.textBaseline = 'alphabetic';
        c.fillText(P ? 'светит туда, куда указываешь' : 'покой: висит сзади над головой, светит вперёд', 24, 512);
        if (OPT.slow) { c.font = '12px system-ui,"Segoe UI",sans-serif'; c.fillStyle = 'rgba(214,190,140,.85)'; c.fillText('×¼', 24, 490); }
      },
    };
  },

  // build.js --break <name>: the lamp shines the wrong way when the hero faces left; the drone sits on the helmet
  breaks: {
    mirror: [['if (P) { const d = sub(P, glass); a = Math.atan2(d[1], d[0] * f); }', 'if (P) { const d = sub(P, glass); a = Math.atan2(d[1], d[0]); }']],
    helmet: [['FROM_HEAD = [-7 * Z, -11 * Z]', 'FROM_HEAD = [-1 * Z, -2 * Z]']],
  },

  // the loop live in every tile: the light lands on the pointer whenever the lamp's turn allows, the drone keeps to its place by the
  // head and off the helmet, it crosses over when the hero turns; then a pause and a pick
  check(K) {
    const X = K.X;
    let ok = true;
    const said = new Set(), need = (c, m) => { if (c || said.has(m)) return; said.add(m); ok = false; console.log('  RULE', m); };
    const N = Math.round(X.L * 60) + 30, per = K.tiles.map(() => ({ aimed: 0, byFace: { '1': 0, '-1': 0 }, missed: 0, worst: 0, faces: new Set(), near: 1e9, far: 0, idle: 0 }));
    let paused = 0; const last = K.tiles.map(() => -1);
    K.at(N, () => K.seg('playMode', 1));
    K.at(N + 40, () => K.seg('playMode', 0));
    K.at(N + 50, () => K.click(0, '.pick'));
    K.run(N + 60, (t, f) => {
      const j = K.tiles.indexOf(t), q = per[j];
      if (f > N + 1 && f < N + 39) { if (last[j] >= 0 && t.time !== last[j]) K.fail(`${t.cand.id}: time ran while paused`); paused++; }
      last[j] = t.time;
      if (f >= N || !t.lamp) return;
      const P = t.P, l = t.lamp, h = X.headAt(t.face);
      q.faces.add(t.face);
      const dh = Math.hypot(t.dp[0] - h[0], t.dp[1] - h[1]); q.near = Math.min(q.near, dh); q.far = Math.max(q.far, dh);
      if (!P) { q.idle++; return; }
      if (l.aim < t.cand.turn[0] || l.aim > t.cand.turn[1]) return;
      // within its turn the beam's line passes through the pointer
      const d = [P[0] - l.glass[0], P[1] - l.glass[1]], off = Math.abs(d[0] * l.dir[1] - d[1] * l.dir[0]), ahead = d[0] * l.dir[0] + d[1] * l.dir[1];
      if (off < 2 && ahead > 0) { q.aimed++; q.byFace[t.face]++; } else { q.missed++; q.worst = Math.max(q.worst, off); }
    });
    K.tiles.forEach((t, j) => {
      const q = per[j], id = t.cand.id;
      console.log(`${id}: aimed ${q.aimed} frames (facing right ${q.byFace['1']}, left ${q.byFace['-1']}), missed ${q.missed} (worst ${q.worst.toFixed(1)} px), idle ${q.idle}, faces ${[...q.faces].join(',')}, from the head ${q.near.toFixed(1)}..${q.far.toFixed(1)} px`);
      need(q.missed === 0 && q.byFace['1'] > 60 && q.byFace['-1'] > 60, `${id}: the light lands on the pointer either way the hero faces (${q.missed} frames off)`);
      need(q.idle > 120, `${id}: it idles by the head`);
      need(q.faces.size === 2, `${id}: the hero turns to the pointer both ways`);
      need(q.near > 36, `${id}: the drone comes onto the helmet (${q.near.toFixed(1)} px from the head's middle)`);
      need(q.far < 90, `${id}: the drone strays from the head (${q.far.toFixed(1)} px)`);
    });
    need(paused > 30, 'the pause held');
    const doc = K.picked();
    console.log('pick:', JSON.stringify(doc));
    need(doc && doc.pick === K.tiles[0].cand.id && Object.keys(doc).join() === 'pick', 'the pick saves the look alone');
    return ok;
  },
};
