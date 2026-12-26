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
                if(!automatic) elapsed+=dt;
                int steps=automatic ? (benchmark?2:12) : Mathf.Min(12,(int)(elapsed/Course.Dt));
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

        void OnGUI()
        {
            if(error!=null) { GUI.Box(new Rect(15,15,640,80),error); return; }
            if(fighters.Count==0) return;
            GUI.Box(new Rect(Screen.width-245,16,226,48),$"{Names[(int)engine]}    /    {amount}    /    {fps:F0} FPS\n{Lead.Kg:F1} kg     {speed*3.6f:F1} km/h     {tick/120f:F1} s");
            if(hidden) return;
            GUILayout.BeginArea(new Rect(16,16,312,406),GUI.skin.box);
            GUILayout.Label("  K V A R T A L   /   01      +      BODY LAB    2.1");
            int choice=GUILayout.Toolbar((int)engine,Names,GUILayout.Height(30));
            if(choice!=(int)engine) Select((Engine)choice);
            GUILayout.Space(6);
            bool next=GUILayout.Toolbar(armor?1:0,new[]{"Civilian","Armored"})==1;
            if(next!=armor) {armor=next; ResetTrial(trial);}
            GUILayout.Label($"  Civilian    {civilian:F0} kg                  Armored    {armored:F0} kg");
            GUILayout.BeginHorizontal();
            civilian=Mathf.Round(GUILayout.HorizontalSlider(civilian,50,120));
            armored=Mathf.Round(GUILayout.HorizontalSlider(armored,75,150));
            GUILayout.EndHorizontal();
            GUILayout.Label($"  Niva    {selectedSpeed*3.6f:F0} km/h    ·    Apply with restart");
            selectedSpeed=GUILayout.HorizontalSlider(selectedSpeed,4,14);
            GUILayout.Space(8);
            int n=GUILayout.Toolbar(Array.IndexOf(Counts,amount),new[]{"1","10","40","80"});
            if(Counts[n]!=amount) {amount=Counts[n]; ResetTrial(trial);}
            GUILayout.Space(8);
            for(int r=0;r<3;r++)
            {
                GUILayout.BeginHorizontal();
                for(int c=0;c<3;c++)
                {
                    int i=r*3+c;
                    GUI.backgroundColor=(int)trial==i?Color.yellow:Color.white;
                    if(GUILayout.Button($"{i+1}  {Tests[i]}",GUILayout.Width(93),GUILayout.Height(32))) ResetTrial((Trial)i);
                }
                GUILayout.EndHorizontal();
            }
            GUI.backgroundColor=Color.white;
            if(GUILayout.Button("R    /    Restart",GUILayout.Height(30))) ResetTrial(trial);
            GUILayout.Label("  F1–F3   engine       Tab   panel       Esc   quit\n  Right drag   orbit       Wheel   zoom");
            GUILayout.EndArea();
        }
        void OnDestroy()
        {
            Clear(); log?.Dispose();
            Physics.simulationMode=oldMode;
        }
    }
}
