// One transparent surface for the whole plan, a second for the rotating inspector.
// The Blender export stores triangles with signed 16-bit coordinates and baked RGB.
function createSurface(canvas) {
  const gl = canvas.getContext('webgl', {alpha:true, antialias:true});
  if (!gl) return null;
  const program = gl.createProgram();
  function compile(type, source) {
    const shader = gl.createShader(type);
    gl.shaderSource(shader, source);
    gl.compileShader(shader);
    if (!gl.getShaderParameter(shader, gl.COMPILE_STATUS)) throw Error(gl.getShaderInfoLog(shader));
    gl.attachShader(program, shader);
  }
  compile(gl.VERTEX_SHADER, `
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
    }`);
  compile(gl.FRAGMENT_SHADER, `
    precision mediump float;
    varying vec3 color;
    void main(){gl_FragColor=vec4(color,1.0);}`);
  gl.linkProgram(program);
  if (!gl.getProgramParameter(program,gl.LINK_STATUS)) throw Error(gl.getProgramInfoLog(program));
  gl.useProgram(program);
  gl.enable(gl.DEPTH_TEST);
  const uniform = name => gl.getUniformLocation(program,name);
  const origin=uniform('origin'), scale=uniform('scale'), yaw=uniform('yaw'), pitch=uniform('pitch');
  const position=gl.getAttribLocation(program,'position'), paint=gl.getAttribLocation(program,'paint');
  gl.enableVertexAttribArray(position);
  gl.enableVertexAttribArray(paint);
  const buffers=new Map();
  return (items,w,h) => {
    if(!w || !h)return;
    const pixel=Math.min(2, Math.max(1,devicePixelRatio),4096/w,4096/h);
    const width=Math.round(w*pixel), height=Math.round(h*pixel);
    if(canvas.width!==width || canvas.height!==height){
      canvas.width=width;
      canvas.height=height;
      gl.viewport(0,0,width,height);
    }
    gl.clear(gl.COLOR_BUFFER_BIT | gl.DEPTH_BUFFER_BIT);
    for(const {mesh,x,y,size,turn,tilt} of items){
      if(!mesh?.vertices)continue;
      if(!buffers.has(mesh)){
        const buffer=gl.createBuffer();
        gl.bindBuffer(gl.ARRAY_BUFFER,buffer);
        gl.bufferData(gl.ARRAY_BUFFER,mesh.vertices,gl.STATIC_DRAW);
        buffers.set(mesh,buffer);
      }
      gl.bindBuffer(gl.ARRAY_BUFFER,buffers.get(mesh));
      gl.vertexAttribPointer(position,3,gl.FLOAT,false,24,0);
      gl.vertexAttribPointer(paint,3,gl.FLOAT,false,24,12);
      gl.uniform2f(origin,2*x/w-1,1-2*y/h);
      gl.uniform2f(scale,2*size/w,2*size/h);
      const a=mesh.yaw+turn, p=mesh.pitch+tilt;
      gl.uniform2f(yaw,Math.cos(a),Math.sin(a));
      gl.uniform2f(pitch,Math.cos(p),Math.sin(p));
      gl.drawArrays(gl.TRIANGLES,0,mesh.vertices.length/6);
    }
  };
}

async function decodeMesh(mesh){
  const bytes=Uint8Array.from(atob(mesh.packed), c=>c.charCodeAt(0));
  const stream=new Blob([bytes]).stream().pipeThrough(new DecompressionStream('gzip'));
  const data=new DataView(await new Response(stream).arrayBuffer());
  const vertices=new Float32Array(data.byteLength/9*6);
  for(let i=0,j=0;i<data.byteLength;i+=9){
    for(let k=0;k<3;k++)vertices[j++]=data.getInt16(i+2*k,true)/32000;
    for(let k=0;k<3;k++)vertices[j++]=data.getUint8(i+6+k)/255;
  }
  mesh.vertices=vertices;
}

