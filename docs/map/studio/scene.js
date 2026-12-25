// One transparent surface for the whole plan, a second for the rotating inspector.
// The Blender export stores triangles with signed 16-bit coordinates and baked RGB.
function createSurface(canvas) {
  const gl = canvas.getContext('webgl', { alpha: true, antialias: true });
  if (!gl) return null;
  const program = gl.createProgram();
  function compile(type, source) {
    const shader = gl.createShader(type);
    gl.shaderSource(shader, source);
    gl.compileShader(shader);
    if (!gl.getShaderParameter(shader, gl.COMPILE_STATUS)) throw Error(gl.getShaderInfoLog(shader));
    gl.attachShader(program, shader);
  }
  compile(
    gl.VERTEX_SHADER,
    `
    attribute vec3 position, paint;
    uniform vec2 origin, scale, yaw, pitch;
    varying vec3 color;
    void main(){
      vec2 xy = vec2(dot(position.xy, vec2(yaw.x,-yaw.y)),dot(position.xy,yaw.yx));
      float height = dot(vec2(xy.y,position.z),pitch.yx);
      float depth = dot(vec2(xy.y,-position.z),pitch);
      float w = 1.0 + depth * 0.185;
      gl_Position = vec4(origin*w + scale*vec2(xy.x,height),depth,w);
      color = paint;
    }`,
  );
  compile(
    gl.FRAGMENT_SHADER,
    `
    precision mediump float;
    varying vec3 color;
    void main(){gl_FragColor=vec4(color,1.0);}`,
  );
  gl.linkProgram(program);
  if (!gl.getProgramParameter(program, gl.LINK_STATUS)) throw Error(gl.getProgramInfoLog(program));
  gl.useProgram(program);
  gl.enable(gl.DEPTH_TEST);
  const uniform = (name) => gl.getUniformLocation(program, name);
  const origin = uniform('origin'),
    scale = uniform('scale'),
    yaw = uniform('yaw'),
    pitch = uniform('pitch');
  const position = gl.getAttribLocation(program, 'position'),
    paint = gl.getAttribLocation(program, 'paint');
  gl.enableVertexAttribArray(position);
  gl.enableVertexAttribArray(paint);
  const buffers = new Map();
  return (items, w, h) => {
    if (!w || !h) return;
    const pixel = Math.min(2, Math.max(1, devicePixelRatio), 4096 / w, 4096 / h);
    const width = Math.round(w * pixel),
      height = Math.round(h * pixel);
    if (canvas.width !== width || canvas.height !== height) {
      canvas.width = width;
      canvas.height = height;
      gl.viewport(0, 0, width, height);
    }
    gl.clear(gl.COLOR_BUFFER_BIT | gl.DEPTH_BUFFER_BIT);
    for (const { mesh, x, y, size, turn, tilt } of items) {
      if (!mesh?.vertices) continue;
      if (!buffers.has(mesh)) {
        const buffer = gl.createBuffer();
        gl.bindBuffer(gl.ARRAY_BUFFER, buffer);
        gl.bufferData(gl.ARRAY_BUFFER, mesh.vertices, gl.STATIC_DRAW);
        buffers.set(mesh, buffer);
      }
      gl.bindBuffer(gl.ARRAY_BUFFER, buffers.get(mesh));
      gl.vertexAttribPointer(position, 3, gl.FLOAT, false, 24, 0);
      gl.vertexAttribPointer(paint, 3, gl.FLOAT, false, 24, 12);
      gl.uniform2f(origin, (2 * x) / w - 1, 1 - (2 * y) / h);
      gl.uniform2f(scale, (2 * size) / w, (2 * size) / h);
      const a = mesh.yaw + turn,
        p = mesh.pitch + tilt;
      gl.uniform2f(yaw, Math.cos(a), Math.sin(a));
      gl.uniform2f(pitch, Math.cos(p), Math.sin(p));
      gl.drawArrays(gl.TRIANGLES, 0, mesh.vertices.length / 6);
    }
  };
}

