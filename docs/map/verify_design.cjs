"use strict";
const {chromium}=require("playwright");
const fs=require("fs"),path=require("path"),assert=require("node:assert/strict");
const {pathToFileURL}=require("url");
const out=process.argv[2]||"/tmp/atlas-preview";fs.mkdirSync(out,{recursive:true});
const local=filename=>pathToFileURL(path.resolve(__dirname,filename)).href;
const catalogue=JSON.parse(fs.readFileSync(path.resolve(__dirname,"ideas.json"),"utf8"));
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
 assert.equal(await nav.locator('[aria-current="page"]').textContent(),"Атлас");
 assert.equal(await nav.getByRole("link",{name:"Ассеты",exact:true}).getAttribute("href"),"https://github.com/rullina/assets/blob/main/README.md");
 await page.evaluate(()=>window.__map.flyTo({x:310,y:120,k:.72},{instant:true}));
 const atlasPosition=await page.evaluate(()=>({...window.__map.cam}));
 await nav.getByRole("link",{name:"Замысел"}).click();
 await design.locator(".card").first().waitFor();await page.evaluate(()=>document.fonts.ready);
 assert.equal(new URL(page.url()).hash,"#zamysel");
 assert.equal(await nav.getByRole("link",{name:"Замысел"}).getAttribute("aria-current"),"page");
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
 await design.locator("#search").fill("нива");assert((await design.locator(".card").count())>0 && (await design.locator(".card").count())<catalogue.ideas.length);
 await design.locator("#search").fill("");
 const i=design.locator('.card[data-id="I-13"]');
 await i.locator("[data-priority]").selectOption("P1");await i.locator('[data-pick="later"]').click();
 await i.locator("[data-note-toggle]").click();await i.locator("[data-note]").fill("Сначала проверить процедурную физику");
 const driver=design.locator('.card[data-id="I-06"]');
 await driver.locator("[data-note-toggle]").click();
 await driver.locator("[data-note]").fill("Проверить обзор из салона");
 await design.locator("#tab-constraints").click();assert.equal(await design.locator(".card").count(),catalogue.constraints.length);
 assert.match(await design.locator('.card[data-id="L-25"]').textContent(),/громкоговоритель|громкоговорителю/);
 await page.screenshot({path:path.join(out,"zamysel-constraints.png")});
 await design.locator("#kind").selectOption("owner");assert.equal(await design.locator(".card").count(),catalogue.constraints.filter(item=>item.kind==="owner").length);
 await design.locator("#kind").selectOption("");await design.locator('.card[data-id="L-04"] [data-pick="later"]').click();
 await design.locator("#tab-references").click();assert.equal(await design.locator(".card").count(),catalogue.references.length);
 await page.screenshot({path:path.join(out,"zamysel-references.png")});
 await design.locator("#tab-wishes").click();await design.locator("#new-here").click();
 await design.locator("#add-title").fill("Тестовая хотелка");await design.locator("#add-intent").fill("Проверить добавление и экспорт");
 await design.locator("#add-form button[type=submit]").click();
 assert.equal(await design.locator(".card").count(),catalogue.wishes.length+1);
 await design.locator("#export").click();let t=await design.locator("#export-text").inputValue();
 for(const x of ["I-13","L-04","Тестовая хотелка","Сначала проверить процедурную физику","P1","Позже","Пересмотреть"])assert(t.includes(x),x+" missing");
 assert(!t.includes("I-01 —"),"unchanged idea exported");
 const driverReview=t.split("\n\n").find(entry=>entry.includes("I-06 —"));
 assert.match(driverReview,/Комментарий: Проверить обзор из салона/);
 assert.doesNotMatch(driverReview,/^(Приоритет|Решение):/m,"a note must not export the catalog's decision or priority");
 const [download]=await Promise.all([page.waitForEvent("download"),design.locator("#download").click()]);
 assert.equal(download.suggestedFilename(),"kvartal01-zamysel-review.txt");
 const downloaded=fs.readFileSync(await download.path(),"utf8");assert.equal(downloaded,t);
 const [backup]=await Promise.all([page.waitForEvent("download"),design.locator("#backup").click()]);
 const backupPath=await backup.path();
 const backupData=JSON.parse(fs.readFileSync(backupPath,"utf8"));
 assert.equal(backupData.format,"kvartal-zamysel-v3");
 assert.deepEqual(backupData.overrides["I-06"],{note:"Проверить обзор из салона"});
 await design.locator("#copy").click();await page.waitForFunction(()=>/Скопировано|Текст выделен/.test(document.querySelector("#design-view").shadowRoot.querySelector("#toast").textContent));
 assert(/Скопировано|Текст выделен/.test(await design.locator("#toast").textContent()),"copy/fallback");

 await design.locator('[data-close="export-dialog"]').click();await nav.getByRole("link",{name:"Атлас",exact:true}).click();
 await page.locator("#map").waitFor();
 assert.equal(await page.locator("#map").isVisible(),true);
 assert.equal(await design.isVisible(),false);
 assert.deepEqual(await page.evaluate(()=>({...window.__map.cam})),atlasPosition);
 await nav.getByRole("link",{name:"Замысел"}).click();
 await design.waitFor();
 assert.equal(await design.locator("#tab-wishes").getAttribute("aria-selected"),"true");
 await page.reload();await design.locator("#tab-wishes").click();assert.equal(await design.locator(".card").count(),catalogue.wishes.length+1);
 await design.locator("#tab-ideas").click();assert.equal(await design.locator('.card[data-id="I-13"] [data-pick="later"]').getAttribute("aria-pressed"),"true");

 const updatedFile=path.resolve(out,"updated-catalogue.html");
 const html=fs.readFileSync(path.join(__dirname,"kvartal01-map.html"),"utf8");
 fs.writeFileSync(updatedFile,html.replace(/(<script[^>]+id="design-data">)([\s\S]*?)(<\/script>)/,(_match,open,json,close)=>{
  const catalogue=JSON.parse(json);
  Object.assign(catalogue.ideas.find(idea=>idea.id==="I-06"),{decision:"later",priority:"P2"});
  Object.assign(catalogue.ideas.find(idea=>idea.id==="I-13"),{
   decision:"later",priority:"P1",owner_note:"Сначала проверить процедурную физику"
  });
  return open+JSON.stringify(catalogue).replaceAll("</","<\\/")+close;
 }));
 const updated=await b.newPage({offline:true});updated.on("pageerror",e=>errors.push(String(e)));
 await updated.addInitScript(()=>localStorage.setItem("kvartal-zamysel-review-v2",JSON.stringify({
  overrides:{"I-05":{decision:"later",priority:"P0",note:"Старая заметка"}},drafts:[]
 })));
 await updated.goto(pathToFileURL(updatedFile).href+"#zamysel");
 const updatedDesign=updated.locator("#design-view");
 const migrated=updatedDesign.locator('.card[data-id="I-05"]');
 assert.equal(await migrated.locator("[data-note]").inputValue(),"Старая заметка");
 assert.equal(await migrated.locator('[data-pick="later"]').getAttribute("aria-pressed"),"true");
 const updatedDriver=updatedDesign.locator('.card[data-id="I-06"]');
 const updatedPhysics=updatedDesign.locator('.card[data-id="I-13"]');
 await updatedPhysics.locator('[data-pick="drop"]').click();
 await updatedPhysics.locator("[data-priority]").selectOption("P3");
 await updatedPhysics.locator("[data-note]").fill("Другая локальная заметка");
 await updatedDesign.locator("#export").click();
 updated.once("dialog",dialog=>dialog.accept());
 await updatedDesign.locator("#restore-file").setInputFiles(backupPath);
 await updatedDesign.getByText("Копия загружена",{exact:true}).waitFor();
 await updatedDesign.locator('[data-close="export-dialog"]').click();
 assert.equal(await updatedDriver.locator("[data-note]").inputValue(),"Проверить обзор из салона");
 assert.equal(await updatedDriver.locator("[data-priority]").inputValue(),"P2","the new catalogue priority survives import");
 assert.equal(await updatedDriver.locator('[data-pick="later"]').getAttribute("aria-pressed"),"true","the new catalogue decision survives import");
 assert.equal(await updatedPhysics.locator('[data-pick="later"]').getAttribute("aria-pressed"),"true","the backup decision takes precedence even when it matches the catalogue");
 assert.equal(await updatedPhysics.locator("[data-priority]").inputValue(),"P1");
 assert.equal(await updatedPhysics.locator("[data-note]").inputValue(),"Сначала проверить процедурную физику");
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

 const backupPage=await b.newPage({viewport:{width:1440,height:1000},deviceScaleFactor:1,offline:true});
 backupPage.on("pageerror",e=>errors.push(String(e)));
 await backupPage.goto(local("ideas.html"));
 const restoredDesign=backupPage.locator("#design-view");
 await restoredDesign.locator(".card").first().waitFor();
 assert.equal(new URL(backupPage.url()).hash,"#zamysel","legacy link opens the design view");
 await restoredDesign.locator("#export").click();
 backupPage.once("dialog",dialog=>dialog.accept());
 await restoredDesign.locator("#restore-file").setInputFiles(backupPath);
 await restoredDesign.locator('[data-close="export-dialog"]').click();
 await restoredDesign.locator("#tab-wishes").click();
 await restoredDesign.getByText("Тестовая хотелка",{exact:true}).waitFor();
 await backupPage.locator('#workspace-nav a[href="#atlas"]').click();
 await backupPage.waitForSelector('body[data-ready="1"]');
 await backupPage.evaluate(()=>window.__map.flyTo({...window.__map.allView(),k:.22},{instant:true}));
 await backupPage.locator("#map[data-compact]").waitFor();
 const room=backupPage.locator('#Lnode .node[data-id="room"]');
 assert((await room.locator(".tok use").boundingBox()).width>=18,"the main glyph stays legible at minimum zoom");
 assert.equal(await backupPage.locator('#Lnode .node[data-id="hz-m0"] .tok use').getAttribute("href"),"#i-flag");
 await backupPage.locator('#Lnode .node[data-id="r-menu"] .dot').waitFor();
 assert.equal(await backupPage.locator('#Lnode .node[data-id="r-menu"] .tok use').isVisible(),false);
 await backupPage.screenshot({path:path.join(out,"atlas-desktop-overview.png")});
 await room.click();
 await backupPage.locator("#panel.open").getByRole("heading",{name:"Кабинет 203 в Unity"}).waitFor();
 await page.emulateMedia({reducedMotion:"reduce"});
 await page.goto(local("kvartal01-map.html")+"?nointro&still");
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
