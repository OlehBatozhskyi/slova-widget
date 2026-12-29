// ---- окно импорта ----
let imp = null;
function importer(topic) {
  const D = $("#dlg");
  imp = { cards: [], off: new Set(), sent: "" };
  D.classList.add("imp");
  D.innerHTML = `<h3>Импорт слов</h3>
<label>1. Впиши слова или тему<textarea id="iw" rows="3" spellcheck="false" placeholder="Baustelle, umziehen, though&#10;или: 30 слов про работу в офисе"></textarea></label>
<div class="row"><button class="b p" id="ig">Скопировать и открыть ChatGPT</button><button class="b" id="ic">Только скопировать</button></div>
<label>2. Вставь сюда ответ<textarea id="ia" rows="4" spellcheck="false" placeholder="Скопируй ответ и вернись сюда: он вставится сам"></textarea></label>
<label>3. В какую тему положить<select id="it"><option value="">Без темы</option>${tpOpts(topic)}<option value="+">Новая тема…</option></select><input type="text" id="itn" maxlength="40" spellcheck="false" placeholder="Название новой темы" hidden></label>
<div id="ip" class="sm mut" aria-live="polite">Подойдёт любой чат: ChatGPT, Claude, Gemini.</div>
<div class="row" style="margin-top:14px"><button class="b" id="if">Файл из Anki</button><span class="grow"></span><button class="b" id="n">Отмена</button><button class="b p" id="y" disabled>Добавить</button></div>`;
  const copy = () => {
    const w = $("#iw").value.trim();
    if (!w) {
      $("#iw").focus();
      toast("Сначала впиши слова или тему");
      return false;
    }
    imp.sent = importPrompt(w);
    send({ cmd: "copy", text: imp.sent });
    return true;
  };
  $("#ig").onclick = () => {
    if (!copy()) return;
    toast("Промпт скопирован: вставь его в чат, Ctrl+V");
    setTimeout(() => send({ cmd: "chat" }), 500);
  };
  $("#ic").onclick = () => copy() && toast("Промпт скопирован");
  $("#ia").oninput = importDraw;
  $("#it").onchange = () => {
    $("#itn").hidden = $("#it").value != "+";
    if (!$("#itn").hidden) $("#itn").focus();
    importDraw();
  };
  $("#if").onclick = () => {
    shutDlg();
    flush();
    send({ cmd: "import" });
  };
  $("#n", D).onclick = () => shutDlg();
  $("#y", D).onclick = () => {
    const list = imp.cards.filter((c, i) => !imp.off.has(i));
    let t = $("#it").value;
    if (t == "+") {
      const name = $("#itn").value.trim();
      if (!name) {
        $("#itn").focus();
        toast("Назови новую тему");
        return;
      }
      t = tpDo("new", "", { name });
    }
    $("#y", D).disabled = true;
    flush();
    send({ cmd: "cards", list, topic: t });
    imp.topic = t;
  };
  D.showModal();
  send({ cmd: "clip", on: true });
}

function importDraw() {
  const { cards, bad } = parseCards($("#ia").value);
  const bare = (w) => w.toLowerCase().replace(/^(der|die|das|sich|to)\s+/, "");
  // Своё слово без разбора дополняется, остальные уже известные по умолчанию не берём
  const have = new Map(S.cards.map((c) => [bare(c.de || c.en), c])),
    was = (c) => have.get(bare(c.de || c.en)),
    fills = (c) => c.info && was(c) && was(c).own && !was(c).inf;
  imp.cards = cards;
  // В тему можно положить и те слова, которые уже есть
  const into = $("#it").value;
  imp.off = new Set(cards.map((c, i) => (was(c) && !fills(c) && !into ? i : -1)).filter((i) => i >= 0));
  const old = new Set(imp.off);
  const btn = $("#y", $("#dlg"));
  const count = () => {
    const n = cards.length - imp.off.size;
    btn.disabled = !n;
    btn.textContent = n ? "Добавить " + plural(n, "слово", "слова", "слов") : "Добавить";
  };
  const info = [
    cards.length && "Нажми на строку, чтобы не брать её",
    cards.some(fills) && "дополню свои: " + cards.filter(fills).length,
    old.size && "уже есть: " + old.size,
    bad.length && "не понял строк: " + bad.length,
  ].filter(Boolean);
  $("#ip").innerHTML = cards.length
    ? `<div class="il">${cards.map((c, i) => `<button data-i="${i}" aria-pressed="${!old.has(i)}"><b>${esc(c.de || c.en)}</b><span>${esc(c.de ? c.en : "")}</span><span>${esc(c.ru)}</span></button>`).join("")}</div><p>${esc(info.join(" · "))}</p>`
    : $("#ia").value.trim()
      ? "Не нашёл здесь карточек. Нужны строки вида: немецкий | английский | русский"
      : "Подойдёт любой чат: ChatGPT, Claude, Gemini.";
  $$("#ip [data-i]").forEach(
    (b) =>
      (b.onclick = () => {
        const i = +b.dataset.i;
        imp.off.has(i) ? imp.off.delete(i) : imp.off.add(i);
        b.setAttribute("aria-pressed", !imp.off.has(i));
        count();
      }),
  );
  count();
}

// Окно снова активно: если в буфере карточки, а не наш же промпт, показываем их сразу
function clipGot(text) {
  const a = $("#ia");
  if (
    !imp ||
    !a ||
    a.value.trim() ||
    text.replace(/\r/g, "").includes("Сделай из моих слов карточки") ||
    !parseCards(text).cards.length
  )
    return;
  a.value = text.trim();
  importDraw();
  FX.play("place");
}
function addedGot(n, full, topic) {
  if ($("#dlg").classList.contains("imp")) shutDlg();
  const w = (k) => plural(k, "слово", "слова", "слов");
  toast(
    [n && "Добавлено: " + w(n), full && "расписано подробно: " + w(full), topic && "тема «" + topic + "»"]
      .filter(Boolean)
      .join(", ") || "Все эти слова уже есть",
  );
  if (imp && imp.topic && page == "words") {
    go("words", imp.topic);
    return;
  }
  if (n && page == "words") {
    const f = $("#f");
    f.value = "own";
    f.dispatchEvent(new Event("change"));
  }
}
