// ---- темы: готовые и свои. Выбранные решают, какие карточки попадаются; ничего не выбрано значит всё ----
let tpMem = { k: null, l: null, a: [] };
function tpSel() {
  const k = S.set.topics || "",
    l = S.topics || [];
  if (tpMem.k != k || tpMem.l != l || tpMem.n != l.length)
    tpMem = { k, l, n: l.length, a: k.split(",").filter((id) => l.some((t) => t.id == id)) };
  return tpMem.a;
}
const tpName = (id) => ((S.topics || []).find((t) => t.id == id) || {}).name || "",
  tpHas = (c, id) => !!c.tp && c.tp.includes(id),
  tpOwn = () => (S.topics || []).filter((t) => t.own),
  tpWord = (n) => plural(n, "слово", "слова", "слов");
function picked(c) {
  const a = tpSel();
  return !a.length || a.some((id) => tpHas(c, id));
}
function forced(c) {
  return !!c.tx && c.tx.length > 0 && tpSel().some((id) => c.tx.includes(id));
}
// Сколько слов темы на самом деле попадётся: с учётом языка и уровней
const tpCount = (id) =>
  S.cards.filter((c) => c.ru && tpHas(c, id) && langs().some((l) => c[l] && (c.tx.includes(id) || fitsLv(c, l))))
    .length;
function tpSet(a) {
  S.set.topics = a.join(",");
  send({ cmd: "set", key: "topics", val: S.set.topics });
}
// Меняем у себя сразу, программа записывает то же самое в файл
function tpDo(op, id, o = {}) {
  const keys = new Set(o.keys || []);
  if (op == "new") {
    id = "m" + Date.now().toString(36) + ((Math.random() * 1296) | 0).toString(36);
    S.topics = [...(S.topics || []), { id, name: o.name, own: true }];
  } else if (op == "ren") S.topics = S.topics.map((t) => (t.id == id ? { ...t, name: o.name } : t));
  else if (op == "del") {
    const on = tpSel().includes(id);
    S.topics = S.topics.filter((t) => t.id != id);
    if (on) tpSet(tpSel());
  }
  for (const c of S.cards) {
    if (op != "del" && !keys.has(c.key)) continue;
    const no = (a) => (a || []).filter((x) => x != id);
    c.tp = no(c.tp);
    c.tx = no(c.tx);
    if (op == "add" || op == "new") {
      c.tp.push(id);
      c.tx.push(id);
    }
  }
  send({ cmd: "topic", op, id, name: o.name || "", keys: [...keys] });
  return id;
}
const tpNames = (raw) => {
  const t = tpSel().map(tpName),
    n = t.slice(0, 3).join(", ") + (t.length > 3 ? " и ещё " + (t.length - 3) : "");
  return t.length ? (raw ? n : esc(n)) : "все";
};
// Подпись на карточке: из какой темы сейчас слова
const tpTag = () => {
  const a = tpSel();
  return a.length ? " · " + (a.length == 1 ? esc(tpName(a[0])) : plural(a.length, "тема", "темы", "тем")) : "";
};
document.head.append(
  Object.assign(document.createElement("style"), {
    textContent: `.tps{display:flex;flex-wrap:wrap;gap:7px;margin-top:8px}.tpc{border:0;border-radius:17px;padding:7px 13px;min-height:34px;font:inherit;color:var(--t1);background:rgba(255,255,255,.13);cursor:pointer;text-align:left;transition:background .18s,color .18s,transform .3s cubic-bezier(.2,1.6,.4,1)}.light .tpc{background:rgba(0,0,0,.08)}.tpc:not([aria-pressed=true]):hover{background:rgba(255,255,255,.22)}.light .tpc:not([aria-pressed=true]):hover{background:rgba(0,0,0,.14)}.tpc:active{transform:scale(.95)}.tpc small{font-size:12px;opacity:.7;margin-left:6px}.tpc[aria-pressed=true]{background:var(--t1);color:#14161a;text-shadow:none}.light .tpc[aria-pressed=true]{color:#fff}.tpc.nul:not([aria-pressed=true]){opacity:.5}input.tpn{width:100%;margin-top:10px;user-select:text}.tph{margin:10px 0 0!important;font-size:12px;line-height:16px;opacity:.75}`,
  }),
);
// Пункты выпадающего списка: сначала свои
const tpOpts = (val) => {
  const o = (l) =>
      l.map((t) => `<option value="${t.id}" ${t.id == val ? "selected" : ""}>${esc(t.name)}</option>`).join(""),
    own = tpOwn();
  return (
    (own.length ? `<optgroup label="Мои темы">${o(own)}</optgroup>` : "") +
    `<optgroup label="Готовые темы">${o((S.topics || []).filter((t) => !t.own))}</optgroup>`
  );
};
const tpChip = (id, name, on, n, a = "tp") =>
  `<button class="tpc${n === 0 ? " nul" : ""}" data-${a}="${id}" aria-pressed="${on}">${esc(name)}${n == null ? "" : `<small>${n}</small>`}</button>`;
// Список тем: общий для стеклянной карточки и большого окна. c: карточка, которую можно положить в свою тему
function tpHTML(c) {
  const a = tpSel(),
    own = tpOwn(),
    ready = (S.topics || []).filter((t) => !t.own),
    left = a.length ? items().length : 1,
    chips = (l) =>
      `<div class="tps">${l.map((t) => tpChip(t.id, t.name, a.includes(t.id), tpCount(t.id))).join("")}</div>`;
  return (
    `<section><div class="tps">${tpChip("", "Все слова", !a.length)}</div>${left ? "" : '<p class="tph">В выбранных темах нет слов твоего уровня.</p>'}</section>` +
    (own.length ? sec("Мои темы", chips(own)) : "") +
    sec(
      c ? `Положить «${esc(c.de || c.en)}» в свою тему` : "Завести свою тему",
      (c && own.length
        ? `<div class="tps">${own.map((t) => tpChip(t.id, t.name, tpHas(c, t.id), null, "ta")).join("")}</div>`
        : "") +
        `<input type="text" class="tpn" maxlength="40" spellcheck="false" autocomplete="off" placeholder="Новая тема, потом Enter" aria-label="Название новой темы">`,
    ) +
    sec("Готовые темы", chips(ready) + '<p class="tph">Число показывает, сколько слов попадётся на твоих уровнях.</p>')
  );
}
function tpBind(root, c, redraw) {
  const again = (focus) => {
    redraw();
    if (focus) $(".tpn", root).focus();
  };
  $$("[data-tp]", root).forEach(
    (b) =>
      (b.onclick = () => {
        const id = b.dataset.tp,
          a = tpSel();
        tpSet(!id ? [] : a.includes(id) ? a.filter((x) => x != id) : [...a, id]);
        FX.play("place");
        again();
      }),
  );
  $$("[data-ta]", root).forEach(
    (b) =>
      (b.onclick = () => {
        tpDo(tpHas(c, b.dataset.ta) ? "rem" : "add", b.dataset.ta, { keys: [c.key] });
        FX.play("place");
        again();
      }),
  );
  const i = $(".tpn", root);
  i.onkeydown = (e) => {
    e.stopPropagation();
    if (e.key == "Escape") i.blur();
    const name = i.value.trim();
    if (e.key != "Enter" || !name) return;
    e.preventDefault();
    const was = tpOwn().find((t) => t.name.toLowerCase() == name.toLowerCase());
    if (was) c && tpDo("add", was.id, { keys: [c.key] });
    else tpDo("new", "", { name, keys: c ? [c.key] : [] });
    FX.play("yes");
    again(true);
  };
}
