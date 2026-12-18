#!/usr/bin/env python3
"""Build/check the offline idea review catalogue and GitHub-readable list."""
import argparse
import collections
import html
import json
from pathlib import Path
import re

HERE = Path(__file__).resolve().parent
R = "https://github.com/rullina/kvartal01"
PRIORITIES = {"P0":"Сначала", "P1":"Лицо игры", "P2":"Расширение", "P3":"Резерв"}
APPROACH = {"reuse":"Переиспользовать контент", "native":"Реализовать нативно", "review":"Отдельно согласовать"}
DECISIONS = {"pending":"Решение не принято", "keep":"Оставить", "later":"Отложить", "drop":"Убрать"}
ORIGINS = {"evidence":"След в исходниках", "owner":"Правило владельца", "owner+evidence":"Ориентир владельца + исходники"}
E = html.escape

def source_url(s, base):
    if s.startswith(R + "/"):
        return s
    m = re.fullmatch(r"(.+):([0-9]+)(?:[–-]([0-9]+))?", s)
    if m:
        return f"{R}/blob/{base}/{m[1]}#L{m[2]}" + (f"-L{m[3]}" if m[3] else "")
    if s.startswith(("scripts/","docs/","tools/","assets/")) or s.endswith(".md"):
        return f"{R}/blob/{base}/{s}"
    return None

def validate(data):
    assert re.fullmatch(r"[a-f0-9]{40}", data["base"]), "invalid base"
    assert data["ideas"], "empty ideas"
    ids=set()
    for i in data["ideas"]:
        assert re.fullmatch(r"I-\d{2,}", i["id"]) and i["id"] not in ids, i["id"]
        ids.add(i["id"])
        assert i["priority"] in PRIORITIES and i["approach"] in APPROACH and i["decision"] in DECISIONS and i["origin"] in ORIGINS, i["id"]
        for k in ("title","icon","group","intent","unity","acceptance"):
            assert i[k].strip(), (i["id"],k)
        assert i["sources"] and all(s.strip() for s in i["sources"]), i["id"]

def source_html(s,base):
    url=source_url(s,base)
    return f'<a href="{E(url)}" target="_blank" rel="noopener">{E(s)}</a>' if url else E(s)

def source_md(s,base):
    url=source_url(s,base)
    return f"[{s}]({url})" if url else s

def markdown(data, ideas):
    rows=["# Каталог идей · Квартал 01", "", f"Отправная точка: [Godot-исходники {data['base'][:7]}]({R}/tree/{data['base']}). Дата: {data['asof']}.", "",
          data["note"], "", "[Мастер-промпт](../unity/MASTER-PROMPT.md) · [Интерактивный каталог](ideas.html) · [Карта](kvartal01-map.html) · [Объявление #118]("+R+"/issues/118)", "",
          "Решения владельца: оставить / отложить / убрать. **Приоритеты предложены, статус согласования — отдельный.** Для изменения отправь ID и решение в #118. Не означает факт реализации.",""]
    for p,label in PRIORITIES.items():
        rows += [f"## {p} · {label}", ""]
        for i in (i for i in ideas if i["priority"]==p):
            rows += [f"### {i['icon']} {i['id']} · {i['title']}", f"**{i['group']} · {APPROACH[i['approach']]} · {DECISIONS[i['decision']]}**", "",
                    f"- Зачем: {i['intent']}", f"- Источник ({ORIGINS[i['origin']]}): "+", ".join(source_md(s,data["base"]) for s in i["sources"]),
                    f"- Unity: {i['unity']}", f"- Приёмка: {i['acceptance']}", ""]
    return "\n".join(rows)+"\n"

def select_options(options, selected=None):
    return "".join(f'<option value="{E(k)}"'+(" selected" if selected==k else "")+f'>{E(v)}</option>' for k,v in options.items())

