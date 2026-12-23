"""Blender 4.3, run with -b -t 2 -P models.py -- /path/to/studio.blend.
Build original low-poly props and bake soft studio lighting into vertex colors.
"""
import bpy, bmesh, sys, random, json, gzip, struct, base64
from pathlib import Path
from math import sin, cos, pi, atan2, sqrt
from mathutils import Vector, Euler
from mathutils.bvhtree import BVHTree

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
output = {}
materials = {}
black, rubber, steel, silver, white = '151d2a','293143','77859a','c5d0d9','fff9eb'
orange, red, glass, blue, yellow = 'ff6415','d63620','284864','357bea','ffb32b'
X, Y = (0,pi/2,0), (pi/2,0,0)


def start(key, yaw=32, pitch=23):
    global collection
    collection = bpy.data.collections.new(key)
    collection['yaw'], collection['pitch'] = yaw, pitch
    scene.collection.children.link(collection)


def mesh(vertices, faces, color, pos=(0,0,0), rot=(0,0,0), bevel=0):
    data = bpy.data.meshes.new(color)
    data.from_pydata(vertices, [], faces)
    bm = bmesh.new()
    bm.from_mesh(data)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    if bevel:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=1, affect='EDGES')
    bm.to_mesh(data)
    bm.free()
    if color not in materials:
        m = bpy.data.materials.new(color)
        m.diffuse_color = [pow(c/255, 2.2) for c in bytes.fromhex(color)] + [1]
        materials[color] = m
    data.materials.append(materials[color])
    o = bpy.data.objects.new(color, data)
    collection.objects.link(o)
    o.location = pos
    o.rotation_euler = rot
    return o


def loft(rings, color, *args):
    n = len(rings[0])
    faces = [list(range(n)),list(range(n*(len(rings)-1), n*len(rings)))]
    for k in range(0, (len(rings)-1)*n, n):
        for i in range(n):
            j = (i+1)%n
            faces.append((k+i,k+j,k+j+n,k+i+n))
    return mesh(sum(rings, []), faces, color, *args)


def box(pos, size, c, b=0, rot=(0,0,0)):
    x,y,z = (s/2 for s in size)
    return loft([[(-x,-y,h),(x,-y,h),(x,y,h),(-x,y,h)] for h in (-z,z)], c,pos,rot,b)


def cyl(pos, r, h, c, rot=(0,0,0), n=16, bevel=0, top=None):
    layers = [(-h/2,r),(h/2,top if top is not None else r)]
    if bevel:
        layers = [(-h/2,r-bevel),(-h/2+bevel,r),(h/2-bevel,r),(h/2,r-bevel)]
    return loft([[(rad*cos(i*2*pi/n),rad*sin(i*2*pi/n),z) for i in range(n)]
                 for z,rad in layers], c,pos,rot)


def beam(a,b,r,c,n=8):
    a,b=Vector(a),Vector(b)
    cyl((a+b)/2,r,(a-b).length,c,(b-a).to_track_quat('Z','Y').to_euler(),n)


def wheel(x,y,z,r,side=-1,detail=False):
    def disc(offset,rad,depth,c,b=0):
        cyl((x,y+side*r*offset,z),r*rad,r*depth,c,Y,24,r*b)
    disc(0,.98,.68,rubber,.12)
    disc(.327,.82,.05,black,.02)
    disc(.347,.65,.06,silver,.025)
    disc(.38,.55,.04,steel)
    disc(.4,.43,.07,'edf2f7',.025)
    disc(.46,.21,.13,rubber,.04)
    disc(.525,.139,.04,silver)
    for i in range(10):
        a=i*pi/5
        cyl((x+r*.48*cos(a),y+side*.406*r,z+r*.48*sin(a)),.067*r,.03*r,black,Y,8)
        if i%2==0:
            cyl((x+r*.29*cos(a),y+side*.454*r,z+r*.29*sin(a)),r*.05,.05*r,black,Y,6)
    for i in range(32 if detail else 24):
        a=i*2*pi/(32 if detail else 24)
        box((x+r*.969*cos(a),y,z+r*.969*sin(a)),(r*.074,r*.53,r*.13),black,0,(0,-a,.16))


