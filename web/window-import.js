// ---- импорт: слова уходят в ChatGPT с готовым промптом, ответ возвращается карточками ----
const importPrompt = (
  words,
) => `Сделай из моих слов карточки для программы «Слова». Я говорю по-русски и учу немецкий (${levels("de").join(", ")}) и английский (${levels("en").join(", ")}).

Одна карточка это одна строка. В строке ровно 6 полей, между ними вертикальная черта:
немецкий | английский | русский | пример на немецком | пример на английском | перевод примера на русский

Правила:
- Слова могут быть на любом языке, остальные два добавь сам. Опечатки исправь.
- Немецкие существительные с артиклем в единственном числе (der Vertrag). Глаголы в начальной форме, возвратные с sich, с нужным предлогом (sich bewerben um). Английские глаголы с to.
- В русском поле от одного до трёх самых частых значений через запятую.
- Пример: короткое живое предложение на 5–10 слов, в нём есть само слово. Немецкий и английский примеры значат одно и то же.
- Внутри полей не ставь вертикальную черту.
- Если я написал тему, а не слова, подбери слова сам: столько, сколько я прошу, а без числа 20.
- В ответе только один блок кода со строками карточек. Без заголовка, нумерации и пояснений.

Образец строки:
der Vertrag | contract | договор | Ich habe den Vertrag gestern unterschrieben. | I signed the contract yesterday. | Я вчера подписал договор.

Мои слова:
${words}`;

const CYR = /[а-яё]/i;
// Понимает ответ с чертой, таблицу Markdown и строки через табуляцию; лишний текст вокруг пропускает
function parseCards(text) {
  const cards = [],
    bad = [];
  const seen = new Set();
  for (let line of text.replace(/\r/g, "").split("\n")) {
    line = line.replace(/^\s*(?:\d+[.)]|[-*•])\s+/, "").trim();
    if (!line || /^```/.test(line) || line[0] == "#" || /^[|\s:–—-]+$/.test(line)) continue;
    const sep = line.includes("|") ? "|" : line.includes("\t") ? "\t" : "";
    if (!sep) continue;
    if (sep == "|") line = line.replace(/^\|/, "").replace(/\|$/, "");
    const f = line.split(sep).map((x) => {
      x = x.replace(/\*\*|`/g, "").trim();
      return /^[-–—]$/.test(x) ? "" : x;
    });
    if (/^(немецк|deutsch$|german$|de$)/i.test(f[0])) continue;
    let [de = "", en = "", ru = "", exDe = "", exEn = "", exRu = ""] = f;
    // Два поля: слово и перевод
    if (f.length == 2) {
      const [w, r] = CYR.test(f[0]) ? [f[1], f[0]] : f;
      const eng = /^to\s/i.test(w) || (st.o.lang == "en" && !/^(der|die|das|sich)\s|[äöüß]/i.test(w));
      [de, en, ru] = eng ? ["", w, r] : [w, "", r];
    }
    if (/^to\s/i.test(de) && !/^to\s/i.test(en)) [de, en] = [en, de];
    if ((!de && !en) || !CYR.test(ru) || CYR.test(de + en)) {
      bad.push(f.join(" | "));
      continue;
    }
    const key = (de + "|" + en).toLowerCase();
    if (seen.has(key)) continue;
    seen.add(key);
    cards.push({ de, en, ru, exDe, exEn, exRu });
  }
  return { cards, bad };
}

let imp = null;
function importer() {
  const D = $("#dlg");
  imp = { cards: [], off: new Set(), sent: "" };
  D.classList.add("imp");
  D.innerHTML = `<h3>Импорт слов</h3>
<label>1. Впиши слова или тему<textarea id="iw" rows="3" spellcheck="false" placeholder="Baustelle, umziehen, though&#10;или: 30 слов про работу в офисе"></textarea></label>
<div class="row"><button class="b p" id="ig">Скопировать и открыть ChatGPT</button><button class="b" id="ic">Только скопировать</button></div>
<label>2. Вставь сюда ответ<textarea id="ia" rows="4" spellcheck="false" placeholder="Скопируй ответ и вернись сюда: он вставится сам"></textarea></label>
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
  $("#if").onclick = () => {
    shutDlg();
    flush();
    send({ cmd: "import" });
  };
  $("#n", D).onclick = () => shutDlg();
  $("#y", D).onclick = () => {
    const list = imp.cards.filter((c, i) => !imp.off.has(i));
    $("#y", D).disabled = true;
    flush();
    send({ cmd: "cards", list });
  };
  D.showModal();
  send({ cmd: "clip", on: true });
}

function importDraw() {
  const { cards, bad } = parseCards($("#ia").value);
  const bare = (w) => w.toLowerCase().replace(/^(der|die|das|sich|to)\s+/, "");
  const have = new Set(S.cards.map((c) => bare(c.de || c.en)));
  imp.cards = cards;
  imp.off = new Set(cards.map((c, i) => (have.has(bare(c.de || c.en)) ? i : -1)).filter((i) => i >= 0));
  const old = new Set(imp.off);
  const btn = $("#y", $("#dlg"));
  const count = () => {
    const n = cards.length - imp.off.size;
    btn.disabled = !n;
    btn.textContent = n ? "Добавить " + plural(n, "слово", "слова", "слов") : "Добавить";
  };
  const info = [
    cards.length && "Нажми на строку, чтобы не брать её",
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
function addedGot(n) {
  if ($("#dlg").classList.contains("imp")) shutDlg();
  toast(n ? "Добавлено: " + plural(n, "слово", "слова", "слов") : "Все эти слова уже есть");
  if (n && page == "words") {
    const f = $("#f");
    f.value = "own";
    f.dispatchEvent(new Event("change"));
  }
}
