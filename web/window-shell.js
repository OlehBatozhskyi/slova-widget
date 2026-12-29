// ---- окна ----
function shutDlg() {
  const D = $("#dlg");
  if (!D.open || D.classList.contains("bye")) return;
  D.classList.add("bye");
  if (D.classList.contains("imp")) send({ cmd: "clip", on: false });
  setTimeout(() => {
    D.classList.remove("bye", "imp");
    D.close();
  }, 170);
}
$("#dlg").addEventListener("cancel", (e) => {
  e.preventDefault();
  shutDlg();
});
$("#dlg").addEventListener("pointerdown", (e) => {
  // Импорт щелчком мимо не закрывается: именно так в окно возвращаются из чата
  if (e.target == e.currentTarget && !e.target.classList.contains("imp")) {
    const r = e.target.getBoundingClientRect();
    if (e.clientX < r.left || e.clientX > r.right || e.clientY < r.top || e.clientY > r.bottom) shutDlg();
  }
});
function ask(t, d, b, f) {
  const D = $("#dlg");
  D.innerHTML = `<h3>${esc(t)}</h3><p class="mut">${esc(d)}</p><div class="row" style="justify-content:flex-end;margin-top:18px"><button class="b" id="n">Отмена</button><button class="b p" id="y">${esc(b)}</button></div>`;
  $("#n", D).onclick = () => shutDlg();
  $("#y", D).onclick = () => {
    shutDlg();
    f();
  };
  D.showModal();
}
// Одно поле: название темы
function askText(t, val, b, f) {
  const D = $("#dlg");
  D.innerHTML = `<h3>${esc(t)}</h3><label><input type="text" id="tx" maxlength="40" spellcheck="false" autocomplete="off" value="${esc(val)}"></label><div class="row" style="justify-content:flex-end;margin-top:18px"><button class="b" id="n">Отмена</button><button class="b p" id="y">${esc(b)}</button></div>`;
  const i = $("#tx", D),
    ok = () => {
      if (!i.value.trim()) return i.focus();
      shutDlg();
      f(i.value.trim());
    };
  $("#n", D).onclick = () => shutDlg();
  $("#y", D).onclick = ok;
  i.onkeydown = (e) => {
    if (e.key == "Enter") {
      e.preventDefault();
      ok();
    }
  };
  D.showModal();
  i.select();
}
// Какие темы показывать. c: карточка на экране, done вызывается, если выбор поменялся
function topicsDlg(c, done) {
  const D = $("#dlg"),
    was = JSON.stringify([S.set.topics || "", c && c.tx]);
  D.classList.add("tpd");
  const fill = () => {
    const o = $(".bd", D),
      y = o ? o.scrollTop : 0;
    D.innerHTML = `<h3>Какие слова показывать</h3><div class="inf in ab bd">${tpHTML(c)}</div><div class="row" style="margin-top:14px"><button class="b" id="tm">Набрать слова в тему</button><span class="grow"></span><button class="b p" id="n">Готово</button></div>`;
    $(".bd", D).scrollTop = y;
    $("#n", D).onclick = () => shutDlg();
    $("#tm", D).onclick = () => {
      done = null;
      shutDlg();
      const a = tpOwn();
      go("words", tpSel().find((id) => a.some((t) => t.id == id)) || (a[0] ? a[0].id : "+"));
    };
    tpBind(D, c, fill);
  };
  fill();
  D.addEventListener(
    "close",
    () => {
      D.classList.remove("tpd");
      if (done && was != JSON.stringify([S.set.topics || "", c && c.tx])) done();
    },
    { once: true },
  );
  D.showModal();
}
function about(c) {
  const D = $("#dlg");
  D.innerHTML = `<h3>${[c.de, c.en]
    .filter(Boolean)
    .map((x) => `<span data-copy>${esc(x)}</span>`)
    .join(
      " | ",
    )}</h3><p class="mut" style="margin:0 0 8px">${esc(c.ru)}</p><div class="inf in ab">${infoHTML(c)}</div><div class="row" style="justify-content:flex-end;margin-top:14px"><button class="b p" id="n">Закрыть</button></div>`;
  $("#n", D).onclick = () => shutDlg();
  D.showModal();
  wikiLoad(D);
}
function del(c) {
  ask("Удалить слово?", [c.de, c.en, c.ru].filter(Boolean).join(" | "), "Удалить", () => {
    for (const l of ["de", "en"]) delete st.rec[c.key + "#" + l];
    flush();
    send({ cmd: "card", old: c.key, del: true });
  });
}
// Какие формы слов встречаются в предложениях: erwägt, Anträge, räumte
let FM = null;
const forms = () => {
  if (FM) return FM;
  FM = new Map();
  for (const s of SN) {
    const T = s.t.match(/[\p{L}]+(?:['’-][\p{L}]+)*/gu) || [];
    for (const k in s.w) {
      if (k.startsWith("-") || /^[a-zäöü]+-\|/.test(k) || (k.includes(" ") && s.w[k].length > 1)) continue;
      for (const n of s.w[k]) {
        const w = (T[n] || "").toLowerCase();
        if (w.length < 4) continue;
        if (!FM.has(w)) FM.set(w, new Set());
        FM.get(w).add(k);
      }
    }
  }
  return FM;
};
// Сколько букв отличается; дальше n не считаем
function lev(a, b, n) {
  if (Math.abs(a.length - b.length) > n) return 99;
  let p = [...Array(b.length + 1).keys()];
  for (let i = 1; i <= a.length; i++) {
    const c = [i];
    let m = i;
    for (let j = 1; j <= b.length; j++) {
      c[j] = Math.min(p[j] + 1, c[j - 1] + 1, p[j - 1] + (a[i - 1] != b[j - 1]));
      m = Math.min(m, c[j]);
    }
    if (m > n) return 99;
    p = c;
  }
  return p[b.length];
}
function edit(c, fresh, topic) {
  const D = $("#dlg"),
    F = [
      ["de", "Немецкий (с артиклем)"],
      ["en", "Английский"],
      ["ru", "Русский"],
      ["exDe", "Пример на немецком"],
      ["exEn", "Пример на английском"],
    ];
  D.innerHTML = `<h3>${c && !fresh ? "Изменить слово" : "Добавить слово"}</h3>${F.map(([k, t]) => `<label>${t}<input type="text" id="f_${k}" value="${esc(c ? c[k] : "")}" spellcheck="false"></label>`).join("")}<p class="mut sm" id="inf">Заполни одно поле и нажми «Перевести»: остальные придут из интернета (MyMemory). Проверь их перед сохранением.</p><div class="row"><button class="b" id="tr">Перевести</button><span class="grow"></span><button class="b" id="n">Отмена</button><button class="b p" id="y">Сохранить</button></div>`;
  const v = (k) => $("#f_" + k).value.trim();
  $("#n", D).onclick = () => shutDlg();
  $("#tr").onclick = () => {
    const from = ["de", "en", "ru"].find(v),
      need = ["de", "en", "ru"].filter((k) => !v(k));
    if (!from) {
      $("#inf").textContent = "Сначала впиши слово в одно из трёх полей.";
      return;
    }
    if (!need.length) return;
    $("#tr").disabled = true;
    $("#inf").textContent = "Ищу перевод…";
    send({ cmd: "translate", word: v(from), from, need: need.join(",") });
  };
  $("#y", D).onclick = () => {
    if (!v("de") && !v("en")) {
      $("#inf").textContent = "Нужно немецкое или английское слово.";
      return;
    }
    const o = { cmd: "card", old: c && !fresh ? c.key : "", topic: topic || "" };
    F.forEach(([k]) => (o[k] = v(k)));
    flush();
    shutDlg();
    send(o);
  };
  D.showModal();
}

document.addEventListener("keydown", (e) => {
  if ($("#dlg").open) return;
  if (e.target.matches("input[type=search],select")) return;
  if ((e.key == "Enter" || e.key == " ") && e.target.closest && e.target.closest("nav,.seg")) return;
  if (onKey) onKey(e);
});
// Тема и оттенок: меняются сразу, стекло плавно перекрашивается
function look(light, tint) {
  S.light = light;
  const t = tintOf(tint)[1],
    b = light ? [32, 36, 44] : [238, 242, 248],
    k = t[3] * (light ? 0.7 : 0.42),
    ac =
      "#" +
      b
        .map((v, i) =>
          Math.round(v + (t[i] * 255 * (light ? 0.62 : 1) - v) * k)
            .toString(16)
            .padStart(2, "0"),
        )
        .join("");
  for (const e of [document.documentElement, document.body]) e.classList.toggle("light", !!light);
  document.documentElement.style.setProperty("--ac", ac);
  document.documentElement.style.setProperty("--on", light ? "#fff" : "#14161a");
  G.accent && G.accent(ac);
  G.tone && G.tone(t);
}
function recv(m) {
  if (m.t == "reload") st = undefined;
  else if (m.t == "wall") G.wall(m);
  else if (m.t == "pos") G.pos(m);
  else if (m.t == "win") G.kick(500);
  else if (m.t == "clip") clipGot(m.text);
  else if (m.t == "added") addedGot(m.n, m.full, m.topic);
  else if (m.t == "wiki") wikiGot(m);
  else if (m.t == "trex") exGot(m);
  else if (m.t == "look") {
    if (PAGES.words.found) PAGES.words.found(m);
  } else if (m.t == "theme") {
    S.light = m.light;
    if (st) look(m.light, S.set.tint);
  } else if (m.t == "in") {
    document.body.classList.remove("wait");
    document.body.classList.add("arrive");
    G.kick(900);
    setTimeout(() => {
      const p = $(".pg");
      if (p && document.body.classList.contains("arrive")) p.style.animation = "none";
      document.body.classList.remove("arrive");
    }, 900);
  } else if (m.t == "state") {
    const first = !st;
    S = m;
    if (first) {
      if (m.grow) document.body.classList.add("wait");
      st = m.study || {};
      st.rec = st.rec || {};
      st.log = st.log || {};
      st.o = setup(st.o);
    }
    look(m.light, S.set.tint);
    movedRec(m.moved);
    if (first) go(m.hello ? "hello" : "home");
    else if (page == "words" && PAGES.words.draw) PAGES.words.draw();
    else if (page == "set" || page == "home") {
      const y = $("#main").scrollTop,
        b = document.body.classList.contains("wait");
      go(page);
      if (!b) $(".pg").style.animation = "none";
      $("#main").scrollTop = y;
    }
  } else if (m.t == "toast") toast(m.text);
  else if (m.t == "tr" && $("#dlg").open && $("#tr")) {
    $("#tr").disabled = false;
    for (const k of ["de", "en", "ru"]) if (m[k] && !$("#f_" + k).value.trim()) $("#f_" + k).value = m[k];
    $("#inf").textContent = m.err
      ? "Перевод не получен: " + m.err
      : "Готово. Проверь перевод и артикль, потом сохрани.";
  }
}
if (wv) wv.addEventListener("message", (e) => recv(e.data));
if (window.speechSynthesis)
  speechSynthesis.onvoiceschanged = () => {
    if (st && page == "home") homeSync();
  };
send({ cmd: "ready" });