def niva():
    start('niva',36,18)
    box((0,0,.51),(3.64,1.54,.31),black,.08)
    box((0,0,.831),(3.77,1.697,.65),orange,.07)
    box((-.014,0,1.139),(3.68,1.657,.105),'ff761f',.044)
    # Narrow roof, sloped glass, painted pillars and rain gutters.
    def cabin(z,left,right,w):
        return [(left,-w,z),(right,-w,z),(right,w,z),(left,w,z)]
    loft([cabin(1.18,-.875,1.79,.817),cabin(1.702,-.405,1.605,.704)],glass)
    loft([cabin(1.49,-.603,1.69,.754),cabin(1.69,-.42,1.615,.713)],'3b627c')
    box((.607,0,1.736),(2.17,1.54,.127),'ff7824',.058)
    box((.607,0,1.686),(2.211,1.562,.044),orange,.019)
    box((-1.359,0,1.188),(.91,1.336,.036),'ff7726',.017)
    for s in [-1,1]:
        for x,dx in [(-.89,.46),(.616,0),(1.796,-.184)]:
            beam((x,s*.806,1.155),(x+dx,s*.721,1.698),.055,orange)
        beam((.475,s*.823,1.166),(.475,s*.711,1.688),.029,black)
        beam((-.61,s*.823,1.166),(-.385,s*.711,1.66),.018,black)
        for h,w in [(1.195,.821),(1.656,.737)]:
            beam((-.84 if h<1.3 else -.439,s*w,h),(1.736 if h<1.3 else 1.6,s*w,h),.022,black)
        box((.027,s*.847,.799),(1.175,.012,.66),'9d361c',.005)
        box((.027,s*.856,.799),(1.15,.016,.634),orange,.006)
        box((.353,s*.88,1.058),(.213,.055,.05),black,.012)
        box((.358,s*.911,1.068),(.16,.014,.019),silver)
        box((0,s*.864,.546),(3.47,.037,.064),rubber)
        box((0,s*.885,.578),(3.52,.018,.015),silver)
        box((0,s*.848,.407),(1.661,.096,.087),black,.016)
        box((-1.462,s*.86,1.036),(.152,.031,.064),yellow,.01)
        beam((-.56,s*.823,1.17),(-.55,s*1,1.295),.033,black)
        box((-.55,s*1.03,1.325),(.106,.226,.148),rubber,.031)
        for j in range(3):
            box((1.75-j*.07,s*.779,1.328),(.033,.045,.204),black,.006,(0,-.29,0))
        for x in [-1.189,1.218]:
            cyl((x,s*.82,.41),.491,.129,black,Y,20)
            wheel(x,s*.801,.404,.407,s)
        box((1.876,s*.676,.78),(.06,.193,.362),red,.025)
        box((-.934,s*.32,1.192),(.186,.48,.014),rubber)
        beam((-.836,s*.41-.214,1.256),(-.796,s*.41+.217,1.294),.014,black)
    box((-1.894,0,.815),(.092,1.565,.391),black,.023)
    for i in range(5):
        box((-1.944,0,.694+i*.061),(.027,1.065,.018),'536070')
    for s in [-1,1]:
        for x,r,c in [(-1.948,.167,steel),(-1.968,.142,white),(-1.981,.113,'fff2ba')]:
            cyl((x,s*.612,.817),r,.024,c,X,16)
        box((-1.888,s*.609,1.079),(.04,.297,.102),white,.012)
        box((-1.919,s*.698,1.079),(.036,.119,.102),yellow,.012)
        box((s*1.925,0,.496),(.176,1.825,.157),silver,.028)
        for t in [-1,1]:
            box((s*1.904,t*.82,.499),(.219,.219,.177),black,.023)
    box((-2.02,0,.495),(.015,.55,.119),white)
    box((-1.972,0,.848),(.05,.115,.147),silver,.023)
    # Steel luggage rack
    for s in [-1,1]:
        for x in [-.134,1.311]:
            box((x,s*.613,1.836),(.093,.094,.144),black,.012)
        for z in [1.9,2.006]:
            box((.591,s*.645,z),(1.766,.043,.042),rubber,.012)
            box((.591+s*.862,0,z),(.044,1.285,.042),rubber,.012)
        for x in [-.245,.59,1.428]:
            box((x,s*.645,1.955),(.035,.035,.112),rubber)
    for i in range(6):
        box((-.12+i*.283,0,1.897),(.072,1.296,.046),steel,.012)


