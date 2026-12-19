"use strict";
const {chromium}=require("playwright");
const fs=require("fs"),path=require("path"),assert=require("node:assert/strict");
const {pathToFileURL}=require("url");
const out=process.argv[2]||"/tmp/atlas-preview";fs.mkdirSync(out,{recursive:true});
const local=filename=>pathToFileURL(path.resolve(__dirname,filename)).href;
(async()=>{
 const options={headless:true,args:["--allow-file-access-from-files"]};
 if(process.env.CHROME_BIN){options.executablePath=process.env.CHROME_BIN}
 const b=await chromium.launch(options);
 try{
 const page=await b.newPage({viewport:{width:1440,height:1000},deviceScaleFactor:1});
 let errors=[];page.on("pageerror",e=>errors.push(String(e)));
 await page.goto(local("ideas.html"));await page.locator(".card").first().waitFor();await page.evaluate(()=>document.fonts.ready);
 assert.equal(await page.locator(".card").count(),26);
 assert.equal(await page.locator("#count-constraints").textContent(),"15");
 assert.equal(await page.locator("#count-wishes").textContent(),"10");
 assert.equal(await page.locator("#count-references").textContent(),"7");
 assert.equal(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1),true,"desktop horizontal overflow");
 await page.screenshot({path:path.join(out,"zamysel-ideas.png")});
 // A compact preview in a grouped CI log makes visual inspection possible from a text-only job-log connector.
 const preview=await page.screenshot({type:"jpeg",quality:42});console.log("::group::Document screenshot preview (JPEG base64)");console.log("ATLAS_PREVIEW_JPEG:"+preview.toString("base64"));console.log("::endgroup::");
 await page.locator("#search").fill("нива");assert((await page.locator(".card").count())>0 && (await page.locator(".card").count())<26);
 await page.locator("#search").fill("");
 const i=page.locator('.card[data-id="I-13"]');
 await i.locator("[data-priority]").selectOption("P1");await i.locator('[data-pick="later"]').click();
 await i.locator("[data-note-toggle]").click();await i.locator("[data-note]").fill("Сначала проверить процедурную физику");
 await page.locator("#tab-constraints").click();assert.equal(await page.locator(".card").count(),15);
 assert.match(await page.locator('.card[data-id="L-25"]').textContent(),/громкоговоритель|громкоговорителю/);
 await page.screenshot({path:path.join(out,"zamysel-constraints.png")});
 await page.locator("#kind").selectOption("owner");assert.equal(await page.locator(".card").count(),9);
 await page.locator("#kind").selectOption("");await page.locator('.card[data-id="L-04"] [data-pick="later"]').click();
 await page.locator("#tab-references").click();assert.equal(await page.locator(".card").count(),7);
 await page.screenshot({path:path.join(out,"zamysel-references.png")});
 await page.locator("#tab-wishes").click();await page.locator("#new-here").click();
 await page.locator("#add-title").fill("Тестовая хотелка");await page.locator("#add-intent").fill("Проверить добавление и экспорт");
 await page.locator("#add-form button[type=submit]").click();
 assert.equal(await page.locator(".card").count(),11);
 await page.locator("#export").click();let t=await page.locator("#export-text").inputValue();
 for(const x of ["I-13","L-04","Тестовая хотелка","Сначала проверить процедурную физику","P1","Позже","Пересмотреть"])assert(t.includes(x),x+" missing");
 assert(!t.includes("I-01 —"),"unchanged idea exported");
 const [download]=await Promise.all([page.waitForEvent("download"),page.locator("#download").click()]);
 assert.equal(download.suggestedFilename(),"kvartal01-zamysel-review.txt");
 const downloaded=fs.readFileSync(await download.path(),"utf8");assert.equal(downloaded,t);
 await page.locator("#copy").click();await page.waitForFunction(()=>/Скопировано|Текст выделен/.test(document.querySelector("#toast").textContent));
 assert(/Скопировано|Текст выделен/.test(await page.locator("#toast").textContent()),"copy/fallback");

 await page.locator('[data-close="export-dialog"]').click();await page.reload();await page.locator("#tab-wishes").click();assert.equal(await page.locator(".card").count(),11);
 await page.locator("#tab-ideas").click();assert.equal(await page.locator('.card[data-id="I-13"] [data-pick="later"]').getAttribute("aria-pressed"),"true");
 const mobile=await b.newPage({viewport:{width:390,height:844},deviceScaleFactor:1,isMobile:true,hasTouch:true});mobile.on("pageerror",e=>errors.push(String(e)));
 await mobile.goto(local("ideas.html"));await mobile.locator(".card").first().waitFor();await mobile.evaluate(()=>document.fonts.ready);
 assert.equal(await mobile.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+2),true,"mobile horizontal overflow");
 await mobile.screenshot({path:path.join(out,"zamysel-mobile.png")});
 await page.goto(local("kvartal01-map.html")+"?nointro&poster");await page.waitForSelector('body[data-ready="1"]',{timeout:25000});await page.evaluate(()=>document.fonts.ready);
 await page.screenshot({path:path.join(out,"atlas.png")});
 await page.evaluate(()=>window.__map.select("a-reaction",false));
 const panel=page.locator("#panel.open");
 assert.equal(await panel.locator('a[href$="/pull/126"]').count(),1);
 assert.equal(await panel.locator('a[href$="/docs/unity/character-reaction.md"]').count(),1);
 await panel.screenshot({path:path.join(out,"atlas-reaction.png"),animations:"disabled"});
 assert.deepEqual(errors,[],"browser errors");console.log("Desktop/mobile, four sections, filters, owner selection, addition, export, reload and Atlas verified.");
 }finally{await b.close()}
})().catch(err=>{console.error(err);process.exit(1)});
