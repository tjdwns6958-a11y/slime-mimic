/* Critic harness: fake 60fps clock + manual rAF + seeded RNG + toast log + pointer-event input + persona bots */
(function(){
  var s = (window.__SEED || 1) >>> 0;
  Math.random = function(){ s = (s + 0x6D2B79F5) >>> 0; var t = s; t = Math.imul(t ^ (t >>> 15), t | 1); t ^= t + Math.imul(t ^ (t >>> 7), t | 61); return ((t ^ (t >>> 14)) >>> 0) / 4294967296; };
  var fake = 0;
  performance.now = function(){ return fake; };
  var q = [];
  window.requestAnimationFrame = function(cb){ q.push(cb); return q.length; };
  window.__frame = 0; window.__gt = 0; window.__noRender = true; window.__bot = null;
  window.__L = {toasts: [], samples: [], ev: []};
  window.__step = function(n){
    for (var i = 0; i < n; i++) {
      fake += 1000 / 60; window.__frame++; window.__gt = window.__frame / 60;
      if (window.__bot) window.__bot.tick();
      var cbs = q; q = [];
      for (var k = 0; k < cbs.length; k++) cbs[k](fake);
    }
    return window.__frame;
  };
  document.addEventListener('DOMContentLoaded', function(){
    var t = document.getElementById('toast');
    var d = Object.getOwnPropertyDescriptor(Node.prototype, 'textContent');
    Object.defineProperty(t, 'textContent', {configurable: true, get: function(){ return d.get.call(t); }, set: function(v){ window.__L.toasts.push({t: +window.__gt.toFixed(2), m: String(v)}); d.set.call(t, v); }});
  });
})();

