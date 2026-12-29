// ---- карточка ----
const ui = $("#ui"),
  I = {
    spk: '<path d="M3 8v4h3l4 3.5v-11L6 8zM13 7.5a3.5 3.5 0 0 1 0 5M15 5a7 7 0 0 1 0 10"/>',
    win: '<path d="M8 4H5a1 1 0 0 0-1 1v10a1 1 0 0 0 1 1h10a1 1 0 0 0 1-1v-3M11.5 4H16v4.5M16 4l-6 6"/>',
  };
const inf = document.createElement("div");
inf.className = "info";
inf.tabIndex = -1;
ui.append(inf);
const vt = document.createElement("div");
vt.className = "vt";
ui.append(vt);
const size = (s) => (s.length > 30 ? "w s" : s.length > 15 ? "w m" : "w");
const past = [];
function take() {
  const it = nextItem();
  return it ? { it } : null;
}
function make(q) {
  const el = document.createElement("div");
  el.className = "c";
  const top = (c, l) =>
    `<div class="ic">${sndBtn("")}<button data-k="win" title="Открыть окно" aria-label="Открыть окно"><svg viewBox="0 0 20 20">${I.win}</svg></button></div>`;
  if (!q)
    el.innerHTML =
      `<div class="f"><div class="w m">Карточек нет</div><div class="ex">${tpSel().length ? "В выбранных темах нет слов твоего уровня. Нажми правой кнопкой и выбери другие." : "Добавь слова в большом окне."}</div></div>` +
      top();
  else {
    const { c, l } = q.it,
      o = l == "de" ? "en" : "de",
      r = st.rec[q.it.id],
      bar = S.ex && S.key == c.key && !make.used && sents(c, l).find((x) => x.s.t == S.ex),
      ex = bar || smartEx(c, l),
      tw = twin(ex, c);
    make.used = true;
    q.r = r;
    el.innerHTML =
      `<div class="f a"><div class="cap">${LN[l]}${tag(c, l)}${tpTag()}${r ? "" : " · новое"}</div><div class="${size(c[l])}"><span data-cp>${esc(c[l])}</span></div><div class="tip hint"><span>← не знаю</span><span>знаю →</span></div></div><div class="f b"><div class="cap">${LN[l]}</div><div class="${size(c[l])}"><span data-cp>${esc(c[l])}</span></div><div class="ru">${esc(c.ru)}</div>${ex ? `<div class="ex">${exs(ex, c)}</div>` : ""}${c[o] ? `<div class="hr"></div><div class="an"><small>${LN[o]}</small><b><span data-cp>${esc(c[o])}</span></b>${tw ? `<p>${esc(tw.t)}</p>` : ""}</div>` : ""}</div>` +
      top(c, l);
    $(".b .cap", el).remove();
  }
  $$("[data-k]", el).forEach(
    (b) =>
      (b.onclick = (e) => {
        e.stopPropagation();
        shut();
        send({ cmd: "openwin" });
      }),
  );
  $$(".c.cur", ui).forEach((x) => x.classList.remove("cur"));
  el.classList.add("cur");
  ui.insertBefore(el, vt);
  return { ...(q || {}), el };
}
// Прокрутка вниз раскрывает карточку: всё о слове. Вверх с самого начала сворачивает обратно
// Правая кнопка раскрывает её же, но с темами
let topicsOn = false;
function topicsFill() {
  const c = cur.it && cur.it.c,
    y = topicsOn && $(".bd", inf) ? bd.scrollTop : 0;
  inf.innerHTML = `<div class="hd"><div class="t"><b>Какие слова показывать</b></div></div><div class="bd">${tpHTML(c)}</div><div class="th"></div><div class="ic" style="position:absolute"><button data-k="less" title="Готово" aria-label="Готово"><svg viewBox="0 0 20 20"><path d="m5 8 5 5 5-5"/></svg></button></div>`;
  $("[data-k=less]", inf).onclick = () => expand(false);
  bd = $(".bd", inf);
  bd.onscroll = thumb;
  IW = Math.min(400, innerWidth - 28);
  inf.style.width = IW + "px";
  tpBind(inf, c, () => {
    topicsFill();
    kick();
  });
  topicsOn = true;
  fit();
  bd.scrollTop = y;
}
function topics() {
  if (!cur || closing || !vis || gm || drag) return;
  if (exp && topicsOn) expand(false);
  else if (exp) {
    topicsFill();
    FX.play("place");
  } else expand(true, true);
}
function expand(on, tp) {
  if (!cur || (!cur.it && !tp && !topicsOn) || closing || exp == on) return;
  expT = Date.now();
  FX.play(on ? "grow" : "shrink");
  if (!on) exp = false;
  if (!on && topicsOn) {
    topicsOn = false;
    // Эта карточка в выбранные темы не входит: под панелью уже лежит другая
    if (cur.it ? !picked(cur.it.c) : items().length) {
      cur.el.remove();
      cur = make(take());
      RY.set(0);
      open = false;
    }
  }
  if (on && tp) {
    topicsFill();
    W.t = IW;
    X.t = cl(HOME.x, IW / 2 + 14, innerWidth - IW / 2 - 14);
    H.t = EH;
    Y.t = HOME.y + CH / 2 - EH / 2;
  } else if (on) {
    topicsOn = false;
    const c = cur.it.c,
      l = cur.it.l,
      o = l == "en" ? "de" : "en";
    open = true;
    inf.innerHTML = `<div class="hd"><div class="t${(c.de + c.en).length > 20 ? " col" : ""}"><b data-copy>${esc(c[l])}</b>${c[o] ? `<i>|</i><b data-copy>${esc(c[o])}</b>` : ""}</div><div class="ru">${esc(c.ru)}</div></div><div class="bd">${infoHTML(c, l)}</div><div class="th"></div><div class="ic" style="position:absolute">${window.speechSynthesis && voice(l) ? `<button data-say="${esc(c[l])}" data-l="${l}" title="Произнести" aria-label="Произнести"><svg viewBox="0 0 20 20">${I.spk}</svg></button>` : ""}<button data-k="less" title="Свернуть" aria-label="Свернуть"><svg viewBox="0 0 20 20"><path d="m5 8 5 5 5-5"/></svg></button></div>`;
    $("[data-k=less]", inf).onclick = () => expand(false);
    bd = $(".bd", inf);
    bd.onscroll = thumb;
    wikiLoad(inf);
    IW = Math.min(400, innerWidth - 28);
    inf.style.width = IW + "px";
    fit();
    W.t = IW;
    X.t = cl(HOME.x, IW / 2 + 14, innerWidth - IW / 2 - 14);
    H.t = EH;
    Y.t = HOME.y + CH / 2 - EH / 2;
  } else {
    W.t = CW;
    H.t = CH;
    Y.t = HOME.y;
    X.t = HOME.x;
  }
  exp = on;
  EX.t = on ? 1 : 0;
  for (const s of [W, H, Y, X, EX]) on ? s.tune(230, 24) : s.tune(300, 34);
  face();
  kick();
}
// Высота по содержимому, но не выше окна
let EMIN = CH; // ниже этого панель не бывает
function fit() {
  const h = $(".hd", inf);
  if (!h) return;
  EH = Math.max(
    EMIN,
    Math.min(600, HOME.y + CH / 2 - 22, h.offsetHeight + [...bd.children].reduce((a, e) => a + e.offsetHeight, 0) + 34),
  );
  inf.style.height = EH + "px";
  if (exp) {
    H.t = EH;
    Y.t = HOME.y + CH / 2 - EH / 2;
    kick();
  }
}
let bd = inf,
  thT = 0;
