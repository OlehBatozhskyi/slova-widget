// ---- пружины ----
class Sp {
  constructor(x, k = 260, c = 24) {
    this.x = this.t = x;
    this.v = 0;
    this.k = k;
    this.c = c;
  }
  step(h) {
    this.v += (-this.k * (this.x - this.t) - this.c * this.v) * h;
    this.x += this.v * h;
  }
  get idle() {
    return (
      Math.abs(this.x - this.t) < 0.002 * Math.max(1, Math.abs(this.t)) &&
      Math.abs(this.v) < 0.02 * Math.max(1, Math.abs(this.t))
    );
  }
  set(x) {
    this.x = this.t = x;
    this.v = 0;
  }
  tune(k, c) {
    this.k = k;
    this.c = c;
  }
}
const cl = (x, a = 0, b = 1) => Math.min(b, Math.max(a, x)),
  mix = (a, b, t) => a + (b - a) * t,
  sm = (a, b, x) => {
    x = cl((x - a) / (b - a));
    return x * x * (3 - 2 * x);
  };
const CW = 340,
  CH = 372,
  BW = 76,
  BH = 52;
let A = { x: 240, y: 640, w: 260, h: 40 },
  HOME = { x: 240, y: 280 },
  still = matchMedia("(prefers-reduced-motion:reduce)").matches;
const X = new Sp(240),
  Y = new Sp(0),
  W = new Sp(100),
  H = new Sp(40),
  R = new Sp(8),
  DX = new Sp(0, 300, 26),
  DY = new Sp(0, 300, 26),
  RY = new Sp(0, 150, 17),
  PK = new Sp(0, 170, 17),
  BT = [0, 1, 2, 3].map(() => new Sp(0, 230, 19)),
  PR = [0, 1, 2, 3].map(() => new Sp(1, 500, 22)),
  EX = new Sp(0, 210, 26),
  CF = new Sp(1, 700, 52),
  SQ = new Sp(1, 340, 18),
  TX = new Sp(0.4, 60, 14),
  TY = new Sp(-0.8, 60, 14),
  all = [X, Y, W, H, R, DX, DY, RY, PK, EX, CF, SQ, TX, TY, ...BT, ...PR];
let EH = 540,
  IW = 400,
  exp = false,
  expT = 0,
  vis = false,
  closing = false,
  fly = null,
  cur = null,
  open = false,
  drag = null,
  busyT = 0,
  raf = 0,
  last = 0;

// ---- стекло ----
const cv = $("#gl");
let gl,
  U = {},
  texS,
  texB,
  ready = false;
