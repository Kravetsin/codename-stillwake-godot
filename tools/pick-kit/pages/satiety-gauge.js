// The hero's satiety gauge in the HUD's row of vitals: one bar in kcal in place of the three meal dials, the third dial after charge
// and temperature (hud-vitals, the pick «dials» A1). Four looks over one loop of every state: full, draining, a ration eaten, a stew
// eaten at a full bar (surplus), surplus running out, draining to 0, hungry. The rings are the game's own light strips
// (game/art/hd/gauge_strip_*.png) bent round the dial as RingLight.cs bends them; sizes from Vitals.cs.
// For a frame: index.html#at=<s into the loop>&hold=loop|full|drain|surplus|hungry&slow&pause
// node tools/pick-kit/build.js tools/pick-kit/pages/satiety-gauge.js <out-dir> [--break fast|nomark|hold]
const pictures = {
  hunger: 'game/art/hd/sign_hunger.png', bolt: 'game/art/hd/sign_bolt.png', oxygen: 'game/art/hd/sign_oxygen.png',
  ration: 'game/art/hd/items/ration.png', stew: 'game/art/hd/items/stew.png',
};
for (const t of ['pale', 'white', 'amber', 'green', 'darkGreen', 'sky', 'darkSky', 'darkRed']) pictures['s_' + t] = `game/art/hd/gauge_strip_${t}_0.png`;

