"""Renders one small 3D model per Atlas task, the pieces each phase scene splits into.

  pip install bpy==5.3.1 pillow
  python docs/map/icons.py [TASK_ID ...]

No arguments renders every task. Writes trimmed media/icons/TASK_ID.webp. Same models and credits as scenes.py.
"""
import bpy,sys,os,math,random
from mathutils import Vector
from PIL import Image
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from scenes import (mat,mesh,box,cyl,ball,tube,spring,pistol,niva,person,block,tree,shoot,sc,
                    GOLD,BLUE,ORANGE,OUT)
ICONS=os.path.join(os.path.dirname(os.path.abspath(__file__)),"media","icons")

def steel(): return mat("isteel",(196,202,218),.28,.9)
def dark(): return mat("idark",(46,52,74),.42,.5)
def white(): return mat("iwhite",(238,240,248),.55)
def red(): return mat("ired",(232,62,48),.38,.2)
def gold(): return mat("igold",(255,188,56),.28,.85)
def green(): return mat("igreen",(64,214,150),.35,emit=(40,190,125),strength=1.2)
def blue(): return mat("iblue",(60,118,240),.42,.2)
def orange(): return mat("iorange",(240,120,40),.45)
def rubber(): return mat("irubber",(30,32,40),.75)
def glow(name,c,s=3): return mat(name,c,.4,emit=c,strength=s)

def base(ring,r=1.45):
    cyl(r,.2,mat("ibase",(54,64,108),.55),(0,0,-.1),bevel=.05,n=56)
    tube([(r*math.cos(i*math.pi/32),r*math.sin(i*math.pi/32),-.2) for i in range(65)],.045,glow("iring%d%d%d"%ring,ring,2.4))

def circle(c,r,axis,n=48):
    """Ring points in the plane facing `axis` ('x', 'y' or 'z')."""
    out=[]
    for i in range(n+1):
        a=i*2*math.pi/n; u,v=r*math.cos(a),r*math.sin(a)
        out.append({"x":(c[0],c[1]+u,c[2]+v),"y":(c[0]+u,c[1],c[2]+v),"z":(c[0]+u,c[1]+v,c[2])}[axis])
    return out
def wheel(c,r=.42,axis="y"):
    tube(circle(c,r*.74,axis),r*.27,rubber())
    rot={"x":(0,math.pi/2,0),"y":(math.pi/2,0,0),"z":(0,0,0)}[axis]
    cyl(r*.55,r*.3,steel(),c,rot); cyl(r*.18,r*.42,dark(),c,rot)
def arrow(a,b,m,r=.06):
    a,b=Vector(a),Vector(b); d=(b-a).normalized()
    tube([tuple(a),tuple(b-d*.22)],r,m)
    cyl(r*2.8,.3,m,tuple(b-d*.14),d.to_track_quat("Z","Y").to_euler(),n=20,r2=.0,bevel=0)
def check(c,s,m,r=.09):
    x,y,z=c; tube([(x-.35*s,y,z),(x-.08*s,y,z-.28*s),(x+.42*s,y,z+.3*s)],r*s,m)
def heart(c,s,m):
    x,y,z=c
    for dx in (-.2,.2): ball(.27*s,m,(x+dx*s,y,z))
    cyl(.001,.55*s,m,(x,y,z-.33*s),r2=.44*s,bevel=0,n=32)
def smoke(c,n=7):
    for i in range(n): ball(.13+i*.035,mat("ismoke",(150,156,176),.9),(c[0]+random.uniform(-.14,.14)+i*.05,c[1],c[2]+i*.22))
def flames(x,y,z,n=26):
    for i in range(n):
        a=random.uniform(0,6.3); r=random.uniform(0,.34); h=random.uniform(.35,1.1)*(1.2-r*1.8)
        cyl(random.uniform(.08,.17),h,glow("if1",(255,90,20),2.4) if r>.15 else glow("if2",(255,178,45),4),
            (x+r*math.cos(a),y+r*math.sin(a),z+h/2),(random.uniform(-.2,.2),random.uniform(-.2,.2),0),r2=.0,n=8,bevel=0)
