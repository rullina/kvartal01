"use strict";
const assert=require("node:assert/strict");
const fs=require("node:fs"),path=require("node:path");
const {spawnSync}=require("node:child_process");
const {pathToFileURL}=require("node:url");
const {chromium}=require("playwright");

const out=path.resolve(process.argv[2]||"/tmp/atlas-world-checks");
fs.mkdirSync(out,{recursive:true});
const fixture=fs.mkdtempSync(path.join(out,"fixture-"));
const mapName="kvartal01-map.html";
const write=(name,data)=>fs.writeFileSync(path.join(fixture,name),JSON.stringify(data,null,2)+"\n");
const url=file=>pathToFileURL(file).href+"?nointro";
const file=path.join(fixture,mapName);
const pageData=()=>fs.readFileSync(file,"utf8");
const block=(html,id)=>JSON.parse(html.match(new RegExp(`id="${id}">(.*?)</script>`,"s"))[1]);
const original=fs.readFileSync(path.join(__dirname,mapName),"utf8");
const real=block(original,"map-data");
const statuses=real.statuses;

function data(title,repo,archived){
 return {
  title,subtitle:"Тестовая карта",statuses,route:["start","shared","finish"],
  families:[{id:"first",name:"Начало",x:-320,y:0},{id:"last",name:"Завершение",x:340,y:0}],
  nodes:[
   {id:"start",fam:"first",t:"Старт",st:"done",size:"key",x:-320,y:0,ico:"folder"},
   {id:"shared",fam:"first",t:"Общая задача",st:archived?"future":"done",x:20,y:0,from:["start"],ico:"pc",
    why:"Образец текста <критерий> & описание",pr:[["Источник",`https://github.com/${repo}/pull/1`]]},
   {id:"finish",fam:"last",t:"Последняя проверка",st:archived?"after":"next",size:"key",x:340,y:0,
    from:["shared"],crit:[["Проверка завершена",0]],ico:"flag"},
  ],
 };
}
function setupFixture(){
 for(const name of [mapName,"live-mascots.json","live-mascots.webp","route-yard.webp","route-phys.webp","route-feel.webp",
                    "manrope.woff2","oswald.woff2","manrope-LICENSE.txt","oswald-LICENSE.txt","design-template.html","ideas.json","build.py","build_ideas.py","build_worlds.py"]){
  fs.copyFileSync(path.join(__dirname,name),path.join(fixture,name));
 }
 fs.cpSync(path.join(__dirname,"studio"),path.join(fixture,"studio"),{recursive:true});
 fs.mkdirSync(path.join(fixture,"worlds"));
 fs.writeFileSync(path.join(fixture,"data.py"),[
  "import json", "from pathlib import Path", "root = Path(__file__).parent",
  "DATA = json.loads((root / 'test-current.json').read_text(encoding='utf8'))",
  "IDEAS = json.loads((root / 'ideas.json').read_text(encoding='utf8'))", "",
 ].join("\n"));
 const active=data("Тестовый мир B","example/world-b",false);
 const a={id:"a",title:"Мир A",repo:"example/world-a",state:"archived",x:-460,y:-85,data:"a.json",startedAt:"2025-02-01",endedAt:"2025-05-02"};
 const b={id:"b",title:"Мир B",repo:"example/world-b",state:"active",x:95,y:-125,data:"current",startedAt:"2025-05-03"};
 const c={id:"c",title:"Мир C",repo:"example/world-c",state:"active",x:650,y:110,data:"c.json",startedAt:"2025-06-08"};
 const sliceA={capturedAt:"2025-05-02",sourceCommit:"a".repeat(40),data:data("Тестовый мир A",a.repo,true)};
 write("worlds/a.json",sliceA);
 write("worlds/c.json",{capturedAt:"2025-07-03",sourceCommit:"c".repeat(40),data:data("Тестовый мир C",c.repo,false)});
 write("test-current.json",active);
 const link={fromWorld:"a",toWorld:"b",fromNode:"shared",toNode:"shared",kind:"continuation",date:"2025-05-03"};
 const partial={schemaVersion:1,currentWorldId:"b",testFixture:true,worlds:[a,b],transitions:[link]};
 write("worlds.json",partial);
 build();
 const first=block(pageData(),"atlas-worlds").worlds;
 const archivedBytes=fs.readFileSync(path.join(fixture,"worlds/a.json"));
 const complete={...partial,worlds:[a,b,c],transitions:[link,{fromWorld:"b",toWorld:"c",kind:"branch"}]};
 write("worlds.json",complete);
 active.nodes[1].ok="Подтверждённый результат в B";
 write("test-current.json",active);
 build();
 assert.deepEqual(fs.readFileSync(path.join(fixture,"worlds/a.json")),archivedBytes,"rebuild preserves historical bytes");
 const rebuilt=block(pageData(),"atlas-worlds");
 assert.deepEqual(rebuilt.worlds.slice(0,2),first,"adding C leaves A and B in place");
 assert.equal(rebuilt.worlds[1].data,"current","current data isn't duplicated");
 assert.equal(block(pageData(),"map-data").nodes[1].ok,active.nodes[1].ok);
 for(const [change,error] of [
  [c=>c.currentWorldId="absent",/currentWorldId: current world missing/],
  [c=>c.worlds.push({...c.worlds[0]}),/worlds: duplicate id 'a'/],
  [c=>c.worlds[0].data="../worlds.json",/a: expected a JSON path inside worlds/],
  [c=>c.worlds[0].startedAt="2025-02-31",/a\.startedAt: expected a date in YYYY-MM-DD format/],
  [c=>c.worlds[0].x="12",/a: expected finite x and y/],
  [c=>c.transitions[0].fromNode="unknown",/a: invalid transition node 'unknown'/],
  [c=>c.transitions[0].toWorld="a",/a: transition to the same world/],
  [c=>c.transitions.push({fromWorld:"c",toWorld:"a",kind:"continuation"}),/world transition cycle/],
 ]){
  const bad=structuredClone(complete);change(bad);write("worlds.json",bad);build(error);
 }
 write("worlds.json",complete);
 for(const link of ["http://github.com/example/world-a/pull/1","https://github.com.example.com/example/world-a/pull/1",
  "https://github.com/example/world-ab/pull/1","https://github.com/example/world-a/../world-b/pull/1"]){
  const invalid=structuredClone(sliceA);invalid.data.nodes[1].pr[0][1]=link;
  write("worlds/a.json",invalid);build(/shared: link must point to https:\/\/github\.com\/example\/world-a/);
 }
 const broken=structuredClone(sliceA);broken.data.nodes[2].from=["start"];
 write("worlds/a.json",broken);build(/route: missing link shared → finish/);
 fs.writeFileSync(path.join(fixture,"worlds/a.json"),archivedBytes);
 for(const [needs,error] of [[["missing"],/finish: unknown prerequisite/],[["finish"],/Dependency cycle: .*finish/],[["shared","shared"],/finish: invalid needs/]]){
  write("test-current.json",{...active,developmentPlan:{acceptance:"finish",work:{
   shared:{action:"Шаг",needs:[]},finish:{action:"Принять",needs}
  }}});
  build(error);
 }
 write("test-current.json",active);
 const before=pageData();build(null,true);assert.equal(pageData(),before,"--check does not rewrite the HTML");
 assert.deepEqual(fs.readFileSync(path.join(fixture,"worlds/a.json")),archivedBytes);
}
function build(error,check=Boolean(error)){
 const run=spawnSync("python3",[path.join(fixture,"build.py"),...(check?["--check"]:[])],{encoding:"utf8"});
 if(error){assert.notEqual(run.status,0);assert.match(run.stderr,error)}
 else assert.equal(run.status,0,run.stderr||String(run.error||""));
}

