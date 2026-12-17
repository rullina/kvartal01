"""Offline checks for format 1. Standard Python 3.9+, no Unity or third-party dependencies."""
import collections, json, math, struct, sys, zlib
from pathlib import Path

here=Path(__file__).resolve().parent
root=Path(sys.argv[1]).resolve() if len(sys.argv)>1 else here/'Unity/Assets/StreamingAssets/203'
doc=json.loads((root/'slice.json').read_bytes())
def check(ok, msg):
    if not ok: raise ValueError(msg)
def near(a,b,tol=.002): return abs(a-b)<tol
def sub(a,b): return [x-y for x,y in zip(a,b)]
def dot(a,b): return sum(x*y for x,y in zip(a,b))
def cross(a,b): return [a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]]
def flip(a): return a[0],a[1],-a[2]
def world(t,v):
    return [t[i]+sum(v[k]*t[3+3*k+i] for k in range(3)) for i in range(3)]
def bounds(points): return [(min(x),max(x)) for x in zip(*points)]
def extent(b): return [a for pair in b for a in pair]
def png(name):
    # The committed reference reuses the three images from the same checkout.
    base=here.parents[1] if root==here/'reference' and name.startswith('assets/satire/') else root
    raw=(base/name).read_bytes()
    check(raw[:8]==b'\x89PNG\r\n\x1a\n','PNG header')
    data=b''
    i=8
    while i<len(raw):
        n,tag=struct.unpack_from('>I4s',raw,i)
        check(zlib.crc32(raw[i+4:i+8+n])==struct.unpack_from('>I',raw,i+8+n)[0],name)
        if tag==b'IDAT': data+=raw[i+8:i+8+n]
        i+=12+n
    check(len(set(zlib.decompress(data)))>32,'blank PNG')
    return list(struct.unpack_from('>II',raw,16))

check(doc['version']==1 and doc['source']=='9ecc86c7140791e254ae2bcfbd655150d6579f03','source')
check('SchoolShell' not in str(doc),'SchoolShell')
blob=(root/'mesh.bin').read_bytes()
offset=triangles=0
meshes=[]
for m in doc['meshes']:
    check(offset==m['offset'] and m['indices']%3==0 and m['indices']>0,'mesh bounds')
    v=list(struct.iter_unpack('<12f',blob[offset:offset+48*m['vertices']]))
    check(all(math.isfinite(x) for row in v for x in row),'non-finite')
    meshes.append(v)
    offset+=48*m['vertices']
    for a,b,c in struct.iter_unpack('<III',blob[offset:offset+4*m['indices']]):
        p,q,r=[flip(v[i]) for i in (a,b,c)]
        check(dot(cross(sub(q,p),sub(r,p)),flip(v[a][3:6]))>0,'Unity winding')
        triangles+=1
    offset+=4*m['indices']
check(offset==len(blob),'trailing bytes')
print('PASS format 1:',len(meshes),'meshes,',triangles,'unique triangles, Unity winding OK')
visual=collections.defaultdict(list)
physical=collections.defaultdict(list)
art=collections.Counter()
for d in doc['draws']:
    t=d['pose']
    check(dot(cross(t[3:6],t[6:9]),t[9:])>0,'basis')
    verts=meshes[d['mesh']]
    visual[d['tag']].append(bounds([world(t,v) for v in verts]))
    m=doc['materials'][d['mat']]
    if m['asset']:
        name=m['asset'].removeprefix('res://')
        check(d['tag']=='Poster' and png(name)==m['dim'],name)
        check(all((v[6]>.5)==(v[0]>0) and (1-v[7]>.5)==(v[1]>0) for v in verts),'poster UV')
        art[Path(name).name]+=1
for b in doc['boxes']:
    t=b['pose']
    check(min(b['size'])>0,'empty box')
    physical[b['tag']].append([(x-y/2,x+y/2) for x,y in zip(t,b['size'])])
    if b['tag'] in ('Desk','Chair','Poster'): check(b['frozen'],'furniture')
check(art=={'map.png':1,'banner.png':2,'portrait.png':2},'art')
check(len(visual['Desk'])==15 and len(visual['Chair'])==28 and len(visual['Glass'])==4,'count')
check(len(physical['Chair'])==224 and len(physical['Desk'])==105,'compound boxes')
check(len(visual['tulle'])==4 and len(visual['drape'])==8,'curtains')
print('PASS TS-01: 15 desks, 28 chairs, 4 glass panes, 12 curtains, 5 valid PNG references, UV, no SchoolShell')
expected={'North':[-7.7,2.9,4.35,8.2,5.92,6.08], 'South':[-7.7,2.9,4.35,8.2,13.62,14],
          'West':[-7.78,-7.62,4.35,8.2,6,13.62],'East':[2.82,2.98,4.35,8.2,6,13.62],
          'Slab':[-7.7,2.9,4.05,4.35,3,13.62], 'Ceiling':[-7.7,2.9,8.2,8.45,3,13.62],
          'Floor':[-7.7,2.9,4.354,4.354,6,13.62], 'Hall':[-7.7,2.9,4.354,4.354,3,6]}
