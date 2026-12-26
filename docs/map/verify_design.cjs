"use strict";
// Desktop checks for the Atlas page and the Design catalog. Screenshots go to the output directory.
const {chromium}=require("playwright");
const fs=require("fs"),path=require("path"),assert=require("node:assert/strict");
const {pathToFileURL}=require("url");
const out=process.argv[2]||"/tmp/atlas-preview";fs.mkdirSync(out,{recursive:true});
const local=filename=>pathToFileURL(path.resolve(__dirname,filename)).href;
const catalogue=JSON.parse(fs.readFileSync(path.resolve(__dirname,"ideas.json"),"utf8"));
const atlas=JSON.parse(fs.readFileSync(path.resolve(__dirname,"atlas.json"),"utf8"));
const SNAPSHOT="https://raw.githubusercontent.com/rullina/kvartal01/atlas-live-data/snapshot.json";

async function checkAtlas(browser,errors){
 const stamp="2026-01-10T12:00:00Z";
 const cutoff="2026-01-08T12:00:00Z",older="2026-01-08T11:59:59Z";
 const record=(id,head,fields,association="OWNER",at=stamp)=>({id,created_at:at,author_association:association,
  body:["АТЛАС "+head,...fields].join("\n")});
 const snapshot={version:1,updatedAt:stamp,
  entries:[
   record(1,"work-a ВЗЯЛ",["Имя исполнителя: A","Задача: <img src=x onerror=alert(1)>","Сейчас: start"]),
   record(2,"work-a ВЗЯЛ",["Имя исполнителя: B","Задача: stolen"]),
   record(3,"work-a ЖДУ",["Имя исполнителя: A","От вас: Pick a build."]),
   record(4,"work-b ВЗЯЛ",["Имя исполнителя: C","Задача: Done task"],"OWNER",older),
   record(5,"work-b ГОТОВО",["Имя исполнителя: C","Сейчас: Delivered."],"OWNER",older),
   record(6,"work-c ВЗЯЛ",["Имя исполнителя: D","Задача: Outsider"],"NONE"),
   record(7,"work-d ВЗЯЛ",["Имя исполнителя: E","Задача: Stale"],"OWNER",older),
   // Acceptance under a wrong name, or before delivery, changes nothing.
   record(8,"work-a ПРИНЯТО",["Имя исполнителя: B"]),
   record(9,"work-a ПРИНЯТО",["Имя исполнителя: A"]),
   record(10,"work-e ВЗЯЛ",["Имя исполнителя: L","Задача: Team"]),
   record(11,"work-e ПОЛУЧИЛ ЧАСТЬ",["Имя исполнителя: L","Результат: #350","Сейчас: CSV missing.","От вас: Send the CSV."]),
   record(12,"work-e НЕ ПОЛУЧИЛ",["Имя исполнителя: L","Результат: #351","Сейчас: Nothing yet.","От вас: Send the report."]),
   record(13,"work-e ПОЛУЧИЛ",["Имя исполнителя: L","Результат: #351","Сейчас: Verified."]),
   record(14,"work-f ВЗЯЛ",["Имя исполнителя: F","Задача: At cutoff"],"MEMBER",cutoff),
   record(15,"work-f ЖДУ",["Имя исполнителя: F","От вас: Choose a route."],"MEMBER",cutoff)],
  pulls:[{number:5,state:"open",title:"Open change",draft:true,updated_at:older}],runs:[]};
 for(const [width,height] of [[1024,768],[1440,900],[1920,1080]]){
  const page=await browser.newPage({viewport:{width,height}});
  page.on("pageerror",e=>errors.push(String(e)));
  page.on("dialog",d=>{errors.push("dialog "+d.message());d.dismiss()});
  await page.route(SNAPSHOT,route=>route.fulfill({json:snapshot,headers:{"access-control-allow-origin":"*"}}));
  await page.goto(local("kvartal01-map.html"));
  await page.locator(".mnode.task").first().waitFor();
  const current=atlas.phases.find(p=>p.id===atlas.current);
  assert.equal(await page.locator("#next h2").innerText(),current.id+" · "+current.name);
  const progress=page.locator("#next progress");
  assert.equal(await progress.getAttribute("max"),String(current.tasks.length));
  assert.equal(await progress.getAttribute("value"),String(current.tasks.filter(t=>t.state==="done").length));
  assert.equal(await page.locator("#next .evidence a").getAttribute("href"),"https://github.com/rullina/kvartal01/actions/runs/"+atlas.release.run);
  assert.deepEqual(await page.locator("#next .build-route a").allTextContents(),atlas.release.steps.map(s=>s.task));
  for(const step of atlas.release.steps){
   assert.equal(await page.locator('[id="task-'+step.task+'"]').count(),1);
  }
  assert.match(await page.locator("#"+current.id+"[open] summary .tag").textContent(),/^Current phase/);
  assert.equal(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1),true,"overflow at "+width);
  await page.waitForTimeout(600);
  await page.screenshot({path:path.join(out,"atlas-top-"+width+".png")});
  for(const id of ["next","asks","roadmap","systems","play","rules","work"]){
   await page.evaluate(id=>location.hash=id,id);
   await page.locator("#"+id).waitFor();
   await page.waitForTimeout(500);
   await page.screenshot({path:path.join(out,"atlas-"+id+"-"+width+".png")});
  }
  const work=await page.locator("#work").innerText();
  assert(work.includes("Asked of you (3)")&&work.includes("In progress (3)"),"a waiting task counts in both sections");
  assert(work.includes("Choose a route.")&&work.includes("At cutoff")&&!work.includes("Stale"),"the snapshot window includes exactly 48 hours");
  assert(work.includes("Recently finished (1)")&&work.includes("Open pull requests (1)")&&work.includes("#5 · draft"),
   "the age filter does not hide older deliveries or open drafts");
  assert(work.includes("Send the CSV.")&&!work.includes("Send the report."),"partial receipts stay until a full one");
  assert(work.includes("Done task")&&work.includes("Open change")&&!work.includes("stolen")&&!work.includes("Outsider"));
  assert.equal(await page.locator("#work img").count(),0,"journal text stays text");
  const tasks=atlas.phases.flatMap(p=>p.tasks);
  await page.locator("header [data-map]").click();
  await page.locator(".board").waitFor();
  assert.equal(await page.locator(".mnode.task").count(),tasks.length,"every task on the one map");
  assert.equal(await page.locator(".scene").count(),atlas.phases.length,"a picture per phase");
  // Readable at a glance: no label covers another and nothing falls outside the map.
  const clashes=await page.evaluate(()=>{
   const view=document.querySelector(".view").getBoundingClientRect();
   const boxes=[...document.querySelectorAll(".mnode,.head,.mroot,.hint")].map(n=>[n.dataset.task||n.dataset.phase||n.className,n.getBoundingClientRect()]);
   const out=boxes.filter(([,r])=>r.left<view.left||r.right>view.right||r.top<view.top||r.bottom>view.bottom).map(([k])=>"outside "+k);
   boxes.forEach(([a,r],i)=>boxes.slice(i+1).forEach(([b,q])=>{if(r.left<q.right&&q.left<r.right&&r.top<q.bottom&&q.top<r.bottom)out.push(a+"/"+b)}));
   return out;
  });
  assert.deepEqual(clashes,[],"map layout at "+width);
  // The map is its own page: the wheel zooms it and nothing scrolls; a drag that starts on a card moves it.
  const scaleNow=()=>page.evaluate(()=>new DOMMatrix(getComputedStyle(document.querySelector(".world")).transform));
  const fitted=await scaleNow();
  await page.mouse.move(width/2,500);await page.mouse.wheel(0,-400);await page.waitForTimeout(100);
  assert((await scaleNow()).a>fitted.a*1.5,"wheel zooms in");
  assert.equal(await page.evaluate(()=>scrollY),0,"map page does not scroll");
  await page.getByRole("button",{name:"Fit",exact:true}).click();await page.waitForTimeout(600);
  const card=await page.locator('.mnode[data-task="P1.4"]').boundingBox();
  await page.mouse.move(card.x+20,card.y+20);await page.mouse.down();await page.mouse.move(card.x-60,card.y+60,{steps:4});await page.mouse.up();
  assert(Math.abs((await scaleNow()).e-fitted.e+80)<2,"drag moves the map");
  assert.equal(await page.locator(".drawer").isVisible(),false,"a drag is not a click");
  await page.getByRole("button",{name:"Fit",exact:true}).click();await page.waitForTimeout(600);
  await page.locator('[data-filter="you"]').click();
  assert.equal(await page.locator(".mnode.task:not(.dim)").count(),tasks.filter(t=>t.you).length,"needs-you filter");
  await page.locator('[data-filter="all"]').click();
  await page.locator('.mnode[data-task="P2.5"]').hover();
  await page.screenshot({path:path.join(out,"atlas-trace-"+width+".png")});
  await page.locator('.scene[data-scene="P3"]').click();
  await page.waitForTimeout(700);
  await page.screenshot({path:path.join(out,"atlas-zoom-"+width+".png")});
  await page.keyboard.press("Escape");
  await page.waitForTimeout(700);
  await page.locator('.mnode[data-task="P1.4"]').click();
  await page.screenshot({path:path.join(out,"atlas-focus-"+width+".png")});
  await page.locator(".drawer").getByRole("link",{name:"Open in roadmap"}).click();
  await page.locator("#P1[open] #task-P1\\.4").waitFor();
  await page.goto(local("kvartal01-map.html")+"#development?team=issue-1");
  await page.waitForURL(/archive\/atlas-2026-12-22\.html#development\?team=issue-1$/);
  await page.goto(local("kvartal01-map.html")+"#P5");
  await page.locator("#P5[open]").waitFor();
  await page.close();
 }
 const offline=await browser.newPage({offline:true});
 await offline.goto(local("kvartal01-map.html")+"#work");
 await offline.getByText("The live journal can't load here.").waitFor();
 await offline.close();
}

(async()=>{
 const b=await chromium.launch(process.env.CHROME_BIN?{executablePath:process.env.CHROME_BIN}:{});
 try{
 const errors=[];
 await checkAtlas(b,errors);
 const page=await b.newPage({viewport:{width:1440,height:900},offline:true,acceptDownloads:true});
 page.on("pageerror",e=>errors.push(String(e)));
 const design=page.locator("#design-view");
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
 await backupPage.close();
 assert.deepEqual(errors,[],"browser errors");
 console.log("Atlas views, journal summary and Design catalog verified.");
 }finally{await b.close()}
})().catch(err=>{console.error(err);process.exit(1)});
