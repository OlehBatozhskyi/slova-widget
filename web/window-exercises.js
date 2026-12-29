// ---- упражнения ----
const bare = (w, l) => (l == "de" ? w.replace(/^(der|die|das|sich)\s+/i, "") : w.replace(/^to\s+/i, ""));
const parts = (w, l) =>
  w
    .replace(/\([^)]*\)/g, "")
    .split(/[,;]/)
    .map((s) => s.trim())
    .filter(Boolean);
const esr = (s) => s.replace(/[.*+?^${}()|[\]\\]/g, "\\$&");
function cloze(i, own) {
  const ex = typeof own == "string" ? own : i.l == "de" ? i.c.exDe : i.c.exEn;
  if (!ex) return;
  for (const p of parts(i.c[i.l], i.l)) {
    const w = bare(p, i.l),
      m = new RegExp("(^|[^\\p{L}])(" + esr(w) + ")(?![\\p{L}])", "iu").exec(ex);
    if (m) {
      const s = m.index + m[1].length;
      return { a: ex.slice(0, s), w: ex.slice(s, s + w.length), b: ex.slice(s + w.length) };
    }
  }
}
const toks = (i) =>
  ((i.l == "de" ? i.c.exDe : i.c.exEn) || "")
    .replace(/[.!?]+$/, "")
    .split(/\s+/)
    .filter(Boolean);
function pool(k) {
  const a = items()
    .filter((i) => !(k == "type" || k == "hear") || (i.c.kind || "w") == "w")
    .filter((i) => k != "pair" || (i.c.kind != "f" && i.c[i.l].length < 34));
  if (k == "art")
    return S.cards
      .filter(
        (c) =>
          fits(c) &&
          picked(c) &&
          (c.kind || "w") == "w" &&
          c.ru &&
          /^(der|die|das)\s+\S/i.test(c.de) &&
          !/^die (Einnahmen|Ausgaben)$/.test(c.de),
      )
      .map((c) => ({ c, l: "de", id: c.key + "#de" }));
  if (k == "gap") return a.filter(cloze);
  if (k == "order")
    return a.filter((i) => {
      const n = toks(i).length;
      return n >= 4 && n <= 9;
    });
  if (k == "hear") return window.speechSynthesis ? a.filter((i) => voice(i.l)) : [];
  return a;
}
function choose(k, n) {
  const a = shuf(pool(k)),
    sc = (i) => {
      const r = st.rec[i.id];
      return (r ? (r.l ? 0 : 1) : i.c.active ? 2 : 3) + Math.random() * 1.5;
    };
  const seen = new Set(),
    o = [];
  for (const i of a
    .map((i) => [sc(i), i])
    .sort((x, y) => x[0] - y[0])
    .map((x) => x[1])) {
    if (seen.has(i.c.key) || seen.has(i.c.ru)) continue;
    seen.add(i.c.key);
    seen.add(i.c.ru);
    o.push(i);
    if (o.length == n) break;
  }
  return shuf(o);
}
const noun = (w) => /^(der|die|das)\s/i.test(w);
function wrongs(i, f, n = 3) {
  const me = f(i),
    same = (c) => noun(c.de) == noun(i.c.de) && (noun(c.de) || /en$/.test(c.de) == /en$/.test(i.c.de));
  const a = shuf(
      S.cards.filter((c) => c.key != i.c.key && c[i.l] && c.ru && (c.kind || "w") == (i.c.kind || "w")),
    ).sort((x, y) => same(y) - same(x)),
    o = [];
  for (const c of a) {
    const v = f({ c, l: i.l });
    if (v && v != me && !o.includes(v) && c.ru != i.c.ru) o.push(v);
    if (o.length == n) break;
  }
  return o;
}
const norm = (s) =>
  s
    .toLowerCase()
    .replace(/ä/g, "ae")
    .replace(/ö/g, "oe")
    .replace(/ü/g, "ue")
    .replace(/ß/g, "ss")
    .replace(/[.!?]/g, "")
    .replace(/\s+/g, " ")
    .trim();