def pine(x,y,z,h):
    cyl((x,y,z+.21*h),.06*h,.42*h,'874a31',n=7)
    for i,c in enumerate(['167267','209771','53b46b']):
        cyl((x,y,z+(.428+.175*i)*h),(.26-.039*i)*h,.5*h,c,n=8,top=.019*h)


def school():
    start('school',-31,24)
    box((0,0,.05),(4.88,2.995,.19),'a7c892',.085)
    box((0,0,.211),(3.988,1.797,.203),steel)
    box((0,0,1.013),(3.931,1.783,1.47),'edb980')
    for z in [.98,1.751]:
        box((0,0,z),(4.038,1.897,.095),white)
        for j in range(-4,5):
            if not j:continue
            x=.431*j
            box((x,-.891,z-.369),(.317,.067,.488),white)
            box((x,-.937,z-.369),(.247,.039,.407),glass)
            box((x,-.964,z-.298),(.246,.033,.032),silver)
        for s in [-1,1]:
            for y in [-.541,0,.541]:
                box((1.979*s,y,z-.357),(.082,.336,.468),white)
                box((2.031*s,y,z-.357),(.038,.274,.373),glass)
    box((0,0,1.804),(3.957,1.819,.099),rubber)
    box((0,-1,1.081),(.827,.448,1.795),'cb5b33')
    box((0,-1,1.961),(.913,.544,.099),white)
    box((0,-1.23,.539),(.479,.058,.686),glass)
    box((0,-1.27,.925),(.866,.406,.098),white)
    cyl((0,-1.258,1.498),.258,.092,white,Y)
    beam((0,-1.32,1.498),(0,-1.32,1.693),.022,black)
    beam((0,-1.32,1.498),(.134,-1.32,1.437),.022,black)
    for x in [-2.124,2.155]:pine(x,-1,.172,1.52)
    pine(-1.593,-1.215,.16,.909)
    for x in [-1.341,1.33]:box((x,.33,1.93),(.327,.418,.254),silver)


def district():
    start('district',35,30)
    box((0,0,.04),(4.4,3.415,.21),'98c68e',.085)
    box((0,-.787,.16),(4.389,.679,.044),steel)
    for x in range(-3,4): box((x*.57,-.785,.186),(.325,.05,.016),white)
    for x,y,h,c in [(-1.345,.442,1.46,'f0c18e'),(.038,.806,2.332,'e7e5d6'),(1.392,.336,1.159,'e47c47')]:
        box((x,y,h/2+.14),(1.063,1.17,h),c,.017)
        box((x,y,h+.136),(1.105,1.214,.116),rubber)
        for j in range(int(h/.37)):
            for k in [-.312,0,.312]:
                box((x+k,y-.595,.438+j*.37),(.181,.027,.196),glass)
                box((x-.546,y+k,.438+j*.37),(.033,.177,.196),glass)
    for x in [-1.806,-.92,.74,1.59]:pine(x,-1.391,.136,1.07)


def crates():
    start('crates',34,25)
    for x,y,z,r in [(-.52,-.111,.706,.702),(.686,.21,.562,.558),(.13,.131,1.855,.445)]:
        def wood(a,b,c,l,w,h,col):
            box((x+a*r,y+b*r,z+c*r),(l*r,w*r,h*r),col,.021*r)
        wood(0,0,0,1.91,1.91,1.92,'9b5128')
        for i in range(5):wood(-.721+.361*i,0,0,.352,1.939,1.951,'e69642' if i%2 else 'f6b758')
        for s in [-1,1]:
            wood(s*.89,0,0,.23,2,2,'fcca7d')
            wood(0,0,s*.89,2,2,.23,'ffc472')
            wood(0,s*.89,0,2.017,.218,1.992,'f6b054')
        for a,b,rot in [(0,-1,(0,-.78,0)),(-1,0,(.78,0,0))]:
            box((x+a*r,y+b*r,z),((.082 if a else 2.279)*r,(.082 if b else 2.279)*r,.233*r),'ffd084',.012,rot)