def catalogue(data, ideas):
    cards=[]
    for i in ideas:
        ident=i["id"]
        cards.append(f'''<article class="idea" data-id="{ident}" data-default-priority="{i["priority"]}" data-priority="{i["priority"]}" data-decision="{i["decision"]}" data-group="{E(i["group"])}">
          <div class="cardtop"><div class="emoji" aria-hidden="true">{E(i["icon"])}</div><div><div class="eyebrow">{ident} · {E(i["group"])}</div><h2>{E(i["title"])}</h2></div><span class="priority {i["priority"]}">{i["priority"]}</span></div>
          <div class="type">{E(APPROACH[i["approach"]])} · {E(ORIGINS[i["origin"]])}</div><p>{E(i["intent"])}</p>
          <details><summary>Как перенесём · приёмка · источники</summary><dl><dt>В Unity</dt><dd>{E(i["unity"])}</dd><dt>Что проверим</dt><dd>{E(i["acceptance"])}</dd><dt>Источники</dt><dd>{'<br>'.join(source_html(s,data["base"]) for s in i["sources"])}</dd></dl></details>
          <div class="review"><label>Приоритет<select class="choose-priority" aria-label="Приоритет {ident}">{select_options({k:k+" · "+v for k,v in PRIORITIES.items()}, i["priority"])}</select></label>
          <label>Моё решение<select class="choose-decision" aria-label="Решение {ident}">{select_options(DECISIONS,i["decision"])}</select></label></div>
          <label class="comment">Комментарий (необязательно)<textarea rows="2" placeholder="Например: после машин" aria-label="Комментарий {ident}"></textarea></label>
        </article>''')
    return TEMPLATE.replace("@@CARDS@@","\n".join(cards)).replace("@@COUNT@@",str(len(ideas))).replace("@@BASE@@",data["base"][:7]).replace("@@GROUP@@",select_options({"":"Все направления",**{g:g for g in sorted({i['group'] for i in ideas})}})).replace("@@PRIOR@@",select_options({"":"Все приоритеты",**{k:k+" · "+v for k,v in PRIORITIES.items()}})).replace("@@DECISIONS@@",select_options({"":"Все решения",**DECISIONS}))

