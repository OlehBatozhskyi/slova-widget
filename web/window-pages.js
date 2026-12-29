const smooth = () => {
  const f = S.fps || [],
    a = [
      ["слово", f[0]],
      ["карточки", f[1]],
      ["это окно", G.fps ? G.fps() : 0],
    ]
      .filter((x) => x[1])
      .map((x) => x[0] + " " + x[1]),
    hz = (S.hz || []).filter(Boolean);
  return (
    (hz.length ? (hz.length > 1 ? "Мониторы " : "Монитор ") + hz.join(" и ") + " Гц. " : "") +
    (a.length ? "Кадров в секунду: " + a.join(", ") : "Кадры посчитаются после первых анимаций")
  );
};
// ---- страницы ----
const NAV = [
  ["home", "Учить", "cards"],
  ["words", "Слова", "list"],
  ["set", "Настройки", "set"],
];
const depth = (p) => (p == "cards" || p == "ex" ? 1 : 0);
function go(p, ...a) {
  const from = page,
    fx = depth(p) > depth(from) ? "deep" : depth(p) < depth(from) ? "up" : "";
  page = p;
  onKey = null;
  clearTimeout(timer);
  const root = p.split(":")[0],
    tab = { cards: "home", ex: "home" }[root] || root;
  $("#nav").innerHTML = NAV.map(
    ([k, t, i]) =>
      `<button data-go="${k}" class="${k == tab ? "on" : ""}" ${k == tab ? 'aria-current="page"' : ""}>${ic(i)}<span>${t}</span></button>`,
  ).join("");
  const m = $("#main");
  m.innerHTML = `<div class="pg ${fx}"></div>`;
  m.scrollTop = 0;
  PAGES[root]($(".pg"), ...a);
}
document.addEventListener("click", (e) => {
  const b = e.target.closest("[data-go]");
  if (b) {
    FX.play("tap");
    go(b.dataset.go);
  }
});
document.addEventListener("keydown", (e) => {
  if (e.key == "Escape" && !$("#dlg").open && (page == "cards" || page == "ex")) go("home");
});
const backBtn = `<button class="b i" data-go="home" aria-label="Назад" title="Назад (Esc)">${ic("back")}</button>`;
const seg = (name, val, o) =>
  `<div class="seg" role="group" data-seg="${name}">${o.map(([k, t]) => `<button data-v="${k}" class="${k == val ? "on" : ""}" aria-pressed="${k == val}">${t}</button>`).join("")}</div>`;
const langSeg = () =>
  seg("lang", st.o.lang, [
    ["both", "Оба"],
    ["de", "Немецкий"],
    ["en", "Английский"],
  ]);
const bindSeg = (el, f) =>
  $$("[data-seg] button", el).forEach((b) => (b.onclick = () => f(b.parentNode.dataset.seg, b.dataset.v)));
const EX = [
  ["pick", "Выбери перевод", "Четыре варианта, один верный", "pick"],
  ["type", "Напиши слово", "По русскому переводу", "ex"],
  ["art", "Der, die или das", "Артикли немецких слов", "art"],
  ["pair", "Найди пары", "Соедини слова с переводом", "pair"],
  ["gap", "Вставь слово", "Пропуск в предложении", "gap"],
  ["order", "Собери предложение", "Расставь слова по порядку", "ord"],
  ["hear", "На слух", "Услышь и выбери перевод", "spk"],
  ["any", "Любое", "Случайное упражнение", "any"],
];
const pick = (k, v) => {
  S.set[k] = v;
  send({ cmd: "set", key: k, val: v });
};
const themeSeg = () =>
    seg("theme", S.set.theme || "auto", [
      ["auto", "Как в Windows"],
      ["dark", "Тёмная"],
      ["light", "Светлая"],
    ]),
  swts = () =>
    `<div class="swts" role="group" aria-label="Оттенок стекла">${Object.entries(TINTS)
      .map(
        ([k, [n, , c]]) =>
          `<button class="swt ${k == (S.set.tint || "none") ? "on" : ""}" data-tint="${k}" style="--c:${c}" title="${n}" aria-label="${n}" aria-pressed="${k == (S.set.tint || "none")}"></button>`,
      )
      .join("")}</div>`,
  themeRow = () => `<div class="set"><div>Тема</div>${themeSeg()}</div>`,
  tintRow = () =>
    `<div class="set"><div>Оттенок стекла<div class="sm mut" id="tnm">${tintOf(S.set.tint)[0]}</div></div>${swts()}</div>`;