def screen():
    start('screen',-26,15)
    box((0,0,.09),(1.146,.793,.124),steel,.038)
    box((0,0,.512),(.287,.21,.843),silver,.02)
    box((0,0,1.441),(3.01,.241,1.858),rubber,.076)
    box((0,-.122,1.487),(2.824,.033,1.56),'2a558a')
    box((0,-.124,.604),(.169,.035,.037),white)
    for x,z,x2,z2 in [(-.449,1.485,-.094,1.161),(-.094,1.161,.561,1.851)]:
        beam((x,-.19,z),(x2,-.19,z2),.091,'65f6c0')
    box((0,-.665,.069),(1.892,.546,.102),silver,.041)
    for i in range(3):box((0,-.813+i*.143,.136),(1.731,.107,.043),rubber)


def gauge():
    start('gauge',23,16)
    for y,r,c in [(0,1,rubber),(-.227,.973,silver),(-.253,.891,black)]:
        cyl((0,y,1),r,.451,c,Y,32,.034)
    for i in range(25):
        a=(i-12)*pi/16
        box((.717*sin(a),-.494,1+.717*cos(a)),(.048,.043,.193 if i%3==0 else .108),orange if i>=19 else white,0,(0,a,0))
    beam((0,-.533,1),(.427,-.533,1.464),.05,orange)
    cyl((0,-.555,1),.143,.104,orange,Y)
    box((0,-.5,.665),(.46,.042,.148),silver)


niva()
start('wheel',-31,19)
wheel(0,0,1,1,detail=True)
school()
district()
crates()
screen()
gauge()


def person(x,y,scale,c,pose):
    def p(a,b,z):
        return (x+a*scale,y+b*scale,z*scale)
    box(p(0,0,1.26),(.558*scale,.37*scale,.704*scale),c,.084*scale)
    box(p(0,0,1.876),(.396*scale,.416*scale,.45*scale),'efb384',.077*scale)
    box(p(0,.042,2.071),(.426*scale,.429*scale,.186*scale),rubber,.043*scale)
    for s in [-1,1]:
        a=p(.312*s,0,1.488)
        b=p(.521*s,-.14,1.172+pose*.32)
        d=p(.53*s,-.39,1.103+pose*.694)
        beam(a,b,.136*scale,c)
        beam(b,d,.107*scale,'de9266')
        box(d,(.265*scale,)*3,c,.053*scale)
        beam(p(.146*s,0,1),p(.28*s,.197*s,.143),.15*scale,glass)
        box(p(.28*s,.197*s-.07,.116),(.325*scale,.472*scale,.233*scale),rubber,.042*scale)


start('duel',18,17)
person(-.65,0,.961,orange,1)
person(.656,.08,1.071,blue,1)
start('body',28,18)
person(0,0,1,blue,0)
start('target',-28,12)
for i,c in enumerate([red,white,red,white,red]):
    cyl((0,-.066*i,1),1-.195*i,.132,c,Y,24)
start('headphones',-34,16)
for i in range(14):
    a,b=(i-7)*pi/14,(i-6)*pi/14
    beam((sin(a),0,1.21+cos(a)),(sin(b),0,1.21+cos(b)),.133,rubber)
for s in [-1,1]:
    box((s,0,1.103),(.161,.266,.731),silver,.033)
    for r,x,c in [(.571,.79,black),(.537,1.059,orange),(.365,1.19,rubber)]:
        cyl((s*x,0,.633),r,.299,c,X,16,.061)
start('sound',31,18)
box((0,0,1.174),(1.451,1.2,2.331),'ce7641',.062)
for h,r in [(.719,.594),(1.767,.386)]:
    for y,k,c in [(-.6,1,rubber),(-.674,.822,steel),(-.721,.662,black),(-.768,.354,silver)]:
        cyl((0,y,h),r*k,.137,c,Y,20,.05)
start('shoe',34,21)
for i in [-1,1]:
    box((i*.37,i*.5,.159),(1.816,.829,.283),white,.081)
    box((i*.37,i*.5,.381),(1.732,.81,.329),orange,.139)
    box((i*.37+.339,i*.5,.656),(.996,.817,.558),orange,.112)
    box((i*.37+.482,i*.5,.916),(.527,.592,.066),rubber,.027)
    for j in range(4):
        box((i*.37-.482+.113*j,i*.5,.553+j*.092),(.078,.653,.074),white,.025)