const VS = `#version 300 es
in vec2 p;void main(){gl_Position=vec4(p,0,1);}`;
const FS = `#version 300 es
precision highp float;out vec4 o;uniform vec2 res;uniform float px;uniform sampler2D S,B;uniform vec4 box[8];uniform vec4 par[8];uniform vec4 tin[4];uniform float kk;uniform vec2 L;uniform float lt,look,cp;uniform vec4 cu;uniform vec4 tone;
vec2 dv;float cw(vec2 p,float R){vec2 a=cu.zw,s=cu.xy-a;float l=dot(s,s),h=l>.01?clamp(dot(p-a,s)/l,0.,1.):0.;dv=p-a-s*h;return cp*exp(-dot(dv,dv)/(2.*R*R));}
vec3 toned(vec3 c){if(tone.a<.004)return c;float g=dot(c,vec3(.3,.59,.11)),k=max(dot(tone.rgb,vec3(.3,.59,.11)),.05);vec3 r=lt>.5?mix(vec3(1),tone.rgb,.42)*(g*.9+.12):tone.rgb/k*g*.9+tone.rgb*.045;return mix(c,min(r,vec3(1)),tone.a);}
float sd(int i,vec2 p){vec4 b=box[i],q=par[i];p-=b.xy;float c=cos(q.y),s=sin(q.y);p=vec2(c*p.x+s*p.y,-s*p.x+c*p.y);float r=min(q.x,min(b.z,b.w));vec2 d=abs(p)-b.zw+r;vec2 m=max(d,0.);float n=pow(pow(m.x,2.4)+pow(m.y,2.4),1./2.4);return min(max(d.x,d.y),0.)+n-r;}
float smin(float a,float b,float k){float h=max(k-abs(a-b),0.)/k;return min(a,b)-h*h*k*.25;}
float D(int l,vec2 p){if(l==0)return sd(0,p);if(l==1)return sd(1,p);if(l==3)return sd(7,p);float d=sd(2,p);for(int i=3;i<7;i++)if(par[i].z>.01)d=smin(d,sd(i,p),kk);return d;}
void main(){vec2 p=vec2(gl_FragCoord.x,res.y-gl_FragCoord.y)/px,sz=res/px;vec4 acc=vec4(0);
for(int l=0;l<4;l++){float al=l==0?par[0].z:l==1?par[1].z:l==2?par[2].z:par[7].z;if(al<.004)continue;
 float d=D(l,p);if(d>60.)continue;
 float sh=exp(-max(D(l,p-vec2(0,9)),0.)/15.)*.3*al;acc=vec4(0,0,0,sh)+acc*(1.-sh);
 float a=smoothstep(.7,-.7,d)*al;if(a<=0.)continue;
 vec2 n=vec2(D(l,p+vec2(.7,0))-D(l,p-vec2(.7,0)),D(l,p+vec2(0,.7))-D(l,p-vec2(0,.7)));n/=max(length(n),1e-4);
 float dep=-d,t=clamp(1.-dep/30.,0.,1.),lens=1.-sqrt(max(1.-t*t,0.));
 float kc=0.,k2=0.;if(l>1&&cp>0.){k2=cw(p,130.);kc=cw(p,54.);}else dv=vec2(0);vec2 q=p-n*lens*58.-dv*kc*.4;float ca=t*t*5.;
 vec3 bl=vec3(texture(B,(q-n*ca)/sz).r,texture(B,q/sz).g,texture(B,(q+n*ca)/sz).b);
 vec3 sp=vec3(texture(S,(q-n*ca)/sz).r,texture(S,q/sz).g,texture(S,(q+n*ca)/sz).b);
 vec3 c=mix(bl,sp,min(1.,smoothstep(.12,.75,t)*.7+kc*.4));float g=dot(c,vec3(.3,.59,.11));c=mix(vec3(g),c,1.35);
 float deep=smoothstep(0.,1.,1.-t*.75);
 c=lt>.5?mix(c,vec3(.97,.98,1.),.50*deep+.24):mix(c*.86,vec3(.07,.08,.10),.50*deep);
 float lm=dot(c,vec3(.3,.59,.11));if(lt<.5)c*=min(1.,mix(.36,.62,t*t)/max(lm,.001));else c=mix(c,vec3(.95),clamp((.66-lm)/.66,0.,1.)*.75);
 c=toned(c);c=mix(c,tin[l].rgb,tin[l].a*(.35+.5*t)*(l==2?smoothstep(5.,-5.,sd(2,p)):1.));
 if(look>0.){vec3 w=texture(B,p/sz).rgb;float wl=dot(w,vec3(.3,.59,.11));if(lt<.5)w=w*min(.62,.25/max(wl,.001))+vec3(.012,.014,.02);else w=mix(mix(w,vec3(.95),clamp((.7-wl)/.7,0.,1.)*.8),vec3(.92,.94,.97),.42);w=toned(w);c=mix(c,w,look*(1.-.6*t*(1.-look)));}
 float ndl=dot(n,normalize(L));float rim=smoothstep(1.9,.2,dep)*(1.-.8*look);
 c+=kc*(lt<.5?.075:.05)+k2*pow(t,3.)*.14;c+=rim*(.16+.84*pow(abs(ndl),2.6)+.75*k2)*(ndl<0.?1.:.6)*.85;c+=(1.-look)*pow(t,5.)*(.10+.22*max(-ndl,0.)+.10*max(ndl,0.));
 c+=.045*smoothstep(.25,-.55,(p.y-box[l==3?7:l].y)/max(box[l==3?7:l].w,1.));
 acc=vec4(clamp(c,0.,1.)*a,a)+acc*(1.-a);}
o=acc;}`;
function initGL() {
  gl = cv.getContext("webgl2", { alpha: true, premultipliedAlpha: true, antialias: false });
  if (!gl) return;
  const sh = (t, s) => {
    const x = gl.createShader(t);
    gl.shaderSource(x, s);
    gl.compileShader(x);
    if (!gl.getShaderParameter(x, gl.COMPILE_STATUS)) throw Error(gl.getShaderInfoLog(x));
    return x;
  };
  const P = gl.createProgram();
  gl.attachShader(P, sh(gl.VERTEX_SHADER, VS));
  gl.attachShader(P, sh(gl.FRAGMENT_SHADER, FS));
  gl.linkProgram(P);
  gl.useProgram(P);
  const b = gl.createBuffer();
  gl.bindBuffer(gl.ARRAY_BUFFER, b);
  gl.bufferData(gl.ARRAY_BUFFER, new Float32Array([-1, -1, 3, -1, -1, 3]), gl.STATIC_DRAW);
  const l = gl.getAttribLocation(P, "p");
  gl.enableVertexAttribArray(l);
  gl.vertexAttribPointer(l, 2, gl.FLOAT, false, 0, 0);
  for (const u of ["res", "px", "S", "B", "box", "par", "tin", "kk", "L", "lt", "look", "cu", "cp", "tone"])
    U[u] = gl.getUniformLocation(P, u);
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
    gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, 1, 1, 0, gl.RGBA, gl.UNSIGNED_BYTE, new Uint8Array([70, 80, 95, 255]));
    return t;
  };
  texS = T();
  texB = T();
  gl.uniform1i(U.S, 0);
  gl.uniform1i(U.B, 1);
}
async function backdrop(src) {
  if (!gl || !src) return;
  const i = new Image();
  i.src = src;
  await i.decode();
  const w = innerWidth,
    h = innerHeight,
    c = document.createElement("canvas");
  c.width = w / 2;
  c.height = h / 2;
  const x = c.getContext("2d");
  x.drawImage(i, 0, 0, c.width, c.height);
  x.filter = "blur(11px)";
  x.drawImage(i, -16, -16, c.width + 32, c.height + 32);
  gl.bindTexture(gl.TEXTURE_2D, texS);
  gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, gl.RGBA, gl.UNSIGNED_BYTE, i);
  gl.bindTexture(gl.TEXTURE_2D, texB);
  gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, gl.RGBA, gl.UNSIGNED_BYTE, c);
}
const bx = new Float32Array(32),
  pr = new Float32Array(32),
  tn = new Float32Array(16);