// Своя полоска прокрутки: внутри скругления, видна только пока листаешь
function thumb() {
  const t = $(".th", inf);
  if (!t) return;
  const room = EH - 84,
    k = bd.clientHeight / bd.scrollHeight,
    h = Math.max(34, room * k);
  if (k >= 1) return;
  t.style.height = h + "px";
  t.style.transform = `translateY(${42 + ((room - h) * bd.scrollTop) / (bd.scrollHeight - bd.clientHeight)}px)`;
  t.classList.add("on");
  clearTimeout(thT);
  thT = setTimeout(() => t.classList.remove("on"), 900);
}
function fold() {
  exp = false;
  topicsOn = false;
  EX.set(0);
  inf.innerHTML = "";
  X.t = HOME.x;
  W.t = CW;
  H.t = CH;
  Y.t = HOME.y;
}
function face() {
  if (!cur || !cur.it) return;
  const b = Math.cos(RY.t) < 0;
  $(".a", cur.el).inert = b;
  $(".b", cur.el).inert = !b;
}
function flip() {
  if (!cur || !cur.it || closing) return;
  FX.play("flip");
  RY.t = RY.t > 1 ? 0 : Math.PI;
  SQ.v -= 0.9;
  face();
  if (!open) {
    open = true;
    if (aloud()) say(cur.it.c[cur.it.l], cur.it.l);
  }
  kick();
}
// Сколько места от карточки до края окна. Где край окна это край экрана, там не ограничиваем: карточка просто уходит за экран
let EDGE = [false, false];
const HALF = 235, // половина наклонённой карточки с тенью
  room = (s) => (EDGE[s > 0 ? 1 : 0] ? 1e4 : (s > 0 ? innerWidth - HOME.x : HOME.x) - HALF),
  // Чем дальше тянешь, тем туже: карточка не доезжает до края
  pullX = (dx) => {
    const a = Math.abs(dx),
      s = Math.sign(dx),
      from = 100,
      more = Math.max(room(s) * 0.62 - from, 30);
    return a <= from || room(s) > 9e3 ? dx : s * (from + more * (1 - Math.exp((from - a) / more)));
  },
  // Улетая, тает раньше, чем коснётся края
  melt = (x) => {
    const d = x - HOME.x,
      r = room(d);
    return r > 9e3 ? 1 : cl((r - Math.abs(d)) / (r * 0.38));
  };