const currentTitle=(page,title)=>page.waitForFunction(title=>document.querySelector("#world-title").textContent===title&&!document.querySelector("#atlas-view").hidden,title);
const camera=page=>page.evaluate(()=>({...window.__map.cam}));
const worldSign=(page,id)=>page.locator(`.world-group[data-world-id="${id}"] .world-sign`);
const position=(page,id)=>worldSign(page,id).evaluate(e=>[e.parentNode.style.left,e.parentNode.style.top]);
const view=page=>page.locator("#world-scene").evaluate(e=>e.style.transform);
const overview=async page=>{await page.locator("#world-open").click();await page.locator("#worlds-view").waitFor()};
const selectWorld=async(page,id)=>{await worldSign(page,id).click();await page.locator("#world-card").waitFor()};
const openWorld=async(page,id,name)=>{
 await selectWorld(page,id);
 await page.locator("#world-card").getByRole("button",{name:"Открыть мир"}).click();
 await currentTitle(page,name);
};
async function checkFixture(page){
 await page.goto(url(file)+"#atlas");
 await page.waitForSelector('body[data-ready="1"]');
 assert.equal(await page.locator("#world-title").textContent(),"Мир B");
 assert.equal(await page.evaluate(()=>window.__map.NB.shared.st),"done");
 await page.evaluate(()=>{
  window.__map.flyTo({x:40,y:-25,k:.84},{instant:true});
  window.__map.select("shared",false);
 });
 const bCamera=await camera(page);
 const bSelection=await page.locator("#panel h2").textContent();
 await overview(page);
 assert.equal(await page.locator("#world-fixture").isVisible(),true);
 assert.equal(await page.locator("#world-lines g[data-from-world]").count(),2);
 await page.mouse.move(705,392);await page.mouse.wheel(0,95);
 const overviewCamera=await view(page);
 const aPosition=await position(page,"a");
 await selectWorld(page,"a");
 assert.equal(await page.locator("#map").isVisible(),false,"clicking a sign stays in the overview");
 const card=page.locator("#world-card");
 assert.match(await card.textContent(),/1 \/ 3 проверено/);
 await card.getByRole("button",{name:"Раскрыть здесь"}).click();
 assert.equal(await page.locator('[data-world-id="a"] .world-mini svg').count(),1);
 await card.getByRole("button",{name:"Свернуть"}).click();
 assert.equal(await page.locator('[data-world-id="a"] .world-mini').count(),0);
 await card.getByRole("button",{name:"Раскрыть здесь"}).click();
 await card.getByRole("button",{name:"Скрыть"}).click();
 assert.equal(await worldSign(page,"a").count(),0);
 assert.equal(await page.locator("#world-lines [data-from-world='a']").count(),0);
 assert.equal(await view(page),overviewCamera,"visibility doesn't pan or zoom");
 await page.reload();
 assert.equal(await worldSign(page,"a").count(),0);
 assert.equal(await view(page),overviewCamera);
 await page.locator("#world-history-open").click();
 await page.locator("#world-filter").fill("example/world-a");
 assert.equal(await page.locator("#world-history-list li").count(),1);
 await page.getByRole("button",{name:"Вернуть на карту"}).click();
 assert.deepEqual(await position(page,"a"),aPosition);
 assert.equal(await page.locator('[data-world-id="a"] .world-mini').count(),1);
 assert.equal(await view(page),overviewCamera);
 await page.getByRole("button",{name:"Закрыть историю"}).click();
 await page.locator("#world-fit").click();
 await page.screenshot({path:path.join(out,"worlds-fixture.png")});
 await openWorld(page,"a","Мир A");
 assert.match(await page.locator("#world-state").textContent(),/Состояние на/);
 const archive=await page.evaluate(()=>{
  const m=window.__map;m.select("shared",false);m.setStatus("shared","done",false);m.runPreview("shared");
  return {status:m.NB.shared.st,x:m.NB.shared.x,y:m.NB.shared.y};
 });
 assert.deepEqual(archive,{status:"future",x:20,y:0});
 assert.equal(await page.locator("#panel #bPrev").count(),0);
 assert.equal(await page.locator("#Lnode .focus-halo").count(),0);
 assert.equal(await page.locator('#panel a[href="https://github.com/example/world-a/pull/1"]').count(),1);
 assert.match(await page.locator("#panel").textContent(),/<критерий>/);
 assert.match(await page.evaluate(()=>window.__frame()),/^data:image\/png;base64,/);
 await page.evaluate(()=>window.__map.flyTo({x:80,y:30,k:.71},{instant:true}));
 const aCamera=await camera(page);
 await page.locator("#panel .world-transition").click();
 await currentTitle(page,"Мир B");
 assert.match(page.url(),/worldId=b&nodeId=shared/);
 assert.deepEqual(await camera(page),bCamera);
 assert.equal(await page.locator("#panel h2").textContent(),bSelection);
 await overview(page);
 await selectWorld(page,"b");
 assert.equal(await card.getByRole("button",{name:"Скрыть",exact:true}).count(),0);
 await openWorld(page,"a","Мир A");
 assert.deepEqual(await camera(page),aCamera);
 assert.equal(await page.locator("#panel h2").textContent(),"Общая задача");
 await page.locator('#workspace-nav a[aria-controls="development-view"]').click();
 await page.locator("#development-view").waitFor();
 await page.locator('#workspace-nav a[href^="#atlas"]').click();
 await page.locator("#world-title").waitFor();
 assert.deepEqual(await camera(page),aCamera);
 assert.equal(await page.locator("#tip").getAttribute("data-id"),null);
 await overview(page);await page.locator("#world-current").click();
 await currentTitle(page,"Мир B");
 assert.deepEqual(await camera(page),bCamera);
 await page.evaluate(()=>window.__map.runPreview("finish"));
 await overview(page);await openWorld(page,"a","Мир A");
 await page.waitForTimeout(1250);
 assert.equal(await page.evaluate(()=>window.__map.NB.finish.st),"after","old preview timer did not mutate the archive");
 assert.equal(await page.locator("#banner.on").count(),0);
 await overview(page);await page.locator("#world-current").click();
 await currentTitle(page,"Мир B");
 assert.equal(await page.evaluate(()=>window.__map.NB.finish.st),"next");
 assert.equal(await page.locator("#Lnode .focus-halo").count(),1);
}