const put = (i, x, y, w, h, r, rot, al) => {
  bx.set([x, y, Math.max(w / 2, 0.5), Math.max(h / 2, 0.5)], i * 4);
  pr.set([r, rot, al, 0], i * 4);
};

// ---- кадр ----
const COL = [
  [1, 0.36, 0.38],
  [1, 0.66, 0.25],
  [0.3, 0.85, 0.45],
  [0.3, 0.66, 1],
];
function frame(now) {
  raf = 0;
  const gap = now - last;
  let dt = go1 ? 1 / 144 : cl(gap / 1000 || 0.016, 0.0005, 0.034);
  if (!go1 && gap > 0) gaps.push(gap);
  go1 = false;
  last = now;
  if (still) for (const s of all) s.set(s.t);
  else
    for (let i = 0; i < 4; i++) {
      for (const s of all) s.step(dt / 4);
      if (fly) fly.step(dt / 4);
    }
  if (gm) {
    growStep(dt);
    return;
  }
  if (fly && (fly.a <= 0 || fly.m <= 0 || still)) {
    fly.el.remove();
    fly = null;
  }
  draw();
  const run = all.some((s) => !s.idle) || fly || drag;
  if (closing && H.x < A.h * 1.18 && Math.abs(Y.x - A.y) < 5) {
    go1 = true;
    rate();
    finish();
    return;
  }
  if (run && vis) kick();
  else {
    go1 = true;
    rate();
  }
}
// Средняя частота кадров последних движений: видна в настройках
let go1 = true,
  gaps = [];
