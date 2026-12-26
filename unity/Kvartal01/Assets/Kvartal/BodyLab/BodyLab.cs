using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Kvartal.BodyLab
{
    public sealed partial class BodyLab : MonoBehaviour
    {
        public GameObject niva;
        [SerializeField] Shader roomShader;
        [SerializeField] Material concrete;
        readonly List<Fighter> fighters=new();
        static readonly int[] Counts={1,10,40,80};
        static readonly string[] Names={"ARSA","Open Delirium++","Unity PhysX"};
        static readonly string[] Tests={"Floor","Stairs","Wall","Niva","Leg","Arm","Torso","Light","Heavy"};
        Engine engine;
        Trial trial;
        Camera eye;
        Font uiFont;
        Rigidbody car;
        GameObject cast;
        Vector3 focus;
        SimulationMode oldMode;
        StreamWriter log;
        int amount=1,tick;
        float civilian=75,armored=110,selectedSpeed=9,launch,speed,z,elapsed,fps,yaw=54,distance=4.3f;
        bool armor,automatic,hidden;
        string error;
        float Kg=>armor?armored:civilian;
        Fighter Lead=>fighters[0];

        void Start()
        {
            oldMode=Physics.simulationMode;
            Physics.simulationMode=SimulationMode.Script;
            QualitySettings.vSyncCount=0;
            Application.targetFrameRate=-1;
            Application.runInBackground=true;
            var args=Environment.GetCommandLineArgs();
            int key=Array.IndexOf(args,"-p21");
            automatic=key>=0;
            try
            {
                if(automatic) engine=(Engine)Enum.Parse(typeof(Engine),args[key+1]);
                string dir=automatic?Path.GetFullPath(Path.Combine(Application.dataPath,"..")):Application.persistentDataPath;
                string file=Path.Combine(dir,$"frames-{engine}-{DateTime.UtcNow:yyyyMMdd-HHmmss}.csv");
                Debug.Log("P21 frames "+file);
                log=new StreamWriter(file);
                log.WriteLine("engine,count,kg,trial,tick,frame_ms,steps");
                Scene();
                if(automatic) NextCheck(); else ResetTrial(Trial.Floor);
            }
            catch(Exception e) { Fail(e); }
        }
        void Fail(Exception e)
        {
            error=e.Message;
            Debug.LogException(e);
            if(automatic) Application.Quit(2);
        }
        void Scene()
        {
            eye=new GameObject("Orbit").AddComponent<Camera>();
            eye.fieldOfView=47;
            eye.nearClipPlane=.05f;
            eye.clearFlags=CameraClearFlags.SolidColor;
            eye.backgroundColor=new Color(.49f,.65f,.77f);
            var sun=new GameObject("Sun").AddComponent<Light>();
            sun.type=LightType.Directional;
            sun.transform.rotation=Quaternion.Euler(53,-32,0);
            sun.intensity=2.2f;
            sun.shadows=LightShadows.Soft;
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight=new Color(.62f,.65f,.7f);
            Material Paint(Color c) => new Material(roomShader){color=c};
            Material stripe=Paint(new Color(.94f,.61f,.13f)), line=Paint(new Color(.8f,.85f,.85f));
            Material wall=Paint(new Color(.24f,.37f,.42f)),step=Paint(new Color(.44f,.48f,.5f));
            void Block(Bounds b,Material m,bool solid)
            {
                var obj=GameObject.CreatePrimitive(PrimitiveType.Cube);
                obj.transform.position=b.center;
                obj.transform.localScale=b.size;
                obj.GetComponent<MeshRenderer>().sharedMaterial=m;
                obj.GetComponent<Collider>().enabled=solid;
            }
            for(int i=0;i<Course.Solid.Length;i++)
            {
                var b=Course.Solid[i];
                Block(b,i==0?concrete:i==1?wall:step,true);
                if(i>1) Block(new Bounds(new(b.center.x,b.max.y+.002f,b.min.z+.04f),new(3,.004f,.08f)),stripe,false);
            }
            for(int i=-1;i<=1;i+=2)
            {
                Block(new Bounds(new(i*1.16f,.002f,0),new(.04f,.004f,36)),line,false);
                for(int m=-14;m<=14;m++)
                    Block(new Bounds(new(i*1.3f,.002f,m),new(.24f,.004f,.05f)),stripe,false);
            }
            var root=new GameObject("Niva");
            car=root.AddComponent<Rigidbody>();
            car.isKinematic=true;
            car.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
            foreach(var b in Course.Car)
            {
                var box=root.AddComponent<BoxCollider>();
                box.center=b.center; box.size=b.size;
            }
            Instantiate(niva,root.transform,false);
        }

        void Clear()
        {
            foreach(var f in fighters) f.Dispose();
            fighters.Clear();
            if(cast) { cast.SetActive(false); Destroy(cast); }
        }
        void ResetTrial(Trial action)
        {
            Clear();
            cast=new GameObject("Fighters");
            trial=action; tick=0; speed=elapsed=0; launch=selectedSpeed;
            z=action==Trial.Car?6.5f:12;
            car.position=new Vector3(0,0,z);
            var start=trial switch {
                Trial.Stairs=>new Vector3(5,.72f,.28f),
                Trial.Wall=>new Vector3(-5,0,-.46f),
                _=>Vector3.zero
            };
            var model=Resources.Load<GameObject>("DemoCompareModels/"+(armor?"Tactical":"Civilian"));
            for(int i=0;i<amount;i++)
            {
                int col=(i-1)%10;
                var point=i==0?start:new Vector3((col<5?col-5:col-4)*1.8f,0,-4-(i-1)/10*1.8f);
                fighters.Add(new Fighter(engine,cast.transform,model,point,Kg,armor));
            }
            Physics.SyncTransforms();
            focus=start+Vector3.up;
            Debug.Log($"P21 START {engine} {trial} n={amount} kg={Lead.Kg:F2}");
            BeginMetrics();
        }
        void Simulate()
        {
            if(tick==90)
            {
                if(trial==Trial.Car) speed=launch;
                foreach(var f in fighters) f.Fire(trial);
            }
            foreach(var f in fighters) f.Drive(z,speed);
            float next=z-speed*Course.Dt;
            if(engine==Engine.PhysX)
            {
                car.MovePosition(Vector3.forward*next);
                Physics.Simulate(Course.Dt);
            }
            else car.position=Vector3.forward*next;
            float momentum=0;
            foreach(var f in fighters)
            {
                f.Step(tick,next,speed);
                momentum+=f.Transfer;
            }
            z=next;
            if(trial==Trial.Car && tick>=90)
                speed=z<=-17?0:Mathf.Clamp(launch-momentum/Course.CarKg,0,launch);
            tick++;
            if(automatic) Observe();
        }
        void Update()
        {
            if(error!=null) return;
            try
            {
                if(!automatic)
                {
                    if(Input.GetKeyDown(KeyCode.Tab)) hidden=!hidden;
                    if(Input.GetKeyDown(KeyCode.R)) ResetTrial(trial);
                    if(Input.GetKeyDown(KeyCode.Escape)) Application.Quit();
                    for(int i=0;i<3;i++) if(Input.GetKeyDown((KeyCode)((int)KeyCode.F1+i))) Select((Engine)i);
                    for(int i=0;i<9;i++) if(Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1+i))) ResetTrial((Trial)i);
                    if(Input.GetMouseButton(1)) yaw+=Input.GetAxisRaw("Mouse X")*3;
                    distance=Mathf.Clamp(distance-Input.mouseScrollDelta.y*.55f,2.4f,30);
                }
                float dt=Time.unscaledDeltaTime;
                fps=Mathf.Lerp(fps,1/Mathf.Max(.0001f,dt),.1f);
                // Limit work, never enlarge a step or advance the vehicle outside the solver.
                if(!automatic) elapsed=Mathf.Min(elapsed+dt,.1f);
                int steps=automatic ? (benchmark?2:12) : Mathf.Min(amount>=40?2:6,(int)(elapsed/Course.Dt));
                if(!automatic) elapsed-=steps*Course.Dt;
                for(int i=0;i<steps;i++) Simulate();
                foreach(var f in fighters) f.Present();
                var target=Lead.At(0)*.62f+Lead.At(2)*.38f;
                target.y=Mathf.Max(.7f,target.y);
                focus=Vector3.Lerp(focus,target,1-Mathf.Exp(-23*steps*Course.Dt));
                float zoom=amount>1?Mathf.Max(distance,17):distance;
                var aim=amount>1?new Vector3(0,1,-7):focus;
                eye.transform.position=aim+Quaternion.Euler(0,amount>1?10:yaw,0)*new Vector3(0,zoom*(amount>1?.72f:.3f),zoom);
                eye.transform.LookAt(aim+eye.transform.right*(hidden?0:-.12f*zoom));
                log.WriteLine(FormattableString.Invariant($"{engine},{amount},{Lead.Kg:F0},{trial},{tick},{dt*1000:F4},{steps}"));
                if(Time.frameCount%60==0) log.Flush();
                if(automatic)
                {
                    if(!benchmark && !armor && tick==(trial==Trial.Car?192:156))
                        ScreenCapture.CaptureScreenshot(Path.Combine(Application.dataPath,"..",$"{engine}-{trial}.png"));
                    Evaluate(dt);
                }
            }
            catch(Exception e) { Fail(e); }
        }
        void Select(Engine chosen) { engine=chosen; ResetTrial(trial); }

        GUIStyle caption, button, active;
        static readonly Color Ink = new(.055f,.085f,.115f,.96f);
        static readonly Color Amber = new(1f,.77f,.31f);
        static void Fill(Rect area,Color color)
        {
            var old=GUI.color;
            GUI.color=color;
            GUI.DrawTexture(area,Texture2D.whiteTexture);
            GUI.color=old;
        }
        void PrepareUi()
        {
            if(caption!=null) return;
            uiFont=Resources.Load<Font>("KvartalPauseFont");
            caption=new GUIStyle(GUI.skin.label) {font=uiFont,fontSize=13,alignment=TextAnchor.MiddleLeft};
            caption.normal.textColor=new Color(.91f,.94f,.98f);
            button=new GUIStyle(caption) {alignment=TextAnchor.MiddleCenter};
            button.hover.textColor=Color.white;
            button.active.textColor=Amber;
            active=new GUIStyle(button);
            active.normal.textColor=active.hover.textColor=active.active.textColor=Ink;
        }

        bool Key(Rect r,string text,bool selected=false)
        {
            bool over=r.Contains(Event.current.mousePosition);
            Fill(r,selected?Amber:over?new Color(.25f,.37f,.47f):new Color(.13f,.19f,.25f));
            return GUI.Button(r,text,selected?active:button);
        }

        void OnGUI()
        {
            PrepareUi();
            if(error!=null)
            {
                Fill(new Rect(15,15,700,60),Ink);
                GUI.Label(new Rect(24,18,680,54),error,caption);
                return;
            }
            if(fighters.Count==0) return;
            var hud=new Rect(Screen.width-262,16,246,60);
            Fill(hud,Ink);
            GUI.Label(hud,$"{Names[(int)engine]}    /    {amount}    /    {fps:F0} FPS\n{Lead.Kg:F1} kg     {speed*3.6f:F1} km/h     {tick/120f:F1} s",button);
            if(hidden) return;
            GUI.BeginGroup(new Rect(16,16,338,432));
            Fill(new Rect(0,0,338,432),Ink);
            Fill(new Rect(0,0,4,36),Amber);
            GUI.Label(new Rect(16,4,310,28),"K V A R T A L   /   01        BODY LAB    2.1",caption);
            if(Key(new Rect(14,40,70,30),Names[0],engine==Engine.ARSA)) Select(Engine.ARSA);
            if(Key(new Rect(88,40,130,30),Names[1],engine==Engine.Open)) Select(Engine.Open);
            if(Key(new Rect(222,40,102,30),Names[2],engine==Engine.PhysX)) Select(Engine.PhysX);
            if(Key(new Rect(14,82,153,28),$"Civilian   {civilian:F0} kg",!armor)) {armor=false;ResetTrial(trial);}
            if(Key(new Rect(171,82,153,28),$"Armored   {armored:F0} kg",armor)) {armor=true;ResetTrial(trial);}
            civilian=Mathf.Round(GUI.HorizontalSlider(new Rect(14,118,153,18),civilian,50,120));
            armored=Mathf.Round(GUI.HorizontalSlider(new Rect(171,118,153,18),armored,75,150));
            GUI.Label(new Rect(14,136,310,22),$"Niva   {selectedSpeed*3.6f:F0} km/h       Apply sliders with R",caption);
            selectedSpeed=GUI.HorizontalSlider(new Rect(14,164,310,18),selectedSpeed,4,14);
            GUI.Label(new Rect(14,188,78,28),"Fighters",caption);
            for(int i=0;i<4;i++)
                if(Key(new Rect(92+i*59,188,55,28),Counts[i].ToString(),Counts[i]==amount))
                { amount=Counts[i]; ResetTrial(trial); }
            for(int i=0;i<9;i++)
                if(Key(new Rect(14+i%3*105,230+i/3*34,100,30),$"{i+1}   {Tests[i]}",(int)trial==i))
                    ResetTrial((Trial)i);
            if(Key(new Rect(14,342,310,30),"R    /    Restart")) ResetTrial(trial);
            GUI.Label(new Rect(14,378,310,46),"F1-F3   engine     Tab   panel     Esc   quit\nRight drag   orbit      Wheel   zoom",caption);
            GUI.EndGroup();
        }

        void OnDestroy()
        {
            Clear(); log?.Dispose();
            Physics.simulationMode=oldMode;
        }
    }
}
