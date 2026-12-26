"""Renders the phase dioramas used by the Atlas map, one per process.

  pip install bpy==5.3.1 pillow
  python docs/map/scenes.py one|fight|cars|district|break|story [preview]

Writes PNG and dot positions to $SCENES_OUT (default /tmp/atlas-scenes). Then save each PNG as
media/scene-NAME.webp trimmed to its visible pixels, and put the positions (relative to the trimmed image, plus
"aspect" = height/width) into media/anchors.json.
Models: assets/vehicles/niva (CC BY 4.0), assets/characters (Microsoft Rocketbox, MIT). See credits/atlas-live.md.
"""
import bpy,sys,math,json,random,os,mathutils
from mathutils import Vector,Matrix
from bpy_extras.object_utils import world_to_camera_view
ROOT=os.path.join(os.path.dirname(os.path.abspath(__file__)),"..","..","assets")+os.sep
OUT=os.environ.get("SCENES_OUT","/tmp/atlas-scenes"); os.makedirs(OUT,exist_ok=True)
MAIN=__name__=="__main__"
NAME=sys.argv[1] if MAIN else ""; PREVIEW=MAIN and len(sys.argv)>2
random.seed(7)
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
sc=bpy.context.scene
ANCHORS={}

def mat(name,color,rough=.6,metal=0.0,emit=None,strength=0,alpha=1.0):
    m=bpy.data.materials.get(name)
    if m: return m
    m=bpy.data.materials.new(name); m.use_nodes=True
    b=m.node_tree.nodes["Principled BSDF"]
    lin=lambda c:tuple((v/255)**2.2 for v in c)+(1,)
    b.inputs["Base Color"].default_value=lin(color); b.inputs["Roughness"].default_value=rough; b.inputs["Metallic"].default_value=metal
    if emit: b.inputs["Emission Color"].default_value=lin(emit); b.inputs["Emission Strength"].default_value=strength
    b.inputs["Alpha"].default_value=alpha
    return m
def mesh(name,verts,faces,m,loc=(0,0,0),rot=(0,0,0),bevel=0):
    me=bpy.data.meshes.new(name); me.from_pydata(verts,[],faces); me.materials.append(m)
    o=bpy.data.objects.new(name,me); sc.collection.objects.link(o); o.location=loc; o.rotation_euler=rot
    if bevel:
        md=o.modifiers.new("b","BEVEL"); md.width=bevel; md.segments=2
    return o
def box(size,m,loc,rot=(0,0,0),bevel=.04):
    x,y,z=(s/2 for s in size)
    v=[(-x,-y,-z),(x,-y,-z),(x,y,-z),(-x,y,-z),(-x,-y,z),(x,-y,z),(x,y,z),(-x,y,z)]
    f=[(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)]
    return mesh("box",v,f,m,loc,rot,bevel)
def cyl(r,h,m,loc,rot=(0,0,0),n=40,r2=None,bevel=.02):
    r2=r if r2 is None else r2
    v=[(r*math.cos(i*2*math.pi/n),r*math.sin(i*2*math.pi/n),-h/2) for i in range(n)]+[(r2*math.cos(i*2*math.pi/n),r2*math.sin(i*2*math.pi/n),h/2) for i in range(n)]
    f=[(i,(i+1)%n,n+(i+1)%n,n+i) for i in range(n)]+[tuple(range(n-1,-1,-1)),tuple(range(n,2*n))]
    return mesh("cyl",v,f,m,loc,rot,bevel)
def ball(r,m,loc,scale=(1,1,1)):
    n,k=32,16
    v=[(r*math.sin(math.pi*j/k)*math.cos(2*math.pi*i/n),r*math.sin(math.pi*j/k)*math.sin(2*math.pi*i/n),r*math.cos(math.pi*j/k)) for j in range(k+1) for i in range(n)]
    f=[(j*n+i,(j+1)*n+i,(j+1)*n+(i+1)%n,j*n+(i+1)%n) for j in range(k) for i in range(n)]
    o=mesh("ball",v,f,m,loc); o.scale=scale
    for p in o.data.polygons: p.use_smooth=True
    return o
