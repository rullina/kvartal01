#!/usr/bin/env python3
"""Validate and render the design catalogue for the offline Atlas."""
import argparse
import json
from pathlib import Path
import re

HERE = Path(__file__).resolve().parent
R = "https://github.com/rullina/kvartal01"
PRIORITIES = {"P0":"First", "P1":"Core identity", "P2":"Expansion", "P3":"Reserve"}
APPROACH = {"reuse":"Reuse content", "native":"Build natively", "review":"Get separate approval"}
DECISIONS = {"pending":"Undecided", "keep":"Keep", "later":"Defer/reconsider", "drop":"Remove/revoke"}
ORIGINS = {"evidence":"Source evidence", "owner":"Owner rule", "owner+evidence":"Owner guidance + source evidence"}
KINDS = {"owner":"Owner rule","deferred":"Deferred by owner","technical":"Legacy code limit","agent":"Developer decision or advice","proposal":"Catalog recommendation","blocker":"Blocker or historical fact","conflict":"Conflict"}
SECTIONS = {"ideas":("I","Ideas"),"wishes":("W","Wishes"),"constraints":("L","Constraints"),"references":("R","References")}

# Preserve incoming links to localized headings.
LEGACY_ANCHORS = {
    "I-12": "i-12--декали-на-персонажах",
    "I-20": "i-20--звук-машин-шагов-и-пространства",
    "I-24": "i-24--меню-настройки-и-контрольные-точки",
}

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
    rows=["# Design · Kvartal 01", "",
          f"Ideas draw on [Godot source {data['base'][:7]}]({R}/tree/{data['base']}). The constraint and reference audit uses [{data['audit_base'][:7]}]({R}/tree/{data['audit_base']}). Updated {data['asof']}.", "",
          data["note"], "", "[Master prompt](../unity/MASTER-PROMPT.md) · [Interactive Design](ideas.html) · [Atlas](kvartal01-map.html) · [Announcement #118]("+R+"/issues/118)", "",
          "The owner can keep, defer or remove entries. **Priority and owner decisions are independent.** Keep requests to reconsider constraints on their cards. Remove a card only after the owner confirms revocation. Send the ID and decision to #118. Local wishes do not update the repository automatically.",""]
    for key,(_,title) in SECTIONS.items():
        rows += [f"## {title} ({len(data[key])})",""]
        for i in sorted(data[key],key=lambda i:(i.get("priority",""),i["id"])):
            if i["id"] in LEGACY_ANCHORS:
                rows.append(f'<a id="{LEGACY_ANCHORS[i["id"]]}"></a>')
            rows += [f"### {i['id']} · {i['title']}", f"**{i['group']} · {i.get('priority',KINDS.get(i.get('kind'),'Reference'))} · {DECISIONS[i['decision']]}**","",f"- **Intent** — {i['intent'].replace('<','&lt;').replace('>','&gt;')}"]
            if key=="ideas":
                rows += [f"- **Approach** — {APPROACH[i['approach']]} · {ORIGINS[i['origin']]}",f"- **Unity** — {i['unity']}",f"- **Acceptance** — {i['acceptance']}"]
            elif key=="wishes": rows += ["- **Related ideas** — " + (", ".join(i.get("related", [])) or "None")]
            elif key=="constraints": rows += [f"- **Proposal** — {i['proposal']}"]
            else: rows += [f"- **Use** — {i['take']}",f"- **Exclude** — {i['avoid']}",f"- **Drawbacks or unknowns** — {i['negative']}"]
            if i.get("owner_note_en"): rows += [f"- **Owner note (English)** — {i['owner_note_en']}"]
            if i.get("owner_note"): rows += [f"- **Owner note (original)** — {i['owner_note']}"]
            base=data["base"] if key=="ideas" else data["audit_base"]
            rows += ["- **Sources** — "+", ".join(source_md(s,base) for s in i["sources"]),""]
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
    parser.add_argument("--standalone",type=Path,help="save the independent offline catalogue")
    args=parser.parse_args()
    if args.standalone:
        page=build.outputs()[build.HTML.with_name("ideas.html")]
        args.standalone.write_text(page,encoding="utf-8")
        return
    build.main(args.check)
if __name__=="__main__":
    main()
