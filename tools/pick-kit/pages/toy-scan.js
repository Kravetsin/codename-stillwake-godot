// The helmet scanner's lens light (docs/plans/inventor-toys.md, step C): the picked card «Три глазка», a curved brass plate with three
// lenses on the helmet's cheek, painted raw by GPT in our ink and watercolour, off and lit in three colours, shrunk by area to the
// game's hd size; on the game's own hero scanning a crate, and on every helmet the game has. An art-pick page on tools/pick-kit;
// the pictures are refs/toys/*.png (uncommitted).
// node tools/pick-kit/build.js tools/pick-kit/pages/toy-scan.js <out-dir> [--break <name>]
const HELMETS = ['helmet', 'heavyHelmet', 'heatedHelmet', 'heatHelmet', 'dustHelmet', 'hideHelmet', 'boilerHelmet', 'brassHelmet', 'beakHelmet', 'roninHelmet', 'knightHelmet', 'reliquaryHelmet', 'skullHelmet', 'ramHelmet', 'bathysphereHelmet', 'paradeHelmet'];
const R = 'tools/pick-kit/refs/toys/';
const pictures = {
  body: R + 'hero-body.png', arm: R + 'hero-arm.png', hand0: R + 'hero-hand0.png', crate: 'game/art/hd/debris/crate_03.png',
  scanOff: R + 'scanOff.png', scanGreen: R + 'scanGreen.png', scanAmber: R + 'scanAmber.png', scanWhite: R + 'scanWhite.png', scanIcon: R + 'scanIcon.png',
};
for (const h of HELMETS) { pictures['head_' + h] = R + `head-${h}.png`; pictures['collar_' + h] = R + `collar-${h}.png`; }