def tube(points,r,m):
    cu=bpy.data.curves.new("t","CURVE"); cu.dimensions="3D"; cu.bevel_depth=r; cu.bevel_resolution=6; cu.use_fill_caps=True
    s=cu.splines.new("POLY"); s.points.add(len(points)-1)
    for p,c in zip(s.points,points): p.co=(*c,1)
    cu.materials.append(m); o=bpy.data.objects.new("t",cu); sc.collection.objects.link(o); return o

GOLD=(255,184,64); BLUE=(70,130,255); ORANGE=(238,108,36)
def plate(rx,ry,ring=ORANGE):
    box((rx*2,ry*2,.34),mat("slab",(46,54,92),.55),(0,0,-.17),bevel=.12)
    box((rx*2+.02,ry*2+.02,.05),mat("edge",ring,.4,emit=ring,strength=2.2),(0,0,-.30),bevel=.02)
    box((rx*2-.5,ry*2-.5,.02),mat("floor",(66,74,112),.8),(0,0,.005),bevel=0)
def road(y,w,length,x=0,turn=False):
    size=(w,length,.02) if turn else (length,w,.02)
    box(size,mat("road",(32,34,44),.85),(x,y,.025),bevel=0)
    n=int(length/1.2)
    for i in range(n):
        t=-length/2+.6+i*1.2
        box((.07,.55,.01) if turn else (.55,.07,.01),mat("line",(225,225,205),.6),(x,y+t,.042) if turn else (x+t,y,.042),bevel=0)
def tree(x,y,h=2.2):
    cyl(.09,h*.35,mat("trunk",(86,58,40),.9),(x,y,h*.17))
    for i in range(3):
        cyl(h*.28-i*.09,h*.36,mat("leaf%d"%i,(34+i*14,104+i*20,82+i*10),.75),(x,y,h*.42+i*h*.19),r2=.02,n=10,bevel=0)
def lamp(x,y,h=3.0):
    cyl(.05,h,mat("pole",(40,44,60),.4,.7),(x,y,h/2))
    ball(.16,mat("bulb",(255,220,150),.3,emit=(255,205,120),strength=14),(x,y,h+.1))
    l=bpy.data.lights.new("l","POINT"); l.color=(1,.72,.38); l.energy=90; o=bpy.data.objects.new("l",l); sc.collection.objects.link(o); o.location=(x,y,h-.15)
def block(x,y,w,d,floors,col=(150,152,168),lit=.3,fh=.55,bay=.55,z=0):
    h=floors*fh+.15
    box((w,d,h),mat("wall%d%d%d"%col,col,.75),(x,y,z+h/2))
    box((w+.12,d+.12,.1),mat("roof",(44,46,60),.6),(x,y,z+h+.04))
    for f in range(floors):
        zz=z+.12+f*fh+fh*.5
        for face,length in ((-1,w),(1,d)):
            n=int((length-.2)/bay)
            for i in range(n):
                t=-length/2+(length-n*bay)/2+bay*(i+.5)
                on=random.random()<lit
                m=mat("on",(255,206,120),.4,emit=(255,190,95),strength=3.2) if on else mat("off",(34,46,84),.12,.3)
                if face<0: box((bay*.58,.04,fh*.52),m,(x+t,y-d/2-.005,zz),bevel=.008)
                else: box((.04,bay*.58,fh*.52),m,(x+w/2+.005,y+t,zz),bevel=.008)
    return h

def imported(path):
    before=set(bpy.data.objects)
    if path.endswith("fbx"): bpy.ops.import_scene.fbx(filepath=path)
    else: bpy.ops.import_scene.gltf(filepath=path)
    return [o for o in bpy.data.objects if o not in before]
def niva(loc,turn,scale=1.0,paint=True):
    objs=imported(ROOT+"vehicles/niva/niva_v2.glb")
    parts={o.name.split(".")[0]:o for o in objs}
    root=parts["NivaRoot"]
    if paint:
        for o in objs:
            if o.type!="MESH" or o.name.split(".")[0] not in ("ShellFrame","DoorL","DoorR","Tailgate"): continue
            for s in o.material_slots:
                nt=s.material.node_tree
                if s.material.get("done"): continue
                s.material["done"]=1
                b=next((n for n in nt.nodes if n.type=="BSDF_PRINCIPLED"),None)
                if not b or not b.inputs["Base Color"].links: continue
                src=b.inputs["Base Color"].links[0].from_socket
                bw=nt.nodes.new("ShaderNodeRGBToBW"); nt.links.new(src,bw.inputs[0])
                rmp=nt.nodes.new("ShaderNodeValToRGB"); e=rmp.color_ramp.elements
                e[0].position=.03; e[0].color=(.03,.012,.006,1); e[1].position=.2; e[1].color=(.86,.17,.015,1)
                nt.links.new(bw.outputs[0],rmp.inputs[0]); nt.links.new(rmp.outputs[0],b.inputs["Base Color"])
    holder=bpy.data.objects.new("car",None); sc.collection.objects.link(holder)
    root.parent=holder; holder.location=loc; holder.rotation_euler=(0,0,turn); holder.scale=(scale,)*3
    bpy.context.view_layer.update()
    return holder,parts