for tag,want in expected.items():
    for table in ([visual] if tag in ('Floor','Hall') else [visual,physical]):
        bb=table[tag]
        got=extent([(min(t[0] for t in axis),max(t[1] for t in axis)) for axis in zip(*bb)])
        check(len(got)==6 and all(map(near,got,want)),(tag,got))
        if tag in ('North','South','East','West'):
            i=2 if tag in ('East','West') else 0
            area=sum((b[i][1]-b[i][0])*(b[1][1]-b[1][0]) for b in bb)
            holes={'North':[(1.5,5.5,1.2,2.3)],'South':[(x,6.12,1.62,1.94) for x in (-6.17,-3.53,-.89,1.75)]}.get(tag,[])
            check(near(area+sum(w*h for x,y,w,h in holes),(want[2*i+1]-want[2*i])*3.85),tag+' area')
            for x,y,w,h in holes:
                check(not any(b[i][0]<x+w/2-.001 and b[i][1]>x-w/2+.001 and
                      b[1][0]<y+h/2-.001 and b[1][1]>y-h/2+.001 for b in bb),tag+' blocked opening')
    print('PASS TS-01',tag,'AABB',want)
light,=[l for l in doc['lights'] if not l['hall']]
check(math.dist(light['pos'],(-2.4,7.8,9.81))<.001 and near(light['radius'],9.95) and
      near(light['energy'],1.2) and not light['shadows'],'light')
print('PASS openings 1.20 x 2.30 and 4 x 1.62 x 1.94, light energy 1.2 range 9.95 shadows off')
if '--geometry' not in sys.argv:
    cameras={'room_203':(.65,.055),'room_203_overview':(-.63,-.08)}
    metrics=json.loads((root/'metrics.json').read_bytes())
    check(metrics['godot'].startswith('4.6.2') and metrics['size']==[1024,576] and
          [p['id'] for p in metrics['points']]==list(cameras),'shot metrics')
    landmarks=[]
    for asset in ['map.png','portrait.png']:
        panel=min((d for d in doc['draws'] if doc['materials'][d['mat']]['asset'].endswith('/'+asset)),
                  key=lambda d:d['pose'][2])
        landmarks.append(panel['pose'][:3])
    landmarks.insert(1,doc['door']['closed'][:3])
    for name,(yaw,pitch) in cameras.items():
        shot=json.loads((root/(name+'.json')).read_bytes())
        t=shot['pose']
        check(shot['id']==name and shot['size']==metrics['size'] and shot['keepAspect']==1 and
              near(shot['yaw'],yaw) and near(shot['pitch'],pitch) and 0<shot['nearClip']<shot['farClip'],name)
        check(len(t)==len(shot['global'])==12 and len(shot['targets'])==3,'camera data')
        # Canvas Items + Expand rounds the logical width at 800 units high.
        w,h=shot['viewport']
        check([w,h]==[round(800*1024/576),800] and png(name+'.png')==shot['size'] and shot['lights']==1,name)
        vertical=math.degrees(2*math.atan(math.tan(math.radians(47))*h/w))
        check(near(shot['fov'],vertical),'vertical FOV')
        check(math.dist(shot['inputFeet'],[-5.28,4.43,9.04])<.001 and near(t[1]-shot['feet'][1],1.59,.01),'feet')
        pixels=[]
        error=0
        for target,point in zip(shot['targets'],landmarks):
            check(math.dist(target['point'],point)<.001,'landmark position')
            q=sub(flip(target['point']),flip(t))
            z=-dot(q,flip(t[9:12]))
            scale=288/math.tan(math.radians(shot['fov']/2))/z
            xy=[512+dot(q,flip(t[3:6]))*scale,288-dot(q,flip(t[6:9]))*scale]
            check(target['behind']==(z<0),(xy,target))
            if z>0: error=max(error,math.dist(xy,target['pixel']))
            pixels.append([round(x,2) for x in xy])
        if name.endswith('overview'):
            check(0<pixels[0][0]<pixels[1][0]<1024 and all(0<xy[1]<576 for xy in pixels[:2])
                  and all(not a['behind'] for a in shot['targets'][:2]),'map and door in overview')
        check(error<1,('projection error',name,error))
        print('PASS TS-02',name,'FOV',round(shot['fov'],6),'max pixel error',round(error,4),
              'map, door, portrait',pixels,'behind',[a['behind'] for a in shot['targets']])