function toss(vx, vy, tint) {
  if (room(vx) < 9e3) vx = cl(vx, -1300, 1300); // путь короткий, слишком быстрый полёт не разглядеть
  const f = {
    el: cur.el,
    x: X.x + DX.x,
    y: Y.x + DY.x,
    r: cl(DX.x * 0.0009, -0.3, 0.3),
    ry: RY.x,
    rt: RY.t,
    rv: RY.v,
    vx,
    vy,
    a: 1.25,
    m: 1,
    tint,
    step(h) {
      this.x += this.vx * h;
      this.vx *= Math.exp(-3.5 * h);
      this.y += this.vy * h;
      this.vy += 900 * h;
      this.r += this.vx * 0.0011 * h;
      this.rv += (-150 * (this.ry - this.rt) - 17 * this.rv) * h;
      this.ry += this.rv * h;
      this.a -= h * 3.1;
      this.m = melt(this.x);
    },
  };
  if (fly) fly.el.remove();
  f.el.style.pointerEvents = "none";
  fly = f;
  cur = null;
}
function next(q, from = 1) {
  fold();
  open = false;
  for (const b of BT) b.t = 0;
  cur = make(q);
  RY.set(0);
  DX.set(0);
  DY.set(0);
  face();
  W.x = CW * 0.93;
  H.x = CH * 0.96;
  Y.x = HOME.y - 13;
  W.v = 240;
  H.v = 260;
  PK.x = 0.35;
  PK.t = 1;
  SQ.x = 1;
  if (from < 0) {
    DX.x = -420;
    DX.v = 900;
  }
  kick();
  if (cur.it && aloud()) setTimeout(() => cur && !open && cur.it && say(cur.it.c[cur.it.l], cur.it.l), 220);
}
// Влево: не знаю, скоро вернётся. Вправо: знаю, будет попадаться реже
function throwIt(ok, vx, vy = 0) {
  if (!cur || !cur.it || closing || Date.now() < busyT) return;
  busyT = Date.now() + 160;
  const { it } = cur;
  past.push([it, st.rec[it.id] ? { ...st.rec[it.id] } : null, { ...today() }]);
  if (past.length > 40) past.shift();
  answer(it, ok);
  flush();
  toss(vx ?? (ok ? 1250 : -1250), vx == null ? -160 : vy * 0.4 - 90, ok ? COL[2] : COL[0]);
  next(take());
}
function undo() {
  const p = past.pop();
  if (!p || closing || !cur) return;
  const [it, was, d] = p;
  if (was) st.rec[it.id] = was;
  else delete st.rec[it.id];
  st.log[day()] = d;
  flush();
  cur.el.remove();
  cur = null;
  next({ it }, -1);
}
// Скопированное слово всплывает и тает
function copied(b) {
  const r = b.getBoundingClientRect(),
    e = document.createElement("div");
  e.className = "cpd";
  e.textContent = "Скопировано";
  e.style.left = r.left + r.width / 2 + "px";
  e.style.top = r.top + "px";
  ui.append(e);
  setTimeout(() => e.remove(), 950);
}
const hitAt = (e, sel) =>
    cur && !exp
      ? $$(".c.cur " + sel, ui).find((x) => {
          if (getComputedStyle(x).visibility == "hidden") return false;
          const r = x.getBoundingClientRect();
          return e.clientX > r.left - 6 && e.clientX < r.right + 6 && e.clientY > r.top - 4 && e.clientY < r.bottom + 4;
        })
      : null,
  wordAt = (e) => hitAt(e, "[data-cp]"),
  exAt = (e) => hitAt(e, ".exm");