const rate = () => {
  if (gaps.length > 30) send({ cmd: "fps", v: Math.round((gaps.length * 1000) / gaps.reduce((a, b) => a + b, 0)) });
  gaps = [];
};
const kick = () => {
  if (!raf) raf = requestAnimationFrame(frame);
};
function draw() {
  const o = sm(A.h * 2, CH * 0.92, H.x),
    fl = Math.abs(Math.cos(RY.x)),
    lift = 1 + 0.07 * Math.sin(cl(RY.x, 0, Math.PI)),
    sp = cl(Math.hypot(DX.v, DY.v) / 7000, 0, 0.1),
    x = X.x + DX.x,
    y = Y.x + DY.x,
    rot = cl(DX.x * 0.0009, -0.3, 0.3);
  const w = W.x * (1 + sp) * lift * SQ.x,
    h = H.x * (1 - sp * 0.6) * lift * (2 - SQ.x),
    pk = PK.x * (closing ? o : 1),
    pull = cl(Math.hypot(DX.x, DY.x) / 150);
  const edge = vis ? (closing ? sm(A.h * 1.05, A.h * 1.9, H.x) : cl((H.x - A.h * 0.7) / 14)) : 0;
  put(0, X.x, Y.x - mix(0, 26, pk) + pull * 9, CW * mix(0.7, 0.86, pk) + pull * 22, CH * 0.96, 34, 0, pk * 0.75);
  put(1, X.x, Y.x - mix(0, 13, pk) + pull * 9, CW * mix(0.8, 0.93, pk) + pull * 20, CH * 0.985, 35, 0, pk * 0.9);
  put(2, x, y, Math.max(w * fl, 3), h, R.x, rot, closing ? edge : 1);
  let bmin = 1;
  for (let i = 0; i < 4; i++) put(3 + i, 0, 0, 1, 1, 1, 0, 0);
  if (fly) {
    put(7, fly.x, fly.y, Math.max(CW * fl2(fly), 3), CH, 36, fly.r, cl(fly.a) * fly.m);
    fly.el.style.transform = tf(fly.x, fly.y, fly.r, 1, fly.ry, 1, 1);
    fly.el.style.opacity = cl(fly.a * 1.3) * fly.m;
    fly.el.classList.toggle("turn", Math.cos(fly.ry) < 0);
  } else put(7, 0, 0, 1, 1, 1, 0, 0);
  tn.fill(0);
  if (drag || Math.abs(DX.x) > 2) {
    const g = cur && cur.it ? (DX.x < 0 ? 0 : 2) : -1,
      a = cl((Math.abs(DX.x) - 24) / 110);
    if (g >= 0) {
      tn.set([...COL[g], a * 0.75], 8);
      vt.textContent = g ? "Знаю" : "Не знаю";
      vt.style.opacity = a;
      vt.style.transform = `translate(${x - 170}px,${y - 15}px) rotate(${rot}rad)`;
    } else vt.style.opacity = 0;
  } else vt.style.opacity = 0;
  if (fly && fly.tint) tn.set([...fly.tint, 0.65], 12);
  if (cur) {
    cur.el.classList.toggle("turn", Math.cos(RY.x) < 0);
    cur.el.style.transform = ((u) => tf(x, y, rot, u, RY.x, u, 1))(EX.x > 0.01 ? 1 : Math.min(h / CH, w / CW));
    cur.el.style.opacity =
      cl(CF.x) * o * (1 - sm(0.1, 0.5, EX.x)) * (1 - cl((Math.abs(DX.x) - 24) / 80) * (cur.it ? 1 : 0));
    const rs = resting();
    cur.el.classList.toggle("rest", rs && !exp);
    inf.classList.toggle("rest", rs && exp);
    if (rs && !exp) cur.el.style.transform = `translate(${snap(X.t - CW / 2)}px,${snap(Y.t - CH / 2)}px)`;
    $(".ic", cur.el).style.pointerEvents = o > 0.9 && !exp ? "auto" : "none";
  }
  inf.style.opacity = vis ? sm(0.35, 0.85, EX.x) * cl(CF.x) : 0;
  inf.style.transform = inf.classList.contains("rest")
    ? `translate(${snap(X.t - IW / 2)}px,${snap(Y.t - H.t / 2)}px)`
    : `translate(${x - IW / 2}px,${y - h / 2}px)`;
  inf.style.clipPath = `inset(0 0 ${Math.max(0, EH - h)}px 0 round 34px)`;
  inf.style.pointerEvents = exp && !closing ? "auto" : "none";
  paint(bmin);
}
function paint(bmin, look = 0) {
  if (!gl) {
    fallback();
    return;
  }
  const d = devicePixelRatio,
    rw = Math.round(innerWidth * d),
    rh = Math.round(innerHeight * d);
  if (cv.width != rw || cv.height != rh) {
    cv.width = rw;
    cv.height = rh;
  }
  gl.viewport(0, 0, rw, rh);
  gl.clearColor(0, 0, 0, 0);
  gl.clear(gl.COLOR_BUFFER_BIT);
  if (!vis) return;
  gl.uniform2f(U.res, rw, rh);
  gl.uniform1f(U.px, d);
  gl.uniform1f(U.lt, document.body.classList.contains("light") ? 1 : 0);
  gl.uniform1f(U.kk, mix(40, 5, bmin));
  gl.uniform1f(U.look, look);
  gl.uniform4f(U.tone, ...tintOf(S.set && S.set.tint)[1]);
  gl.uniform4f(U.cu, pX, pY, CX.x, CY.x);
  gl.uniform1f(U.cp, gm || CP.x < 0.004 ? 0 : cl(CP.x));
  gl.uniform2f(U.L, TX.x, TY.x - 0.35);
  gl.uniform4fv(U.box, bx);
  gl.uniform4fv(U.par, pr);
  gl.uniform4fv(U.tin, tn);
  gl.activeTexture(gl.TEXTURE0);
  gl.bindTexture(gl.TEXTURE_2D, texS);
  gl.activeTexture(gl.TEXTURE1);
  gl.bindTexture(gl.TEXTURE_2D, texB);
  gl.activeTexture(gl.TEXTURE0);
  // Рисуем только там, где есть стекло и его тень: размер окна на скорость не влияет
  let x0 = 1e9,
    y0 = 1e9,
    x1 = -1e9,
    y1 = -1e9;
  for (let i = 0; i < 8; i++) {
    if (pr[i * 4 + 2] < 0.004) continue;
    const [x, y, w, h] = bx.subarray(i * 4, i * 4 + 4),
      c = Math.abs(Math.cos(pr[i * 4 + 1])),
      s = Math.abs(Math.sin(pr[i * 4 + 1])),
      a = w * c + h * s + 72,
      b = w * s + h * c + 72;
    x0 = Math.min(x0, x - a);
    x1 = Math.max(x1, x + a);
    y0 = Math.min(y0, y - b);
    y1 = Math.max(y1, y + b);
  }
  if (x1 < x0) return;
  gl.enable(gl.SCISSOR_TEST);
  gl.scissor(Math.floor(x0 * d), Math.floor(rh - y1 * d), Math.ceil((x1 - x0) * d) + 1, Math.ceil((y1 - y0) * d) + 1);
  gl.drawArrays(gl.TRIANGLES, 0, 3);
  gl.disable(gl.SCISSOR_TEST);
}
// Карточка замерла: ставим её ровно по пикселям экрана и без 3D, иначе видеокарта размывает буквы
const snap = (v) => Math.round(v * devicePixelRatio) / devicePixelRatio,
  near = (s, e) => Math.abs(s.x - s.t) < e && Math.abs(s.v) < e * 40,
  resting = () =>
    !drag &&
    !closing &&
    vis &&
    near(X, 0.6) &&
    near(Y, 0.6) &&
    near(W, 0.8) &&
    near(H, 0.8) &&
    near(DX, 0.3) &&
    near(DY, 0.3) &&
    near(RY, 0.012) &&
    near(SQ, 0.004) &&
    near(EX, 0.01) &&
    near(CF, 0.01);
const fl2 = (f) => Math.abs(Math.cos(f.ry)),
  tf = (x, y, r, sy, ry, sx) =>
    `translate(${x - CW / 2}px,${y - CH / 2}px) rotate(${r}rad) perspective(1100px) scale(${sx},${sy}) rotateY(${ry}rad)`;
function fallback() {
  const c = cv.getContext("2d");
  if (!c) return;
  const d = devicePixelRatio;
  cv.width = innerWidth * d;
  cv.height = innerHeight * d;
  if (!vis) return;
  c.scale(d, d);
  for (const i of [0, 1, 2, 3, 4, 5, 6, 7]) {
    const [x, y, w, h] = bx.subarray(i * 4),
      [r, rot, a] = pr.subarray(i * 4);
    if (a < 0.01) continue;
    c.save();
    c.globalAlpha = a;
    c.translate(x, y);
    c.rotate(rot);
    c.beginPath();
    c.roundRect(-w, -h, w * 2, h * 2, Math.min(r, w, h));
    c.fillStyle = document.body.classList.contains("light") ? "rgba(248,249,252,.94)" : "rgba(38,40,46,.94)";
    c.fill();
    c.strokeStyle = "rgba(255,255,255,.35)";
    c.stroke();
    c.restore();
  }
}