def move_world(o,delta):
    m=o.matrix_world.copy(); m.translation+=Vector(delta); o.matrix_world=m
def centre(o):
    return sum((o.matrix_world@Vector(c) for c in o.bound_box),Vector())/8

def person(folder,loc,turn,pose="stand",tilt=0,size=1.0):
    objs=imported(ROOT+"characters/%s/%s.fbx"%(folder,folder))
    arm=next(o for o in objs if o.type=="ARMATURE")
    # The FBX points at source TGAs; the repository ships JPG and PNG copies beside it.
    for m in {s.material for o in objs for s in getattr(o,"material_slots",[]) if s.material}:
        nt=m.node_tree
        for n in [n for n in nt.nodes if n.type=="TEX_IMAGE"]:
            stem=os.path.splitext(os.path.basename(n.image.filepath))[0] if n.image else ""
            found=[ROOT+"characters/%s/%s%s"%(folder,stem,e) for e in (".jpg",".png") if os.path.exists(ROOT+"characters/%s/%s%s"%(folder,stem,e))]
            if found:
                img=bpy.data.images.load(found[0],check_existing=True)
                if "normal" in stem: img.colorspace_settings.name="Non-Color"
                n.image=img
            else: nt.nodes.remove(n)
        b=next(n for n in nt.nodes if n.type=="BSDF_PRINCIPLED"); b.inputs["Roughness"].default_value=.65
        if "opacity" in m.name.lower():
            t=next((n for n in nt.nodes if n.type=="TEX_IMAGE" and "color" in n.image.filepath),None)
            if t: nt.links.new(t.outputs["Alpha"],b.inputs["Alpha"])
    bpy.context.view_layer.update()
    zs=[(o.matrix_world@Vector(c)).z for o in objs if o.type=="MESH" for c in o.bound_box]
    k=1.78*size/(max(zs)-min(zs))
    holder=bpy.data.objects.new("who",None); sc.collection.objects.link(holder)
    arm.parent=holder; holder.scale=(k,)*3
    bpy.context.view_layer.update()
    pb={b.name.split(":")[-1]:b for b in arm.pose.bones}
    def find(part):
        for n,b in pb.items():
            if n.replace("_"," ").endswith(part): return b
        raise KeyError(part+" "+",".join(list(pb)[:80]))
    def aim(part,child,direction):
        b=find(part); c=find(child)
        bpy.context.view_layer.update()
        now=(c.head-b.head).normalized()
        want=(arm.matrix_world.to_3x3().inverted()@Vector(direction)).normalized()
        q=now.rotation_difference(want)
        head=b.head.copy()
        b.matrix=Matrix.Translation(head)@q.to_matrix().to_4x4()@Matrix.Translation(-head)@b.matrix
    # The model faces -Y with arms out; directions are written in that frame.
    L,R=1,-1
    def arm_to(side,s,up,fore):
        aim(s+" UpperArm",s+" Forearm",up); aim(s+" Forearm",s+" Hand",fore)
    lx=1 if (arm.matrix_world@find("L UpperArm").head).x>(arm.matrix_world@find("R UpperArm").head).x else -1
    if pose=="stand":
        arm_to(L,"L",(.22*lx,0,-1),(.1*lx,-.2,-1)); arm_to(R,"R",(-.22*lx,0,-1),(-.1*lx,-.2,-1))
    elif pose=="aim":
        arm_to(R,"R",(-.02*lx,-1,-.12),(.1*lx,-1,.04)); arm_to(L,"L",(-.25*lx,-1,-.3),(-.6*lx,-1,.14))
        aim("L Thigh","L Calf",(.1*lx,-.35,-1)); aim("R Thigh","R Calf",(-.14*lx,.28,-1))
    elif pose=="hit":
        arm_to(L,"L",(1*lx,.2,.2),(.4*lx,-.4,.9)); arm_to(R,"R",(-1*lx,.5,-.3),(-.6*lx,.1,.6))
        aim("Spine1","Spine2",(0,.45,1)); aim("Neck","Head",(0,.5,1))
        aim("L Thigh","L Calf",(.14*lx,-.7,-1)); aim("L Calf","L Foot",(.05*lx,.35,-1)); aim("R Thigh","R Calf",(-.2*lx,.1,-1))
    bpy.context.view_layer.update()
    holder.rotation_euler=(tilt,0,turn); holder.location=loc
    bpy.context.view_layer.update()
    def joint(part): return arm.matrix_world@find(part).head
    return joint