function exMoved() {
  if (exp) {
    fit();
    setTimeout(fit, 340);
  }
}

// ---- мышь и клавиатура ----
const over = (e, m = 0) => Math.abs(e.clientX - X.x) < W.x / 2 + m && Math.abs(e.clientY - Y.x) < H.x / 2 + m;
addEventListener("pointerdown", (e) => {
  if (gm || e.target.closest("button,.mixer") || closing || !vis || (e.button && over(e))) return;
  if (!over(e)) {
    shut();
    return;
  }
  if (exp) return;
  drag = { x: e.clientX, y: e.clientY, px: e.clientX, py: e.clientY, t: performance.now(), vx: 0, vy: 0, m: false };
  document.body.setPointerCapture(e.pointerId);
  SQ.t = 0.975;
  kick();
});
addEventListener("pointermove", (e) => {
  if (mixer && e.target.closest && e.target.closest(".mixer")) return;
  pX = e.clientX;
  pY = e.clientY;
  CP.t = st && st.o.lens === false ? 0 : 1;
  if (CP.x < 0.02) {
    CX.set(pX);
    CY.set(pY);
  }
  CX.t = pX;
  CY.t = pY;
  if (vis && !drag) document.body.style.cursor = wordAt(e) ? "copy" : exAt(e) ? "pointer" : "";
  TX.t = (e.clientX - X.x) / 260;
  TY.t = (e.clientY - Y.x) / 260 - 0.2;
  if (vis) kick();
  if (!drag) return;
  const dx = e.clientX - drag.x,
    dy = e.clientY - drag.y;
  if (!drag.m && Math.hypot(dx, dy) < 6) return;
  drag.m = true;
  const n = performance.now(),
    h = Math.max(n - drag.t, 1) / 1000;
  drag.vx = mix(drag.vx, (e.clientX - drag.px) / h, 0.4);
  drag.vy = mix(drag.vy, (e.clientY - drag.py) / h, 0.4);
  drag.px = e.clientX;
  drag.py = e.clientY;
  drag.t = n;
  DX.x = DX.t = pullX(dx);
  DY.x = DY.t = dy * 0.45;
  DX.v = drag.vx;
  DY.v = drag.vy * 0.45;
});
const drop = (e) => {
  if (!drag) return;
  const d = drag;
  drag = null;
  SQ.t = 1;
  if (!d.m) {
    const w = wordAt(e),
      x = exAt(e);
    if (w) {
      copy(w.textContent);
      copied(w);
    } else if (x) exTap(x);
    else {
      SQ.v += 1;
      flip();
    }
    return;
  }
  if (performance.now() - d.t > 90) d.vx = 0;
  const go = Math.abs(DX.x) > 115 || (Math.abs(d.vx) > 650 && Math.sign(d.vx) == Math.sign(DX.x));
  DX.t = DY.t = 0;
  if (go && e.type != "pointercancel" && cur && cur.it) {
    const s = Math.sign(DX.x),
      v = s * Math.max(950, Math.min(2600, Math.abs(d.vx)));
    throwIt(s > 0, v, d.vy);
  }
  kick();
};
addEventListener("pointerup", drop);
addEventListener("pointercancel", drop);
addEventListener(
  "wheel",
  (e) => {
    if (!vis || closing) return;
    const n = Date.now();
    if (!exp) {
      if (e.deltaY > 0 && n - expT > 350) expand(true);
      return;
    }
    if (n - expT < 450) {
      expT = Math.max(expT, n - 300);
      return;
    }
    if (e.deltaY < 0 && bd.scrollTop <= 0 && n - lastS > 220) expand(false);
    else if (bd.scrollTop > 0) lastS = n;
  },
  { passive: true },
);
let lastS = 0;
addEventListener("keydown", (e) => {
  if (!vis) return;
  const k = e.key;
  if (k != "Escape" && e.target.closest && e.target.closest("input")) return;
  if (k == "Escape") shut();
  else if (k == " " || k == "Enter") {
    if ((e.target.closest && e.target.closest("button")) || exp) return;
    e.preventDefault();
    if (!e.repeat) flip();
  } else if (k == "ArrowRight") throwIt(true);
  else if (k == "ArrowLeft") throwIt(false);
  else if (k == "Backspace") undo();
  else if (k == "ArrowDown") {
    if (exp) bd.scrollBy({ top: 120, behavior: "smooth" });
    else expand(true);
  } else if (k == "ArrowUp") {
    if (exp && bd.scrollTop > 0) bd.scrollBy({ top: -120, behavior: "smooth" });
    else expand(false);
  }
});
addEventListener("contextmenu", (e) => {
  e.preventDefault();
  if (over(e) && !(e.target.closest && e.target.closest("input"))) topics();
});
addEventListener("dragstart", (e) => e.preventDefault());

