"""Reconstruct Officer.Apply's torso chain from D2.1 bind data and real native poses.
The D2 sphere is analytical, not a claim to have run Unity/PhysX.
Usage: python3 prepare.py <repository> <ARSA libarsa_c_abi.so> <out-dir>
numpy, scipy required. No scene assets or prebuilt libraries are distributed.
"""
from pathlib import Path
import argparse, struct, ctypes as c, csv, hashlib
import numpy as np
from scipy.spatial.transform import Rotation as R
P=argparse.ArgumentParser(); P.add_argument('repo',type=Path);P.add_argument('lib',type=Path);P.add_argument('out',type=Path);a=P.parse_args()
F,H,I=c.c_float,c.c_void_p,c.c_size_t
lib=c.CDLL(str(a.lib.resolve()))
def bind(name, ret, *args):
    f=getattr(lib,name);f.restype=ret;f.argtypes=list(args);return f
world=bind('arsa_world_create',H);free=bind('arsa_world_destroy',None,H)
spawn=bind('arsa_world_spawn_ragdoll_profile',I,H,*[F]*6);step=bind('arsa_world_step',None,H,F)
transforms=bind('arsa_world_get_transforms',I,H,c.POINTER(F),I)
preflight=bind('kv_duo_arsa_part',c.c_int,H,*[F]*6,c.c_uint)
def shape(w):
    buf=(F*119)()
    assert transforms(w,buf,119)==119
    raw=np.ctypeslib.as_array(buf).copy().reshape(17,7)
    return raw[:,:3]*[1,1,-1],R.from_quat(raw[:,3:]*[-1,-1,1,1]),hashlib.sha256(raw.tobytes()).hexdigest()
def rig(path):
    with path.open('rb') as f:
        i=lambda:struct.unpack('<i',f.read(4))[0]; text=lambda:f.read(i()).decode('utf8')
        assert text()=='D2.1'
        records=[]
        for k in range(i()):
            records.append((text(),i(),np.array(struct.unpack('<3f',f.read(12))),R.from_quat(struct.unpack('<4f',f.read(16)))))
    assert [(x[0].removeprefix('Bip01 '),x[1]) for x in records[1:7]]==[(s,i) for i,s in enumerate(['Pelvis','Spine','Spine1','Spine2','Neck','Head'])]
    absolute=R.identity(); rest=[]
    for _,_,_,q in records[:7]:
        absolute=absolute*q;rest.append(R.from_euler('y',180,degrees=True)*absolute)
    return [x[2] for x in records[1:7]],rest[1:]
lengths,rest=rig(a.repo/'unity/Kvartal01/Assets/Kvartal/DemoReactions/Rig/Resources/D2Swat.d2swat')
def turn(u,v):
    u=u/np.linalg.norm(u);v=v/np.linalg.norm(v);dot=u@v
    # Measurement only: refuse this ambiguous branch rather than choose a new roll.
    assert dot>-.99999
    return R.from_quat(np.r_[np.cross(u,v),1+dot])
def proxy(p,q,zero):
    # Officer indices 0,7,8,10,11,12 map to native 0,1,1,2,3,4.
    # One D2 Spine1 serves slots 8+9. Officer.Apply blends two different native deltas here.
    ids=[0,1,1,2,3,4]
    delta=[q[j]*zero[j].inv() for j in ids]
    chest=q[2]*zero[2].inv()
    # Shortest-arc quaternion slerp at exactly 1/2, expressed via the relative rotation.
    delta[2]=delta[2]*R.from_rotvec((delta[2].inv()*chest).as_rotvec()*.5)
    rot=[d*r for d,r in zip(delta,rest)]
    centers=[p[0],(p[0]+p[1])*.5,p[1],p[2],p[3],p[4]]
    pos=p[0].copy()
    for i in range(5):
        offset=rot[i].apply(lengths[i+1])
        t=turn(offset,centers[i+1]-centers[i])
        for j in range(i,6):rot[j]=t*rot[j]
        pos+=rot[i].apply(lengths[i+1])
    return pos+(rot[5]*rest[5].inv()).apply([0,.088,0])
def f32(x):return float(np.float32(x))
def poses():
    w=world(); assert w
    try:
        assert spawn(w,0,0,0,1.78,75,1)==0
        for _ in range(45):step(w,1/60)
        _,zero,_=shape(w)
        for frame in range(31):
            if frame in (0,1,15,30):
                p,q,sig=shape(w)
                yield w,frame,p[4],q[4],sig,proxy(p,q,zero)
            step(w,1/60)
    finally: free(w)
def margin(origin,p,q):
    # Minimum XY distance to projected capsule axis for a line parallel to +Z.
    # Ray begins 3 m ahead, so near-plane / backwards-ray exceptions cannot apply.
    d=q.apply([0,.015,0])[:2];l=p[:2]-d;v=2*d
    t=np.clip((origin[:2]-l)@v/max(v@v,1e-16),0,1)
    return .095-np.linalg.norm(origin[:2]-l-t*v)
def named(p,dc):
    for label,c,dx,dy in [('native_center',p,0,0),('d2_center',dc,0,0),
                           ('d2_x_plus',dc,.115,0),('d2_x_minus',dc,-.115,0),
                           ('d2_y_plus',dc,0,.115),('d2_y_minus',dc,0,-.115),
                           ('both_miss',dc,.25,0)]:
        yield label, np.array([f32(x) for x in (c[0]+dx,c[1]+dy,dc[2]-3)])
a.out.mkdir(exist_ok=True,parents=True)
fields='step case ox oy oz dx dy dz at_x at_y at_z d2_x d2_y d2_z d2_r native_x native_y native_z native_qx native_qy native_qz native_qw capsule_r half_len d2_margin native_margin native_part pose_sha256'.split()
with (a.out/'rays.csv').open('w',newline='') as f:
    data=csv.writer(f,lineterminator='\n');data.writerow(fields)
    for w,frame,p,q,sig,dc in poses():
        for label,origin in named(p,dc):
            xy=origin[:2]-dc[:2]; l=np.linalg.norm(xy)
            forward=np.array([0.,0.,1.])
            at=np.r_[origin[:2],dc[2]-np.sqrt(max(.122**2-l*l,0.))]
            part=preflight(w,*list(origin*[1,1,-1]),0,0,-1,1)
            m=margin(origin,p,q)
            # A native hit on some other bone is legitimate; it is recorded, not counted as head.
            if m<-.0001: assert part!=4
            if m>.0001 and part in (-1,4):assert part==4
            data.writerow([frame,label,*origin,*forward,*map(f32,at),*dc,.122,*p,*q.as_quat(),.095,.015,.122-l,m,part,sig])
