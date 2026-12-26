"use strict";
const $ = (s, r = document) => r.querySelector(s),
  $$ = (s, r = document) => [...r.querySelectorAll(s)];
const esc = (s) => String(s ?? "").replace(/[&<>"']/g, (c) => "&#" + c.charCodeAt(0) + ";");
const wv = window.chrome && window.chrome.webview,
  send = (o) => (wv ? wv.postMessage(o) : (window.sent = window.sent || []).push(o));
let S = { cards: [], set: {} },
  st;
const LN = { de: "Немецкий", en: "Английский" };