async function checkReal(page){
 const expectedIds=real.nodes.map(node=>node.id).sort();
 const nodeIds=()=>page.evaluate(()=>Object.keys(window.__map.NB).sort());
 await page.goto(url(path.join(__dirname,mapName))+"#atlas?archive=1");
 await page.waitForSelector('body[data-ready="1"]');
 assert.equal(await page.locator("#map").isVisible(),true);
 assert.deepEqual(await nodeIds(),expectedIds);
 assert.equal(await page.locator("#Llab .flbl").count(),17);
 assert.equal(block(original,"atlas-worlds").worlds.length,1);
 await overview(page);
 assert.equal(await page.locator(".world-sign").count(),1);
 assert.equal(await page.locator("#world-fixture").isVisible(),false);
 await page.locator("#world-current").click();
 await page.locator("#map").waitFor();
 const legacy=data("Импорт тестовой карты","example/world-b",false);legacy.repo="example/world-b";
 await page.evaluate(data=>{
  const transfer=new DataTransfer();
  transfer.items.add(new File([JSON.stringify(data)],"legacy.json",{type:"application/json"}));
  document.querySelector("#atlas-view").dispatchEvent(new DragEvent("drop",{dataTransfer:transfer,bubbles:true}));
 },legacy);
 await currentTitle(page,legacy.title);
 await overview(page);
 assert.equal(await page.locator(".world-sign").count(),2);
 await page.locator("#world-current").click();
 await currentTitle(page,"Квартал 01");
 assert.deepEqual(await nodeIds(),expectedIds);
}

