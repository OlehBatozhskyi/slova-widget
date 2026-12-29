// ---- появление и уход ----
// Страница могла остаться в масштабе другого экрана: просим программу поправить и ждём
async function rescale(s) {
  if (!s || Math.abs(devicePixelRatio - s) < 0.02) return;
  send({ cmd: "dpr", v: devicePixelRatio });
  for (let i = 0; i < 25 && Math.abs(devicePixelRatio - s) > 0.02; i++) await new Promise((r) => setTimeout(r, 16));
}
// Номер последнего показа: если пока готовились, попросили другое, прошлое бросаем
async function show(m) {
  const n = (shown = m.no || shown + 1);
  await rescale(m.s);
  if (n != shown) return;
  gm = null;
  S = m;
  st = m.study || {};
  st.rec = st.rec || {};
  st.log = st.log || {};
  st.o = setup(st.o);
  document.body.classList.toggle("light", m.light);
  const k = innerWidth / m.w;
  A = { x: m.ax * k, y: m.ay * k, w: m.aw * k, h: m.ah * k };
  HOME = { x: cl(A.x, CW / 2 + 40, innerWidth - CW / 2 - 40), y: A.y - A.h / 2 - 26 - CH / 2 };
  EDGE = m.edge || [false, false];
  $$(".c").forEach((e) => e.remove());
  fly = null;
  drag = null;
  open = false;
  closing = false;
  exp = false;
  topicsOn = false;
  EX.set(0);
  inf.innerHTML = "";
  past.length = 0;
  try {
    await backdrop(m.shot);
  } catch {}
  if (n != shown) return;
  hwOn = false;
  EMIN = CH;
  if (m.note) {
    noteShow();
    return;
  }
  if (m.hw) {
    hwShow(m.hw);
    return;
  }
  const c = S.cards.find((c) => c.key == m.key);
  let q;
  if (c && c.ru) {
    const l = langs().find((l) => c[l] && fits(c, l)) || langs().find((l) => c[l]) || (c.de ? "de" : "en"),
      id = c.key + "#" + l;
    q = { it: { c, l, id } };
    lastId = id;
    recent.push(id);
    if (recent.length > 4) recent.shift();
  } else q = take();
  X.set(A.x);
  Y.set(A.y);
  W.set(A.w);
  H.set(A.h);
  R.set(8);
  DX.set(0);
  DY.set(0);
  RY.set(0);
  PK.set(0);
  SQ.set(1);
  CF.set(1);
  BT.forEach((b) => b.set(0));
  PR.forEach((b) => b.set(1));
  TX.set(1.6);
  TY.set(-1.4);
  TX.t = -0.5;
  TY.t = -0.9;
  X.tune(190, 20);
  Y.tune(210, 20);
  W.tune(170, 16.5);
  H.tune(235, 19);
  R.tune(260, 30);
  X.t = HOME.x;
  Y.t = HOME.y;
  W.t = CW;
  H.t = CH;
  R.t = 36;
  make.used = false;
  cur = make(q);
  cur.el.classList.add("hi");
  if (m.coach) {
    cur.el.classList.add("co");
    $(".hint", cur.el).insertAdjacentHTML("beforeend", "<em>нажми, чтобы перевернуть</em>");
  }
  face();
  vis = true;
  FX.play("open");
  last = performance.now();
  setTimeout(() => {
    if (!closing) {
      PK.t = 1;
      kick();
    }
  }, 200);
  if (cur.it && aloud()) setTimeout(() => cur && cur.it && !open && !closing && say(cur.it.c[cur.it.l], cur.it.l), 420);
  kick();
  window.focus();
}
// Закрытие: текст гаснет, стопка складывается, стекло сжимается в слово на панели. Без переворотов и отскоков
function shut() {
  if (closing) return;
  if (!vis || gm) {
    // ещё не показались: отменяем показ
    const no = shown;
    shown += 0.5;
    gm = null;
    vis = false;
    send({ cmd: "hide", no });
    return;
  }
  mixShut();
  closing = true;
  FX.play("close");
  drag = null;
  if (window.speechSynthesis) speechSynthesis.cancel();
  flush();
  CF.t = 0;
  for (const s of [X, Y, W, H, R]) s.tune(270, 32.8);
  PK.t = 0;
  PK.tune(520, 46);
  SQ.t = 1;
  DX.t = DY.t = 0;
  RY.t = RY.x > Math.PI / 2 ? Math.PI : 0;
  X.t = A.x;
  Y.t = A.y;
  W.t = A.w;
  H.t = A.h;
  R.t = 8;
  kick();
  shut.no = shown;
  clearTimeout(shut.t);
  shut.t = setTimeout(finish, 800);
}
function finish() {
  if (!closing) return;
  clearTimeout(shut.t);
  closing = false;
  vis = false;
  cancelAnimationFrame(raf);
  raf = 0;
  $$(".c").forEach((e) => e.remove());
  cur = fly = null;
  BT.forEach((b) => {
    b.set(0);
    b.tune(230, 19);
  });
  PK.tune(170, 17);
  draw();
  requestAnimationFrame(() => requestAnimationFrame(() => send({ cmd: "hide", no: shut.no })));
}
function recv(m) {
  if (m.t == "open") show(m);
  else if (m.t == "close") shut();
  else if (m.t == "wiki") {
    wikiGot(m);
    if (exp) fit();
  } else if (m.t == "trex") exGot(m);
  else if (m.t == "hw") hwLive(m);
  else if (m.t == "noted") noted(m);
  else if (m.t == "full") {
    movedRec(m.moved);
    noteFull();
  } else if (m.t == "grow") grow(m);
  else if (m.t == "melt" && gm) {
    gm.melt = true;
    kick();
  }
}
try {
  initGL();
} catch (e) {
  console.error(e);
  gl = null;
}
if (wv) wv.addEventListener("message", (e) => recv(e.data));
if (window.speechSynthesis) speechSynthesis.getVoices();
send({ cmd: "ready" });
