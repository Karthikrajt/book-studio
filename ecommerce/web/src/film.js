import { FLOW, flowUrl, frameUrl, loadOrder, nearestLoaded } from './walk.js';

// Draws the doors' film on a canvas. Between two pictures it moves every part of them along its own path (the map in
// flow.webp says where), so a slow scroll glides and doesn't step. Without WebGL it shows the nearest picture.

const POINTS = 'attribute vec2 p; varying vec2 uv; void main(){ uv = vec2(p.x, 1.0 - p.y); gl_Position = vec4(p * 2.0 - 1.0, 0.0, 1.0); }';
const PAINT = `precision highp float;
varying vec2 uv;
uniform sampler2D a, b, flow;
uniform float t;
uniform vec2 spot, tile, sheet;
float inside(vec2 p) { vec2 s = step(0.0, p) * step(p, vec2(1.0)); return s.x * s.y + 0.001; }
void main() {
  vec2 at = (spot * tile + 0.5 + uv * (tile - 1.0)) / sheet;
  vec2 move = (texture2D(flow, at).rg * 255.0 - 128.0) / 127.0 * ${FLOW.range};
  vec2 p = uv - move * t, q = uv + move * (1.0 - t);
  float mixing = clamp((t - 0.5) * 1.6 + 0.5, 0.0, 1.0);
  float wa = (1.0 - mixing) * inside(p), wb = mixing * inside(q);
  gl_FragColor = vec4((texture2D(a, p).rgb * wa + texture2D(b, q).rgb * wb) / (wa + wb), 1.0);
}`;

function webglPainter(canvas) {
  const gl = canvas.getContext('webgl', { alpha: false, antialias: false, depth: false });
  if (!gl) return null;
  const program = gl.createProgram();
  for (const [kind, code] of [[gl.VERTEX_SHADER, POINTS], [gl.FRAGMENT_SHADER, PAINT]]) {
    const shader = gl.createShader(kind);
    gl.shaderSource(shader, code);
    gl.compileShader(shader);
    gl.attachShader(program, shader);
  }
  gl.linkProgram(program);
  gl.useProgram(program);
  gl.bindBuffer(gl.ARRAY_BUFFER, gl.createBuffer());
  gl.bufferData(gl.ARRAY_BUFFER, new Float32Array([0, 0, 1, 0, 0, 1, 1, 1]), gl.STATIC_DRAW);
  const point = gl.getAttribLocation(program, 'p');
  gl.enableVertexAttribArray(point);
  gl.vertexAttribPointer(point, 2, gl.FLOAT, false, 0, 0);
  const at = Object.fromEntries(['a', 'b', 'flow', 't', 'spot', 'tile', 'sheet'].map(n => [n, gl.getUniformLocation(program, n)]));

  const upload = (unit, texture, picture) => {
    gl.activeTexture(gl.TEXTURE0 + unit);
    gl.bindTexture(gl.TEXTURE_2D, texture);
    gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, gl.RGBA, gl.UNSIGNED_BYTE, picture);
  };
  const newTexture = unit => {
    const texture = gl.createTexture();
    gl.activeTexture(gl.TEXTURE0 + unit);
    gl.bindTexture(gl.TEXTURE_2D, texture);
    for (const side of [gl.TEXTURE_WRAP_S, gl.TEXTURE_WRAP_T]) gl.texParameteri(gl.TEXTURE_2D, side, gl.CLAMP_TO_EDGE);
    for (const size of [gl.TEXTURE_MIN_FILTER, gl.TEXTURE_MAG_FILTER]) gl.texParameteri(gl.TEXTURE_2D, size, gl.LINEAR);
    return texture;
  };
  // Three pictures stay on the graphics chip, so going on to the next pair sends only one.
  const slots = [0, 1, 2].map(unit => ({ unit, texture: newTexture(unit), n: -1, used: 0 }));
  const flow = newTexture(3);
  let clock = 0;
  let tiles = 0;
  const unitOf = (n, picture) => {
    let slot = slots.find(s => s.n === n);
    if (!slot) {
      slot = slots.reduce((old, s) => (s.used < old.used ? s : old));
      upload(slot.unit, slot.texture, picture);
      slot.n = n;
    }
    slot.used = ++clock;
    return slot.unit;
  };
  gl.uniform1i(at.flow, 3);
  return {
    smooth: () => tiles > 0,
    setFlow(sheet) {
      const [long, short] = FLOW.tile;
      const tile = canvas.width > canvas.height ? [long, short] : [short, long];
      upload(3, flow, sheet);
      gl.uniform2f(at.tile, ...tile);
      gl.uniform2f(at.sheet, sheet.width, sheet.height);
      tiles = FLOW.columns;
    },
    paint(n, one, two, t) {
      gl.uniform1i(at.a, unitOf(n, one));
      gl.uniform1i(at.b, two ? unitOf(n + 1, two) : unitOf(n, one));
      gl.uniform1f(at.t, two ? t : 0);
      gl.uniform2f(at.spot, n % FLOW.columns, Math.floor(n / FLOW.columns));
      gl.drawArrays(gl.TRIANGLE_STRIP, 0, 4);
    },
  };
}

