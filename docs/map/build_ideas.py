#!/usr/bin/env python3
"""Validate and render the design catalogue for the offline Atlas."""
import argparse
import json
from pathlib import Path
import re

HERE = Path(__file__).resolve().parent
R = "https://github.com/rullina/kvartal01"
PRIORITIES = {"P0":"Сначала", "P1":"Лицо игры", "P2":"Расширение", "P3":"Резерв"}
APPROACH = {"reuse":"Переиспользовать контент", "native":"Реализовать нативно", "review":"Отдельно согласовать"}
DECISIONS = {"pending":"Решение не принято", "keep":"Оставить", "later":"Отложить/пересмотреть", "drop":"Убрать/отменить"}
ORIGINS = {"evidence":"След в исходниках", "owner":"Правило владельца", "owner+evidence":"Ориентир владельца + исходники"}
KINDS = {"owner":"Правило владельца","deferred":"Владелец отложил","technical":"Лимит старого кода","agent":"Решение / совет разработчика","proposal":"Рекомендация свода","blocker":"Блокер / исторический факт","conflict":"Противоречие"}
SECTIONS = {"ideas":("I","Идеи"),"wishes":("W","Хотелки"),"constraints":("L","Ограничения"),"references":("R","Референсы")}

def source_url(s, base):
    if s.startswith(R + "/"):
        return s
    m = re.fullmatch(r"([^\s]+):([0-9]+)(?:[–-]([0-9]+))?", s)
    if m:
        return f"{R}/blob/{base}/{m[1]}#L{m[2]}" + (f"-L{m[3]}" if m[3] else "")
    if " " not in s and (s.startswith(("scripts/","docs/","tools/","assets/")) or s.endswith(".md")):
        return f"{R}/{'blob' if Path(s).suffix else 'tree'}/{base}/{s}"
    return None

def validate(data):
    for key in ("base","audit_base"):
        assert re.fullmatch(r"[a-f0-9]{40}", data[key]), "invalid "+key
    ids=set()
    for key,(prefix,_) in SECTIONS.items():
        assert data[key], "empty "+key
        for i in data[key]:
            assert re.fullmatch(prefix+r"-\d{2,}",i["id"]) and i["id"] not in ids, i["id"]
            ids.add(i["id"])
            assert i["decision"] in DECISIONS, i["id"]
            if key in ("ideas","wishes"): assert i["priority"] in PRIORITIES, i["id"]
            if key=="ideas": assert i["approach"] in APPROACH and i["origin"] in ORIGINS, i["id"]
            if key=="constraints": assert i["kind"] in KINDS, i["id"]
            wanted={"ideas":("unity","acceptance","icon"),"wishes":(),"constraints":("proposal",),"references":("take","avoid","negative")}[key]
            for field in ("title","group","intent",*wanted): assert isinstance(i[field],str) and i[field].strip(), (i["id"],field)
            assert i["sources"] and all(isinstance(s,str) and s.strip() for s in i["sources"]), i["id"]
    for i in data["wishes"]:
        assert all(r in ids and r.startswith("I-") for r in i.get("related",[])), i["id"]

def source_md(s,base):
    url=source_url(s,base)
    return f"[{s}]({url})" if url else s

def markdown(data):
    rows=["# Замысел · Квартал 01", "", f"Идеи по [Godot-исходникам {data['base'][:7]}]({R}/tree/{data['base']}); аудит ограничений и ориентиров: [{data['audit_base'][:7]}]({R}/tree/{data['audit_base']}). Дата: {data['asof']}.", "",
          data["note"], "", "[Мастер-промпт](../unity/MASTER-PROMPT.md) · [Интерактивный Замысел](kvartal01-map.html#zamysel) · [Атлас](kvartal01-map.html) · [Объявление #118]("+R+"/issues/118)", "",
          "Решения владельца: оставить / отложить / убрать. **Приоритет и решение владельца указаны отдельно.** Запрос на пересмотр ограничения сохраняется в карточке. После подтверждения отмены карточка удаляется из каталога. Для изменения отправь ID и решение в #118; локальные пожелания не попадают в репозиторий сами.",""]
    for key,(_,title) in SECTIONS.items():
        rows += [f"## {title} ({len(data[key])})",""]
        for i in sorted(data[key],key=lambda i:(i.get("priority",""),i["id"])):
            rows += [f"### {i['id']} · {i['title']}", f"**{i['group']} · {i.get('priority',KINDS.get(i.get('kind'),'Ориентир'))} · {DECISIONS[i['decision']]}**","",f"- Смысл: {i['intent']}"]
            if key=="ideas":
                rows += [f"- Подход: {APPROACH[i['approach']]} · {ORIGINS[i['origin']]}",f"- Unity: {i['unity']}",f"- Приёмка: {i['acceptance']}"]
            elif key=="wishes": rows += ["- Связанные идеи: "+", ".join(i.get("related",[]))]
            elif key=="constraints": rows += [f"- Предложение: {i['proposal']}"]
            else: rows += [f"- Берём: {i['take']}",f"- Не переносим: {i['avoid']}",f"- Что не нравится / неизвестно: {i['negative']}"]
            if i.get("owner_note"): rows += [f"- Заметка владельца: {i['owner_note']}"]
            base=data["base"] if key=="ideas" else data["audit_base"]
            rows += ["- Источники: "+", ".join(source_md(s,base) for s in i["sources"]),""]
    return "\n".join(rows)+"\n"

def catalogue(data):
    template=(HERE/"design-template.html").read_text(encoding="utf-8")
    data=json.loads(json.dumps(data))
    for key in SECTIONS:
        base=data["base"] if key=="ideas" else data["audit_base"]
        for i in data[key]:
            i["sources"]=[{"label":s,"url":source_url(s,base)} for s in i["sources"]]
    payload=json.dumps(data,ensure_ascii=False,separators=(",",":")).replace("<","\\u003c").replace(">","\\u003e").replace("&","\\u0026")
    return "\n"+template.replace("@@ASOF@@",data["asof"]).replace("@@DATA@@",payload)

def main():
    import build
    parser=argparse.ArgumentParser()
    parser.add_argument("--check",action="store_true")
    parser.add_argument("--standalone",type=Path,help="save the offline Atlas with the design tab selected")
    args=parser.parse_args()
    if args.standalone:
        page=build.outputs()[build.HTML].replace("<body>",'<body data-default-view="design">',1)
        args.standalone.write_text(page,encoding="utf-8")
        return
    build.main(args.check)
if __name__=="__main__":
    main()