// ---- большое окно вырастает из слова и уходит в него ----
// Здесь растёт только стекло. Само окно ждёт под ним невидимым и проступает, когда стекло на месте
let gm = null,
  shown = 0;
const LK = new Sp(0, 150, 24);
all.push(LK);
// Свет и преломление под курсором: след чуть отстаёт от мыши, как капля
let pX = 0,
  pY = 0;
const CX = new Sp(0, 230, 30),
  CY = new Sp(0, 230, 30),
  CP = new Sp(0, 90, 19);
all.push(CX, CY, CP);
document.addEventListener("pointerleave", () => {
  CP.t = 0;
  if (vis) kick();
});
async function grow(m) {
  const n = (shown = m.no || shown + 1);
  await rescale(m.s);
  if (n != shown) return;
  gm = null;
  vis = false;
  S = m;
  st = m.study || {};
  st.o = setup(st.o);
  document.body.classList.toggle("light", m.light);
  $$(".c").forEach((e) => e.remove());
  cur = fly = drag = null;
  closing = exp = false;
  EX.set(0);
  inf.innerHTML = "";
  const k = innerWidth / m.w,
    A2 = { x: m.ax * k, y: m.ay * k, w: m.aw * k, h: m.ah * k },
    T = { x: m.tx * k, y: m.ty * k, w: m.tw * k, h: m.th * k },
    [a, b] = m.back ? [T, A2] : [A2, T];
  try {
    await backdrop(m.shot);
  } catch {}
  if (n != shown) return;
  X.set(a.x);
  Y.set(a.y);
  W.set(a.w);
  H.set(a.h);
  R.set(m.back ? 8 : a.h / 2);
  LK.set(m.back ? 1 : 0);
  TX.set(-0.5);
  TY.set(-0.9);
  if (m.back) {
    for (const s of [X, Y, W, H, R]) s.tune(270, 32.8);
    LK.tune(200, 28);
    R.t = b.h / 2;
  } else {
    X.tune(150, 22);
    Y.tune(185, 23.5);
    W.tune(150, 21.5);
    H.tune(175, 23);
    R.tune(120, 22);
    LK.tune(50, 14);
    R.t = 8;
  }
  X.t = b.x;
  Y.t = b.y;
  W.t = b.w;
  H.t = b.h;
  LK.t = m.back ? 0 : 1;
  gm = { no: n, back: m.back, b, a: 1, melt: false, told: false, hold: !!m.back };
  vis = true;
  go1 = true;
  if (m.back) {
    growDraw();
    requestAnimationFrame(() =>
      requestAnimationFrame(() => {
        send({ cmd: "covered", no: n });
        gm && (gm.hold = false);
        setTimeout(() => {
          go1 = true;
          kick();
        }, 50);
      }),
    );
  } else kick();
}
function growDraw() {
  for (let i = 0; i < 8; i++) put(i, 0, 0, 1, 1, 1, 0, 0);
  tn.fill(0);
  const g = gm,
    al = g.a * (g.back ? sm(1.02, 1.9, H.x / g.b.h) : cl((H.x / innerHeight) * 30));
  put(2, X.x, Y.x, W.x, H.x, mix(Math.min(H.x / 2, 36), 8, cl(LK.x) ** 2), 0, al);
  paint(1, cl(LK.x));
}
function growStep(dt) {
  const g = gm;
  if (g.hold) return;
  if (g.melt) g.a -= dt / 0.17;
  const far = Math.max(...[X, Y, W, H].map((s) => Math.abs(s.x - s.t)));
  if (g.a <= 0 || (g.back && ((H.x < g.b.h * 1.08 && Math.abs(Y.x - g.b.y) < 5) || still))) {
    gm = null;
    vis = false;
    go1 = true;
    rate();
    for (let i = 0; i < 8; i++) put(i, 0, 0, 1, 1, 1, 0, 0);
    paint(1);
    send({ cmd: "hide", no: g.no });
    return;
  }
  growDraw();
  if (!g.back && !g.told && far < 1.2) {
    g.told = true;
    send({ cmd: "grown", no: g.no });
  }
  if (g.melt || far > 0.2 || (LK.x < 0.995 && !g.back)) kick();
  else go1 = true;
}