function bindLook(el) {
  $$("[data-seg=theme] button", el).forEach(
    (b) =>
      (b.onclick = () => {
        $$("[data-seg=theme] button", el).forEach((x) => {
          x.classList.toggle("on", x == b);
          x.setAttribute("aria-pressed", x == b);
        });
        if (b.dataset.v != "auto") look(b.dataset.v == "light", S.set.tint);
        pick("theme", b.dataset.v);
      }),
  );
  $$("[data-tint]", el).forEach(
    (b) =>
      (b.onclick = () => {
        $$("[data-tint]", el).forEach((x) => {
          x.classList.toggle("on", x == b);
          x.setAttribute("aria-pressed", x == b);
        });
        const n = $("#tnm");
        if (n) n.textContent = tintOf(b.dataset.tint)[0];
        look(S.light, b.dataset.tint);
        pick("tint", b.dataset.tint);
      }),
  );
}
const PAGES = {
  // Знакомство: четыре коротких экрана, потом окно стекает в слово и подсказки ведут дальше уже на панели
  hello(el) {
    const nav = $("#nav"),
      W = [
        ["die Idee", "идея"],
        ["der Mut", "смелость"],
        ["gemütlich", "уютный"],
        ["to improve", "улучшать"],
      ];
    let n = 0,
      wi = 0;
    nav.hidden = true;
    document.body.classList.add("greet");
    send({ cmd: "hello" });
    const L = {
        A1: "с нуля",
        A2: "самое нужное",
        B1: "на каждый день",
        B2: "работа и учёба",
        C1: "свободно",
        C2: "как носитель",
      },
      cnt = () => S.cards.filter((c) => c.lvl && fits(c)).length;
    const hl = () =>
      langs().length > 1
        ? langs()
            .map((l) => `<div class="h2l"><span class="mut">${LN[l]}</span><div class="row">${lvChips(l)}</div></div>`)
            .join("")
        : `<div class="hl">${LV.map((x) => `<button class="op ${levels(langs()[0]).includes(x) ? "sel" : ""}" data-lv="${x}" data-ll="${langs()[0]}" aria-pressed="${levels(langs()[0]).includes(x)}"><span><b>${x}</b><br><span class="sm mut">${L[x]}</span></span></button>`).join("")}</div>`;
    const steps = [
      () =>
        `<div class="hw" id="hw"></div><h1>Привет! Это «Слова»</h1><p>Слово живёт на панели задач и меняется само. Ты учишь немецкий и английский между делом.</p><button class="b p xl" data-next>Начать</button>`,
      () =>
        `<h1>Что учим?</h1><p>Можно выбрать несколько уровней и поменять их позже.</p>${seg("lang", st.o.lang, [
          ["both", "Оба языка"],
          ["de", "Немецкий"],
          ["en", "Английский"],
        ])}<div id="hv">${hl()}</div><div class="mut" id="hc"></div><button class="b p xl" data-next>Дальше</button>`,
      () =>
        `<h1>Как должно выглядеть?</h1><p>Окно перекрашивается сразу, выбирай на глаз.</p>${themeSeg()}${swts()}<div class="mut" id="tnm">${tintOf(S.set.tint)[0]}</div><button class="b p xl" data-next>Дальше</button>`,
      () =>
        `<h1>Готово</h1><p>Окно сейчас уйдёт в слово на панели задач. Там я покажу три действия, это меньше минуты.</p><button class="b p xl" data-tour>Показать на деле</button><button class="b i mut" data-end>Сразу к карточкам</button>`,
    ];
    const word = () => {
        const h = $("#hw");
        if (!h) return;
        const w = W[wi++ % W.length];
        h.innerHTML = `<div class="hv"><b>${w[0]}</b><span>${w[1]}</span></div>`;
        clearTimeout(timer);
        timer = setTimeout(word, 2300);
      },
      end = (p) => {
        nav.hidden = false;
        document.body.classList.remove("greet");
        go(p);
      };
    const show = (d) => {
      clearTimeout(timer);
      el.innerHTML = `<div class="row focus">${n ? `<button class="b i" data-prev aria-label="Назад" title="Назад">${ic("back")}</button>` : "<span></span>"}<span class="grow"></span><div class="dots" aria-hidden="true">${steps.map((_, i) => `<i class="${i == n ? "on" : ""}"></i>`).join("")}</div><span class="grow"></span>${n < 3 ? '<button class="b i mut" data-end>Пропустить</button>' : "<span></span>"}</div><div class="stage hello ${d < 0 ? "bk" : ""}">${steps[n]()}</div>`;
      word();
      bindLook(el);
      const c = () => {
        const h = $("#hc");
        if (h) h.textContent = plural(cnt(), "карточка", "карточки", "карточек") + " в наборе";
      };
      c();
      $$("[data-seg=lang] button", el).forEach(
        (b) =>
          (b.onclick = () => {
            setOpt("lang", b.dataset.v);
            pick("lang", b.dataset.v);
            $$("[data-seg=lang] button", el).forEach((x) => {
              x.classList.toggle("on", x == b);
              x.setAttribute("aria-pressed", x == b);
            });
            $("#hv").innerHTML = hl();
            bl();
            c();
            FX.play("tap");
          }),
      );
      const bl = () =>
        $$("[data-lv]", el).forEach(
          (b) =>
            (b.onclick = () => {
              lvTap(b, pick);
              FX.play("place");
              c();
            }),
        );
      bl();
      const nx = $("[data-next]", el),
        pv = $("[data-prev]", el),
        tr = $("[data-tour]", el);
      if (nx)
        nx.onclick = () => {
          n++;
          FX.play("place");
          show(1);
        };
      if (pv)
        pv.onclick = () => {
          n--;
          show(-1);
        };
      if (tr)
        tr.onclick = () => {
          flush();
          send({ cmd: "tour" });
        };
      $$("[data-end]", el).forEach((b) => (b.onclick = () => end(n < 3 ? "home" : "cards")));
      onKey = (e) => {
        if (e.key == "Enter" && !e.repeat && !(e.target.closest && e.target.closest("button"))) {
          e.preventDefault();
          (nx || tr).click();
        } else if (e.key == "Escape") end("home");
      };
    };
    show(1);
  },
  home(el) {
    const c = counts(),
      t = today(),
      goal = st.o.goal,
      pr = Math.min(1, t.a / goal);
    let s = 0;
    for (let d = new Date(), first = true; ; first = false) {
      const l = st.log[day(d)];
      if (l && l.a) s++;
      else if (!first) break;
      d.setDate(d.getDate() - 1);
    }
    const wk = [...Array(7)].map((_, i) => {
        const d = new Date();
        d.setDate(d.getDate() - 6 + i);
        return [d.toLocaleDateString("ru", { weekday: "short" }), (st.log[day(d)] || {}).a || 0];
      }),
      mx = Math.max(1, ...wk.map((x) => x[1])),
      C = 2 * Math.PI * 52;
    el.innerHTML = `<div class="panel hero"><div class="ring"><svg viewBox="0 0 120 120" aria-hidden="true"><circle cx="60" cy="60" r="52"/><circle cx="60" cy="60" r="52" class="v" ${t.a ? "" : 'style="opacity:0"'} stroke-dasharray="${C}" stroke-dashoffset="${C * (1 - pr)}"/></svg><div><b>${t.a}</b><span class="sm mut">из ${goal}</span></div></div>
 <div class="grow"><div class="big">${t.a >= goal ? "Цель на сегодня взята" : "Карточки"}</div><div class="mut" id="hs" style="margin:4px 0 16px">${stock()}</div><div class="row"><button class="b p xl" data-go="cards">${t.a ? "Продолжить" : "Начать"}</button>${langSeg()}</div><button class="b i sm mut" data-go="set" style="margin:10px 0 0 -9px">Уровень: ${langs()
   .map((l) => (langs().length > 1 ? LN[l].toLowerCase() + " " : "") + levels(l).join(", "))
   .join(
     " · ",
   )}</button><button class="b i sm mut" id="tps" style="margin:10px 0 0">Темы: ${tpNames()}</button></div></div>
 <h2>Потренироваться</h2><div class="tiles">${exTiles()}</div>
 <div class="panel stat"><div><b>${s}</b><span class="sm mut">${plural(s, "день", "дня", "дней").split(" ")[1]} подряд</span></div><div><b>${t.a ? Math.round((t.ok / t.a) * 100) + "%" : "0%"}</b><span class="sm mut">верно сегодня</span></div><div><b>${c.kn}</b><span class="sm mut">выучено</span></div><div class="week" aria-label="Ответов за неделю">${wk.map(([d, v]) => `<div title="${plural(v, "ответ", "ответа", "ответов")}"><i style="height:${Math.max(4, (v / mx) * 34)}px" class="${v ? "" : "z"}"></i><span class="sm mut">${d}</span></div>`).join("")}</div></div>`;
    bindSeg(el, (k, v) => {
      if (st.o[k] == v) return;
      setOpt(k, v);
      FX.play("tap");
      $$("[data-seg=lang] button", el).forEach((b) => {
        b.classList.toggle("on", b.dataset.v == v);
        b.setAttribute("aria-pressed", b.dataset.v == v);
      });
      homeSync();
    });
    $("#tps").onclick = () => topicsDlg(null, () => go("home"));
    bindEx(el);
  },
  cards(el) {
    el.innerHTML = `<div class="row focus">${backBtn}<div class="bar"><i id="pb"></i></div><span class="sm mut" id="pc"></span><button class="b i" id="tps" title="Темы (правая кнопка по карточке)" aria-label="Темы">${ic("list")}</button>${sndBtn()}</div><div class="stage" id="sg"></div><div id="inf" class="inf"></div>`;
    const sg = $("#sg"),
      inf = $("#inf"),
      M = $("#main");
    M.onscroll = () => {
      if (M.scrollTop > 30 && inf.innerHTML) wikiLoad(inf);
    };
    const undo = [];
    let hi = " hi",
      on = null; // карточка на экране
    const topics = () => {
      if ($("#dlg").open) return;
      const c = on && on.c;
      topicsDlg(c, () => (c && picked(c) ? 0 : show()));
    };
    $("#tps").onclick = topics;
    sg.oncontextmenu = (e) => {
      e.preventDefault();
      if (!sg.firstChild.classList.contains("deck") || e.target.closest(".deck")) topics();
    };
    show();
    function show(force) {
      clearTimeout(timer);
      inf.innerHTML = "";
      M.scrollTop = 0;
      const it = force || nextItem(),
        t = today();
      on = it;
      $("#pb").style.width = Math.min(100, (t.a / st.o.goal) * 100) + "%";
      $("#pc").textContent = t.a + " из " + st.o.goal;
      if (!it) {
        sg.innerHTML = `<div class="big">Карточек нет</div><div class="mut">${tpSel().length ? "В выбранных темах нет слов твоего уровня." : "Выбери другой уровень или добавь свои слова."}</div><div class="row">${tpSel().length ? '<button class="b p" id="tp2">Выбрать темы</button>' : ""}<button class="b ${tpSel().length ? "" : "p"}" data-go="set">К уровням</button></div>`;
        if ($("#tp2")) $("#tp2").onclick = topics;
        onKey = null;
        return;
      }
      const { c, l } = it,
        o = l == "de" ? "en" : "de",
        ru = st.o.dir == "ru" || (st.o.dir == "mix" && Math.random() < 0.5),
        ex = smartEx(c, l),
        tw = twin(ex, c),
        r = st.rec[it.id];
      const hint = `<div class="hn sm${hi}"><span>← не знаю</span><span>колесо: подробнее</span><span>знаю →</span></div>`;
      hi = "";
      sg.innerHTML = `<div class="deck"><div class="pk p2"></div><div class="pk p1"></div><div class="fc"><div class="face"><span class="cap">${ru ? "Русский → " + LN[l].toLowerCase() : LN[l]}${tag(c, l)}${tpTag()}${r ? "" : " · новое"}</span>${ru ? "" : spk(c[l], l, "spk")}<div class="big"><span ${ru ? "" : `data-copy="${esc(c[l])}"`}>${esc(ru ? c.ru : c[l])}</span></div>${hint}</div>
  <div class="face back"><span class="cap">${LN[l]}${tag(c, l)}</span>${spk(c[l], l, "spk")}<div class="big"><span data-copy="${esc(c[l])}">${esc(c[l])}</span></div><div class="mid" style="font-weight:400">${esc(c.ru)}</div>${ex || c[o] ? `<div class="duo">${ex ? `<div><span class="sm mut">Пример</span><br>${exs(ex, c)}</div>` : ""}${c[o] ? `<div><span class="sm mut">${LN[o]}</span><br><b data-copy>${esc(c[o])}</b>${tw ? `<br><span class="tw">${esc(tw.t)}</span>` : ""}</div>` : ""}</div>` : ""}</div></div></div>`;
      const fc = $(".fc"),
        bk = $(".back");
      bk.inert = true;
      let busy = false,
        said = !ru;
      if (!ru && aloud()) say(c[l], l);
      inf.innerHTML = infoHTML(c, l);
      // Замершая карточка лежит ровно по пикселям, без 3D: так текст резкий
      let ft = 0;
      const flat = (on) => {
          clearTimeout(ft);
          if (!fc.isConnected || fc.classList.contains("flat") == on) return;
          fc.style.transition = "none";
          fc.classList.toggle("flat", on);
          void fc.offsetWidth;
          fc.style.transition = "";
        },
        settle = (ms) => {
          clearTimeout(ft);
          ft = setTimeout(() => flat(true), ms);
        };
      settle(420);
      const open = () => {
          inf.classList.add("in");
        },
        flip = () => {
          if (busy) return;
          flat(false);
          settle(1150);
          FX.play("flip");
          fc.classList.toggle("f");
          const f = fc.classList.contains("f");
          $(".face").inert = f;
          bk.inert = !f;
          open();
          if (!said && aloud()) {
            said = true;
            say(c[l], l);
          }
        };
      inf.classList.remove("in");
      M.onwheel = (e) => {
        if (e.deltaY > 0 && !inf.classList.contains("in")) {
          open();
          if (!fc.classList.contains("f")) flip();
        }
      };
      const go2 = (ok) => {
        if (busy) return;
        busy = true;
        flat(false);
        clearTimeout(ft);
        undo.push([it, r ? { ...r } : null, { ...today() }]);
        if (undo.length > 40) undo.shift();
        answer(it, ok);
        fc.style.setProperty("--dx", ok ? "460px" : "-460px");
        fc.style.setProperty("--dy", "20px");
        fc.style.setProperty("--r", ok ? "14deg" : "-14deg");
        fc.classList.add("out", ok ? "yes" : "nope");
        timer = setTimeout(show, 290);
      };

      let d = null;
      fc.onpointerdown = (e) => {
        if (e.button || e.target.closest("button,[data-copy],.exm")) return;
        d = { x: e.clientX, y: e.clientY, t: performance.now(), m: false };
        fc.setPointerCapture(e.pointerId);
      };
      fc.onpointermove = (e) => {
        if (!d) return;
        const x = e.clientX - d.x,
          y = e.clientY - d.y;
        if (!d.m && Math.hypot(x, y) < 6) return;
        if (!d.m) $(".hn").classList.remove("hi");
        d.m = true;
        d.dx = x;
        fc.style.transition = "transform .75s";
        fc.style.translate = `${x}px ${y * 0.4}px`;
        fc.style.rotate = x * 0.045 + "deg";
        fc.classList.toggle("yes", x > 50);
        fc.classList.toggle("nope", x < -50);
        G.kick(200);
      };
      fc.onpointerup = fc.onpointercancel = (e) => {
        if (!d) return;
        const q = d;
        d = null;
        if (!q.m) {
          if (e.type == "pointerup") flip();
          return;
        }
        const v = (Math.abs(q.dx) / (performance.now() - q.t)) * 1000;
        if (Math.abs(q.dx) > 120 || (Math.abs(q.dx) > 50 && v > 700)) {
          go2(q.dx > 0);
          return;
        }
        fc.classList.remove("yes", "nope");
        fc.style.transition =
          "translate .5s cubic-bezier(.2,1.5,.4,1),rotate .5s cubic-bezier(.2,1.5,.4,1),transform .75s";
        fc.style.translate = "0 0";
        fc.style.rotate = "0deg";
        G.kick(700);
      };
      onKey = (e) => {
        if (e.key == "ArrowLeft") go2(false);
        else if (e.key == "ArrowRight") go2(true);
        else if (e.key == " " || e.key == "Enter") {
          e.preventDefault();
          if (!e.repeat) flip();
        } else if (e.key == "Backspace" && undo.length && !busy) {
          const [u, was, day_] = undo.pop();
          if (was) st.rec[u.id] = was;
          else delete st.rec[u.id];
          st.log[day()] = day_;
          save();
          show(u);
        }
      };
    }
  },
  ex(el, kind) {
    if (kind) return run(el, kind);
    go("home");
  },
  words(el, topic = "") {
    let q = "",
      raw = "",
      f = "all",
      lf = "",
      lim = 100,
      lt = 0,
      t = topic == "+" ? "" : topic,
      gather = topic && topic != "+" && !S.cards.some((c) => tpHas(c, topic)); // набираем слова в тему
    const got = (PAGES.words.mem = PAGES.words.mem || {});
    // Слова нет в наборе: сначала своя грамматика и опечатки, потом Викисловарь. Найденное добавляется одним нажатием
    const near = () => {
      const u = new Set(),
        o = [];
      for (const k of forms().get(q) || []) u.add(k);
      const n = q.length < 4 ? 0 : q.length < 8 ? 1 : 2;
      if (!u.size && n)
        for (const c of S.cards)
          if (
            [c.de, c.en, c.ru].some((x) =>
              x
                .toLowerCase()
                .split(/[,;] ?/)
                .some((y) => lev(y.replace(/^(der|die|das|sich|to) /, ""), q, n) <= n),
            )
          )
            u.add(c.key);
      for (const k of u) {
        const c = cardOf(k);
        if (c) o.push(c);
      }
      return o.slice(0, 4);
    };
    const mini = (c, b) =>
      `<div class="w" data-k="${esc(c.key)}"><div><span data-copy>${esc(c.de)}</span></div><i></i><div><span data-copy>${esc(c.en)}</span></div><i></i><div class="mut">${esc(c.ru)}</div><div class="row" style="gap:0"><button class="b i" data-a="i" title="Всё о слове" aria-label="Всё о слове">${ic("info")}</button></div></div>`;
    const result = (r, i) =>
      `<div class="panel found" data-r="${i}"><div class="fd"><div><div class="big"><span data-copy>${esc(r.de)}</span>${r.de ? spk(r.de, "de") : ""}</div>${r.en ? `<div class="mid"><span data-copy>${esc(r.en)}</span>${spk(r.en, "en")}</div>` : ""}<div class="mid fr">${esc(r.ru)}</div></div><div class="fb2">${S.cards.some((c) => (r.de && c.de == r.de) || (!r.de && c.en == r.en)) ? '<span class="mut">Уже в списке</span>' : `<button class="b p" data-add="${i}">Добавить</button><button class="b i" data-ed="${i}" title="Изменить перед добавлением" aria-label="Изменить перед добавлением">${ic("pen")}</button>`}</div></div>${r.exDe ? `<div class="fx">${exm(r.exDe, "")}</div>` : ""}<div class="sm mut">${r.from == "form" ? `«${esc(raw)}» – форма этого слова. ` : ""}${r.src == "wiki" ? "Из Викисловаря" : r.src == "mix" ? "Викисловарь, часть перевода машинная" : "Машинный перевод, проверь"}</div></div>`;
    function online(big) {
      clearTimeout(lt);
      const w = raw,
        k = q,
        box = $("#ls"),
        nr = near(),
        head =
          nr.length && !big
            ? `<div class="sm mut" style="margin:0 0 8px 2px">${forms().has(q) ? "Это форма слова" : "Похоже на"}</div><div class="panel list" style="margin-bottom:16px">${nr.map(mini).join("")}</div>`
            : "";
      const wire = () =>
        $$("[data-a=i]", box).forEach((b) => (b.onclick = () => about(cardOf(b.closest(".w").dataset.k))));
      const put = (h) => {
        if (q != k) return;
        box.innerHTML = head + h;
        wire();
      };
      if (k.length < 2) {
        put('<div class="panel mut" style="padding:28px;text-align:center">Напиши слово целиком</div>');
        return;
      }
      if (got[k]) {
        const g = got[k];
        if (g.err) {
          put(
            `<div class="panel mut" style="padding:26px;text-align:center">Словарь сейчас недоступен. Проверь интернет.<br><button class="b" id="rt" style="margin-top:12px">Ещё раз</button></div>`,
          );
          const b = $("#rt");
          if (b)
            b.onclick = () => {
              delete got[k];
              online(big);
            };
          return;
        }
        if (!g.a.length) {
          put(
            `<div class="panel mut" style="padding:26px;text-align:center">«${esc(w)}» нет и в словаре.${g.alt && g.alt.length ? `<br><button class="b" id="al" style="margin-top:12px">Искать «${esc(g.alt[0])}»</button>` : ""}</div>`,
          );
          const b = $("#al");
          if (b)
            b.onclick = () => {
              $("#q").value = g.alt[0];
              $("#q").oninput({ target: $("#q") });
            };
          return;
        }
        put(g.a.map(result).join("") + `<div id="fw" class="inf in"></div>`);
        const add = (i) => {
          const r = g.a[i];
          flush();
          FX.play("yes");
          send({ cmd: "card", old: "", de: r.de, en: r.en, ru: r.ru, exDe: r.exDe, exEn: "", topic: t });
        };
        $$("[data-add]", box).forEach((b) => (b.onclick = () => add(+b.dataset.add)));
        $$("[data-ed]", box).forEach((b) => (b.onclick = () => edit(g.a[+b.dataset.ed], true, t)));
        const r = g.a.find((x) => x.de && x.src != "machine"),
          fw = $("#fw");
        if (r && fw) {
          fw.innerHTML = `<div data-wiki="${esc(bareW(r.de))}" data-own="1"></div>`;
          wikiLoad(fw);
        }
        return;
      }
      put(`<div class="panel seek"><i></i><span class="mut">Ищу «${esc(w)}» в словаре</span></div>`);
      lt = setTimeout(
        () => {
          if (q == k && !got[k]) send({ cmd: "lookup", word: w });
        },
        big ? 0 : 520,
      );
    }
    PAGES.words.found = (m) => {
      const k = m.word.toLowerCase();
      got[k] = m.err ? { err: 1 } : { a: m.a || [], alt: m.alt };
      if (page == "words" && q == k)
        online($("#on") == null && S.cards.some((c) => (c.de + " " + c.en + " " + c.ru).toLowerCase().includes(q)));
    };
    el.innerHTML = `<div class="row"><h1 class="grow">Слова</h1><button class="b" id="imp">Импорт</button><button class="b p" id="add">Добавить слово</button></div><div class="row" style="margin-bottom:12px"><input type="search" id="q" class="grow" placeholder="Любое слово: немецкое, английское, русское" aria-label="Поиск"><select id="f" aria-label="Фильтр"><option value="all">Все</option><option value="own">Мои</option><option value="act">Учу сейчас</option><option value="kn">Знаю</option><option value="e">Выражения</option><option value="f">Словообразование</option></select><select id="lf" aria-label="Уровень"><option value="">Все уровни</option>${LV.map((x) => `<option>${x}</option>`).join("")}</select><select id="tf" aria-label="Тема"></select></div><div id="tb"></div><div id="ls"></div>`;
    const topicList = () => {
      $("#tf").innerHTML = `<option value="">Все темы</option>${tpOpts(t)}<option value="+">Новая тема…</option>`;
      $("#tf").value = t;
    };
    const fresh = () =>
      askText("Новая тема", "", "Создать", (name) => {
        t = tpDo("new", "", { name });
        gather = true;
        lim = 100;
        topicList();
        draw();
        $("#q").focus();
      });
    // Строка выбранной темы: сколько в ней слов, показывать ли только её, набор слов
    const bar = (found) => {
      const o = (S.topics || []).find((x) => x.id == t);
      if (!o) {
        t = "";
        gather = false;
        $("#tb").innerHTML = "";
        return;
      }
      const n = S.cards.filter((c) => tpHas(c, t)).length,
        only = tpSel().includes(t),
        add = gather ? found.filter((c) => !tpHas(c, t)) : [],
        some = q || lf || f != "all";
      $("#tb").innerHTML =
        `<div class="panel tbar"><div class="grow"><b>${esc(o.name)}</b><div class="sm mut">${gather ? "Нажимай на слова ниже, чтобы положить их в тему или убрать. " : ""}В теме ${tpWord(n)}</div></div>${
          gather
            ? `${some && add.length && add.length <= 400 ? `<button class="b" data-t="all">Добавить найденные: ${add.length}</button>` : ""}<button class="b p" data-t="done">Готово</button>`
            : `<button class="b ${only ? "p" : ""}" data-t="only" aria-pressed="${only}">${only ? "Показывается" : "Показывать эту тему"}</button><button class="b" data-t="get">Набрать слова</button>${o.own ? `<button class="b i" data-t="ren" title="Переименовать" aria-label="Переименовать тему">${ic("pen")}</button><button class="b i" data-t="del" title="Удалить тему" aria-label="Удалить тему">${ic("del")}</button>` : ""}`
        }</div>`;
      const act = {
        all() {
          tpDo("add", t, { keys: add.map((c) => c.key) });
          toast("Добавлено: " + tpWord(add.length));
          draw();
        },
        done() {
          gather = false;
          q = raw = $("#q").value = "";
          f = $("#f").value = "all";
          lf = $("#lf").value = "";
          draw();
        },
        get() {
          gather = true;
          draw();
          $("#q").focus();
        },
        only() {
          tpSet(only ? tpSel().filter((x) => x != t) : [...tpSel(), t]);
          draw();
        },
        ren: () =>
          askText("Название темы", o.name, "Сохранить", (name) => {
            tpDo("ren", t, { name });
            topicList();
            draw();
          }),
        del: () =>
          ask("Удалить тему?", `«${o.name}». Сами слова останутся.`, "Удалить", () => {
            tpDo("del", t);
            t = "";
            topicList();
            draw();
          }),
      };
      $$("[data-t]", $("#tb")).forEach((b) => (b.onclick = () => (FX.play("tap"), act[b.dataset.t]())));
    };
    const draw = () => {
      const a = S.cards.filter(
        (c) =>
          (f == "all" ||
            (f == "own" && c.own) ||
            (f == "act" && c.active && !c.known) ||
            (f == "kn" && c.known) ||
            ("ef".includes(f) && c.kind == f)) &&
          (!lf || c.lvl == lf) &&
          (!t || gather || tpHas(c, t)) &&
          (!q || (c.de + " " + c.en + " " + c.ru).toLowerCase().includes(q)),
      );
      bar(a);
      $("#ls").innerHTML =
        `<div class="sm mut" style="margin:0 0 8px 2px">${plural(a.length, "слово", "слова", "слов")}</div>` +
        (a.length
          ? `<div class="panel list">${a
              .slice(0, lim)
              .map(
                (c) =>
                  `<div class="w" data-k="${esc(c.key)}"><div><span data-copy>${esc(c.de)}</span></div><i></i><div><span data-copy>${esc(c.en)}</span></div><i></i><div class="mut">${esc(c.ru)}${c.lvl ? ` <span class="lvl">${c.lvl}</span>` : ""}${c.known ? ' <span class="sm" style="color:var(--good)">знаю</span>' : ""}</div><div class="row" style="gap:0;flex-wrap:nowrap">${gather ? `<button class="tpc" data-g aria-pressed="${tpHas(c, t)}">${tpHas(c, t) ? "В теме" : "Добавить"}</button>` : `<button class="b i" data-a="i" title="Всё о слове" aria-label="Всё о слове">${ic("info")}</button><button class="b i" data-a="e" title="Изменить" aria-label="Изменить">${ic("pen")}</button><button class="b i" data-a="d" title="Удалить" aria-label="Удалить">${ic("del")}</button>`}</div></div>`,
              )
              .join(
                "",
              )}</div>${a.length > lim ? '<button class="b" id="mr" style="margin-top:10px">Показать ещё</button>' : ""}`
          : `<div class="panel mut" style="padding:28px;text-align:center">${t && !q ? "В этой теме пока нет слов. Нажми «Набрать слова»." : "Ничего не нашлось."}</div>`);
      if (q && !a.length) online();
      else if (
        q.length > 2 &&
        !a.some((c) =>
          [c.de, c.en, c.ru].some((x) =>
            x
              .toLowerCase()
              .split(/[,;] ?/)
              .some((y) => y == q || y.replace(/^(der|die|das|sich|to) /, "") == q),
          ),
        )
      ) {
        $("#ls").insertAdjacentHTML(
          "beforeend",
          `<button class="b" id="on" style="margin-top:12px">Найти «${esc(raw)}» в словаре</button>`,
        );
        $("#on").onclick = () => {
          online(true);
        };
      }
      const m = $("#mr");
      if (m)
        m.onclick = () => {
          lim += 200;
          draw();
        };
      if (gather)
        $$("#ls .list .w").forEach((w) => {
          w.classList.add("pickw");
          w.onclick = () => {
            const c = cardOf(w.dataset.k),
              h = !tpHas(c, t),
              b = $("[data-g]", w);
            tpDo(h ? "add" : "rem", t, { keys: [c.key] });
            FX.play("place");
            b.setAttribute("aria-pressed", h);
            b.textContent = h ? "В теме" : "Добавить";
            bar(a);
          };
        });
      $$("[data-a]", el).forEach(
        (b) =>
          (b.onclick = () => {
            const c = S.cards.find((x) => x.key == b.closest(".w").dataset.k);
            b.dataset.a == "e" ? edit(c) : b.dataset.a == "i" ? about(c) : del(c);
          }),
      );
    };
    $("#q").oninput = (e) => {
      raw = e.target.value.trim();
      q = raw.toLowerCase();
      lim = 100;
      clearTimeout(lt);
      draw();
    };
    $("#f").onchange = (e) => {
      f = e.target.value;
      lim = 100;
      draw();
    };
    $("#lf").onchange = (e) => {
      lf = e.target.value;
      lim = 100;
      draw();
    };
    $("#tf").onchange = (e) => {
      if (e.target.value == "+") {
        e.target.value = t;
        fresh();
        return;
      }
      t = e.target.value;
      gather = false;
      lim = 100;
      draw();
    };
    $("#add").onclick = () => edit(null, false, t);
    $("#imp").onclick = () => importer(t);
    PAGES.words.draw = draw;
    topicList();
    draw();
    if (topic == "+") fresh();
  },
  set(el) {
    const g = (k, d) => S.set[k] ?? d,
      row = (t, d, c) => `<label class="set"><div>${t}${d ? `<div class="sm mut">${d}</div>` : ""}</div>${c}</label>`,
      sw = (t, d, k, on) =>
        row(t, d, `<input type="checkbox" role="switch" class="tg" data-sw="${esc(k)}" ${on ? "checked" : ""}>`),
      sl = (t, d, k, v, o) =>
        row(
          t,
          d,
          `<select data-sl="${esc(k)}">${o.map(([a, b]) => `<option value="${a}" ${a == v ? "selected" : ""}>${b}</option>`).join("")}</select>`,
        ),
      grp = (t, b) => `<h2>${t}</h2><div class="panel grp">${b}</div>`;
    const lv = () =>
        ["de", "en"]
          .map(
            (l) =>
              `<div class="set lv"><div>${LN[l]}<div class="sm mut" id="lc_${l}"></div></div><div class="row">${lvChips(l)}</div></div>`,
          )
          .join(""),
      put = (k, v) => {
        S.set[k] = v;
        send({ cmd: "set", key: k, val: v });
        lc();
      },
      lc = () =>
        ["de", "en"].forEach((l) => {
          $("#lc_" + l).textContent = plural(
            S.cards.filter((c) => c.lvl && c[l] && fits(c, l)).length,
            "карточка",
            "карточки",
            "карточек",
          );
        });
    el.innerHTML =
      grp("Оформление", themeRow() + tintRow()) +
      grp(
        "Что учить",
        lv() +
          `<div class="set"><div>Темы<div class="sm mut" id="tpn">${tpNames()}</div></div><button class="b" id="tps">Выбрать</button></div>` +
          [
            ["w", "Слова", ""],
            ["e", "Выражения", "Идиомы и устойчивые сочетания"],
            ["f", "Словообразование", "Приставки, суффиксы, сложные слова"],
          ]
            .map(([k, a, b]) =>
              row(
                a,
                b,
                `<input type="checkbox" role="switch" class="tg" data-kd="${k}" ${kinds().includes(k) ? "checked" : ""}>`,
              ),
            )
            .join(""),
      ) +
      grp(
        "Карточки",
        sl("Показывать сначала", "", "*dir", st.o.dir, [
          ["word", "Слово"],
          ["ru", "Русский перевод"],
          ["mix", "Вперемешку"],
        ]) +
          sl(
            "Цель на день",
            "Кольцо на главной. Карточки после неё не кончаются",
            "*goal",
            st.o.goal,
            [10, 20, 30, 50, 100, 200].map((x) => [x, plural(x, "ответ", "ответа", "ответов")]),
          ) +
          sw("Стекло под курсором", "Подсвечивается и преломляется там, где мышь", "*lens", st.o.lens !== false) +
          sw("Голос", "Произносить слова голосом Windows", "*say", aloud()) +
          `<div class="set"><div>Громкость голоса</div>${mxIn("vv", "Громкость голоса")}</div>` +
          sw("Звуки", "Мягкий тон на ответ", "*fx", st.o.fx !== false && !st.o.q) +
          `<div class="set"><div>Громкость звуков</div>${mxIn("vf", "Громкость звуков")}</div>`,
      ) +
      grp(
        "Слово на панели задач",
        sl("Вид", "", "style", g("style", "two"), [
          ["two", "Пример и перевод"],
          ["full", "Примеры на двух языках"],
          ["words", "Только слова"],
        ]) +
          sl("Языки", "", "lang", g("lang", "both"), [
            ["both", "Немецкий и английский"],
            ["de", "Только немецкий"],
            ["en", "Только английский"],
          ]) +
          sl("Русский перевод", "", "mode", g("mode", "now"), [
            ["now", "Виден сразу"],
            ["hover", "При наведении мыши"],
          ]) +
          sl("Менять слово", "", "interval", g("interval", "60"), [
            ["15", "Каждые 15 секунд"],
            ["30", "Каждые 30 секунд"],
            ["60", "Каждую минуту"],
            ["120", "Каждые 2 минуты"],
            ["300", "Каждые 5 минут"],
          ]) +
          sw("Показывать пример", "", "example", g("example", "1") == "1") +
          sw("Подсказка при наведении", "Перевод и примеры над словом", "tip", g("tip", "1") == "1") +
          sw("Сдвигать слово", "На несколько точек вокруг своего места, бережёт OLED", "drift", g("drift", "0") == "1"),
      ) +
      grp(
        "Экраны",
        S.mons
          .map(
            (m) =>
              sw(esc(m.name), "", "mon:" + m.id, m.on) +
              sl("Где стоит слово", "Или перетащи его мышью по панели", "pos:" + m.id, m.pos, [
                ["R", "Справа от значков"],
                ["L", "Слева от «Пуска»"],
                ...(m.pos == "F" ? [["F", "Там, куда перетащил"]] : []),
              ]) +
              `<div class="set lv"><div>Датчики<div class="sm mut">Стоят напротив слова</div></div><div class="row">${SENS.map(
                ([k, t]) => {
                  const on = (m.sens || "").split(",").includes(k);
                  return `<button class="b ${on ? "p" : ""}" data-sn="${k}" data-m="${esc(m.id)}" aria-pressed="${on}">${t}</button>`;
                },
              ).join("")}</div></div>`,
          )
          .join("") +
          `<div class="set"><div>Подробности датчиков<div class="sm mut">Нажми на них на панели. Температуру процессора Windows сама не отдаёт: для неё должна быть запущена HWiNFO, MSI Afterburner, Core Temp или LibreHardwareMonitor</div></div></div>` +
          `<div class="set row"><span>Плавность<br><span class="sm mut">${smooth()}</span></span></div>`,
      ) +
      grp(
        "Программа",
        sw("Запускать вместе с Windows", "", "autostart", S.autostart) +
          sw("Обновляться автоматически", "Версия " + esc(S.version), "autoupdate", g("autoupdate", "1") == "1") +
          `<div class="set row"><button class="b" id="up">Проверить обновления</button><button class="b" id="ln">Ярлык на рабочий стол</button><button class="b" id="hi">Показать знакомство</button><button class="b" id="fo">Папка с данными</button><button class="b" id="rs">Начать всё заново</button></div>`,
      );
    $$("[data-sw],[data-sl]", el).forEach(
      (i) =>
        (i.onchange = () => {
          const k = i.dataset.sw || i.dataset.sl,
            v = i.type == "checkbox" ? (i.checked ? "1" : "0") : i.value;
          if ((k == "*say" || k == "*fx") && i.checked && st.o.q) {
            st.o.q = false;
            st.o.say = st.o.fx = false;
          }
          if (k[0] == "*") {
            setOpt(k.slice(1), i.type == "checkbox" ? i.checked : k == "*goal" ? +v : v);
            mixSync();
            return;
          }
          S.set[k] = v;
          if (k == "autostart") S.autostart = i.checked;
          const m = S.mons.find((m) => "mon:" + m.id == k || "pos:" + m.id == k);
          if (m) {
            if (k[0] == "m") m.on = i.checked;
            else m.pos = v;
          }
          send({ cmd: "set", key: k, val: v });
        }),
    );
    lc();
    $$("[data-lv]", el).forEach((b) => (b.onclick = () => lvTap(b, put)));
    $$("[data-sn]", el).forEach(
      (b) =>
        (b.onclick = () => {
          const m = S.mons.find((m) => m.id == b.dataset.m),
            a = (m.sens || "").split(",").filter(Boolean),
            k = b.dataset.sn,
            n = a.includes(k) ? a.filter((x) => x != k) : [...a, k];
          m.sens = SENS.map((x) => x[0])
            .filter((x) => n.includes(x))
            .join(",");
          b.classList.toggle("p", n.includes(k));
          b.setAttribute("aria-pressed", n.includes(k));
          FX.play("place");
          send({ cmd: "set", key: "sens:" + m.id, val: m.sens });
        }),
    );
    $$("[data-kd]", el).forEach(
      (i) =>
        (i.onchange = () => {
          const n = $$("[data-kd]", el)
            .filter((x) => x.checked)
            .map((x) => x.dataset.kd);
          if (!n.length) {
            i.checked = true;
            toast("Нужен хотя бы один вид");
            return;
          }
          put("kinds", n.join(","));
        }),
    );
    bindLook(el);
    $("#tps").onclick = () => topicsDlg(null, () => ($("#tpn").textContent = tpNames(true)));
    $("#hi").onclick = () => go("hello");
    $("#ln").onclick = () => send({ cmd: "shortcut" });
    $("#up").onclick = () => send({ cmd: "update" });
    $("#fo").onclick = () => send({ cmd: "folder" });
    $("#rs").onclick = () =>
      ask(
        "Начать всё заново?",
        "Сотрутся отметки «знаю», интервалы карточек и статистика. Сами слова останутся.",
        "Сбросить",
        () => {
          st.rec = {};
          st.log = {};
          flush();
          send({ cmd: "reset" });
          toast("Прогресс сброшен");
        },
      );
  },
};
const stock = () => {
  const c = counts();
  return [c.due ? "повторить " + c.due : "", "новых в запасе " + c.nw].filter(Boolean).join(", ");
};
// Главная обновляется на месте: меняются цифры и доступность упражнений, сама страница не появляется заново
function homeSync() {
  const h = $("#hs"),
    t = stock();
  if (h && h.textContent != t) {
    h.animate([{ opacity: 1 }, { opacity: 0, transform: "translateY(-4px)" }], {
      duration: 110,
      easing: "ease-in",
    }).onfinish = () => {
      h.textContent = t;
      h.animate(
        [
          { opacity: 0, transform: "translateY(5px)" },
          { opacity: 1, transform: "none" },
        ],
        { duration: 240, easing: "cubic-bezier(.2,1,.3,1)" },
      );
    };
  }
  $$(".tile[data-ex]").forEach((b) => (b.disabled = pool(b.dataset.ex).length < (b.dataset.ex == "pair" ? 6 : 4)));
}
function exTiles() {
  return EX.map(
    ([k, t, d, i]) =>
      `<button class="tile" title="${d}" data-ex="${k}" ${pool(k).length < (k == "pair" ? 6 : 4) ? "disabled" : ""}>${ic(i)}<b>${t}</b></button>`,
  ).join("");
}
function bindEx(el) {
  $$("[data-ex]", el).forEach(
    (b) =>
      (b.onclick = () => {
        const k = b.dataset.ex;
        go("ex", k);
      }),
  );
}
