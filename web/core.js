const shuf = (a) => {
  a = [...a];
  for (let i = a.length - 1; i > 0; i--) {
    const j = (Math.random() * (i + 1)) | 0;
    [a[i], a[j]] = [a[j], a[i]];
  }
  return a;
};
const day = (t = Date.now()) => {
  const d = new Date(t);
  return d.getFullYear() + "-" + String(d.getMonth() + 1).padStart(2, "0") + "-" + String(d.getDate()).padStart(2, "0");
};
const plural = (n, a, b, c) => {
  const m = n % 10,
    h = n % 100;
  return n + " " + (m == 1 && h != 11 ? a : m > 1 && m < 5 && (h < 12 || h > 14) ? b : c);
};
function toast(t) {
  const e = $("#toast");
  e.textContent = t;
  e.classList.add("on");
  clearTimeout(toast.t);
  toast.t = setTimeout(() => e.classList.remove("on"), 2600);
}
function save() {
  clearTimeout(save.t);
  save.t = setTimeout(flush, 300);
}
function flush() {
  clearTimeout(save.t);
  send({ cmd: "study", data: JSON.stringify(st) });
}
function setOpt(k, v) {
  st.o[k] = v;
  save();
}
function today() {
  const k = day();
  return st.log[k] || (st.log[k] = { n: 0, a: 0, ok: 0 });
}
function voice(l) {
  return speechSynthesis
    .getVoices()
    .filter((v) => v.lang.toLowerCase().startsWith(l))
    .sort((a, b) => b.name.includes("Natural") - a.name.includes("Natural"))[0];
}
function say(t, l) {
  const v = window.speechSynthesis && voice(l);
  if (!v) return;
  speechSynthesis.cancel();
  const u = new SpeechSynthesisUtterance(t);
  u.voice = v;
  u.lang = v.lang;
  u.rate = 0.92;
  u.volume = st && st.o.vv != null ? st.o.vv : 1;
  speechSynthesis.speak(u);
}
const spk = (t, l, c = "") =>
  window.speechSynthesis && voice(l)
    ? `<button class="b i ${c}" data-say="${esc(t)}" data-l="${l}" title="Произнести" aria-label="Произнести">${ic("spk")}</button>`
    : "";
document.addEventListener(
  "click",
  (e) => {
    const b = e.target.closest("[data-say]");
    if (b) {
      e.stopPropagation();
      say(b.dataset.say, b.dataset.l);
    }
  },
  true,
);

// ---- повторение по интервалам, отдельно для немецкого и английского ----
const MIN = 6e4,
  DAY = 864e5;
const langs = () => (st.o.lang == "both" ? ["de", "en"] : [st.o.lang]);
const SENS = [
  ["ct", "ЦП °C"],
  ["cl", "ЦП %"],
  ["gt", "ГПУ °C"],
  ["gl", "ГПУ %"],
  ["vr", "Видеопамять"],
  ["rm", "ОЗУ"],
];
const lvChips = (l) =>
  LV.map(
    (x) =>
      `<button class="b ${levels(l).includes(x) ? "p" : ""}" data-lv="${x}" data-ll="${l}" aria-pressed="${levels(l).includes(x)}">${x}</button>`,
  ).join("");
// Нажатие на уровень: хотя бы один должен остаться
function lvTap(b, put) {
  const l = b.dataset.ll || "de",
    x = b.dataset.lv,
    a = levels(l).filter(Boolean),
    n = a.includes(x) ? a.filter((y) => y != x) : [...a, x];
  if (!n.length) {
    toast("Нужен хотя бы один уровень");
    return;
  }
  put(l == "en" ? "levelsEn" : "levels", LV.filter((y) => n.includes(y)).join(","));
  b.classList.toggle(b.classList.contains("op") ? "sel" : "p");
  b.setAttribute("aria-pressed", n.includes(x));
}
const LV = ["A1", "A2", "B1", "B2", "C1", "C2"],
  levels = (l = "de") => (l == "en" ? (S.set.levelsEn ?? "A2,B1") : (S.set.levels ?? "B2,C1,C2")).split(","),
  lvlOf = (c, l) => (l == "en" && c.lvlEn) || c.lvl,
  kinds = () => (S.set.kinds ?? "w,e,f").split(",");
// Слова без уровня (свои, из Anki) показываются всегда
// У каждого языка свои уровни: gegebenenfalls это C1, а if necessary всего B1
// Положил карточку в выбранную тему сам: уровень уже не важен
const fits = (c, l) => forced(c) || fitsLv(c, l);
const fitsLv = (c, l) =>
  !c.lvl ||
  c.wish || // записал сам через правую кнопку
  (l ? levels(l).includes(lvlOf(c, l)) && kinds().includes(c.kind || "w") : langs().some((q) => c[q] && fitsLv(c, q)));
const items = () =>
  S.cards.filter(picked).flatMap((c) =>
    langs()
      .filter((l) => c[l] && c.ru && fits(c, l))
      .map((l) => ({ c, l, id: c.key + "#" + l })),
  );
