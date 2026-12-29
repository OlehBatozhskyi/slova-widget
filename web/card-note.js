// ---- быстрая запись: правая кнопка по слову, вписал, Enter ----
// Перевод находится сам, а кнопка внизу отправляет слова в ChatGPT за полным разбором
let noteWords = [];
const thin = () => S.cards.filter((c) => c.own && !c.inf && (c.de || c.en)).slice(-25);
function noteChat() {
  const b = $("#nc");
  if (!b) return;
  const old = !noteWords.length,
    list = old ? thin().map((c) => c.de || c.en) : noteWords;
  b.hidden = !list.length;
  if (list.length) {
    b.innerHTML = `<button class="nb">Расписать подробно в ChatGPT</button><p class="nh">${old ? "Записанные раньше: " + plural(list.length, "слово", "слова", "слов") + ". " : ""}Формы, синонимы, сочетания, как запомнить.</p>`;
    $("button", b).onclick = () => {
      // Браузер закроет собой панель, поэтому сначала даём прочитать, что делать
      const text = importPrompt(list.join("\n"));
      setTimeout(() => send({ cmd: "chat", text }), 1800);
      b.innerHTML = `<p><b>Вставь в чат (Ctrl+V) и отправь</b></p><p class="nh">Потом нажми «Копировать» над ответом. Карточки дополнятся сами, возвращаться сюда не нужно.</p>`;
      fit();
    };
  }
  fit();
}
function noteFull() {
  const b = $("#nc");
  if (!b) return;
  b.hidden = false;
  b.innerHTML = "<p><b>Готово, слова расписаны подробно</b></p>";
  FX.play("yes");
  fit();
}
function noteShow() {
  panelShow(
    "Записать слова",
    `<section><input id="nw" type="text" spellcheck="false" autocomplete="off" maxlength="600" placeholder="Например: Kran, though, шпатель" aria-label="Новые слова"><p class="nh">Enter, и слово станет карточкой: перевод найдётся сам. Можно несколько через запятую.${tpSel().length ? ` Попадёт в тему «${esc(tpName(tpSel().find((id) => tpOwn().some((t) => t.id == id)) || tpSel()[0]))}».` : ""}</p></section><section id="nl" hidden></section><section id="nc" hidden></section>`,
    212,
  );
  const i = $("#nw");
  i.onkeydown = (e) => {
    if (e.key != "Enter" || !i.value.trim()) return;
    send({ cmd: "note", text: i.value });
    i.value = "";
    FX.play("place");
  };
  noteWords = [];
  noteChat();
  i.focus();
  setTimeout(() => i.focus(), 250);
}
const noteText = {
  wait: () => "ищу перевод…",
  net: () => "нет сети, найду позже сам",
  none: () => "не нашёл, проверь, как пишется",
  have: (m) => esc([m.de, m.en].filter(Boolean).join(" · ")) + "<br>" + esc(m.ru) + ". Уже есть, теперь попадётся",
  new: (m) => esc([m.de, m.en].filter(Boolean).join(" · ")) + "<br>" + esc(m.ru),
};
function noted(m) {
  const l = $("#nl");
  if (!l) return;
  l.hidden = false;
  let r = [...l.children].find((e) => e.dataset.w == m.word.toLowerCase());
  if (!r) {
    r = document.createElement("div");
    r.className = "nr";
    r.dataset.w = m.word.toLowerCase();
    l.prepend(r);
  }
  r.dataset.s = m.state;
  r.innerHTML = `<div><b>${esc(m.word)}</b><span>${noteText[m.state](m)}</span></div>${m.state == "new" ? "<button>Убрать</button>" : ""}`;
  const b = $("button", r);
  if (b)
    b.onclick = () => {
      send({ cmd: "unnote", key: m.key });
      noteWords = noteWords.filter((x) => x != (m.de || m.en) && x.toLowerCase() != m.word.toLowerCase());
      noteChat();
      r.remove();
      l.hidden = !l.children.length;
      fit();
      $("#nw").focus();
    };
  if (m.state == "new") FX.play("yes");
  // В чат идут новые слова и те, которых словарь не знает: чат поймёт и опечатку
  const w = m.word;
  noteWords = noteWords.filter((x) => x.toLowerCase() != w.toLowerCase());
  if (m.state != "have" || thin().some((c) => c.key == m.key))
    noteWords.push(m.state == "new" || m.state == "have" ? m.de || m.en : w);
  noteChat();
  if (m.state == "none" && !$("#nw").value) $("#nw").value = m.word;
  fit();
}
