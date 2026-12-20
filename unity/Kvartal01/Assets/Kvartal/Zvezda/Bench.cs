using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Kvartal.Contracts;
using Kvartal.DemoPistol;
using Kvartal.DemoAudio;
using Kvartal.Core.Ballistics;
using Kvartal.Vehicles.Pilot;

namespace Kvartal.I13
{
    public partial class Bench:MonoBehaviour
    {
        static bool Arg(string s)=>Array.IndexOf(Environment.GetCommandLineArgs(),s)>=0;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        public static void Boot(){
            if(!Arg("-kvI13"))return;
            var scene=SceneManager.GetActiveScene();
            var roots=scene.GetRootGameObjects();
            var bench=new GameObject("I-13").AddComponent<Bench>();
            try {
#if !I13_PORTABLE
                bench.carTemplate=FindFirstObjectByType<NivaPilotCar>();
                bench.gunTemplate=FindFirstObjectByType<D1View>().artPrefab;
#endif
                foreach(var obj in roots)obj.SetActive(false);
                bench.Setup();
            }catch(Exception e){bench.Fail(e);}
        }
        public static Material Paint(Color color){
            var mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor",color);mat.SetFloat("_Smoothness",.19f);return mat;
        }
        public static GameObject Block(Transform parent,Vector3 at,Vector3 size,Color color,bool solid=false){
            var obj=GameObject.CreatePrimitive(PrimitiveType.Cube);obj.transform.SetParent(parent,false);
            obj.transform.localPosition=at;obj.transform.localScale=size;
            obj.GetComponent<Renderer>().sharedMaterial=Paint(color);
            obj.GetComponent<Collider>().enabled=solid;obj.layer=8;return obj;
        }
        Camera view;
        Transform player,glove,guardHand;
        CharacterController walker;
        NivaPilotCar carTemplate,car;
        GameObject gunTemplate,cover;
        Transform mannequin;
        D1Session gun;
        Officer rig;
        NativeBody body;
        bool sdk,auto,side,paused,slow,replay,menu;
        string error;
        int scene,frame,trial,pair=1,seed;
        float yaw,pitch;
        Vector3 origin;
        const float dt=NativeBody.Dt;
        static readonly string[] Titles={"Поединок","ПМ на ходу","Нива"};
        static readonly string[] Cases={"clean","step","guard","counter","torso","arm","leg","series","miss","wall","direct80","edge80","direct30","pass"};
        static readonly Color blue=new Color(.065f,.18f,.32f),amber=new Color(.99f,.54f,.12f);
        struct Cmd {
            public Vector2 move,look;
            public bool fire,hold,reload;
        }
        readonly List<Cmd> tape=new List<Cmd>();
        Cmd pending;
        float debt;
        void Setup(){
            CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
            Physics.simulationMode=SimulationMode.Script;
            Physics.gravity=new Vector3(0,-9.81f,0);Time.fixedDeltaTime=dt;
            Application.runInBackground=true;
            view=new GameObject("Глаза").AddComponent<Camera>();
            view.gameObject.AddComponent<AudioListener>();view.tag="MainCamera";
            view.nearClipPlane=.035f;view.farClipPlane=320;view.clearFlags=CameraClearFlags.SolidColor;
            view.backgroundColor=new Color(.55f,.7f,.81f);
            var sun=new GameObject("День").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=2.2f;
            sun.transform.rotation=Quaternion.Euler(48,32,0);sun.shadows=LightShadows.Soft;
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;RenderSettings.ambientLight=new Color(.64f,.65f,.66f);
            RenderSettings.fog=false;
            player=new GameObject("Игрок").transform;player.gameObject.layer=11;
            walker=player.gameObject.AddComponent<CharacterController>();walker.radius=.3f;walker.height=1.8f;walker.center=Vector3.up*.9f;walker.minMoveDistance=0;
            glove=Hand();guardHand=Hand();
#if I13_PORTABLE
            mannequin=LocalArt.Officer();gunTemplate=LocalArt.Gun();carTemplate=LocalArt.Car();
            CombatAudio.Install(gameObject.AddComponent<DemoAudioRig>(),ScriptableObject.CreateInstance<CombatAudioProfile>());
#else
            mannequin=new GameObject("D2").transform;
            var skin=Kvartal.DemoReactions.SwatRig.Create(mannequin);
            skin.enabled=false;skin.BindPose();skin.Rifle.gameObject.SetActive(false);
            CombatAudio.Install(gameObject.AddComponent<DemoAudioRig>());
#endif
            mannequin.gameObject.SetActive(false);
            BuildStreet();
            auto=Arg("-pairs");menu=!auto;side=auto;
            if(Arg("-probe")){Probe();Application.Quit();return;}
            if(auto){PrepareOutput();NextTrial(0);}else ResetRun(false);
        }
        Transform Hand(){
            var obj=GameObject.CreatePrimitive(PrimitiveType.Sphere);
            obj.GetComponent<Collider>().enabled=false;obj.GetComponent<Renderer>().sharedMaterial=Paint(blue);
            obj.transform.SetParent(view.transform,false);obj.transform.localScale=new Vector3(.128f,.152f,.2f);return obj.transform;
        }
        void BuildStreet(){
            Block(transform,new Vector3(0,-.1f,-60),new Vector3(44,.2f,340),new Color(.245f,.26f,.275f),true);
            for(int j=-1;j<=1;j+=2){
                Block(transform,new Vector3(5*j,.045f,-60),new Vector3(.24f,.09f,340),new Color(.57f,.56f,.51f),true);
                Block(transform,new Vector3(4.6f*j,.003f,-60),new Vector3(.075f,.005f,340),Color.white);
                for(int i=-10;i<5;i++){
                    var x=11*j;float z=20*i;
                    Block(transform,new Vector3(x,4,z),new Vector3(6,8,19.7f),i%3==0?new Color(.51f,.32f,.24f):new Color(.62f,.59f,.51f),true);
                    for(int h=0;h<2;h++)for(int l=-2;l<3;l++)Block(transform,new Vector3(x-3.02f*j,2.4f+3.2f*h,z+l*3.45f),new Vector3(.12f,1.7f,1.85f),blue);
                }
            }
            for(int i=-40;i<19;i++)Block(transform,new Vector3(-2,.003f,i*5),new Vector3(.1f,.005f,2),new Color(.92f,.87f,.7f));
            cover=Block(transform,new Vector3(2,1, -2.2f),new Vector3(1.25f,2,.5f),new Color(.45f,.48f,.47f),true);
        }
        void Remove(GameObject obj){if(obj){obj.SetActive(false);Destroy(obj);}}
        void ResetRun(bool repeat){
            if(rig!=null)Remove(rig.Root.gameObject);
            if(gun){gun.ResetSession();Remove(gun.gameObject);}
            if(car)Remove(car.gameObject);
            Services.Sfx.ResetScene();body?.Dispose();body=null;
            frame=0;debt=0;pending=default;paused=false;replay=repeat;if(!repeat)tape.Clear();
            seed=1300+pair;UnityEngine.Random.InitState(seed);
            body=new NativeBody(sdk,seed);
            origin=new Vector3(-body.P[0].x,0,-body.P[0].z);
            Transform model=Instantiate(mannequin);model.gameObject.SetActive(true);
            rig=new Officer(model,body,Shot);
            rig.Apply(body,origin,0,0);
            yaw=pitch=0;view.fieldOfView=62;
            walker.enabled=false;player.position=new Vector3(0,0,scene==1?-5f:scene==0?(auto?-.84f:-1.7f):-145f);
            walker.enabled=scene!=2;cover.SetActive(scene==1);
            glove.gameObject.SetActive(scene==0);guardHand.gameObject.SetActive(scene==0);
            if(scene==1){
                var obj=new GameObject("D1");
                obj.AddComponent<D1View>().artPrefab=gunTemplate;
                gun=obj.AddComponent<D1Session>();gun.BenchSeed=seed;
                gun.BindGameplay(view,player,(1<<8)|(1<<9),new PlayerHealth());
                gun.CameraKick+=kick=>{pitch+=kick.x;yaw+=kick.y;};
                gun.HitLanded+=hit=>{if(!hit.IsTarget) obstacle=true;};
            }
            if(scene==2){
                car=Instantiate(carTemplate);car.ExternalClock=true;
                car.transform.SetPositionAndRotation(new Vector3(auto&&trial==11?.88f:auto&&trial==13?2.25f:0,.015f,auto&&trial==12?-40:-145),Quaternion.identity);
                car.gameObject.SetActive(true);car.SetDriver(true);
            }
            ResetMetrics();Physics.SyncTransforms();CameraPose();
            Cursor.lockState=menu||auto?CursorLockMode.None:CursorLockMode.Locked;
            Cursor.visible=menu||auto;
        }
        void Fail(Exception e){
            error=(sdk?"Open++":"ARSA")+" · "+e.GetType().Name+" "+e.Message;
            Debug.LogError("I13 "+e);Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
            if(auto||Arg("-probe"))Application.Quit(2);
        }
        void OnDestroy(){body?.Dispose();}
        void Update(){
            try{Run();}catch(Exception e){Fail(e);}
        }
        void Run(){
            var k=Keyboard.current;var m=Mouse.current;
            if(k!=null && k.escapeKey.wasPressedThisFrame){
                if(menu||error!=null||auto)Application.Quit();
                else{menu=true;Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}return;
            }
            if(error!=null)return;
            if(!auto && k!=null){
                int pick=k.digit1Key.wasPressedThisFrame?0:k.digit2Key.wasPressedThisFrame?1:k.digit3Key.wasPressedThisFrame?2:-1;
                if(pick>=0){scene=pick;menu=false;side=false;ResetRun(false);return;}
                if(k.tabKey.wasPressedThisFrame){sdk=!sdk;ResetRun(false);return;}
                if(k.f8Key.wasPressedThisFrame){auto=true;menu=false;PrepareOutput();NextTrial(0);return;}
                if(menu)return;
                if(k.bKey.wasPressedThisFrame){ResetRun(false);return;}
                if(k.tKey.wasPressedThisFrame && tape.Count>0){ResetRun(true);return;}
                if(k.pKey.wasPressedThisFrame)paused=!paused;
                if(k.vKey.wasPressedThisFrame && scene==2)side=!side;
                if(k.gKey.wasPressedThisFrame)slow=!slow;
                if(paused){CameraPose();return;}
                if(m!=null){
                    pending.look+=m.delta.ReadValue()*.105f;
                    pending.fire|=m.leftButton.wasPressedThisFrame;
                    pending.hold=m.rightButton.isPressed||k.fKey.isPressed||k.spaceKey.isPressed;
                }
                pending.reload|=k.rKey.wasPressedThisFrame;
                pending.move=new Vector2((k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0),(k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0));
            }
            if(menu)return;
            if(auto){Batch();return;}
            debt+=Mathf.Min(.15f,Time.unscaledDeltaTime)*(slow?.25f:1);
            while(debt>=dt){
                debt-=dt;
                if(replay && frame>=tape.Count){paused=true;return;}
                var cmd=replay?tape[frame]:pending;
                if(!replay)tape.Add(cmd);
                pending.look=Vector2.zero;pending.fire=pending.reload=false;
                Tick(cmd);
            }
        }
        void CameraPose(){
            if(scene==2){
                Vector3 focus=rig.Pos[0];
                if(side){
                    view.transform.position=new Vector3(-7,1.34f,Mathf.Lerp(-2,focus.z,.74f));
                    view.transform.LookAt(focus+Vector3.up*.25f);
                }else{
                    view.transform.position=car.transform.TransformPoint(new Vector3(2.4f,2.55f,-5.3f));
                    view.transform.LookAt(car.transform.position+car.transform.forward*3+Vector3.up);
                }
            }else view.transform.SetPositionAndRotation(player.position+Vector3.up*1.635f,Quaternion.Euler(pitch,yaw,0));
        }
        void OnGUI(){
            if(view==null&&error==null)return;
            float scale=Screen.width/1100f;
            GUI.matrix=Matrix4x4.Scale(Vector3.one*scale);
            float h=Screen.height/scale;
            if(error!=null){GUI.Box(new Rect(20,20,1060,95),error+"   Esc");return;}
            GUI.skin.label.fontSize=18;GUI.skin.button.fontSize=21;
            if(menu){
                GUI.Box(new Rect(300,h/2-190,500,380),"");
                GUI.Label(new Rect(335,h/2-165,450,36),"КВАРТАЛ 01    /    I–13     •     ЗВЕЗДА");
                if(GUI.Button(new Rect(335,h/2-115,430,50),(sdk?"Open Delirium++   ·   LEAD":"ARSA   ·   Standalone")+"     [Tab]")){sdk=!sdk;ResetRun(false);}
                for(int i=0;i<3;i++)if(GUI.Button(new Rect(335,h/2-50+i*55,430,48),(i+1)+"     "+Titles[i])){scene=i;menu=false;side=false;ResetRun(false);}
                GUI.Label(new Rect(335,h/2+126,440,36),"F8   Парный прогон                 Esc   Выход");return;
            }
            if(auto && capture)return;
            GUI.Box(new Rect(14,12,625,64),"");
            GUI.Label(new Rect(25,16,610,28),body.Name+"    /    "+Titles[scene]+"    •    "+(auto?Cases[trial]+"  "+pair+"/3":replay?"Повтор ввода":"Свободная игра")+(paused?"   Пауза":slow?"   ×0,25":""));
            GUI.Label(new Rect(25,43,610,28),scene==0?"WASD  Шаг     ЛКМ  Прямой     F / ПКМ  Блок":scene==1?"WASD  Шаг     ЛКМ  Огонь     ПКМ  Прицел     R  Смена магазина":"WASD  Руль и газ     Пробел  Тормоз     V  Сбоку");
            GUI.Box(new Rect(14,h-48,845,36),"");
            GUI.Label(new Rect(25,h-45,845,32),"1–3   Сцена      Tab   Движок      B   Сброс      T   Повтор      P   Пауза      G   ×0,25      Esc   Меню");
            if(scene==1)GUI.DrawTexture(new Rect(548,h/2-2,4,4),Texture2D.whiteTexture);
            GUI.Label(new Rect(875,h-46,220,32),scene==1?gun.Magazine+" / "+gun.Reserve:scene==2?(car.Speed*3.6f).ToString("F0")+" км/ч":"Контакты  "+hits+" / "+received);
        }
    }
}