TEMPLATE=r'''<!doctype html>
<html lang="ru"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>Квартал 01 · Каталог идей</title>
<style>
:root{color-scheme:dark;--bg:#0e1420;--card:#182233;--text:#e9edf5;--muted:#a8b8cf;--line:#344159;--accent:#b4a1ff}
*{box-sizing:border-box}body{margin:0;background:radial-gradient(ellipse at 70% 0,#26314c,transparent 55%),var(--bg);color:var(--text);font:15px/1.6 system-ui,sans-serif}
main{max-width:1320px;margin:auto;padding:32px 28px 56px}a{color:#c3b6ff;text-underline-offset:3px}nav{display:flex;flex-wrap:wrap;gap:18px;margin:0 0 28px}h1{font-size:clamp(34px,5vw,56px);line-height:1.04;letter-spacing:-.045em;margin:4px 0 14px}h2{font-size:19px;line-height:1.25;margin:1px 0}p{margin:10px 0}.eyebrow{font-size:12px;color:var(--muted);font-weight:650;letter-spacing:.025em}.lead{max-width:850px;color:#c1cde0;font-size:17px}
.legend{display:grid;grid-template-columns:repeat(4,1fr);gap:10px;margin:24px 0}.legend div{padding:14px;background:#1a2537;border:1px solid var(--line);border-radius:12px}.legend strong{display:block;font-size:17px}.legend span{font-size:13px;color:var(--muted)}
.P0{color:#ffc59a;background:#593420}.P1{color:#a7e7e4;background:#18494e}.P2{color:#d5c6ff;background:#473e69}.P3{color:#c5cbd6;background:#354355}
.controls{display:grid;grid-template-columns:2fr repeat(3,1fr);gap:10px;padding:14px;border:1px solid var(--line);border-radius:14px;background:#101b2c;margin:18px 0 8px}
label{display:flex;flex-direction:column;gap:5px;color:var(--muted);font-size:12px;font-weight:650}input,select,textarea,button{font:inherit;color:var(--text);background:#101a29;border:1px solid #53617b;border-radius:8px;padding:9px 10px;width:100%;min-width:0}textarea{resize:vertical;font-size:13px}button{width:auto;cursor:pointer;font-weight:650}button:hover,select:hover{border-color:var(--accent)}button.primary{background:#a894ff;color:#111729;border-color:#a894ff}button:focus-visible,input:focus-visible,select:focus-visible,textarea:focus-visible,summary:focus-visible{outline:2px solid #e1ceff;outline-offset:3px}
.bar{display:flex;align-items:center;justify-content:space-between;gap:12px;flex-wrap:wrap;margin:15px 0 20px}.actions{display:flex;gap:8px;flex-wrap:wrap}.muted{color:var(--muted);font-size:13px}.grid{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:15px;align-items:start}.idea{background:linear-gradient(140deg,#1d293b,#151f2f);border:1px solid var(--line);border-radius:15px;padding:18px;min-width:0}.idea[hidden]{display:none}.idea[data-decision="keep"]{border-color:#5cae91}.idea[data-decision="drop"]{border-color:#9c7980}.idea[data-decision="later"]{border-color:#dbab62}.cardtop{display:grid;grid-template-columns:40px 1fr auto;align-items:start;gap:9px}.emoji{font-size:24px;background:#2a354a;border-radius:10px;width:40px;height:40px;display:grid;place-items:center}.priority{font-size:12px;font-weight:750;border-radius:7px;padding:3px 8px}.type{font-size:12px;color:#c0b5eb;margin-top:12px}.idea p{font-size:14px;min-height:60px}.idea details{margin:14px 0;border-top:1px solid var(--line);border-bottom:1px solid var(--line);padding:10px 0;color:#d0d9eb}.idea summary{cursor:pointer;font-size:13px}.idea dl{font-size:13px;margin:12px 0}.idea dt{color:#a9b5ce;font-weight:700;margin-top:8px}.idea dd{margin:0;overflow-wrap:anywhere}.review{display:grid;grid-template-columns:1fr 1fr;gap:8px;margin-bottom:12px}.review select{font-size:12px}#notice{min-height:20px}.empty{padding:30px;text-align:center;color:var(--muted)}
@media(max-width:1000px){.grid{grid-template-columns:repeat(2,minmax(0,1fr))}.controls{grid-template-columns:1fr 1fr}}@media(max-width:620px){main{padding:18px 14px}.grid{grid-template-columns:1fr}.legend{grid-template-columns:1fr 1fr}.controls{grid-template-columns:1fr}.idea p{min-height:0}}
</style></head>
<body><main><nav><a href="kvartal01-map.html">← Карта проекта</a><a href="https://github.com/rullina/kvartal01/issues/118">Объявление #118</a><a href="ideas.md">Список Markdown</a></nav>
<div class="eyebrow">Godot @@BASE@@ · 18.12.2026 · первичный аудит</div><h1>Каталог идей</h1>
<p class="lead">Переносим замысел, а не технический долг. Проверь каждую идею, измени приоритет и выбери, что оставить.</p>
<div class="legend"><div><strong style="color:#ffc59a">P0 · Сначала</strong><span>Видимая работающая демка</span></div><div><strong style="color:#a7e7e4">P1 · Лицо игры</strong><span>Характерные механики и эффекты</span></div><div><strong style="color:#d5c6ff">P2 · Расширение</strong><span>Детали и полировка</span></div><div><strong style="color:#c5cbd6">P3 · Резерв</strong><span>Пока не делать</span></div></div>
<div class="controls"><label>Найти идею<input id="search" type="search" placeholder="Нива, декали, огонь…"></label><label>Приоритет<select id="filter-priority">@@PRIOR@@</select></label><label>Направление<select id="filter-group">@@GROUP@@</select></label><label>Решение<select id="filter-decision">@@DECISIONS@@</select></label></div>
<div class="bar"><span id="counts" class="muted" aria-live="polite">@@COUNT@@ идей</span><div class="actions"><button id="copy" class="primary" type="button">Скопировать мои решения</button><button id="download" type="button">Скачать решения .txt</button></div></div>
<p class="muted" id="notice" role="status">Изменения хранятся в этом браузере, если доступно локальное хранилище. Отправь текст в чат или issue #118, чтобы внести решения в GitHub.</p>
<div class="grid" id="ideas">@@CARDS@@</div><p id="empty" class="empty" hidden>Под эти фильтры ничего не найдено.</p>
</main><script>
"use strict";
const $=s=>document.querySelector(s), cards=[...document.querySelectorAll('.idea')], key='kvartal01-ideas-v1';
let saved={}; try{saved=JSON.parse(localStorage.getItem(key)||'{}')||{}}catch{}
const state=c=>({priority:c.querySelector('.choose-priority').value,decision:c.querySelector('.choose-decision').value,comment:c.querySelector('textarea').value.trim()});
function save(){try{localStorage.setItem(key,JSON.stringify(Object.fromEntries(cards.map(c=>[c.dataset.id,state(c)]))));return true}catch{return false}}
function refresh(){const q=$('#search').value.toLowerCase().trim(),p=$('#filter-priority').value,g=$('#filter-group').value,d=$('#filter-decision').value;let shown=0,reviewed=0;
 for(const c of cards){const s=state(c);c.dataset.priority=s.priority;c.dataset.decision=s.decision;const b=c.querySelector('.priority');b.className='priority '+s.priority;b.textContent=s.priority;
 c.hidden=!( (!q||c.textContent.toLowerCase().includes(q))&&(!p||s.priority===p)&&(!g||c.dataset.group===g)&&(!d||s.decision===d));if(!c.hidden)shown++;if(s.decision!=='pending')reviewed++;}
 $('#counts').textContent='Показано '+shown+' из '+cards.length+' · решений '+reviewed+' из '+cards.length;$('#empty').hidden=shown!==0;
}
for(const c of cards){const s=saved[c.dataset.id];if(s){const p=c.querySelector('.choose-priority'),d=c.querySelector('.choose-decision');if([...p.options].some(o=>o.value===s.priority))p.value=s.priority;if([...d.options].some(o=>o.value===s.decision))d.value=s.decision;if(typeof s.comment==='string')c.querySelector('textarea').value=s.comment;}
 c.addEventListener('change',()=>{refresh();if(!save())$('#notice').textContent='Локальное сохранение недоступно — скачай решения перед закрытием.'});c.querySelector('textarea').addEventListener('input',save);}
for(const id of ['search','filter-priority','filter-group','filter-decision'])$('#'+id).addEventListener('input',refresh);
function output(){const labels={pending:'решение не принято',keep:'оставить',later:'отложить',drop:'убрать'};return ['Квартал 01 — решения владельца (issue #118)',...cards.map(c=>{const s=state(c);return c.dataset.id+' | '+s.priority+' | '+labels[s.decision]+' | '+c.querySelector('h2').textContent+(s.comment?' | '+s.comment:'')})].join('\n')}
$('#copy').onclick=async()=>{try{await navigator.clipboard.writeText(output());$('#notice').textContent='Скопировано. Вставь текст в чат или issue #118.'}catch{$('#notice').textContent='Копирование недоступно. Нажми «Скачать решения .txt».'}};
$('#download').onclick=()=>{const url=URL.createObjectURL(new Blob([output()],{type:'text/plain;charset=utf-8'}));const a=document.createElement('a');a.href=url;a.download='kvartal01-idea-review.txt';a.click();setTimeout(()=>URL.revokeObjectURL(url),1000);$('#notice').textContent='Файл подготовлен. Отправь его в чат или issue #118.'};
refresh();
</script></body></html>'''

def main():
    parser=argparse.ArgumentParser()
    parser.add_argument("--check",action="store_true")
    args=parser.parse_args()
    data=json.loads((HERE/"ideas.json").read_text(encoding="utf-8"))
    validate(data)
    ideas=sorted(data["ideas"],key=lambda i:(i["priority"],i["id"]))
    outputs={"ideas.md":markdown(data,ideas),"ideas.html":catalogue(data,ideas)}
    for filename,content in outputs.items():
        path=HERE/filename
        if args.check:
            if not path.exists() or path.read_text(encoding="utf-8")!=content:
                raise SystemExit(f"{filename} устарел; запустите build_ideas.py")
        else:
            path.write_text(content,encoding="utf-8")
    print("Каталог:",len(ideas),"идей",dict(collections.Counter(i["priority"] for i in ideas)))
if __name__=="__main__":
    main()
