// ---- быстрая запись: правая кнопка по слову, вписал, Enter ----
function noteShow() {
  panelShow(
    "Записать слова",
    `<section><input id="nw" type="text" spellcheck="false" autocomplete="off" maxlength="600" placeholder="Например: Kran, though, шпатель" aria-label="Новые слова"><p class="nh">Enter, и слово станет карточкой: перевод найдётся сам. Можно несколько через запятую.</p></section><section id="nl" hidden></section>`,
    212,
  );
  const i = $("#nw");
  i.onkeydown = (e) => {
    if (e.key != "Enter" || !i.value.trim()) return;
    send({ cmd: "note", text: i.value });
    i.value = "";
    FX.play("place");
  };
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
      r.remove();
      l.hidden = !l.children.length;
      fit();
      $("#nw").focus();
    };
  if (m.state == "new") FX.play("yes");
  if (m.state == "none" && !$("#nw").value) $("#nw").value = m.word;
  fit();
}