def bricks(hole=None,cols=6,rows=7):
    shades=[mat("ibr%d"%i,c,.85) for i,c in enumerate([(190,90,62),(210,112,74),(166,78,58)])]
    for r in range(rows):
        for c in range(cols):
            x=-1.15+c*.43+(.2 if r%2 else 0); z=.11+r*.21
            if hole and (x-hole[0])**2+((z-hole[1])*1.2)**2<hole[2]**2: continue
            box((.4,.24,.18),random.choice(shades),(x,.1,z),bevel=.02)
def folded_map():
    for i,(dx,tilt) in enumerate(((-.78,.32),(0,-.32),(.78,.32))):
        box((.8,1.6,.07),mat("imap%d"%(i%2),(236,226,196) if i%2==0 else (214,202,170),.8),(dx,0,.22),(0,tilt,0))
    tube([(-1.1,-.5,.4),(-.6,-.1,.27),(-.15,-.35,.27),(.2,.25,.34),(.75,.1,.27),(1.05,.5,.38)],.045,red())
    for x,y in ((-.8,.4),(.55,-.45)): box((.36,.3,.05),mat("ipark",(104,170,104),.8),(x,y,.29),bevel=.01)
def pin(c,s,m):
    x,y,z=c; ball(.3*s,m,(x,y,z)); cyl(.001,.55*s,m,(x,y,z-.4*s),r2=.23*s,bevel=0); ball(.11*s,white(),(x,y-.25*s,z+.03*s))
def figure(folder,loc,turn,pose="stand",tilt=0,size=1.25):
    return person(folder,loc,math.radians(turn),pose,math.radians(tilt),size=size)

def p01():  # signpost: the new roadmap
    cyl(.09,2.2,dark(),(0,0,1.1))
    for z,d,m in ((2.0,1,gold()),(1.55,-1,blue()),(1.1,1,green())):
        x=d*.55
        box((1.0,.1,.32),m,(x,-.06,z)); mesh("tip",[(x+d*.5,-.11,z-.16),(x+d*.8,-.11,z),(x+d*.5,-.11,z+.16),(x+d*.5,-.01,z-.16),(x+d*.8,-.01,z),(x+d*.5,-.01,z+.16)],
            [(0,1,2),(3,5,4),(0,3,4,1),(1,4,5,2),(2,5,3,0)],m)
def p02():  # branches merging: open pull requests
    tube([(-1.1,0,.45),(1.1,0,.45)],.1,steel()); tube([(-.8,0,.45),(-.3,0,1.3),(.35,0,1.3),(.8,0,.45)],.1,blue())
    for p,m in (((-1.1,0,.45),steel()),((-.8,0,.45),gold()),((-.02,0,1.3),blue()),((.8,0,.45),green()),((1.1,0,.45),steel())): ball(.23,m,p)
    check((.75,0,1.45),1.1,green())
def p03():  # camera and eye height
    for dx,dy in ((-.45,-.3),(.45,-.2),(0,.5)): tube([(-.45,0,1.0),(-.45+dx,dy,.03)],.05,dark())
    box((.85,.5,.55),dark(),(-.45,0,1.3)); cyl(.2,.45,steel(),(.12,0,1.3),(0,math.pi/2,0),r2=.27)
    box((.18,.12,2.1),gold(),(.95,.1,1.05))
    for i in range(10): box((.16 if i%3==0 else .1,.02,.035),dark(),(.91,.03,.18+i*.2),bevel=0)
    arrow((.95,-.25,1.3),(.4,-.25,1.3),red(),.035)
def p04():  # safe: keep the model kit
    box((1.7,1.2,1.7),mat("isafe",(78,96,150),.4,.6),(0,0,.95),bevel=.12)
    box((1.35,.08,1.35),steel(),(0,-.62,.95))
    cyl(.3,.14,dark(),(-.2,-.72,1.05),(math.pi/2,0,0)); tube(circle((-.2,-.8,1.05),.2,"y"),.03,gold())
    box((.12,.12,.6),gold(),(.4,-.72,.95))
    for x in (-.55,.55): cyl(.14,.16,dark(),(x,0,.08))
