// The throw reel's look (docs/plans/inventor-toys.md, step C): the two picked cards, «Рулетка» and «Круглая катушка», painted raw by
// GPT in our ink and watercolour and shrunk by area to the game's hd size, on the forearm of the game's own hero, through a throw: at
// rest, the axe thrown with the line paying out, striking a crate, hauled home, back in the hand. An art-pick page on tools/pick-kit.
// The pictures are refs/toys/*.png (uncommitted): the reels cut from a Codex sheet, the hero put together from game/art/hd's parts.
// node tools/pick-kit/build.js tools/pick-kit/pages/toy-reel.js <out-dir> [--break <name>]
module.exports = {
  title: 'Катушка для броска',
  heading: 'Катушка для броска: какой вид',
  window: false,
  kitBars: ['speedMode', 'playMode'],
  lead: `
<p class="lead">Две карточки, которые ты выбрал, перерисованы GPT в нашей туши и акварели и <b>ужаты до размера игры</b>: точка картинки — четверть пикселя мира, как у всех картинок героя. Герой собран из игровых картинок, топор игровой. Правой кнопкой герой бросает топор, леска разматывается, топор бьёт ящик, катушка тянет его обратно в руку.</p>
<p class="lead">Слева вверху — значок в сумке, справа вверху — предплечье крупно, ×2,5, той же ужатой картинкой.</p>
<p class="miss">Не показано: кувалда и копьё (только топор); бег и прыжок — герой стоит; поза броска условная, рука прямая, без игрового замаха; в игре леска сейчас выстреливает из кулака, когда топор остановился, а здесь сматывается с катушки весь полёт; звук; свет мира — всё ровно освещено.</p>`,
  toggles: [],
  pick: { doc: 'picks/toyReel', subject: 'Катушка для броска, вид', what: ['катушку', 'катушкой'] },
  pictures: {
    body: 'tools/pick-kit/refs/toys/hero-body.png', head: 'tools/pick-kit/refs/toys/head-helmet.png', collar: 'tools/pick-kit/refs/toys/collar-helmet.png',
    arm: 'tools/pick-kit/refs/toys/hero-arm.png', hand0: 'tools/pick-kit/refs/toys/hero-hand0.png', hand1: 'tools/pick-kit/refs/toys/hero-hand1.png',
    axe: 'game/art/hd/hero_axe.png', crate: 'game/art/hd/debris/crate_03.png',
    tape: 'tools/pick-kit/refs/toys/tape.png', spool: 'tools/pick-kit/refs/toys/spool.png',    tapeIcon: 'tools/pick-kit/refs/toys/tapeIcon.png', spoolIcon: 'tools/pick-kit/refs/toys/spoolIcon.png',
  },

  page() {
    const TAU = Math.PI * 2;
    // the hero's pictures (refs/toys/hero-*.png, from the game's hd parts placed as Figure.cs places them): the body's feet at
    // (64, 192) of its box; the near arm's shoulder at (12, 12) of its box, 102 px above the feet, the wrist 44 below it; a hand's
    // wrist at (24, 20) of its frame, the fist 10 below
    const BODY = [64, 192], SHO = [0, -102], WRIST = 44, FIST = [1, 54], ARM_AT = [12, 12], HAND_AT = [24, 20];
    // HeldLook.FireAxe drawn at Drawn (0.75): its picture's size, the grip the fist closes on, the haft's end, the edge's far end (EdgeTo)
    const AXE = { w: 102, h: 39, grip: [12.3, 11.55], end: [0, 11.55], tip: [100.2, 32.7] };
    // Figure's thread: 0.6 world px, pale blue-white
    const THREAD = { w: .6 * Z, rgb: [219, 235, 255], a: .85 };
    const FEET = [300, FLOOR_Y], CRATE = [690, FLOOR_Y - 68], HIT = [694, 424];
    // the loop, s: rest, wind back, swing, release, strike, knocked back, hauled from, caught, arm down
    const AT = { wind: 1, swing: 1.16, release: 1.3, swung: 1.34, hit: 1.86, knocked: 2.06, haul: 2.6, caught: 3.4, down: 4.1, L: 6.4 };
    const AIM = 1.45, A_HIT = -.5 + TAU, KNOCK = [-16, 4];
    const INSET = { x: 690, y: 16, w: 290, h: 230, k: 2.5, at: [328, 388] };   // the forearm, ×2.5, about the page point `at`
    const rot = (p, a) => [p[0] * Math.cos(a) - p[1] * Math.sin(a), p[0] * Math.sin(a) + p[1] * Math.cos(a)];
    const add = (a, b) => [a[0] + b[0], a[1] + b[1]], sub = (a, b) => [a[0] - b[0], a[1] - b[1]], mul = (a, k) => [a[0] * k, a[1] * k];
    const angTo = (a, b) => Math.atan2(b[1] - a[1], b[0] - a[0]);
    const aLerp = (a, b, k) => { let d = b - a; while (d > Math.PI) d -= TAU; while (d < -Math.PI) d += TAU; return a + d * k; };
    const pic = (c, k, x, y) => { if (ready(IMG[k])) c.drawImage(IMG[k], x, y); };

    // the reels: each picture's size, where its drum's middle sits down the forearm (px below the shoulder), the drum that turns
    // (its middle and radius, picture px) and where the line leaves it; the picture lies along the forearm, its right end to the hand
    const cands = [
      { id: 'tape', name: 'Рулетка', idea: 'Плоский латунный корпус вдоль предплечья, ремешки поперёк руки; леска выходит из щели у кисти, круглая крышка барабана крутится.',
        time: 'Картинка 19×13 точек: 4,8×3,3 пикселя мира, предплечье 5 пикселей.', pic: 'tape', icon: 'tapeIcon', at: 31, drum: [10.2, 6.6], r: 3.6, out: [18.3, 6.6] },
      { id: 'spool', name: 'Круглая катушка', idea: 'Плоская катушка со спицами в круглом корпусе на тыльной стороне запястья; леска уходит через ушко, катушка крутится.',
        time: 'Картинка 21×25 точек: 5,3×6,3 пикселя мира.', pic: 'spool', icon: 'spoolIcon', at: 34, drum: [9, 12.7], r: 6.5, out: [19.6, 11.6] },
    ];

    // ---------- the loop: the arm's turn forward (rad), the axe's grip and turn, the line, what is happening ----------
    const ease = (t, a, b) => sm((t - a) / (b - a));
    function armTurn(t) {
      if (t < AT.wind) return 0;
      if (t < AT.swing) return lerp(0, -.75, ease(t, AT.wind, AT.swing));
      if (t < AT.swung) return lerp(-.75, 1.55, ease(t, AT.swing, AT.swung));
      if (t < AT.caught) return lerp(1.55, AIM, ease(t, AT.swung, AT.swung + .3));
      return lerp(AIM, 0, ease(t, AT.caught + .1, AT.down));
    }
    // a point of the near arm's frame (its shoulder at 0, down the arm +y) on the page
    const armPt = (th, p) => add(add(FEET, SHO), rot(p, -th));
    const fistAt = th => armPt(th, FIST);
    // the axe's grip where it strikes: its edge's far end on the crate's face
    const G_HIT = sub(HIT, rot(sub(AXE.tip, AXE.grip), A_HIT));
    const G_REL = fistAt(armTurn(AT.release)), A_REL = -armTurn(AT.release);
    const G_KNOCK = add(G_HIT, KNOCK), A_KNOCK = A_HIT - .25;
    function axeAt(t) {
      const th = armTurn(t);
      if (t < AT.release || t >= AT.caught) return { hand: true, g: fistAt(th), a: -th };
      if (t < AT.hit) {
        const u = (t - AT.release) / (AT.hit - AT.release), mid = add(mul(add(G_REL, G_HIT), .5), [0, -70]);
        return { g: bez(G_REL, mid, G_HIT, u), a: lerp(A_REL, A_HIT, 1 - (1 - u) * (1 - u)) };
      }
      if (t < AT.haul) { const u = sm((t - AT.hit) / (AT.knocked - AT.hit)); return { g: lerp2(G_HIT, G_KNOCK, u), a: lerp(A_HIT, A_KNOCK, u) }; }
      // hauled home by the haft's end: it turns to trail the line, then to the hand's hold
      const u = (t - AT.haul) / (AT.caught - AT.haul), f = fistAt(th), g = add(lerp2(G_KNOCK, f, sm(u)), [0, -22 * Math.sin(Math.PI * u)]);
      const trail = angTo(f, G_KNOCK);
      const a = u < .3 ? aLerp(A_KNOCK, trail, sm(u / .3)) : u < .7 ? trail : aLerp(trail, -th, sm((u - .7) / .3));
      return { g, a };
    }
    const phaseOf = t => t < AT.wind ? 'rest' : t < AT.release ? 'throw' : t < AT.hit ? 'fly' : t < AT.haul ? 'hit' : t < AT.caught ? 'haul' : t < AT.down ? 'caught' : 'rest';
    const SAY = { rest: 'покой: катушка на предплечье, крючок на конце рукояти', throw: 'бросок: рука идёт вперёд', fly: 'топор летит, леска сматывается с катушки',
      hit: 'топор ударил ящик и отскочил, леска натягивается', haul: 'катушка тянет топор назад', caught: 'топор снова в руке' };
    // the whole moment: arm, axe, the line from the reel's mouth to the hook on the haft's end, its slack, the drum's turn
    function momentOf(cand, t) {
      const th = armTurn(t), ax = axeAt(t), out = armPt(th, reelPt(cand, cand.out)), end = add(ax.g, rot(sub(AXE.end, AXE.grip), ax.a));
      const len = Math.hypot(end[0] - out[0], end[1] - out[1]);
      const slack = t >= AT.hit && t < AT.haul ? 16 * (1 - sm((t - AT.hit) / (AT.haul - AT.hit - .1))) : t >= AT.release && t < AT.hit ? 5 : 0;
      return { t, th, ax, out, end, len, slack, phase: phaseOf(t), spin: -len / cand.r };
    }
    // a reel picture's point in the arm's frame: turned a quarter so its right end points down the arm, its drum at `at`
    const reelPt = (cand, p) => add([0, cand.at], rot(sub(p, cand.drum), Math.PI / 2));

    // ---------- drawing ----------
    function reel(c, cand, spin) {
      const im = IMG[cand.pic]; if (!ready(im)) return;
      c.save(); c.translate(0, cand.at); c.rotate(Math.PI / 2); c.translate(-cand.drum[0], -cand.drum[1]);
      c.drawImage(im, 0, 0);
      // the drum again, turned, inside its own round
      c.save(); c.beginPath(); c.arc(cand.drum[0], cand.drum[1], cand.r, 0, TAU); c.clip();
      c.translate(cand.drum[0], cand.drum[1]); c.rotate(spin); c.drawImage(im, -cand.drum[0], -cand.drum[1]); c.restore();
      c.restore();
    }
    function axe(c, g, a) { if (!ready(IMG.axe)) return; c.save(); c.translate(g[0], g[1]); c.rotate(a); c.drawImage(IMG.axe, -AXE.grip[0], -AXE.grip[1], AXE.w, AXE.h); c.restore(); }
    function line(c, m) {
      const mid = add(mul(add(m.out, m.end), .5), [0, m.slack]);
      // docked, the line is a thin dark cord; it turns into the pale thread as it pays out
      const k = Math.min(1, Math.max(0, (m.len - 25) / 40)), DARK = [46, 51, 58];
      c.save(); c.lineCap = 'round'; c.lineWidth = 1.2 + (THREAD.w - 1.2) * k;
      c.strokeStyle = css(DARK.map((v, i) => Math.round(v + (THREAD.rgb[i] - v) * k)), .9 + (THREAD.a - .9) * k);
      c.beginPath(); c.moveTo(m.out[0], m.out[1]); c.quadraticCurveTo(mid[0], mid[1], m.end[0], m.end[1]); c.stroke(); c.restore();
      // a small dark-steel ring on the pommel, about 1 by 2 world px, long side along the line
      if (m.len > 2) {
        c.save(); c.translate(m.end[0], m.end[1]); c.rotate(angTo(mid, m.end));
        c.beginPath(); c.ellipse(-3, 0, 3.4, 1.9, 0, 0, TAU);
        c.lineWidth = 1.6; c.strokeStyle = 'rgb(46,51,58)'; c.stroke();
        c.beginPath(); c.ellipse(-3, 0, 3.4, 1.9, 0, Math.PI * 1.1, Math.PI * 1.9);
        c.lineWidth = .7; c.strokeStyle = 'rgb(104,112,122)'; c.stroke();
        c.restore();
      }
    }
    function drawScene(c, T, m) {
      const cand = T.cand;
      pic(c, 'crate', CRATE[0], CRATE[1]);
      c.save(); c.translate(FEET[0], FEET[1]);
      pic(c, 'body', -BODY[0], -BODY[1]); pic(c, 'head', -BODY[0], -BODY[1]);
      // the near arm, its reel, the axe held across the fist, the hand over the haft
      c.save(); c.translate(SHO[0], SHO[1]); c.rotate(-m.th);
      pic(c, 'arm', -ARM_AT[0], -ARM_AT[1]);
      reel(c, cand, m.spin);
      if (m.ax.hand && ready(IMG.axe)) c.drawImage(IMG.axe, FIST[0] - AXE.grip[0], FIST[1] - AXE.grip[1], AXE.w, AXE.h);
      pic(c, m.ax.hand || m.phase === 'haul' ? 'hand0' : 'hand1', -HAND_AT[0], WRIST - HAND_AT[1]);
      c.restore();
      pic(c, 'collar', -BODY[0], -BODY[1]);
      c.restore();
      line(c, m);
      if (!m.ax.hand) axe(c, m.ax.g, m.ax.a);
      // the strike: a few chips off the crate
      const k = (m.t - AT.hit) / .35;
      if (k > 0 && k < 1) for (let i = 0; i < 5; i++) { const a = -2.2 + i * .45, d = 6 + 26 * k; c.fillStyle = css([150, 120, 84], 1 - k); c.fillRect(HIT[0] + Math.cos(a) * d - 1, HIT[1] + Math.sin(a) * d - 1 + 30 * k * k, 2.5, 2.5); }
    }
    function bagSlot(c, cand) {
      rr(c, 16.5, 16.5, 44, 44, 2); c.fillStyle = 'rgba(20,32,50,.85)'; c.fill(); c.strokeStyle = 'rgba(140,196,255,.4)'; c.lineWidth = 1; c.stroke();
      if (ready(IMG[cand.icon])) c.drawImage(IMG[cand.icon], 20, 20, 36, 36);
      c.font = '12px system-ui,"Segoe UI",sans-serif'; c.fillStyle = 'rgba(214,226,240,.7)'; c.textBaseline = 'middle'; c.fillText('в сумке', 68, 38);
    }

    return {
      cands,
      expose: { AT, momentOf, reelPt, armTurn, CRATE, HIT, AXE, FIST, fistAt, FLOOR: FLOOR_Y },
      init(T) { T.m = null; },
      scene(T) {
        const c = T.c, t = ((T.time % AT.L) + AT.L) % AT.L, m = T.m = momentOf(T.cand, t);
        world(T); drawBack(T);
        world(T); drawScene(c, T, m);
        // the pointer on the crate while the hero aims and throws
        if (t > .4 && t < AT.hit) drawCursor(c, CRATE[0] + 30, CRATE[1] + 22);
        // the forearm again, ×2.5
        const I = INSET;
        world(T); c.save(); rr(c, I.x, I.y, I.w, I.h, 6); c.fillStyle = '#070a10'; c.fill(); c.clip();
        c.translate(I.x + I.w / 2, I.y + I.h / 2); c.scale(I.k, I.k); c.translate(-I.at[0], -I.at[1]);
        drawScene(c, T, m); c.restore();
        world(T); rr(c, I.x + .5, I.y + .5, I.w - 1, I.h - 1, 6); c.strokeStyle = 'rgba(140,196,255,.35)'; c.lineWidth = 1; c.stroke();
        c.font = '12px system-ui,"Segoe UI",sans-serif'; c.fillStyle = 'rgba(214,226,240,.75)'; c.textBaseline = 'alphabetic'; c.fillText('×2,5', I.x + 8, I.y + I.h - 8);
        bagSlot(c, T.cand);
        c.font = '13px system-ui,"Segoe UI",sans-serif'; c.fillStyle = 'rgba(214,226,240,.8)'; c.textBaseline = 'alphabetic'; c.fillText(SAY[m.phase], 24, 512);
        if (OPT.slow) { c.font = '12px system-ui,"Segoe UI",sans-serif'; c.fillStyle = 'rgba(214,190,140,.85)'; c.fillText('×¼', 24, 490); }
      },
    };
  },

  // build.js --break <name>: the axe comes home short of the hand; the line leaves the reel's middle, not its mouth
  breaks: {
    short: [["return lerp(AIM, 0, ease(t, AT.caught + .1, AT.down));", "return lerp(AIM, .6, ease(t, AT.caught + .1, AT.down));"],
      ["if (t < AT.release || t >= AT.caught) return { hand: true, g: fistAt(th), a: -th };", "if (t < AT.release) return { hand: true, g: fistAt(th), a: -th }; if (t >= AT.caught) return { hand: true, g: fistAt(AIM), a: -AIM };"]],
    mouth: [['out = armPt(th, reelPt(cand, cand.out))', 'out = armPt(th, reelPt(cand, cand.drum))']],
  },

  // the loop read frame by frame for each reel: the axe never jumps, is in the hand at rest, strikes the crate's face; the line
  // leaves the reel's mouth by the wrist and only grows while the axe flies; then a pause and a pick
  check(K) {
    const X = K.X;
    let ok = true;
    const said = new Set(), need = (c, m) => { if (c || said.has(m)) return; said.add(m); ok = false; console.log('  RULE', m); };
    const d = (a, b) => Math.hypot(a[0] - b[0], a[1] - b[1]);
    for (const t of K.tiles) {
      const cand = t.cand, id = cand.id, FPS = 60, N = Math.round(X.AT.L * FPS);
      let jump = 0, jumpAt = 0, turn = 0, prev = null, grewBack = 0;
      for (let i = 0; i <= N; i++) {
        const m = X.momentOf(cand, i / FPS);
        if (prev) {
          const step = d(m.ax.g, prev.ax.g); if (step > jump) { jump = step; jumpAt = i / FPS; }
          turn = Math.max(turn, Math.abs(Math.atan2(Math.sin(m.ax.a - prev.ax.a), Math.cos(m.ax.a - prev.ax.a))));
          if (m.phase === 'fly' && m.len < prev.len - .5) grewBack++;
        }
        if (m.phase === 'rest') need(d(m.ax.g, X.fistAt(m.th)) < .01, `${id}: the axe is in the hand at rest`);
        need(m.end[1] < X.FLOOR && m.ax.g[1] < X.FLOOR, `${id}: the axe goes into the floor`);
        prev = m;
      }
      const m0 = X.momentOf(cand, 0), mN = X.momentOf(cand, X.AT.L - 1e-6);
      // the edge on the crate's face as it strikes
      const hit = X.momentOf(cand, X.AT.hit + 1e-6), rotP = (p, a) => [p[0] * Math.cos(a) - p[1] * Math.sin(a), p[0] * Math.sin(a) + p[1] * Math.cos(a)];
      const off = rotP([X.AXE.tip[0] - X.AXE.grip[0], X.AXE.tip[1] - X.AXE.grip[1]], hit.ax.a), edge = [hit.ax.g[0] + off[0], hit.ax.g[1] + off[1]];
      console.log(`${id}: biggest step ${jump.toFixed(1)} px at ${jumpAt.toFixed(2)} s, turn ${turn.toFixed(2)} rad a frame, edge at ${edge.map(v => v.toFixed(1))}, the line at rest ${m0.len.toFixed(1)} px`);
      need(jump < 40, `${id}: the axe jumps ${jump.toFixed(1)} px at ${jumpAt.toFixed(2)} s`);
      need(turn < .5, `${id}: the axe turns ${turn.toFixed(2)} rad in a frame`);
      need(edge[0] >= X.CRATE[0] && edge[0] <= X.CRATE[0] + 12 && edge[1] > X.CRATE[1] && edge[1] < X.CRATE[1] + 68, `${id}: the edge strikes the crate's face`);
      need(grewBack === 0, `${id}: the line shortens while the axe flies out`);
      need(d(m0.ax.g, mN.ax.g) < .01 && m0.th === mN.th, `${id}: the loop closes`);
      // the reel's mouth by the wrist, on the forearm: between the elbow (24 below the shoulder) and the fist
      const mouth = X.reelPt(cand, cand.out);
      need(mouth[1] > 30 && mouth[1] < X.FIST[1] - 4 && Math.abs(mouth[0]) < 6, `${id}: the line leaves by the wrist (${mouth.map(v => v.toFixed(1))})`);
      need(m0.len < 25, `${id}: at rest the hook sits by the reel (${m0.len.toFixed(1)} px)`);
    }
    // live: a loop and a half, a pause, a pick
    const seen = K.tiles.map(() => new Set());
    let paused = 0, last = K.tiles.map(() => -1), copied = '';
    K.at(620, () => K.seg('playMode', 1));
    K.at(660, () => K.seg('playMode', 0));
    K.at(670, () => K.click(1, '.pick'));
    K.at(674, () => { K.byId.copy.listeners.click[0](); copied = K.byId.fallback.value; });
    K.run(690, (t, f) => {
      const j = K.tiles.indexOf(t);
      if (t.m) seen[j].add(t.m.phase);
      if (f > 621 && f < 659) { if (last[j] >= 0 && t.time !== last[j]) K.fail(`${t.cand.id}: time ran while paused`); paused++; }
      last[j] = t.time;
    });
    K.tiles.forEach((t, j) => need(['rest', 'throw', 'fly', 'hit', 'haul', 'caught'].every(p => seen[j].has(p)), `${t.cand.id}: every state drawn (${[...seen[j]].join(',')})`));
    need(paused > 30, 'the pause held');
    const doc = K.picked(), second = K.tiles[1].cand;
    console.log('pick:', JSON.stringify(doc), '| copy:', copied);
    need(doc && doc.pick === second.id && Object.keys(doc).join() === 'pick', 'the pick saves the reel alone');
    need(copied.includes(`(${second.id})`) && copied.includes(second.name), 'the copy text names it');
    return ok;
  },
};