module.exports = {
  title: 'Сканер на шлеме',
  heading: 'Сканер «Три глазка»: каким светом',
  window: false,
  kitBars: ['speedMode', 'playMode'],
  lead: `
<p class="lead">Вид выбран: «Три глазка». GPT нарисовал пластину в нашей туши и акварели — выключенную и горящую тремя цветами, — картинка <b>ужата до размера игры</b>: 16×24 точки, 4×6 пикселей мира, глазок около пикселя. Решаем цвет: зелёный, как на карточке, тёплый янтарь, как у ламп, или холодный белый.</p>
<p class="lead">Указатель уходит на ящик — сканер включается, глазки мигают и горят, по одному вспыхивая, как точки сканера в игре; уходит — гаснет. Наведи мышь на ящик сам. Сверху — тот же сканер на каждом шлеме игры, справа — голова крупно, ×3.</p>
<p class="miss">Не показано: что сканер читает (полоска прочности — заглушка в игре, тут её нет); свет Godot — вспышка тут нарисована ореолом; поворот головы к указателю; плащи и капюшоны без шлема; звук.</p>`,
  toggles: [],
  pick: { doc: 'picks/toyScan', subject: 'Сканер «Три глазка», цвет', what: ['подсветку', 'подсветкой'] },
  pictures,

  page() {
    const TAU = Math.PI * 2;
    // the hero's pictures (refs/toys/hero-*.png, from the game's hd parts placed as Figure.cs places them): the feet at (64, 192)
    // of the box; each helmet's head and collar on the same box, the helmet's own 76 x 72 picture at (26, 13) of it
    const BODY = [64, 192], SHO = [0, -102], WRIST = 44, ARM_AT = [12, 12], HAND_AT = [24, 20], HELM_BOX = [26, 13, 76, 72];
    const HELMETS = Object.keys(IMG).filter(k => k.startsWith('head_')).map(k => k.slice(5));
    // where the plate's top left sits on each helmet's picture: just behind the glass at its middle height (the scratchpad's
    // place.js, from each visor's picture), its right edge 4 px over the glass's rim
    const PLACE = { helmet: [38, 28], heavyHelmet: [39, 23], heatedHelmet: [35, 29], heatHelmet: [37, 31], dustHelmet: [35, 26], hideHelmet: [34, 29], boilerHelmet: [35, 29] };
    const placeOf = h => PLACE[h] || PLACE.helmet;   // the helmet skins are painted over the basic helmet's opening
    const PLATE_W = 16;   // the plate's width the places were made for; a wider picture keeps its right edge there
    // the lenses' middles on the plate, top to bottom; the scanner's dots light one at a time, 220 ms each, then none (Figure.ScannerDotMs)
    const LENSES = [[9, 11.5], [5.8, 16.5], [10.5, 19.5]], DOT_MS = 220, FLICKER = .15;
    const FEET = [200, FLOOR_Y], CRATE = [520, FLOOR_Y - 68, 68, 68];
    const GALLERY = { x: 150, y: 22, dx: 104, dy: 94, per: 8 };
    const INSET = { x: 712, y: 238, w: 270, h: 222, k: 3 };
    // the pointer: resting in the open, over the crate from 2 to 5 s, back
    const REST = [420, 250], ON = [CRATE[0] + 34, CRATE[1] + 34], L = 7;
    const PATH = [[0, REST], [1.4, REST], [2, ON], [5, ON], [5.6, REST], [L, REST]];
    const cands = [
      { id: 'green', name: 'Зелёный', idea: 'Как на карточке: бледно-зелёные глазки, цвет приборов и экранов.', time: 'Картинка 16×24 точки, глазок около 1 пикселя мира.', pic: 'scanGreen', rgb: [150, 232, 120] },
      { id: 'amber', name: 'Тёплый янтарь', idea: 'Жёлто-оранжевые глазки, тот же тёплый свет, что у ламп и дрона-фонаря.', time: 'Картинка 17×24 точки.', pic: 'scanAmber', rgb: [255, 182, 70] },
      { id: 'white', name: 'Холодный белый', idea: 'Голубовато-белые глазки, холодный свет прибора.', time: 'Картинка 16×24 точки.', pic: 'scanWhite', rgb: [214, 234, 255] },
    ];
    const pic = (c, k, x, y) => { if (ready(IMG[k])) c.drawImage(IMG[k], x, y); };

    function ghost(t) {
      for (let i = 0; i < PATH.length - 1; i++) { const [a, p] = PATH[i], [b, q] = PATH[i + 1]; if (t < b) return lerp2(p, q, sm((t - a) / (b - a))); }
      return REST;
    }
    const onCrate = P => !!P && P[0] >= CRATE[0] && P[0] < CRATE[0] + CRATE[2] && P[1] >= CRATE[1] && P[1] < CRATE[1] + CRATE[3];
    // the scanner's state: off, or lit since `since` (s of the tile's clock); flickering for its first FLICKER s; the dot lit
    function stateOf(T) {
      const lit = T.since !== null, u = lit ? T.time - T.since : 0;
      const on = lit && (u >= FLICKER || Math.floor(u / .05) % 2 === 0);
      const k = Math.floor(u * 1000 / DOT_MS) % (LENSES.length + 1);
      return { lit, on, dot: on && u >= FLICKER && k < LENSES.length ? k : -1 };
    }
    function step(T) {
      const P = T.real ? T.ptr : ghost(((T.time % L) + L) % L);
      const scan = onCrate(P);
      if (scan && T.since === null) T.since = T.time;
      if (!scan) T.since = null;
      T.P = P; T.st = stateOf(T);
    }

    // the plate on a helmet whose picture's top left is at (x, y): its picture, lit or not, and a glow on the dot that is lit
    function plate(c, cand, st, x, y, helmet) {
      const im = IMG[st.on ? cand.pic : 'scanOff']; if (!ready(im)) return;
      const p = placeOf(helmet), px = x + p[0] - (im.naturalWidth - PLATE_W), py = y + p[1];
      c.drawImage(im, px, py);
      if (st.on) for (const [i, l] of LENSES.entries()) halo(c, px + l[0], py + l[1], i === st.dot ? 5 : 3, cand.rgb, i === st.dot ? .7 : .28);
    }
    function head(c, cand, st, h, x, y) {
      pic(c, 'head_' + h, x - HELM_BOX[0], y - HELM_BOX[1]);
      plate(c, cand, st, x, y, h);
      pic(c, 'collar_' + h, x - HELM_BOX[0], y - HELM_BOX[1]);
    }
    function hero(c, cand, st) {
      c.save(); c.translate(FEET[0], FEET[1]);
      pic(c, 'body', -BODY[0], -BODY[1]);
      c.save(); c.translate(SHO[0], SHO[1]); pic(c, 'arm', -ARM_AT[0], -ARM_AT[1]); pic(c, 'hand0', -HAND_AT[0], WRIST - HAND_AT[1]); c.restore();
      c.restore();
      head(c, cand, st, 'helmet', FEET[0] - BODY[0] + HELM_BOX[0], FEET[1] - BODY[1] + HELM_BOX[1]);
    }
    function bagSlot(c) {
      rr(c, 16.5, 16.5, 44, 44, 2); c.fillStyle = 'rgba(20,32,50,.85)'; c.fill(); c.strokeStyle = 'rgba(140,196,255,.4)'; c.lineWidth = 1; c.stroke();
      if (ready(IMG.scanIcon)) c.drawImage(IMG.scanIcon, 20, 20, 36, 36);
      c.font = '12px system-ui,"Segoe UI",sans-serif'; c.fillStyle = 'rgba(214,226,240,.7)'; c.textBaseline = 'alphabetic'; c.fillText('в сумке', 16, 76);
    }
    const helmAt = i => [GALLERY.x + (i % GALLERY.per) * GALLERY.dx, GALLERY.y + Math.floor(i / GALLERY.per) * GALLERY.dy];

    return {
      cands,
      expose: { L, PATH, CRATE, onCrate, stateOf, placeOf, HELMETS, FLICKER, LENSES },
      init(T) { T.since = null; T.st = { lit: false, on: false, dot: -1 }; },
      scene(T) {
        step(T);
        const c = T.c, cand = T.cand, st = T.st;
        world(T); drawBack(T);
        world(T);
        HELMETS.forEach((h, i) => { const [x, y] = helmAt(i); head(c, cand, st, h, x, y); });
        pic(c, 'crate', CRATE[0], CRATE[1]);
        hero(c, cand, st);
        // the head again, ×3
        const I = INSET, hx = FEET[0] - BODY[0] + HELM_BOX[0] + HELM_BOX[2] / 2, hy = FEET[1] - BODY[1] + HELM_BOX[1] + HELM_BOX[3] / 2 + 4;
        c.save(); rr(c, I.x, I.y, I.w, I.h, 6); c.fillStyle = '#070a10'; c.fill(); c.clip();
        c.translate(I.x + I.w / 2, I.y + I.h / 2); c.scale(I.k, I.k); c.translate(-hx, -hy); hero(c, cand, st); c.restore();
        world(T); rr(c, I.x + .5, I.y + .5, I.w - 1, I.h - 1, 6); c.strokeStyle = 'rgba(140,196,255,.35)'; c.lineWidth = 1; c.stroke();
        c.font = '12px system-ui,"Segoe UI",sans-serif'; c.fillStyle = 'rgba(214,226,240,.75)'; c.textBaseline = 'alphabetic'; c.fillText('×3', I.x + 8, I.y + I.h - 8);
        bagSlot(c);
        if (T.P && !T.real) drawCursor(c, T.P[0], T.P[1]);
        c.font = '13px system-ui,"Segoe UI",sans-serif'; c.fillStyle = 'rgba(214,226,240,.8)'; c.textBaseline = 'alphabetic';
        c.fillText(st.lit ? 'сканирует: указатель на ящике, глазки горят' : 'выключен: указатель ни на чём', 24, 512);
        if (OPT.slow) { c.font = '12px system-ui,"Segoe UI",sans-serif'; c.fillStyle = 'rgba(214,190,140,.85)'; c.fillText('×¼', 24, 490); }
      },
    };
  },

  // build.js --break <name>: the scanner stays lit after the pointer leaves; the plate slips off a helmet's cheek
  breaks: {
    stuck: [['if (!scan) T.since = null;', '']],
    slip: [["heatHelmet: [37, 31]", "heatHelmet: [57, 31]"]],
  },

  // the loop live: lit exactly while the pointer is on the crate (after its flicker), each dot in turn; every helmet's plate on its
  // cheek; then the real pointer, a pause and a pick
  check(K) {
    const X = K.X;
    let ok = true;
    const said = new Set(), need = (c, m) => { if (c || said.has(m)) return; said.add(m); ok = false; console.log('  RULE', m); };
    need(X.HELMETS.length === 16, `every helmet shown (${X.HELMETS.length})`);
    for (const h of X.HELMETS) { const p = X.placeOf(h); need(p[0] >= 26 && p[0] + 16 <= 60 && p[1] >= 16 && p[1] + 24 <= 60, `${h}: the plate sits on the cheek (${p})`); }
    const N = Math.round(X.L * 60) * 2, per = K.tiles.map(() => ({ lit: 0, off: 0, wrong: 0, dots: new Set(), flicker: 0 }));
    let paused = 0; const last = K.tiles.map(() => -1);
    K.at(N, () => K.ptrAll([X.CRATE[0] + 10, X.CRATE[1] + 10]));
    K.at(N + 30, () => K.ptrAll(null));
    K.at(N + 40, () => K.seg('playMode', 1));
    K.at(N + 80, () => K.seg('playMode', 0));
    K.at(N + 90, () => K.click(2, '.pick'));
    const real = K.tiles.map(() => ({ on: 0 }));
    K.run(N + 100, (t, f) => {
      const j = K.tiles.indexOf(t), q = per[j];
      if (f > N + 41 && f < N + 79) { if (last[j] >= 0 && t.time !== last[j]) K.fail(`${t.cand.id}: time ran while paused`); paused++; }
      last[j] = t.time;
      if (f >= N && f < N + 30 && t.st.lit) real[j].on++;
      if (f >= N) return;
      const scan = X.onCrate(t.P), st = t.st;
      if (scan !== st.lit) q.wrong++;
      if (st.lit) { q.lit++; if (st.dot >= 0) q.dots.add(st.dot); if (!st.on) q.flicker++; } else q.off++;
    });
    K.tiles.forEach((t, j) => {
      const q = per[j], id = t.cand.id;
      console.log(`${id}: lit ${q.lit} frames (${q.flicker} flicker), off ${q.off}, wrong ${q.wrong}, dots ${[...q.dots].join(',')}, real pointer lit ${real[j].on}`);
      need(q.wrong === 0, `${id}: lit exactly while the pointer is on the crate (${q.wrong} frames wrong)`);
      need(q.lit > 200 && q.off > 200, `${id}: both states drawn`);
      need(q.dots.size === 3 && q.flicker > 2, `${id}: it flickers on and each lens lights in turn`);
      need(real[j].on > 20, `${id}: the real pointer on the crate lights it`);
    });
    need(paused > 30, 'the pause held');
    const doc = K.picked();
    console.log('pick:', JSON.stringify(doc));
    need(doc && doc.pick === K.tiles[2].cand.id && Object.keys(doc).join() === 'pick', 'the pick saves the colour alone');
    return ok;
  },
};
