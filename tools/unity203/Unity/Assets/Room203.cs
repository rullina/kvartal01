using System;
using System.IO;
using System.Collections;
using System.Linq;
using UnityEngine;
using static SliceData;

public class Room203 : MonoBehaviour {
    public Camera eye;
    public Transform leaf;
    public CharacterController cc;
    public Font labelFont;
    public Material labelMaterial;
    SliceData data;
    ChairPush push;
    float vy, yaw, pitch;
    Vector3 horizontal;
    bool testing, open;
    string output;
    int failures;
    Vector3 Feet => Flip(cc.transform.position);
    static readonly WaitForFixedUpdate Tick=new WaitForFixedUpdate();

    public void View(Shot s) {
        Pose(eye.transform,s.pose);
        eye.fieldOfView=s.fov; eye.nearClipPlane=s.nearClip; eye.farClipPlane=s.farClip;
    }
    void DoorState(bool opened) {
        open=opened;
        Pose(leaf,opened?data.door.open:data.door.closed);
        foreach(var col in leaf.GetComponentsInChildren<BoxCollider>()) col.gameObject.layer=opened?9:0;
        Physics.SyncTransforms();
    }
    void SyncLabelAtlas(Font font) {
        if (font && font == labelFont && labelMaterial) labelMaterial.mainTexture = font.material.mainTexture;
    }

    void OnDestroy() {
        Font.textureRebuilt -= SyncLabelAtlas;
    }

    void Awake() {
        Font.textureRebuilt += SyncLabelAtlas;
        SyncLabelAtlas(labelFont);
        Time.fixedDeltaTime=1f/60;
        Physics.IgnoreLayerCollision(8,9,true);
        Physics.IgnoreLayerCollision(8,10,true);
        output=Environment.GetEnvironmentVariable("KV203_RUN");
        testing=Environment.GetCommandLineArgs().Contains("--verify203");
        if (testing) Application.runInBackground = true;
        data=Read<SliceData>("slice");
        push=cc.GetComponent<ChairPush>();
        DoorState(true);
        yaw=eye.transform.eulerAngles.y;
        pitch=Mathf.DeltaAngle(0,eye.transform.eulerAngles.x);
        if(!testing) Cursor.lockState=CursorLockMode.Locked;
    }