(async()=>{
 setupFixture();
 const browser=await chromium.launch(process.env.CHROME_BIN?{executablePath:process.env.CHROME_BIN}:{});
 try{
  const options={offline:true,viewport:{width:1440,height:900}};
  const errors=[],requests=[];
  const page=await browser.newPage(options);
  const observe=p=>{
   p.on("pageerror",e=>errors.push(e.message));
   p.on("request",r=>{if(/^https?:/.test(r.url()))requests.push(r.url())});
  };
  observe(page);await checkFixture(page);
  const history=await browser.newPage(options);observe(history);
  await history.goto(url(file)+"#development?worldId=a&nodeId=shared");
  const detail=history.locator("#dev-details");
  await detail.getByRole("heading",{name:"Общая задача"}).waitFor();
  assert.match(await history.locator("#dev-world").textContent(),/Мир A · Архив/);
  assert.equal(await history.locator("#dev-dock").isVisible(),false);
  assert.equal(await history.locator("#dev-pair").isVisible(),false);
  assert.equal(await detail.locator(".dev-add, .dev-copy").count(),0);
  assert.equal(await detail.locator(".dev-dependency a").count(),0,"from is context, including in old worlds");
  await detail.locator('[data-node-id="finish"]').click();
  assert.match(history.url(),/worldId=a&nodeId=finish/);
  await history.goBack();
  await detail.getByRole("link",{name:"Открыть на карте"}).click();
  await currentTitle(history,"Мир A");
  assert.equal(await history.evaluate(()=>window.__map.NB.shared.st),"future");
  await history.goto(url(file)+"#development?worldId=b&nodeId=finish");
  await detail.getByRole("heading",{name:"Последняя проверка"}).waitFor();
  assert.match(await detail.innerText(),/Зависимости не разобраны/);
  assert.equal(await detail.locator(".dev-copy").count(),1);
  await detail.getByRole("button",{name:"Копировать запрос на разбор"}).waitFor();
  assert.equal(await detail.getByRole("button",{name:"Назначить",exact:true}).count(),0);
  await history.close();
  const realPage=await browser.newPage(options);observe(realPage);await checkReal(realPage);
  const memory=await browser.newPage(options);observe(memory);
  await memory.addInitScript(()=>Object.defineProperty(window,"localStorage",{get(){throw new DOMException("Storage denied","SecurityError")}}));
  await memory.goto(url(file)+"#atlas");await memory.waitForSelector('body[data-ready="1"]');
  await memory.evaluate(()=>window.__map.flyTo({x:22,y:99,k:.53},{instant:true}));
  const saved=await camera(memory);
  await overview(memory);await openWorld(memory,"a","Мир A");
  await overview(memory);await memory.locator("#world-current").click();await memory.locator("#map").waitFor();
  assert.deepEqual(await camera(memory),saved);
  assert.deepEqual(requests,[],"offline worlds made no network requests");
  assert.deepEqual(errors,[],"no browser errors");
  console.log("Worlds: offline navigation, archive immutability, storage fallback, imports and catalog validation passed.");
 }finally{await browser.close()}
})().catch(error=>{console.error(error);process.exitCode=1});