start("steering",-27,19)
for i in range(48):
    def ring(j):
        a=j*pi/24
        return cos(a),0,sin(a)
    beam(ring(i-.14),ring(i+1.14),.088,black,12)
for a in [.22,pi-.22,pi*1.50]:
    beam((.2*cos(a),0,.2*sin(a)),(.98*cos(a),0,.98*sin(a)),.117,rubber,10)
    beam((.27*cos(a),-.085,.27*sin(a)),(.905*cos(a),-.085,.905*sin(a)),.048,steel,8)
cyl((0,.15,0),.18,.5,steel,Y,16)
cyl((0,-.11,0),.411,.25,black,Y,16,.051)
cyl((0,-.25,0),.25,.05,rubber,Y,16,.01)
cyl((0,-.29,0),.125,.049,silver,Y,16,.01)
start("lot",29,26)
from mathutils import Matrix
def place(name,s,x,y,z,turn=0):
    for o in bpy.data.collections[name].objects:
        q=o.copy()
        collection.objects.link(q)
        q.matrix_world=Matrix.Translation((x,y,z))@Matrix.Rotation(turn,4,'Z')@Matrix.Scale(s,4)@o.matrix_world
bpy.context.view_layer.update()
box((0,0,-.15),(10,6.4,.3),'9aa8b2',.08)
box((0,-1.33,.008),(9.98,3.71,.06),'6c7582')
box((0,.51,.088),(9.93,.19,.13),'cdd1d3',.028)
for x in [-4.5,-3,-1.5,0,1.5,3,4.5]:
    box((x,-2.66,.054),(.82,.077,.015),'f6f2ee')
for x in [-4.61,4.57]:
    for y in [-1.95,-.85,.25]:box((x,y,.06),(.713,.042,.014),'ece9e4')
place("school",1.57,-.75,1.66,0)
place("niva",1.055,.09,-1.245,.04)
place("crates",.519,3.31,-.68,.04)
pine(3.78,2.44,0,2.84)
pine(4.265,1.65,0,2.34)
start("audio",22,20)
place('sound',1.12,-1.41,.47,0,.125)
place('sound',1.12,1.41,.47,0,-.125)
place('headphones',1.02,.15,-.92,0,.07)
box((0,0,-.115),(4.88,3.27,.23),steel,.06)
for j in range(-5,6):
    h=(.57+.43*sin(2.446*j+.759))*.92+1.19
    box((j*.144,.84,h*.5),(.094,.125,h),'37c4a5',.02)

start("physics",19,17)
def shape(a,b,r,t,col,rounded=False,n=12):
    a,b=Vector(a),Vector(b)
    ab=b-a
    up=ab.to_track_quat('Z','Y')
    steps=[(0,.35),(.13,.92),(.33,1),(.91,.81),(1,.35)] if not rounded else [(0,.02),(.12,.64),(.29,.91),(.5,1),(.71,.91),(.88,.64),(1,.02)]
    loops=[]
    for u,mag in steps:
        radius=mag*(r*(1-u)+t*u)
        loops.append([a+u*ab+up@Vector((radius*cos(k*2*pi/n),radius*sin(k*2*pi/n),0)) for k in range(n)])
    loft(loops,col)
def joint(a,r):
    x,y,z=a
    shape((x,y,z-r),(x,y,z+r),r,r,'4f5c6f',True)
ice='46a4ee'
ice2='76b9f2'
porcelain='edf0f3'
shape((.122,0,.29),(.051,0,.082),.127,.078,ice)
shape((.06,0,.163),(0,0,.02),.063,.075,steel)
shape((.01,0,.065),(0,0,-.058),.093,.08,'a3b0b9')
shape((.115,0,.27),(.157,0,.381),.034,.036,steel)
shape((.16,0,.323),(.182,0,.49),.069,.074,porcelain,True)
for a,b,c,d,e,f in [
 ((.089,-.107,.227),(-.071,-.128,.105),(-.185,-.143,.19),(0,-.055,0),(.21,-.068,-.103),(.172,-.079,-.37)),
 ((.112,.107,.231),(.218,.11,.075),(.344,.103,.214),(0,.055,0),(-.158,.069,-.201),(-.388,.093,-.12))]:
    for j in [a,b,c,d,e,f]:joint(j,.046 if j==e else .032)
    shape(a,b,.041,.032,porcelain)
    shape(b,c,.037,.024,ice)
    shape(c,Vector(c)+(Vector(c)-Vector(b)).normalized()*.087,.031,.03,ice2,True)
    shape(d,e,.063,.045,ice2 if d[1]<0 else porcelain)
    shape(e,f,.047,.023,porcelain)
    shape(Vector(f)+Vector((-.022,0,-.029)),Vector(f)+Vector((.115,0,-.057)),.04,.027,'bbc5cc')