    void Update() {
        if(testing) return;
        if(Input.GetKeyDown(KeyCode.Escape)) Cursor.lockState=CursorLockMode.None;
        if(Input.GetMouseButtonDown(0)) Cursor.lockState=CursorLockMode.Locked;
        if(Cursor.lockState==CursorLockMode.Locked) {
            yaw+=Input.GetAxisRaw("Mouse X")*2;
            pitch=Mathf.Clamp(pitch-Input.GetAxisRaw("Mouse Y")*2,-85,85);
        }
        if(Input.GetKeyDown(KeyCode.E) && Vector3.Distance(cc.transform.position+Vector3.up,P(data.door.closed))<2
           && Mathf.Abs(Feet.z-6)>.36f) DoorState(!open);
        eye.transform.SetPositionAndRotation(cc.transform.position+Vector3.up*1.59f,Quaternion.Euler(pitch,yaw,0));
    }
    void FixedUpdate() {
        if(testing) return;
        if(Feet.y<3) ResetAt(1.5f,5);
        var v=new Vector3((Input.GetKey(KeyCode.D)?1:0)-(Input.GetKey(KeyCode.A)?1:0),0,
                          (Input.GetKey(KeyCode.W)?1:0)-(Input.GetKey(KeyCode.S)?1:0));
        Move(Quaternion.Euler(0,yaw,0)*v.normalized*3.48f,true);
    }
    void Move(Vector3 wish,bool smooth=false) {
        float dt=Time.fixedDeltaTime;
        horizontal=smooth?Vector3.Lerp(horizontal,wish,.15f):wish;
        push.touched.Clear(); push.lastHit=""; push.wish=wish;
        vy-=12.2f*dt;
        var flags=cc.Move((horizontal+Vector3.up*vy)*dt);
        if((flags & CollisionFlags.Below)!=0 && vy<0) vy=0;
        eye.transform.position=cc.transform.position+Vector3.up*1.59f;
    }
    void ResetAt(float x,float z) {
        cc.enabled=false;
        cc.transform.position=new Vector3(x,4.45f,-z);
        cc.enabled=true;
        vy=0; horizontal=Vector3.zero;
        Physics.SyncTransforms();
    }
    string RoomAt() {
        Vector3 p=Feet;
        foreach(var r in data.rooms) {
            var a=Raw(r.min); var b=Raw(r.max);
            if(p.x>=a.x && p.y>=a.y && p.z>=a.z && p.x<b.x && p.y<b.y && p.z<b.z) return r.title;
        }
        return "";
    }
    void Log(string line) {
        Debug.Log(line);
        File.AppendAllText(Path.Combine(output,"tests.txt"),line+Environment.NewLine);
    }
    void Check(bool ok,string line) {
        if(!ok) failures++;
        Log((ok?"PASS ":"FAIL ")+line);
    }
    IEnumerator Drop(float x,float z) {
        ResetAt(x,z);
        bool falling=false;
        for(int i=0;i<60;i++) {
            yield return Tick;
            Move(Vector3.zero);
            if(vy<0 && Feet.y<4.45f) falling=true;
        }
        Check(falling && cc.isGrounded && Mathf.Abs(vy)<.01f &&
            (Feet-new Vector3(x,4.35f,z)).magnitude<.02f && Mathf.Abs(eye.transform.position.y-5.94f)<.02f,
            "TS-03 60 ticks feet="+Feet.ToString("F4")+" vy="+vy+" eye="+eye.transform.position.y);
    }
    IEnumerator Traverse(float end,string room,bool moving) {
        float sign=Mathf.Sign(end-Feet.z);
        bool grounded=true;
        float drift=0, startX=Feet.x;
        horizontal=Vector3.zero;
        for(int i=0;i<240 && (end-Feet.z)*sign>(moving?.029f:.015f);i++) {
            yield return Tick;
            Move(new Vector3(0,0,-sign)*(moving?3.48f:2.4f),moving);
            drift=Mathf.Max(drift,Mathf.Abs(Feet.x-startX));
            grounded &= cc.isGrounded && Mathf.Abs(Feet.y-4.35f)<.02f;
        }
        Check(grounded && Mathf.Abs(Feet.z-end)<.031f && drift<.001f && RoomAt().StartsWith(room),
              "TS-04 goal="+end+" feet="+Feet.ToString("F4")+" max|dx|="+drift+" "+RoomAt());
    }
    IEnumerator Stop(string tag,float x,float z,Vector3 godotDirection,float plane) {
        yield return Drop(x,z);
        bool grounded=true;
        float gap=0;
        for(int i=0;i<32;i++) {
            yield return Tick;
            Move(Flip(godotDirection)*2.4f);
            gap=plane-Vector3.Dot(Feet,godotDirection);
            grounded &= cc.isGrounded && gap>=.26f;
        }
        Check(grounded && push.lastHit==tag && Mathf.Abs(gap-.29f)<=.03f,
            "TS-05 "+tag+" hit="+push.lastHit+" gap="+gap+" feet="+Feet.ToString("F4"));
    }

    IEnumerator Start() {
        if(!testing) yield break;
        Log(Application.unityVersion+" "+SystemInfo.graphicsDeviceName);
        yield return null;
        GeometryChecks();
        Capture("room_203");
        Capture("room_203_overview");
        // Separate close inspection of the wall. Keep both reference cameras intact.
        eye.transform.position=new Vector3(-5.28f,5.94f,-9.80f);
        eye.transform.LookAt(new Vector3(-7.535f,5.90f,-9.80f));
        Capture("room_203_board",false);
        push.push=false;
        yield return Drop(-5.28f,9.04f);
        yield return Drop(1.5f,5);
        Check(leaf.GetComponentInChildren<BoxCollider>().gameObject.layer==9 &&
              Physics.GetIgnoreLayerCollision(8,9) && Mathf.Abs(data.door.angle*Mathf.Rad2Deg-105)<.01f,
              "TS-04 open 105 ghost");
        yield return Traverse(6.52f,"203",false);
        yield return Traverse(5,"Коридор 2 этажа",false);
        foreach(float x in new[]{1.22f,1.5f,1.78f}) {
            yield return Drop(x,5);
            yield return Traverse(12.8f,"203",false);
            yield return Traverse(5,"Коридор 2 этажа",false);
        }
        yield return Drop(1.5f,5);
        push.push=true;
        yield return Traverse(7.2f,"203",true);
        yield return Traverse(5,"Коридор 2 этажа",true);
        Check(GetComponentsInChildren<Rigidbody>().All(c=>c.isKinematic),"TS-04 no chair displaced");
        push.push=false;
        DoorState(false);
        yield return Stop("Door",1.5f,6.52f,Vector3.back,-6.025f);
        yield return Stop("North",-2,6.49f,Vector3.back,-6.08f);
        yield return Stop("West",-6.8f,9,Vector3.left,7.62f);
        yield return Stop("East",1.9f,12.85f,Vector3.right,2.82f);
        yield return Stop("South",-5.5f,12.8f,Vector3.forward,13.62f);
        eye.transform.rotation = Quaternion.LookRotation(new Vector3(-1f, -.28f, -.40f));
        Capture("room_203_curtain",false);
        yield return Stop("Desk",-5.45f,7.45f,Vector3.right,-4.76f);
        yield return Stop("Cabinet",1.8f,8.52f,Vector3.right,2.325f);
        Log("Failures: "+failures);
        Application.Quit(failures==0?0:2);
    }