function grade(r, g) {
  r = r ? { ...r } : { i: 0, e: 2.5, s: 0, r: 0, l: 0 };
  const now = Date.now();
  let w;
  if (r.i < 1 || r.s < 0) {
    const re = r.s < 0,
      base = Math.max(1, r.i);
    if (g == 0) {
      r.s = re ? -1 : 0;
      w = MIN;
    } else if (g == 1) w = 6 * MIN;
    else if (g == 2 && r.s == 0) {
      r.s = 1;
      w = 10 * MIN;
    } else {
      r.i = g == 3 ? Math.max(4, base) : base;
      r.s = 2;
      w = r.i * DAY;
    }
  } else if (g == 0) {
    r.l++;
    r.e = Math.max(1.3, r.e - 0.2);
    r.i = Math.max(1, Math.round(r.i * 0.3));
    r.s = -1;
    w = 10 * MIN;
  } else {
    const m = [0, 1.2, r.e, r.e * 1.3][g];
    r.e = Math.max(1.3, r.e + [0, -0.15, 0, 0.15][g]);
    r.i = Math.min(365, Math.max(r.i + 1, Math.round(r.i * m)));
    w = r.i * DAY;
  }
  r.r++;
  r.d = now + w;
  return r;
}
const span = (ms) =>
  ms < 36e5
    ? Math.round(ms / MIN) + " мин"
    : ms < 30 * DAY
      ? plural(Math.round(ms / DAY), "день", "дня", "дней")
      : Math.round(ms / DAY / 30) + " мес";
const INFO = {};
/*INFO*/ "".split("\n").forEach((l) => {
  const p = l.split("|");
  if (p.length == 8) INFO[p[0]] = p;
});
// Разбор слова: готовый из набора или свой, полученный из чата
const infoOf = (c) => INFO[c.de] || (c.inf && [c.de, ...c.inf]);
// У карточки сменился ключ (дописали второй язык): её прогресс переезжает
function movedRec(list) {
  for (const { from, to } of [].concat(list || []))
    if (from != to)
      for (const l of ["de", "en"])
        if (st.rec[from + "#" + l]) {
          st.rec[to + "#" + l] = st.rec[from + "#" + l];
          delete st.rec[from + "#" + l];
          save();
        }
}
const XR = {};
/*EX*/ "".split("\n").forEach((l) => {
  const p = l.split("|");
  if (p.length == 6) XR[p[0]] = p;
});
// Пример: по нажатию снизу раскрывается перевод. Для своих слов перевод приходит из интернета
const exRu = (c, t) => {
    if (c.exRu && t && (t == c.exDe || t == c.exEn)) return c.exRu;
    const p = XR[c.de];
    return p && t && (t == p[1] || t == p[2]) ? p[3] : "";
  },
  exm = (t, ru, l = "de") =>
    `<span class="exm" title="Показать перевод" data-xt="${esc(t)}" data-xr="${esc(ru || "")}" data-xl="${l}">${esc(t)}</span>`,
  trMem = {};
function exTap(e) {
  let x = e.nextElementSibling;
  if (x && x.classList.contains("xt")) {
    x.classList.toggle("on");
  } else {
    x = document.createElement("div");
    x.className = "xt";
    x.innerHTML = "<div></div>";
    e.after(x);
    const t = e.dataset.xt,
      ru = e.dataset.xr || trMem[t];
    x.firstChild.textContent = ru || "Перевожу…";
    if (e.dataset.wk)
      for (const q of e.dataset.wk.split("\n")) {
        const i = q.indexOf(": "),
          d = document.createElement("p");
        d.className = "wkl";
        d.innerHTML = `<em class="wk">${esc(q.slice(0, i))}</em> ${esc(q.slice(i + 2))}`;
        x.firstChild.append(d);
      }
    x.dataset.xt = t;
    if (!ru) send({ cmd: "trex", text: t, from: e.dataset.xl });
    void x.offsetWidth;
    x.classList.add("on");
  }
  const on = x.classList.contains("on");
  e.classList.toggle("on", on);
  e.title = on ? "Скрыть перевод" : "Показать перевод";
  FX.play("place");
  if (window.exMoved) exMoved();
}
function exGot(m) {
  if (m.text) trMem[m.word] = m.text;
  $$(".xt")
    .filter((x) => x.dataset.xt == m.word)
    .forEach((x) => {
      x.firstChild.firstChild.textContent = m.text || "Перевод сейчас недоступен";
      if (!m.text)
        setTimeout(() => {
          const e = x.previousElementSibling;
          x.remove();
          if (e) e.classList.remove("on");
        }, 2200);
    });
  if (window.exMoved) exMoved();
}
// Умные примеры. Для каждого предложения известно, какие слова из набора в нём есть.
// К карточке подбирается то, где встречаются слова, которые уже попадались, но помнятся плохо
const SN = [],
  SBY = {};
{
  const L = /*SENT*/ "".split("\n"),
    K = L.shift().split("\t");
  for (const l of L) {
    const p = l.split("|");
    if (p.length != 4) continue;
    const s = { l: p[0], t: p[1], ru: p[2], w: {} };
    for (const x of p[3].split(";")) {
      const [a, b] = x.split(":"),
        k = K[+a];
      s.w[k] = b ? b.split(".").map(Number) : [];
      (SBY[k] = SBY[k] || []).push(s);
    }
    SN.push(s);
  }
}
const RUP = new Map();
SN.forEach((s, i) => {
  s.n = i;
  let q = RUP.get(s.ru);
  if (!q) RUP.set(s.ru, (q = {}));
  q[s.l] = q[s.l] || s;
});
// То же предложение на втором языке
const twin = (x, c) => {
  const s = x && x.s;
  if (!s) return null;
  const o = s.l == "de" ? "en" : "de",
    t =
      s.t == c.exDe
        ? c.exEn
        : s.t == c.exEn
          ? c.exDe
          : s.ru && RUP.get(s.ru) && RUP.get(s.ru)[o]
            ? RUP.get(s.ru)[o].t
            : "";
  return t ? { l: o, t } : null;
};
// Когда предложение показывали в последний раз: хранится вместе с прогрессом, поэтому примеры не повторяются и после перезапуска
const seenEx = {
  has: (t) => st.sx && st.sx[exId(t)] != null,
  get: (t) => st.sx[exId(t)],
  set(t, n) {
    (st.sx = st.sx || {})[exId(t)] = n;
    st.sxt = n;
    save();
  },
};
const SNt = new Map(SN.map((s) => [s.t, s.n])),
  exId = (t) => SNt.get(t) ?? t.slice(0, 40);
