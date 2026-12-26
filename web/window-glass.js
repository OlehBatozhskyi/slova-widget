"use strict";
const $ = (s, r = document) => r.querySelector(s),
  $$ = (s, r = document) => [...r.querySelectorAll(s)];
const esc = (s) => String(s ?? "").replace(/[&<>"']/g, (c) => "&#" + c.charCodeAt(0) + ";");
const wv = window.chrome && window.chrome.webview;
const send = (o) => (wv ? wv.postMessage(o) : (window.sent = window.sent || []).push(o));
const P = {
  home: '<path d="M3 8.5 10 3l7 5.5V16a1 1 0 0 1-1 1h-3.5v-5h-5v5H4a1 1 0 0 1-1-1z"/>',
  cards: '<rect x="2.5" y="6" width="12" height="10" rx="2"/><path d="M6 3.5h9.5a2 2 0 0 1 2 2V13"/>',
  ex: '<path d="m3 14 9.5-9.5 3 3L6 17H3zM11 6l3 3"/>',
  list: '<path d="M7 5h10M7 10h10M7 15h10M3 5h.01M3 10h.01M3 15h.01"/>',
  set: '<circle cx="10" cy="10" r="2.6"/><path d="M10 2.5v2.3M10 15.2v2.3M2.5 10h2.3M15.2 10h2.3M4.7 4.7l1.6 1.6M13.7 13.7l1.6 1.6M15.3 4.7l-1.6 1.6M6.3 13.7l-1.6 1.6"/>',
  spk: '<path d="M3 8v4h3l4 3.5v-11L6 8zM13 7.5a3.5 3.5 0 0 1 0 5M15 5a7 7 0 0 1 0 10"/>',
  pen: '<path d="m4 13 8.5-8.5 3 3L7 16H4z"/>',
  del: '<path d="M4 6h12M8 6V4h4v2M5.5 6l.7 10.5h7.6L14.5 6"/>',
  pick: '<circle cx="10" cy="10" r="7"/><path d="m7 10 2.2 2.2L13.2 8"/>',
  info: '<circle cx="10" cy="10" r="7"/><path d="M10 9.200v4.300M10 6.500h.01"/>',
  art: '<path d="M4 15 8 5l4 10M5.5 11.5h5M14 9v6M14 12a2 2 0 1 1 3 1.7"/>',
  pair: '<rect x="2.5" y="3.5" width="6" height="5" rx="1"/><rect x="11.5" y="11.5" width="6" height="5" rx="1"/><path d="M8.5 6h3a3 3 0 0 1 3 3v2.5"/>',
  gap: '<path d="M2.5 6h5M12.5 6h5M8 13h4M2.5 13h2M15.5 13h2"/>',
  ord: '<path d="M3 6h12l-3-3M17 14H5l3 3"/>',
  any: '<path d="M3 6h3l7 8h4M3 14h3l2-2.3M11 8.300 13 6h4M15 4l2 2-2 2M15 12l2 2-2 2"/>',
  back: '<path d="M12 4 6 10l6 6"/>',
};
const ic = (n) => `<svg viewBox="0 0 20 20" aria-hidden="true">${P[n]}</svg>`;
let S = { cards: [], set: {}, mons: [], study: {} },
  st,
  page = "home",
  onKey = null,
  timer = 0;
const LN = { de: "Немецкий", en: "Английский" };

// ---- жидкое стекло ----
const G = (() => {
  const cv = $("#gl"),
    gl = cv.getContext("webgl2", { alpha: false, antialias: false });
  let U = {},
    tS,
    tB,
    until = 0,
    raf = 0,
    ar = 1.6,
    last = 0,
    mx = 0.3,
    my = -0.6,
    tx = 0.3,
    ty = -0.6,
    src = "",
    scr = null,
    seq = 0,
    dT = 0;
  const SEL = "nav,.panel,.tile,.op,.b:not(.i),.seg,.pk,.fc,input[type=text],input[type=search],select",
    hv = new WeakMap(),
    ln = {};
  const VS = `#version 300 es
in vec2 p;uniform vec4 q;uniform vec2 sz;out vec2 P;void main(){P=mix(q.xy,q.zw,p);gl_Position=vec4(P.x/sz.x*2.-1.,1.-P.y/sz.y*2.,0,1);}`;
  const FS = `#version 300 es
precision highp float;in vec2 P;out vec4 o;uniform sampler2D S,B;uniform vec2 sz,cs,off;uniform vec4 b,tin;uniform vec4 e;uniform vec2 L;uniform float mode,lt,rot,top;uniform vec3 ac;uniform vec4 cu,gw;uniform float cp;
uniform vec4 tone;vec3 toned(vec3 c){if(tone.a<.004)return c;float g=dot(c,vec3(.3,.59,.11)),k=max(dot(tone.rgb,vec3(.3,.59,.11)),.05);vec3 r=lt>.5?mix(vec3(1),tone.rgb,.42)*(g*.9+.12):tone.rgb/k*g*.9+tone.rgb*.045;return mix(c,min(r,vec3(1)),tone.a);}
vec2 dv;float cw(vec2 p,float R){vec2 a=cu.zw,s=cu.xy-a;float l=dot(s,s),h=l>.01?clamp(dot(p-a,s)/l,0.,1.):0.;dv=p-a-s*h;return cp*exp(-dot(dv,dv)/(2.*R*R));}
vec2 uv(vec2 p){return (p+off)/cs;}
vec3 amb(vec2 p){return vec3(0);vec2 u=p/sz;return ac*(.16*exp(-dot(u-vec2(.86,.12),u-vec2(.86,.12))*7.)+.12*exp(-dot(u-vec2(.1,.95),u-vec2(.1,.95))*6.));}
vec3 bg(vec2 p,float s){vec3 c=mix(texture(B,uv(p)).rgb,texture(S,uv(p)).rgb,s);return c+amb(p);}
float sd(vec2 p){float c=cos(rot),s=sin(rot);p-=b.xy;p=vec2(c*p.x+s*p.y,-s*p.x+c*p.y);float r=min(e.x,min(b.z,b.w));vec2 d=abs(p)-b.zw+r,m=max(d,0.);return min(max(d.x,d.y),0.)+pow(pow(m.x,2.4)+pow(m.y,2.4),1./2.4)-r;}
void main(){if(mode<.5){float k=cw(P,62.);vec3 c=bg(P-dv*k*.45,.05+.6*k);float bm=dot(c,vec3(.3,.59,.11));if(lt>.5)c=mix(c,vec3(.95),clamp((.7-bm)/.7,0.,1.)*.8);c=lt>.5?mix(c,vec3(.92,.94,.97),.42):c*min(.62,.25/max(dot(c,vec3(.3,.59,.11)),.001))+vec3(.012,.014,.02);c=toned(c);c=lt>.5?mix(c,vec3(1),k*.3):c*(1.+.55*k)+k*vec3(.030,.034,.042);
if(gw.z>.003){vec2 g=(P-vec2(gw.x,-6.))/vec2(1.25,1.);float l=length(g),h=exp(-l*l/(2.*40.*40.))*.72+exp(-l/62.)*.42;vec3 s=bg(P,.0);s=s/max(max(s.r,max(s.g,s.b)),.001);vec3 col=mix(mix(s,vec3(1),.35)*.78,vec3(.98,.20,.22),gw.w);h*=gw.z*mix(.62,1.,gw.w);c=lt>.5&&gw.w<.5?mix(c,vec3(1),h*.8):mix(c,col,min(h,.92));}
c+=(fract(sin(dot(gl_FragCoord.xy,vec2(12.9,78.2)))*43758.5)-.5)/170.;o=vec4(c,1);return;}
float d=sd(P),f=smoothstep(top,top+16.,P.y);float sh=exp(-max(sd(P-vec2(0,e.w*.35)),0.)/e.w)*(lt>.5?.13:.26)*e.y*f;
float a=smoothstep(.7,-.7,d)*e.y*f;if(a<=0.){o=vec4(0,0,0,sh);return;}
vec2 n=vec2(sd(P+vec2(.7,0))-sd(P-vec2(.7,0)),sd(P+vec2(0,.7))-sd(P-vec2(0,.7)));n/=max(length(n),1e-4);
float w=min(26.,min(b.z,b.w)*.8),t=clamp(1.+d/w,0.,1.),lens=1.-sqrt(max(1.-t*t,0.)),ca=t*t*5.;float k=cw(P,62.);vec2 q=P-n*lens*w*2.3-dv*k*.4;float k2=cw(P,150.),sp=min(1.,smoothstep(.1,.75,t)*.7+k*.35);
vec3 c=vec3(bg(q-n*ca,sp).r,bg(q,sp).g,bg(q+n*ca,sp).b);float g=dot(c,vec3(.3,.59,.11));c=mix(vec3(g),c,1.35);
c=lt>.5?mix(c,vec3(.98,.985,1.),.52+.2*e.z):mix(c*.98,vec3(.10,.11,.14),.36)+vec3(.045+.10*e.z);
{float m=dot(c,vec3(.3,.59,.11));if(lt>.5)c=mix(c,vec3(.96),clamp((.72-m)/.72,0.,1.)*.8);else c*=min(1.,mix(.34,.62,t*t)/max(m,.001));}c=toned(c);c=mix(c,tin.rgb,tin.a*(.8+.2*t));
float nd=dot(n,normalize(L)),rim=smoothstep(1.8,.2,-d);c+=rim*(.14+.8*pow(abs(nd),2.4)+.75*k2)*(nd<0.?1.:.55)*.8;c+=k*(lt>.5?.05:.075)+k2*pow(t,3.)*.14;c+=pow(t,5.)*(.08+.2*max(-nd,0.)+.08*max(nd,0.));c+=.035*smoothstep(.2,-.8,(P.y-b.y)/b.w);
c+=(fract(sin(dot(gl_FragCoord.xy,vec2(12.9,78.2)))*43758.5)-.5)/170.;o=vec4(clamp(c,0.,1.)*a,a+sh*(1.-a));}`;
  if (!gl)
    return {
      kick() {},
      wall() {},
      pos() {},
      to(y) {
        $("#main").scrollTo({ top: y, behavior: "smooth" });
      },
    };
  try {
    const sh = (t, s) => {
        const x = gl.createShader(t);
        gl.shaderSource(x, s);
        gl.compileShader(x);
        if (!gl.getShaderParameter(x, gl.COMPILE_STATUS)) throw Error(gl.getShaderInfoLog(x));
        return x;
      },
      p = gl.createProgram();
    gl.attachShader(p, sh(gl.VERTEX_SHADER, VS));
    gl.attachShader(p, sh(gl.FRAGMENT_SHADER, FS));
    gl.linkProgram(p);
    gl.useProgram(p);
    gl.bindBuffer(gl.ARRAY_BUFFER, gl.createBuffer());
    gl.bufferData(gl.ARRAY_BUFFER, new Float32Array([0, 0, 1, 0, 0, 1, 1, 1]), gl.STATIC_DRAW);
    gl.enableVertexAttribArray(0);
    gl.vertexAttribPointer(gl.getAttribLocation(p, "p"), 2, gl.FLOAT, false, 0, 0);
    for (const u of [
      "q",
      "sz",
      "S",
      "B",
      "cs",
      "off",
      "b",
      "tin",
      "e",
      "L",
      "mode",
      "lt",
      "rot",
      "top",
      "ac",
      "cu",
      "cp",
      "gw",
      "tone",
    ])
      U[u] = gl.getUniformLocation(p, u);
  } catch (e) {
    console.error(e);
    return { kick() {}, wall() {}, pos() {}, to() {} };
  }
  const c0 = (e) => e.hidden;
  const T = () => {
    const t = gl.createTexture();
    gl.bindTexture(gl.TEXTURE_2D, t);
    for (const [k, v] of [
      [gl.TEXTURE_MIN_FILTER, gl.LINEAR],
      [gl.TEXTURE_MAG_FILTER, gl.LINEAR],
      [gl.TEXTURE_WRAP_S, gl.MIRRORED_REPEAT],
      [gl.TEXTURE_WRAP_T, gl.MIRRORED_REPEAT],
    ])
      gl.texParameteri(gl.TEXTURE_2D, k, v);
    return t;
  };
  tS = T();
  tB = T();
  gl.uniform1i(U.S, 0);
  gl.uniform1i(U.B, 1);
  gl.enable(gl.BLEND);
  gl.blendFunc(gl.ONE, gl.ONE_MINUS_SRC_ALPHA);
  document.body.classList.add("gx");
  function use(img, w, h) {
    ar = w / h;
    const mk = (W, bl) => {
      const c = document.createElement("canvas");
      c.width = W;
      c.height = Math.round(W / ar);
      const x = c.getContext("2d");
      x.filter = "none";
      x.drawImage(img, 0, 0, c.width, c.height);
      x.filter = `blur(${bl}px)`;
      x.drawImage(img, -bl * 1.5, -bl * 1.5, c.width + bl * 3, c.height + bl * 3);
      return c;
    };
    gl.bindTexture(gl.TEXTURE_2D, tS);
    gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, gl.RGBA, gl.UNSIGNED_BYTE, scr ? img : mk(1000, 1.2));
    gl.bindTexture(gl.TEXTURE_2D, tB);
    gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, gl.RGBA, gl.UNSIGNED_BYTE, mk(700, scr ? 7 : 20));
    kick(300);
  }
  function plain() {
    const c = document.createElement("canvas");
    c.width = 640;
    c.height = 400;
    const x = c.getContext("2d"),
      g = x.createLinearGradient(0, 0, 640, 400);
    g.addColorStop(0, "#1d5b86");
    g.addColorStop(0.5, "#d9a15f");
    g.addColorStop(1, "#232a3d");
    x.fillStyle = g;
    x.fillRect(0, 0, 640, 400);
    use(c, 640, 400);
  }
  const rgb = (s) => {
    const m = s.match(/[\d.]+/g);
    return m ? m.slice(0, 3).map((v) => v / 255) : [0.4, 0.7, 1];
  };
  let ac = [0.4, 0.7, 1],
    lum = 0.6;
  function frame(now) {
    raf = 0;
    const gap = now - last,
      dt = go1 ? 1 / 144 : Math.min(Math.max(gap / 1000, 0.0005), 0.034);
    if (!go1 && gap > 0) {
      gaps.push(gap);
      if (gaps.length > 240) gaps.shift();
    }
    go1 = false;
    last = now;
    const k = 1 - Math.exp(-dt * 9),
      kc = 1 - Math.exp(-dt * 15);
    cx += (px - cx) * kc;
    cy += (py - cy) * kc;
    cg += ((pin && st && st.o.lens !== false ? 1 : 0) - cg) * (1 - Math.exp(-dt * 7));
    mx += (tx - mx) * k;
    my += (ty - my) * k;
    const W = innerWidth,
      H = innerHeight,
      d = devicePixelRatio,
      rw = Math.round(W * d),
      rh = Math.round(H * d);
    if (cv.width != rw || cv.height != rh) {
      cv.width = rw;
      cv.height = rh;
    }
    const li = document.body.classList.contains("light"),
      kx = scr ? W / scr.cw : 1,
      cs = scr ? [scr.w * kx, scr.h * kx] : W / H > ar ? [W, W / ar] : [H * ar, H],
      off = scr ? [scr.x * kx, scr.y * kx] : [(cs[0] - W) / 2, (cs[1] - H) / 2];
    gl.viewport(0, 0, rw, rh);
    gl.uniform2f(U.sz, W, H);
    gl.uniform2f(U.cs, ...cs);
    gl.uniform2f(U.off, ...off);
    gl.uniform1f(U.lt, li ? 1 : 0);
    gl.uniform2f(U.L, mx, my - 0.35);
    gl.uniform3f(U.ac, ...ac);
    gl.uniform4f(U.cu, px, py, cx, cy);
    gl.uniform1f(U.cp, cg < 0.004 ? 0 : cg);
    const glo = cornerGlow(dt);
    let tb = false;
    for (let i = 0; i < 4; i++) {
      const w = i < 3 && !tone[3] ? tn[i] : tone[i];
      if (tn[3] < 0.01 && i < 3) tn[i] = w;
      tn[i] += (w - tn[i]) * (1 - Math.exp(-dt * 8));
      if (Math.abs(w - tn[i]) > 0.004) tb = true;
    }
    gl.uniform4f(U.tone, ...tn);
    gl.uniform4f(U.gw, wbx.x, 0, wbx.a, wbx.r);
    gl.activeTexture(gl.TEXTURE1);
    gl.bindTexture(gl.TEXTURE_2D, tB);
    gl.activeTexture(gl.TEXTURE0);
    gl.bindTexture(gl.TEXTURE_2D, tS);
    gl.uniform1f(U.mode, 0);
    gl.uniform4f(U.q, 0, 0, W, H);
    gl.drawArrays(gl.TRIANGLE_STRIP, 0, 4);
    gl.uniform1f(U.mode, 1);
    const mr = $("#main").getBoundingClientRect(),
      pg = $(".pg"),
      po = pg ? +getComputedStyle(pg).opacity : 1,
      sg = $("#sg"),
      so = sg ? +getComputedStyle(sg).opacity : 1;
    let busy =
      now < until ||
      Math.abs(tx - mx) + Math.abs(ty - my) > 0.01 ||
      Math.abs(px - cx) + Math.abs(py - cy) > 0.3 ||
      (Math.abs((pin ? 1 : 0) - cg) > 0.004 && cg > 0.004);
    const put = (x, y, w, h, r, al, hi, t, rot, big, cl) => {
      const s = big ? 22 : 9;
      gl.uniform4f(U.b, x + w / 2, y + h / 2, w / 2, h / 2);
      gl.uniform4f(U.e, r, al, hi, s);
      gl.uniform4f(U.tin, ...t);
      gl.uniform1f(U.rot, rot);
      gl.uniform1f(U.top, cl ? mr.top - 2 : -99);
      const m = big ? 70 : 30,
        z = rot ? Math.max(w, h) * 0.3 : 0;
      gl.uniform4f(U.q, x - m - z, y - m - z, x + w + m + z, y + h + m + z);
      gl.drawArrays(gl.TRIANGLE_STRIP, 0, 4);
    };
    for (const el of document.querySelectorAll(SEL)) {
      if (el.closest("dialog") || c0(el)) continue;
      const r = el.getBoundingClientRect();
      if (!r.width || !r.height) continue;
      const nav = el.tagName == "NAV",
        inM = !nav;
      if (inM && (r.bottom < mr.top - 40 || r.top > mr.bottom + 40)) continue;
      const c = el.classList,
        isB = c.contains("b"),
        fc = c.contains("fc"),
        big = nav || c.contains("panel") || c.contains("tile") || fc || c.contains("pk");
      let al = nav ? 1 : po * (sg && sg.contains(el) ? so : 1);
      if (c.contains("gone") || fc || isB || c.contains("op") || el.tagName == "INPUT") {
        al *= +getComputedStyle(el).opacity;
      }
      if (el.disabled) al *= isB || c.contains("tile") ? 0.5 : 1;
      if (c.contains("p2")) al *= 0.7;
      if (al < 0.01) continue;
      let h = hv.get(el) || 0;
      const want =
        !el.disabled && (c.contains("sel") ? 1.5 : el.matches("button:hover,label:hover,input:focus") ? 1 : 0);
      h += (want - h) * (1 - Math.exp(-dt * 12));
      if (Math.abs(h - want) > 0.01) busy = true;
      hv.set(el, h);
      let t = [0, 0, 0, 0];
      if (c.contains("ok")) t = [0.18, 0.72, 0.36, 0.62];
      else if (c.contains("no")) t = [0.92, 0.25, 0.3, 0.62];
      else if (c.contains("yes")) t = [0.2, 0.72, 0.38, 0.5];
      else if (c.contains("nope")) t = [0.92, 0.27, 0.32, 0.5];
      else if (c.contains("p") && isB) t = [...ac, 0.8];
      else if (c.contains("sel")) t = [...ac, 0.4];
      let rot = 0,
        x = r.left,
        y = r.top,
        w = r.width,
        H2 = r.height;
      if (c.contains("out") || el.style.rotate) {
        const q = getComputedStyle(el).rotate;
        rot = ((parseFloat(q) || 0) * Math.PI) / 180;
        const cx = x + w / 2,
          cy = y + H2 / 2;
        w = el.offsetWidth;
        H2 = el.offsetHeight;
        x = cx - w / 2;
        y = cy - H2 / 2;
        if (rot < 0 ? 0 : 0) t = t;
      }
      put(
        x,
        y,
        w,
        H2,
        parseFloat(getComputedStyle(el).borderTopLeftRadius) || 18,
        al,
        h * 0.6 + (isB || c.contains("seg") || el.tagName == "INPUT" || el.tagName == "SELECT" ? 0.25 : 0),
        t,
        rot,
        big,
        inM,
      );
      // капля под выбранным пунктом перетекает на новое место
      if (nav || c.contains("seg")) {
        const on = $(".on", el);
        if (on) {
          const key = nav ? "nav" : el.dataset.seg,
            o = on.getBoundingClientRect(),
            g = [o.left - r.left, o.top - r.top, o.width, o.height],
            q = ln[key] || (ln[key] = { x: [...g], v: [0, 0, 0, 0] });
          for (let s = 0; s < 4; s++)
            for (let i = 0; i < 4; i++) {
              const K = i < 2 ? 230 : 300;
              q.v[i] += ((-K * (q.x[i] - g[i]) - (i < 2 ? 19 : 24) * q.v[i]) * dt) / 4;
              q.x[i] += (q.v[i] * dt) / 4;
            }
          if (q.v.some((v) => Math.abs(v) > 1) || q.x.some((v, i) => Math.abs(v - g[i]) > 0.2)) busy = true;
          const sx = Math.min(Math.abs(q.v[0]) / 2600, 0.35),
            sy = Math.min(Math.abs(q.v[1]) / 2600, 0.35),
            ww = q.x[2] * (1 + sx - sy * 0.25),
            hh = q.x[3] * (1 + sy - sx * 0.25);
          const pd = Math.max(2, Math.min(g[1], 6)),
            x0 = Math.max(pd, q.x[0] + q.x[2] / 2 - ww / 2),
            x1 = Math.min(r.width - pd, q.x[0] + q.x[2] / 2 + ww / 2),
            y0 = Math.max(pd, q.x[1] + q.x[3] / 2 - hh / 2),
            y1 = Math.min(r.height - pd, q.x[1] + q.x[3] / 2 + hh / 2),
            dw = Math.max(8, x1 - x0),
            dh = Math.max(8, y1 - y0);
          if (window.dropLog) dropLog.push([x0, r.width - x0 - dw, y0, r.height - y0 - dh]);
          put(
            r.left + x0,
            r.top + y0,
            dw,
            dh,
            Math.min(dw, dh) / 2,
            al,
            1.15,
            nav ? [...ac, 0.12] : [0, 0, 0, 0],
            0,
            false,
            inM,
          );
        }
      }
    }
    if (glo || tb) busy = true;
    if (document.getAnimations().some((a) => a.playState == "running")) busy = true;
    if (busy) go2();
    else go1 = true;
  }
  let tone = [0, 0, 0, 0];
  const tn = [0, 0, 0, 0];
  let go1 = true,
    shown = false,
    px = 0,
    py = 0,
    cx = 0,
    cy = 0,
    cg = 0,
    pin = false;
  const wbx = { x: 0, v: 0, a: 0, r: 0 };
  // Кнопки окна: свет в углу перетекает к той, над которой мышь, у крестика краснеет
  function cornerGlow(dt) {
    const h = $("#wb button:hover"),
      q = wbx,
      red = h && h.dataset.w == "close" ? 1 : 0;
    if (h) {
      const o = h.getBoundingClientRect(),
        g = red ? innerWidth - 8 : o.left + o.width / 2;
      if (q.a < 0.02) {
        q.x = g;
        q.v = 0;
        q.r = red;
      }
      q.g = g;
    }
    if (q.g != null)
      for (let i = 0; i < 4; i++) {
        q.v += ((-120 * (q.x - q.g) - 21 * q.v) * dt) / 4;
        q.x += (q.v * dt) / 4;
      }
    q.a += ((h ? 1 : 0) - q.a) * (1 - Math.exp(-dt * (h ? 9 : 5.5)));
    if (h) q.r += (red - q.r) * (1 - Math.exp(-dt * 7));
    return h ? Math.abs(1 - q.a) > 0.004 || Math.abs(q.v) > 0.5 || Math.abs(red - q.r) > 0.004 : q.a > 0.003;
  }
  const gaps = [];
  const go2 = () => {
    if (!raf) raf = requestAnimationFrame(frame);
  };
  function kick(ms = 250) {
    until = Math.max(until, performance.now() + ms);
    go2();
  }
  new MutationObserver(() => kick(500)).observe(document.body, {
    subtree: true,
    childList: true,
    attributes: true,
    attributeFilter: ["class", "style", "disabled"],
  });
  document.addEventListener("pointerleave", () => {
    pin = false;
    kick(700);
  });
  document.addEventListener("pointerenter", (e) => {
    if (!e.clientX && !e.clientY) return;
    px = cx = e.clientX;
    py = cy = e.clientY;
    pin = true;
    kick(300);
  });
  addEventListener("pointermove", (e) => {
    px = e.clientX;
    py = e.clientY;
    if (!pin || cg < 0.02) {
      pin = true;
      cx = px;
      cy = py;
    }
    tx = (e.clientX / innerWidth) * 2 - 1;
    ty = (e.clientY / innerHeight) * 2 - 1.3;
    kick(120);
  });
  for (const e of ["resize", "pointerdown", "pointerup", "focusin", "transitionrun", "animationstart"])
    addEventListener(e, () => kick(500), true);
  // прокрутка в том же кадре, что и стекло: так текст и панели едут вместе
  const M = $("#main");
  let sT = 0,
    sR = 0;
  let sP = 0,
    sL = 0;
  const roll = (now) => {
    const h = sL ? Math.min(0.034, Math.max(0, now - sL) / 1000) : 1 / 144;
    sL = now;
    sR = 0;
    if (Math.abs(sP - M.scrollTop) > 2) sP = M.scrollTop;
    const df = sT - sP;
    if (Math.abs(df) < 0.5) {
      M.scrollTop = sP = sT;
      sL = 0;
      kick(60);
      return;
    }
    sP += df * (1 - Math.exp(-13.5 * h));
    M.scrollTop = sP;
    kick(60);
    sR = requestAnimationFrame(roll);
  };
  M.addEventListener(
    "wheel",
    (e) => {
      if (e.ctrlKey || e.target.closest("select")) return;
      e.preventDefault();
      if (!sR) sT = M.scrollTop;
      sT = Math.max(0, Math.min(M.scrollHeight - M.clientHeight, sT + (e.deltaMode ? e.deltaY * 32 : e.deltaY)));
      if (!sR) sR = requestAnimationFrame(roll);
    },
    { passive: false },
  );
  M.addEventListener("scroll", () => kick(120));
  plain();
  return {
    kick,
    tone(a) {
      tone = a;
      kick(900);
    },
    fps: () => (gaps.length > 30 ? Math.round((gaps.length * 1000) / gaps.reduce((a, b) => a + b, 0)) : 0),
    to(y) {
      sT = Math.max(0, Math.min(M.scrollHeight - M.clientHeight, y));
      if (!sR) sR = requestAnimationFrame(roll);
    },
    wall(m) {
      if (!m.src) return;
      G.pos(m);
      const n = ++seq,
        i = new Image();
      i.onload = () => {
        if (n != seq) return;
        scr = m;
        use(i, i.width, i.height);
        if (!shown) {
          shown = true;
          const t0 = performance.now(),
            ok = () => {
              if (scr && scr.s && Math.abs(devicePixelRatio - scr.s) > 0.02 && performance.now() - t0 < 700) {
                requestAnimationFrame(ok);
                return;
              }
              requestAnimationFrame(() => requestAnimationFrame(() => send({ cmd: "shown" })));
            };
          ok();
        }
      };
      i.src = m.src;
    },
    pos(m) {
      if (m.s && Math.abs(devicePixelRatio - m.s) > 0.02 && Date.now() - dT > 400) {
        dT = Date.now();
        send({ cmd: "dpr", v: devicePixelRatio });
      }
      if (scr) {
        Object.assign(scr, { x: m.x, y: m.y, cw: m.cw });
        kick(80);
      }
    },
    accent(h) {
      const n = parseInt(h.slice(1), 16);
      ac = [(n >> 16) & 255, (n >> 8) & 255, n & 255].map((v) => v / 255);
      lum = 0.3 * ac[0] + 0.59 * ac[1] + 0.11 * ac[2];
      document.body.style.setProperty("--onp", lum > 0.52 ? "#0b0d10" : "#fff");
      kick(300);
    },
  };
})();
$$("#wb button").forEach((b) => (b.onclick = () => send({ cmd: b.dataset.w })));
