// Offline test of a downloaded Atlas page and a #203 snapshot. Does not post comments.
const fs=require('node:fs'), assert=require('node:assert/strict');
const {chromium}=require('playwright');
const [htmlFile,jsonFile,sha='3a8bb8e9dce68eeb359bff014d2db4951c333571']=process.argv.slice(2);
assert(/^[a-f\d]{40}$/.test(sha));
const pageText=fs.readFileSync(htmlFile,'utf8');
const entries=JSON.parse(fs.readFileSync(jsonFile,'utf8')).entries;
const key='work-i13-zvezda';
(async()=>{
 const browser=await chromium.launch({executablePath:process.env.CHROMIUM||'/usr/bin/chromium'});
 try{
  const page=await browser.newPage({offline:true});
  await page.route('**/*',r=>r.abort());
  assert(pageText.includes('window.__map={'));
  await page.setContent(pageText.replace('window.__map={','window.testJournal=replayJournal;window.__map={'));
  const test=await page.evaluate(({entries,key,sha})=>{
   const base=entries.find(c=>c.body.startsWith('АТЛАС '+key+' ПОЛУЧИЛ')&&c.body.includes('Результат: #269'));
   if(!base)throw Error('Снимок ещё не содержит получение #269');
   const state=()=>{
    const {jobs,received}=window.testJournal(entries),job=jobs[key];
    return {name:job.chat,mode:job.team.section,phase:job.phase,tasks:job.team.tasks.map(t=>t.issue),
     pr:job.pr,doc:job.handoffUrl,receipts:[...received.values()].map(r=>r.issue).filter(n=>[231,232,233,234,235,268,269].includes(n)).sort()};
   };
   const add=body=>entries.push({...base,id:9e10+entries.length,body:'АТЛАС '+key+' '+body});
   const before=state();
   if(before.name!=='Пашок')throw Error('Уже другой ведущий. Сверьте историю.');
   if(before.phase!=='ПЕРЕДАЮ')add('ПЕРЕДАЮ\nИмя исполнителя: Пашок\nПередача: Команда\nХендофф: https://github.com/rullina/kvartal01/blob/'+sha+'/docs/unity/i13-pashok.md\nСейчас: Проверка на локальной копии');
   const offered=state();
   add('ВЗЯЛ\nИмя исполнителя: Тест получения\nРежим: Просолка\nСейчас: Принимаю команду и сверяю результаты.');
   const accepted=state();
   add('ДЕЛАЮ\nИмя исполнителя: Пашок\nСейчас: Запоздавшее сообщение');
   const late=state();
   return {before,offered,accepted,late};
  },{entries,key,sha});
  console.log(JSON.stringify(test,null,2));
  for(const s of Object.values(test)){
   assert.equal(s.mode,'prosolka');assert.deepEqual(s.tasks,[268,269]);
   assert.deepEqual(s.receipts,[231,232,233,234,235,268,269]);assert.equal(s.pr,265);
  }
  assert.equal(test.offered.phase,'ПЕРЕДАЮ');
  assert.equal(test.accepted.phase,'ВЗЯЛ');
  assert.equal(test.accepted.name,'Тест получения');
  assert.equal(test.accepted.doc,test.offered.doc);
  assert.deepEqual(test.late,test.accepted);
  console.log('PASS · Приём смоделирован локально, записи в GitHub не выполнялись.');
 }finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1});