def pistol(loc,turn,scale,tilt=0):
    dark=mat("gun",(132,140,162),.3,.9); grip=mat("grip",(96,54,34),.5)
    holder=bpy.data.objects.new("gun",None); sc.collection.objects.link(holder)
    parts=[box((.34,.055,.075),dark,(0,0,.06),bevel=.012),box((.3,.05,.035),dark,(-.01,0,.008),bevel=.008),
           box((.09,.052,.17),grip,(-.11,0,-.09),(0,math.radians(14),0),bevel=.02),cyl(.018,.05,dark,(.185,0,.062),(0,math.pi/2,0)),
           tube([(-.04,0,-.008),(-.035,0,-.065),(.03,0,-.065),(.045,0,-.008)],.008,dark),box((.012,.02,.022),dark,(.15,0,.108)),box((.02,.04,.022),dark,(-.155,0,.108))]
    for p in parts: p.parent=holder
    holder.location=loc; holder.rotation_euler=(0,tilt,turn); holder.scale=(scale,)*3
    return holder
def spring(loc,h,r,m,turns=6,wire=.05):
    n=turns*24
    return tube([(loc[0]+r*math.cos(i/24*2*math.pi),loc[1]+r*math.sin(i/24*2*math.pi),loc[2]+h*i/n) for i in range(n+1)],wire,m)