window.__startBot = function(type, opts){
  opts = opts || {};
  var P = window.__proto, pl = P.player.position, mons = P.mons, mush = P.mushrooms, boars = P.boars;
  var wrap = document.getElementById('mimicWrap'), canvas = document.getElementById('c');
  var skEl = Array.prototype.slice.call(document.querySelectorAll('.sk'));
  var L = window.__L;
  var DET = {mush: [9, 8, 7, 6], boar: [8, 7, 6, 5]};
  var RANGE = 4.5, CLOSE = 1.8, LO = -18 + 5 + 0.8, HALF = 18;
  var START = {mush: [40, 30, 20, 12], boar: [50, 40, 30, 20]};
  var OX = 110, OY = 560;
  var joyDown = false, mimicDown = false;
  var stats = {presses: 0, pressesInRange: 0, transforms: 0, firstMimic: null, firstByUnd: {}, undReach3: {}, revertReasons: [], forms: [], waitTime: 0, waitMax: 0, waitCur: 0, stuckTime: 0, hits: 0, dodges: 0, charges: [], skillUses: [], energyMin: 100, nanFrames: 0, pressByState: {}, abortReasons: {}, noTargetTime: 0, targetsTried: 0, deadTimeStart: null};
  window.__stats = stats;
  var rnd = Math.random;

  function pe(tp, el, id, x, y){
    el.dispatchEvent(new PointerEvent(tp, {pointerId: id, clientX: x, clientY: y, bubbles: true, cancelable: true, pointerType: 'touch', isPrimary: id === 1}));
  }
  function joy(wx, wz, mag){
    var l = Math.hypot(wx, wz);
    if (l < 1e-6) { if (joyDown) { pe('pointerup', canvas, 1, OX, OY); joyDown = false; } return; }
    var dx = wx / l, dz = wz / l, x = (dx - dz) / Math.SQRT2, y = (-dx - dz) / Math.SQRT2, m = mag == null ? 1 : mag;
    if (!joyDown) { pe('pointerdown', canvas, 1, OX, OY); joyDown = true; }
    pe('pointermove', canvas, 1, OX + x * 48 * m, OY - y * 48 * m);
  }
  function mimicPress(){ if (!mimicDown) { pe('pointerdown', wrap, 2, 330, 700); mimicDown = true; } }
  function mimicRelease(){ if (mimicDown) { pe('pointerup', wrap, 2, 330, 700); mimicDown = false; } }
  function tap(){ pe('pointerdown', wrap, 2, 330, 700); pe('pointerup', wrap, 2, 330, 700); mimicDown = false; }
  function skillTap(i){ pe('pointerdown', skEl[i], 3, 330, 600); pe('pointerup', skEl[i], 3, 330, 600); stats.skillUses.push({t: __gt, i: i, form: P.st.form}); }

  /* ---- visibility model (copy of game's rule, with safety margin) ---- */
  function inBush(x, z){ var B = P.bushes; for (var i = 0; i < B.length; i++) if (Math.hypot(x - B[i].x, z - B[i].z) < B[i].r * 0.85) return true; return false; }
  function distSeg(px, pz, ax, az, bx, bz){ var dx = bx - ax, dz = bz - az, l2 = dx * dx + dz * dz; var t = l2 > 0 ? Math.max(0, Math.min(1, ((px - ax) * dx + (pz - az) * dz) / l2)) : 0; return Math.hypot(px - (ax + t * dx), pz - (az + t * dz)); }
  function rockBlock(ax, az, bx, bz){ var R = P.rocks; for (var i = 0; i < R.length; i++) if (distSeg(R[i].x, R[i].z, ax, az, bx, bz) < R[i].r) return true; return false; }
  function seenFrom(m, x, z, mg){
    var st = P.st, dx = x - m.x, dz = z - m.z, d = Math.hypot(dx, dz) || 1e-4;
    if (m.sp === 'mush') {
      if (m.state === 'hide') return false;
      var det = DET.mush[st.und], cs = CLOSE;
      if (m.state === 'sleep') { det *= 0.4; cs = 0; } else if (m.state === 'play') det *= 1.15;
      else if (m.state === 'graze') { cs = 1.2; var fx = dx / d, fz = dz / d; if (Math.sin(m.yaw) * fx + Math.cos(m.yaw) * fz < 0.26 - 0.1 * mg && d >= cs) return false; }
      if (d > det + mg) return false;
      if (d < cs + (cs > 0 ? mg : 0)) return true;
      if (inBush(x, z)) return false;
      if (rockBlock(m.x, m.z, x, z)) return false;
      return true;
    } else {
      if (m.state === 'stun' || m.state === 'charge') return false;
      var det2 = DET.boar[st.undB];
      if (d > det2 + mg) return false;
      if (d < CLOSE + mg) return true;
      if (Math.sin(m.yaw) * dx / d + Math.cos(m.yaw) * dz / d < -0.35 - 0.1 * mg) return false;
      if (inBush(x, z)) return false;
      if (rockBlock(m.x, m.z, x, z)) return false;
      return true;
    }
  }
  function exposedAt(x, z, mg){ for (var i = 0; i < mons.length; i++) if (seenFrom(mons[i], x, z, mg)) return mons[i]; return null; }
  function pathClear(x0, z0, x1, z1, mg){
    var d = Math.hypot(x1 - x0, z1 - z0), n = Math.max(1, Math.ceil(d / 0.5));
    for (var i = 1; i <= n; i++) { var t = i / n; if (exposedAt(x0 + (x1 - x0) * t, z0 + (z1 - z0) * t, mg)) return false; }
    return true;
  }
  function validPos(x, z){
    if (x < LO + 0.3 || x > HALF - 1.3 || z < LO + 0.3 || z > HALF - 1.3) return false;
    var R = P.rocks; for (var i = 0; i < R.length; i++) if (Math.hypot(x - R[i].x, z - R[i].z) < R[i].r * 1.05 + 0.9) return false;
    for (var j = 0; j < mons.length; j++) if (Math.hypot(x - mons[j].x, z - mons[j].z) < mons[j].bodyR + 0.3) return false;
    return true;
  }

  /* ---- bookkeeping ---- */
  var prevForm = 'slime', formStart = 0, revertPressed = false, lastTransformUnd = {mush: 0, boar: 0};
  var prevBoarSt = boars.map(function(b){ return b.state; }), chargeInfo = boars.map(function(){ return null; });
  var lastToastIdx = 0, waitState = false, lastSample = 0;
  var pressStartT = null, pressTarget = null;
  var ctx = {target: null, targetT: 0, cand: null, mode: 'idle', modeT: 0, reactT: null, dodgeDir: null, dodgeUntil: 0, afterT: 0, postT: 0, revertAt: null, stuckRef: {x: pl.x, z: pl.z, t: 0}};

  function newToasts(){ var out = []; while (lastToastIdx < L.toasts.length) out.push(L.toasts[lastToastIdx++]); return out; }

  function trackBoars(){
    for (var i = 0; i < boars.length; i++) {
      var b = boars[i];
      if (b.state !== prevBoarSt[i]) {
        if (b.state === 'windup') chargeInfo[i] = {t0: __gt, form: P.st.form, dist0: Math.hypot(pl.x - b.x, pl.z - b.z)};
        if (prevBoarSt[i] === 'charge') {
          var ci = chargeInfo[i] || {t0: __gt};
          var hit = !!b.hit;
          stats.charges.push({t: +ci.t0.toFixed(1), hit: hit, form: ci.form, dist0: ci.dist0 && +ci.dist0.toFixed(1), rockOrEdge: b.state === 'stun' && !hit});
          if (hit) stats.hits++; else stats.dodges++;
          chargeInfo[i] = null;
        }
        prevBoarSt[i] = b.state;
      }
    }
  }

  function trackForm(){
    var st = P.st;
    if (st.form !== prevForm) {
      if (prevForm === 'slime') { // transformed
        stats.transforms++; (stats.tfList = stats.tfList || []).push({cover: (inBush(pl.x, pl.z) ? 'bush' : (mons.some(function(m){ return rockBlock(m.x, m.z, pl.x, pl.z); }) ? 'rock' : 'none')), t: +__gt.toFixed(1), sp: st.form === 'boar' ? 'boar' : 'mush', u: st.form === 'boar' ? st.undB : st.und, e: +st.energy.toFixed(0)}); if (stats.attempts && stats.attempts.length) stats.attempts[stats.attempts.length - 1].out = 'success';
        var sp = st.form === 'boar' ? 'boar' : 'mush', u = sp === 'boar' ? st.undB : st.und;
        if (stats.firstMimic == null) stats.firstMimic = +__gt.toFixed(1);
        stats.firstByUnd[sp + u] = +__gt.toFixed(1);
        if (u === 3 && !stats.undReach3[sp]) stats.undReach3[sp] = {t: +__gt.toFixed(1), presses: stats.pressesInRange, transforms: stats.transforms};
        formStart = __gt; ctx.afterT = __gt;
      } else if (st.form === 'slime') {
        var recent = L.toasts.slice(-4).filter(function(x){ return __gt - x.t < 0.12; }).map(function(x){ return x.m; }).join('|');
        var why = revertPressed ? 'voluntary' : /받혔/.test(recent) ? 'boar_hit' : /바닥나/.test(recent) ? 'energy_out' : /진짜 멧돼지/.test(recent) ? 'caught_as_boar' : /들켰/.test(recent) ? 'caught_suspicion' : 'unknown(' + recent + ')';
        stats.forms.push({sp: prevForm, dur: +(__gt - formStart).toFixed(1), why: why, t: +__gt.toFixed(1)});
        revertPressed = false;
      }
      prevForm = st.form;
    }
  }

  function nearestMon(filter){ var best = null, bd = 1e9; for (var i = 0; i < mons.length; i++) { var m = mons[i]; if (filter && !filter(m)) continue; var d = Math.hypot(pl.x - m.x, pl.z - m.z); if (d < bd) { bd = d; best = m; } } return best; }
  function dist(m){ return Math.hypot(pl.x - m.x, pl.z - m.z); }

  /* ---- dodge (boar charge) ---- */
  function dodgeVec(){
    var th = null;
    for (var i = 0; i < boars.length; i++) {
      var b = boars[i];
      if (b.state === 'windup' || b.state === 'charge') {
        var d = Math.hypot(pl.x - b.x, pl.z - b.z);
        if (d < 16 && (b.state === 'windup' || (!b.hit && d > 0.5))) { th = b; break; }
      }
    }
    if (!th) { ctx.reactT = null; return null; }
    if (ctx.reactT == null) {
      var rt = type === 'a' ? 0.5 : type === 'b' ? 0.32 : 0.22;
      ctx.reactT = __gt + rt + rnd() * 0.1;
      ctx.willDodge = type === 'i' ? false : type === 'a' ? rnd() < 0.35 : (type === 'b' ? rnd() < 0.92 : rnd() < 0.99);
    }
    if (__gt < ctx.reactT || !ctx.willDodge) return null;
    var dx, dz;
    if (th.state === 'charge') { dx = th.cdx; dz = th.cdz; } else { var d0 = Math.hypot(pl.x - th.x, pl.z - th.z) || 1; dx = (pl.x - th.x) / d0; dz = (pl.z - th.z) / d0; }
    var px = -dz, pz = dx; // perpendicular
    if (!ctx.dodgeDir || __gt > ctx.dodgeUntil) {
      var tryA = {x: pl.x + px * 4, z: pl.z + pz * 4}, tryB = {x: pl.x - px * 4, z: pl.z - pz * 4};
      var okA = tryA.x > LO && tryA.x < HALF - 1 && tryA.z > LO && tryA.z < HALF - 1, okB = tryB.x > LO && tryB.x < HALF - 1 && tryB.z > LO && tryB.z < HALF - 1;
      var sgn = okA && !okB ? 1 : okB && !okA ? -1 : (rnd() < 0.5 ? 1 : -1);
      ctx.dodgeDir = {x: px * sgn, z: pz * sgn}; ctx.dodgeUntil = __gt + 1.6;
    }
    return ctx.dodgeDir;
  }

  /* ---- decision helpers ---- */
  function pickSpeciesTarget(){
    var st = P.st, needM = st.und < 3, needB = st.undB < 3;
    var cands = mons.filter(function(m){ return (m.sp === 'mush' ? m.state !== 'hide' : (m.state !== 'windup' && m.state !== 'charge')); });
    if (!cands.length) return null;
    var pref = cands.filter(function(m){ return m.sp === 'mush' ? needM : needB; });
    var pool = pref.length ? pref : cands;
    var best = null, bd = 1e9;
    pool.forEach(function(m){ var d = dist(m); if (d < bd) { bd = d; best = m; } });
    return best;
  }
  function needTime(){ return type === 'c' ? 2.35 : 1.9; }
  function windowOk(m, travel){
    if (m.sp === 'mush') { if (m.state === 'hide' || m.state === 'walk') return false; return m.stateT >= travel + needTime(); }
    if (m.state === 'sniff') return m.stateT >= travel + needTime();
    if (m.state === 'wander' && (m.__sp || 9) < 0.25) return true; // boar walking in place (stuck)
    return false;
  }
  function eligible(m){
    var st = P.st, bothDone = st.und >= 3 && st.undB >= 3;
    if (m.sp === 'mush' && m.state === 'hide') return false;
    if (m.sp === 'boar' && (m.state === 'windup' || m.state === 'charge')) return false;
    return bothDone || (m.sp === 'mush' ? st.und < 3 : st.undB < 3);
  }
  var GS = 0.5, GN = Math.floor((HALF - 1 - LO) / GS) + 1;
  function chooseTarget(mg, disguised){
    if (ctx.chFrame != null && __frame - ctx.chFrame < 6 && ctx.chRes !== undefined) {
      var cr = ctx.chRes; if (cr && eligible(cr.m)) return cr; if (!cr) return null;
    }
    var N = GN, blocked = new Uint8Array(N * N), i, j, R = P.rocks, st = P.st;
    for (i = 0; i < N; i++) for (j = 0; j < N; j++) {
      var x = LO + i * GS, z = LO + j * GS, bl = 0;
      for (var q = 0; q < R.length; q++) if (Math.hypot(x - R[q].x, z - R[q].z) < R[q].r * 1.05 + 0.85) { bl = 1; break; }
      if (!bl) for (var w = 0; w < mons.length; w++) if (Math.hypot(x - mons[w].x, z - mons[w].z) < mons[w].bodyR + 0.2) { bl = 1; break; }
      if (!bl && !disguised && exposedAt(x, z, mg)) bl = 1;
      blocked[i * N + j] = bl;
    }
    var si = Math.max(0, Math.min(N - 1, Math.round((pl.x - LO) / GS))), sj = Math.max(0, Math.min(N - 1, Math.round((pl.z - LO) / GS)));
    var dist2 = new Int16Array(N * N).fill(-1), par = new Int32Array(N * N).fill(-1), qu = [si * N + sj];
    dist2[si * N + sj] = 0;
    for (var qi = 0; qi < qu.length; qi++) {
      var cur = qu[qi], ci = Math.floor(cur / N), cj = cur % N;
      for (var di = -1; di <= 1; di++) for (var dj = -1; dj <= 1; dj++) {
        if (!di && !dj) continue; var ni = ci + di, nj = cj + dj; if (ni < 0 || nj < 0 || ni >= N || nj >= N) continue;
        var nid = ni * N + nj; if (dist2[nid] >= 0 || blocked[nid]) continue;
        dist2[nid] = dist2[cur] + 1; par[nid] = cur; qu.push(nid);
      }
    }
    var best = null, bs = 1e9;
    mons.forEach(function(m){
      if (!eligible(m)) return;
      var i0 = Math.max(0, Math.floor((m.x - 4.2 - LO) / GS)), i1 = Math.min(N - 1, Math.ceil((m.x + 4.2 - LO) / GS));
      var j0 = Math.max(0, Math.floor((m.z - 4.2 - LO) / GS)), j1 = Math.min(N - 1, Math.ceil((m.z + 4.2 - LO) / GS));
      for (var ii = i0; ii <= i1; ii++) for (var jj = j0; jj <= j1; jj++) {
        var id = ii * N + jj; if (dist2[id] < 0) continue;
        var x = LO + ii * GS, z = LO + jj * GS, r = Math.hypot(x - m.x, z - m.z);
        if (r < 1.6 || r > 4.35) continue;
        var len = dist2[id] * GS; if (!windowOk(m, len / 6)) continue;
        if (!disguised && exposedAt(x, z, mg)) continue;
        if (len < bs) { bs = len; best = {m: m, id: id, x: x, z: z, d: len}; }
      }
    });
    var res = null;
    if (best) {
      var id2 = best.id, path = [id2]; while (par[id2] >= 0) { id2 = par[id2]; path.push(id2); }
      path.reverse(); var wp = path[Math.min(path.length - 1, 2)];
      best.wx = LO + Math.floor(wp / N) * GS; best.wz = LO + (wp % N) * GS;
      res = {m: best.m, c: best};
    }
    ctx.chFrame = __frame; ctx.chRes = res;
    return res;
  }
  function moveTo(x, z, mag){ joy(x - pl.x, z - pl.z, mag); }
  function retreatFrom(m){ joy(pl.x - m.x, pl.z - m.z, 1); }

  function bPlan(){ // returns after issuing input; used by b and c
    var st = P.st;
    var form = st.form;
    var tgt = ctx.target;
    // choose / validate target
    if (!tgt || (tgt.sp === 'mush' && tgt.state === 'hide' && __gt - ctx.targetT > 3) || __gt - ctx.targetT > 45) { tgt = pickSpeciesTarget(); ctx.target = tgt; ctx.targetT = __gt; stats.targetsTried++; }
    if (!tgt) { joy(0, 0); return 'wait'; }
    var need = (tgt.sp === 'mush' ? START.mush[st.und] : START.boar[st.undB]);
    if (form === 'slime' && st.energy < Math.min(100, need + (type === 'c' ? 22 : 6))) { // wait to regen (stay unseen)
      var ex = exposedAt(pl.x, pl.z, 0.5); if (ex) { retreatFrom(ex); return 'retreat'; }
      joy(0, 0); return 'wait';
    }
    var mg = type === "c" ? 0.15 : 0.3;
    if (form !== 'slime') {
      // c: disguised approach; b: shortly enjoy the form, then revert
      if (type === 'b') {
        if (__gt - ctx.afterT > 4.5 && !exposedAt(pl.x, pl.z, 0.3)) { tap(); revertPressed = true; return 'revert'; }
        joy(0, 0); return 'enjoy';
      }
      // c
      var wantSp = tgt.sp, curSp = form === 'boar' ? 'boar' : 'mush';
      var u = curSp === 'boar' ? st.undB : st.und;
      // use skills smartly
      if (curSp === 'mush' && u >= 1 && ctx.mode === 'waitD' && !ctx.skillOn) { skillTap(0); ctx.skillOn = true; }
      if (curSp === 'boar' && u >= 2 && st.energy < 60 && !ctx.skillOn && ctx.mode === 'waitD') { skillTap(1); ctx.skillOn = true; }
      if (form === 'boar' && wantSp === 'mush' && dist(tgt) < 10) { tap(); revertPressed = true; ctx.skillOn = false; return 'revert'; }
      var chd = chooseTarget(mg, true), cand = chd && chd.c; if (chd) { tgt = chd.m; ctx.target = tgt; wantSp = tgt.sp; }
      if (cand) {
        if (cand.d < 0.45 || (dist(tgt) <= 4.2)) { if (__gt - ctx.afterT > 0.6) { tap(); revertPressed = true; ctx.skillOn = false; return 'revert'; } }
        ctx.skillOn = false; ctx.mode = 'goD'; moveTo(cand.wx, cand.wz, 1); return 'go';
      }
      // no window: walk close (disguised, safe from sight), else wait
      var dd = dist(tgt);
      if (dd > 8) { // play speed boost when no mushrooms awake nearby
        if (curSp === 'mush' && u >= 3 && !ctx.skillOn && !mush.some(function(m){ return dist(m) < 8 && m.state !== 'hide'; })) { skillTap(2); ctx.skillOn = true; }
        ctx.mode = 'goD'; moveTo(tgt.x, tgt.z, 1); return 'approachD';
      }
      ctx.mode = 'waitD'; joy(0, 0); stats.waitCur += 1 / 60; return 'waitD';
    }
    // slime
    ctx.skillOn = false;
    var seer = exposedAt(pl.x, pl.z, 0.0);
    if (seer && !mimicDown && !ctx.provoke) { retreatFrom(seer); return 'retreat'; }
    var near = nearestMon();
    if (near && eligible(near) && dist(near) <= 4.4 && !exposedAt(pl.x, pl.z, mg * 0.5) && windowOk(near, 0)) { joy(0, 0); return 'press'; }
    var ch = chooseTarget(mg, false);
    if (ch) { ctx.cand = ch.c; ctx.target = ch.m; ctx.noOpp = null; moveTo(ch.c.wx, ch.c.wz, 1); return 'go'; }
    // no opportunity: after a while, provoke the boar like a bored human
    if (ctx.noOpp == null) ctx.noOpp = __gt;
    var pvLimit = type === 'c' ? 15 : 25;
    if (ctx.provoke || __gt - ctx.noOpp > pvLimit) {
      var bb = boars[0];
      if (!ctx.provoke) { ctx.provoke = true; stats.provokes = (stats.provokes || 0) + 1; ctx.provokeT = __gt; }
      if (bb.state === 'windup' || bb.state === 'charge' || bb.state === 'stun' || __gt - ctx.provokeT > 20) { ctx.provoke = false; ctx.noOpp = __gt; }
      else { moveTo(bb.x, bb.z, 1); return 'provoke'; }
    }
    // lurk toward preferred target: approach until just outside awake detection range (stay unseen)
    var tg2 = ctx.target;
    if (!tg2 || __gt - ctx.targetT > 8 || !eligible(tg2)) { tg2 = pickSpeciesTarget(); ctx.target = tg2; ctx.targetT = __gt; }
    if (!tg2) { joy(0, 0); return 'wait'; }
    var d = dist(tg2);
    var det = tg2.sp === 'mush' ? DET.mush[st.und] : DET.boar[st.undB];
    var want = det + 1.3;
    if (d > want + 0.5) {
      var step = 0.6, nx = pl.x + (tg2.x - pl.x) / d * step, nz = pl.z + (tg2.z - pl.z) / d * step;
      if (!exposedAt(nx, nz, 0.6)) { moveTo(tg2.x, tg2.z, 1); return 'lurk-go'; }
    }
    joy(0, 0); return 'wait';
  }

  function aPlan(){
    var st = P.st;
    if (st.form !== 'slime') {
      // rusher: keep running at nearest monster of any kind
      var t = nearestMon(function(m){ return m.sp === 'mush' ? true : true; });
      if (t) moveTo(t.x, t.z, 1);
      return 'rushForm';
    }
    var tgt = nearestMon(function(m){ return !(m.sp === 'mush' && m.state === 'hide') && !(m.sp === 'boar' && (m.state === 'windup' || m.state === 'charge')); }) || nearestMon();
    if (!tgt) { joy(0, 0); return 'wait'; }
    var d = dist(tgt);
    if (d > 4.3) { moveTo(tgt.x, tgt.z, 1); return 'rush'; }
    joy(0, 0); return 'press';
  }

  var pressCooldown = 0, holdFrames = 0;
  var hist = mons.map(function(m){ return []; }), hideRun = mons.map(function(){ return 0; }), stuckRun = mons.map(function(){ return 0; });
  stats.boarStuckTotal = 0; stats.boarStuckMax = 0; stats.hideMax = [0, 0, 0]; stats.hideTotal = [0, 0, 0];
  function trackMonSpeed(){
    for (var i = 0; i < mons.length; i++) {
      var m = mons[i], h = hist[i]; h.push([m.x, m.z]); if (h.length > 12) h.shift();
      m.__sp = h.length >= 12 ? Math.hypot(h[11][0] - h[0][0], h[11][1] - h[0][1]) / (11 / 60) : 9;
      if (m.sp === 'boar') { if (m.state === 'wander' && m.__sp < 0.1) stuckRun[i] += 1 / 60; else { stuckRun[i] = 0; } if (stuckRun[i] > 4) { if (stats.boarStuckFirst == null) stats.boarStuckFirst = +(__gt - 4).toFixed(1); stats.boarStuckTotal += 1 / 60; stats.boarStuckMax = Math.max(stats.boarStuckMax, stuckRun[i]); } }
      else { if (m.state === 'hide') { hideRun[i] += 1 / 60; stats.hideTotal[i] += 1 / 60; stats.hideMax[i] = Math.max(stats.hideMax[i], hideRun[i]); } else hideRun[i] = 0; }
    }
  }
  function tick(){
    var st = P.st;
    if (!isFinite(pl.x) || !isFinite(pl.z)) stats.nanFrames++;
    stats.energyMin = Math.min(stats.energyMin, st.energy);
    trackMonSpeed();
    trackBoars(); trackForm();
    if (st.und === 3 && st.undB === 3 && stats.deadTimeStart == null) stats.deadTimeStart = +__gt.toFixed(1);
    if (__frame % 15 === 0) L.samples.push([+__gt.toFixed(2), +st.energy.toFixed(1), st.form[0], +st.susp.toFixed(2), st.und, st.undB, +pl.x.toFixed(1), +pl.z.toFixed(1), (st.skill == null ? -1 : st.skill)]);
    // dodge overrides all
    var dv = dodgeVec();
    if (dv) { joy(dv.x, dv.z, 1); mimicRelease(); ctx.lastPlan = 'dodge'; return; }
    ctx.dodgeDir = null;
    var plan = (mimicDown && st.form === 'slime') ? 'press' : (type === 'i' ? 'wait' : type === 'a' ? aPlan() : bPlan());
    if (plan === 'press' && mimicDown) joy(0, 0);
    var wasWaiting = waitState;
    waitState = (plan === 'wait' || plan === 'waitD' || plan === 'enjoy');
    if (waitState) { stats.waitCur += 1 / 60; stats.waitTime += 1 / 60; stats.waitMax = Math.max(stats.waitMax, stats.waitCur); } else stats.waitCur = 0;
    // stuck detection when asked to move
    if (joyDown) {
      if (Math.hypot(pl.x - ctx.stuckRef.x, pl.z - ctx.stuckRef.z) < 0.05) { ctx.stuckRef.t += 1 / 60; if (ctx.stuckRef.t > 0.5) stats.stuckTime += 1 / 60; } else { ctx.stuckRef = {x: pl.x, z: pl.z, t: 0}; }
    } else ctx.stuckRef = {x: pl.x, z: pl.z, t: 0};
    // mimic button handling
    if (st.form !== 'slime') { mimicRelease(); holdFrames = 0; }
    else if (plan === 'press') {
      if (!mimicDown) {
        if (pressCooldown > 0) pressCooldown -= 1 / 60;
        else {
          var tn = nearestMon(); var din = tn ? dist(tn) : 99;
          if (din <= 4.5) {
            stats.presses++; stats.pressesInRange++; (stats.attempts = stats.attempts || []).push({t: +__gt.toFixed(1), sp: tn.sp, st: tn.state, d: +din.toFixed(1), out: null});
            var key = tn.sp + ':' + tn.state; stats.pressByState[key] = (stats.pressByState[key] || 0) + 1;
            joy(0, 0); mimicPress(); holdFrames = 0; pressStartT = __gt;
          }
        }
      } else { holdFrames++; if (holdFrames > 60 * 2.6) { mimicRelease(); pressCooldown = 0.4; holdFrames = 0; } }
    } else if (mimicDown) { mimicRelease(); pressCooldown = 0.3; }
    // toast-driven: if toast says abort/refuse, release and cool down
    var nt = newToasts();
    nt.forEach(function(x){
      if (/들켜서|모방 실패|범위를 벗어|끊겼|가려진|에너지가 부족|숨었어요/.test(x.m)) { if (stats.attempts && stats.attempts.length && stats.attempts[stats.attempts.length - 1].out == null) stats.attempts[stats.attempts.length - 1].out = x.m; stats.abortReasons[x.m] = (stats.abortReasons[x.m] || 0) + 1; if (mimicDown) { mimicRelease(); } pressCooldown = type === 'a' ? 0.25 : 0.7; holdFrames = 0; }
    });
    ctx.lastPlan = plan;
    stats.planTime = stats.planTime || {}; stats.planTime[plan] = (stats.planTime[plan] || 0) + 1 / 60;
    var mi = Math.floor(__gt / 60); stats.pm = stats.pm || {}; var o = stats.pm[mi] = stats.pm[mi] || {wait: 0, form: 0, prov: 0, move: 0};
    if (waitState) o.wait += 1 / 60; if (st.form !== 'slime') o.form += 1 / 60; if (plan === 'provoke') o.prov += 1 / 60; if (joyDown) o.move += 1 / 60;
  }
  window.__bot = {tick: tick, ctx: ctx, type: type};
  return true;
};
