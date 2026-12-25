"use strict";
const {chromium}=require("playwright");
const fs=require("fs"),path=require("path"),assert=require("node:assert/strict");
const {pathToFileURL}=require("url");
const out=process.argv[2]||"/tmp/atlas-preview";fs.mkdirSync(out,{recursive:true});
const local=filename=>pathToFileURL(path.resolve(__dirname,filename)).href;
const catalogue=JSON.parse(fs.readFileSync(path.resolve(__dirname,"ideas.json"),"utf8"));
const desktop=[[1024,768],[1280,720],[1440,900],[1920,1080]];
const camera=page=>page.evaluate(()=>({...window.__map.cam}));
const nextFrame=page=>page.evaluate(()=>new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(resolve))));
async function aim(page,{id,x,y,k}){
 await page.evaluate(({id,x,y,k})=>{
  const atlas=window.__map,n=atlas.NB[id];
  atlas.flyTo(n?{x:n.x-(x-innerWidth/2)/k,y:n.y-(y-innerHeight/2)/k,k}:{x,y,k},{instant:true});
 },{id,x,y,k});
 await nextFrame(page);
}
async function centre(page,id,selector=".face"){
 const box=await page.locator(`#Lnode [data-id="${id}"] ${selector}`).first().boundingBox();
 assert(box,`visible marker ${id}`);
 return [box.x+box.width/2,box.y+box.height/2];
}
async function checkHover(page,id,x,y){
 await page.mouse.move(x,y);
 await page.locator('#tip[data-id="'+id+'"].on').waitFor({timeout:2000});
 const tip=await page.evaluate(()=>{
  const tip=document.querySelector("#tip"),r=tip.getBoundingClientRect(),atlas=window.__map;
  const marker=document.elementFromPoint(r.left+r.width/2,r.top+r.height/2);
  return {id:tip.dataset.id,title:tip.querySelector("b").textContent,
   expected:atlas.NB[tip.dataset.id]?.t,
   shown:tip.classList.contains("on")&&getComputedStyle(tip).visibility==="visible",
   inFrame:r.left>=0&&r.top>=0&&r.right<=innerWidth&&r.bottom<=innerHeight,
   capturesPointer:marker===tip};
 });
 assert.equal(tip.id,id,`hovered ${id}`);
 assert(tip.title&&tip.title===tip.expected&&tip.shown&&tip.inFrame&&!tip.capturesPointer,`full tooltip for ${id}`);
 const box=await page.locator("#tip").boundingBox();
 assert(x<box.x||x>box.x+box.width||y<box.y||y>box.y+box.height,`tooltip leaves ${id} exposed`);
}
async function layoutCollisions(duration=0){
 const overlaps=[],until=performance.now()+duration;
 const collides=(a,b)=>a.left<b.right-.5&&b.left<a.right-.5&&a.top<b.bottom-.5&&b.top<a.bottom-.5;
 do{
  await new Promise(resolve=>requestAnimationFrame(resolve));
  const labels=[...document.querySelectorAll("#Llab g:not(.coll)")].map(e=>[e.textContent,e.getBoundingClientRect()]);
  const icons=[...document.querySelectorAll("#Lnode .node:not(.dgone) .tok")].map(e=>[e.closest(".node").dataset.id,e.getBoundingClientRect()]);
  overlaps.push(...labels.flatMap(([label,rect],i)=>
   [...labels.slice(i+1),...icons].filter(([,other])=>collides(rect,other)).map(([name])=>[label,name])));
 }while(performance.now()<until);
 return overlaps;
}
async function checkDots(page,panel=false){
 const points=await page.evaluate(()=>[...document.querySelectorAll("#Lnode .node.point:not(.dgone) .dot")].flatMap(dot=>{
  const {left,top,width,height}=dot.getBoundingClientRect(),x=left+width/2,y=top+height/2;
  const accessible=document.querySelector("#map").contains(document.elementFromPoint(x,y));
  return width?[[dot.closest(".node").dataset.id,x,y,accessible]]:[];
 }));
 const dots=points.filter(([, , , accessible])=>accessible);
 assert(dots.length>0,"the map has accessible points");
 if(!panel)assert.equal(dots.length,points.length,"all point centres are accessible");
 for(const [id,x,y] of dots)await checkHover(page,id,x,y);
 return dots.length;
}
async function checkStaticCamera(page,action){
 const before=await camera(page);
 const samples=page.evaluate(()=>new Promise(resolve=>{
  const frames=[],until=performance.now()+810;
  function sample(t){
   frames.push({...window.__map.cam});
   if(t<until)requestAnimationFrame(sample);
   else resolve(frames);
  }
  requestAnimationFrame(sample);
 }));
 await action();
 for(const frame of await samples)assert.deepEqual(frame,before,"selection leaves every camera frame unchanged");
 assert.deepEqual(await camera(page),before);
}
async function checkWeights(page){
 const sizes=()=>page.evaluate(()=>Object.fromEntries([...document.querySelectorAll("#Lnode .node:not(.point) .face")].flatMap(face=>{
  const n=window.__map.NB[face.closest(".node").dataset.id];
  return face===face.parentElement.querySelector(".face")&&!n.demo&&n.size!=="task"?[[n.fam,Math.round(face.getBoundingClientRect().width)]]:[];
 })));
 const edges=()=>page.evaluate(()=>{
  const data=JSON.parse(document.querySelector("#map-data").textContent);
  const widths={};
  for(const e of document.querySelectorAll("#Ledge .edge .e")){
   const type=e.parentElement.classList.contains("trunk")?"trunk":e.parentElement.classList.contains("cross")?"cross":"local";
   const s=getComputedStyle(e);
   (widths[type]??=[]).push([s.strokeWidth,s.vectorEffect]);
  }
  return {widths,route:data.route,colors:[...document.querySelectorAll("#Ledge .trunk .e")].map(e=>getComputedStyle(e).stroke)};
 });
 const expected={};
 for(const [width,ids] of [[86,["src","rub"]],[64,["gem","k203","fnd","world","core","dest","demo"]],
  [46,["light","wpn","act","snd","phys","tech","story","hz"]]]){
  for(const id of ids)expected[id]=width;
 }
 const measured=await sizes();
 assert.equal(Object.keys(measured).length,Object.keys(expected).length);
 for(const [id,width] of Object.entries(expected))assert(Math.abs(measured[id]-width)<=2,`${id} diameter ≈ ${width} px, saw ${measured[id]}`);
 const before=await edges();
 assert.equal(before.widths.trunk.length,before.route.length-1);
 for(const [type,width] of [["trunk","5px"],["cross","2.4px"],["local","1.3px"]]){
  assert(before.widths[type].length>0);
  for(const entry of before.widths[type])assert.deepEqual(entry,[width,"non-scaling-stroke"]);
 }
 const [x,y]=await centre(page,"demo-f2",".dot");
 await checkHover(page,"demo-f2",x,y);
 const tip=page.locator("#tip"),position=await tip.boundingBox();
 await checkHover(page,"demo-f2",x+10,y);
 assert.deepEqual(await tip.boundingBox(),position,"moving inside a hit zone keeps the tooltip still");
 assert.deepEqual(await edges(),before,"hover preserves edge hierarchy and route colors");
 const original=await page.evaluate(()=>{
  const atlas=window.__map,st=atlas.NB["w-imp"].st;
  atlas.setStatus("w-imp",st==="done"?"after":"done",false);
  return st;
 });
 await nextFrame(page);
 assert.deepEqual(await sizes(),measured,"status changes preserve direction sizes");
 await page.evaluate(st=>window.__map.setStatus("w-imp",st,false),original);
}
async function checkDetailCard(page){
 const panel=page.locator("#panel.open"),id="c-pc";
 const {width,height}=page.viewportSize();
 const checkNear=async(x,y)=>{
  await nextFrame(page);
  const box=await panel.boundingBox();
  assert(box&&box.x>=0&&box.y>=0&&box.x+box.width<=width&&box.y+box.height<=height,"card fits in viewport");
  const dx=Math.max(box.x-x,x-box.x-box.width,0),dy=Math.max(box.y-y,y-box.y-box.height,0);
  assert(dx>0&&Math.hypot(dx,dy)<100,"card opens beside click");
  assert.equal(await panel.locator("h2").textContent(),"PC build");
 };
 await aim(page,{x:390,y:-86,k:.5});
 const tasks=await page.locator("#Llab .lbl:not(.coll)").evaluateAll(labels=>
  labels.filter(label=>window.__map.NB[label.dataset.node].size==="task").length);
 assert(tasks>=10,"task names are visible before deep zoom");
 const spaced=await page.locator("#Llab .lbl:not(.coll)").evaluateAll(labels=>{
  const boxes=labels.map(label=>label.getBoundingClientRect());
  return boxes.every((a,i)=>boxes.slice(i+1).every(b=>
   Math.max(a.left-b.right,b.left-a.right,a.top-b.bottom,b.top-a.bottom)>=8));
 });
 assert(spaced,"neighbouring labels keep a visible gap");
 const label=page.locator('#Llab .lbl[data-node="c-pc"]');
 const box=await label.boundingBox();
 assert(box,"task label visible at 50%");
 await checkStaticCamera(page,()=>label.click());
 await checkNear(box.x+box.width/2,box.y+box.height/2);
 const metrics=()=>panel.evaluate(p=>({
  width:p.offsetWidth,height:p.offsetHeight,title:p.querySelector("h2").getBoundingClientRect().height,
  overflow:p.querySelector("#pin").scrollWidth-p.querySelector("#pin").clientWidth
 }));
 const desktop=await metrics();
 assert(desktop.width>=400&&desktop.height>430&&desktop.overflow===0);
 await page.setViewportSize({width:3840,height:2160});
 await page.waitForFunction(()=>document.querySelector("#panel").offsetHeight>700);
 const large=await metrics();
 assert(large.width>=600&&large.title>desktop.title*1.2&&large.overflow===0,"4K enlarges both card and text");
 await page.setViewportSize({width,height});
 await page.waitForFunction(h=>document.querySelector("#panel").offsetHeight===h,desktop.height);
 await panel.locator("#pclose").click();
 for(const [x,y] of [[90,160],[width-90,160],[width/2,height-100]]){
  await aim(page,{id,x,y,k:.5});
  await page.mouse.click(x,y);
  await checkNear(x,y);
  assert.deepEqual(await page.evaluate(layoutCollisions),[]);
  await page.keyboard.press("Escape");
  assert.equal(await panel.count(),0);
 }
}
async function checkAtlasInput(page){
 const tip=page.locator("#tip");
 const panel=page.locator("#panel");
 const height=page.viewportSize().height,width=page.viewportSize().width;
 await aim(page,{x:435,y:-95,k:.33});
 await checkWeights(page);
 await page.evaluate(()=>window.__map.flyTo(window.__map.homeView(),{instant:true}));
 await nextFrame(page);
 const dots=await checkDots(page);
 const id="godot",[x,y]=await centre(page,id);
 await checkStaticCamera(page,()=>page.mouse.click(x,y));
 assert.equal(await panel.locator("h2").textContent(),await page.evaluate(id=>window.__map.NB[id].t,id));
 const accessible=await checkDots(page,true);
 await page.keyboard.press("Escape");
 assert.equal(await panel.getAttribute("aria-hidden"),"true");
 for(const k of [null,1.05]){
  for(const id of ["godot","c-pc","rubezh","hz-m0"]){
   if(k)await aim(page,{id,x:width-200,y:height/2,k});
   const [x,y]=await centre(page,id,!k&&id==="c-pc"?".dot":".face");
   await checkStaticCamera(page,()=>page.mouse.click(x,y));
   assert.equal(await panel.locator("h2").textContent(),await page.evaluate(id=>window.__map.NB[id].t,id));
   const p=await panel.boundingBox();
   assert(x<p.x||x>p.x+p.width||y<p.y||y>p.y+p.height,`panel keeps ${id} visible at ${k||"overview"}`);
   if(k)assert.equal(await panel.getAttribute("data-side"),"left");
   await page.keyboard.press("Escape");
  }
 }
 await aim(page,{id:"c-pc",x:width/2,y:height/2,k:1.05});
 await page.locator('#Lnode [data-id="c-pc"]').focus();
 assert.equal(await tip.getAttribute("data-id"),"c-pc","keyboard focus has a tooltip");
 for(const key of ["Enter","Space"]){
  await checkStaticCamera(page,()=>page.keyboard.press(key));
  assert.equal(await panel.locator("h2").textContent(),"PC build");
  await page.keyboard.press("Escape");
 }
 await checkHover(page,"c-pc",width/2,height/2);
 const scale=(await camera(page)).k;
 await page.mouse.wheel(0,115);
 await page.waitForFunction(k=>window.__map.cam.k<k-.1,scale);
 await page.waitForFunction(()=>document.querySelector("#tip").dataset.id==="c-pc");
 await page.locator("#bSearch").click();
 assert.equal(await tip.getAttribute("data-id"),null,"opening a modal clears the tooltip");
 await page.locator("#sinp").fill("horizon");
 await page.waitForFunction(()=>window.__map.cam.k<.94);
 const searchZoom=(await camera(page)).k;
 await page.locator("#sres .sitem").first().click();
 await page.waitForFunction(k=>window.__map.cam.k>k+.1,searchZoom);
 assert.equal(await panel.locator("h2").textContent(),"М4 · Win64 acceptance");
 await page.keyboard.press("Escape");
 await aim(page,{x:175,y:-125,k:.88});
 assert.equal(await page.locator("#compass.on").count(),0,"parallel work has no single compass target");
 console.log(`Mouse tooltips: ${dots}/${dots} on the map, ${accessible}/${accessible} on accessible points with a panel`);
}
async function checkMotion(page){
 for(const motion of ["no-preference","reduce"]){
  await page.emulateMedia({reducedMotion:motion});
  await page.goto(local("kvartal01-map.html")+"?nointro&motion="+motion+"#atlas?archive=1");
  await page.waitForSelector('body[data-ready="1"]');
  for(const k of [.30,.46,.88,1.65]){
   await aim(page,{x:470,y:-270,k});
   await page.mouse.move(625,390);
   const before=await camera(page);
   for(const gesture of ["wheel","pan"]){
    const frames=page.evaluate(layoutCollisions,450);
    if(gesture==="wheel")await page.mouse.wheel(0,120);
    else{
     await page.mouse.down();
     await page.mouse.move(690,410,{steps:6});
     await page.mouse.up();
    }
    assert.deepEqual(await frames,[],`${gesture} keeps labels clear at ${k} (${motion})`);
    const after=await camera(page);
    assert(gesture==="wheel"?after.k<before.k:after.x<before.x,`${gesture} moves the camera at ${k}`);
   }
  }
 }
}
async function checkOverview(page){
 await page.waitForFunction(()=>window.__map.lod==="far");
 const result=await page.evaluate(()=>{
  const {NB}=window.__map;
  const labels=[...document.querySelectorAll("#Llab .flbl:not(.coll)")];
  const hubs=Object.values(NB).filter(n=>n.size!=="task"&&!n.demo);
  const route=document.querySelector("#Ledge .trunk .e");
  const branch=document.querySelector("#Ledge .edge:not(.trunk):not(.focus) .e");
  const glyphs=["w-exp","t-key","a-bodies","s-arch"].map(id=>
   document.querySelector(`#Lnode [data-id="${id}"] .tok use`).getAttribute("href"));
  return {
   rings:hubs.filter(hub=>!hub.resource).map(hub=>{
    const face=document.querySelector(`#Lnode [data-id="${hub.id}"] .flipg`);
    const tasks=Object.values(NB).filter(n=>n.fam===hub.fam&&n.st!=="fork");
    const score=labels.find(label=>label.dataset.family===hub.fam)?.querySelector(".score").textContent;
    return {id:hub.id,score,states:[...face.querySelectorAll(".segment")].map(e=>e.dataset.state),
     expected:tasks.map(n=>n.st),done:face.dataset.progress==="done"};
   }),
   labels:labels.length,hubs:hubs.length,distinct:new Set(glyphs).size,
   primary:document.querySelector("#Llab .primary:not(.coll) .focus-text")?.textContent,
   routeWidth:parseFloat(getComputedStyle(route).strokeWidth),
   branchWidth:parseFloat(getComputedStyle(branch).strokeWidth)
  };
 });
 assert.equal(result.labels,result.hubs,"all directions have a short label");
 for(const ring of result.rings){
  const count=ring.expected.filter(st=>st==="done").length;
  assert.equal(ring.score,count+"/"+ring.expected.length,"only verified tasks count for "+ring.id);
  assert.deepEqual(ring.states,ring.expected,"one segment per task in "+ring.id);
  assert.equal(ring.done,ring.expected.every(st=>st==="done"),"completion mark for "+ring.id);
 }
 assert.equal(result.distinct,4,"world, vehicles, characters and sound have distinct silhouettes");
 assert.equal(result.primary,undefined,"the plan does not promote the catalogue or a single task");
 assert(result.routeWidth>result.branchWidth,"the main route stands out");
}
async function checkLive(browser,errors){
 const page=await browser.newPage({viewport:{width:1600,height:940}});
 page.on("pageerror",err=>errors.push(String(err)));
 page.setDefaultTimeout(4500);
 try{
  const root="https://rullina.github.io/kvartal01/",api="https://api.github.com/repos/rullina/kvartal01/";
  const direct=root+"?atlas=2",snapshot="https://raw.githubusercontent.com/rullina/kvartal01/atlas-live-data/snapshot.json";
  const doc=fs.readFileSync(path.resolve(__dirname,"kvartal01-map.html"),"utf8");
  const entries=[],requests=[];
  const add=(body,role="OWNER")=>entries.push({id:entries.length+1,body,user:{type:"User",login:"rullina"},author_association:role});
  let failing=false,ci="success",olderSnapshot=false,branchReads=0;
  const pulls=[197,200,228,230,259].map(number=>({number,state:"open",title:"Задача "+number,user:{login:"rullina"},head:{ref:"map/"+number,sha:"sha"+number},updated_at:"2026-12-19T12:00:00Z"}));
  const run={id:40,workflow_id:5,head_sha:"sha200",head_branch:"map/200",status:"completed"};
  await page.route("**/*",async route=>{
   const req=route.request(),url=req.url();
   if(url===root||url===direct)return route.fulfill({contentType:"text/html",body:doc});
   const headers={"access-control-allow-origin":"*","access-control-expose-headers":"Link"};
   const runs=[{...run,conclusion:ci},{...run,id:41,head_sha:"old",conclusion:"failure"}];
   if(url===api+"contents/snapshot.json?ref=atlas-live-data"){
    branchReads++;
    assert.equal(req.headers().accept,"application/vnd.github.raw+json");
    return route.fulfill({headers,json:{version:1,updatedAt:"2026-12-19T12:01:00Z",entries,pulls,runs}});
   }
   if(url===snapshot)return route.fulfill({headers,json:{version:1,
    updatedAt:olderSnapshot?"2026-12-19T11:59:00Z":"2026-12-19T12:00:00Z",
    entries:olderSnapshot?[]:entries,pulls,runs}});
   if(!url.startsWith(api))return route.abort();
   requests.push([req.method(),url]);
   if(url.includes("/comments?")){
    if(failing)return route.fulfill({status:503,headers,body:"offline"});
    const first=url.endsWith("page=1");
    if(first)headers.link='<'+url.replace('page=1','page=2')+'>; rel="next"';
    return route.fulfill({headers,json:first?entries.slice(0,2):entries.slice(2)});
   }
   const json=url.includes("/pulls?")?pulls:{workflow_runs:runs};
   await route.fulfill({headers,json});
  });
  const row=id=>page.locator("#dev-row-"+id);
  const dock=page.locator("#live-dock"),detail=page.locator("#dev-details"),dialog=page.locator("#live-dialog");
  const refresh=async()=>{
   const count=requests.length;
   await page.locator("#live-refresh").click();
   await page.waitForFunction(()=>!document.querySelector("#live-refresh").disabled);
   assert(requests.length>count);
  };
  await page.clock.install();
  add("АТЛАС М2 ВЗЯЛ Чужой","NONE");
  add("АТЛАС atlas ВЗЯЛ Astra #197");
  add("АТЛАС pr-200 ВЗЯЛ GPT-Тест");
  await page.goto(root);
  await page.locator("#live-job-atlas").waitFor({state:"attached"});
  assert.match(await page.locator("#live-time").innerText(),/^Снимок · /);
  assert.equal(await page.locator("#atlas-life-brand").innerText(),"Atlas Life");
  assert.equal(requests.length,0);
  await page.locator('#workspace-nav [href="#atlas"]').click();
  await page.locator("#viewAtlas").waitFor();
  await page.locator("#live-job-atlas").waitFor();
  assert.deepEqual(await page.locator("#live-cards strong,#live-cards small").evaluateAll(els=>
   els.filter(e=>e.scrollWidth>e.clientWidth+1).map(e=>e.textContent)),[],"Live labels fit next to portraits");
  assert.match(await page.locator("#live-time").innerText(),/^Снимок · /);
  await page.locator("#brief-team").click();
  await page.locator("#atlas-switch").click();
  await page.waitForURL(direct+"#development?teamwork=1");
  await page.locator("#live-job-atlas").waitFor({state:"attached"});
  assert.match(await page.locator("#live-time").innerText(),/^Журнал · /);
  assert.equal(await page.locator("#atlas-life-brand").isVisible(),false);
  assert.equal(await page.locator("#atlas-switch").getAttribute("href"),root+"#development?teamwork=1");
  assert.equal(await page.locator("#brief").isVisible(),true);
  await page.getByRole("link",{name:"Инструменты команды"}).click();
  await page.locator("#dev-stage").waitFor();
  assert.equal(await page.locator("#dev-dock").isVisible(),false);
  assert.match(await dock.innerText(),/Astra.*GPT-Тест|GPT-Тест.*Astra/s);
  assert.match(await page.locator("#live-job-pr-200").innerText(),/CI ✓/);
  await page.locator("#live-count").click();
  assert.match(await dialog.innerText(),/Сейчас от вас действий не требуется/);
  assert.equal(await dialog.locator(".live-row").count(),0);
  await page.keyboard.press("Escape");
  assert.match(await row("hz-m2").innerText(),/Можно начать/);
  assert.match(await row("i13-capture").innerText(),/I-13 team/);
  await row("hz-m2").click();
  await page.evaluate(()=>Object.defineProperty(navigator,"clipboard",{configurable:true,value:{writeText:async()=>{throw Error()}}}));
  await detail.locator(".dev-copy").click();
  assert.match(await detail.locator("textarea").inputValue(),/issues\/203.*имя исполнителя.*Не меняй файлы/s);
  const camera=()=>page.locator("#dev-blocks").evaluate(el=>el.style.transform);
  const before=await camera();
  add("АТЛАС М2 ВЗЯЛ GPT-Физика");
  add("АТЛАС М2 ВЗЯЛ Claude-Дубль");
  add("АТЛАС М1 ВЗЯЛ GPT-Занято");
  add("АТЛАС М4 ВЗЯЛ GPT-Рано");
  add("АТЛАС М3 ВЗЯЛ Claude-Удар");
  add("АТЛАС pr-230 ВЗЯЛ Gemini-Сборка");
  await page.clock.fastForward(111000);
  await page.locator("#live-job-hz-m2").waitFor();
  assert.equal(await camera(),before);
  assert.match(await detail.innerText(),/GPT-Физика/);
  assert.equal(await detail.locator(".dev-copy").count(),0);
  assert.match(await row("hz-m1").innerText(),/Пересечение/);
  assert.match(await row("i13-matrices").innerText(),/Gemini-Сборка/);
  await page.locator("#dev-close").click();
  await page.locator("#live-more").click();
  assert.match(await dialog.innerText(),/Claude-Дубль · уже занято/);
  assert.match(await dialog.innerText(),/GPT-Занято · пересечение/);
  assert.match(await dialog.innerText(),/GPT-Рано · не выполнены условия старта/);
  await page.locator("#live-dismiss").click();
  await page.locator("#live-job-hz-m3").click();
  await detail.getByRole("heading",{name:/М3 · Niva damage/}).waitFor();
  add("АТЛАС М3 БЛОКЕР Claude-Удар — <b>Нужна сборка</b>");
  ci="failure";
  await refresh();
  assert.match(await detail.innerText(),/Блокер.*<b>Нужна сборка<\/b>/s);
  assert.match(await page.locator("#live-job-pr-200").innerText(),/Ошибка CI/);
  await page.locator("#dev-close").click();
  add("АТЛАС М2 ГОТОВО GPT-Физика");
  add("АТЛАС М3 ГОТОВО Claude-Удар");
  add("АТЛАС М2 ПРИНЯТО GPT-Физика","COLLABORATOR");
  await refresh();
  assert.match(await row("hz-m4").innerText(),/Ждёт · М2 \+ М3/);
  add("АТЛАС М2 ПРИНЯТО GPT-Физика");
  await refresh();
  assert.match(await row("hz-m4").innerText(),/Ждёт · М3/);
  add("АТЛАС М3 ПРИНЯТО Claude-Удар");
  add("АТЛАС pr-200 СНЯЛ GPT-Тест");
  await refresh();
  assert.match(await row("hz-m4").innerText(),/Можно начать/);
  assert.equal(await page.locator("#live-job-pr-200").count(),0);
  failing=true;await refresh();
  assert.match(await dock.innerText(),/Нет связи · Журнал/);
  assert.match(await dock.innerText(),/Astra/);
  await page.locator("#live-count").click();
  assert.match(await dialog.innerText(),/Журнал недоступен/);
  assert.doesNotMatch(await dialog.innerText(),/действий не требуется/);
  await page.keyboard.press("Escape");
  await row("hz-m4").click();assert.equal(await detail.locator(".dev-copy").count(),0);
  failing=false;await refresh();
  assert.equal(await detail.locator(".dev-copy").count(),1);
  await page.locator("#dev-close").click();
  // Заявка по ссылке на Issue видна до открытия PR. Имя задаёт только владелец.
  const post=(n,event,name,fields="")=>add("АТЛАС issue-"+n+" "+event+"\nИмя исполнителя: "+name+"\n"+fields);
  add("АТЛАС issue-399 ВЗЯЛ\nЗадача: Пустая");
  post(398,"ВЗЯЛ","   ","Модель: Sol");
  post(397,"ВЗЯЛ","ИМЯ");
  post(396,"ВЗЯЛ","Жабка","Имя исполнителя: Другое");
  post(395,"ВЗЯЛ","Тест","Узел: unknown-node");
  post(350,"ВЗЯЛ","Гуслик 2","Задача: Повторный проход\nМодель: Sol\nСейчас: Проверяю маршрут");
  post(351,"ВЗЯЛ","Жабка","Задача: Приёмка\nУзел: М4\nМодель: Astra\nСейчас: Собираю результаты");
  await refresh();
  const claim=page.locator("#live-job-issue-350");
  assert.match(await claim.innerText(),/Гуслик 2 · Повторный проход.*В работе · Проверяю маршрут/s);
  assert.equal(await claim.locator(".live-avatar").getAttribute("data-initial"),"Г");
  const mascotCard=page.locator("#live-job-hz-m4");
  const mascot=mascotCard.locator(".live-avatar[data-portrait]");
  assert.equal(await mascot.getAttribute("data-portrait"),"17");
  assert.equal(await mascot.getAttribute("aria-hidden"),"true");
  assert.deepEqual(await mascot.evaluate(async el=>{
   const photo=new Image();
   photo.src=getComputedStyle(el).backgroundImage.slice(5,-2);
   await photo.decode();
   return [photo.naturalWidth,photo.naturalHeight];
  }),[512,256]);
  await mascotCard.evaluate(el=>{
   const local=document.createElement("img");
   local.dataset.swarmFace="hz-m4";
   el.prepend(local);
  });
  assert.equal(await mascot.isVisible(),false,"SWARM IT's local portrait takes precedence");
  assert.match(await mascotCard.locator("strong").innerText(),/^Жабка · /);
  await mascotCard.locator("img[data-swarm-face]").evaluate(el=>el.remove());
  assert.equal(await mascot.isVisible(),true);
  assert.equal(await page.locator('[id^="live-job-issue-39"]').count(),0);
  assert.match(await row("hz-m4").innerText(),/Жабка/);
  post(350,"ЖДУ","Гуслик 2","Сейчас: Какую сборку проверить?");
  const requestId=entries.at(-1).id;
  post(350,"PR","Гуслик 2","PR: #200");
  post(350,"ДЕЛАЮ","Гуслик 1","Сейчас: Чужая запись");
  post(351,"ЖДУ","Жабка","От вас: Какой маршрут принять?");
  post(352,"ВЗЯЛ","Лягуха","Задача: Проверка мыши");
  post(352,"ГОТОВО","Лягуха","Сейчас: Исправление слито\nОт вас: Проверьте захват мыши на Windows");
  post(353,"ВЗЯЛ","Компек","Задача: Состояние локальной копии");
  post(353,"ГОТОВО","Компек","Сейчас: Действий не требуется. Агенту осталось проверить архив.");
  await refresh();
  assert.equal(await page.locator("#live-count").innerText(),"От вас · 3");
  assert.match(await row("hz-m4").innerText(),/От вас · Жабка/);
  assert.match(await claim.innerText(),/От вас · Какую сборку проверить/);
  await page.locator("#live-count").click();
  assert.equal(await dialog.locator(".live-action").count(),3);
  assert.match(await dialog.innerText(),/Проверьте захват мыши на Windows/);
  assert.doesNotMatch(await dialog.innerText(),/Состояние локальной копии|Открытые PR/);
  await page.screenshot({path:path.join(out,"atlas-waiting.png")});
  const rec=dialog.locator(".live-row").filter({hasText:"Повторный проход"});
  assert.match(await rec.innerText(),/Повторный проход.*Какую сборку проверить.*Гуслик 2/s);
  assert.equal(await rec.locator('a[href$="/issues/350"]').count(),1);
  assert.equal(await rec.locator('a[href$="/pull/200"]').count(),1);
  assert.equal(await rec.getByRole("link",{name:"Запись"}).getAttribute("href"),`${api.replace("api.github.com/repos","github.com")}issues/203#issuecomment-${requestId}`);
  await dialog.locator("#live-history-view").click();
  assert.match(await dialog.innerText(),/issue-396 · проверьте поля заявки ВЗЯЛ/);
  assert.match(await dialog.innerText(),/issue-395 · проверьте привязку к узлу/);
  const reportSection=dialog.locator("section").filter({has:page.getByRole("heading",{name:"Переданные результаты"})});
  assert.match(await reportSection.innerText(),/Компек · Результат передан · Действий не требуется/);
  assert.match(await reportSection.innerText(),/Лягуха · Результат передан · Есть действие от вас · Исправление слито/);
  assert.equal(await dialog.locator(".live-row").filter({hasText:"Приёмка"}).locator(".live-avatar").getAttribute("data-portrait"),"17");
  assert.match(await dialog.innerText(),/Открытые PR/);
  await dialog.locator("#live-actions-view").click();
  assert.equal(await dialog.locator(".live-action").count(),3);
  await page.keyboard.press("Escape");
  post(350,"ДЕЛАЮ","Гуслик 2","Сейчас: Проверяю сборку");
  post(351,"БЛОКЕР","Жабка","Сейчас: Нет доступа к сборке");
  post(352,"ПРИНЯТО","Лягуха");
  await page.clock.fastForward(111000);
  await page.waitForFunction(()=>document.querySelector("#live-job-issue-350").innerText.includes("Проверяю сборку"));
  assert.doesNotMatch(await dock.innerText(),/Какую сборку|Проверьте захват мыши/);
  assert.equal(await page.locator("#live-count").innerText(),"От вас · 0");
  assert.match(await claim.innerText(),/В работе · Проверяю сборку/);
  assert.match(await row("hz-m4").innerText(),/Блокер/);
  await row("hz-m4").click();
  assert.match(await detail.innerText(),/Нет доступа к сборке/);
  assert.equal(await detail.locator(".live-assignee .live-avatar").getAttribute("data-portrait"),"17");
  assert.equal(await detail.locator('a[href$="/issues/351"]').count(),1);
  await page.locator("#dev-close").click();
  post(350,"ГОТОВО","Гуслик 2","Сейчас: Маршрут проверен");
  post(351,"СНЯЛ","Жабка");
  await refresh();
  assert.equal(await claim.count(),0);
  await page.locator("#live-more").click();
  assert.match(await reportSection.innerText(),/Результат передан · Маршрут проверен/);
  assert.doesNotMatch(await row("hz-m4").innerText(),/Жабка/);
  await page.keyboard.press("Escape");
  post(359,"ВЗЯЛ","Обычный исполнитель","Задача: Правка с субагентами");
  post(359,"ДЕЛАЮ","Обычный исполнитель","Сейчас: Два субагента в этом чате");
  post(360,"ВЗЯЛ","Тейт","Задача: Команда\nРоль: Оркестратор");
  await refresh();
  assert.match(await page.locator("#live-job-issue-359").innerText(),/Два субагента/);
  await page.locator("#live-teams").click();
  assert.equal(await dialog.locator(".team-board").count(),0,"a historical role alone cannot start a team");
  const coordinatorAvatar=dialog.locator(".team-head .live-avatar");
  assert.doesNotMatch(await dialog.innerText(),/Правка с субагентами/);
  await page.keyboard.press("Escape");
  const assignment="Сейчас: Собираю отчёт\nБаза: "+"a".repeat(40)+
   "\nПоток: #361 | Astra Ultra | Кузов\nПоток: #362 | Sol Medium | Управление"+
   "\nПоток: #363 | Sol High | Бой\nПоток: #364 | Sol High | Снятие кадров\nПоток: #365 | Astra High | Стопа";
  post(360,"ДЕЛАЮ","Тейт",assignment);
  add("АТЛАС issue-361 ВЗЯЛ\nИмя исполнителя: Посторонний","NONE");
  post(362,"ВЗЯЛ","Папич");
  post(363,"ВЗЯЛ","Босс");
  post(363,"ДЕЛАЮ","Босс","Сейчас: Тестирую");
  post(364,"ВЗЯЛ","Исполнитель 3");
  post(364,"ЖДУ","Исполнитель 3","От вас: Проверьте кадры");
  post(364,"PR","Исполнитель 3","PR: #200");
  post(365,"ВЗЯЛ","Ярик");
  post(365,"БЛОКЕР","Ярик","Сейчас: Недоступен SDK");
  await refresh();
  await page.locator("#live-teams").click();
  const lanes=dialog.locator(".team-lane");
  const phases=()=>lanes.evaluateAll(els=>els.map(el=>el.dataset.phase));
  assert.deepEqual(await phases(),["free","taken","busy","wait","stop"]);
  assert.match(await lanes.first().innerText(),/Не взята/);
  assert.match(await lanes.nth(1).innerText(),/Взята.*Папич/s);
  assert.equal(await lanes.first().locator(".live-avatar").count(),0);
  assert.deepEqual(await lanes.locator(".live-avatar").evaluateAll(els=>els.map(el=>[
   el.dataset.portrait??el.dataset.initial,
   el.getAttribute("aria-hidden"),
   el.getBoundingClientRect().width,
   getComputedStyle(el).backgroundImage.startsWith('url("data:image/webp;base64,'),
  ])),[["2","true",24,true],["8","true",24,true],["И","true",24,false],["11","true",24,true]]);
  assert.match(await lanes.nth(3).innerText(),/Проверьте кадры/);
  assert.equal(await lanes.locator('a[href$="/pull/200"]').count(),1);
  assert.equal(await lanes.locator(".team-prompt").count(),5);
  const mockClipboard=()=>page.evaluate(()=>{
   Object.defineProperty(navigator,"clipboard",{configurable:true,value:{writeText:async text=>{window.copiedPrompt=text}}});
  });
  await mockClipboard();
  await lanes.first().getByRole("button",{name:"Копировать задачу",exact:true}).click();
  const copiedTask=await page.evaluate(()=>window.copiedPrompt);
  assert.deepEqual(copiedTask.split("\n"),[
   "АТЛАС/ЗАДАЧА issue-361",
   "Модель: Astra · Ultra",
   "Задача: https://github.com/rullina/kvartal01/issues/361",
   "Схема: "+root+"#development?team=issue-360",
   "Правила: https://github.com/rullina/kvartal01/blob/main/docs/map/UPDATE.md#короткие-сообщения-между-чатами",
  ]);
  await dialog.screenshot({path:path.join(out,"atlas-team.png")});
  await page.keyboard.press("Escape");
  post(360,"ДЕЛАЮ","Тейт","Сейчас: Сверяю");
  post(362,"СНЯЛ","Папич");
  const battleArchive="https://github.com/rullina/assets/releases/download/hand-off/battle.zip";
  const carArchive="https://github.com/rullina/assets/releases/download/hand-off/car.zip";
  post(363,"ГОТОВО","Босс","Сейчас: "+"Замер ".repeat(90)+"готов\nОт вас: Верните пакет\nПакет: "+battleArchive);
  post(363,"ГОТОВО","Босс","Сейчас: Чужой файл\nПакет: https://example.com/battle.zip");
  post(365,"ГОТОВО","Ярик","Сейчас: Отчёт");
  post(365,"ПРИНЯТО","Ярик");
  add("АТЛАС issue-365 ПАКЕТ\nИмя исполнителя: Тейт\nСейчас: Архив повторного прогона\nПакет: "+carArchive,"OWNER");
  add("АТЛАС issue-363 ПАКЕТ\nИмя исполнителя: Другой\nПакет: "+carArchive,"COLLABORATOR");
  await refresh();
  await page.locator("#live-teams").click();
  assert.deepEqual(await phases(),["free","free","done","wait","accepted"]);
  assert.equal(await lanes.nth(1).locator(".live-avatar").count(),0);
  assert.match(await dialog.locator(".team-result").innerText(),/2 из 5/);
  assert.equal(await lanes.nth(2).getByRole("link",{name:"Архив результата"}).getAttribute("href"),battleArchive);
  assert.equal(await lanes.nth(4).getByRole("link",{name:"Архив результата"}).getAttribute("href"),carArchive);
  assert.match(await lanes.nth(4).innerText(),/Ярик[\s\S]*Архив повторного прогона/);
  await dialog.getByRole("button",{name:"Копировать сводку"}).click();
  const copiedResults=await page.evaluate(()=>window.copiedPrompt);
  assert(copiedResults.includes(battleArchive)&&copiedResults.includes(carArchive));
  assert.match(copiedResults,/^АТЛАС\/СВОДКА issue-360\n/);
  assert.match(copiedResults,/#365 · ПРИНЯТО/);
  assert.doesNotMatch(copiedResults,/Чужой файл|example.com|Стопа · Ярик/);
  const receipt=n=>lanes.nth(n).locator(".team-receipt");
  assert.equal(await receipt(2).getAttribute("data-state"),"pending");
  assert.match(await receipt(2).innerText(),/Верните пакет/);
  assert.match(await dialog.locator(".team-progress").innerText(),/Без подтверждения · 2/);
  await page.keyboard.press("Escape");
  const confirm=(action,number,extra="",name="Тейт")=>post(360,action,name,
   "Результат: #"+number+"\nСейчас: Проверил файлы"+extra);
  confirm("ПОЛУЧИЛ",363,"","Босс");
  confirm("ПОЛУЧИЛ",363,"\nРезультат: #365");
  confirm("ПОЛУЧИЛ ЧАСТЬ",363);
  confirm("ПОЛУЧИЛ",363,"\nОт вас: Остался запрос");
  confirm("ПОЛУЧИЛ",364);
  confirm("ПОЛУЧИЛ",352);
  confirm("ПОЛУЧИЛ",363,"\nРоль: Оркестратор");
  add("АТЛАС issue-360 ПОЛУЧИЛ\nИмя исполнителя: Тейт\nРезультат: #363\nСейчас: Проверено","NONE");
  await refresh();
  await page.locator("#live-teams").click();
  assert.equal(await receipt(2).getAttribute("data-state"),"pending");
  assert.equal(await receipt(3).count(),0);
  await page.keyboard.press("Escape");
  confirm("ПОЛУЧИЛ ЧАСТЬ",363,"\nОт вас: Пришлите <b>CSV</b> Тейту");
  const partial=entries.length;
  post(363,"PR","Босс","PR: #200");
  post(360,"ДЕЛАЮ","Тейт",assignment);
  await refresh();
  await page.locator("#live-count").click();
  const request=dialog.locator(".live-action").filter({hasText:"Пришлите"});
  assert.match(await request.innerText(),/Босс → Тейт · #363/);
  assert.doesNotMatch(await dialog.innerText(),/Верните пакет/);
  await request.getByRole("button",{name:"Схема"}).click();
  assert.match(await receipt(2).innerText(),/Тейт · Получил часть.*Пришлите <b>CSV<\/b>/s);
  assert.equal(await receipt(2).locator("b").count(),0);
  assert((await receipt(2).locator("a").getAttribute("href")).endsWith("#issuecomment-"+partial));
  assert.equal(await lanes.nth(2).locator('a[href$="/pull/200"]').count(),1);
  assert.match(await dialog.locator(".team-progress").innerText(),/Частично · 1/);
  assert.deepEqual(await phases(),["free","free","done","wait","accepted"]);
  await page.keyboard.press("Escape");
  failing=true;await refresh();
  await page.locator("#live-teams").click();
  assert.match(await lanes.first().innerText(),/Нет свежих данных/);
  await page.keyboard.press("Escape");
  failing=false;
  const handoff="https://github.com/rullina/kvartal01/blob/"+"a".repeat(40)+"/docs/handoff.md";
  post(360,"ПЕРЕДАЮ","Тейт","Преемник: Новый\nХендофф: "+handoff+"\nСейчас: Передаю схему");
  confirm("ПОЛУЧИЛ",363);
  post(360,"ВЗЯЛ","Тейт","Роль: Оркестратор");
  // Обычная отметка ВЗЯЛ нового исполнителя проверяется после копирования передачи.
  await refresh();
  await page.locator("#live-teams").click();
  assert.match(await dialog.locator(".team-head").innerText(),/Идёт передача/);
  assert.equal(await coordinatorAvatar.getAttribute("data-portrait"),"7");
  const handoffLink=dialog.getByRole("link",{name:"Открыть хендофф"});
  assert.equal(await handoffLink.getAttribute("href"),handoff);
  await dialog.getByRole("button",{name:"Копировать передачу"}).click();
  const copied=await page.evaluate(()=>window.copiedPrompt);
  assert.match(copied,/^АТЛАС\/ПЕРЕДАЧА issue-360\nПрошлый исполнитель: Тейт\nСхема: /);
  assert.doesNotMatch(copied,/Роль:|Режим:|Модель:|Оркестр|Просол|Проастр/i);
  assert(copied.includes("#короткие-сообщения-между-чатами"));
  assert(copied.includes(handoff));
  assert.doesNotMatch(copied,/Новый|^Имя:|<имя от владельца>/m);
  assert.doesNotMatch(await dialog.locator(".team-head").innerText(),/Новый/);
  assert(copied.includes(root+"#development?team=issue-360"));
  assert.deepEqual(await phases(),["free","free","done","wait","accepted"]);
  await page.keyboard.press("Escape");
  post(360,"ВЗЯЛ","Новый","Сейчас: Принял команду");
  post(360,"ДЕЛАЮ","Тейт","Сейчас: Запоздалая запись");
  post(360,"ВЗЯЛ","Другой","Роль: Оркестратор");
  await refresh();
  await page.locator("#live-teams").click();
  assert.match(await dialog.locator(".team-head").innerText(),/Принял команду.*База aaaaaaa/s);
  assert.equal(await coordinatorAvatar.getAttribute("data-initial"),"Н");
  assert.equal(await receipt(2).getAttribute("data-state"),"partial");
  assert.deepEqual(await phases(),["free","free","done","wait","accepted"]);
  assert.equal(await handoffLink.getAttribute("href"),handoff);
  post(360,"ПЕРЕДАЮ","Новый","Хендофф: https://example.com/wrong\nСейчас: Некорректная ссылка");
  const legacyHandoff="https://github.com/rullina/kvartal01/issues/370";
  post(360,"ПЕРЕДАЮ","Новый","Сейчас: Передаю без назначения. Хендофф "+legacyHandoff);
  post(360,"ВЗЯЛ","Третий","Роль: Оркестратор\nСейчас: Начинаю сверку");
  await page.goto(direct+"#development?team=issue-360");
  await page.reload();
  await dialog.locator(".team-head").filter({hasText:"Начинаю сверку"}).waitFor();
  assert.equal(await handoffLink.getAttribute("href"),legacyHandoff);
  await page.keyboard.press("Escape");
  confirm("ПОЛУЧИЛ",363,"","Новый");
  post(361,"ВЗЯЛ","Папич","Узел: М4");
  post(361,"ГОТОВО","Папич","Сейчас: Архив");
  confirm("НЕ ПОЛУЧИЛ",361,"\nОт вас: Нужен архив","Третий");
  await refresh();
  await page.locator("#live-teams").click();
  assert.equal(await receipt(0).getAttribute("data-state"),"missing");
  assert.equal(await receipt(2).getAttribute("data-state"),"partial");
  assert.match(await dialog.locator(".team-progress").innerText(),/Не получено · 1/);
  await dialog.screenshot({path:path.join(out,"atlas-receipts.png")});
  await page.keyboard.press("Escape");
  confirm("ПОЛУЧИЛ",363,"","Третий");
  confirm("ПОЛУЧИЛ",361,"","Третий");
  await refresh();
  await page.locator("#live-count").click();
  assert.doesNotMatch(await dialog.innerText(),/Пришлите|Верните пакет|Нужен архив/);
  await page.locator("#live-teams-view").click();
  assert.doesNotMatch(await dialog.innerText(),/Босс|Папич|#363|#361/);
  assert.match(await dialog.locator(".team-progress").innerText(),/Получено полностью · 2 из 5/);
  assert.deepEqual(await phases(),["free","wait","accepted"]);
  await mockClipboard();
  await dialog.getByRole("button",{name:"Копировать сводку"}).click();
  const remaining=await page.evaluate(()=>window.copiedPrompt);
  assert(remaining.includes(carArchive)&&!remaining.includes(battleArchive));
  assert.doesNotMatch(remaining,/#363|#361|Босс|Папич/);
  assert.equal(await page.locator("#live-job-issue-363").count(),0);
  assert.match(await row("hz-m4").innerText(),/Результат получен/);
  await page.locator("#live-history-view").click();
  assert.equal(await dialog.locator('a[href$="/issues/363"],a[href$="/issues/361"]').count(),0);
  assert.equal(await dialog.locator('a[href$="/pull/200"]').count()>0,true,"shared PR stays visible");
  await page.keyboard.press("Escape");
  post(364,"ГОТОВО","Исполнитель 3","Сейчас: Кадры");
  post(362,"ВЗЯЛ","Босс");
  post(362,"ГОТОВО","Босс","Сейчас: Управление");
  for(const number of [362,364,365])confirm("ПОЛУЧИЛ",number,"","Третий");
  await refresh();
  await page.locator("#live-teams").click();
  assert.equal(await lanes.count(),0);
  assert.match(await dialog.locator(".team-progress").innerText(),/Получено полностью · 5 из 5/);
  assert.match(await dialog.locator(".team-result").innerText(),/5 из 5/);
  assert.doesNotMatch(await dialog.innerText(),/Босс|#36[1-5]|готовит задания/);
  await page.keyboard.press("Escape");
  post(363,"ГОТОВО","Босс","Сейчас: ZIP в чате. Releases отвечает 401.");
  const chatReport=entries.at(-1).id;
  post(361,"СНЯЛ","Папич");
  post(361,"ВЗЯЛ","Другой");
  await refresh();
  await page.locator("#live-teams").click();
  assert.equal(await receipt(0).count(),0);
  assert.equal(await receipt(1).getAttribute("data-state"),"pending");
  assert.deepEqual(await phases(),["taken","done"]);
  assert.match(await dialog.locator(".team-progress").innerText(),/Получено полностью · 3 из 5/);
  await dialog.getByRole("button",{name:"Копировать сводку"}).click();
  const chatOnly=await page.evaluate(()=>window.copiedPrompt);
  assert.match(chatOnly,/#363 · ГОТОВО/);
  assert.doesNotMatch(chatOnly,/ZIP в чате/);
  assert(chatOnly.includes("#issuecomment-"+chatReport));

  await page.keyboard.press("Escape");
  const updatedCarArchive="https://github.com/rullina/assets/releases/download/hand-off/car-v2.zip";
  add("АТЛАС issue-365 ПАКЕТ\nИмя исполнителя: Тейт\nПакет: "+updatedCarArchive);
  await refresh();
  await page.locator("#live-teams").click();
  assert.deepEqual(await phases(),["taken","done","accepted"]);
  assert.equal(await receipt(2).getAttribute("data-state"),"pending");
  assert.equal(await lanes.nth(2).getByRole("link",{name:"Архив результата"}).getAttribute("href"),updatedCarArchive);
  assert.match(await dialog.locator(".team-progress").innerText(),/Получено полностью · 2 из 5/);
  await page.setViewportSize({width:390,height:844});
  assert(await dialog.locator(".team-board").evaluate(el=>el.scrollWidth===el.clientWidth));
  await page.setViewportSize({width:1600,height:940});
  await page.keyboard.press("Escape");
  post(360,"СНЯЛ","Третий");
  await refresh();
  await page.locator("#live-more").click();
  assert.equal(await reportSection.locator('a[href$="/issues/362"]').count(),1);
  assert.equal(await reportSection.locator('a[href$="/issues/364"]').count(),1);
  await page.keyboard.press("Escape");

  post(380,"ВЗЯЛ","Тони","Роль: Оркестратор\nЗадача: Сборка I-13\nПоток: #381 | Sol High | Подготовить стенд");
  post(381,"ВЗЯЛ","Тейт");
  post(381,"ГОТОВО","Тейт","Сейчас: Стенд передан");
  post(380,"ПОЛУЧИЛ","Тони","Результат: #381\nСейчас: Стенд проверен");
  post(380,"ПЕРЕДАЮ","Тони","Преемник: Другой\nХендофф: "+handoff+"\nСейчас: Передаю общую сборку");
  // The same GitHub account may transfer work, but the sender cannot reclaim it under the same name.
  post(380,"ВЗЯЛ","Тони","Сейчас: Invalid self-assignment");
  await refresh();
  await page.locator("#live-teams").click();
  assert.equal(await dialog.locator(".team-board").count(),0);
  await page.locator("#live-history-view").click();
  const assembly=dialog.locator(".live-row").filter({hasText:"Сборка I-13"});
  assert.match(await assembly.innerText(),/Тони · Идёт передача/);
  assert.doesNotMatch(await assembly.innerText(),/Invalid self-assignment/);
  assert.match(await dialog.innerText(),/Тони · ожидается другой исполнитель/);
  await mockClipboard();
  await assembly.getByRole("button",{name:"Копировать передачу"}).click();
  const handoffPrompt=await page.evaluate(()=>window.copiedPrompt);
  assert.match(handoffPrompt,/^АТЛАС\/ПЕРЕДАЧА issue-380\nПрошлый исполнитель: Тони\nХендофф: /);
  assert.doesNotMatch(handoffPrompt,/Роль:|Схема:|Другой|^Имя:/m);
  assert.doesNotMatch(await assembly.innerText(),/Другой/);
  await page.keyboard.press("Escape");
  post(380,"ВЗЯЛ","Босс","Роль: Оркестратор\nСейчас: Принял сборку. "+"Открыл приложения и сверил материалы. ".repeat(8).trim());
  post(380,"ВЗЯЛ","Другой","Сейчас: Задача уже занята");
  post(380,"ДЕЛАЮ","Тони","Сейчас: Запоздалая запись");
  post(380,"ДЕЛАЮ","Босс","Сейчас: Проверяю Win64");
  await refresh();
  assert.match(await page.locator("#live-job-issue-380").innerText(),/Босс · Сборка I-13.*В работе · Проверяю Win64/s);
  assert.equal(await page.locator("#live-job-issue-381").count(),0);
  await page.goto(direct+"#development?team=issue-380");
  await dialog.getByText("Работа команды завершена.",{exact:true}).waitFor();
  assert.match(await assembly.innerText(),/Босс/);
  assert.equal(await assembly.getByRole("link",{name:"Хендофф"}).getAttribute("href"),handoff);
  await page.keyboard.press("Escape");

  post(385,"ВЗЯЛ","Босс","Режим: Просолка\nЗадача: Проверка сборки");
  await refresh();
  await page.locator("#live-teams").click();
  assert.equal(await dialog.locator(".team-board").count(),0,"historical mode alone cannot start a team");
  assert.doesNotMatch(await page.locator("#live-job-issue-385").textContent(),/Просолка|Оркестрация|Проастрить/);
  await page.keyboard.press("Escape");
  post(385,"ДЕЛАЮ","Босс","Режим: Просолка\nПоток: #386 | Sol Medium | Сверить логи\nПоток: #387 | Sol High | Проверить отчёт\nСейчас: Проверяю сборку");
  post(386,"ВЗЯЛ","Тони");
  post(386,"ГОТОВО","Тони","Сейчас: Логи переданы");
  post(385,"ПОЛУЧИЛ","Босс","Результат: #386\nСейчас: Логи сверены");
  post(385,"ПЕРЕДАЮ","Босс","Передача: Команда\nПреемник: Тейт\nХендофф: "+handoff+"\nСейчас: Передаю проверку");
  post(385,"ВЗЯЛ","Тейт","Сейчас: Продолжаю проверку");
  post(388,"ВЗЯЛ","Ярик","Роль: Оркестратор\nЗадача: Сборка стенда\nПоток: #389 | Astra High | Подготовить стенд");
  await refresh();
  await page.getByRole("button",{name:"Команды · 2",exact:true}).click();
  const teamBoards=dialog.getByRole("region",{name:"Команды",exact:true}).locator(".team-board");
  assert.equal(await teamBoards.count(),2);
  assert.equal(await dialog.locator(".team-mode, .team-board[data-mode]").count(),0);
  assert.doesNotMatch(await dialog.innerText(),/Просолка|Оркестрация|Проастрить/);
  const linkedTasks=teamBoards.filter({hasText:"Ведущий · Тейт"});
  assert.equal(await linkedTasks.getByRole("link",{name:"Ссылка на схему"}).getAttribute("href"),root+"#development?team=issue-385");
  await page.keyboard.press("Escape");
  await page.goto(direct+"#development?team=issue-385");
  await linkedTasks.waitFor();
  assert.match(await teamBoards.first().innerText(),/Ведущий · Тейт/i);
  assert.deepEqual(await linkedTasks.locator(".team-lane").evaluateAll(els=>els.map(el=>el.dataset.phase)),["free"]);
  assert.match(await linkedTasks.locator(".team-lane").innerText(),/#387.*Проверить отчёт/s);
  assert.match(await linkedTasks.locator(".team-progress").innerText(),/Получено полностью · 1 из 2/);
  await linkedTasks.getByRole("button",{name:"Копировать передачу"}).click();
  const linkedPrompt=await page.evaluate(()=>window.copiedPrompt);
  assert.match(linkedPrompt,/Схема: .*team=issue-385/);
  assert.doesNotMatch(linkedPrompt,/Режим:|Роль:|Просолка|Оркестрация|Проастрить|Прошлый исполнитель:|^Имя:/m);
  await dialog.screenshot({path:path.join(out,"atlas-teams-together.png")});
  await page.keyboard.press("Escape");
  await page.goto(direct+"#development?team=issue-388");
  await linkedTasks.waitFor();
  assert.match(await teamBoards.first().innerText(),/Ведущий · Ярик/i);
  await page.keyboard.press("Escape");
  post(388,"СНЯЛ","Ярик");
  post(385,"ДЕЛАЮ","Тейт","Режим: Обычный\nСейчас: Продолжаю проверку сборки");
  await refresh();
  await page.locator("#live-teams").click();
  assert.match(await dialog.innerText(),/Сейчас нет активных команд/);
  assert.match(await page.locator("#live-job-issue-385").textContent(),/Тейт · Проверка сборки.*Продолжаю проверку сборки/);
  assert.equal(await page.locator("#live-job-issue-386").count(),0);
  await page.keyboard.press("Escape");

  post(390,"ВЗЯЛ","Тони","Роль: Оркестратор\nПоток: #391 | Sol High | Проверить сборку");
  post(391,"ВЗЯЛ","Тейт");
  post(390,"ПЕРЕДАЮ","Тони","Передача: Задача\nСейчас: Передаю проверку");
  post(390,"ВЗЯЛ","Босс","Сейчас: Принял проверку");
  await refresh();
  await page.locator("#live-teams").click();
  assert.equal(await dialog.locator(".team-board").count(),0);
  assert.match(await page.locator("#live-job-issue-390").textContent(),/Босс.*Принял проверку/);
  assert.match(await page.locator("#live-job-issue-391").textContent(),/Тейт.*В работе/);
  await page.keyboard.press("Escape");
  post(380,"ДЕЛАЮ","Босс","Поток: #392 | Sol Medium | Проверить журналы сборки\nСейчас: Продолжаю проверку Win64");
  await refresh();
  assert.equal(await page.locator("#live-job-issue-381").count(),0,"a new list preserves received work from the closed team");
  await page.locator("#live-teams").click();
  assert.deepEqual(await phases(),["free"]);
  assert.match(await lanes.innerText(),/Проверить журналы сборки/);
  await page.keyboard.press("Escape");
  post(380,"ГОТОВО","Босс","Сейчас: Сборка проверена");
  await refresh();
  await page.locator("#live-teams").click();
  assert.match(await dialog.innerText(),/Сейчас нет активных команд/);
  assert.equal(await page.locator("#live-job-issue-381").count(),0);
  await page.keyboard.press("Escape");

  // Старые отметки не возобновляют закрытую группу без явного списка задач.
  const lead=(phase,chat,fields)=>add("АТЛАС work-test "+phase+"\nИмя исполнителя: "+chat+"\n"+fields);
  const old=[401,402,403,404,405];
  lead("ВЗЯЛ","Первый","Роль: Оркестратор\nЗадача: Прошлая команда\n"+old.map(i=>"Поток: #"+i+" | Sol High | Задача "+i).join("\n"));
  for(const i of old){
   post(i,"ВЗЯЛ","Исполнитель "+i);
   post(i,"ГОТОВО","Исполнитель "+i,"Сейчас: Сдал");
   lead("ПОЛУЧИЛ","Первый","Результат: #"+i+"\nСейчас: Получено");
  }
  lead("PR","Первый","PR: #200");
  lead("ПЕРЕДАЮ","Первый","Хендофф: "+handoff+"\nСейчас: Передаю");
  lead("ВЗЯЛ","Следующий","Роль: Оркестратор\nРежим: Просолка\nУзел: I-13\nЗадача: Новая проверка\nСейчас: Начал");
  await refresh();
  await page.locator("#live-teams").click();
  assert.equal(await dialog.locator(".team-board").count(),0);
  await page.keyboard.press("Escape");
  lead("ДЕЛАЮ","Следующий","Поток: #406 | Sol Medium | Отчёт\nПоток: #407 | Sol High | Ввод\nСейчас: Проверяю");
  post(406,"ВЗЯЛ","Агент А","Узел: I-13");
  post(407,"ВЗЯЛ","Агент Б","Узел: I-13");
  post(406,"ДЕЛАЮ","Агент А","Сейчас: Открыл отчёт");
  lead("ДЕЛАЮ","Первый","Сейчас: Устаревшая запись");
  await refresh();
  for(const url of [direct+"#development?team=work-test",root+"#development?team=work-test"]){
   await page.goto(url);
   await dialog.locator(".team-head").filter({hasText:"Новая проверка"}).waitFor();
   assert.deepEqual(await phases(),["busy","taken"]);
   assert.match(await dialog.innerText(),/Агент А.*Открыл отчёт.*Агент Б/s);
   assert.doesNotMatch(await dialog.innerText(),/Устаревшая запись|ожидает принятия/);
   assert.equal(await handoffLink.getAttribute("href"),handoff);
   await page.keyboard.press("Escape");
   await page.locator("#live-more").click();
   for(const i of old)assert.equal(await dialog.locator('a[href$="/issues/'+i+'"]').count(),0);
   await page.keyboard.press("Escape");
  }
  olderSnapshot=true;
  await page.locator("#live-refresh").click();
  await page.waitForFunction(()=>!document.querySelector("#live-refresh").disabled);
  assert.equal(branchReads,1);
  await page.clock.fastForward(71000);
  await page.waitForFunction(()=>!document.querySelector("#live-refresh").disabled);
  assert.match(await page.locator("#live-job-work-test").innerText(),/Следующий/);
  add("АТЛАС work-i13-zvezda ВЗЯЛ\nИмя исполнителя: Новый ведущий\nЗадача: I-13\nСейчас: Проверяю комплект");
  entries.at(-1).id=90000000001;
  add("АТЛАС work-i13-zvezda БЛОКЕР\nИмя исполнителя: Новый ведущий\nСейчас: Не хватает кадров");
  entries.at(-1).id=90000000002;
  add("АТЛАС issue-278 ВЗЯЛ\nИмя исполнителя: Проверяющий\nЗадача: Надписи\nСейчас: Сверяю журнал сборки");
  entries.at(-1).id=90000000003;
  await page.goto(direct+"#development?teamwork=1");
  await page.locator("#brief-tasks").getByText("Не хватает кадров").waitFor();
  assert.match(await page.locator(".brief-task").first().innerText(),/Блокер.*Новый ведущий/s);
  const fonts=page.locator(".brief-task").filter({hasText:"In-car text"});
  assert.match(await fonts.innerText(),/В работе.*Проверяющий.*rectangles.*→.*font/s);
  assert.equal(await fonts.locator('a[href$="/issues/278"]').count(),1);
  assert.doesNotMatch(await fonts.innerText(),/Сверяю журнал сборки/);
  await fonts.locator("summary").click();
  assert.match(await fonts.innerText(),/Сверяю журнал сборки/);
  assert(requests.every(([method])=>method==="GET"));
  assert.deepEqual(errors,[]);
  console.log("Live: automatic refresh, claims, conflicts, PR/CI, acceptance, offline recovery verified.");
 }finally{await page.close()}
}

// Метрики экранного текста с учётом transform у схемы и viewBox у подписей SVG.
function readerMetrics(){
 const issues=[],rect=e=>e.getBoundingClientRect();
 const visible=e=>e.getClientRects().length&&rect(e).width&&rect(e).height;
 const all=selector=>Array.from(document.querySelectorAll(selector)).filter(visible);
 const label=e=>e.dataset.open||e.id||e.textContent.trim().slice(0,36);
 const outside=(a,b)=>a.left<b.left-1||a.top<b.top-1||a.right>b.right+1||a.bottom>b.bottom+1;
 const viewport={left:0,top:0,right:innerWidth,bottom:innerHeight};
 const modal=document.querySelector("#studio dialog[open]");
 const root=modal||document.body;
 let minEff=Infinity;
 if(document.documentElement.scrollWidth>innerWidth)issues.push("page overflow");
 for(const e of root.querySelectorAll("*")){
  if(!Array.from(e.childNodes).some(n=>n.nodeType===3&&n.textContent.trim())&&e.tagName!=="INPUT")continue;
  if(!visible(e)||e.closest("details:not([open]) .tech-body"))continue;
  const stage=e.closest(".map-stage"),svg=e instanceof SVGElement;
  const scale=svg?e.getScreenCTM().a:stage?rect(stage).width/stage.offsetWidth:1;
  const effective=scale*parseFloat(getComputedStyle(e).fontSize);
  minEff=Math.min(minEff,effective);
  if(effective<12)issues.push("font "+label(e)+" "+effective);
  if(outside(rect(e),viewport))issues.push("viewport "+label(e));
  if(e.clientWidth&&e.scrollWidth>e.clientWidth+1)issues.push("clipped "+label(e));
  const host=e.closest(".mm-node,.map-stage-wrap,#live-dock,.map-bar,#workspace-nav,dialog");
  if(host&&outside(rect(e),rect(host)))issues.push("outside "+label(e));
 }
 function checkGroup(selector){
  const items=all(selector);
  items.forEach((a,i)=>{
   const r=rect(a);
   if(outside(r,viewport))issues.push("outside "+label(a));
   for(const b of items.slice(i+1)){
    const s=rect(b);
    if(a.matches(".at-bead")&&b.matches(".at-bead")){
     if(Math.hypot(r.x-s.x,r.y-s.y)<r.width-.1)issues.push("beads "+label(a)+" / "+label(b));
    }else if(Math.min(r.right,s.right)-Math.max(r.left,s.left)>.5&&Math.min(r.bottom,s.bottom)-Math.max(r.top,s.top)>.5){
     issues.push("overlap "+label(a)+" / "+label(b));
    }
   }
  });
 }
 checkGroup(".mm-node,.plan-phase-lbl,.at-disc,.at-diorama-card,.at-label-row,.at-bead,.map-legend,.map-bar,#workspace-nav,#live-dock");
 checkGroup(".map-bar button,.map-bar a,.map-bar-title,.zoom-val,#workspace-nav a,#workspace-nav button,#searchInput");
 checkGroup(".eng-card,.split-box,.t-tab,.trial-copy,.trial-svg-wrap,.lab-head,.shared-caveat,#labModal details");
 checkGroup("#trialSvgWrap text");
 return {issues,minEff};
}

async function checkReaders(browser,errors){
 const base=local("kvartal01-map.html");
 for(const [width,height] of [[1440,900],[1600,960]]){
  const page=await browser.newPage({viewport:{width,height},offline:true});
  const requests=[];
  page.on("pageerror",e=>errors.push(String(e)));
  page.on("console",m=>{if(m.type()==="error")errors.push(m.text())});
  page.on("request",r=>{if(/^https?:/.test(r.url()))requests.push(r.url())});
  const $=s=>page.locator(s);
  const go=async hash=>{await page.goto(base+hash);await nextFrame(page)};
  async function orbit(id){
   const box=$(id),svg=box.locator("svg"),before=await svg.innerHTML(),r=await box.boundingBox();
   await page.mouse.move(r.x+20,r.y+40);
   await page.mouse.down();
   await page.mouse.move(r.x+220,r.y+45,{steps:4});
   await page.mouse.up();
   assert.notEqual(await svg.innerHTML(),before);
  }
  try{
   await go("#development");
   await $("#workshop").waitFor();
   await $("#workshop[data-ready]").waitFor();
   const nodes=$(".ws-node");
   assert.equal(await nodes.count(),21);
   assert.equal(await $('[data-task="plan-root"]').textContent(),"Kvartal 01");
   const boxes=await nodes.evaluateAll(els=>els.map(e=>e.getBoundingClientRect().toJSON()));
   const area=await $(".ws-stage").boundingBox();
   for(const [i,r] of boxes.entries()){
    assert(r.left>=area.x&&r.right<=area.x+area.width&&r.top>=area.y&&r.bottom<=area.y+area.height);
    for(const b of boxes.slice(i+1))assert(r.right<=b.left||r.left>=b.right||r.bottom<=b.top||r.top>=b.bottom);
   }
   const titles=await nodes.allTextContents();
   for(const target of await $(".ws-slots .sceneBtn,.ws-slots .hit").all()){
    await target.hover();
    const id=await target.getAttribute("data-ws-id");
    assert(await $('.ws-node.lit[data-task="'+id+'"]').isVisible(),id);
    assert.deepEqual(await nodes.allTextContents(),titles);
   }
   await $(".ws-focus").click();
   assert.equal(await $(".ws-plane.focusOnly .task.active").count(),6);
   await $(".ws-focus").click();
   await $('[data-task="phys-overview"]').click();
   assert.equal(await $("#insTitle").innerText(),"Character physics");
   await page.keyboard.press("Escape");
   await $('[data-task="next-combat"]').click();
   assert.equal(await $("#insTitle").innerText(),"Weapons, fire and police");
   await page.keyboard.press("Escape");
   await $('[data-task="feel-steps"]').click();
   assert.equal(await $("#insTitle").innerText(),"Steps and window focus");
   await page.keyboard.press("Escape");
   await $('[data-scale="1.2"]').click();
   await page.waitForFunction(()=>document.querySelector("#workshop output").textContent==="120%");
   await $('[data-scale="reset"]').click();
   const wheel=$('.hit[data-ws-id="t-key"]');
   await wheel.click();
   assert.equal(await $("#insTitle").innerText(),"Driving the Niva");
   await page.keyboard.press("Escape");
   await $(".ws-footer a").click();
   await $("#viewPlan").waitFor();
   await $("#live-count").click();
   await $("#live-dialog").waitFor();
   await page.keyboard.press("Escape");
   for(const theme of ["light","dark"]){
    const suffix=theme+"-"+width;
    async function audit(name,shot=true){
     await page.mouse.move(3,3);
     await page.waitForTimeout(250);
     const {issues,minEff}=await page.evaluate(readerMetrics);
     assert.deepEqual(issues,[],name+" "+suffix+": "+issues.join(", "));
     assert(minEff>=12&&Number.isFinite(minEff));
     const copy=await $("body").innerText();
     assert.doesNotMatch(copy,/Wine|X11|LegacyRuntime|FontAsset|CourtyardNiva|I[-‑]13|Win64|D2\b|FPS|HUD|XPBD|CSV|\.cmd|\.zip|#\d+|GitHub|[0-9a-f]{7,}|(?:Чаты\s*·?\s*0\s*\/\s*16|В пару)/i);
     assert.equal(await $("#dev-dock,#dev-stage,#dev-details").filter({visible:true}).count(),0);
     if(shot)await page.screenshot({path:path.join(out,name+"-"+suffix+".png")});
     console.log(name,suffix,"minEff",minEff.toFixed(2),"layout issues",issues.length);
    }
    await go("#development?map=1");
    if(theme==="dark")await $("#themeToggle").click();
    assert.equal(await $("html").getAttribute("data-theme"),theme);
    await page.evaluate(()=>document.fonts.ready);
    await $("#planNodes .mm-node").first().waitFor();
    assert.equal(await $(".plan-phase-lbl").count(),5);
    assert.equal(await $(".mm-step-lab").count(),4);
    assert.equal(await $("#planNodes .fresh-pill").count(),19);
    assert.deepEqual(await $("#planNodes [data-lab-open]").evaluateAll(bs=>bs.map(b=>b.closest(".mm-node").dataset.pid)),
     ["phys-overview","phys-t-pistol","phys-t-duel","phys-t-niva","phys-t-fall","phys-pc"]);
    await audit("development");
    assert.match(await $("#summarySource").innerText(),/Офлайн/);
    await $("#summaryOpen").click();
    assert.equal(await $("#live-list .live-action").count(),Number((await $("#summaryKind").innerText()).split("·").pop()));
    await page.keyboard.press("Escape");
    assert.equal(await $("#districtNav,#viewDistrict").count(),0);
    assert.equal(await $("#planNodes .mm-node").count(),20);
    for(const [key,title] of [["yard","Courtyard PC review"],["phys","Choose engine on PC"],["feel","Gameplay feel"]]){
     assert.equal(await $("#overview").getAttribute("data-route"),key);
     assert.equal(await $(".route-row.selected").getAttribute("data-route"),key);
     await $("#reviewObject").evaluate(img=>img.decode());
     await $("#reviewOpen").click();
     await $("#inspector").waitFor();
     assert.equal(await $("#insTitle").textContent(),title);
     assert.equal(await $("#reviewGuide li").count(),3);
     await page.keyboard.press("Escape");
     await $("#reviewNext").click();
    }
    assert.equal(await $("#overview").getAttribute("data-route"),"yard");
    await $("#reviewPrev").click();
    assert.equal(await $("#overview").getAttribute("data-route"),"feel");
    await $('.route-row[data-route=phys] .route-select').click();
    await $("#artOpen").click();
    assert.equal(await $("#insTitle").textContent(),"Character physics");
    assert.equal(await $("#reviewGuide").isVisible(),false);
    await page.keyboard.press("Escape");
    await go("#district");
    await $("#viewPlan").waitFor();
    await $('#planFilters [data-pf="stale"]').click();
    assert(await $("#planNodes .mm-node.pf-hit").count()>0);
    assert(await $("#planNodes .mm-node.pf-dim").count()>0);
    await $('#planFilters [data-pf="hot"]').click();
    assert(await $("#planNodes .mm-node.pf-hit-hot").count()>0);
    await $('#planFilters [data-pf="closed"]').click();
    assert(await $("#planNodes .mm-node.pf-hit-closed").count()>0);
    await $('#planFilters [data-pf="all"]').click();
    assert.equal(await $("#planNodes .mm-node.pf-dim").count(),0);
    await page.mouse.move(width/2,height/2);
    await page.mouse.wheel(0,-220);
    await page.waitForFunction(()=>parseInt(document.querySelector("#planZoomVal").textContent,10)>100);
    await page.mouse.wheel(0,500);
    await page.waitForFunction(()=>parseInt(document.querySelector("#planZoomVal").textContent,10)<100);
    await $('[data-zoom="plan:reset"]').click();
    assert.equal(await $("#planZoomVal").innerText(),"100%");
    await $('[data-pid="phys-overview"]').hover();
    assert.equal(await $(".mm-root.dim,.mm-step.dim[data-pid^=phys]").count(),0);
    assert.equal(await $(".mm-hub.dim").count(),2);
    assert.deepEqual(await $(".mm-hub.dim").evaluateAll(els=>els.map(e=>getComputedStyle(e).opacity)),["1","1"]);
    assert(await $(".mm-edge.lit").count()>4);
    await page.mouse.move(1,1);
    const lab=$("#labModal");
    await $('[data-pid="phys-overview"] .btn-lab').click();
    assert.match(await lab.innerText(),/Choice pending.*ARSA Standalone.*Open Delirium\+\+/s);
    assert.equal(await $(".t-tab").count(),4);
    assert.equal(await lab.locator("details[open]").count(),0);
    assert.equal(await $(".metric-ghost").count(),2);
    assert.equal(await $(".metric-val").count(),4);
    assert(await page.evaluate(()=>{
     const lab=JSON.parse(document.querySelector("#map-data").textContent).developmentPlan.decision.lab;
     return [...document.querySelectorAll(".eng-card")].every((card,i)=>{
      const m=lab.metrics[i],expected=[m.before/lab.scale,m.after/lab.scale,m.inside/lab.scenes];
      return [...card.querySelectorAll(".metric-track>div")].every((el,j)=>
       Math.abs(el.getBoundingClientRect().width/el.parentNode.getBoundingClientRect().width-expected[j])<.001);
     });
    }));
    for(const [i,name] of ["Shot","Duel","Niva impact","Fall and recovery"].entries()){
     const tab=$(".t-tab").nth(i);
     assert.equal(await tab.innerText(),"0"+(i+1)+" "+name);
     await tab.click();
     assert.equal(await tab.getAttribute("aria-selected"),"true");
     await $("#trialSvgWrap svg").waitFor();
     await audit("lab-"+(i+1),i===2);
    }
    await orbit("#labOrbitBox");
    await lab.locator("summary").click();
    assert.match(await lab.innerText(),/18677ba/);
    await page.keyboard.press("Escape");
    await $('[data-pid="phys-t-niva"] .mm-step-lab').click();
    assert.equal(await lab.locator("details[open]").count(),0);
    assert.equal(await $(".t-tab.active").getAttribute("data-trial"),"niva");
    await page.keyboard.press("Escape");
    await $('[data-pid="next-district"] .cross-link').click();
    await $("#viewAtlas .at-hub.spot").waitFor();
    await page.waitForURL(/#atlas$/);
    await go("#atlas");
    await page.reload();
    assert.equal(await $("html").getAttribute("data-theme"),theme);
    await $("#viewAtlas .at-hub").first().waitFor();
    assert.equal(await $(".at-diorama-card").count(),5);
    assert.equal(await $(".at-disc").count(),12);
    await $('#viewAtlas .at-hub[data-aid="sp-yard"]').hover();
    assert.equal(await $("#viewAtlas .at-hub.dim, #viewAtlas .at-bead.dim, #viewAtlas .at-edge.dim").count(),0);
    assert(await $("#viewAtlas .at-edge.at-lit").count()>0);
    assert(await $("#viewAtlas .at-hub").evaluateAll(els=>els.every(e=>parseFloat(getComputedStyle(e).opacity)===1)));
    await page.mouse.move(1,1);
    await $("#btnGrow").click();
    await $("#growTimeline").waitFor({state:"visible"});
    await $('#growTimeline [data-gstep="2"]').click();
    assert(await $("#atlasNodes .at-hub.grow-hidden").count()>0);
    await $("#growClose").click();
    assert.equal(await $("#atlasNodes .at-hub.grow-hidden").count(),0);
    await page.mouse.move(width/2,height/2);
    await page.mouse.wheel(0,-220);
    await page.waitForFunction(()=>parseInt(document.querySelector("#atlasZoomVal").textContent,10)>100);
    await page.mouse.wheel(0,500);
    await page.waitForFunction(()=>parseInt(document.querySelector("#atlasZoomVal").textContent,10)<100);
    await $('[data-zoom="atlas:reset"]').click();
    assert.equal(await $("#atlasZoomVal").innerText(),"100%");
    const nodes=await page.evaluate(()=>{
     const data=JSON.parse(document.querySelector("#map-data").textContent);
     return data.nodes.filter(n=>!n.demo&&!n.resource&&n.st!=="fork"&&!data.families.find(f=>f.id===n.fam).demo);
    });
    assert.deepEqual(await $(".at-bead").evaluateAll(bs=>bs.map(b=>b.dataset.open).sort()),nodes.map(n=>n.id).sort());
    assert.match(await $("#atlasFilters").innerText(),new RegExp(nodes.filter(n=>n.st==="done").length+"/"+nodes.length));
    await audit("atlas");
    for(const hub of await $(".at-hub").all()){
     const family=await hub.getAttribute("data-family");
     const members=nodes.filter(n=>(n.viewerFamily||n.fam)===family);
     assert.equal(await hub.locator(".at-count").innerText(),members.filter(n=>n.st==="done").length+"/"+members.length);
    }
    for(const key of ["active","owner","code","future","done","all"]){
     await $('[data-af="'+key+'"]').click();
     assert(await $(".at-bead:not(.dim)").count()>0);
     assert(await $(".at-bead").evaluateAll((bs,k)=>bs.every(b=>b.classList.contains("dim")===(k!=="all"&&b.dataset.bst!==k)),key));
    }
    await $("#btnGrow").click();
    assert(await $(".at-hub.grow-hidden").count()>0);
    await page.waitForFunction(()=>!document.querySelector(".grow-hidden"));
    await $('.at-bead[data-open="i13-capture"]').click();
    await $("#inspector").waitFor();
    await audit("inspector");
    await orbit("#insOrbitBox");
    await $("#inspector [data-goto-plan]").click();
    await page.waitForURL(/#development$/);
    await $('[data-task="phys-t-niva"].spot').waitFor();
    for(const [name,hash,visible] of [["tools","#development?tools=1","#dev-stage"],["archive","#atlas?archive=1","#map"]]){
     await go(hash);
     await $(visible).waitFor();
     if(name==="archive")await page.waitForSelector('body[data-ready="1"]');
     await page.screenshot({path:path.join(out,name+"-"+suffix+".png")});
    }
    assert.deepEqual(requests,[]);
    assert.deepEqual(errors,[]);
    console.log("offline",suffix,"requests",requests.length,"errors",errors.length);
   }
  }finally{await page.close()}
 }
}


async function checkDevelopment(browser,errors){
 const page=await browser.newPage({viewport:{width:1440,height:1000},deviceScaleFactor:1,offline:true});
 page.on("pageerror",error=>errors.push(String(error)));
 try{
  const nav=page.locator("#workspace-nav");
  await page.goto(local("kvartal01-map.html")+"?nointro#atlas?archive=1");
  await page.waitForSelector('body[data-ready="1"]');
  const dev=page.locator("#development-view"),list=dev.locator("#dev-blocks"),detail=dev.locator("#dev-details");
  const task=id=>list.locator('.dev-block[data-node-id="'+id+'"]');
  const pick=id=>list.locator('[data-pick="'+id+'"]');
  const related=id=>detail.locator('a[data-node-id="'+id+'"]');
  const search=dev.getByRole("searchbox"),verdict=dev.locator("#dev-verdict");
  const checkFocus=async locator=>assert(await locator.evaluate(el=>el===document.activeElement));
  const shot=file=>page.screenshot({path:path.join(out,file+".png")});
  const clear=()=>dev.locator("#dev-clear").click();
  await nav.getByRole("link",{name:"План разработки"}).click();
  await dev.waitFor();
  assert.equal(await page.locator("#atlas-view").isVisible(),false);
  const overview=dev.locator("#brief");
  await overview.waitFor();
  await overview.locator("#workshop .ws-node").first().waitFor();
  assert.equal(await list.isVisible(),false);
  assert.equal(await page.getByRole("button",{name:"В пару"}).count(),0);
  await shot("atlas-choice");
  await page.locator("#brief-toggle").click();
  await overview.getByText("Courtyard, school and Niva",{exact:true}).first().waitFor();
  await page.locator("#brief-toggle").click();
  await overview.locator("#planNodes .mm-node").first().waitFor();
  await page.locator("#brief-team").click();
  await page.getByRole("link",{name:"Инструменты команды"}).click();
  await dev.locator("#dev-stage").waitFor();
  const all=await page.evaluate(()=>{
   const data=JSON.parse(document.querySelector("#map-data").textContent);
   return data.nodes.filter(n=>!n.resource&&!n.demo&&n.st!=="fork"&&!data.families.find(f=>f.id===n.fam).demo).length;
  });
  assert.equal(await list.locator(".dev-block").count(),all);
  assert.equal(await task("ideas-key").count(),0);
  const edges=dev.locator('.required-line[data-to="hz-m4"]');
  assert.deepEqual(await edges.evaluateAll(lines=>lines.map(l=>l.dataset.from)),["hz-m2","hz-m3"]);
  const reportEdges=dev.locator('.required-line[data-to="i13-report"]');
  assert.deepEqual(await reportEdges.evaluateAll(lines=>lines.map(l=>l.dataset.from)),["i13-capture","i13-matrices"]);
  const assetEdge=dev.locator('.required-line[data-from="hz-m4"][data-to="asset-finalists"]');
  assert.equal(await assetEdge.isVisible(),false);
  assert.equal(await dev.locator(".required-line[data-from='hz-m1']").count(),0);
  assert.equal(await dev.locator("#chat-slots button").count(),16);
  const dimensions=[...desktop,[3840,2160]];
  for(const [width,height] of dimensions){
   await page.setViewportSize({width,height});
   if(width===3840)await page.goto(local("kvartal01-map.html")+"#development?tools=1");
   await dev.waitFor();await nextFrame(page);
   await search.fill("М3");
   assert(await dev.locator("#dev-reset").evaluate(el=>el.getBoundingClientRect().right<=innerWidth),
    "the filter reset stays inside the viewport at "+width);
   await search.clear();
   const result=await dev.evaluate(el=>{
    const boxes=[...el.querySelectorAll(".mind-item,.map-note,.rail-tag,.family-tag")].filter(e=>getComputedStyle(e).visibility!=="hidden");
    const failures=[];
    for(const [i,a] of boxes.entries()){
     const r=a.getBoundingClientRect();
     const center=document.elementFromPoint(r.x+r.width/2,r.y+r.height/2);
     if(r.left<0||r.right>innerWidth||r.bottom>innerHeight||r.top<0||!a.contains(center)||a.scrollWidth>a.clientWidth+1)
      failures.push("clipped "+a.textContent);
     for(const b of boxes.slice(i+1)){
      const t=b.getBoundingClientRect();
      if(t.left<r.right&&t.right>r.left&&t.top<r.bottom&&t.bottom>r.top)failures.push("overlap "+a.textContent+" / "+b.textContent);
     }
    }
    return {failures,tasks:boxes.filter(b=>b.querySelector(".dev-block")).length};
   });
   assert.deepEqual(result.failures,[],"graph fits at "+width);
   assert.equal(result.tasks,width===3840?all:12);
  }
  assert.equal(await assetEdge.isVisible(),true);
  await shot("atlas-4k");
  await dev.locator("#dev-current").click();
  await page.setViewportSize({width:1440,height:900});
  await shot("atlas-development");
  const transform=()=>list.evaluate(el=>el.style.transform);
  const fitted=await transform();
  assert.equal(await task("hz-m2").locator("strong").evaluate(el=>getComputedStyle(el).fontSize),"20px");
  await page.mouse.move(150,245);
  await page.mouse.down();
  await page.mouse.move(151,246);
  await page.mouse.up();
  assert.equal(await transform(),fitted,"a click with minor pointer motion leaves the camera still");
  await page.mouse.wheel(0,-120);
  await page.waitForFunction(t=>document.querySelector("#dev-blocks").style.transform!==t,fitted);
  const zoomed=await transform();
  await page.mouse.down();
  await page.mouse.move(185,260,{steps:4});
  await page.mouse.up();
  const moved=await transform();
  assert.notEqual(moved,zoomed,"drag the development map");
  await task("hz-m2").click();
  assert.equal(await transform(),moved,"opening a task leaves the camera still");
  await related("hz-m4").click();
  assert.equal(await transform(),moved,"following a task link leaves the camera still");
  await page.goBack();
  await checkFocus(related("hz-m4"));
  assert.equal(await transform(),moved,"going back to a task leaves the camera still");
  await page.goBack();
  await checkFocus(task("hz-m2"));
  assert.equal(await transform(),moved,"Back restores custom zoom and position");
  await nav.getByRole("link",{name:"Атлас",exact:true}).click();
  await nav.getByRole("link",{name:"План разработки"}).click();
  await overview.waitFor();
  await page.locator("#brief-team").click();
  await page.getByRole("link",{name:"Инструменты команды"}).click();
  await dev.locator("#dev-stage").waitFor();
  await nextFrame(page);
  assert.equal(await transform(),moved,"switching back to the plan preserves its camera");
  await dev.locator("#dev-current").click();
  const current=await transform();
  await dev.locator('#dev-start').selectOption('ready');
  assert.equal(await transform(),current,"changing filters leaves the camera still");
  assert(await task("demo-e").evaluate(a=>!a.parentNode.classList.contains("faded")),"reviewed work outside milestones");
  assert(await task("hz-m4").evaluate(a=>a.parentNode.classList.contains("faded")));
  await dev.locator("#dev-current").click();
  await pick("hz-m2").click();
  assert(await verdict.locator('[data-pick="hz-m3"]').isVisible());
  assert.equal(await verdict.locator('[data-pick="hz-m0"],[data-pick="hz-m4"]').count(),0);
  await pick("hz-m3").focus();await page.keyboard.press("Space");
  assert.match(await verdict.innerText(),/Можно параллельно/);
  assert.match(await verdict.innerText(),/CourtyardNiva.*отдельные копии.*без правок/s);
  assert.equal(await verdict.locator(".dev-copy").count(),2);
  await shot("atlas-pair");
  await page.evaluate(()=>Object.defineProperty(navigator,"clipboard",{configurable:true,value:{writeText:async()=>{throw Error("offline")}}}));
  await verdict.locator(".dev-copy").first().click();
  const brief=await verdict.locator("textarea").inputValue();
  assert.match(brief,/https:\/\/github\.com\/rullina\/kvartal01.*hz-m2.*Не меняй файлы.*SHA/s);
  await clear();
  await pick("hz-m1").click();await pick("hz-m2").click();
  assert.match(await verdict.innerText(),/пересекаются.*Interior and props/s);
  assert.equal(await verdict.locator(".dev-copy").count(),0);
  await clear();
  await dev.locator("#dev-reset").click();
  await pick("hz-m4").click();await pick("hz-m2").click();
  assert.match(await verdict.innerText(),/Сначала М2.*затем М4/s);
  assert.equal(await verdict.locator(".dev-copy").count(),0);
  await clear();
  for(const [query,id,evidence] of [
   ["#140","steps-140",/5f213e6/],
   ["#141","checkpoint-141",/81efa9e/],
  ]){
   await search.fill(query);await search.press("Enter");await task(id).click();
   assert.match(await detail.innerText(),evidence);
   assert.equal(await detail.getByRole("button",{name:"Назначить",exact:true}).count(),0);
   await dev.locator("#dev-close").click();
  }
  await search.fill("#115");
  await search.press("Enter");
  await task("props-115").click();
  assert.match(await detail.innerText(),/Integration is in main/);
  assert.equal(await detail.locator(".dev-copy").count(),0);
  await dev.locator("#dev-close").click();
  assert.equal(await search.inputValue(),"#115");
  await checkFocus(task("props-115"));
  await search.clear();
  await dev.locator("#dev-status").selectOption("after");
  await search.fill("w-imp");
  await search.press("Enter");
  await task("w-imp").click();
  await dev.locator("#dev-owner").selectOption("Gemini 1");
  await detail.getByRole("button",{name:"Поручить разбор"}).click();
  await checkFocus(detail.locator("h2"));
  assert.match(await detail.innerText(),/Gemini 1 · Разбор/);
  assert.equal(await detail.getByRole("button",{name:"Принять результат"}).count(),0);
  await detail.locator(".dev-add").click();
  await dev.locator("#dev-status").selectOption("");
  await search.clear();
  await dev.locator("#dev-current").click();
  await pick("hz-m3").click();
  assert.match(await verdict.innerText(),/Недостаточно данных.*не разобраны/s);
  assert.equal(await verdict.locator(".dev-copy").count(),0);
  await clear();
  await dev.locator("#dev-family").selectOption("hz");
  await search.fill("M3");
  await page.keyboard.press("Enter");await checkFocus(task("hz-m3"));
  await page.keyboard.press("Enter");
  await checkFocus(detail.locator("h2"));
  await related("hz-m4").focus();await page.keyboard.press("Enter");
  assert.equal(await detail.locator(".dev-dependency").first().locator("a").count(),2);
  assert.equal(await detail.locator('.dev-dependency [data-node-id="asset-finalists"]').count(),1);
  await related("hz-m2").click();
  await page.goBack();await checkFocus(related("hz-m2"));
  await page.goBack();await checkFocus(related("hz-m4"));
  await page.keyboard.press("Escape");
  await checkFocus(task("hz-m3"));
  assert.equal(await search.inputValue(),"M3");
  assert.equal(await dev.locator("#dev-family").inputValue(),"hz");
  await dev.locator("#dev-reset").click();
  await pick("hz-m2").click();
  await verdict.locator('[data-pick="hz-m3"]').click();
  assert.match(await verdict.innerText(),/Можно параллельно/);
  await pick("hz-m3").click();
  await dev.locator("#dev-all").click();
  await nextFrame(page);
  const top=()=>list.evaluate(el=>el.style.transform);
  const before=await top();
  await task("s-player").click();
  await related("steps-140").click();
  assert.equal(await top(),before,"opening a task outside the visible area leaves the camera still");
  await dev.locator("#dev-back").click();
  await related("steps-140").waitFor();
  await dev.locator("#dev-close").click();
  await checkFocus(task("s-player"));
  assert.equal(await top(),before);
  assert.equal(await pick("hz-m2").getAttribute("aria-pressed"),"true");
  await clear();
  await dev.locator("#dev-current").click();
  await dev.locator("#chat-slots button").first().click();
  await task("hz-m2").click();
  assert.equal(await dev.locator("#dev-owner").inputValue(),"GPT 1");
  await detail.getByRole("button",{name:"Назначить",exact:true}).click();
  await dev.locator("#dev-close").click();
  assert.match(await task("hz-m2").innerText(),/GPT 1/);
  await task("hz-m1").click();
  assert.match(await detail.innerText(),/Пересечение с активной работой/);
  assert.equal(await detail.locator("#dev-owner").count(),0);
  await dev.locator("#dev-close").click();
  await task("hz-m3").click();
  assert.equal(await dev.locator('#dev-owner option[value="GPT 1"]').count(),0);
  await dev.locator("#dev-owner").selectOption("Claude 1");
  await detail.getByRole("button",{name:"Назначить",exact:true}).click();
  await dev.locator("#dev-close").click();
  await page.reload();await task("hz-m3").waitFor();
  assert.match(await task("hz-m3").innerText(),/Claude 1/);
  await page.setViewportSize({width:3840,height:2160});
  await dev.locator("#dev-all").click();await nextFrame(page);
  await shot("atlas-chats-4k");
  const [file]=await Promise.all([page.waitForEvent("download"),dev.locator("#save-desk").click()]);
  for(const id of ["hz-m2","hz-m3"]){
   await task(id).click();
   await detail.getByRole("button",{name:"Отчёт получен"}).click();
   assert.match(await task("hz-m4").innerText(),/Ждёт/);
   page.once("dialog",d=>d.accept());
   await detail.getByRole("button",{name:"Принять результат"}).click();
   await dev.locator("#dev-close").click();
  }
  assert.match(await task("hz-m4").innerText(),/Можно начать/);
  page.once("dialog",d=>d.accept());
  await dev.locator("#desk-file").setInputFiles(await file.path());
  await page.waitForFunction(()=>document.querySelectorAll("#chat-slots [data-used]").length===3);
  assert.match(await task("hz-m4").innerText(),/Ждёт/);
  await page.goto(local("kvartal01-map.html")+"#development?worldId=kvartal01&nodeId=hz-m3");
  await page.reload();
  await detail.getByRole("heading",{name:"Что осталось"}).waitFor();
  assert.match(await detail.innerText(),/Рядом на карте/);
  assert.equal(await detail.locator('.dev-dependency [data-node-id="hz-m1"]').count(),0);
  await detail.getByRole("link",{name:"Открыть на карте"}).click();
  await page.locator("#panel.open").getByRole("heading",{name:/М3 · Niva damage/}).waitFor();
  await page.locator("#panel").getByRole("link",{name:/Условия старта/}).click();
  await detail.getByRole("heading",{name:/М3 · Niva damage/}).waitFor();
  await page.evaluate(()=>{
   const key="atlas-chats-v1/rullina/kvartal01/kvartal01";
   const saved=JSON.parse(localStorage.getItem(key));
   saved.jobs["steps-140"]={chat:"GPT 1",note:"Прежняя проверка звука",analysis:false,status:"В работе"};
   localStorage.setItem(key,JSON.stringify(saved));
  });
  await page.goto(local("kvartal01-map.html")+"#development?worldId=kvartal01&nodeId=steps-140");
  await page.reload();
  assert.match(await detail.innerText(),/Прежнее назначение · GPT 1.*Прежняя проверка звука/s);
  assert.match(await dev.locator("#dev-chat-0").innerText(),/М2/);
  assert.equal(await detail.getByRole("button",{name:"Назначить",exact:true}).count(),0);
 }finally{await page.close()}
}
(async()=>{
 const options={headless:true,args:["--allow-file-access-from-files"]};
 if(process.env.CHROME_BIN){options.executablePath=process.env.CHROME_BIN}
 const b=await chromium.launch(options);
 try{
 const page=await b.newPage({viewport:{width:1440,height:1000},deviceScaleFactor:1,offline:true});
 let errors=[];page.on("pageerror",e=>errors.push(String(e)));
 await checkLive(b,errors);
 await checkReaders(b,errors);
 await checkDevelopment(b,errors);
 const nav=page.locator("#workspace-nav");
 const design=page.locator("#design-view");
 await page.goto(local("kvartal01-map.html")+"?nointro#atlas?archive=1");
 await page.waitForSelector('body[data-ready="1"]');
 assert.equal(await nav.locator('[aria-current="page"]').textContent(),"Атлас");
 assert.equal(await nav.getByRole("link",{name:"Ассеты",exact:true}).getAttribute("href"),"https://github.com/rullina/assets/blob/main/README.md");
 await checkOverview(page);
 const original=await page.evaluate(()=>window.__map.NB["w-imp"].st);
 await page.evaluate(st=>window.__map.setStatus("w-imp",st==="done"?"after":"done",false),original);
 await checkOverview(page);
 await page.evaluate(st=>window.__map.setStatus("w-imp",st,false),original);
 for(const [width,height] of desktop){
  await page.setViewportSize({width,height});
  await page.waitForFunction(()=>{
   const {x,y,k}=window.__map.homeView(),matrix=document.querySelector("#cam").getCTM();
   return Math.abs(matrix.a-k)<.0001&&Math.abs(matrix.e+x*k-innerWidth/2)<.1&&Math.abs(matrix.f+y*k-innerHeight/2)<.1;
  });
  await checkOverview(page);
  assert.deepEqual(await page.evaluate(layoutCollisions),[],`labels stay clear at ${width}×${height}`);
 }
 await page.evaluate(()=>window.__map.flyTo({x:310,y:120,k:.72},{instant:true}));
 const atlasPosition=await page.evaluate(()=>({...window.__map.cam}));
 assert.equal(await page.locator("#design-view,#design-template,#idea-links,[data-id=ideas-key],a[href*=zamysel]").count(),0);
 await nav.getByRole("link",{name:"План разработки"}).click();
 await page.locator("#development-view").waitFor();
 await nav.getByRole("link",{name:"Атлас",exact:true}).click();
 await page.locator("#viewAtlas").waitFor();
 await page.getByRole("link",{name:"Карта переноса и миры →"}).click();
 await page.locator("#map").waitFor();
 assert.deepEqual(await camera(page),atlasPosition);
 await page.goto(local("ideas.html"));
 await design.locator(".card").first().waitFor();
 assert.equal(await design.locator(".card").count(),catalogue.ideas.length);
 assert.equal(await design.locator("#count-constraints").textContent(),String(catalogue.constraints.length));
 assert.equal(await design.locator("#count-wishes").textContent(),String(catalogue.wishes.length));
 assert.equal(await design.locator("#count-references").textContent(),String(catalogue.references.length));
 assert.equal(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1),true,"desktop horizontal overflow");
 await page.screenshot({path:path.join(out,"zamysel-ideas.png")});
 // A compact preview in a grouped CI log makes visual inspection possible from a text-only job-log connector.
 if(process.env.MAP_UI_PREVIEW_LOG==="true"){
  const preview=await page.screenshot({type:"jpeg",quality:42});console.log("::group::Document screenshot preview (JPEG base64)");console.log("ATLAS_PREVIEW_JPEG:"+preview.toString("base64"));console.log("::endgroup::");
 }
 // The translated note is a gloss, never an edit or a replacement for the owner's text.
 const mapIdea=catalogue.ideas.find(item=>item.id==="I-01");
 const mapCard=design.locator('.card[data-id="I-01"]');
 const mapNote=mapCard.locator("[data-note]"),gloss=mapCard.locator("[data-note-translation]");
 assert.equal(await mapNote.inputValue(),mapIdea.owner_note);
 assert((await gloss.textContent()).includes(mapIdea.owner_note_en));
 await mapNote.fill("Local map change");
 assert.equal(await gloss.isVisible(),false);
 await design.locator("#search").fill(mapIdea.owner_note_en);
 assert.equal(await mapCard.count(),0,"the old translation must not match edited notes");
 await design.locator("#search").fill("");
 await mapNote.fill(mapIdea.owner_note);
 assert.equal(await gloss.isVisible(),true);
 await design.locator("#search").fill(mapIdea.owner_note_en);
 assert.equal(await mapCard.count(),1);
 await design.locator("#search").fill("niva");assert((await design.locator(".card").count())>0 && (await design.locator(".card").count())<catalogue.ideas.length);
 await design.locator("#search").fill("");
 const i=design.locator('.card[data-id="I-13"]');
 await i.locator("[data-priority]").selectOption("P1");await i.locator('[data-pick="later"]').click();
 await i.locator("[data-note-toggle]").click();await i.locator("[data-note]").fill("Check procedural physics first");
 const driver=design.locator('.card[data-id="I-06"]');
 await driver.locator("[data-note-toggle]").click();
 await driver.locator("[data-note]").fill("Check the cabin view");
 await design.locator("#tab-constraints").click();assert.equal(await design.locator(".card").count(),catalogue.constraints.length);
 assert.match(await design.locator('.card[data-id="L-25"]').textContent(),/loudspeaker/);
 await page.screenshot({path:path.join(out,"zamysel-constraints.png")});
 await design.locator("#kind").selectOption("owner");assert.equal(await design.locator(".card").count(),catalogue.constraints.filter(item=>item.kind==="owner").length);
 await design.locator("#kind").selectOption("");await design.locator('.card[data-id="L-04"] [data-pick="later"]').click();
 await design.locator("#tab-references").click();assert.equal(await design.locator(".card").count(),catalogue.references.length);
 await page.screenshot({path:path.join(out,"zamysel-references.png")});
 await design.locator("#tab-wishes").click();await design.locator("#new-here").click();
 await design.locator("#add-title").fill("Test wish");await design.locator("#add-intent").fill("Check adding and exporting");
 await design.locator("#add-form button[type=submit]").click();
 assert.equal(await design.locator(".card").count(),catalogue.wishes.length+1);
 await design.locator("#export").click();let t=await design.locator("#export-text").inputValue();
 for(const x of ["I-13","L-04","Test wish","Check procedural physics first","P1","Later","Reconsider"])assert(t.includes(x),x+" missing");
 assert(!t.includes("I-01 —"),"unchanged idea exported");
 const driverReview=t.split("\n\n").find(entry=>entry.includes("I-06 —"));
 assert.match(driverReview,/Comment: Check the cabin view/);
 assert.doesNotMatch(driverReview,/^(Priority|Decision):/m,"a note must not export the catalog's decision or priority");
 const [download]=await Promise.all([page.waitForEvent("download"),design.locator("#download").click()]);
 assert.equal(download.suggestedFilename(),"kvartal01-zamysel-review.txt");
 const downloaded=fs.readFileSync(await download.path(),"utf8");assert.equal(downloaded,t);
 const [backup]=await Promise.all([page.waitForEvent("download"),design.locator("#backup").click()]);
 const backupPath=await backup.path();
 const backupData=JSON.parse(fs.readFileSync(backupPath,"utf8"));
 assert.equal(backupData.format,"kvartal-zamysel-v3");
 assert.deepEqual(backupData.overrides["I-06"],{note:"Check the cabin view"});
 await design.locator("#copy").click();await page.waitForFunction(()=>/Copied|Text selected/.test(document.querySelector("#design-view").shadowRoot.querySelector("#toast").textContent));
 assert(/Copied|Text selected/.test(await design.locator("#toast").textContent()),"copy/fallback");

 await design.locator('[data-close="export-dialog"]').click();
 await page.reload();await design.locator("#tab-wishes").click();assert.equal(await design.locator(".card").count(),catalogue.wishes.length+1);
 await design.locator("#tab-ideas").click();assert.equal(await design.locator('.card[data-id="I-13"] [data-pick="later"]').getAttribute("aria-pressed"),"true");

 const updatedFile=path.resolve(out,"updated-catalogue.html");
 const html=fs.readFileSync(path.join(__dirname,"ideas.html"),"utf8");
 fs.writeFileSync(updatedFile,html.replace(/(<script[^>]+id="design-data">)([\s\S]*?)(<\/script>)/,(_match,open,json,close)=>{
  const catalogue=JSON.parse(json);
  Object.assign(catalogue.ideas.find(idea=>idea.id==="I-06"),{decision:"later",priority:"P2"});
  Object.assign(catalogue.ideas.find(idea=>idea.id==="I-13"),{
   decision:"later",priority:"P1",owner_note:"Check procedural physics first"
  });
  return open+JSON.stringify(catalogue).replaceAll("</","<\\/")+close;
 }));
 const updated=await b.newPage({offline:true});updated.on("pageerror",e=>errors.push(String(e)));
 // Preserve a saved localized note and category, including the original category on export.
 const oldDraft={id:"N-old",type:"ideas",group:"Мир и обстановка",title:"Legacy idea",intent:"Keep this draft",priority:"P1"};
 await updated.addInitScript(draft=>localStorage.setItem("kvartal-zamysel-review-v2",JSON.stringify({
  overrides:{"I-05":{decision:"later",priority:"P0",note:"Старая заметка"}},drafts:[draft]
 })),oldDraft);
 await updated.goto(pathToFileURL(updatedFile).href+"#zamysel");
 const updatedDesign=updated.locator("#design-view");
 await updatedDesign.locator('#groups [data-group="World and setting"]').click();
 assert.equal(await updatedDesign.locator('.card[data-id="N-old"]').count(),1);
 assert.equal(await updatedDesign.locator('.card[data-id="I-01"]').count(),1);
 const savedDraft=await updated.evaluate(()=>JSON.parse(localStorage.getItem("kvartal-zamysel-review-v3")).drafts[0]);
 for(const [key,value] of Object.entries(oldDraft))assert.equal(savedDraft[key],value);
 await updatedDesign.locator('#groups [data-group=""]').click();
 const migrated=updatedDesign.locator('.card[data-id="I-05"]');
 assert.equal(await migrated.locator("[data-note]").inputValue(),"Старая заметка");
 assert.equal(await migrated.locator('[data-pick="later"]').getAttribute("aria-pressed"),"true");
 const updatedDriver=updatedDesign.locator('.card[data-id="I-06"]');
 const updatedPhysics=updatedDesign.locator('.card[data-id="I-13"]');
 await updatedPhysics.locator('[data-pick="drop"]').click();
 await updatedPhysics.locator("[data-priority]").selectOption("P3");
 await updatedPhysics.locator("[data-note]").fill("Different local note");
 await updatedDesign.locator("#export").click();
 updated.once("dialog",dialog=>dialog.accept());
 await updatedDesign.locator("#restore-file").setInputFiles(backupPath);
 await updatedDesign.getByText("Backup restored",{exact:true}).waitFor();
 await updatedDesign.locator('[data-close="export-dialog"]').click();
 assert.equal(await updatedDriver.locator("[data-note]").inputValue(),"Check the cabin view");
 assert.equal(await updatedDriver.locator("[data-priority]").inputValue(),"P2","the new catalogue priority survives import");
 assert.equal(await updatedDriver.locator('[data-pick="later"]').getAttribute("aria-pressed"),"true","the new catalogue decision survives import");
 assert.equal(await updatedPhysics.locator('[data-pick="later"]').getAttribute("aria-pressed"),"true","the backup decision takes precedence even when it matches the catalogue");
 assert.equal(await updatedPhysics.locator("[data-priority]").inputValue(),"P1");
 assert.equal(await updatedPhysics.locator("[data-note]").inputValue(),"Check procedural physics first");
 await updatedDriver.locator('[data-pick="drop"]').click();
 await updatedDesign.locator("#export").click();
 updated.once("dialog",dialog=>dialog.accept());
 await updatedDesign.locator("#restore-file").setInputFiles(backupPath);
 await updated.waitForFunction(()=>document.getElementById("design-view").shadowRoot.getElementById("restore-file").files.length===0);
 await updatedDesign.locator('[data-close="export-dialog"]').click();
 assert.equal(await updatedDriver.locator('[data-pick="drop"]').getAttribute("aria-pressed"),"true","restoring a note preserves another local edit on the same card");
 await updatedDesign.locator("#export").click();
 updated.once("dialog",dialog=>dialog.accept());
 await updatedDesign.locator("#restore-file").setInputFiles({
  name:"legacy-v2.json",mimeType:"application/json",buffer:Buffer.from(JSON.stringify({
   format:"kvartal-zamysel-v2",overrides:{"I-05":{decision:"later",priority:"P3",note:"Заметка из копии v2"}},drafts:[]
  }))
 });
 await updated.waitForFunction(()=>document.getElementById("design-view").shadowRoot.getElementById("restore-file").files.length===0);
 await updatedDesign.locator('[data-close="export-dialog"]').click();
 assert.equal(await migrated.locator("[data-note]").inputValue(),"Заметка из копии v2");
 assert.equal(await migrated.locator("[data-priority]").inputValue(),"P3");
 await updated.close();

 const legacyPage=await b.newPage({offline:true});
 await legacyPage.addInitScript(({decision,priority,owner_note})=>localStorage.setItem("kvartal01-ideas-v1",JSON.stringify({
  "I-01":{decision,priority,comment:owner_note},
  "I-06":{decision:"later",priority:"P3",comment:"Legacy comment"}
 })),mapIdea);
 await legacyPage.goto(local("ideas.html")+"#zamysel/P0");
 const legacyDesign=legacyPage.locator("#design-view");
 assert.equal(await legacyDesign.locator("#priority").inputValue(),"P0");
 const legacyEdits=await legacyPage.evaluate(()=>JSON.parse(localStorage.getItem("kvartal-zamysel-review-v3")).overrides);
 assert.equal(legacyEdits["I-01"],undefined,"unchanged original note creates no override");
 assert.deepEqual(legacyEdits["I-06"],{decision:"later",priority:"P3",note:"Legacy comment"});
 await legacyPage.close();

 const backupPage=await b.newPage({viewport:{width:1440,height:1000},deviceScaleFactor:1,offline:true});
 backupPage.on("pageerror",e=>errors.push(String(e)));
 await backupPage.goto(local("ideas.html"));
 const restoredDesign=backupPage.locator("#design-view");
 await restoredDesign.locator(".card").first().waitFor();
 assert.equal(await backupPage.locator("#atlas-view").count(),0);
 await restoredDesign.locator("#export").click();
 backupPage.once("dialog",dialog=>dialog.accept());
 await restoredDesign.locator("#restore-file").setInputFiles(backupPath);
 await restoredDesign.locator('[data-close="export-dialog"]').click();
 await restoredDesign.locator("#tab-wishes").click();
 await restoredDesign.getByText("Test wish",{exact:true}).waitFor();
 await backupPage.goto(local("kvartal01-map.html")+"#atlas?archive=1");
 await backupPage.waitForSelector('body[data-ready="1"]');
 await backupPage.evaluate(()=>window.__map.flyTo({...window.__map.allView(),k:.22},{instant:true}));
 await backupPage.locator("#map[data-compact]").waitFor();
 const room=backupPage.locator('#Lnode .node[data-id="room"]');
 assert((await room.locator(".tok use").boundingBox()).width>=18,"the main glyph stays legible at minimum zoom");
 assert.equal(await backupPage.locator('#Lnode .node[data-id="hz-m0"] .tok use').getAttribute("href"),"#i-flag");
 await backupPage.locator('#Lnode .node[data-id="r-menu"] .dot').waitFor();
 assert.equal(await backupPage.locator('#Lnode .node[data-id="r-menu"] .tok use').isVisible(),false);
 await backupPage.screenshot({path:path.join(out,"atlas-desktop-overview.png")});
 await room.locator(".tok use").click();
 await backupPage.locator("#panel.open").getByRole("heading",{name:"Classroom 203 in Unity"}).waitFor();
 await page.emulateMedia({reducedMotion:"reduce"});
 await page.goto(local("kvartal01-map.html")+"?nointro#atlas?archive=1");
 await page.waitForSelector('body[data-ready="1"]',{timeout:25000});await page.evaluate(()=>document.fonts.ready);
 assert.equal(await page.locator("#Llab").evaluate(layer=>getComputedStyle(layer).transitionProperty),"none","reduced motion disables map transitions");
 await page.screenshot({path:path.join(out,"atlas.png")});
 for(const k of [.31,.66,1.05,1.65]){
  const overlaps=await page.evaluate(async k=>{
   const atlas=window.__map;
   atlas.flyTo({x:470,y:-270,k},{instant:true});
   await new Promise(done=>requestAnimationFrame(()=>requestAnimationFrame(done)));
   const labels=[...document.querySelectorAll('#Llab g:not(.coll)')].map(e=>[e.textContent,e.getBoundingClientRect()]);
   const icons=[...document.querySelectorAll('#Lnode .node:not(.dgone) .tok')].map(e=>[e.closest('.node').dataset.id,e.getBoundingClientRect()]);
   const collides=(a,b)=>a.left<b.right-.5&&b.left<a.right-.5&&a.top<b.bottom-.5&&b.top<a.bottom-.5;
   const edge=getComputedStyle(document.querySelector('#Ledge .cross .e-done'));
   return {count:labels.length,edgeWidth:parseFloat(edge.strokeWidth),edgeScale:edge.vectorEffect,pairs:labels.flatMap(([label,rect],i)=>
     [...labels.slice(i+1),...icons].filter(([,other])=>collides(rect,other)).map(([name])=>[label,name]))};
  },k);
  assert(overlaps.count>0,"visible labels at zoom "+k);
  assert(overlaps.edgeWidth>=2 && overlaps.edgeScale==="non-scaling-stroke","route lines stay legible at zoom "+k);
  assert.deepEqual(overlaps.pairs,[],"labels stay clear at zoom "+k);
 }
 await page.evaluate(()=>{
  const atlas=window.__map;
  atlas.select(null);
  atlas.flyTo(atlas.homeView(),{instant:true});
 });
 await nextFrame(page);
 await checkOverview(page);
 await page.evaluate(()=>window.__map.flyTo({x:470,y:-270,k:1.65},{instant:true}));
 const startPan=await page.evaluate(()=>({...window.__map.cam}));
 await page.mouse.move(640,380);
 await page.mouse.down();
 await page.mouse.move(770,430,{steps:12});
 await page.mouse.up();
 assert((await page.evaluate(()=>window.__map.cam.x))<startPan.x,"drag moves the camera");
 const startZoom=await page.evaluate(()=>window.__map.cam.k);
 await page.mouse.wheel(0,200);
 await page.waitForFunction(k=>window.__map.cam.k<k,startZoom);
 await page.evaluate(()=>window.__map.select("a-reaction",false));
 const panel=page.locator("#panel.open");
 assert.equal(await panel.locator('a[href$="/pull/126"]').count(),1);
 assert.equal(await panel.locator('a[href$="/docs/unity/character-reaction.md"]').count(),1);
 await panel.screenshot({path:path.join(out,"atlas-reaction.png"),animations:"disabled"});
 await page.keyboard.press("Escape");
 await page.emulateMedia({reducedMotion:"no-preference"});
 await page.setViewportSize({width:1600,height:1000});
 await page.goto(local("kvartal01-map.html")+"?nointro&input#atlas?archive=1");
 await page.waitForSelector('body[data-ready="1"]');
 await checkDetailCard(page);
 await checkAtlasInput(page);
 await checkMotion(page);
 assert.deepEqual(errors,[],"browser errors");console.log("Offline views, shared navigation, decisions, export, label collisions, drag and zoom verified.");
 }finally{await b.close()}
})().catch(err=>{console.error(err);process.exit(1)});
