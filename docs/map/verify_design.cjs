"use strict";
const {chromium}=require("playwright");
const fs=require("fs"),path=require("path"),assert=require("node:assert/strict");
const {pathToFileURL}=require("url");
const out=process.argv[2]||"/tmp/atlas-preview";fs.mkdirSync(out,{recursive:true});
const local=filename=>pathToFileURL(path.resolve(__dirname,filename)).href;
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
   rings:hubs.map(hub=>{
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
 assert.match(result.primary,/следующий шаг/i);
 assert(result.routeWidth>result.branchWidth,"the main route stands out");
}
(async()=>{
 const options={headless:true,args:["--allow-file-access-from-files"]};
 if(process.env.CHROME_BIN){options.executablePath=process.env.CHROME_BIN}
 const b=await chromium.launch(options);
 try{
 const page=await b.newPage({viewport:{width:1440,height:1000},deviceScaleFactor:1,offline:true});
 let errors=[];page.on("pageerror",e=>errors.push(String(e)));
 const nav=page.locator("#workspace-nav");
 const design=page.locator("#design-view");
 await page.goto(local("kvartal01-map.html")+"?nointro");
 await page.waitForSelector('body[data-ready="1"]');
 await checkOverview(page);
 const original=await page.evaluate(()=>window.__map.NB["w-imp"].st);
 await page.evaluate(st=>window.__map.setStatus("w-imp",st==="done"?"after":"done",false),original);
 await checkOverview(page);
 await page.evaluate(st=>window.__map.setStatus("w-imp",st,false),original);
 for(const [width,height] of [[1024,768],[1280,720],[1440,1000]]){
  await page.setViewportSize({width,height});
  await page.waitForFunction(()=>{
   const {x,y,k}=window.__map.homeView(),matrix=document.querySelector("#cam").getCTM();
   return Math.abs(matrix.a-k)<.0001&&Math.abs(matrix.e+x*k-innerWidth/2)<.1&&Math.abs(matrix.f+y*k-innerHeight/2)<.1;
  });
  await checkOverview(page);
 }
 await page.evaluate(()=>window.__map.flyTo({x:310,y:120,k:.72},{instant:true}));
 const atlasPosition=await page.evaluate(()=>({...window.__map.cam}));
 await nav.getByRole("link",{name:"Замысел"}).click();
 await design.locator(".card").first().waitFor();await page.evaluate(()=>document.fonts.ready);
 assert.equal(new URL(page.url()).hash,"#zamysel");
 assert.equal(await nav.getByRole("link",{name:"Замысел"}).getAttribute("aria-current"),"page");
 assert.equal(await design.locator(".card").count(),26);
 assert.equal(await design.locator("#count-constraints").textContent(),"15");
 assert.equal(await design.locator("#count-wishes").textContent(),"10");
 assert.equal(await design.locator("#count-references").textContent(),"7");
 assert.equal(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1),true,"desktop horizontal overflow");
 await page.screenshot({path:path.join(out,"zamysel-ideas.png")});
 // A compact preview in a grouped CI log makes visual inspection possible from a text-only job-log connector.
 const preview=await page.screenshot({type:"jpeg",quality:42});console.log("::group::Document screenshot preview (JPEG base64)");console.log("ATLAS_PREVIEW_JPEG:"+preview.toString("base64"));console.log("::endgroup::");
 await design.locator("#search").fill("нива");assert((await design.locator(".card").count())>0 && (await design.locator(".card").count())<26);
 await design.locator("#search").fill("");
 const i=design.locator('.card[data-id="I-13"]');
 await i.locator("[data-priority]").selectOption("P1");await i.locator('[data-pick="later"]').click();
 await i.locator("[data-note-toggle]").click();await i.locator("[data-note]").fill("Сначала проверить процедурную физику");
 await design.locator("#tab-constraints").click();assert.equal(await design.locator(".card").count(),15);
 assert.match(await design.locator('.card[data-id="L-25"]').textContent(),/громкоговоритель|громкоговорителю/);
 await page.screenshot({path:path.join(out,"zamysel-constraints.png")});
 await design.locator("#kind").selectOption("owner");assert.equal(await design.locator(".card").count(),9);
 await design.locator("#kind").selectOption("");await design.locator('.card[data-id="L-04"] [data-pick="later"]').click();
 await design.locator("#tab-references").click();assert.equal(await design.locator(".card").count(),7);
 await page.screenshot({path:path.join(out,"zamysel-references.png")});
 await design.locator("#tab-wishes").click();await design.locator("#new-here").click();
 await design.locator("#add-title").fill("Тестовая хотелка");await design.locator("#add-intent").fill("Проверить добавление и экспорт");
 await design.locator("#add-form button[type=submit]").click();
 assert.equal(await design.locator(".card").count(),11);
 await design.locator("#export").click();let t=await design.locator("#export-text").inputValue();
 for(const x of ["I-13","L-04","Тестовая хотелка","Сначала проверить процедурную физику","P1","Позже","Пересмотреть"])assert(t.includes(x),x+" missing");
 assert(!t.includes("I-01 —"),"unchanged idea exported");
 const [download]=await Promise.all([page.waitForEvent("download"),design.locator("#download").click()]);
 assert.equal(download.suggestedFilename(),"kvartal01-zamysel-review.txt");
 const downloaded=fs.readFileSync(await download.path(),"utf8");assert.equal(downloaded,t);
 const [backup]=await Promise.all([page.waitForEvent("download"),design.locator("#backup").click()]);
 const backupPath=await backup.path();
 assert.equal(JSON.parse(fs.readFileSync(backupPath,"utf8")).format,"kvartal-zamysel-v2");
 await design.locator("#copy").click();await page.waitForFunction(()=>/Скопировано|Текст выделен/.test(document.querySelector("#design-view").shadowRoot.querySelector("#toast").textContent));
 assert(/Скопировано|Текст выделен/.test(await design.locator("#toast").textContent()),"copy/fallback");

 await design.locator('[data-close="export-dialog"]').click();await nav.getByRole("link",{name:"Атлас"}).click();
 await page.locator("#map").waitFor();
 assert.equal(await page.locator("#map").isVisible(),true);
 assert.equal(await design.isVisible(),false);
 assert.deepEqual(await page.evaluate(()=>({...window.__map.cam})),atlasPosition);
 await nav.getByRole("link",{name:"Замысел"}).click();
 await design.waitFor();
 assert.equal(await design.locator("#tab-wishes").getAttribute("aria-selected"),"true");
 await page.reload();await design.locator("#tab-wishes").click();assert.equal(await design.locator(".card").count(),11);
 await design.locator("#tab-ideas").click();assert.equal(await design.locator('.card[data-id="I-13"] [data-pick="later"]').getAttribute("aria-pressed"),"true");
 const mobile=await b.newPage({viewport:{width:390,height:844},deviceScaleFactor:1,isMobile:true,hasTouch:true,offline:true});mobile.on("pageerror",e=>errors.push(String(e)));
 await mobile.goto(local("ideas.html"));
 await mobile.locator("#design-view .card").first().waitFor();
 assert.equal(new URL(mobile.url()).hash,"#zamysel","legacy link opens the design view");await mobile.evaluate(()=>document.fonts.ready);
 assert.equal(await mobile.locator("#design-view").evaluate(el=>el.scrollWidth<=el.clientWidth+2),true,"mobile horizontal overflow");
 await mobile.screenshot({path:path.join(out,"zamysel-mobile.png")});
 const mobileDesign=mobile.locator("#design-view");
 await mobileDesign.locator("#export").click();
 mobile.once("dialog",dialog=>dialog.accept());
 await mobileDesign.locator("#restore-file").setInputFiles(backupPath);
 await mobileDesign.locator('[data-close="export-dialog"]').click();
 await mobileDesign.locator("#tab-wishes").click();
 await mobileDesign.getByText("Тестовая хотелка",{exact:true}).waitFor();
 // Проверяем Атлас в настольном браузере с мышью.
 await page.goto(local("kvartal01-map.html")+"?nointro");
 await page.waitForSelector('body[data-ready="1"]');
 await page.evaluate(()=>window.__map.flyTo(window.__map.allView(),{instant:true}));
 await page.locator("#map[data-compact]").waitFor();
 const room=page.locator('#Lnode .node[data-id="room"]');
 assert((await room.locator(".tok use").boundingBox()).width>=36,"main glyph stays legible in overview");
 assert.equal(await page.locator('#Lnode .node[data-id="hz-m0"] .tok use').getAttribute("href"),"#i-flag");
 await page.locator('#Lnode .node[data-id="r-menu"] .dot').waitFor();
 assert.equal(await page.locator('#Lnode .node[data-id="r-menu"] .tok use').isVisible(),false);
 await checkOverview(page);
 await room.locator(".tok use").click();
 await page.locator("#panel.open").getByRole("heading",{name:"Кабинет 203 в Unity"}).waitFor();
 await page.emulateMedia({reducedMotion:"reduce"});
 await page.goto(local("kvartal01-map.html")+"?nointro");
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
 await page.evaluate(()=>window.__map.flyTo(window.__map.homeView(),{instant:true}));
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
 assert.deepEqual(errors,[],"browser errors");console.log("Offline views, shared navigation, decisions, export, label collisions, drag and zoom verified.");
 }finally{await b.close()}
})().catch(err=>{console.error(err);process.exit(1)});