def p11():  # one game: a monitor showing the district
    box((2.2,.14,1.35),dark(),(0,.45,1.25),bevel=.07); box((2.0,.03,1.15),glow("iscreen",(70,140,255),1.1),(0,.36,1.25))
    cyl(.09,.5,steel(),(0,.5,.3)); box((.8,.45,.07),steel(),(0,.45,.05))
    for x,h,m in ((-.65,.55,white()),(-.2,.8,orange()),(.28,.42,white()),(.7,.66,gold())): box((.34,.05,h),m,(x,.33,.72+h/2))
    box((.55,.32,.18),red(),(.2,-.55,.14))
def p12():  # lab flask leaving
    glass=mat("iglass",(190,230,255),.08,alpha=.38)
    cyl(.75,1.0,glass,(-.35,0,.55),r2=.2,bevel=0); cyl(.2,.55,glass,(-.35,0,1.3),bevel=0); tube(circle((-.35,0,1.58),.22,"z"),.035,white())
    cyl(.66,.38,green(),(-.35,0,.24),r2=.5,bevel=0)
    for p,r in (((-.45,-.1,.62),.09),((-.2,0,.85),.07),((-.4,0,1.15),.05)): ball(r,green(),p)
    arrow((.25,0,1.25),(1.3,0,1.25),gold(),.09)
def p13():  # walk, drive, camera pulled apart
    wheel((0,0,.55),.55)
    box((.62,.35,.26),orange(),(-1.0,0,.18),bevel=.1); box((.32,.34,.55),orange(),(-1.14,0,.52),bevel=.1)
    box((.55,.38,.38),blue(),(1.0,0,.75)); cyl(.14,.24,steel(),(1.0,-.28,.75),(math.pi/2,0,0)); cyl(.04,.55,dark(),(1.0,0,.3))
    for x in (-.52,.52): box((.06,.06,1.2),glow("isplit",GOLD,2),(x,0,.6),(0,.18,0))
def p14():  # player with movement arrows
    figure("Male_Adult_07",(0,0,.02),10,size=1.25)
    for dx,dy in ((1,0),(-1,0),(0,1),(0,-1)): arrow((dx*.55,dy*.55,.1),(dx*1.3,dy*1.3,.1),gold(),.08)
def p15():  # one scale
    figure("Male_Adult_10",(-.45,0,.02),25,size=1.25)
    box((.3,.12,2.3),gold(),(.7,0,1.15))
    for i in range(11): box((.26 if i%5==0 else .16,.02,.035),dark(),(.64,-.07,.15+i*.2),bevel=0)
    tube([(-.45,0,2.3),(.55,0,2.3)],.03,glow("iscale",GOLD,3))
def p16():  # car followed by the camera
    niva((.35,0,.02),math.radians(180),.52)
    box((.5,.36,.34),blue(),(-1.15,0,1.45)); cyl(.13,.24,steel(),(-.82,0,1.42),(0,math.pi/2,0),r2=.17)
    tube([(-.8,0,1.3),(-.3,0,1.05),(.0,0,.75)],.025,glow("ilook",BLUE,4))
def p17():  # weapons
    pistol((0,0,1.05),math.radians(8),5.0,math.radians(-12))
    for i,x in enumerate((-.6,-.2,.2)): cyl(.1,.5,gold(),(x+.3,-.75,.27)); cyl(.1,.2,mat("itip",(190,110,60),.35,.8),(x+.3,-.75,.61),r2=.02)
def p18():  # sliders and frame graph
    box((1.5,.12,1.6),dark(),(-.45,0,1.0),bevel=.08)
    for i,k in enumerate((.25,.7,.45)):
        z=1.5-i*.46
        box((1.1,.04,.07),white(),(-.45,-.09,z),bevel=.02); ball(.14,gold() if i!=1 else green(),(-.95+k*1.1,-.12,z))
    for i,h in enumerate((.5,.85,.62,1.1)): box((.19,.19,h),blue() if i<3 else red(),(.62+i*.25,0,h/2))
