"""Pack repository meshes for the local Mono build. No network inputs."""
import json,struct,sys,shutil
from pathlib import Path
import numpy as np
from scipy.spatial.transform import Rotation
root=Path(__file__).resolve().parents[2]
out=Path(sys.argv[1])/'I13'
out.mkdir(exist_ok=True)
shutil.copy(root/'unity/Kvartal01/Assets/Kvartal/DemoReactions/Rig/Resources/D2Swat.d2swat',out)
for tex in (root/'assets/characters/Police_Male_02').glob('*_color.*'):
 if tex.suffix in ('.jpg','.png'):shutil.copy(tex,out)
def num(*a):f.write(struct.pack('<'+'i'*len(a),*a))
def block(b):num(len(b));f.write(b)
def floats(a):f.write(np.array(a,dtype='<f4').tobytes())
def pack(file):
 global f
 src=root/'assets'/(file+'.glb')
 f=open(out/(src.stem+'.dat'),'wb')
 with src.open('rb') as g:
  g.seek(12);length,kind=struct.unpack('<II',g.read(8));d=json.loads(g.read(length));g.read(8);raw=g.read()
 def view(i):
  v=d['bufferViews'][i];a=v.get('byteOffset',0);return raw[a:a+v['byteLength']]
 def arr(i):
  a=d['accessors'][i];v=d['bufferViews'][a['bufferView']]
  dt=np.dtype({5126:'f',5125:'I',5123:'H',5121:'B'}[a['componentType']])
  w=dict(VEC2=2,VEC3=3,VEC4=4,MAT4=16,SCALAR=1)[a['type']]
  return np.ndarray((a['count'],w),dt,view(a['bufferView']),a.get('byteOffset',0),(v.get('byteStride',w*dt.itemsize),dt.itemsize)).copy()
 num(len(d['materials']))
 for m in d['materials']:
  mat=m.get('pbrMetallicRoughness',m.get('extensions',{}).get('KHR_materials_pbrSpecularGlossiness',{}))
  tex=mat.get('baseColorTexture',mat.get('diffuseTexture'))
  block(view(d['images'][d['textures'][tex['index']]['source']]['bufferView']) if tex else b'')
  floats(mat.get('baseColorFactor',[1]*4))
 nodes=d['nodes'];parents={j:i for i,n in enumerate(nodes) for j in n.get('children',[])}
 num(len(nodes))
 for i,n in enumerate(nodes):
  block(n.get('name',str(i)).encode());num(parents.get(i,-1))
  if 'matrix' in n:
   m=np.array(n['matrix']).reshape(4,4).T;t=m[:3,3];s=np.linalg.norm(m[:3,:3],axis=0);q=Rotation.from_matrix(m[:3,:3]/s).as_quat()
  else:t=n.get('translation',[0]*3);s=n.get('scale',[1]*3);q=n.get('rotation',[0,0,0,1])
  floats(np.array(t)*[-1,1,1]);floats(np.array(q)*[1,-1,-1,1]);floats(s)
 for i,n in enumerate(nodes):
  if 'mesh' not in n:continue
  if 'skin' in n and n['name']!='Object_9':continue
  if any(x in n['name'] for x in ('silen','oboima_low.002','bulet','bot_spring')):continue
  for p in d['meshes'][n['mesh']]['primitives']:
   a=p['attributes'];pos=arr(a['POSITION']);norm=arr(a['NORMAL']);uv=arr(a['TEXCOORD_0']) if 'TEXCOORD_0'in a else np.zeros((len(pos),2))
   uv[:,1]=1-uv[:,1];pos[:,0]*=-1;norm[:,0]*=-1
   num(i,p['material'],len(pos));floats(np.c_[pos,norm,uv])
   tri=arr(p['indices']).reshape(-1,3)[:,::-1].astype('<i4');num(tri.size);f.write(tri.tobytes())
   if 'skin' not in n:num(0);continue
   skin=d['skins'][n['skin']];num(len(skin['joints']),*skin['joints'])
   mat=arr(skin['inverseBindMatrices']).reshape(-1,4,4);mat[:,:,0]*=-1;mat[:,0,:]*=-1;floats(mat)
   floats(np.c_[arr(a['JOINTS_0']),arr(a['WEIGHTS_0'])])
 num(-1)
 if 'animations'in d:
  for a in [d['animations'][j] for j in (0,2,3)]:
   num(len(a['channels']))
   for ch in a['channels']:
    sampler=a['samplers'][ch['sampler']];t=ch['target'];x=arr(sampler['input']);y=arr(sampler['output']);mode=['translation','rotation','scale'].index(t['path'])
    if mode==0:y[:,0]*=-1
    if mode==1:y[:,1:3]*=-1
    num(t['node'],mode,len(x));floats(np.c_[x,y])
 f.close()
for item in ['weapons/pistol/fp_pistol','weapons/pistol/pm','vehicles/niva/niva_v2']:pack(item)