module.exports = {
  title: 'Шкала сытости',
  heading: 'Шкала сытости в ряду кругов',
  window: false,
  tile: [960, 380],
  kitBars: ['speedMode', 'playMode'],
  lead: `
<p class="lead">Три круга блюд уходят, вместо них <b>одна шкала сытости в ккал</b>: 0…2500, тратится 50 ккал в минуту, еда добавляет свои ккал (паёк +500, рагу +800, фрукт +150). Съеденное сверх полной шкалы становится <b>запасом</b>: пока он идёт (2 ккал = 1 с), шкала тратится на 25 % медленнее. На нуле — голод: бег дороже по воздуху, работа медленнее. Шкала — третий круг ряда, после заряда и температуры. Выбираешь, как она это показывает; хватит одного щелчка «Выбрать этот».</p>
<p class="lead">Слева в каждой плитке — угол экрана игры в настоящем размере (обычный размер интерфейса), справа — та же шкала ×3. Цикл ~20 с: сыт → расход → паёк → рагу при полной шкале → запас тает → расход до нуля → голод; длинные отрезки идут ускоренно, ускорение написано над рядом. «Состояние» держит одно состояние во всех плитках, чтобы сравнить.</p>
<p class="miss">Не показано: подсказка по наведению; крупный размер интерфейса (×1,5); звук. Свет колец — полосы игры, но изогнуты здесь холстом, а не Godot, и свечение под ними приблизительное. Заряд, температура и воздух — неподвижная декорация.</p>`,
  toggles: [
    { id: 'holdMode', bar: 1, label: 'Состояние:', key: 'hold', opts: [['цикл', 'loop'], ['сыт', 'full'], ['расход', 'drain'], ['запас', 'surplus'], ['голод', 'hungry']] },
  ],
  pick: { doc: 'picks/satiety-gauge', subject: 'Шкала сытости', what: ['вид шкалы', 'шкалой'] },
  pictures,

  page() {
    const TAU = Math.PI * 2, TOP = -Math.PI / 2;
    // ---------- the rule, as the sim will hold it ----------
    const MAX = 2500, RATE = 50 / 60, SLOW = 0.75, PER_S = 2;   // kcal; kcal a second; the drain under surplus; surplus kcal a second
    /** g game seconds on: surplus first, at the slowed drain, then the full drain; never under 0. */
    function advance(q, g) {
      let k = q.k, s = q.s;
      if (s > 0) { const a = Math.min(s, g); k -= SLOW * RATE * a; s -= a; g -= a; }
      k -= RATE * g;
      return { k: Math.max(0, k), s };
    }
    /** Eating kcal: the bar fills to full, the rest becomes surplus seconds. */
    function eat(q, kcal) { const take = Math.min(MAX - q.k, kcal); return { k: q.k + take, s: q.s + (kcal - take) / PER_S }; }

    // ---------- the loop: segments of loop seconds d, each spanning g game seconds ----------
    const EAT = 0.6;   // the fill rising after a meal, s
    const SEGS = [
      { id: 'full', d: 2, g: () => 2 },
      { id: 'drain', d: 2.5, g: q => (q.k - 2000) / RATE },
      { id: 'ration', d: 1.8, food: 'ration', kcal: 500, g: () => 1.8 },
      { id: 'stew', d: 1.8, food: 'stew', kcal: 800, g: () => 1.8 },
      { id: 'surplus', d: 4, g: q => q.s },
      { id: 'drain0', d: 4.5, g: q => q.k / RATE + 0.01 },
      { id: 'hungry', d: 3.5, g: () => 3.5 },
    ];
    let L = 0;
    {
      let q = { k: MAX, s: 0 };
      for (const sg of SEGS) {
        sg.t0 = L; L += sg.d;
        sg.pre = q;
        if (sg.food) q = eat(q, sg.kcal);
        sg.q = q; sg.gs = sg.g(q);
        q = advance(q, sg.gs);
      }
    }
    const SAY = {
      full: 'Сыт: шкала полная',
      drain: 'Расход: 50 ккал в минуту',
      ration: 'Съел паёк: +500 ккал, шкала растёт',
      stew: 'Рагу при полной шкале: +800 ккал уходят в запас',
      surplus: 'Запас идёт: расход на 25 % медленнее, пока он не кончится',
      drain0: 'Запас кончился: обычный расход до нуля',
      hungry: 'Голод: бег дороже по воздуху, работа медленнее',
    };
    function stateAt(u) {
      u = ((u % L) + L) % L;
      let sg = SEGS[SEGS.length - 1];
      for (const x of SEGS) if (u < x.t0 + x.d) { sg = x; break; }
      const tau = u - sg.t0, q = advance(sg.q, sg.gs * tau / sg.d);
      let k = q.k, s = q.s;
      if (sg.food && tau < EAT) { const w = 1 - sm(tau / EAT); k -= (sg.q.k - sg.pre.k) * w; s = Math.max(0, s - (sg.q.s - sg.pre.s) * w); }
      return { k, s, phase: sg.id, food: sg.food || null, since: sg.food ? tau : -1, speed: sg.gs / sg.d, u };
    }
    const HOLDS = { full: { k: MAX, s: 0 }, drain: { k: 1400, s: 0 }, surplus: { k: 2400, s: 300 }, hungry: { k: 0, s: 0 } };
    const HOLD_SAY = { full: SAY.full, drain: SAY.drain, surplus: SAY.surplus, hungry: SAY.hungry };
    function stateOf(clock) {
      const held = HOLDS[OPT.hold];
      if (held) return { k: held.k, s: held.s, phase: OPT.hold, food: null, since: -1, speed: 1, u: -1 };
      return stateAt(clock);
    }

    // ---------- Vitals.cs, in block units (a pixel each at the base slot; ×1.1 at the normal interface size) ----------
    const V = { Dial: 40, R: 17.5, Light: 4, Gap: 16, Icon: 26, RowY: 24, AirY: 80, NumberY: 52, Foot: 100, RowLeft: 44, PieceGap: 4, Below: 24, Margin: 12 };
    const col = i => V.Dial / 2 + i * (V.Dial + V.Gap);
    const AIR_UNIT = (410 - V.RowLeft - 2 * V.PieceGap) / 60, NORMAL = 1.1, BIG = 3.3;
    const WHEAT = '#efd9ac', DARKW = '#3d2e1c', CREAM = '#fff4dc';
    const FED = [239, 226, 198], LOW = [255, 200, 92], CALM = [211, 222, 233], CHARGE = [150, 236, 160], INKC = 'rgba(12,14,20,.8)';

    // ---------- the game's light strips bent round a ring (RingLight.cs), baked once per tone and size ----------
    const RC = {};
    const newCanvas = D => { const cv = document.createElement('canvas'); cv.width = D; cv.height = D; return cv; };
    /** The strip (308 × 14 units: 10 rows of light in a soft margin) laid round a ring of r from its top, clockwise; the strip's top outward. */
    function slices(g, im, r, light, kPx, D) {
      const iw = im.naturalWidth, ih = im.naturalHeight || iw * 14 / 308, per = iw / 308, band = light * 1.4;
      const circ = TAU * r, n = Math.max(24, Math.ceil(circ * kPx / 1.2)), ds = circ / n, over = .6 / kPx;
      g.setTransform(kPx, 0, 0, kPx, D / 2, D / 2);
      for (let i = 0; i < n; i++) {
        const s = i * ds, a = TOP + (s + ds / 2) / r;
        g.save(); g.translate(Math.cos(a) * r, Math.sin(a) * r); g.rotate(a + Math.PI / 2);
        g.drawImage(im, (10 + s) * per, 0, ds * per, ih, -ds / 2 - over / 2, -band / 2, ds + over, band);
        g.restore();
      }
      g.setTransform(1, 0, 0, 1, 0, 0);
    }
    /** A whole ring of spec { tone | tint (the white strip tinted, RingLight.Tinted), r, light, glow } at kPx device px a unit. */
    function ringOf(spec, kPx) {
      const key = `${spec.tone || ''}|${spec.tint || ''}|${spec.r}|${spec.light}|${spec.glow ? 1 : 0}|${kPx.toFixed(2)}`;
      if (RC[key]) return RC[key];
      const im = IMG['s_' + (spec.tone || 'white')];
      if (!ready(im)) return null;
      // the glow under a lit arc: the strip again, spread both ways (RingLight.Glow)
      const layers = spec.glow ? [[spec.light * 2, .12], [spec.light * 1.5, .2]] : [[spec.light, 1]];
      const ext = spec.r + layers[0][0] * .7 + 1, D = Math.max(2, Math.ceil(2 * ext * kPx));
      const cv = newCanvas(D), g = cv.getContext('2d');
      for (const [l, a] of layers) {
        let one = newCanvas(D);
        slices(one.getContext('2d'), im, spec.r, l, kPx, D);
        if (spec.tint) {
          const t = newCanvas(D), h = t.getContext('2d');
          h.drawImage(one, 0, 0);
          h.globalCompositeOperation = 'multiply'; h.fillStyle = spec.tint; h.fillRect(0, 0, D, D);
          h.globalCompositeOperation = 'destination-in'; h.drawImage(one, 0, 0);
          one = t;
        }
        g.globalAlpha = a; g.drawImage(one, 0, 0);
      }
      if (Object.keys(RC).length > 300) for (const k in RC) delete RC[k];
      return (RC[key] = { cv, D, kPx, band: spec.light * 1.4, r: spec.r });
    }
    /** The arc from..to (screen radians, clockwise from the top at −π/2) of a ring round (0, 0), with round ends. */
    function arc(c, kPx, spec, from, to, alpha, add) {
      if (alpha <= .004 || to - from <= .003) return;
      const ring = ringOf(spec, kPx);
      if (!ring) return;
      c.save(); c.globalAlpha = Math.min(1, alpha);
      if (add) c.globalCompositeOperation = 'lighter';
      if (to - from < TAU - 1e-3) {
        const half = ring.band / 2 * (spec.glow ? 2 : 1), big = ring.D / ring.kPx;
        c.beginPath(); c.moveTo(0, 0); c.arc(0, 0, big, from, to); c.closePath();
        for (const a of [from, to]) { c.moveTo(Math.cos(a) * ring.r + half, Math.sin(a) * ring.r); c.arc(Math.cos(a) * ring.r, Math.sin(a) * ring.r, half, 0, TAU); }
        c.clip();
      }
      const w = ring.D / ring.kPx;
      c.drawImage(ring.cv, -w / 2, -w / 2, w, w);
      c.restore();
    }
    const RING = { r: V.R, light: V.Light };
    const S = (o) => Object.assign({}, RING, o);
    const SP = {
      fill: S({ tint: WHEAT }), fillGlow: S({ tint: WHEAT, glow: true }), track: S({ tint: DARKW }), glass: S({ tone: 'pale' }),
      amber: S({ tone: 'amber' }), amberGlow: S({ tone: 'amber', glow: true }), flash: S({ tone: 'white', glow: true }),
      outerA: { tint: CREAM, r: 22.6, light: 1.6 }, outerAGlow: { tint: CREAM, r: 22.6, light: 1.6, glow: true },
      outerC: { tint: CREAM, r: 23, light: 2.2 }, outerCGlow: { tint: CREAM, r: 23, light: 2.2, glow: true },
      thin: { tint: WHEAT, r: V.R, light: 1.6 }, thinGlow: { tint: WHEAT, r: V.R, light: 1.6, glow: true }, thinGlass: { tone: 'pale', r: V.R, light: 1.6 },
      thinAmber: { tone: 'amber', r: V.R, light: 1.6 }, thinAmberGlow: { tone: 'amber', r: V.R, light: 1.6, glow: true }, dot: { tint: CREAM, r: V.R, light: 1.6 },
      darkGreen: S({ tone: 'darkGreen' }), green: S({ tone: 'green' }), greenGlow: S({ tone: 'green', glow: true }),
      darkSky: S({ tone: 'darkSky' }), darkRed: S({ tone: 'darkRed' }), sky: S({ tone: 'sky' }), skyGlow: S({ tone: 'sky', glow: true }),
    };

    // ---------- small pieces ----------
    const pic = (c, k, x, y, w, h, a = 1) => { if (!ready(IMG[k]) || a <= .004) return; c.save(); c.globalAlpha = Math.min(1, a); c.drawImage(IMG[k], x, y, w, h); c.restore(); };
    const groups = n => { const s = String(n); return s.length > 3 ? [s.slice(0, -3), s.slice(-3)] : [s]; };
    const kcalOf = st => Math.ceil(st.k - 1e-6);
    /** A number under a dial (DialNumber.cs): the game's mono, inked round, groups a quarter of its size apart. */
    function number(c, parts, x, y, rgb, a, size = 10, weight = '') {
      if (a <= .004) return;
      c.save();
      c.font = `${weight}${size}px ui-monospace,Consolas,"Cascadia Mono",monospace`; c.textBaseline = 'middle'; c.textAlign = 'left';
      const gap = size * .25, ws = parts.map(p => c.measureText(p).width), wide = ws.reduce((s, w) => s + w, 0) + gap * (parts.length - 1);
      let at = x - wide / 2;
      c.lineJoin = 'round'; c.lineWidth = size * .5; c.strokeStyle = INKC; c.globalAlpha = Math.min(1, a);
      parts.forEach((p, i) => { c.strokeText(p, at, y); at += ws[i] + gap; });
      at = x - wide / 2; c.fillStyle = css(rgb, .96);
      parts.forEach((p, i) => { c.fillText(p, at, y); at += ws[i] + gap; });
      c.restore();
    }
    const breath = t => .45 + .35 * (.5 - .5 * Math.cos(t * TAU / 2.6));   // MealSlots' hunger breath, 2.6 s
    const freshOf = st => st.since >= 0 && st.since < EAT ? 1 - st.since / EAT : 0;

    // a meal just eaten: the white flash round the ring and the warmth inside (MealSlots.Slot.DrawLight)
    function flash(c, kPx, st, spec = SP.flash) {
      const f = freshOf(st);
      if (f <= 0) return;
      arc(c, kPx, spec, TOP, TOP + TAU, .9 * f, true);
      halo(c, 0, 0, 14, [255, 224, 160], .6 * f);
    }
    // the dish eaten pops in where the sign is and gives the sign back; how much it hides the sign
    function dish(c, st) {
      if (!st.food || st.since < 0 || st.since > .95) return 0;
      const p = st.since, pop = 1 + .3 * (1 - sm(p / .35)), a = 1 - sm((p - .55) / .4), side = V.Icon * pop;
      pic(c, st.food, -side / 2, -side / 2, side, side, a);
      return a;
    }
    function hungerRing(c, kPx, T, thin) {
      const b = breath(T.time);
      arc(c, kPx, thin ? SP.thinAmber : SP.amber, TOP, TOP + TAU, b * .75);
      arc(c, kPx, thin ? SP.thinAmberGlow : SP.amberGlow, TOP, TOP + TAU, b * .5, true);
      T.mk.hungry = true;
    }
    const signOf = (c, st, T, hide) => {
      const lit = st.k <= 0, a = lit ? Math.min(1, .35 + .8 * breath(T.time)) : .35;
      pic(c, 'hunger', -V.Icon / 2, -V.Icon / 2, V.Icon, V.Icon, a * (1 - hide));
    };
    const numberUnder = (c, st, T) => {
      const hungry = st.k <= 0;
      number(c, groups(kcalOf(st)), 0, V.NumberY - V.RowY, hungry ? LOW : FED, hungry ? Vitals_pulse(T.time) : 1);
    };
    const Vitals_pulse = t => .75 + .25 * Math.cos(t * Math.PI);   // Vitals.Pulse

    // ---------- the four looks: each draws the dial round (0, 0) in block units ----------
    // A «Кольцо»: the charge dial's ring, filling clockwise; surplus a thin arc outside, shrinking as it runs out
    function ring(c, kPx, T, st) {
      const share = c01(st.k / MAX);
      arc(c, kPx, SP.track, TOP, TOP + TAU, .9);
      arc(c, kPx, SP.fill, TOP, TOP + TAU * share, .9);
      arc(c, kPx, SP.fillGlow, TOP, TOP + TAU * share, .45, true);
      if (st.s > 0) {
        T.mk.surplus = true; /* A */
        const end = TOP + TAU * Math.min(1, st.s * PER_S / MAX);
        arc(c, kPx, SP.outerA, TOP, end, .95);
        arc(c, kPx, SP.outerAGlow, TOP, end, .6, true);
      }
      if (st.k <= 0) hungerRing(c, kPx, T);
      flash(c, kPx, st);
      signOf(c, st, T, dish(c, st));
      numberUnder(c, st, T);
    }
    // B «Сосуд»: the circle holds a warm broth, its level the kcal; surplus: the broth glows and slow bubbles rise
    const RIN = 15.2;
    function levelOf(f) {   // the height from the bottom that holds share f of the circle's area
      const r = RIN, area = h => r * r * Math.acos(clamp((r - h) / r, -1, 1)) - (r - h) * Math.sqrt(Math.max(0, 2 * r * h - h * h));
      let a = 0, b = 2 * r;
      for (let i = 0; i < 24; i++) { const m = (a + b) / 2; if (area(m) / (Math.PI * r * r) < f) a = m; else b = m; }
      return (a + b) / 2;
    }
    function vessel(c, kPx, T, st) {
      const share = c01(st.k / MAX), t = T.time, f = freshOf(st);
      arc(c, kPx, SP.glass, TOP, TOP + TAU, .22);
      if (share > .002) {
        const yS = RIN - levelOf(share), amp = .45 + 2.4 * f * f;
        const wave = x => yS + amp * (Math.sin(x * .35 + t * 1.6) * .7 + Math.sin(x * .8 - t * 2.3) * .3);
        const surface = () => { c.moveTo(-RIN - 1, wave(-RIN - 1)); for (let x = -RIN; x <= RIN + 1; x += 1) c.lineTo(x, wave(x)); };
        c.save();
        c.beginPath(); c.arc(0, 0, RIN, 0, TAU); c.clip();
        c.beginPath(); surface(); c.lineTo(RIN + 1, RIN + 1); c.lineTo(-RIN - 1, RIN + 1); c.closePath();
        const g = c.createLinearGradient(0, yS - 1, 0, RIN);
        g.addColorStop(0, 'rgba(228,190,132,.9)'); g.addColorStop(.3, 'rgba(176,124,64,.88)'); g.addColorStop(1, 'rgba(98,62,32,.9)');
        c.fillStyle = g; c.fill();
        c.clip();
        // the wash's darker rim round the glass, a light just under the surface, the tide line on it
        c.beginPath(); c.arc(0, 0, RIN - .4, 0, TAU); c.strokeStyle = 'rgba(70,44,22,.45)'; c.lineWidth = 1; c.stroke();
        c.beginPath(); c.moveTo(-RIN - 1, wave(-RIN - 1) + 1.3); for (let x = -RIN; x <= RIN + 1; x += 1) c.lineTo(x, wave(x) + 1.3);
        c.strokeStyle = 'rgba(246,220,172,.3)'; c.lineWidth = 1.3; c.stroke();
        if (st.s > 0) {
          T.mk.surplus = true;
          const k = Math.min(1, st.s * PER_S / 800), glow = .35 + .5 * k;
          halo(c, 0, (yS + RIN) / 2, RIN * 1.2, [255, 206, 140], .5 * glow);
          for (let i = 0; i < 6; i++) {
            const p = (t * .2 + i / 6 + (i % 2) * .07) % 1, y = RIN - 1.5 - p * (RIN - 1.5 - yS);
            const x = Math.sin(i * 2.7 + 1.3) * RIN * .5 + Math.sin(t * 1.3 + i) * .6, r = .55 + .3 * (i % 3), a = Math.sin(Math.PI * p) * (.4 + .5 * k);
            if (y < yS + 1) continue;
            c.beginPath(); c.arc(x, y, r, 0, TAU); c.fillStyle = css([255, 236, 200], .25 * a); c.fill();
            c.strokeStyle = css([255, 240, 214], .7 * a); c.lineWidth = .35; c.stroke();
          }
        }
        c.restore();
        c.beginPath(); surface(); c.strokeStyle = 'rgba(78,50,25,.6)'; c.lineWidth = .7; c.stroke();
      }
      if (st.k <= 0) {
        hungerRing(c, kPx, T);
        pic(c, 'hunger', -V.Icon / 2, -V.Icon / 2, V.Icon, V.Icon, Math.min(1, .35 + .8 * breath(t)));
      }
      if (f > 0) halo(c, 0, 0, 14, [255, 224, 160], .45 * f);
      numberUnder(c, st, T);
    }
    // C «Ломтики»: the ring in five slices of 500 kcal, the last one partial; surplus: more slices on an outer ring
    function slicesDial(c, kPx, T, st) {
      const each = TAU / 5, gap = 3 / V.R;   // Vitals.ArcGap along the ring
      for (let i = 0; i < 5; i++) {
        const from = TOP + i * each + gap / 2, to = TOP + (i + 1) * each - gap / 2, f = c01((st.k - 500 * i) / 500);
        arc(c, kPx, SP.track, from, to, .9);
        arc(c, kPx, SP.fill, from, from + (to - from) * f, .9);
        arc(c, kPx, SP.fillGlow, from, from + (to - from) * f, .45, true);
      }
      if (st.s > 0) {
        T.mk.surplus = true;
        const kc = st.s * PER_S, og = 3 / 23;
        for (let j = 0; j < 5; j++) {
          const f = c01((kc - 500 * j) / 500);
          if (f <= 0) break;
          const from = TOP + j * each + og / 2, to = TOP + (j + 1) * each - og / 2;
          arc(c, kPx, SP.outerC, from, from + (to - from) * f, .95);
          arc(c, kPx, SP.outerCGlow, from, from + (to - from) * f, .55, true);
        }
      }
      if (st.k <= 0) hungerRing(c, kPx, T);
      flash(c, kPx, st);
      signOf(c, st, T, dish(c, st));
      numberUnder(c, st, T);
    }
    // D «Число»: the kcal large inside a thin ring; surplus: a slow dot going round the ring
    function figure(c, kPx, T, st) {
      const share = c01(st.k / MAX), t = T.time, f = freshOf(st);
      arc(c, kPx, SP.thinGlass, TOP, TOP + TAU, .22);
      arc(c, kPx, SP.thin, TOP, TOP + TAU * share, .9);
      arc(c, kPx, SP.thinGlow, TOP, TOP + TAU * share, .4, true);
      if (st.s > 0) {
        T.mk.surplus = true;
        const a = TOP + (t * TAU / 7) % TAU, tail = (.25 + .75 * Math.min(1, st.s * PER_S / 800)) * 1.1;
        for (let i = 0; i < 6; i++) arc(c, kPx, SP.dot, a - tail * (6 - i) / 6, a - tail * (5 - i) / 6 + .01, .12 + .14 * i);
        const x = Math.cos(a) * V.R, y = Math.sin(a) * V.R;
        halo(c, x, y, 3.6, [255, 236, 200], .8);
        c.beginPath(); c.arc(x, y, 1.15, 0, TAU); c.fillStyle = '#fff6e4'; c.fill();
      }
      const hungry = st.k <= 0;
      if (hungry) hungerRing(c, kPx, T, true);
      const rgb = hungry ? LOW : f > 0 ? FED.map((v, i) => v + (255 - v) * f) : FED;
      if (f > 0) halo(c, 0, 0, 13, [255, 224, 160], .5 * f);
      const s = String(kcalOf(st));
      number(c, [s], 0, .6, rgb, hungry ? .55 + .45 * breath(t) / .8 : 1, s.length > 3 ? 10.5 : 12, '600 ');
    }
    const DRAW = { ring, vessel, slices: slicesDial, figure };

    const cands = [
      { id: 'ring', name: 'Кольцо', idea: 'Как круг заряда: кольцо наполняется по часовой стрелке, внутри знак еды, ккал под кругом. Запас — тонкая вторая дуга снаружи, тает вместе с запасом. Голод: кольцо пустое, знак и кольцо дышат охрой.', time: 'Знак — нынешний знак голода; съеденное блюдо мелькает на его месте.' },
      { id: 'vessel', name: 'Сосуд', idea: 'Круг — сосуд с тёплой похлёбкой: уровень — ккал, поверхность чуть колышется, от еды плещет. Запас: похлёбка светится, медленно поднимаются пузырьки. Голод: сосуд пуст, кольцо и знак дышат охрой.', time: 'Уровень считается по площади круга, не по высоте: половина ккал — половина круга.' },
      { id: 'slices', name: 'Ломтики', idea: 'Кольцо разрезано на 5 ломтиков по 500 ккал, последний — частично. Запас: лишние ломтики того же цвета на внешнем кольце, по 500 ккал. Голод — как у «Кольца».', time: 'Паёк — ровно один ломтик, рагу — полтора; видно, сколько ещё съесть.' },
      { id: 'figure', name: 'Число', idea: 'Крупное число ккал внутри тонкого кольца, кольцо тоже наполняется. Запас: по кольцу медленно ходит светлая точка с хвостом — хвост короче, когда запас кончается. Голод: 0 охрой, пульсирует.', time: 'Под кругом ничего нет: число уже внутри.' },
    ];

    // ---------- the tile ----------
    function back(T) {
      const c = T.c;
      world(T);
      const g = c.createLinearGradient(0, 0, 0, LH); g.addColorStop(0, '#04060a'); g.addColorStop(1, '#0b1019'); c.fillStyle = g; c.fillRect(0, 0, LW, LH);
      for (const [x, y, sz, a] of STARS) { if (x > LW || y > LH) continue; c.fillStyle = css([220, 228, 240], a * .8); c.fillRect(x, y, sz, sz); }
      // a hull's edge behind the HUD, muted
      c.fillStyle = '#191c22'; c.fillRect(0, 300, 600, LH - 300);
      c.fillStyle = 'rgba(120,126,136,.28)'; c.fillRect(0, 300, 600, 2);
      for (let x = 0; x < 600; x += 48) { c.fillStyle = 'rgba(0,0,0,.35)'; c.fillRect(x, 302, 2, LH - 302); }
    }
    function chargeDial(c, kPx) {
      const gap = 3 / V.R;
      [1, .62].forEach((share, i) => {
        const from = TOP + i * Math.PI + gap / 2, to = TOP + (i + 1) * Math.PI - gap / 2, end = from + (to - from) * share;
        arc(c, kPx, SP.darkGreen, from, to, .9);
        arc(c, kPx, SP.green, from, end, .95);
        arc(c, kPx, SP.greenGlow, from, end, .45, true);
      });
      const h = V.Icon, w = h * 28 / 36;
      pic(c, 'bolt', -w / 2, -h / 2, w, h);
      number(c, ['412'], 0, V.NumberY - V.RowY, CHARGE, 1);
    }
    function tempDial(c, kPx) {
      const gap = 1.2 / V.R, r0 = V.R + V.Light * .7 + .5;
      arc(c, kPx, SP.darkSky, TOP - Math.PI + gap, TOP - gap, .85);
      arc(c, kPx, SP.darkRed, TOP + gap, TOP + Math.PI - gap, .85);
      for (let i = -8; i <= 8; i++) {
        const a = TOP + i * Math.PI / 9, long = i % 3 === 0;
        c.beginPath(); c.moveTo(Math.cos(a) * r0, Math.sin(a) * r0); c.lineTo(Math.cos(a) * (r0 + (long ? 2.4 : 1.1)), Math.sin(a) * (r0 + (long ? 2.4 : 1.1)));
        c.strokeStyle = css(CALM, long ? .55 : .3); c.lineWidth = long ? .8 : .6; c.stroke();
      }
      c.beginPath(); c.moveTo(0, -r0 + .2); c.lineTo(-1.5, -r0 - 2.4); c.lineTo(1.5, -r0 - 2.4); c.closePath(); c.fillStyle = css(CALM, .7); c.fill();
      c.beginPath(); c.moveTo(0, r0); c.lineTo(0, r0 + 2.6); c.strokeStyle = 'rgba(255,74,58,.75)'; c.lineWidth = 1; c.stroke();
      // the thermometer: the glass, silver mercury at the normal
      c.beginPath(); c.moveTo(-1.9, 4); c.lineTo(-1.9, -9); c.arc(0, -9, 1.9, Math.PI, 0); c.lineTo(1.9, 4); c.arc(0, 7, 3.6, -Math.PI / 2 + .55, -Math.PI / 2 - .55 + TAU); c.closePath();
      c.fillStyle = 'rgba(200,210,222,.08)'; c.fill(); c.strokeStyle = css(CALM, .85); c.lineWidth = 1.1; c.stroke();
      c.fillStyle = 'rgba(200,210,222,.95)'; c.fillRect(-.95, -2, 1.9, 9); c.beginPath(); c.arc(0, 7, 2.5, 0, TAU); c.fill();
      number(c, ['36.6°'], 0, V.NumberY - V.RowY, CALM, 1);
    }
    function piece(c, tone, x, y, len, a) {
      const im = IMG['s_' + tone];
      if (!ready(im) || len <= 0) return;
      const iw = im.naturalWidth, ih = im.naturalHeight || iw * 14 / 308, per = iw / 308, body = Math.max(0, len - 8);
      c.save(); c.globalAlpha = a;
      c.drawImage(im, 0, 0, (2 + body) * per, ih, x - 2, y - 7, 2 + body, 14);
      c.drawImage(im, iw - 10 * per, 0, 10 * per, ih, x + body, y - 7, 10, 14);
      c.restore();
    }
    function air(c, kPx) {
      c.save(); c.translate(col(0), V.AirY);
      arc(c, kPx, SP.sky, TOP, TOP + TAU, .85); arc(c, kPx, SP.skyGlow, TOP, TOP + TAU, .35, true);
      pic(c, 'oxygen', -V.Icon / 2, -V.Icon / 2, V.Icon, V.Icon);
      c.restore();
      const P = 20 * AIR_UNIT;
      [1, 1, .45].forEach((f, i) => {
        const x = V.RowLeft + i * (P + V.PieceGap);
        if (f < 1) piece(c, 'darkSky', x, V.AirY, P, .9);
        piece(c, 'sky', x, V.AirY, P * f, .95);
      });
    }
    /** The vitals block at scale k with its unit (0, 0) at page (ox, oy). */
    function vitals(T, st, ox, oy, k) {
      const c = T.c, kPx = k * T.S;
      c.setTransform(kPx, 0, 0, kPx, ox * T.S, oy * T.S); c.globalAlpha = 1; c.globalCompositeOperation = 'source-over';
      const at = (i, fn) => { c.save(); c.translate(col(i), V.RowY); fn(); c.restore(); };
      at(0, () => chargeDial(c, kPx));
      at(1, () => tempDial(c, kPx));
      at(2, () => DRAW[T.cand.id](c, kPx, T, st));
      air(c, kPx);
    }
    function inset(T, st) {
      const c = T.c, x0 = 640, y0 = 24, w = 296, h = 332, cx = x0 + w / 2, cy = y0 + 132;
      world(T);
      rr(c, x0, y0, w, h, 8); c.fillStyle = 'rgba(6,8,12,.82)'; c.fill(); c.strokeStyle = 'rgba(140,160,190,.22)'; c.lineWidth = 1; c.stroke();
      const kPx = BIG * T.S;
      c.save(); rr(c, x0, y0, w, h, 8); c.clip();
      c.setTransform(kPx, 0, 0, kPx, cx * T.S, cy * T.S);
      DRAW[T.cand.id](c, kPx, T, st);
      c.restore();
      world(T);
      c.font = '12px system-ui,"Segoe UI",sans-serif'; c.fillStyle = 'rgba(214,226,240,.6)'; c.textBaseline = 'alphabetic'; c.textAlign = 'left';
      c.fillText('×3', x0 + 10, y0 + h - 10);
    }
    const mmss = s => `${Math.floor(s / 60)}:${String(Math.floor(s % 60)).padStart(2, '0')}`;
    function caption(T, st) {
      const c = T.c;
      world(T);
      c.textBaseline = 'alphabetic'; c.textAlign = 'left';
      c.font = '15px system-ui,"Segoe UI",sans-serif'; c.fillStyle = 'rgba(226,230,236,.92)';
      c.fillText((OPT.hold !== 'loop' ? 'Держим: ' : '') + (SAY[st.phase] || HOLD_SAY[st.phase]), 24, 34);
      const bits = [`${groups(kcalOf(st)).join(' ')} ккал`];
      if (st.s > 0) bits.push(`запас ${mmss(st.s)} (≈${Math.round(st.s * PER_S)} ккал)`);
      if (st.speed > 1.5) bits.push(`время ×${Math.round(st.speed)}`);
      if (OPT.slow) bits.push('показ ×¼');
      c.font = '13px ui-monospace,Consolas,monospace'; c.fillStyle = 'rgba(201,178,122,.9)';
      c.fillText(bits.join(' · '), 24, 56);
      // where the loop is: its segments, the current one lit
      if (st.u >= 0) {
        const x0 = 24, wd = 560, y = 72;
        for (const sg of SEGS) {
          const a = x0 + sg.t0 / L * wd, b = x0 + (sg.t0 + sg.d) / L * wd - 3, on = st.phase === sg.id;
          c.fillStyle = on ? 'rgba(239,217,172,.85)' : 'rgba(140,150,165,.25)'; c.fillRect(a, y, b - a, on ? 3 : 2);
        }
        c.fillStyle = '#fff'; c.fillRect(x0 + st.u / L * wd - .5, y - 3, 1.5, 9);
      }
    }

    // ---------- the clock, one for every tile, and the address ----------
    OPT.hold = 'loop';
    let clock = 0;
    const asked = typeof location === 'undefined' ? '' : location.hash.slice(1);
    for (const part of asked.split('&')) {
      const [key, v] = part.split('=');
      if (key === 'pause') OPT.playing = false;
      else if (key === 'slow') OPT.slow = true;
      else if (key === 'at' && isFinite(+v) && +v >= 0) clock = +v;
      else if (key === 'hold' && (v === 'loop' || HOLDS[v])) OPT.hold = v;
    }

    return {
      cands,
      expose: { L, SEGS, MAX, RATE, SLOW, PER_S, advance, eat, stateAt, HOLDS, levelOf },
      init(T) { T.time = clock; T.mk = { surplus: false, hungry: false }; },
      scene(T) {
        clock = Math.max(clock, ...tiles.map(t => t.time)); T.time = clock;
        const st = stateOf(T.time);
        T.st = st; T.mk = { surplus: false, hungry: false };
        back(T);
        vitals(T, st, V.Margin, LH - V.Below - V.Foot * NORMAL, NORMAL);
        inset(T, st);
        caption(T, st);
        world(T);
      },
    };
  },

  // build.js --break <name>: surplus no longer slows the drain; «Кольцо» forgets its surplus mark; the hold is ignored
  breaks: {
    fast: [['k -= SLOW * RATE * a', 'k -= RATE * a']],
    nomark: [['T.mk.surplus = true; /* A */', '']],
    hold: [['const held = HOLDS[OPT.hold];', 'const held = null;']],
  },

  // the rule (eating at full makes surplus, surplus drains 25 % slower); the loop through every state in order, one clock for every
  // tile; each look drawing its surplus and hunger marks exactly while they hold; the hold, the pause and a pick
  check(K) {
    const X = K.X;
    let ok = true;
    const said = new Set(), need = (c, m) => { if (c || said.has(m)) return; said.add(m); ok = false; console.log('  RULE', m); };
    const near = (a, b) => Math.abs(a - b) < 1e-6;
    const slow = 2000 - X.advance({ k: 2000, s: 1000 }, 600).k, full = 2000 - X.advance({ k: 2000, s: 0 }, 600).k;
    need(near(full, 500) && near(slow / full, .75), `surplus drains 25 % slower (${slow.toFixed(1)} against ${full.toFixed(1)} kcal in 10 min)`);
    const e1 = X.eat({ k: 2500, s: 0 }, 800), e2 = X.eat({ k: 2000, s: 0 }, 500), e3 = X.eat({ k: 2200, s: 0 }, 500);
    need(e1.k === 2500 && e1.s === 400 && e2.k === 2500 && e2.s === 0 && e3.k === 2500 && e3.s === 100, 'eating fills to full, the rest is surplus at 2 kcal a second');
    const ORDER = ['full', 'drain', 'ration', 'stew', 'surplus', 'drain0', 'hungry'];
    const N = Math.ceil(X.L * 60) + 30;
    const seq = K.tiles.map(() => []), bad = K.tiles.map(() => ({ s: 0, h: 0 })), seen = K.tiles.map(() => ({ s: 0, h: 0 }));
    let apart = 0, stewLow = 0, stewS = 0;
    const H = N, held = K.tiles.map(() => ({ s: 0, h: 0, wrong: 0 }));
    K.at(H, () => K.seg('holdMode', 3));
    K.at(H + 30, () => K.seg('holdMode', 4));
    K.at(H + 60, () => K.seg('holdMode', 0));
    K.at(H + 70, () => K.seg('playMode', 1));
    K.at(H + 110, () => K.seg('playMode', 0));
    K.at(H + 120, () => K.click(0, '.pick'));
    let paused = 0; const last = K.tiles.map(() => -1);
    K.run(H + 130, (t, f) => {
      const j = K.tiles.indexOf(t), st = t.st;
      if (f > H + 71 && f < H + 109) { if (last[j] >= 0 && t.time !== last[j]) K.fail(`${t.cand.id}: time ran while paused`); paused++; }
      last[j] = t.time;
      if (f >= H + 5 && f < H + 28) { if (t.mk.surplus && st.s > 0) held[j].s++; else held[j].wrong++; }
      if (f >= H + 35 && f < H + 58) { if (t.mk.hungry && !t.mk.surplus && st.k <= 0) held[j].h++; else held[j].wrong++; }
      if (f >= H) return;
      const q = seq[j];
      if (q[q.length - 1] !== st.phase) q.push(st.phase);
      if (t.mk.surplus !== (st.s > 0)) bad[j].s++;
      if (t.mk.hungry !== (st.k <= 0)) bad[j].h++;
      if (t.mk.surplus) seen[j].s++;
      if (t.mk.hungry) seen[j].h++;
      if (j > 0 && Math.abs(st.k - K.tiles[0].st.k) > 1e-9) apart++;
      if (st.phase === 'stew' && st.since > .6) { if (st.k < 2495) stewLow++; else stewS = Math.max(stewS, st.s); }
    });
    K.tiles.forEach((t, j) => {
      const id = t.cand.id, q = seq[j];
      let i = 0; for (const p of q) if (p === ORDER[i]) i++;
      console.log(`${id}: phases ${q.join('>')}; surplus mark ${seen[j].s} frames (${bad[j].s} wrong), hunger ${seen[j].h} (${bad[j].h} wrong); held surplus ${held[j].s}, hungry ${held[j].h}, wrong ${held[j].wrong}`);
      need(i === ORDER.length, `${id}: the loop goes through every state in order`);
      need(bad[j].s === 0 && seen[j].s > 100, `${id}: the surplus mark shows exactly while surplus runs`);
      need(bad[j].h === 0 && seen[j].h > 100, `${id}: the hunger mark shows exactly at 0`);
      need(held[j].s > 20 && held[j].h > 20 && held[j].wrong === 0, `${id}: the held state shows in the tile`);
    });
    need(apart === 0, `every tile on one clock (${apart} frames apart)`);
    need(stewLow === 0 && stewS > 390, `the stew is eaten at a full bar and becomes surplus (${stewS.toFixed(0)} s)`);
    need(paused > 30, 'the pause held');
    const doc = K.picked();
    console.log('loop', X.L.toFixed(1), 's | pick:', JSON.stringify(doc));
    need(doc && doc.pick === K.tiles[0].cand.id && Object.keys(doc).join() === 'pick', 'the pick saves the look alone');
    return ok;
  },
};