function plainPainter(canvas) {
  const pen = canvas.getContext('2d');
  return pen && { smooth: () => false, setFlow() {}, paint: (n, one) => pen.drawImage(one, 0, 0, canvas.width, canvas.height) };
}

const AHEAD = 12; // pictures kept ready on the side the visitor is going to
const BEHIND = 5;
const KEEP = 16; // farther ones are let go, except every 16th, which a fast jump can show

/** Fetches every picture once, but keeps only those near the visitor unpacked: all of them would fill a phone's memory. */
export function playFilm(canvas, set, onFail) {
  const painter = webglPainter(canvas) || plainPainter(canvas);
  if (!painter) return null;
  const files = new Array(set.count);
  const ready = new Array(set.count);
  const opening = new Set();
  const stopped = new AbortController();
  let alive = true;
  let failed = 0;
  let got = 0;
  let place = 0;
  let way = 1;
  let shown = '';

  const fail = () => { if (alive) onFail(); };
  canvas.addEventListener('webglcontextlost', fail, { once: true });

  const draw = () => {
    let n = Math.min(set.count - 1, Math.floor(place));
    let t = place - n;
    const pair = painter.smooth() && t > 0 && ready[n] && ready[n + 1];
    if (!pair) {
      n = nearestLoaded(ready, Math.round(place));
      t = 0;
    }
    const now = `${n}+${t.toFixed(3)}`;
    if (n < 0 || now === shown) return;
    shown = now;
    painter.paint(n, ready[n], pair ? ready[n + 1] : null, t);
    canvas.dataset.frame = Math.round(n + t);
    canvas.dataset.place = now;
  };

  const near = n => {
    const d = (n - place) * way;
    return d >= -BEHIND && d <= AHEAD;
  };
  const unpack = () => {
    ready.forEach((picture, n) => {
      if (picture && Math.abs(n - place) > KEEP && n % 16) {
        picture.close();
        ready[n] = undefined;
      }
    });
    while (alive && opening.size < 3) {
      let best = -1;
      for (let n = 0; n < set.count; n++)
        if (files[n] && !ready[n] && !opening.has(n) && (near(n) || n % 16 === 0) &&
          (best < 0 || Math.abs(n - place) < Math.abs(best - place))) best = n;
      if (best < 0) return;
      opening.add(best);
      createImageBitmap(files[best])
        .then(picture => { if (alive) ready[best] = picture; else picture.close(); }, () => { files[best] = undefined; })
        .finally(() => {
          opening.delete(best);
          if (!alive) return;
          draw();
          unpack();
        });
    }
  };

  // Some places that show the page inside a frame refuse fetch, but still allow pictures.
  const asPicture = url => new Promise((done, fail) => {
    const picture = new Image();
    picture.crossOrigin = 'anonymous';
    picture.onload = () => done(picture);
    picture.onerror = fail;
    picture.src = url;
  });
  const fetchFile = url =>
    fetch(url, { signal: stopped.signal, priority: 'low' })
      .then(r => (r.ok ? r.blob() : Promise.reject(r.status)))
      .catch(e => (e instanceof TypeError ? asPicture(url) : Promise.reject(e)));
  const order = loadOrder(set.count);
  const next = () => {
    const n = order.shift();
    if (n === undefined || !alive) return;
    fetchFile(frameUrl(set, n)).then(file => {
      if (!alive) return;
      files[n] = file;
      canvas.dataset.loaded = ++got;
      unpack();
      next();
    }, () => {
      failed += 1;
      // The film can't be fetched: the page shows the still pictures instead.
      if (failed >= 4) fail();
      else next();
    });
  };
  canvas.dataset.loaded = 0;
  const start = () => {
    for (let i = 0; i < 6; i++) next();
    // Without the map the film still works, only less smoothly.
    fetchFile(flowUrl(set))
      .then(file => createImageBitmap(file, { colorSpaceConversion: 'none', premultiplyAlpha: 'none' }))
      .then(sheet => {
        if (!alive) return;
        painter.setFlow(sheet);
        canvas.dataset.smooth = painter.smooth();
        draw();
      })
      .catch(() => {});
  };
  if (document.readyState === 'complete') start();
  else window.addEventListener('load', start, { once: true });

  return {
    show(to) {
      if (to !== place) way = to > place ? 1 : -1;
      place = to;
      draw();
      unpack();
    },
    stop() {
      alive = false;
      stopped.abort();
      window.removeEventListener('load', start);
      ready.forEach(picture => picture?.close());
    },
  };
}