    void GeometryChecks() {
        var boxes=GetComponentsInChildren<BoxCollider>();
        var meshes=GetComponentsInChildren<MeshFilter>();
        Check(!GameObject.Find("SchoolShell") && meshes.Length==data.draws.Length && boxes.Length==data.boxes.Length,
              "TS-01 objects, no SchoolShell");
        foreach(var tag in new[]{"North","South","West","East","Slab","Ceiling","Floor"}) {
            var visible=meshes.Where(m=>m.name==tag).Select(m=>m.GetComponent<Renderer>().bounds).ToArray();
            Bounds bound=visible.First();
            foreach(var b in visible) bound.Encapsulate(b);
            bool ok=true;
            if(tag!="Floor") {
                var solids=boxes.Where(b=>b.name==tag).Select(b=>b.bounds).ToArray();
                var solid=solids.First();
                foreach(var b in solids) solid.Encapsulate(b);
                ok=(solid.center-bound.center).magnitude<.003f && (solid.size-bound.size).magnitude<.003f;
            }
            Vector3 c=Flip(bound.center), s=bound.size;
            if(tag=="Floor") ok &= (c-new Vector3(-2.4f,4.354f,9.81f)).magnitude<.002f &&
                (s-new Vector3(10.6f,0,7.62f)).magnitude<.002f;
            else if(tag=="Slab") ok &= Mathf.Abs(bound.max.y-4.35f)<.002f;
            else if(tag=="Ceiling") ok &= Mathf.Abs(bound.min.y-8.20f)<.002f;
            else {
                bool side=tag=="East"||tag=="West";
                ok &= Mathf.Abs(bound.min.y-4.35f)<.002f && Mathf.Abs(bound.max.y-8.2f)<.002f &&
                      Mathf.Abs((side?c.x:c.z)-(tag=="West"?-7.7f:tag=="East"?2.9f:tag=="North"?6:13.81f))<.002f &&
                      Mathf.Abs((side?s.z:s.x)-(side?7.62f:10.6f))<.002f;
            }
            Check(ok,"TS-01 "+tag+" center="+c.ToString("F3")+" size="+s.ToString("F3"));
        }
        foreach(var tag in new[]{"North","South","East","West","Floor"}) {
            var finish=meshes.First(m=>m.name==tag).GetComponent<Renderer>().sharedMaterial;
            string expected=tag=="Floor"?"linoleum_brown":"white_stucco";
            Check(finish.IsKeywordEnabled("FINISH_203") && finish.shader.isSupported &&
                finish.mainTexture && finish.mainTexture.name==expected+"_diff_1k" &&
                finish.GetTexture("_FinishNormal") && finish.GetTexture("_FinishNormal").name==expected+"_nor_gl_1k" &&
                finish.GetTexture("_FinishRough") && finish.GetTexture("_FinishRough").name==expected+"_rough_1k",
                "TS-01 finish "+tag+" "+expected);
        }
        var chairs=boxes.Where(b=>b.name=="Chair").ToArray();
        float aisle=boxes.Where(b=>b.name=="Cabinet").Min(b=>b.bounds.min.x)-chairs.Max(b=>b.bounds.max.x);
        Check(aisle>=1.2f && chairs.Max(b=>b.bounds.max.x)<=.90f,"TS-01 entry aisle="+aisle);
        var rows=meshes.Where(m=>m.name=="Desk").Select(m=>m.GetComponent<Renderer>().bounds)
            .OrderByDescending(b=>b.center.z).ToArray();
        float previous=-6.08f;
        for(int i=0;i<rows.Length;i+=5) {
            float gap=previous-rows[i].max.z;
            Check(gap>=.90f,"TS-01 row aisle="+gap);
            previous=rows[i].min.z;
        }
        Check(previous+13.62f>=.90f,"TS-01 window aisle="+(previous+13.62f));
        var board=transform.Find("Visual/BlackboardText").GetComponent<MeshRenderer>().bounds;
        Check(board.min.z>=-11.26f && board.max.z<=-8.34f && board.min.y>=5.30f && board.max.y<=6.50f,
              "TS-01 text inside board "+board);
        Check(data.holes.Length==5 && data.holes.Count(h=>h.tag=="South")==4,"TS-01 openings count");
        foreach(var h in data.holes) {
            bool door=h.tag=="North";
            var c=P(h.pos)+(door?Vector3.up*1.15f:Vector3.zero);
            bool good=Mathf.Abs(h.width-(door?1.2f:1.62f))<.002f && Mathf.Abs(h.height-(door?2.3f:1.94f))<.002f;
            good &= door?(c-new Vector3(1.5f,5.5f,-6)).magnitude<.002f:
                new[]{-6.17f,-3.53f,-.89f,1.75f}.Any(x=>(new Vector3(x,6.12f,-13.81f)-c).magnitude<.002f);
            var inner=new Bounds(c,new Vector3(h.width-.004f,h.height-.004f,.05f));
            foreach(var bounds in new[]{
                boxes.Where(b=>b.name==h.tag).Select(b=>b.bounds).ToArray(),
                meshes.Where(m=>m.name==h.tag).Select(m=>m.GetComponent<Renderer>().bounds).ToArray()}) {
                good &= !bounds.Any(b=>b.Intersects(inner));
                foreach(var dir in new[]{Vector3.left,Vector3.right,Vector3.up,Vector3.down}) {
                    if(door && dir==Vector3.down) continue;
                    var edge=c+dir*((dir.x==0?h.height:h.width)/2+.005f);
                    good &= bounds.Any(b=>b.Contains(edge));
                }
            }
            Check(good,"TS-01 opening "+Flip(c)+" "+h.width+" x "+h.height);
        }
        var panels=meshes.Where(m=>m.name=="Poster" && m.sharedMesh.vertexCount==4).ToArray();
        foreach(var panel in panels) {
            var vertices=panel.sharedMesh.vertices;
            var uv=panel.sharedMesh.uv;
            bool upright=true;
            for(int i=0;i<vertices.Length;i++)
                upright &= (vertices[i].x>0)==(uv[i].x>.5f) && (vertices[i].y>0)==(uv[i].y>.5f);
            Check(upright,"TS-01 poster UV "+panel.transform.position);
        }
        Check(panels.Length==5,"TS-01 poster panels");
        var posters=meshes.Where(m=>m.name=="Poster").Select(m=>m.GetComponent<Renderer>().sharedMaterial.mainTexture)
            .Where(t=>t && t.width>4 && t.height>4).Select(t=>t.name).OrderBy(n=>n,StringComparer.Ordinal).ToArray();
        Check(posters.SequenceEqual(new[]{"banner.png","banner.png","map.png","portrait.png","portrait.png"}) &&
              meshes.Count(m=>m.name=="Desk")==15 && meshes.Count(m=>m.name=="Chair")==28,
              "TS-01 posters="+string.Join(",",posters)+" desks="+meshes.Count(m=>m.name=="Desk")+
              " chairs="+meshes.Count(m=>m.name=="Chair"));
    }
    void Capture(string id,bool reference=true) {
        Shot s=reference?Read<Shot>(id):null;
        if(reference) View(s);
        var rt=RenderTexture.GetTemporary(1024,576,24,RenderTextureFormat.ARGB32);
        var previous=RenderTexture.active;
        var tex=new Texture2D(1024,576,TextureFormat.RGB24,false);
        try {
            eye.targetTexture=rt; eye.aspect=16f/9; eye.Render();
            RenderTexture.active=rt;
            tex.ReadPixels(new Rect(0,0,1024,576),0,0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(output,id+".png"),tex.EncodeToPNG());
            var pixels=tex.GetPixels32();
            Check(pixels.Max(p=>(int)p.r)-pixels.Min(p=>(int)p.r)>40 && pixels.Count(p=>p.r!=p.g)>5000,
                "TS-02 "+id+" nonblank");
            if(!reference) return;
            var panels=GetComponentsInChildren<MeshFilter>().Where(m=>m.name=="Poster" && m.sharedMesh.vertexCount==4);
            foreach(var target in s.targets) {
                var point=P(target.point);
                var actual=Mathf.Abs(point.x-1.5f)<.001f ? P(data.door.closed) :
                    panels.OrderBy(m=>(m.transform.position-point).sqrMagnitude).First().transform.position;
                Check((actual-point).magnitude<.001f,"TS-02 landmark "+actual);
                Vector3 uv=eye.WorldToViewportPoint(actual);
                var xy=new Vector2(uv.x*1024,(1-uv.y)*576);
                var expected=new Vector2(target.pixel[0],target.pixel[1]);
                Check((uv.z<0)==target.behind && (uv.z<0 || Vector2.Distance(xy,expected)<1),
                    "TS-02 "+id+" "+Raw(target.point)+" pixel="+xy+" expected="+expected);
            }
        } finally {
            eye.targetTexture=null; RenderTexture.active=previous;
            RenderTexture.ReleaseTemporary(rt); Destroy(tex);
        }
    }
}