async function decodeMesh(mesh) {
  const bytes = Uint8Array.from(atob(mesh.packed), (c) => c.charCodeAt(0));
  const stream = new Blob([bytes]).stream().pipeThrough(new DecompressionStream('gzip'));
  const data = new DataView(await new Response(stream).arrayBuffer());
  const vertices = new Float32Array((data.byteLength / 9) * 6);
  for (let i = 0, j = 0; i < data.byteLength; i += 9) {
    for (let k = 0; k < 3; k++) vertices[j++] = data.getInt16(i + 2 * k, true) / 32000;
    for (let k = 0; k < 3; k++) vertices[j++] = data.getUint8(i + 6 + k) / 255;
  }
  mesh.vertices = vertices;
}

function createWorkshop({ info, planNodes, edges, status, labels, open, escapeText }) {
  const root = document.getElementById('workshop');
  const $ = (selector) => root.querySelector(selector);
  const view = $('.ws-stage'),
    world = $('.ws-plane'),
    slot = $('.ws-slots'),
    canvas = $('canvas');
  const orbit = document.getElementById('wsOrbit'),
    preview = document.getElementById('insOrbitSvg');
  const meshes = {},
    items = [],
    anchors = [],
    reduce = matchMedia('(prefers-reduced-motion: reduce)');
  let draw,
    drawDetail,
    loaded = false,
    zoom = 1,
    tx = 0,
    ty = 0,
    drag,
    raf = 0,
    ax = 0,
    ay = 0,
    selected = '';
  const svg = (d, size = 20) =>
    '<svg width="' +
    size +
    '" height="' +
    size +
    '" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round"><path d="' +
    d +
    '"/></svg>';
  const icons = {
    code: '<svg width="17" height="17" viewBox="0 0 18 18"><path fill="currentColor" d="M9 2 16 9 9 16 2 9Z"/></svg>',
    done: svg('M3 12l6 6L21 5', 18),
    active:
      '<svg width="18" height="18" viewBox="0 0 20 20"><circle cx="10" cy="10" r="7.5" fill="none" stroke="currentColor" stroke-width="1.5"/><path d="M10 2.5a7.5 7.5 0 1 0 0 15Z" fill="currentColor"/></svg>',
    owner: svg('M3 4h18v13H3ZM12 17v4M7 21h10', 18),
    future: svg('M12 3a9 9 0 1 1 0 18a9 9 0 1 1 0-18', 17),
  };

  const state = (id) => info[id].st || status.get(info[id].node) || 'future';
  const colors = ['#ff9952', '#66b7ff', '#53d6ba'];
  const portraits = {
    'plan-root': 'district',
    'yard-overview': 'lot',
    'yard-school': 'school',
    'yard-niva': 'crates',
    'yard-hud': 'gauge',
    't-key': 'wheel',
    'yard-pc': 'screen',
    'next-district': 'district',
    'phys-overview': 'physics',
    'phys-t-pistol': 'target',
    'phys-t-duel': 'duel',
    'phys-t-niva': 'niva',
    'phys-t-fall': 'body',
    'phys-pc': 'screen',
    'feel-overview': 'audio',
    'feel-steps': 'shoe',
    'feel-perf': 'gauge',
    'feel-pc-node': 'sound',
    'feel-pc': 'screen',
  };
  const short = {
    'yard-hud': 'In-car hints',
    'phys-t-duel': 'Duel',
    'yard-pc': 'Courtyard review',
    'phys-pc': 'Engine choice',
    'next-combat': 'Weapons and police',
  };
  // Pins use local coordinates within a row. Extra steps need no geometry.
  const rows = [
    {
      key: 'yard',
      next: 'next-district',
      model: 'lot',
      size: 301,
      dy: -34,
      pins: {
        'yard-school': [485, -84, 'L531 -130H741L781 -90H873'],
        'yard-niva': [644, -21, 'L698 -30H873'],
        'yard-hud': [580, -10, 'L649 30H873'],
        't-key': [547, 32, 'L605 90H754 M838 90H873'],
      },
    },
    {
      key: 'phys',
      next: 'next-combat',
      model: 'physics',
      size: 249,
      dy: -31,
      pins: {
        'phys-t-pistol': [551, -88, 'L531 -110V-142H735L787 -90H873'],
        'phys-t-duel': [592, -84, 'L666 -30H873'],
        'phys-t-niva': [565, -21, 'L638 30H873'],
        'phys-t-fall': [581, 36, 'L654 90H873'],
      },
    },
    {
      key: 'feel',
      next: 'next-assets',
      model: 'audio',
      size: 246,
      dy: -22,
      pins: {
        'feel-pc-node': [608, -62, 'L676 -60H873'],
        'feel-steps': [478, -48, 'L645 0H873'],
        'feel-perf': [622, 16, 'L679 60H873'],
      },
    },
  ];
  let height = 960;
  $('.ws-key').innerHTML = Object.entries(labels)
    .map(([key, [label]]) => '<span>' + icons[key] + escapeText(label) + '</span>')
    .join('');
  function at(cl, x, y, html, w, id, i = 0) {
    const el = document.createElement(id ? 'button' : 'div');
    el.className = cl;
    el.style.cssText = 'left:' + x + 'px;top:' + y + 'px;--color:' + colors[i] + ';' + (w ? 'width:' + w + 'px;' : '');
    if (id) {
      el.dataset.wsId = id;

      el.setAttribute('aria-label', info[id].title + (info[id].st ? ', ' + labels[state(id)][0] : ''));
      if (['hit', 'sceneBtn'].includes(cl.split(' ')[0])) el.tabIndex = -1;
      else {
        el.classList.add('ws-node');
        el.dataset.task = id;
      }
      el.addEventListener('click', () => open(id));
      el.addEventListener('pointerenter', () => mark(id));
      el.addEventListener('pointerleave', () => mark(''));
      el.addEventListener('focus', () => mark(id));
      el.addEventListener('blur', () => mark(''));
    }
    el.innerHTML = html;
    (['light', 'shade'].includes(cl) ? $('.ws-under') : slot).append(el);
    return el;
  }
  function mark(id) {
    if (selected === id) return;
    selected = id;
    world.querySelectorAll('[data-ws-id]').forEach((el) => el.classList.toggle('lit', el.dataset.wsId === id));
  }
  function line(d, color = '#687480', dash = '', width = 1.9, id = '', i = 0) {
    const p = document.createElementNS('http://www.w3.org/2000/svg', 'path');
    p.setAttribute('d', d);
    p.setAttribute('stroke', color);
    p.setAttribute('fill', 'none');
    p.setAttribute('stroke-width', width);
    p.setAttribute('stroke-linejoin', 'round');
    if (dash) p.setAttribute('stroke-dasharray', dash);
    if (id) {
      p.dataset.wsId = id;
      p.style.setProperty('--color', colors[i]);
      if (state(id) !== 'active') p.classList.add('inactive');
    }
    $(id ? '.ws-front' : '.ws-back').append(p);
    return p;
  }
  function link(x, y, X, Y, k = 0.5, dash = false) {
    const r = Math.min(14, Math.abs(Y - y) / 2, Math.abs(X - x) / 4),
      s = Y < y ? -1 : 1,
      h = x + (X - x) * k;
    line(
      'M' +
        x +
        ' ' +
        y +
        ' H' +
        (h - r) +
        ' q' +
        r +
        ' 0 ' +
        r +
        ' ' +
        s * r +
        ' V' +
        (Y - r * s) +
        ' q0 ' +
        r * s +
        ' ' +
        r +
        ' ' +
        r * s +
        ' H' +
        X,
      dash ? '#58636e' : '#707c87',
      dash ? '6 6' : '',
    );
  }
  function arrow(x, y, down = false) {
    line(
      down ? 'M' + (x - 6) + ' ' + (y - 7) + 'l6 7 6-7' : 'M' + (x - 7) + ' ' + (y - 6) + 'l7 6-7 6',
      '#85919c',
      '',
      2,
    );
  }

  function scene(key, x, y, size, id, i, active) {
    at('light', x, y, '');
    const shade = at('shade', x, y + size * 0.31, '', size * 1.16);
    shade.style.height = size * 0.34 + 'px';
    const area = at('sceneBtn', x, y, '', size, id, i);
    area.style.height = (key === 'steering' ? 1 : 0.73) * size + 'px';
    const item = { key, x, y, size, active };
    items.push(item);
    return item;
  }
  function task(i, id, y, origin, model, pin) {
    const st = state(id),
      hot = st === 'active',
      tone = hot ? colors[i] : '#b3bfcc';
    const kind = hot ? 'active' : 'inactive';
    if (pin) {
      const [px, py, wire] = pin;
      const path = line('M' + px + ' ' + py + ' ' + wire, tone, '', hot ? 2.3 : 1.7, id, i);
      path.setAttribute('transform', 'translate(0 ' + origin + ')');
      const button = at('hit ' + kind, px, origin + py, '', 0, id, i);
      button.style.setProperty('--t', tone);
      anchors.push({ model, px, py: origin + py, button, path, wire, origin });
    } else {
      line('M540 ' + (y - 16) + 'V' + y + 'H870', tone, '', 1.7, id, i);
    }
    at('task ' + kind, 1002, y, icons[st] + escapeText(short[id] || info[id].title), 264, id, i);
  }
  function result(i, id, x, y, kind) {
    const { badge, title, sub } = info[id];
    // Archived worlds can still use the original badge labels.
    const st = ['Your input', 'От вас'].includes(badge) ? 'owner' :
      ['In code', 'В коде'].includes(badge) ? 'code' : 'future';
    const caption = st === 'owner' ? labels.owner[0] : badge;
    const cap = '<span class="cap">' + icons[st] + escapeText(caption) + '</span>';
    at(kind, x, y, cap + escapeText(short[id] || title) + '<small>' + escapeText(sub) + '</small>', 0, id, i);
  }
  function layout() {
    for (const [x, t] of [
      [143, 'Project'],
      [537, 'Tracks'],
      [1002, 'Tasks and scenes'],
      [1387, 'PC checks'],
      [1743, 'Next steps'],
    ])
      at('axis', x, 31, t);
    const positions = new Map();
    let extra = 0;
    rows.forEach((row, i) => {
      row.y = [197, 492, 790][i] + extra;
      row.more = planNodes.filter((n) => n.kind === 'step' && n.id.startsWith(row.key + '-') && !row.pins[n.id]);
      if (row.more.length) extra += row.more.length * 60 + 28;
      positions.set(row.key + '-pc', row.y);
      positions.set(row.next, row.y);
    });
    height = 960 + extra;
    world.style.height = height + 'px';
    const mid = height / 2 - 28;
    scene('district', 143, mid, 179, 'plan-root', 0, false);
    at('ws-root', 143, mid + 136, escapeText(info['plan-root'].title), 0, 'plan-root');
    rows.forEach(({ key, next, y, model, size, dy, pins, more }, i) => {
      const hub = key + '-overview',
        gate = key + '-pc';
      const ids = Object.keys(pins);
      link(227, mid + 5, 505, i === 1 ? y + 1 : y - 19, 0.27);
      const item = scene(
        model,
        540,
        y + dy,
        size,
        hub,
        i,
        ids.some((id) => info[id] && state(id) === 'active'),
      );
      at('title', 540, y + 118, '<b>0' + (i + 1) + '</b>' + escapeText(info[hub].title), 0, hub, i);
      if (key === 'yard' && info['t-key']) scene('steering', 797, y + 90, 76, 't-key', i, state('t-key') === 'active');
      ids.forEach((id, j) => {
        if (!info[id]) return;
        const top = y + (j - (ids.length - 1) / 2) * 60;
        task(i, id, top, y, item, pins[id]);
        link(1134, top, 1261, y, 0.38 + 0.075 * j);
      });
      more.forEach(({ id }, j) => {
        const top = y + 180 + 60 * j;
        task(i, id, top, y, item);
        link(1134, top, 1261, y, 0.8);
      });
      result(i, gate, 1387, y, 'check');
      result(i, next, 1743, y, 'next');
      arrow(1260, y);
      arrow(1623, y);
    });
    for (const [from, to] of edges) {
      if (!from.endsWith('-pc') || !to.startsWith('next-')) continue;
      const a = positions.get(from),
        b = positions.get(to);
      if (a && b) link(1513, a, 1626, b, a < b ? 0.32 : 0.69, true);
    }
  }
  function project() {
    const w = view.clientWidth,
      h = view.clientHeight;
    const scale = Math.min(w / 1920, h / height);
    const k = scale * zoom;
    world.style.transform =
      'translate(' + (w / 2 - 960 * k + tx) + 'px,' + (h / 2 - (height / 2) * k + ty) + 'px) scale(' + k + ')';
    $('output').textContent = Math.round(zoom * 100) + '%';
    view.style.backgroundPosition = tx + 'px ' + ty + 'px';
  }
  // Mirror the vertex shader to keep each callout on its mesh as the camera moves.
  function projectPoint(o, v, a, b) {
    const u = v[0] * Math.cos(a) - v[1] * Math.sin(a),
      t = v[0] * Math.sin(a) + v[1] * Math.cos(a);
    const z = t * Math.cos(b) - v[2] * Math.sin(b),
      f = o.size / (1 + 0.185 * z);
    return [o.x + u * f, o.y - (t * Math.sin(b) + v[2] * Math.cos(b)) * f, z];
  }
  function anchor({ model: o, px, py, button: pin, path, wire, origin }) {
    const { yaw, pitch, vertices } = o.mesh;
    let best = Infinity,
      point;
    for (let j = 0; j < vertices.length; j += 6) {
      const v = vertices.subarray(j, j + 3),
        [x, y, z] = projectPoint(o, v, yaw, pitch);
      const score = (px - x) ** 2 + (py - y) ** 2 + z * 55;
      if (score < best) {
        point = v;
        best = score;
      }
    }
    const [x, y] = projectPoint(o, point, yaw, pitch);
    (o.pins ??= []).push({ pin, path, wire, point, origin, dx: px - x, dy: py - y });
  }
  function paint() {
    raf = 0;
    if (!draw || root.hidden) return;
    for (const o of items)
      for (const p of o.pins || []) {
        let [x, y] = projectPoint(o, p.point, o.mesh.yaw + ax, o.mesh.pitch + ay);
        x += p.dx;
        y += p.dy;
        p.pin.style.left = x + 'px';
        p.pin.style.top = y + 'px';
        p.path.setAttribute('d', 'M' + x + ' ' + (y - p.origin) + ' ' + p.wire);
      }
    draw(
      items.map((o) => ({ ...o, turn: ax, tilt: ay })),
      1920,
      height,
    );
  }
  function queue() {
    if (!raf) raf = requestAnimationFrame(paint);
  }
  function reset() {
    zoom = 1;
    tx = ty = ax = ay = 0;
    project();
    queue();
  }
  function zoomBy(amount, x = 0, y = 0) {
    const z = Math.max(0.72, Math.min(2.6, zoom * amount));
    tx = x + ((tx - x) * z) / zoom;
    ty = y + ((ty - y) * z) / zoom;
    zoom = z;
    project();
  }

  function fallback() {
    draw = null;
    canvas.hidden = true;
    const stills = JSON.parse(document.getElementById('studio-stills').textContent);
    const layer = $('.ws-stills');
    layer.replaceChildren();
    for (const { key, x, y, size, active } of items) {
      const image = document.createElement('img');
      image.style.cssText = 'left:' + x + 'px;top:' + y + 'px;width:' + (size * 4) / 3 + 'px;';
      if (!active) image.style.filter = 'grayscale(1)';
      image.src = stills[key];
      layer.append(image);
    }
    root.dataset.ready = 'flat';
  }
  async function init() {
    loaded = true;
    layout();
    try {
      const render = createSurface(canvas);
      if (!render || !window.DecompressionStream) return fallback();
      const raw = JSON.parse(document.getElementById('studio-models').textContent);
      await Promise.all(
        Object.entries(raw).map(async ([key, [yaw, pitch, packed]]) => {
          const mesh = (meshes[key] = { yaw: (yaw * Math.PI) / 180, pitch: (pitch * Math.PI) / 180, packed });
          await decodeMesh(mesh);
        }),
      );
      if (canvas.hidden) return;
      for (const item of items) {
        item.mesh = meshes[item.key];
        if (item.active) continue;
        const v = item.mesh.vertices;
        for (let k = 3; k < v.length; k += 6) {
          const gray = v[k] * 0.3 + v[k + 1] * 0.59 + v[k + 2] * 0.11;
          v[k] = v[k + 1] = v[k + 2] = gray;
        }
      }
      anchors.forEach(anchor);
      draw = render;
      paint();
      root.dataset.ready = 'true';
    } catch (error) {
      console.warn('Static scenes', error);
      fallback();
    }
  }
  canvas.addEventListener('webglcontextlost', fallback);
  $('.ws-focus').onclick = (e) => e.currentTarget.setAttribute('aria-pressed', world.classList.toggle('focusOnly'));
  root
    .querySelectorAll('[data-scale]')
    .forEach((b) => (b.onclick = () => (b.dataset.scale === 'reset' ? reset() : zoomBy(+b.dataset.scale))));
  view.onwheel = (e) => {
    e.preventDefault();
    const r = view.getBoundingClientRect();
    zoomBy(
      Math.exp(-Math.max(-250, Math.min(250, e.deltaY * (e.deltaMode ? 16 : 1))) * 0.0017),
      e.clientX - r.left - r.width / 2,
      e.clientY - r.top - r.height / 2,
    );
  };
  view.onpointerdown = (e) => {
    if (!e.button) drag = { x: e.clientX, y: e.clientY, tx, ty };
  };
  view.onpointermove = (e) => {
    if (drag) {
      let dx = e.clientX - drag.x,
        dy = e.clientY - drag.y;
      if (!drag.active && Math.hypot(dx, dy) < 6) return;
      drag.active = true;
      view.setPointerCapture(e.pointerId);
      view.classList.add('dragging');
      tx = drag.tx + dx;
      ty = drag.ty + dy;
      project();
    } else if (!reduce.matches) {
      const r = view.getBoundingClientRect();
      ax = ((e.clientX - r.left) / r.width - 0.5) * 0.115;
      ay = (0.5 - (e.clientY - r.top) / r.height) * 0.063;
      queue();
    }
  };
  view.onpointerup =
    view.onpointercancel =
    view.onlostpointercapture =
      () => {
        drag = null;
        view.classList.remove('dragging');
      };
  view.onpointerleave = () => {
    if (!drag?.active) view.onpointerup();
  };
  view.onkeydown = (e) => {
    if (e.ctrlKey || e.altKey || e.metaKey) return;
    if (e.key === '0') reset();
    if (e.key === '+' || e.key === '=') zoomBy(1.2);
    if (e.key === '-') zoomBy(1 / 1.2);

    if (e.key.startsWith('Arrow')) {
      e.preventDefault();
      tx += { ArrowLeft: 60, ArrowRight: -60 }[e.key] || 0;
      ty += { ArrowUp: 60, ArrowDown: -60 }[e.key] || 0;
      project();
    }
  };

  new ResizeObserver(project).observe(view);
  slot.addEventListener('focusin', (e) => {
    if (!e.target.matches(':focus-visible')) return;
    const a = view.getBoundingClientRect(),
      b = e.target.getBoundingClientRect();
    if (b.left < a.left || b.right > a.right || b.top < a.top || b.bottom > a.bottom) reset();
  });
  return {
    show(enabled, pending) {
      root.hidden = !enabled;
      document.body.toggleAttribute('data-workshop', enabled);
      if (!enabled) return;
      if (!loaded) init();
      reset();
      const legacy = new URLSearchParams(location.hash.split('?')[1]).get('branch');
      const id = pending || (legacy && legacy + '-overview');
      const target = id && slot.querySelector('[data-task="' + CSS.escape(id) + '"]');
      if (target) {
        target.focus({ preventScroll: true });
        target.classList.add('spot');
        setTimeout(() => target.classList.remove('spot'), 2200);
      }
    },
    inspect(id, turn, tilt) {
      const mesh = meshes[portraits[id]];
      const use = !root.hidden && draw && mesh?.vertices;
      if (use) drawDetail ??= createSurface(orbit);
      orbit.hidden = !(use && drawDetail);
      preview.style.display = orbit.hidden ? '' : 'none';
      if (orbit.hidden) return false;
      const w = orbit.clientWidth,
        h = orbit.clientHeight;
      drawDetail([{ mesh, x: w / 2, y: h * 0.46, size: h * 0.84, turn, tilt }], w, h);
      return true;
    },
  };
}