def gear(c,r,m):
    x,y,z=c
    cyl(r,.28,m,c,(math.pi/2,0,0))
    for i in range(10):
        a=i*math.pi/5; box((r*.34,.28,r*.34),m,(x+r*1.08*math.cos(a),y,z+r*1.08*math.sin(a)),(0,-a,0),bevel=.03)
    cyl(r*.36,.34,dark(),c,(math.pi/2,0,0))
def p19():  # pause and settings
    gear((.55,0,.85),.55,steel())
    for x in (-.95,-.5): box((.28,.28,1.25),gold(),(x,0,.8),bevel=.07)
def p21():  # physics test: a body meeting stairs
    for i in range(4): box((.5,1.2,.22*(i+1)),mat("istair",(150,160,196),.7),(-.2+i*.45,0,.11*(i+1)))
    figure("Male_Adult_07",(.65,-.1,1.25),-90,"hit",-48,size=1.05)
    arrow((-1.25,0,1.45),(-.25,0,1.2),red(),.07)
def p22():  # walking the map
    pts=[(-1.1,-.55,.1),(-.45,-.1,.1),(.1,-.55,.1),(.55,.15,.1),(.95,.65,.1)]
    tube(pts,.05,glow("ipath",BLUE,3))
    for p in pts[:-1]: cyl(.15,.12,white(),p)
    pin((.95,.65,1.0),1.1,green())
    box((.6,.5,.7),mat("iobst",(130,138,176),.8),(-.55,.6,.35))
    for x,y in ((-.95,-.15),(-.7,-.55)): ball(.12,orange(),(x,y,.08),(1.5,1,.4))
def p23():  # eye: senses and decisions
    ball(.72,white(),(0,0,1.0)); ball(.36,blue(),(0,-.52,1.0)); ball(.17,rubber(),(0,-.82,1.0)); ball(.06,white(),(.1,-.95,1.1))
    tube([(-.95,-.1,1.05),(-.5,-.2,1.75),(.1,-.2,1.92),(.75,-.1,1.55)],.09,dark())
    box((.14,.14,.45),gold(),(1.15,0,1.65)); ball(.11,gold(),(1.15,0,1.2))
def p24():  # crosshair and health
    for r in (.75,.34): tube(circle((-.3,0,1.05),r,"y"),.06,red())
    for a,b in (((-1.3,0,1.05),(-.75,0,1.05)),((.15,0,1.05),(.7,0,1.05)),((-.3,0,2.05),(-.3,0,1.6)),((-.3,0,.5),(-.3,0,.05))): tube([a,b],.06,red())
    heart((.85,-.4,.75),1.0,glow("iheart",(255,70,110),1.4))
def p25():  # losing balance
    figure("Male_Adult_10",(0,0,.05),-70,"hit",-26,size=1.3)
    for r,s in ((.95,0),(1.2,.15)): tube([(r*math.cos(math.radians(t)),-.3,.5+r*math.sin(math.radians(t))+s) for t in range(105,170,8)],.035,glow("ibal",GOLD,3))
def p26():  # squad and civilians
    figure("Police_Male_02",(-.75,.2,.02),12,size=1.05)
    figure("Police_Male_01",(0,.35,.02),0,size=1.05)
    figure("Male_Adult_07",(.8,-.3,.02),-25,size=.98)
def p31():  # chassis on springs
    for y in (-.45,.45): box((2.1,.12,.14),steel(),(0,y,.72))
    for x in (-.8,0,.8): box((.12,1.0,.1),steel(),(x,0,.72))
    for x in (-.85,.85):
        for y in (-.75,.75):
            wheel((x,y,.4),.4); spring((x,y*.66,.75),.55,.13,red(),5,.035)
    box((.55,.5,.35),orange(),(.55,0,.98))
def p32():  # steering wheel
    tube(circle((0,0,1.05),.92,"y"),.13,rubber()); cyl(.24,.2,orange(),(0,0,1.05),(math.pi/2,0,0))
    for a in (90,210,330):
        a=math.radians(a); tube([(0,0,1.05),(.9*math.cos(a),0,1.05+.9*math.sin(a))],.075,steel())
    for s in (-1,1): arrow((s*.55,-.2,2.2),(s*1.3,-.2,1.6),gold(),.06)