def build():
    if NAME=="one":
        plate(5.6,4.2,BLUE); road(-2.3,2.2,10.6)
        h=block(-1.6,2.3,6.2,1.9,4,(196,104,72),.34,.62,.62)
        box((1.5,.12,1.15),mat("door",(58,36,30),.5),(-1.6,1.31,.58)); box((2.1,.6,.1),mat("roof",(44,46,60),.6),(-1.6,1.05,1.3))
        cyl(.34,.06,mat("clock",(240,240,232),.4),(-1.6,1.3,h-.42),(math.pi/2,0,0))
        holder,parts=niva((.7,-1.75,.05),math.radians(108),1.3)
        person("Police_Male_01",(-2.6,-.5,.02),math.radians(30),size=1.45)
        for x,y in ((3.1,2.9),(4.4,2.2),(4.5,.4),(-4.7,.4)): tree(x,y,2.4)
        lamp(5.0,-3.4); lamp(-4.6,-3.4)
        sw=parts["SteeringWheel"]; wc=centre(sw)
        big=sw.copy(); big.data=sw.data; sc.collection.objects.link(big); m=sw.matrix_world.copy(); big.parent=None
        big.matrix_world=Matrix.Translation(Vector((2.5,-1.6,3.9)))@Matrix.Scale(3.8,4)@Matrix.Translation(-wc)@m
        tube([tuple(wc+Vector((0,0,.75))),(2.5,-1.6,3.2)],.012,mat("beam",BLUE,.4,emit=BLUE,strength=5))
        pistol((-4.0,-2.7,1.9),math.radians(28),5.6,math.radians(-10))
        ANCHORS.update({"build":(-3.6,1.35,h-.2),"walk":(-2.6,-.5,2.2),"camera":(2.5,-1.6,3.9),"weapons":(-4.0,-2.7,1.95)})
    elif NAME=="fight":
        plate(4.1,2.9,(255,86,70))
        S=1.75
        a=person("Police_Male_02",(-2.5,0,.02),math.radians(90),"aim",size=S)
        b=person("Male_Adult_07",(1.0,.15,.02),math.radians(-80),"hit",size=S)
        c=person("Male_Adult_10",(2.6,-1.5,.75),math.radians(-60),"hit",math.radians(-56),size=S)
        hand=a("R Hand"); pistol(tuple(hand+Vector((.19,0,.06))),0,1.55)
        fl=mat("flash",(255,200,90),.5,emit=(255,170,50),strength=18)
        tip=hand+Vector((.72,0,.19))
        cyl(.15,.55,fl,tuple(tip+Vector((.2,0,0))),(0,math.pi/2,0),r2=.0,n=7,bevel=0)
        hit=b("Spine2")
        tube([tuple(tip+Vector((.45,0,0))),tuple(hit+Vector((-.15,0,0)))],.018,mat("trace",(255,225,150),.3,emit=(255,200,90),strength=7))
        for i in range(30):
            ball(random.uniform(.012,.04),mat("blood",(150,12,18),.3),tuple(hit+Vector((random.uniform(.15,.8),random.uniform(-.4,.4),random.uniform(-.35,.45)))))
        e=Vector(a("Head"))+Vector((.2,0,.05))
        cone=mat("sight",BLUE,.5,emit=BLUE,strength=1.0,alpha=.1)
        mesh("cone",[tuple(e),(e.x+2.8,e.y-1.2,.06),(e.x+3.1,e.y+1.2,.06),(e.x+2.9,e.y,2.6)],[(0,1,3),(0,3,2),(0,2,1)],cone)
        for x,y in ((-1.2,2.1),(1.6,2.2)):
            box((2.0,.35,1.5),mat("cover",(120,128,166),.8),(x,y,.75))
        box((1.1,1.1,1.1),mat("crate",(170,116,62),.8),(-3.2,-1.7,.56),(0,0,.35))
        for k,(x,y,en) in enumerate(((-3,-4,160),(3,-4,160))):
            l=bpy.data.lights.new("k%d"%k,"AREA"); l.energy=en; l.size=3; l.color=(1,.9,.8); o=bpy.data.objects.new("k",l); sc.collection.objects.link(o); o.location=(x,y,3.5); o.rotation_euler=Vector((x,y,2)).to_track_quat("Z","Y").to_euler()
        ANCHORS.update({"senses":tuple(e+Vector((1.5,0,-.7))),"shoot":tuple(tip),"fall":tuple(c("Spine2")),"bodies":tuple(b("Head"))})
    elif NAME=="cars":
        plate(4.2,3.6,ORANGE)
        holder,parts=niva((0,.3,.62),math.radians(148),1.28)
        steel=mat("steel",(188,194,210),.25,.95); red=mat("spring",(232,60,40),.35,.4)
        wheel=max((parts["WheelFL"],parts["WheelFR"]),key=lambda o:-centre(o).y+centre(o).x*.0)
        wheel=min((parts["WheelFL"],parts["WheelFR"]),key=lambda o:centre(o).y)
        c0=centre(wheel).copy()
        out=Vector((c0.x,c0.y,0)); out=Vector((c0.x-0,c0.y-.3,0)).normalized()
        axis=(wheel.matrix_world.to_3x3()@Vector((1,0,0))).normalized()
        if axis.dot(out)<0: axis=-axis
        newc=c0+axis*1.55+Vector((0,0,-.02))
        m=wheel.matrix_world.copy()
        wheel.matrix_world=Matrix.Translation(newc)@Matrix.Scale(1.5,4)@Matrix.Translation(-c0)@m
        mid=c0+axis*.55
        tube([tuple(c0),tuple(newc)],.05,steel)
        cyl(.3,.07,mat("disc",(120,124,138),.35,.9),tuple(mid),axis.to_track_quat("Z","Y").to_euler())
        spring((mid.x,mid.y,mid.z+.15),.95,.2,red,6,.045)
        cyl(.07,1.25,steel,(mid.x,mid.y,mid.z+.72))
        door=min((parts["DoorL"],parts["DoorR"]),key=lambda o:(centre(o)-newc).length*-1)
        d0=centre(door).copy(); away=Vector((d0.x,d0.y-.3,0)).normalized()
        for o in (door,parts["WindowDoorL" if door==parts["DoorL"] else "WindowDoorR"],parts["MirrorL" if door==parts["DoorL"] else "MirrorR"]):
            move_world(o,away*1.0+Vector((0,0,1.0)))
        sh=parts["ShellFrame"]; top=centre(sh)
        ANCHORS.update({"suspension":tuple(newc),"damage":tuple(centre(door)),"physics":tuple(top+Vector((0,0,.55))),"second":tuple(centre(parts["FrontBumper"]))})
    elif NAME=="district":
        plate(7,5.4,BLUE); road(0,1.1,13.4); road(0,1.1,10.2,-2.2,True); road(0,1.1,10.2,2.6,True)
        spots=[(-4.6,3.0,3.6,1.1,6),(-4.8,-2.6,1.3,3.4,5),(-.2,3.4,3.6,1.1,9),(.3,1.7,2.4,.9,4),(4.9,3.0,2.6,1.1,7),(4.8,-1.9,1.2,3.0,5),(-.4,-3.4,3.4,1.2,3),(.5,-1.7,2.2,.9,2),(-4.3,1.5,2.0,.9,3)]
        tops=[]
        for i,(x,y,w,d,f) in enumerate(spots):
            h=block(x,y,w,d,f,[(168,170,186),(150,138,150),(186,162,140)][i%3],.3,.36,.38); tops.append(Vector((x,y,h)))
        for i in range(34):
            x,y=random.uniform(-6.4,6.4),random.uniform(-4.8,4.8)
            if abs(y)<1.0 or abs(x+2.2)<.9 or abs(x-2.6)<.9 or any(abs(x-s[0])<s[2]/2+.4 and abs(y-s[1])<s[3]/2+.4 for s in spots): continue
            tree(x,y,random.uniform(.8,1.3))
        for x in (-5.5,-3.4,1.0,4.6): lamp(x,.72,1.3)
        niva((.4,-.25,.04),math.radians(90),.42); niva((-2.2,-2.6,.04),0,.42,False); niva((2.6,2.0,.04),math.pi,.42,False)
        pin=mat("pin",GOLD,.3,emit=GOLD,strength=4)
        p=tops[2]+Vector((0,0,1.5)); ball(.45,pin,tuple(p)); cyl(.001,.8,pin,(p.x,p.y,p.z-.6),r2=.34,bevel=0); ball(.17,mat("hole",(30,34,60),.4),(p.x,p.y-.36,p.z+.05))
        sun=(5.6,-3.9,2.7); ball(.42,mat("sunball",(255,206,110),.4,emit=(255,190,80),strength=7),sun)
        ANCHORS.update({"blocks":tuple(tops[0]),"yourmap":tuple(p),"streaming":tuple(tops[4]),"weather":sun})
    elif NAME=="break":
        plate(4.4,3.3,(255,120,50))
        bricks=[mat("br%d"%i,c,.85) for i,c in enumerate([(178,86,62),(196,104,72),(154,74,58)])]
        for r in range(11):
            for col in range(12):
                x=-2.9+col*.5+(.25 if r%2 else 0); z=.12+r*.23
                dx,dz=x-.55,z-1.35
                if dx*dx*.8+dz*dz*1.4<1.0:
                    if random.random()<.75:
                        box((.46,.24,.2),random.choice(bricks),(x+dx*.5+random.uniform(-.2,.2),random.uniform(-2.3,-.3),max(.11,z+random.uniform(-1.0,.5))),(random.uniform(-1,1),random.uniform(-1,1),random.uniform(-1,1)),.02)
                else: box((.47,.3,.21),random.choice(bricks),(x,.3,z),bevel=.018)
        fr=mat("frame",(226,228,236),.5)
        for dx,dz,w,h in ((0,1.1,1.5,.09),(0,.05,1.5,.09),(-.72,.57,.09,1.1),(.72,.57,.09,1.1),(0,.57,.06,1.1)):
            box((w,.12,h),fr,(-2.0+dx,-1.0,dz+.35))
        glass=mat("glass",(170,220,255),.05,emit=(120,190,255),strength=.8,alpha=.45)
        for i in range(34):
            p=Vector((-2.0+random.uniform(-.9,.9),-1.0-random.uniform(0,1.1),random.uniform(.04,1.5)))
            mesh("shard",[(0,0,0),(random.uniform(.08,.24),0,random.uniform(-.06,.1)),(random.uniform(-.05,.1),0,random.uniform(.1,.26))],[(0,1,2)],glass,tuple(p),(random.uniform(-1,1),random.uniform(-1,1),random.uniform(-1,1)))
        cyl(.42,.8,mat("barrel",(70,86,110),.45,.6),(2.7,-1.4,.4))
        fire=[mat("f1",(255,90,20),.5,emit=(255,70,5),strength=2.2,alpha=.85),mat("f2",(255,170,40),.5,emit=(255,150,20),strength=4)]
        for i in range(30):
            a=random.uniform(0,6.3); r=random.uniform(0,.3); h=random.uniform(.25,.85)*(1.25-r*2)
            cyl(random.uniform(.05,.14),h,fire[0 if r>.14 else 1],(2.7+r*math.cos(a),-1.4+r*math.sin(a),.8+h/2),(random.uniform(-.2,.2),random.uniform(-.2,.2),0),r2=.0,n=8,bevel=0)
        for i in range(30): ball(random.uniform(.012,.03),fire[1],(2.7+random.uniform(-.6,.6),-1.4+random.uniform(-.5,.5),random.uniform(1.5,2.9)))
        l=bpy.data.lights.new("fl","POINT"); l.color=(1,.45,.12); l.energy=260; o=bpy.data.objects.new("fl",l); sc.collection.objects.link(o); o.location=(2.5,-1.9,1.5)
        ANCHORS.update({"glass":(-2.0,-1.4,.9),"walls":(.55,-.6,1.5),"fire":(2.7,-1.4,1.5)})
    elif NAME=="story":
        plate(4.0,3.0,GOLD)
        blue=mat("jacket",(34,74,190),.55); white=mat("white",(236,238,244),.6); orange=mat("beak",(255,150,30),.45); black=mat("cap",(24,26,34),.6); gold=mat("chain",(255,190,60),.25,.95); grey=mat("feather",(132,146,178),.75)
        ball(.72,blue,(-.3,0,1.05),(1,.92,1.08)); ball(.5,grey,(-.3,-.02,2.02))
        for s in (-1,1):
            ball(.17,white,(-.3+s*.2,-.43,2.12)); ball(.08,black,(-.3+s*.2,-.58,2.12)); ball(.3,blue,(-.3+s*.72,0,1.08),(.55,.8,1.35))
            cyl(.06,.4,orange,(-.3+s*.24,-.05,.22)); ball(.14,orange,(-.3+s*.24,-.2,.07),(1,1.5,.45))
        cyl(.19,.34,orange,(-.3,-.58,1.92),(math.radians(100),0,0),r2=.02)
        ball(.5,black,(-.3,.02,2.38),(1.05,1.05,.42)); box((.62,.4,.06),black,(-.3,-.42,2.36),(math.radians(-8),0,0))
        tube([(-.72,-.48,1.62),(-.3,-.72,1.12),(.12,-.48,1.62)],.035,gold); ball(.11,gold,(-.3,-.73,1.1),(1,.4,1))
        dark=mat("gear",(44,48,62),.35,.7)
        box((1.35,.16,.86),mat("board",(30,32,42),.6),(1.9,-.8,.45),(0,0,-.2))
        for i in range(6): box((.14,.18,.2),white if i%2 else black,(1.3+i*.235,-.68-i*.047,.99),(0,math.radians(30),-.2),.006)
        box((.75,.5,.5),dark,(-2.45,-.3,1.5),(0,0,.45)); cyl(.17,.4,dark,(-2.03,-.5,1.5),(math.pi/2,0,math.radians(65)),r2=.24)
        for s in (-.22,.22): cyl(.25,.12,dark,(-2.55+s,-.3+s*.45,1.98),(math.pi/2,0,.45))
        for dx,dy in ((-.5,-.3),(.5,-.2),(0,.55)): tube([(-2.45,-.3,1.25),(-2.45+dx,-.3+dy,.03)],.035,dark)
        cyl(.03,1.5,dark,(.95,.55,.75)); ball(.19,mat("mic",(190,196,212),.35,.9),(.95,.55,1.62),(1,1,1.35)); cyl(.3,.05,dark,(.95,.55,.04))
        cyl(.05,.42,mat("floppy",(240,190,60),.4,.6),(2.6,.9,.22)); ball(.24,mat("check",(70,215,160),.3,emit=(50,200,140),strength=2.5),(2.6,.9,.65))
        ANCHORS.update({"missions":(2.6,.9,.65),"cutscenes":(-2.45,-.3,1.8),"voice":(.95,.55,1.62)})