const rnd = (a) => a[(Math.random() * a.length) | 0];
function run(el, kind) {
  const T = EX.find((e) => e[0] == kind),
    mixK = () => rnd(EX.map((e) => e[0]).filter((x) => x != "any" && x != "pair" && pool(x).length >= 4));
  let queue = [],
    n = 0,
    right = 0,
    row = 0,
    k = kind;
  el.innerHTML = `<div class="row focus">${backBtn}<b>${T[1]}</b><div class="bar"><i id="pb" style="width:0"></i></div><span class="sm mut" id="pc"></span>${sndBtn()}</div><div class="stage" id="sg"></div>`;
  const sg = $("#sg");
  const head = () => {
    $("#pb").style.width = (n % 10) * 10 + "%";
    $("#pc").textContent = n ? (row > 2 ? row + " подряд" : right + " из " + n) : "";
  };
  // Ошибка возвращается через несколько заданий
  const mark = (i, ok) => {
    const t = today();
    n++;
    t.a++;
    if (ok) {
      t.ok++;
      right++;
      row++;
    } else {
      row = 0;
      queue.splice(Math.min(4, queue.length), 0, [k, i]);
      const r = st.rec[i.id];
      if (r) {
        r.d = Math.min(r.d, Date.now());
        r.l = (r.l || 0) + 1;
      } else st.rec[i.id] = grade(null, 0);
    }
    save();
    FX.play(ok ? "yes" : "no");
    if (n % 10 == 0) {
      $("#pb").style.width = "100%";
      if (ok) setTimeout(() => FX.play("goal"), 300);
      setTimeout(head, 700);
    } else head();
  };
  const next = () => {
    if (!queue.length)
      queue =
        kind == "any"
          ? [...Array(8)]
              .map(() => {
                const x = mixK();
                return [x, choose(x, 1)[0]];
              })
              .filter((x) => x[1])
          : choose(kind, 10).map((i) => [kind, i]);
    if (!queue.length) {
      sg.innerHTML = '<div class="mut">Для этого упражнения пока мало слов. Добавь уровень в настройках.</div>';
      return;
    }
    const q = queue.shift();
    k = q[0];
    ask1(q[1]);
  };
  const enter = () => {
    sg.classList.remove("q");
    void sg.offsetWidth;
    sg.style.animation = "";
    sg.classList.add("q");
    $$(".op,.tok .b", sg).forEach((b, x) => (b.style.animationDelay = 60 + x * 38 + "ms"));
  };
  const after = (ok, html) => {
    const wait = ok ? (html ? 1250 : 820) : k == "order" ? 4300 : 2700,
      born = Date.now();
    $("#fb").innerHTML =
      `<svg class="mk ${ok ? "g" : "r"}" viewBox="0 0 40 40" aria-hidden="true"><circle cx="20" cy="20" r="17"/><path d="${ok ? "m12.500 20.500 5.200 5.200L28 15" : "M14 14l12 12M26 14 14 26"}"/></svg><b class="vh">${ok ? "Верно" : "Неверно"}</b><div class="ft">${html || ""}</div>${ok ? "" : `<div class="cd"><i style="animation-duration:${wait}ms"></i></div>`}`;
    let gone = false;
    const on = () => {
      if (gone || Date.now() - born < 260) return;
      gone = true;
      clearTimeout(timer);
      sg.onclick = null;
      onKey = null;
      sg.classList.remove("q");
      sg.style.animation = "outL .16s cubic-bezier(.5,0,1,.6) forwards";
      timer = setTimeout(next, 160);
    };
    timer = setTimeout(on, wait);
    sg.onclick = on;
    onKey = (e) => {
      if ((e.key == "Enter" || e.key == " ") && !e.repeat) {
        e.preventDefault();
        on();
      }
    };
  };
  const options = (i, top, ans, ws, cols) => {
    const o = cols || shuf([ans, ...ws]);
    sg.innerHTML =
      top +
      `<div class="ops ${o.length == 3 ? "o3" : ""}">${o.map((t, x) => `<button class="op"><kbd>${x + 1}</kbd><span>${esc(t)}</span></button>`).join("")}</div><div class="fb" id="fb"></div>`;
    const bs = $$(".op", sg);
    let done = false;
    const hit = (x) => {
      if (done || !bs[x]) return;
      done = true;
      const ok = o[x] == ans,
        a = o.indexOf(ans);
      bs.forEach((b, y) => {
        b.style.animationDelay = "0s";
        if (y != x && y != a) b.classList.add("dim");
      });
      if (!ok) bs[x].classList.add("no");
      bs[a].classList.add("ok", "pop");
      const bl = $("#bl");
      if (bl) {
        bl.textContent = ans;
        bl.className = "fill";
      }
      mark(i, ok);
      after(
        ok,
        ok && k == "pick"
          ? ""
          : `<span class="mut"><b style="color:var(--t1);display:inline" data-copy>${esc(i.c[i.l])}</b> – ${esc(i.c.ru)}</span>`,
      );
    };
    bs.forEach((b, x) => (b.onclick = () => hit(x)));
    onKey = (e) => {
      if ("1234".includes(e.key)) hit(+e.key - 1);
    };
    enter();
  };
  function ask1(i) {
    clearTimeout(timer);
    head();
    if (k == "pair") {
      pairs(i);
      return;
    }
    const w = i.c[i.l],
      cap = `<span class="sm mut">${LN[i.l]}</span>`;
    if (k == "pick") {
      if (aloud()) say(w, i.l);
      options(
        i,
        `<div class="qh">${cap}<div class="big"><span data-copy>${esc(w)}</span></div></div>`,
        i.c.ru,
        wrongs(i, (x) => x.c.ru),
      );
    } else if (k == "hear") {
      say(w, i.l);
      options(
        i,
        `<div class="qh">${cap}<br><button class="b round" data-say="${esc(w)}" data-l="${i.l}" aria-label="Ещё раз" title="Ещё раз">${ic("spk")}</button></div>`,
        i.c.ru,
        wrongs(i, (x) => x.c.ru),
      );
    } else if (k == "art") {
      const m = /^(\S+)\s+(.*)$/.exec(w);
      options(
        i,
        `<div class="qh"><div class="big"><span class="mut" id="bl">___</span> ${esc(m[2])}</div><div class="mut">${esc(i.c.ru)}</div></div>`,
        m[1].toLowerCase(),
        [],
        ["der", "die", "das"],
      );
    } else if (k == "gap") {
      const sm = sents(i.c, i.l).filter((x) => x.s.t.length < 95 && cloze(i, x.s.t))[0],
        c = cloze(i, sm && sm.s.t),
        low = (x) => x && (noun(i.c.de) && i.l == "de" ? x : x.toLowerCase());
      options(
        i,
        `<div class="qh">${cap}<div class="mid">${esc(c.a)}<span class="mut" id="bl">_____</span>${esc(c.b)}</div></div>`,
        low(c.w),
        wrongs(i, (x) => (x.c == i.c ? low(c.w) : low(bare(parts(x.c[x.l], x.l)[0] || "", x.l)))),
      );
    } else if (k == "type") {
      sg.innerHTML = `<div class="qh"><span class="sm mut">${LN[i.l]}</span><div class="big">${esc(i.c.ru)}</div></div><input type="text" class="ans" id="an" autocomplete="off" autocapitalize="off" spellcheck="false" aria-label="Ответ" placeholder="Просто пиши"><div class="fb" id="fb"><span class="sm mut">Засчитается само. Не знаешь: Enter</span></div>`;
      const an = $("#an"),
        ps = parts(w, i.l),
        tw = S.cards.filter((c) => c.key != i.c.key && c[i.l] && c.ru == i.c.ru).flatMap((c) => parts(c[i.l], i.l)),
        soft = (x) => norm(x).replace(/[^a-z ]/g, ""),
        flat = (x) =>
          x
            .toLowerCase()
            .replace(/ä/g, "a")
            .replace(/ö/g, "o")
            .replace(/ü/g, "u")
            .replace(/ß/g, "ss")
            .replace(/[^a-z ]/g, "")
            .replace(/\s+/g, " ")
            .trim();
      let done = false;
      const same = (p, v) => soft(p) == soft(v) || flat(p) == flat(v),
        find = (v) =>
          v.trim()
            ? ps.some((p) => same(p, v))
              ? "full"
              : ps.some((p) => same(bare(p, i.l), v))
                ? "bare"
                : tw.some((p) => same(p, v) || same(bare(p, i.l), v))
                  ? "twin"
                  : ""
            : "";
      const fin = (r) => {
        if (done) return;
        done = true;
        an.readOnly = true;
        an.blur();
        const ok = !!r;
        if (ok && r != "twin") an.value = ps.find((p) => same(p, an.value) || same(bare(p, i.l), an.value)) || an.value;
        an.classList.add(ok ? "ok" : "no", ok ? "pop" : "sh");
        mark(i, ok);
        after(
          ok,
          r == "full" && ps.length == 1
            ? ""
            : `<span class="mut">${r == "twin" ? "Тоже подходит. В карточке: " : ""}<b style="display:inline;color:var(--t1)" data-copy>${esc(w)}</b></span>`,
        );
        if (aloud()) say(w, i.l);
      };
      an.oninput = () => {
        const r = find(an.value);
        if (r)
          setTimeout(
            () => {
              if (find(an.value) == r) fin(r);
            },
            r == "full" ? 90 : 650,
          );
      };
      onKey = (e) => {
        if (e.key == "Enter" && !e.repeat) {
          e.preventDefault();
          fin(find(an.value));
        }
      };
      enter();
      an.focus();
    } else if (k == "order") {
      const t = toks(i),
        bag = shuf(t.map((x, j) => ({ x, j }))),
        ans = [];
      if (bag.every((b, j) => b.x == t[j])) bag.reverse();
      sg.innerHTML = `<div class="qh">${cap}<div class="mid">${esc(w)} – <span style="font-weight:400">${esc(i.c.ru)}</span></div></div><div class="tok line" id="ln"></div><div class="tok" id="bg"></div><div class="fb" id="fb"></div>`;
      let done = false;
      // Слово перелетает на своё место
      const dr = () => {
        const old = {};
        $$("[data-j]", sg).forEach((b) => (old[b.dataset.j] = b.getBoundingClientRect()));
        const hh = (a) => a.map((b) => `<button class="b" data-j="${b.j}">${esc(b.x)}</button>`).join("");
        $("#ln").innerHTML = hh(ans);
        $("#bg").innerHTML = hh(bag.filter((b) => !ans.includes(b)));
        $$("[data-j]", sg).forEach((b) => {
          b.onclick = () => {
            if (done) return;
            const o = bag.find((q) => q.j == b.dataset.j),
              at = ans.indexOf(o);
            FX.play(at < 0 ? "place" : "lift");
            at < 0 ? ans.push(o) : ans.splice(at, 1);
            dr();
            if (ans.length == t.length) setTimeout(ck, 240);
          };
          const r = old[b.dataset.j];
          if (r) {
            b.style.animation = "none";
            const q = b.getBoundingClientRect();
            if (Math.abs(r.x - q.x) + Math.abs(r.y - q.y) > 1)
              b.animate([{ transform: `translate(${r.x - q.x}px,${r.y - q.y}px)` }, { transform: "none" }], {
                duration: 380,
                easing: "cubic-bezier(.2,1.25,.35,1)",
              });
          }
        });
      };
      const ck = () => {
        if (done || ans.length < t.length) return;
        done = true;
        const ok = ans.map((a) => a.x).join(" ") == t.join(" ");
        $$("#ln .b").forEach((b, x) => {
          setTimeout(() => b.classList.add(ok ? "ok" : "no"), ok ? x * 35 : 0);
        });
        $("#bg").style.display = "none";
        mark(i, ok);
        const full = i.l == "de" ? i.c.exDe : i.c.exEn;
        after(ok, ok ? "" : `<b data-copy>${esc(full)}</b>`);
        if (aloud()) say(full, i.l);
      };
      onKey = (e) => {
        const x = +e.key - 1;
        if (x >= 0 && x < 9) {
          const b = $$("#bg .b")[x];
          if (b) b.click();
        } else if (e.key == "Backspace" && ans.length) {
          e.preventDefault();
          $$("#ln .b").pop().click();
        }
      };
      dr();
      enter();
    }
  }
  function pairs(first) {
    const set = [first, ...queue.splice(0, 5).map((x) => x[1])],
      seen = new Set(),
      qs = [];
    for (const i of [...set, ...choose("pair", 14)]) {
      if (qs.length == 6) break;
      if (seen.has(i.c.key) || seen.has(i.c.ru)) continue;
      seen.add(i.c.key);
      seen.add(i.c.ru);
      qs.push(i);
    }
    queue = [];
    const L = shuf(qs),
      R = shuf(qs);
    let sel = null,
      left = qs.length;
    const bad = new Set();
    sg.innerHTML = `<div class="ops">${L.map((l, j) => `<button class="op" data-s="l" data-i="${qs.indexOf(l)}"><span>${esc(l.c[l.l])}</span></button><button class="op" data-s="r" data-i="${qs.indexOf(R[j])}"><span>${esc(R[j].c.ru)}</span></button>`).join("")}</div>`;
    enter();
    $$(".op", sg).forEach(
      (b) =>
        (b.onclick = () => {
          if (b.classList.contains("gone")) return;
          b.style.animationDelay = "0s";
          if (!sel || sel.dataset.s == b.dataset.s) {
            FX.play("tap");
            if (sel) sel.classList.remove("sel");
            sel = sel == b ? null : b;
            if (sel) b.classList.add("sel");
            return;
          }
          const a = sel;
          sel = null;
          a.classList.remove("sel");
          const i = qs[(a.dataset.s == "l" ? a : b).dataset.i];
          if (a.dataset.i == b.dataset.i) {
            [a, b].forEach((x) => x.classList.add("ok", "gone"));
            if (!bad.has(i)) {
              mark(i, true);
            } else FX.play("yes");
            if (!--left) {
              clearTimeout(timer);
              timer = setTimeout(() => {
                sg.classList.remove("q");
                sg.style.animation = "outL .16s forwards";
                timer = setTimeout(() => {
                  queue = [];
                  next();
                }, 170);
              }, 520);
            }
          } else {
            if (!bad.has(i)) {
              bad.add(i);
              const q = queue;
              mark(i, false);
              queue = q;
            } else FX.play("no");
            [a, b].forEach((x) => {
              x.classList.add("no");
              setTimeout(() => x.classList.remove("no"), 420);
            });
          }
        }),
    );
  }
  next();
}