def p33():  # engine smoking
    box((1.35,.85,.75),steel(),(0,0,.5),bevel=.09)
    for x in (-.42,0,.42): cyl(.18,.42,dark(),(x,0,1.05)); cyl(.12,.12,red(),(x,0,1.3))
    cyl(.3,.15,dark(),(.77,0,.5),(0,math.pi/2,0))
    smoke((-.45,0,1.45),6)
def p34():  # shot car door
    paint=mat("ipaint",(236,104,34),.38,.3)
    box((1.75,.2,.95),paint,(0,0,.6),bevel=.09)
    tube([(-.82,0,1.05),(-.68,0,1.8),(.45,0,1.8),(.82,0,1.05)],.09,paint)
    box((.3,.06,.07),steel(),(.55,-.13,.85))
    for x,z in ((-.45,.75),(-.1,.45),(.25,.72)):
        cyl(.1,.04,rubber(),(x,-.11,z),(math.pi/2,0,0)); tube(circle((x,-.125,z),.13,"y",20),.022,steel())
    cyl(.09,.35,gold(),(-1.0,-.55,1.25),(0,math.radians(68),0),r2=.02); tube([(-1.5,-.6,1.45),(-1.15,-.57,1.31)],.03,glow("itr",(255,200,90),5))
def p35():  # a second car: van
    paint=mat("ivan",(60,150,225),.35,.3)
    box((2.1,1.0,.85),paint,(0,0,.82),bevel=.16); box((.62,.96,.35),paint,(.55,0,1.38),bevel=.12)
    glass=mat("iwin",(40,56,96),.08,.4)
    for x,w in ((-.6,.5),(0,.5),(.62,.42)): box((w,.04,.34),glass,(x,-.5,1.05))
    for x in (-.65,.68):
        for y in (-.5,.5): wheel((x,y,.36),.36)
    ball(.09,glow("ihead",(255,220,150),8),(1.07,-.32,.72))
def p41():  # stand-in blocks
    for x,y,w,h in ((-.65,.35,.7,1.5),(.3,.5,.75,.9),(.7,-.4,.65,1.25),(-.35,-.55,.9,.55)):
        box((w,w*.8,h),mat("igrey",(190,194,212),.75),(x,y,h/2),bevel=.04)
def p42():  # near detailed, far flat
    for i in range(3):
        for j in range(3):
            x,y=-.72+i*.72,-.72+j*.72; near=i+j<=1
            box((.66,.66,.1),mat("itile%d"%near,(96,170,120) if near else (92,104,150),.8),(x,y,.05))
            if near: block(x,y,.4,.36,4 if i==0 and j==0 else 3,(200,150,120),.5,.24,.18,.1)
            elif i+j==2: box((.34,.3,.3),mat("ilow",(150,160,196),.8),(x,y,.25))
    arrow((.0,-1.25,.35),(1.25,.0,.35),glow("istream",GOLD,2),.06)
def p43():
    folded_map(); pin((.15,0,1.35),1.35,red())
def p44():  # sun, cloud, moon
    ball(.5,glow("isun",(255,190,60),3),(-.5,.25,1.45))
    for i in range(8):
        a=i*math.pi/4; tube([(-.5+.68*math.cos(a),.25,1.45+.68*math.sin(a)),(-.5+.92*math.cos(a),.25,1.45+.92*math.sin(a))],.045,glow("isun",(255,190,60),3))
    for x,z,r in ((-.2,.75,.34),(.2,.9,.46),(.62,.75,.33)): ball(r,white(),(x,-.25,z))
    ball(.3,mat("imoon",(214,222,255),.6,emit=(150,170,255),strength=.8),(1.0,.3,1.65))
    for x in (-.1,.25,.6): tube([(x,-.3,.42),(x-.12,-.3,.14)],.04,blue())
def p45():
    niva((.45,.25,.02),math.radians(165),.5,False); figure("Male_Adult_07",(-.95,-.45,.02),20,size=1.05)
