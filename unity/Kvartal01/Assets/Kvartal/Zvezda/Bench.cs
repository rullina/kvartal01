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
        bool exchange,sdk,auto,side,paused,slow,replay,menu;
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
            glove=Hand(1);guardHand=Hand(-1);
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
            study=Arg("-carStudy");
            exchange=!study&&Arg("-exchange");
            auto=study||Arg("-pairs")||exchange;menu=!auto;side=auto;
            movingCar=Arg("-movingCar");
            if(Arg("-probe")){Probe();Application.Quit();return;}
            if(auto){PrepareOutput();if(exchange){capture=true;ResetRun(false);}else NextTrial(study?60:0);}else ResetRun(false);
        }
        // Setup has already selected the regular runs. Only one matrix may own the bench.
        void Start(){
            if(auto || error!=null || Arg("-probe"))return;
            bool arsa=Arg("-p7ArsaMatrix"), open=Arg("-openStudy");
            if(!arsa && !open)return;
            enabled=false;
            auto=true;
            if(arsa && open){
                Fail(new ArgumentException("Run -p7ArsaMatrix and -openStudy separately."));
                return;
            }
            scene=2;
            side=true;
            menu=false;
            sdk=open;
            StartCoroutine(open ? OpenMatrix() : ArsaMatrix());
        }
        Transform Hand(float sign){
            var hand=new GameObject("Перчатка").transform;hand.SetParent(view.transform,false);
            // Pad dimensions from FighterSkin, StandingDuel #221.
            void Pad(float x,float z,float w,float h,float d,Color c){
                var obj=GameObject.CreatePrimitive(PrimitiveType.Sphere);
                obj.GetComponent<Collider>().enabled=false;obj.GetComponent<Renderer>().sharedMaterial=Paint(c);
                obj.transform.SetParent(hand,false);obj.transform.localScale=new Vector3(w,h,d);
                obj.transform.localPosition=new Vector3(x,0,z);
            }
            Pad(0,-.032f,.151f,.136f,.166f,Color.black);
            Pad(0,.007f,.17f,.155f,.156f,blue);
            Pad(sign*.065f,-.036f,.068f,.094f,.115f,blue);
            Pad(0,-.118f,.138f,.13f,.109f,blue);
            Pad(0,-.125f,.141f,.132f,.046f,Color.white);
            return hand;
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
            if(!auto){pair=1;if(!repeat)slow=false;}
            frame=0;debt=0;pending=default;paused=false;replay=repeat;if(!repeat)tape.Clear();
            seed=study?1301:1300+pair;UnityEngine.Random.InitState(seed);
            body=new NativeBody(sdk,seed);
            origin=new Vector3(-body.P[0].x,0,-body.P[0].z);
            Transform model=Instantiate(mannequin);model.gameObject.SetActive(true);
            rig=new Officer(model,body,Shot);
            rig.Apply(body,origin,0,0);
            yaw=pitch=0;view.fieldOfView=62;
            walker.enabled=false;player.position=new Vector3(0,0,scene==1?-5f:scene==0?(auto&&!exchange?-.84f:-1.7f):-145f);
            walker.enabled=scene!=2;cover.SetActive(scene==1);
            glove.gameObject.SetActive(scene==0);guardHand.gameObject.SetActive(scene==0);
            if(scene==1) ResetPistol();
            if(scene==2){
                car=Instantiate(carTemplate);car.ExternalClock=true;
                car.transform.SetPositionAndRotation(new Vector3(auto&&trial==11?.88f:auto&&trial==13?2.25f:0,.015f,auto&&trial==12?-40:-174),Quaternion.identity);
                car.gameObject.SetActive(true);car.SetDriver(true);
            }
            ResetMetrics();Physics.SyncTransforms();CameraPose();
            Debug.Log("I13 START "+body.Name+" "+Titles[scene]+" repeat="+repeat+
                (scene==2?" car="+Variant:""));
            Cursor.lockState=menu||auto?CursorLockMode.None:CursorLockMode.Locked;
            Cursor.visible=menu||auto;
        }
        void Fail(Exception e){
            error=(sdk?"Open++":"ARSA")+" · "+e.GetType().Name+" "+e.Message;
            Debug.LogError("I13 "+e);Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
            if(auto||Arg("-probe"))Application.Quit(2);
        }
        void OnDestroy(){samples?.Dispose();body?.Dispose();}
        void Update(){
            try{Run();}catch(Exception e){Fail(e);}
        }
        static bool Down(KeyCode code,Key key){
#if ENABLE_LEGACY_INPUT_MANAGER
            if(Input.GetKeyDown(code))return true;
#endif
            return Keyboard.current!=null && Keyboard.current[key].wasPressedThisFrame;
        }
        static bool Held(KeyCode code,Key key){
#if ENABLE_LEGACY_INPUT_MANAGER
            if(Input.GetKey(code))return true;
#endif
            return Keyboard.current!=null && Keyboard.current[key].isPressed;
        }
        void Run(){
            if(Down(KeyCode.Escape,Key.Escape)){
                if(menu||error!=null||auto)Application.Quit();
                else{menu=true;Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}return;
            }
            if(error!=null)return;
            if(!auto){
                int pick=Down(KeyCode.Alpha1,Key.Digit1)?0:Down(KeyCode.Alpha2,Key.Digit2)?1:Down(KeyCode.Alpha3,Key.Digit3)?2:-1;
                if(pick>=0){scene=pick;menu=false;side=false;ResetRun(false);return;}
                if(Down(KeyCode.Tab,Key.Tab)){sdk=!sdk;ResetRun(false);return;}
                if(Down(KeyCode.F8,Key.F8)){auto=true;menu=false;PrepareOutput();NextTrial(0);return;}
                if(menu)return;
                if(Down(KeyCode.B,Key.B)){ResetRun(false);return;}
                if(Down(KeyCode.T,Key.T)&&tape.Count>0){ResetRun(true);return;}
                if(Down(KeyCode.P,Key.P))paused=!paused;
                if(Down(KeyCode.V,Key.V)&&scene==2)side=!side;
                if(Down(KeyCode.G,Key.G))slow=!slow;
                if(paused){CameraPose();return;}
                var m=Mouse.current;
                var motion=m==null?Vector2.zero:m.delta.ReadValue()*.105f;
                bool fire=m!=null&&m.leftButton.wasPressedThisFrame;
                bool hold=m!=null&&m.rightButton.isPressed;
#if ENABLE_LEGACY_INPUT_MANAGER
                if(motion==Vector2.zero)motion=new Vector2(Input.GetAxisRaw("Mouse X"),Input.GetAxisRaw("Mouse Y"))*1.4f;
                fire|=Input.GetMouseButtonDown(0);hold|=Input.GetMouseButton(1);
#endif
                if(scene==1) PistolInput(ref motion,ref fire,ref hold);
                if(frame>1)pending.look+=new Vector2(motion.x,-motion.y)*(hold?.72f:1);
                pending.fire|=fire;
                pending.hold=scene==2?Held(KeyCode.Space,Key.Space):hold||scene==0&&Held(KeyCode.F,Key.F);
                pending.reload|=Down(KeyCode.R,Key.R);
                pending.move=new Vector2((Held(KeyCode.D,Key.D)?1:0)-(Held(KeyCode.A,Key.A)?1:0),
                    (Held(KeyCode.W,Key.W)?1:0)-(Held(KeyCode.S,Key.S)?1:0));
            }
            if(menu)return;
            if(exchange){FreeFight();return;}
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
        // Fixed glyph atlas keeps the same keyboard hints on Wine and Windows.
        Texture2D atlas;
        readonly int[] advance=new int[165];
        static readonly Color ink=new Color(.047f,.074f,.103f,.965f),paper=new Color(.93f,.95f,.96f);
        void LoadFont(){
#if I13_PORTABLE
            var bytes=File.ReadAllBytes(Path.Combine(Application.dataPath,"../I13/ZvezdaHUD.bytes"));
#else
            var bytes=Resources.Load<TextAsset>("ZvezdaHUD").bytes;
#endif
            atlas=new Texture2D(576,396,TextureFormat.RGBA32,false);
            var pixels=new Color32[576*396];int k=0;
            for(int i=0;i<advance.Length;i++){
                advance[i]=bytes[k++];
                for(int y=0;y<36;y++)for(int x=0;x<36;x++)
                    pixels[(395-(i/16*36+y))*576+i%16*36+x]=new Color32(255,255,255,bytes[k++]);
            }
            atlas.SetPixels32(pixels);atlas.Apply();
        }
        void TextAt(float x,float y,string s,float size,Color color){
            GUI.color=color;
            float f=size/28;
            foreach(char c in s){
                int n=c>=32&&c<=126?c-32:c>=1040&&c<=1103?c-1040+95:159+"Ёё·×–•".IndexOf(c);
                GUI.DrawTextureWithTexCoords(new Rect(x,y,36*f,36*f),atlas,new Rect((n%16)/16f,1-(n/16+1)/11f,1/16f,1/11f));
                x+=advance[n]*f;
            }
            GUI.color=Color.white;
        }
        static void Fill(Rect rect,Color color){
            GUI.color=color;GUI.DrawTexture(rect,Texture2D.whiteTexture);GUI.color=Color.white;
        }
        bool Choice(float y,string key,string label){
            var r=new Rect(66,y,404,54);
            bool hover=r.Contains(Event.current.mousePosition);
            Fill(r,hover?amber:new Color(.13f,.18f,.22f));
            TextAt(82,y+15,key,18,hover?ink:amber);TextAt(153,y+13,label,21,hover?ink:paper);
            return GUI.Button(r,GUIContent.none,GUIStyle.none);
        }
        void OnGUI(){
            if(auto&&error==null&&(Arg("-pairs")||exchange||study))return;
            float scale=Mathf.Min(Screen.width/1100f,Screen.height/600f);
            GUI.matrix=Matrix4x4.Scale(Vector3.one*scale);
            float h=Screen.height/scale;
            if(!atlas)LoadFont();
            if(error!=null){
                Fill(new Rect(20,20,1060,185),ink);TextAt(43,35,"Ошибка запуска    /    Esc",24,amber);
                for(int i=0;i<error.Length&&i<400;i+=100)TextAt(43,78+i/100*24,error.Substring(i,Math.Min(100,error.Length-i)),15,paper);
                return;
            }
            if(menu){
                float y=h/2-238;
                Fill(new Rect(36,y,464,476),ink);Fill(new Rect(36,y,5,476),amber);
                TextAt(66,y+24,"КВАРТАЛ  01     /     I–13",17,amber);
                TextAt(65,y+57,"Сравнение реакций D2",30,paper);
                if(Choice(y+119,"Tab",sdk?"Open Delirium++   ·   LEAD":"ARSA   ·   Standalone")){sdk=!sdk;ResetRun(false);}
                for(int i=0;i<3;i++)if(Choice(y+196+62*i,(i+1).ToString(),Titles[i])){
                    scene=i;menu=false;side=false;ResetRun(false);
                }
                TextAt(66,y+409,"F8    Парный прогон       Esc    Выход",18,paper);
                return;
            }
            Fill(new Rect(18,16,780,72),ink);Fill(new Rect(18,16,4,72),amber);
            TextAt(35,24,body.Name+"    /    "+Titles[scene]+(scene==2 && !auto && movingCar?" · Кинематика":"")+"    •    "+(auto?Cases[trial]+"  "+pair+"/3":replay?"Повтор ввода":"Свободная игра")+(paused?"   Пауза":slow?"   ×0,25":""),19,amber);
            TextAt(35,54,scene==0?"WASD  Шаг     ЛКМ  Прямой     F / ПКМ  Блок":scene==1?"WASD  Шаг     ЛКМ  Огонь     ПКМ  Прицел     R  Перезарядка":"WASD  Руль и газ     Пробел  Тормоз     V  Сбоку",17,paper);
            Fill(new Rect(18,h-56,1064,40),ink);
            TextAt(35,h-47,"1–3   Сцена     Tab   Движок     B   Сброс     T   Повтор     P   Пауза     G   ×0,25     Esc   Меню",17,paper);
            if(scene==1){
                Fill(new Rect(Screen.width/scale/2-2,h/2-2,4,4),Color.white);
                if(!gun.BenchDrawn || gun.IsReloading){
                    Fill(new Rect(855,h-98,227,36),ink);
                    TextAt(872,h-90,gun.IsReloading?"Перезарядка":"Достаю ПМ",17,amber);
                }
            }
            TextAt(885,h-48,scene==1?gun.Magazine+" / "+gun.Reserve:scene==2?(car.Speed*3.6f).ToString("F0")+" км/ч":"Контакты  "+hits+" / "+received,19,amber);
        }
    }
}
