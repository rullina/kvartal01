from pathlib import Path
import sys, hashlib,json,shutil,struct
base=Path(__file__).resolve().parent
sys.path.insert(0,str(base))
from school import meshes
from pack import packet,frame,sha
source=Path(sys.argv[1])
out=Path(sys.argv[2])
assert not out.exists()
out.mkdir(parents=True,exist_ok=True)
raw=(source/'index.json').read_bytes()
assert sha(raw)=='dd15d57d1f8ddc0027a349c22b0fbb27bbbf8e02d8aed3763bd6497b584d30af'
data=json.loads(raw)
def exact(d):
 b=(source/d['file']).read_bytes()
 assert sha(b)==d['sha'] and len(b)==d['size']
 return b
import numpy as np
rawfloor=exact(data['floor'])
magic,n,ni,*origin=struct.unpack_from('<4sii3f',rawfloor)
assert magic==b'KVF1'
v=np.frombuffer(rawfloor,dtype='<f4',count=n*3,offset=24).reshape(-1,3)
idx=np.frombuffer(rawfloor,dtype='<i4',offset=24+n*12).reshape(-1,3)
t=(v+origin)[idx]
keep=(t[:,:,0].max(axis=1)>-1369.01)&(t[:,:,0].min(axis=1)<-1068.99)&(t[:,:,2].max(axis=1)>-506.01)&(t[:,:,2].min(axis=1)<94.01)
used,ind=np.unique(idx[keep].ravel(),return_inverse=True)
floor=struct.pack('<4sii3f',magic,len(used),ind.size,*origin)+v[used].tobytes()+ind.astype('<i4').tobytes()
data['floor']=dict(file='floor.kvt',sha=sha(floor),size=len(floor))
(out/'floor.kvt').write_bytes(floor)
print('floor',ni,ind.size)
district=exact(data['terrain'])
frames=[]
for n,f,o,v,parts in meshes(district):
 if n not in ['q01_ground','q02_ground']:continue
 record=frame(n,f,o,0,v,[(k,c,b,i.ravel()) for k,c,b,i in parts])
 assert record in district
 frames.append(record)
assert len(frames)==2
ground=packet(frames)
(out/'district.kvt').write_bytes(ground)
data['terrain']=dict(file='district.kvt',sha=sha(ground),size=len(ground))
data['cells']=[c for c in data['cells'] if c['id'] in ('Q01','Q02')]
data['lots']=[lot for lot in data['lots'] if lot['label'] in ('51','53','54','56A')]
for e in data['textures']+[d['data'] for d in data['cells']+data['lots']]:
 (out/e['file']).write_bytes(exact(e))
for f in source.glob('*.md'):shutil.copy2(f,out/f.name)
data['variant']='school-and-drive'
raw=json.dumps(data,ensure_ascii=False,sort_keys=True,separators=(',',':')).encode()
(out/'index.json').write_bytes(raw)
print(sha(raw),len(frames),data['floor'],sum(f.stat().st_size for f in out.iterdir())//1048576)