def p51():  # broken glass
    for x,z,w,h in ((0,1.85,1.7,.14),(0,.2,1.7,.14),(-.8,1.02,.14,1.55),(.8,1.02,.14,1.55)): box((w,.18,h),white(),(x,0,z))
    glass=mat("ig2",(150,210,255),.05,emit=(110,180,255),strength=1.0,alpha=.5)
    for tri in (((-.72,0,.28),(-.72,0,1.1),(-.15,0,.28)),((-.72,0,1.75),(-.1,0,1.75),(-.72,0,1.3)),((.72,0,1.75),(.72,0,.95),(.3,0,1.75)),((.72,0,.28),(.2,0,.28),(.72,0,.7))):
        mesh("pane",list(tri),[(0,1,2)],glass)
    for i in range(12):
        mesh("shard",[(0,0,0),(random.uniform(.14,.3),0,random.uniform(-.06,.1)),(random.uniform(-.05,.12),0,random.uniform(.14,.3))],[(0,1,2)],glass,
             (random.uniform(-.9,.8),random.uniform(-1.0,-.35),random.uniform(.05,1.2)),(random.uniform(-1,1),random.uniform(-1,1),random.uniform(-1,1)))
def p52():
    bricks((0,.85,.55))
    for i in range(9):
        box((.3,.2,.16),mat("ibr1",(210,112,74),.85),(random.uniform(-.8,.8),random.uniform(-1.0,-.35),random.uniform(.08,.45)),
            (random.uniform(-1,1),random.uniform(-1,1),random.uniform(-1,1)))
def p53():
    cyl(.5,.85,mat("ibarrel",(84,104,140),.4,.6),(0,0,.45)); flames(0,0,.85); smoke((.1,0,2.0),4)
def p61():  # flag and save disk
    cyl(.05,2.1,steel(),(-.85,0,1.05))
    mesh("flag",[(-.8,0,2.1),(.15,0,1.82),(-.8,0,1.45)],[(0,1,2)],glow("iflag",(64,214,150),.9))
    box((.95,.14,.95),blue(),(.55,-.2,.55),bevel=.05); box((.55,.02,.34),steel(),(.55,-.28,.84)); box((.68,.02,.4),white(),(.55,-.28,.32))
def p62():  # clapperboard
    box((1.8,.18,1.1),mat("iboard",(34,36,48),.55),(0,0,.62))
    for z,t in ((1.3,0),(1.62,.28)):
        cx=0 if not t else .02
        for i in range(6): box((.3,.2,.22),white() if i%2 else rubber(),(cx-.75+i*.3,0,z+(i*.3)*math.tan(t)*.0+(i-0)*math.sin(t)*.3*(1 if t else 0)),(0,-t,0),.01)
    for z in (.85,.55,.3): box((1.45,.02,.04),white(),(0,-.11,z),bevel=0)
def p63():  # the first mission marker
    for r,m in ((1.05,red()),(.72,white()),(.4,red())): tube(circle((0,0,.06),r,"z"),.08,m)
    box((.36,.36,1.0),glow("imark",(255,188,56),1.6),(0,0,1.5),bevel=.13); ball(.22,glow("imark",(255,188,56),1.6),(0,0,.6))

# Ring colour follows the phase, as on the big scenes.
RINGS={"0":GOLD,"1":BLUE,"2":(255,86,70),"3":ORANGE,"4":BLUE,"5":(255,120,50),"6":GOLD}
MODELS={"P%s.%s"%(n[1],n[2:]):f for n,f in list(globals().items()) if n[0]=="p" and n[1:].isdigit()}

def render(task):
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    random.seed(int(task[1])*100+int(task[3:]))
    base(RINGS[task[1]]); MODELS[task](); bpy.context.view_layer.update()
    png=os.path.join(OUT,"icon-"+task+".png")
    shoot(png,300,240,-68,24,24)
    image=Image.open(png).convert("RGBA")
    image=image.crop(image.getchannel("A").point(lambda a:255 if a>8 else 0).getbbox())
    image.save(os.path.join(ICONS,task+".webp"),quality=86,method=6)

os.makedirs(ICONS,exist_ok=True)
for task in sys.argv[1:] or sorted(MODELS): render(task)