# Camera: a long lens from a three-quarter view, framed on everything that was built.
def shoot(path,W,H,az,el,samples):
    pts=[]
    for o in sc.collection.all_objects:
        if o.type in ("MESH","CURVE") and o.name!="cone" and not o.hide_render:
            pts+=[o.matrix_world@Vector(c) for c in o.bound_box]
    direction=Vector((math.cos(math.radians(el))*math.cos(math.radians(az)),math.cos(math.radians(el))*math.sin(math.radians(az)),math.sin(math.radians(el))))
    cam=bpy.data.cameras.new("c"); cam.lens=85; co=bpy.data.objects.new("c",cam); sc.collection.objects.link(co); sc.camera=co
    co.rotation_euler=direction.to_track_quat("Z","Y").to_euler(); co.location=direction*60
    sc.render.resolution_x,sc.render.resolution_y=W,H
    bpy.context.view_layer.update()
    inv=co.matrix_world.inverted()
    flat=[inv@p for p in pts]
    half_x=18/85; half_y=half_x*H/W
    # Fit the projected bounds into the frame by moving the camera along its own axes.
    dist=1.0
    def extents(d):
        xs=[p.x/(-(p.z-d)) for p in flat]; ys=[p.y/(-(p.z-d)) for p in flat]
        return min(xs),max(xs),min(ys),max(ys)
    d=0.0
    for _ in range(40):
        x0,x1,y0,y1=extents(d)
        grow=max((x1-x0)/2/half_x,(y1-y0)/2/half_y)/.96
        z=sum(p.z for p in flat)/len(flat)
        depth=d-z
        shift=Vector(((x0+x1)/2*depth,(y0+y1)/2*depth,0))
        flat=[p-shift for p in flat]
        co.location+=co.matrix_world.to_3x3()@shift
        d+=depth*(grow-1)
    co.location+=co.matrix_world.to_3x3()@Vector((0,0,d))
    bpy.context.view_layer.update()
    world=bpy.data.worlds.new("w"); sc.world=world; world.use_nodes=True
    bg=world.node_tree.nodes["Background"]; bg.inputs[0].default_value=(.16,.22,.48,1); bg.inputs[1].default_value=.85
    def sun(color,energy,rx,rz,angle):
        l=bpy.data.lights.new("s","SUN"); l.color=color; l.energy=energy; l.angle=math.radians(angle)
        o=bpy.data.objects.new("s",l); sc.collection.objects.link(o); o.rotation_euler=(math.radians(rx),0,math.radians(rz))
    sun((1,.86,.68),3.6,48,-28,12); sun((.35,.55,1),2.4,62,130,6); sun((1,.45,.25),1.0,75,-120,4)
    sc.render.engine="CYCLES"; sc.cycles.device="CPU"; sc.cycles.samples=samples
    sc.cycles.use_denoising=True; sc.cycles.max_bounces=5; sc.cycles.transparent_max_bounces=12
    sc.render.film_transparent=True; sc.view_settings.view_transform="AgX"; sc.view_settings.look="AgX - Medium High Contrast"
    sc.render.image_settings.file_format="PNG"; sc.render.image_settings.color_mode="RGBA"
    sc.render.filepath=path
    bpy.ops.render.render(write_still=True)
    return co

if MAIN:
    build()
    bpy.context.view_layer.update()
    az={"fight":-64,"cars":-58,"story":-78}.get(NAME,-60); el={"fight":17,"cars":24,"district":36,"story":20,"break":22}.get(NAME,29)
    co=shoot(os.path.join(OUT,NAME+".png"),*((520,390) if PREVIEW else (1000,750)),az,el,16 if PREVIEW else 56)
    out={}
    for k,v in ANCHORS.items():
        q=world_to_camera_view(sc,co,Vector(v)); out[k]=[round(q.x,4),round(1-q.y,4)]
    json.dump(out,open(os.path.join(OUT,NAME+".json"),"w"))
    print("ANCHORS",out)
