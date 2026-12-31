import io,struct,json,hashlib,sys
from pathlib import Path
import numpy as np
from pack import frame,packet,encode,sha,PIN
def meshes(blob):
    stream=io.BytesIO(blob)
    def read(fmt):return struct.unpack(fmt,stream.read(struct.calcsize(fmt)))
    def label():return stream.read(read('<H')[0]).decode()
    magic,n=read('<4si')
    assert magic==b'KVT2'
    for _ in range(n):
        name=label()
        feature,x,y,z,yaw,nv,ng=read('<q4fii')
        assert yaw==0
        v=np.frombuffer(stream.read(32*nv),'<f4').reshape(-1,8)
        parts=[]
        for _ in range(ng):
            key=label()
            *rgb,solid,ni=read('<3B?i')
            ids=np.frombuffer(stream.read(ni*4),'<i4').reshape(-1,3)
            parts.append((key,rgb,solid,ids))
        yield name,feature,np.array([x,y,z]),v,parts
    assert stream.read()==b''

# Map 308c627 tools/Q01/source.json, extra 93323430, ordered convex fence.
RING=np.array([[-1291.17,-424.74],[-1172.7,-390.14],[-1167.79,-382.26],
               [-1190.81,-305.46],[-1229.5,-316.46],[-1314.95,-341.58]])
edge=np.roll(RING,-1,0)-RING
normal=np.column_stack((-edge[:,1],edge[:,0]))/np.linalg.norm(edge,axis=1)[:,None]
def distances(vertices,origin):
    return (vertices[:,[0,2]]+origin[[0,2]])@normal.T-(RING*normal).sum(axis=1)

def crop(v,i,o):
    # Keep shared interior indices. Split boundary faces, interpolating UVs and normals.
    d=distances(v,o)
    tri=d[i]
    keep=tri.min(axis=(1,2))>=0
    cut=(~keep)&(tri.max(axis=1).min(axis=1)>=0)
    rows=list(i[keep])
    more=[]
    for ids in i[cut]:
        loop=list(v[ids].astype(float))
        for m in range(len(RING)):
            if not loop: break
            delta=distances(np.array(loop),o)[:,m]
            points=[]
            for k,b in enumerate(loop):
                if (delta[k-1]<0)!=(delta[k]<0):
                    a=loop[k-1]
                    points.append(a+(b-a)*(delta[k-1]/(delta[k-1]-delta[k])))
                if delta[k]>=0:points.append(b)
            loop=points
        start=len(v)+len(more)
        for j in range(1,len(loop)-1):
            p,q,r=(x[:3] for x in (loop[0],loop[j],loop[j+1]))
            if np.linalg.norm(np.cross(q-p,r-p))>1e-7:rows.append((start,start+j,start+j+1))
        more.extend(loop)
    vertices=np.vstack((v,more)).astype('<f4') if more else v
    used,idx=np.unique(np.asarray(rows,dtype='<i4').ravel(),return_inverse=True)
    return vertices[used],idx.astype('<i4')

def build(src,dst):
    raw=(src/'index.json').read_bytes()
    assert sha(raw)=='dd15d57d1f8ddc0027a349c22b0fbb27bbbf8e02d8aed3763bd6497b584d30af'
    doc=json.loads(raw)
    dst.mkdir(parents=True,exist_ok=True)
    def read(entry):
        b=(src/entry['file']).read_bytes()
        assert sha(b)==entry['sha'] and len(b)==entry['size']
        return b
    def write(file,b):
        (dst/file).write_bytes(b)
        return dict(file=file,size=len(b),sha=sha(b))
    modules=[]
    keys=set()
    summary={}
    q=doc['cells'][0]
    assert q['id']=='Q01'
    for entry in [q['data'],doc['terrain']]:
        for name,f,o,v,parts in meshes(read(entry)):
            if name not in {'q01_g1_school1','q01_ground','q01_optional','q01_roads_seams_nw','q01_static_details','q01_vegetation'}:continue
            if name=='q01_g1_school1':
                # The fence posts naturally extend just outside the centreline.
                assert distances(v,o).min()>-.15
                data=frame(name,f,o,0,v,[(k,c,b,i.ravel()) for k,c,b,i in parts])
                assert data in (src/'Q01.kvt').read_bytes()
                n=sum(i.size for *_,i in parts)//3
                assert n==16787
            else:
                vs=[];kept=[];count=n=0
                for key,rgb,solid,ids in parts:
                    pts,idx=crop(v,ids,o)
                    if not idx.size:continue
                    assert distances(pts,o).min()>-.0001
                    vs.append(pts)
                    kept.append((key,rgb,solid,idx+count))
                    count+=len(pts)
                    n+=len(idx)//3
                if not vs:continue
                parts=kept
                data=frame(name,f,o,0,np.vstack(vs),parts)
            keys.update(k for k,*_ in parts)
            summary[name]=dict(triangles=n,groups=len(parts),sha=sha(data))
            modules.append(data)
    blob=read(doc['floor'])
    magic,n,ni,*origin=struct.unpack_from('<4sii3f',blob)
    assert magic==b'KVF1'
    v=np.frombuffer(blob,'<f4',n*3,24).reshape(-1,3)
    i=np.frombuffer(blob,'<i4',ni,24+12*n).reshape(-1,3)
    v,i=crop(v,i,np.array(origin))
    v,inv=np.unique(v,axis=0,return_inverse=True)
    i=inv.ravel()[i].astype('<i4')
    assert distances(v,np.array(origin)).min()>-.0001
    print('floor',len(i)//3,origin,'keys',sorted(keys))
    floor=write('floor.kvt',struct.pack('<4sii3f',magic,len(v),len(i),*origin)+v.tobytes()+i.tobytes())
    textures=[]
    for e in doc['textures']:
        if e['file'].endswith('.jpg') and (not e['file'].startswith('asphalt') or 'paving_asphalt' in keys) and (not e['file'].startswith('sandy') or keys.intersection({'gravel_road','sand_road'})):
            textures.append(write(e['file'],read(e)))
    write(doc['notice']['file'],read(doc['notice']))
    result={k:doc[k] for k in ('map','unity','urp','attribution')}
    result.update(format=3,source=sha(raw),parcel=93323430,ring=RING.tolist(),modules=summary,
                  terrain=write('school.kvt',packet(modules)),textures=textures,floor=floor,cells=[],lots=[])
    print(summary,write('index.json',encode(result)))
if __name__=='__main__':
    build(Path(sys.argv[1]),Path(sys.argv[2]))