function createWorkshop({info,planNodes,reviews,status,labels,open,escapeText}){
  const root=document.getElementById('workshop');
  const stage=root.querySelector('.ws-stage'), plane=root.querySelector('.ws-plane');
  const canvas=root.querySelector('canvas'), layer=root.querySelector('.ws-nodes');
  const orbit=document.getElementById('wsOrbit');
  const svg=document.getElementById('insOrbitSvg');
  const models={};
  let draw,drawDetail,loaded=false;
  let current, nodes=[],angle=0,pitch=0,tx=0,ty=0,zoom=1,request=0,drag;
  const motion=matchMedia('(prefers-reduced-motion: reduce)');
  const clamp=(v,min,max)=>Math.max(min,Math.min(v,max));
  // Associations for this view only. An unillustrated step keeps its own text and status.
  const props={
    'plan-root':['district','Квартал 01',.69],
    'yard-overview':['niva','Двор и «Нива»',1.03],
    'yard-school':['school','Проход через школу',1.32],
    'yard-niva':['crates','Люди и предметы',.87],
    'yard-hud':['gauge','Подсказки в салоне',.81],
    't-key':['wheel','Вождение «Нивы»',.9],
    'yard-pc':['screen','Приёмка двора',1.02],
    'next-district':['district','Район Тавды',1.13],
    'phys-overview':['duel','Физика персонажей',.77],
    'phys-t-pistol':['target','Выстрел',.82],
    'phys-t-duel':['duel','Поединок',.9],
    'phys-t-niva':['niva','Наезд «Нивы»',1.26],
    'phys-t-fall':['body','Падение и подъём',.94],
    'phys-pc':['screen','Выбор движка',1.02],
    'next-combat':[null,'Оружие и полиция'],
    'feel-overview':['headphones','Звук и плавность',.7],
    'feel-steps':['shoe','Шаги и фокус окна',1.02],
    'feel-perf':['gauge','Плавность',.83],
    'feel-pc-node':['sound','Звук двора',.88],
    'feel-pc':['screen','Проверка ощущений',1.02],
    'next-assets':[null,'Подбор материалов']
  };
  // The spokes group related work. The dependency graph lives in the full scheme.
  function branch(key){
    if(key==='all')return ['plan-root',...reviews.map(r=>r.key+'-overview')];
    const steps=planNodes.filter(n=>n.kind==='step'&&n.id.startsWith(key+'-')).map(n=>n.id);
    if(key==='yard')steps.splice(2,0,'t-key');
    const next={yard:'next-district',phys:'next-combat',feel:'next-assets'}[key];
    return [key+'-overview',...steps,key+'-pc',next].filter(id=>info[id]);
  }
  function queue(){
    if(!request&&!root.hidden)request=requestAnimationFrame(paint);
  }
  function fallback(){
    draw=null;
    root.dataset.ready='flat';
    canvas.hidden=true;
    queue();
  }
  function init(){
    if(loaded)return;
    loaded=true;
    try{
      draw=createSurface(canvas);
      if(!draw || !window.DecompressionStream)return fallback();
      const raw=JSON.parse(document.getElementById('studio-models').textContent);
      for(const [id,[yaw,pitch,packed]] of Object.entries(raw)){
        models[id]={yaw:yaw*Math.PI/180,pitch:pitch*Math.PI/180,packed};
      }
      Promise.all(Object.values(models).map(decodeMesh)).then(()=>{
        root.dataset.ready='true';
        queue();
      }).catch(fallback);
    }catch{fallback()}
  }
  canvas.addEventListener('webglcontextlost',fallback);
  function state(id){
    const n=info[id];
    return n.st || status.get(n.node) || 'future';
  }
  function setBranch(key){
    current=key;
    root.querySelectorAll('[data-branch]').forEach(a=>{
      a.setAttribute('aria-pressed',String(a.dataset.branch===key));
    });
    layer.replaceChildren();
    const wires=root.querySelector('.ws-wires');
    wires.innerHTML='<defs><marker id="ws-port" markerUnits="userSpaceOnUse" markerWidth="14" markerHeight="14" refX="7" refY="7"><circle cx="7" cy="7" r="4"/></marker></defs>';
    const ids=branch(key);
    const all=key==='all';
    nodes=ids.map((id,i)=>{
      const [model,label,factor=1]=props[id]||[];
      const name=label||info[id].title;
      const mesh=models[model];
      const button=document.createElement('button');
      const st=state(id), desc=labels[st]?.[0]||info[id].badges[0]?.[0];
      button.type='button';
      button.className='ws-node'+(!i?' ws-main':'');
      button.dataset.task=id;
      button.setAttribute('aria-label',info[id].title+(i?(all?' · Открыть направление':' · '+desc):''));
      button.innerHTML='<span class="ws-label">'+(i&&!all?'<i class="ws-dot '+st+'"></i>':'')+
        escapeText(name)+(i&&!all?'':'<svg viewBox="0 0 20 20"><path d="M4 16 16 4M5 4h11v11"/></svg>')+'</span>';
      const wire=document.createElementNS('http://www.w3.org/2000/svg','path');
      const shadow=document.createElement('span');
      shadow.className='ws-shadow';
      if(i)wires.append(wire);
      button.onpointerenter=()=>wire.classList.add('on');
      button.onpointerleave=()=>wire.classList.remove('on');
      button.onclick=()=>{
        if(all&&i)location.hash='development?branch='+reviews[i-1].key;
        else open(id);
      };
      layer.append(shadow,button);
      return {id,button,shadow,wire,mesh,factor};
    });
    reset();
    started=motion.matches?0:performance.now();
    if(started)plane.animate([{opacity:.12},{opacity:1}],{duration:300});
  }
  let started=0;
  function paint(time){
    request=0;
    const w=stage.clientWidth,h=stage.clientHeight;
    if(!w||!h)return;
    const s=Math.min(w/1350,h/650),spread=Math.min(w,1760*s);
    const all=current==='all';
    const cx=w/2+tx+angle*50,cy=h*(all ? .221 : .466)+ty+pitch*48;
    const progress=started?clamp((time-started)/480,0,1):1;
    const reach=zoom*(1-.56*(1-progress)**3);
    if(progress<1)queue();
    const count=nodes.length-1;
    const items=[];
    nodes.forEach(({button,shadow,wire,mesh,factor},i)=>{
      const left=i<=count/2, side=left?-1:1;
      const rows=left?Math.floor(count/2):Math.ceil(count/2);
      const row=left?i-1:i-1-Math.floor(count/2);
      const level=rows===1?0:2*row/(rows-1)-1;
      let x=cx, y=cy;
      if(i&&all){
        x+=(i-2)*spread*.287*reach;
        y+=h*.493*reach;
      }else if(i){
        x+=side*spread*(.355-.135*Math.abs(level))*reach-angle*level*62;
        y+=level*.313*h*reach+pitch*side*62;
      }
      const size=(i?(all?202:125):381)*s*factor*zoom;
      const hasModel=!!(draw&&mesh);
      const height=hasModel?(all?(i?208:257):(i?152:325))*s*zoom:36;
      const width=hasModel?(all?249:(i?173:436))*s*zoom:158;
      const dy=height/2;
      const r=button.style;
      r.width=width+'px';
      r.height=height+'px';
      r.transform='translate3d('+(x-width/2)+'px,'+(y-dy)+'px,0)';
      r.setProperty('--ws-font',clamp((i?14:18)*s*zoom,i?12:15,i?21:26)+'px');
      button.classList.toggle('text-only',!hasModel);
      shadow.hidden=!hasModel;
      if(hasModel){
        shadow.style.cssText='left:'+x+'px;top:'+(y+dy*.63)+'px;width:'+size*1.09+'px;height:'+size*(i ? .38 : .35)+'px;';
        items.push({mesh,x,y,size,turn:angle+clamp(tx/w,-.22,.22),tilt:pitch+clamp(ty/h,-.12,.12)});
      }
      if(i&&all){
        const end=y-(hasModel?102*s*zoom:34), mid=(cy+end)/2;
        wire.setAttribute('d',`M${cx} ${cy} C${cx} ${mid},${x} ${mid},${x} ${end}`);
      }else if(i){
        const end=x-side*(hasModel?size*.655:button.firstElementChild.offsetWidth/2+13);
        const start=cx+side*(draw?83*s*zoom:0);
        const bend=(end-start)*.6;
        wire.setAttribute('d',`M${start} ${cy} C${start+bend} ${cy},${end-bend} ${y},${end} ${y}`);
      }
    });
    draw?.(items,w,h);
    plane.style.backgroundPosition=(tx+angle*50)+'px '+(ty+pitch*48)+'px';
    root.querySelector('output').textContent=Math.round(100*zoom)+'%';
  }
  function reset(){tx=ty=angle=pitch=0;zoom=1;queue()}
  function scale(factor,x=0,y=0){
    const next=clamp(zoom*factor,.64,2.5);
    tx=x+(tx-x)*next/zoom;
    ty=y+(ty-y)*next/zoom;
    zoom=next;
    queue();
  }
  stage.addEventListener('wheel',e=>{
    e.preventDefault();
    const r=stage.getBoundingClientRect();
    scale(Math.exp(-clamp(e.deltaY*(e.deltaMode?16:1),-240,240)*.0016),e.clientX-r.left-r.width/2,e.clientY-r.top-r.height*(current==='all' ? .221 : .466));
  },{passive:false});
  stage.onpointerdown=e=>{
    if(e.button===0)drag={id:e.pointerId,x:e.clientX,y:e.clientY,tx,ty};
  };
  stage.onpointermove=e=>{
    const r=stage.getBoundingClientRect();
    if(drag && drag.id===e.pointerId){
      const x=e.clientX-drag.x,y=e.clientY-drag.y;
      if(!drag.active&&Math.hypot(x,y)<5)return;
      stage.setPointerCapture(e.pointerId);
      drag.active=true;
      stage.classList.add('dragging');
      tx=drag.tx+x;ty=drag.ty+y;
    }else if(!motion.matches){
      angle=((e.clientX-r.left)/r.width-.5)*.32;
      pitch=(.5-(e.clientY-r.top)/r.height)*.16;
    }
    queue();
  };
  stage.onpointerup=stage.onpointercancel=stage.onlostpointercapture=()=>{
    drag=null;
    stage.classList.remove('dragging');
  };
  stage.onpointerleave=()=>{if(!drag?.active)stage.onpointercancel()};
  root.querySelectorAll('[data-scale]').forEach(b=>b.onclick=()=>b.dataset.scale==='reset'?reset():scale(+b.dataset.scale));
  root.querySelectorAll('[data-branch]').forEach(b=>b.onclick=()=>{
    if(b.dataset.branch!==current)location.hash='development?branch='+b.dataset.branch;
  });
  stage.onkeydown=e=>{
    if(e.key==='0')reset();
    else if(e.key==='+'||e.key==='=')scale(1.2);
    else if(e.key==='-')scale(1/1.2);
    else if(e.key.startsWith('Arrow')){
      e.preventDefault();
      tx+=({ArrowLeft:55,ArrowRight:-55}[e.key]||0);
      ty+=({ArrowUp:55,ArrowDown:-55}[e.key]||0);
      queue();
    }
  };
  layer.addEventListener('focusin',e=>{
    if(!e.target.matches(':focus-visible'))return;
    const a=stage.getBoundingClientRect(),b=e.target.querySelector('.ws-label').getBoundingClientRect();
    if(b.left<a.left||b.right>a.right||b.top<a.top||b.bottom>a.bottom)reset();
  });
  new ResizeObserver(queue).observe(stage);
  return {
    show(enabled,pending){
      root.hidden=!enabled;
      document.body.toggleAttribute('data-workshop',enabled);
      if(!enabled)return;
      init();
      const branchId=new URLSearchParams(location.hash.split('?')[1]).get('branch');
      const overview=pending ? pending==='plan-root' : branchId==='all';
      const match=reviews.find(r=>pending ? branch(r.key).includes(pending) : r.key===branchId);
      const key=overview ? 'all' : match?.key||'yard';
      setBranch(key);
      const target=nodes.find(n=>n.id===pending)?.button;
      if(target){
        target.focus({preventScroll:true});
        target.classList.add('spot');
        setTimeout(()=>target.classList.remove('spot'),2200);
      }
    },
    inspect(id,turn,tilt){
      const mesh=models[props[id]?.[0]];
      const use=!root.hidden&&draw&&mesh?.vertices;
      if(use)drawDetail??=createSurface(orbit);
      orbit.hidden=!(use&&drawDetail);
      svg.style.display=orbit.hidden?'':'none';
      if(orbit.hidden)return false;
      const w=orbit.clientWidth,h=orbit.clientHeight;
      drawDetail([{mesh,x:w/2,y:h*.46,size:h*(props[id][0]==='niva'?1.12:.78),turn,tilt}],w,h);
      return true;
    }
  };
}
