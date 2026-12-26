// ---- датчики: то же стекло, внутри нагрузка и температуры, обновляется раз в секунду ----
const num = (v, d = 0) => v.toLocaleString("ru", { minimumFractionDigits: d, maximumFractionDigits: d }),
  has = (v) => v != null;
let hwOn = false;
function graph(h, temp) {
  const T = 120,
    x = (a) => (100 - (a / T) * 100).toFixed(2),
    y = (v) => (56 - (v / 100) * 54).toFixed(2),
    p = (i) =>
      h
        .filter((a) => i == 1 || a[2] > 0)
        .map((a, n) => (n ? "L" : "M") + x(a[0]) + " " + y(a[i]))
        .join("");
  if (h.length < 2) return '<svg class="gr" viewBox="0 0 100 58" preserveAspectRatio="none"></svg>';
  return `<svg class="gr" viewBox="0 0 100 58" preserveAspectRatio="none" aria-hidden="true"><line x1="0" x2="100" y1="56" y2="56" vector-effect="non-scaling-stroke"/><path class="ar" d="${p(1)}L100 56L${x(h[0][0])} 56Z"/><path d="${p(1)}" vector-effect="non-scaling-stroke"/>${temp ? `<path class="tm" d="${p(2)}" vector-effect="non-scaling-stroke"/>` : ""}</svg><div class="lg"><span><i></i>нагрузка</span>${temp ? '<span><i class="t"></i>температура</span>' : ""}<span style="margin-left:auto">2 минуты</span></div>`;
}
const kv = (a, b) => (has(b) ? `<div class="kv"><span>${esc(a)}</span><b>${esc(b)}</b></div>` : ""),
  big = (o, lim) =>
    `<div class="hwt">${has(o.temp) ? `<span class="${o.temp >= lim ? "hot" : ""}">${num(o.temp)}°</span>` : ""}<span>${has(o.load) ? num(o.load) + " %" : ""}</span>${has(o.max) ? `<small>самая высокая ${num(o.max)}°</small>` : ""}</div>`;
function hwHTML(d) {
  const c = d.cpu,
    g = d.gpu,
    r = d.ram;
  if (!c) return "<section><p>Собираю данные…</p></section>";
  return (
    sec(
      "Процессор" + (c.name ? ": " + esc(c.name) : ""),
      big(c, 90) +
        graph(c.hist || [], has(c.temp)) +
        (c.cores && c.cores.length
          ? `<div class="cr" title="Нагрузка по потокам">${c.cores.map((v) => `<i style="--v:${v / 100}"></i>`).join("")}</div>`
          : "") +
        kv("Частота", has(c.clock) ? num(c.clock, 1) + " ГГц" : null) +
        kv("Мощность", has(c.power) ? num(c.power) + " Вт" : null) +
        (has(c.temp)
          ? ""
          : '<p style="margin-top:8px"><span>Температуру процессора Windows сама не показывает. Запусти HWiNFO (с включённой Shared Memory), MSI Afterburner, Core Temp или LibreHardwareMonitor (с включённым Web Server), и она появится здесь сама.</span></p>'),
    ) +
    (g
      ? sec(
          "Видеокарта" + (g.name ? ": " + esc(g.name) : ""),
          big(g, 85) +
            graph(g.hist || [], has(g.temp)) +
            (has(g.memTotal)
              ? `<div class="br"><i style="--v:${cl(g.mem / g.memTotal)}"></i></div>` +
                kv("Видеопамять", num(g.mem, 1) + " из " + num(g.memTotal) + " ГБ")
              : "") +
            kv("Самая горячая точка", has(g.hot) ? num(g.hot) + "°" : null) +
            kv("Частота", has(g.clock) ? num(g.clock, 1) + " ГГц" : null) +
            kv("Мощность", has(g.power) ? num(g.power) + " Вт" : null) +
            kv("Вентилятор", g.fan),
        )
      : "") +
    (r && has(r.total)
      ? sec(
          "Память",
          `<div class="hwt"><span>${num(r.used, 1)} ГБ</span><span>${num(r.load)} %</span></div><div class="br"><i style="--v:${r.load / 100}"></i></div>` +
            kv("Всего", num(r.total) + " ГБ"),
        )
      : "") +
    (d.disks && d.disks.length ? sec("Диски", d.disks.map((x) => kv(x.name, num(x.temp) + "°")).join("")) : "") +
    (d.more || []).map((m) => sec(esc(m.g || "Другие датчики"), m.rows.map((q) => kv(q[0], q[1])).join(""))).join("") +
    (d.src ? `<section class="src">Дополнительные датчики: ${esc(d.src)}</section>` : "")
  );
}
// Меняются только цифры, полоски и графики: ничего не мигает и прокрутка на месте
function patch(a, b) {
  if (a.nodeType != b.nodeType || a.nodeName != b.nodeName) {
    a.replaceWith(b.cloneNode(true));
    return;
  }
  if (a.nodeType == 3) {
    if (a.data != b.data) a.data = b.data;
    return;
  }
  for (const t of b.attributes || []) if (a.getAttribute(t.name) != t.value) a.setAttribute(t.name, t.value);
  const x = [...a.childNodes],
    y = [...b.childNodes];
  y.forEach((n, i) => (x[i] ? patch(x[i], n) : a.append(n.cloneNode(true))));
  x.slice(y.length).forEach((n) => n.remove());
}
function hwLive(d) {
  if (!hwOn || closing || !bd) return;
  const t = document.createElement("div");
  t.innerHTML = hwHTML(d);
  const n = bd.childElementCount;
  patch0(bd, t);
  if (bd.childElementCount != n || !hwLive.h || hwLive.h != bd.scrollHeight) {
    hwLive.h = bd.scrollHeight;
    fit();
  }
}
const patch0 = (a, b) => {
  const x = [...a.childNodes],
    y = [...b.childNodes];
  y.forEach((n, i) => (x[i] ? patch(x[i], n) : a.append(n.cloneNode(true))));
  x.slice(y.length).forEach((n) => n.remove());
};
function hwShow(d) {
  hwOn = true;
  panelShow("Датчики", hwHTML(d));
}
// Стекло с одной панелью вместо карточки
function panelShow(title, html, min) {
  EMIN = min || CH;
  open = true;
  cur = null;
  inf.innerHTML = `<div class="hd"><div class="t"><b>${title}</b></div></div><div class="bd">${html}</div><div class="th"></div>`;
  bd = $(".bd", inf);
  bd.onscroll = thumb;
  IW = Math.min(400, innerWidth - 28);
  inf.style.width = IW + "px";
  exp = true;
  expT = Date.now();
  fit();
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
  EX.set(0);
  BT.forEach((b) => b.set(0));
  TX.set(1.6);
  TY.set(-1.4);
  TX.t = -0.5;
  TY.t = -0.9;
  X.tune(190, 22);
  Y.tune(210, 23);
  W.tune(170, 20);
  H.tune(200, 22);
  R.tune(260, 30);
  EX.tune(110, 20);
  X.t = cl(HOME.x, IW / 2 + 14, innerWidth - IW / 2 - 14);
  H.t = EH;
  Y.t = HOME.y + CH / 2 - EH / 2;
  W.t = IW;
  R.t = 36;
  EX.t = 1;
  vis = true;
  FX.play("open");
  last = performance.now();
  kick();
  window.focus();
}