let CK = null,
  CKn = 0;
const cardOf = (k) => {
  if (!CK || CKn != S.cards) {
    CK = new Map(S.cards.map((c) => [c.key, c]));
    CKn = S.cards;
  }
  return CK.get(k);
};
// 0: не попадалось или помнится хорошо; чем больше, тем хуже помнится
function weak(k, l) {
  const c = cardOf(k),
    r = c && !c.known && st.rec[k + "#" + l];
  if (!r || !r.r) return 0;
  if (r.i >= 21 && r.s >= 0) return 0;
  let w = 0;
  if (r.s == 0) w += 2.5;
  else if (r.s < 0) w += 3;
  else if (r.s == 1) w += 1.2;
  w += Math.min(r.l || 0, 4) * 0.7;
  if (r.e < 2.35) w += 0.6;
  if (r.i >= 8) w *= 0.5;
  return w >= 0.7 ? w : 0;
}
const weakIn = (s, k) =>
  Object.keys(s.w)
    .filter((x) => x != k)
    .map((x) => [x, weak(x, s.l)])
    .filter((x) => x[1])
    .sort((a, b) => b[1] - a[1]);
function sents(c, l) {
  const own = l == "de" ? c.exDe : c.exEn,
    a = (SBY[c.key] || []).filter((s) => s.l == l);
  if (own && !a.some((s) => s.t == own)) a.unshift({ l, t: own, ru: exRu(c, own), w: {} });
  // Ещё примеры из чата
  if (l == "de" && c.inf && c.inf[5])
    for (const [t, ru] of pairsOf(c.inf[5]))
      if (t && ru && !a.some((s) => s.t == t)) a.push({ l, t: t.trim(), ru: ru.trim(), w: {} });
  return a
    .map((s) => {
      const w = weakIn(s, c.key);
      return {
        s,
        w,
        v:
          w.slice(0, 3).reduce((q, x) => q + x[1], 0) -
          (seenEx.has(s.t) ? 1.6 / (1 + ((st.sxt || 0) - seenEx.get(s.t)) / 60) : 0) +
          (s.t == own ? 0.25 : 0),
      };
    })
    .sort((a, b) => b.v - a.v);
}
function smartEx(c, l) {
  let a = sents(c, l);
  if (!a.length) a = sents(c, l == "en" ? "de" : "en");
  if (!a.length) return null;
  seenEx.set(a[0].s.t, (st.sxt || 0) + 1);
  return a[0];
}
// Предложение с подсвеченными забытыми словами
function exs(x, c) {
  if (!x) return "";
  const { s, w } = x,
    on = new Set(w.flatMap((q) => s.w[q[0]]));
  let n = 0;
  const h = on.size
    ? s.t.replace(/[\p{L}]+(?:['’-][\p{L}]+)*|[&<>"]/gu, (m) =>
        m.length == 1 && /[&<>"]/.test(m) ? esc(m) : on.has(n++) ? `<em class="wk">${m}</em>` : m,
      )
    : esc(s.t);
  const g = w.slice(0, 3).map((q) => {
    const k = cardOf(q[0]);
    return k[s.l] + ": " + k.ru;
  });
  return `<span class="exm" title="Показать перевод" data-xt="${esc(s.t)}" data-xr="${esc(s.ru || "")}" data-xl="${s.l}" ${g.length ? `data-wk="${esc(g.join("\n"))}"` : ""}>${h}</span>`;
}
const wikiMem = {},
  bareW = (w) =>
    w
      .replace(/^(der|die|das|sich)\s+/i, "")
      .replace(/\s+(an|auf|von|mit|für|zu|um|über|in|aus|bei|nach|vor)$/i, "")
      .trim();
const li = (a, f) => `<ul>${a.map((x) => `<li>${f ? f(x) : esc(x)}</li>`).join("")}</ul>`,
  sec = (t, b) => (b ? `<section><h4>${t}</h4>${b}</section>` : "");
const pairsOf = (s) => s.split(" / ").map((x) => x.split(" = "));
// Английские глаголы: три формы. Неправильные списком, остальные по правилам
const IRR = {};
"be was/were been;become became become;begin began begun;bite bit bitten;break broke broken;bring brought brought;build built built;buy bought bought;catch caught caught;choose chose chosen;come came come;cut cut cut;do did done;draw drew drawn;drink drank drunk;drive drove driven;eat ate eaten;fall fell fallen;feel felt felt;fight fought fought;find found found;fly flew flown;forbid forbade forbidden;forget forgot forgotten;get got got;give gave given;go went gone;hang hung hung;have had had;hear heard heard;hide hid hidden;hit hit hit;hold held held;keep kept kept;know knew known;lay laid laid;lead led led;leave left left;lend lent lent;let let let;lose lost lost;make made made;mean meant meant;meet met met;nip nipped nipped;pay paid paid;put put put;read read read;ring rang rung;run ran run;say said said;see saw seen;sell sold sold;send sent sent;set set set;shoot shot shot;show showed shown;shrink shrank shrunk;sleep slept slept;speak spoke spoken;spend spent spent;spread spread spread;stand stood stood;take took taken;talk talked talked;tell told told;think thought thought;throw threw thrown;understand understood understood;wake woke woken;wear wore worn;win won won;withhold withheld withheld;withstand withstood withstood;write wrote written;foresee foresaw foreseen;overcome overcame overcome;undergo underwent undergone;beat beat beaten;light lit lit;teach taught taught;cost cost cost;cast cast cast;outdo outdid outdone;broadcast broadcast broadcast;draw drew drawn;grow grew grown;seek sought sought;stick stuck stuck;strike struck struck;hurt hurt hurt;learn learned learned;fish fished fished;quit quit quit;bog bogged bogged"
  .split(";")
  .forEach((x) => {
    const [a, b, c] = x.split(" ");
    IRR[a] = [b, c];
  });
const enBase = (c) => (c.en || "").split(/[,;(]/)[0].trim(),
  isVerb = (c) => /^to /.test(c.en || "");
function enForms(c) {
  if (!isVerb(c)) return "";
  const [v, ...r] = enBase(c).slice(3).split(" "),
    q = r.length ? " " + r.join(" ") : "",
    ed = /e$/.test(v)
      ? v + "d"
      : /[^aeiou]y$/.test(v)
        ? v.slice(0, -1) + "ied"
        : /^(stop|plan|drop|chat|refer|prefer|commit|admit|rebut|defer|deter|permit|occur|omit|submit|slip|transfer|snap|ban|tap|put)$/.test(
              v,
            )
          ? v + v.slice(-1) + "ed"
          : v + "ed",
    [a, b] = IRR[v] || [ed, ed];
  return `${v} – ${a} – ${b}${IRR[v] ? ", неправильный" : ""}`;
}
function enNote(c) {
  const x = XR[c.de],
    p = infoOf(c),
    v = isVerb(c) ? enBase(c).slice(3) : "";
  let n = (x && x[5]) || (p && p[7]) || "";
  if (v && n.startsWith(v + ", ")) n = n.replace(/^[a-z ,;]+\. /, "");
  return n && n[0].toUpperCase() + n.slice(1);
}
const enWiki = (c) => (c.en && c.kind != "e" && c.kind != "f" ? `<div data-wiki="en:${esc(enBase(c))}"></div>` : "");
const exPair = (x, c) => {
  const t = twin(x, c);
  return `<b>${exs(x, c)}</b>${t ? `<br><span class="tw">${esc(t.t)}</span>` : ""}`;
};
// Всё о слове: свой разбор, а чего в нём нет, добирается из Викисловаря. Английская карточка рассказывает про английское слово, немецкое в конце
function infoHTML(c, l) {
  l = l || (c.de ? "de" : "en");
  const p = infoOf(c),
    nt = enNote(c),
    fo = enForms(c);
  if (l == "en" && c.en) {
    const ex = sents(c, "en").slice(0, 5),
      d = c.de
        ? [p && p[1] ? `<br><span>${esc(p[1])}</span>` : "", c.exDe ? `<br>${exm(c.exDe, exRu(c, c.exDe))}` : ""].join(
            "",
          )
        : "";
    return (
      sec("Формы", fo ? `<p>${esc(fo)}</p>` : "") +
      sec("Как употреблять", nt ? `<p>${esc(nt)}</p>` : "") +
      sec("Примеры", ex.length ? li(ex, (x) => exPair(x, c)) : "") +
      enWiki(c) +
      sec("По-немецки", c.de ? `<p><b data-copy>${esc(c.de)}</b>${d}</p>` : "")
    );
  }
  const sy =
      p && p[2]
        ? p[2].split("; ").map((x) => {
            const i = x.indexOf(": ");
            return i < 0 ? [x] : [x.slice(0, i), x.slice(i + 2)];
          })
        : [],
    ex = sents(c, c.exDe ? "de" : "en").slice(0, 5);
  return (
    sec("Формы", p && p[1] ? `<p>${esc(p[1])}</p>` : "") +
    sec("Примеры", ex.length ? li(ex, (x) => `<b>${exs(x, c)}</b>`) : "") +
    sec(
      "Синонимы и разница",
      sy.length ? li(sy, (x) => `<b data-copy>${esc(x[0])}</b>${x[1] ? `<br><span>${esc(x[1])}</span>` : ""}`) : "",
    ) +
    sec("Антонимы", p && p[3] ? `<p>${esc(p[3])}</p>` : "") +
    sec("Как запомнить", p && p[4] ? `<p>${esc(p[4])}</p>` : "") +
    sec(
      c.kind == "f" ? "Слова с этой частью" : "Словообразование",
      c.fam ? li(c.fam.split(/, (?![^(]*\))/), (x) => `<b data-copy>${esc(x)}</b>`) : "",
    ) +
    sec(p ? "Выражение" : "Пояснение", c.note ? `<p>${esc(c.note)}</p>` : "") +
    sec("С чем сочетается", p && p[5] ? li(p[5].split("; ")) : "") +
    sec(
      "По-английски",
      c.en
        ? `<p><b data-copy>${esc(c.en)}</b>${fo ? `<br><span>${esc(fo)}</span>` : ""}${c.exEn ? `<br>${exm(c.exEn, exRu(c, c.exEn), "en")}` : ""}${nt ? `<br><span>${esc(nt)}</span>` : ""}</p>`
        : "",
    ) +
    (c.de && c.kind != "f"
      ? `<div data-wiki="${esc(c.kind == "e" ? c.de : bareW(c.de))}" data-own="${p ? "" : "1"}"></div>`
      : "")
  );
}
function wikiLoad(root) {
  const d = $("[data-wiki]", root);
  if (!d || d.dataset.on) return;
  d.dataset.on = 1;
  const w = d.dataset.wiki;
  if (wikiMem[w] != null) {
    wikiShow(w);
    return;
  }
  d.innerHTML = "<section><span>Загружаю Викисловарь…</span></section>";
  send({ cmd: "wiki", word: w });
}
function wikiGot(m) {
  if (m.text) wikiMem[m.word] = m.text;
  wikiShow(m.word, m.err);
}
function wikiShow(w, err) {
  $$("[data-wiki]")
    .filter((d) => d.dataset.wiki == w && d.dataset.on)
    .forEach((d) => {
      d.innerHTML = wikiMem[w]
        ? w.startsWith("en:")
          ? wikiEn(wikiMem[w])
          : wikiHTML(wikiMem[w], d.dataset.own)
        : `<section><span>${err == "none" ? "В Викисловаре этого слова нет." : "Викисловарь сейчас недоступен."}</span></section>`;
    });
}
// Английская статья приходит уже разобранной: произношение, значения по-русски, синонимы
function wikiEn(t) {
  const L = t.split("\n").map((x) => x.split("\t")),
    g = (k) => L.filter((x) => x[0] == k),
    PS = { Noun: "сущ.", Verb: "глаг.", Adjective: "прил.", Adverb: "нареч." };
  let q = "";
  const b =
    sec(
      "Произношение",
      g("ipa").length
        ? `<p>${g("ipa")
            .map((x) => esc((x[1] ? x[1] + " " : "") + x[2]))
            .join(", ")}</p>`
        : "",
    ) +
    sec(
      "Все значения",
      g("ru").length
        ? li(g("ru"), (x) => {
            const h = x[1] != q;
            q = x[1];
            return `<b>${esc(x[3])}</b><br><span>${h && PS[x[1]] ? PS[x[1]] + " " : ""}${esc(x[2])}</span>`;
          })
        : g("def").length
          ? li(g("def"), (x) => esc(x[1]))
          : "",
    ) +
    sec(
      "Синонимы",
      g("syn").length
        ? `<p>${esc(
            g("syn")
              .map((x) => x[1])
              .join(", "),
          )}</p>`
        : "",
    );
  return b ? b + '<section class="src">Из английского Викисловаря, лицензия CC BY-SA 4.0</section>' : "";
}
function wikiHTML(t, own) {
  let i = t.search(/^==[^=].*\{\{Sprache\|Deutsch\}\}/m);
  if (i < 0) return "";
  t = t.slice(i);
  const e = t.slice(3).search(/^==[^=]/m);
  if (e > 0) t = t.slice(0, e + 3);
  const cl = (s) => {
    s = s
      .replace(/<ref[^>]*\/>/g, "")
      .replace(/<ref[\s\S]*?<\/ref>/g, "")
      .replace(/<!--[\s\S]*?-->/g, "")
      .replace(
        /\{\{K\|([^{}]*)\}\}/g,
        (m, a) =>
          "(" +
          a
            .split("|")
            .filter((x) => !/=/.test(x))
            .join(", ") +
          ")",
      );
    for (let k = 0; k < 4; k++) s = s.replace(/\{\{[^{}]*\}\}/g, "");
    return s
      .replace(/\[\[(?:[^\]|]*\|)?([^\]|]*)\]\]/g, "$1")
      .replace(/'{2,}/g, "")
      .replace(/<[^>]+>/g, "")
      .replace(/&nbsp;/g, " ")
      .replace(/\s+/g, " ")
      .trim();
  };
  const get = (n, max) => {
    const m = new RegExp("\\{\\{" + n + "\\}\\}[^\\n]*\\n((?:[:*].*\\n?)+)").exec(t);
    return m
      ? m[1]
          .split("\n")
          .map((x) => cl(x.replace(/^[:*]+\s*/, "")))
          .filter((x) => x.replace(/\[[^\]]*\]|[(),.\s]/g, "").length > 1)
          .slice(0, max)
      : [];
  };
  const f = (n) => {
    const m = new RegExp("\\|\\s*" + n + "\\s*=\\s*([^\\n|}]*)").exec(t);
    return m ? cl(m[1]) : "";
  };
  let fo = "";
  if (/Deutsch Verb/.test(t))
    fo = [
      f("Präsens_er, sie, es"),
      f("Präteritum_ich"),
      (f("Hilfsverb") == "sein" ? "ist " : "hat ") + f("Partizip II"),
    ]
      .filter((x) => x.trim().length > 3)
      .join(", ");
  else if (/Deutsch Substantiv/.test(t))
    fo = [f("Genitiv Singular 1") || f("Genitiv Singular"), f("Nominativ Plural 1") || f("Nominativ Plural")]
      .filter(Boolean)
      .map((x, i) => (i ? "мн. " : "род. ") + x)
      .join(", ");
  else if (/Deutsch Adjektiv/.test(t)) fo = [f("Komparativ"), f("Superlativ")].filter((x) => x && x != "—").join(", ");
  const b =
    (own ? sec("Формы", fo ? `<p>${esc(fo)}</p>` : "") : "") +
    sec("Все значения", ((a) => (a.length ? li(a) : ""))(get("Bedeutungen", 8))) +
    (own
      ? sec("Примеры", ((a) => (a.length ? li(a) : ""))(get("Beispiele", 5))) +
        sec("Синонимы", ((a) => (a.length ? li(a) : ""))([...get("Synonyme", 4), ...get("Sinnverwandte Wörter", 4)])) +
        sec("Антонимы", ((a) => (a.length ? li(a) : ""))(get("Gegenwörter", 4))) +
        sec("С чем сочетается", ((a) => (a.length ? li(a) : ""))(get("Charakteristische Wortkombinationen", 5)))
      : "") +
    sec("Происхождение", ((a) => (a.length ? li(a) : ""))(get("Herkunft", 2)));
  return b ? b + '<section class="src">Из немецкого Викисловаря, лицензия CC BY-SA 4.0</section>' : "";
}
const SND = {
  on: '<path d="M3 8v4h3l4 3.5v-11L6 8zM13 7.5a3.5 3.5 0 0 1 0 5M15 5a7 7 0 0 1 0 10"/>',
  off: '<path d="M3 8v4h3l4 3.5v-11L6 8zM13.5 8l4 4M17.5 8l-4 4"/>',
};
const TINTS = {
    none: ["Прозрачное", [0, 0, 0, 0], "#cfd6e0"],
    sky: ["Небо", [0.25, 0.62, 1, 0.5], "#4a9eff"],
    violet: ["Сирень", [0.56, 0.4, 1, 0.5], "#8f66ff"],
    rose: ["Роза", [1, 0.4, 0.62, 0.46], "#ff669e"],
    amber: ["Янтарь", [1, 0.66, 0.24, 0.46], "#ffa83d"],
    mint: ["Мята", [0.2, 0.84, 0.62, 0.46], "#33d69e"],
    graphite: ["Графит", [0.62, 0.65, 0.7, 0.8], "#7d8490"],
  },
  tintOf = (k) => TINTS[k] || TINTS.none;
// Одна кнопка (и клавиша M) глушит всё: и голос, и отклики
const aloud = () => st.o.say && !st.o.q,
  sndBtn = (c = "b i") => {
    const t = (st.o.q ? "Включить звук" : "Выключить звук") + " (M)";
    return `<button class="${c}" data-snd title="${t}" aria-label="${t}" aria-pressed="${!!st.o.q}"><svg viewBox="0 0 20 20" aria-hidden="true">${SND[st.o.q ? "off" : "on"]}</svg></button>`;
  };
function setup(o) {
  o = Object.assign({ lang: "both", dir: "word", goal: 30, say: true, fx: true }, o);
  if (o.q === undefined) {
    o.q = o.say === false;
    if (o.q) o.say = true;
  }
  return o;
}
function hush() {
  const o = st.o;
  o.q = !o.q;
  if (!o.q && !o.say && !o.fx) o.say = o.fx = true;
  save();
  if (o.q && window.speechSynthesis) speechSynthesis.cancel();
  mixSync();
  if (!o.q) FX.play("place");
}
document.addEventListener(
  "click",
  (e) => {
    const x = e.target.closest && e.target.closest(".exm");
    if (x) {
      e.stopPropagation();
      exTap(x);
    }
  },
  true,
);
// Микшер: наведи на динамик. Голос и звуки по отдельности, ноль выключает
const mxVal = (k) =>
    st.o.q || (k == "vv" ? !st.o.say : st.o.fx === false)
      ? 0
      : Math.round(100 * (k == "vv" ? (st.o.vv ?? 1) : (st.o.vf ?? 0.5))),
  mxIn = (k, t) => {
    const v = mxVal(k);
    return `<input type="range" class="mxr" data-mx="${k}" min="0" max="100" value="${v}" style="--v:${v}%" aria-label="${t}">`;
  };
document.head.append(
  Object.assign(document.createElement("style"), {
    textContent: `.mixer{position:fixed;z-index:30;width:236px;padding:14px 18px 16px;border-radius:22px;background:rgba(28,31,38,.93);color:#fff;box-shadow:0 12px 36px rgba(0,0,0,.38),inset 0 1px 0 rgba(255,255,255,.28),inset 0 0 0 1px rgba(255,255,255,.12);font-size:13px;line-height:18px;text-shadow:none;transform-origin:var(--ox,50%) 0;animation:mxi .3s cubic-bezier(.2,1.25,.35,1);pointer-events:auto}.mixer.bye{opacity:0;transform:scale(.94);transition:.14s}.light .mixer{background:rgba(250,251,253,.96);color:#16181d;box-shadow:0 12px 36px rgba(0,0,0,.2),inset 0 0 0 1px rgba(0,0,0,.07)}@keyframes mxi{from{opacity:0;transform:scale(.86) translateY(-8px)}}.mixer label{display:block}.mixer label+label{margin-top:12px}.mixer label>span{display:flex;justify-content:space-between}.mixer i{font-style:normal;opacity:.62}.mxr{-webkit-appearance:none;appearance:none;display:block;width:100%;height:24px;margin:2px 0 0;background:none;cursor:pointer}.mxr::-webkit-slider-runnable-track{height:6px;border-radius:3px;background:linear-gradient(90deg,currentColor var(--v),rgba(127,127,127,.38) var(--v))}.mxr::-webkit-slider-thumb{-webkit-appearance:none;width:20px;height:20px;margin-top:-7px;border-radius:10px;background:#fff;box-shadow:0 1px 5px rgba(0,0,0,.4);transition:transform .18s cubic-bezier(.2,1.5,.4,1)}.mxr:active::-webkit-slider-thumb{transform:scale(1.18)}.set .mxr{width:190px;margin:0}`,
  }),
);
let mixer = null,
  mixT = 0;
function mixSync() {
  $$("[data-snd]").forEach((x) => {
    if (x != mixBtn || !mixer) x.outerHTML = sndBtn(x.className);
    else {
      const t = document.createElement("div");
      t.innerHTML = sndBtn();
      x.innerHTML = t.firstChild.innerHTML;
      x.title = "";
      x.setAttribute("aria-pressed", !!st.o.q);
    }
  });
  $$("[data-mx]").forEach((r) => {
    const v = mxVal(r.dataset.mx);
    if (document.activeElement != r || +r.value != v) r.value = v;
    r.style.setProperty("--v", r.value + "%");
    const n = r.closest("label") && $("i", r.closest("label"));
    if (n) n.textContent = r.value + " %";
  });
  $$("[data-sw='*say']").forEach((x) => (x.checked = aloud()));
  $$("[data-sw='*fx']").forEach((x) => (x.checked = st.o.fx !== false && !st.o.q));
}
let mixBtn = null;
function mixOpen(b) {
  if (mixer || !b.isConnected) return;
  mixT = 0;
  mixBtn = b;
  mixer = document.createElement("div");
  mixer.className = "mixer";
  mixer.innerHTML = `<label><span>Голос<i>${mxVal("vv")} %</i></span>${mxIn("vv", "Громкость голоса")}</label><label><span>Звуки<i>${mxVal("vf")} %</i></span>${mxIn("vf", "Громкость звуков")}</label>`;
  document.body.append(mixer);
  b.title = "";
  const r = b.getBoundingClientRect(),
    x = Math.max(10, Math.min(innerWidth - 246, r.left + r.width / 2 - 118));
  mixer.style.left = x + "px";
  mixer.style.top = r.bottom + 6 + "px";
  mixer.style.setProperty("--ox", r.left + r.width / 2 - x + "px");
}
function mixShut() {
  clearTimeout(mixT);
  mixT = 0;
  if (!mixer) return;
  const m = mixer;
  mixer = mixBtn = null;
  m.classList.add("bye");
  setTimeout(() => m.remove(), 150);
}
document.addEventListener("pointerover", (e) => {
  const t = e.target.closest ? e.target : document.body,
    b = t.closest("[data-snd]"),
    inM = t.closest(".mixer");
  if (b || inM) {
    clearTimeout(mixT);
    mixT = 0;
    if (b && !mixer && st) mixT = setTimeout(() => mixOpen(b), 260);
  } else if (mixer && !(document.activeElement && document.activeElement.matches(".mixer :active"))) {
    if (!mixT) mixT = setTimeout(mixShut, 320);
  } else {
    clearTimeout(mixT);
    mixT = 0;
  }
});
document.addEventListener("input", (e) => {
  const k = e.target.dataset && e.target.dataset.mx;
  if (!k) return;
  const v = +e.target.value / 100,
    o = st.o;
  if (o.q && v) {
    o.q = false;
    o.say = o.fx = false;
  }
  if (k == "vv") {
    o.say = v > 0;
    if (v) o.vv = v;
  } else {
    o.fx = v > 0;
    if (v) o.vf = v;
  }
  save();
  mixSync();
});
document.addEventListener("change", (e) => {
  const k = e.target.dataset && e.target.dataset.mx;
  if (!k) return;
  if (e.target.closest(".mixer")) e.target.blur();
  if (!+e.target.value) return;
  if (k == "vv") say("Hallo", "de");
  else FX.play("yes");
});
document.addEventListener(
  "click",
  (e) => {
    if (!e.target.closest("[data-snd]")) return;
    e.stopPropagation();
    hush();
  },
  true,
);
document.addEventListener(
  "keydown",
  (e) => {
    if (
      e.code != "KeyM" ||
      e.repeat ||
      e.ctrlKey ||
      e.altKey ||
      e.metaKey ||
      !st ||
      (e.target.matches && e.target.matches("input:not([type=checkbox]):not([type=range]),textarea,select"))
    )
      return;
    e.preventDefault();
    e.stopPropagation();
    hush();
  },
  true,
);
document.addEventListener(
  "click",
  (e) => {
    const b = e.target.closest("[data-copy]");
    if (!b) return;
    e.stopPropagation();
    copy(b.dataset.copy || b.textContent.replace(/\s*\(.*/, ""));
    if (window.copied) copied(b);
    else toast("Скопировано");
  },
  true,
);
const learning = (r) => r.i < 1 || r.s < 0;
function counts() {
  const now = Date.now();
  let due = 0,
    nw = 0,
    kn = 0;
  for (const it of items()) {
    const r = st.rec[it.id];
    if (!r) nw++;
    else {
      if (r.d <= now) due++;
      if (r.i >= 21) kn++;
    }
  }
  return { due, nw, kn };
}
// Две стороны: «не знаю» скоро вернётся, «знаю» будет попадаться всё реже
const verdict = (r, ok) => grade(r, ok ? (r ? 2 : 3) : 0);
let lastId = "",
  recent = [],
  turn = 0;
// Новые слова идут всё время, через одно с повторениями; последние четыре карточки не повторяются
// Новые слова, у которых есть пример с чем-нибудь забытым
function linked(l) {
  const u = new Set();
  for (const c of S.cards)
    for (const g of ["de", "en"])
      if (weak(c.key, g)) for (const s of SBY[c.key] || []) if (s.l == g) for (const k in s.w) u.add(k + "#" + g);
  return l.filter((i) => u.has(i.id));
}
function nextItem() {
  const now = Date.now(),
    a = items();
  if (!a.length) return null;
  const R = (i) => st.rec[i.id],
    ok = a.filter((i) => !recent.includes(i.id)),
    src = ok.length ? ok : a;
  const due = src.filter((i) => R(i) && R(i).d <= now).sort((x, y) => R(x).d - R(y).d),
    nw = src.filter((i) => !R(i));
  let p;
  if (due.length && (turn++ % 2 || !nw.length)) {
    const d = due.slice(0, 8);
    p = linked(d)[0] || d[0];
  } else if (nw.length) {
    const own = nw.filter((i) => i.c.own || i.c.wish),
      act = nw.filter((i) => i.c.active);
    const l = own.length && Math.random() < 0.35 ? own : act.length && Math.random() < 0.5 ? act : nw;
    const ln = Math.random() < 0.85 ? linked(l) : [];
    p = ln.length ? ln[(Math.random() * ln.length) | 0] : l[(Math.random() * l.length) | 0];
  } else p = due[0] || src.filter(R).sort((x, y) => R(x).d - R(y).d)[0];
  lastId = p.id;
  recent.push(p.id);
  if (recent.length > 4) recent.shift();
  return p;
}
function answer(it, ok) {
  const t = today(),
    r = st.rec[it.id];
  if (!r) {
    t.n++;
    it.c.active = true;
    send({ cmd: "active", key: it.c.key });
  }
  t.a++;
  if (ok) t.ok++;
  FX.play(ok ? "right" : "left");
  if (t.a == st.o.goal) setTimeout(() => FX.play("goal"), 260);
  const q = (st.rec[it.id] = verdict(r, ok));
  if (q.i >= 21 && !it.c.known && ["de", "en"].every((x) => !it.c[x] || (st.rec[it.c.key + "#" + x] || {}).i >= 21)) {
    it.c.known = true;
    send({ cmd: "known", key: it.c.key, on: true });
  }
  save();
  return q;
}
function copy(x) {
  FX.play("copy");
  send({ cmd: "copy", text: x });
}
// Звуки: один мягкий тон, низко и тихо. Только на ответ, копирование и цель дня; перевороты, окна и нажатия молчат
const FX = (() => {
  let c, out, vol;
  function boot() {
    if (c) return c;
    const A = window.AudioContext;
    if (!A) return;
    c = new A();
    out = c.createBiquadFilter();
    out.type = "lowpass";
    out.frequency.value = 1500;
    vol = c.createGain();
    out.connect(vol).connect(c.destination);
    return c;
  }
  function tone(f, at, v, len, to = f) {
    const t = c.currentTime + 0.01 + at,
      o = c.createOscillator(),
      q = c.createGain();
    o.frequency.setValueAtTime(f, t);
    if (to != f) o.frequency.exponentialRampToValueAtTime(to, t + len * 0.6);
    q.gain.setValueAtTime(0, t);
    q.gain.linearRampToValueAtTime(v, t + 0.014);
    q.gain.setTargetAtTime(0, t + 0.014, len / 4);
    o.connect(q).connect(out);
    o.start(t);
    o.stop(t + len * 1.8);
  }
  const S = {
    yes() {
      tone(392, 0, 0.05, 0.2);
      tone(523.25, 0.08, 0.055, 0.3);
    },
    no() {
      tone(220, 0, 0.075, 0.2, 185);
    },
    right() {
      tone(440, 0, 0.05, 0.2);
    },
    left() {
      tone(247, 0, 0.06, 0.18, 220);
    },
    place() {
      tone(392, 0, 0.035, 0.09);
    },
    copy() {
      tone(523.25, 0, 0.04, 0.12);
    },
    goal() {
      [261.63, 329.63, 392, 523.25].forEach((f, i) => tone(f, i * 0.07, 0.035, 0.9));
    },
  };
  return {
    play(n) {
      if (!st || !S[n] || st.o.q || st.o.fx === false || !boot()) return;
      vol.gain.value = 2 * (st.o.vf != null ? st.o.vf : 0.5);
      const go = () => {
        try {
          S[n]();
        } catch (e) {
          console.error(e);
        }
      };
      c.state == "running" ? go() : c.resume().then(go, () => {});
    },
  };
})();
const tag = (c, l) =>
  c.lvl ? " · " + lvlOf(c, l) + (c.kind == "e" ? ", выражение" : c.kind == "f" ? ", словообразование" : "") : "";