box((0,0,-.492),(1.24,.974,.064),steel,.011)
box((0,0,-.457),(1.228,.968,.009),'969fa9',.004)
for i in range(-3,4):
    box((i*.166,0,-.45),(.0025,.966,.0025),silver)
    if abs(i)<3:box((0,i*.166,-.45),(1.222,.0025,.0025),silver)
for side in [-1,1]:
    for x in [-.52,.52]:
        box((x,side*.406,-.452),(.12,.011,.007),white)
        box((x*1.107,side*.351,-.452),(.011,.123,.007),white)

def bake(coll, index):
    # Everything is in model space. Translate collections apart only in the .blend.
    verts, faces, colors = [], [], []
    for o in coll.objects:
        offset = len(verts)
        verts.extend(o.matrix_world @ v.co for v in o.data.vertices)
        for face in o.data.polygons:
            faces.append([i+offset for i in face.vertices])
            base=o.data.materials[0].name
            rgb=bytes.fromhex(base)
            g=round(.3*rgb[0]+.57*rgb[1]+.13*rgb[2])
            neutral=(int(g*.96),int(g*.975),g)
            if coll.name=='lot' and o.location.y<-.26 and abs(o.location.x)<2.6 and base in [orange,'ff761f','ff7824','ff7726',red,'9d361c']:
                rgb=(245,119,45) if base==orange else (255,153,71)
            elif coll.name=='physics' and base in [ice,ice2]:pass
            elif coll.name=='audio' and base in [orange,'37c4a5']:
                rgb=(51,202,168)
            elif coll.name=='steering' and base==steel:rgb=(244,135,59)
            elif coll.name=='steering' and base==black:rgb=(96,102,110)
            elif coll.name in ("lot","physics","steering","district","audio"):rgb=neutral
            colors.append(rgb)
    lo = Vector(map(min,zip(*verts)))
    hi = Vector(map(max,zip(*verts)))
    mid = (lo+hi)/2
    verts = [(v-mid)/max(hi-lo) for v in verts]
    tree = BVHTree.FromPolygons(verts,faces)
    sun = Vector((-.46,-.56,1)).normalized()
    rnd = random.Random(9)
    rays = [Vector([rnd.gauss(0,1) for _ in range(3)]).normalized() for _ in range(26)]
    raw = bytearray()
    for face, color in zip(faces,colors):
        points = [verts[i] for i in face]
        center = sum(points,Vector())/len(points)
        normal = (points[1]-points[0]).cross(points[2]-points[0]).normalized()
        if normal.length==0:continue
        points_raw=[]
        for v in points:
            sample = v.lerp(center,.13)+normal*.002
            occ = sum(1 for d in rays if d.dot(normal)>.1 and tree.ray_cast(sample,d,.135)[0])
            light = .726+.176*normal.z+.224*max(0,normal.dot(sun))
            if tree.ray_cast(sample,sun,.56)[0]:light-=.086
            light *= max(.56,1-.031*occ)
            rgb = [min(255,round(k*light+max(0,normal.z)*9)) for k in color]
            points_raw.append(struct.pack('<hhhBBB',*(round(a*32000) for a in v),*rgb))
        for i in range(1,len(points)-1):
            raw.extend(points_raw[0]+points_raw[i]+points_raw[i+1])
    output[coll.name] = [coll['yaw'],coll['pitch'],base64.b64encode(gzip.compress(raw,mtime=0)).decode()]
    for o in coll.objects:
        o.location += Vector((index%4*12,index//4*10,0))


bpy.context.view_layer.update()
for i,col in enumerate(scene.collection.children):
    bake(col,i)
path=Path(__file__).with_name('models.json')
path.write_text(json.dumps(output,separators=(',',':'))+'\n')
if '--' in sys.argv:
    bpy.ops.wm.save_as_mainfile(filepath=sys.argv[sys.argv.index('--')+1])
