"""Export read-only UnityEdgeObserver lines; reject incomplete/reused/changed evidence."""
import argparse,csv,math,itertools
from pathlib import Path
p=argparse.ArgumentParser();p.add_argument('log',type=Path);p.add_argument('csv',type=Path);a=p.parse_args()
lines=a.log.read_text(encoding='utf-8-sig',errors='replace').splitlines()
def need(c,why):
    if not c:raise SystemExit(why)
need(not any('DUO_EDGE_INVALID' in s or s.startswith('DUO FAILED') or 'Exception:' in s for s in lines),'invalid/failed audit')
need(sum(s.startswith('DUO_EDGE_END ') for s in lines)==1,'missing/duplicate end marker')
need(sum(s.startswith('KV-RANGE RESET ') for s in lines)==2,'expected exactly two observed B reset records')
axes=lambda pre:[pre+x for x in 'xyz']
names=['native_center','d2_center','d2_x_plus','d2_x_minus','d2_y_plus','d2_y_minus','both_miss']
columns=['generation','b_signals','scene','tick','case']+axes('world_o')+axes('dir_')+axes('actor_o')+axes('local_o')+axes('d2_')+['radius']+axes('target_')+axes('native_')+['q'+x for x in 'xyzw']+['d2_hit','d2_t','nearest_head','native_part']
data={};scenes={}
for line in lines:
    if not line.startswith('DUO_EDGE_CSV '):continue
    row=line.removeprefix('DUO_EDGE_CSV ').split(',')
    need(len(row)==len(columns),'invalid column count')
    d=dict(zip(columns,row));g=int(d['generation']);k=(g,int(d['tick']),d['case'])
    need(k not in data and str(g)==d['b_signals'],'duplicate key or wrong B generation')
    need(scenes.setdefault(g,d['scene'])==d['scene'],'multiple scene handles in a generation')
    for n in columns[5:-4]:need(math.isfinite(float(d[n])),'invalid geometry')
    need(d['d2_hit'] in ('0','1') and d['nearest_head'] in ('0','1') and
         ((d['d2_t']=='' and d['d2_hit']=='0') or (d['d2_hit']=='1' and math.isfinite(float(d['d2_t'])))),'invalid query result')
    int(d['native_part'])
    data[k]=d
need(set(data)==set(itertools.product(range(3),(1,15,30),names)) and len(set(scenes.values()))==3,'incomplete 3 generations x 3 ticks x 7 rays')
with a.csv.open('w',newline='',encoding='utf8') as f:
    w=csv.DictWriter(f,fieldnames=columns,lineterminator='\n');w.writeheader();w.writerows(data[k] for k in sorted(data))
drift=[];mismatches=[]
for (g,t,n),r in data.items():
    if r['d2_hit']=='1' and r['native_part']=='-1':mismatches.append((g,t,n))
    if not g:continue
    b=data[0,t,n]
    need([r[c] for c in columns[5:11]]==[b[c] for c in columns[5:11]],'frozen world ray changed')
    # q and -q denote the same unit quaternion.
    qcols=['q'+x for x in 'xyzw']
    qdiff=min(max(abs(float(r[c])-sign*float(b[c])) for c in qcols) for sign in [-1,1])
    changed=qdiff>1e-5 or any(abs(float(r[c])-float(b[c]))>1e-5 for c in columns[11:-8])
    flags=['d2_hit','nearest_head','native_part']
    td=(abs(float(r['d2_t'])-float(b['d2_t'])) if r['d2_t'] and b['d2_t'] else 0)
    if changed or td>1e-5 or any(r[c]!=b[c] for c in flags):drift.append((g,t,n))
print(f'{len(data)} rows; D2 hits with native miss: {len(mismatches)}; changed after scene reload: {len(drift)}')
if drift: print(drift);raise SystemExit(2)
if not mismatches:print('No D2-only miss with these rays; historical contact not established.')
