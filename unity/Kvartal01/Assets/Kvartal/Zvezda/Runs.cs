using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using Kvartal.Contracts;

namespace Kvartal.I13
{
    public sealed class ContactGate
    {
        readonly HashSet<int> seen=new HashSet<int>();
        public bool Accept(int id,bool contact)=>contact && seen.Add(id);
        public void Reset()=>seen.Clear();
    }
    public partial class Bench
    {
        readonly ContactGate gate=new ContactGate();
        int hits,received,contact,ground,reaction,recovered,slot,action,damage,answer,lastAttack,playerStart,npcStart,serial;
        bool obstacle,fell,capture,lost,blocked,through;
        float impactSpeed,peak,guard,attack,firstDistance,localPeak,maxSpeed;
        int stable;
        float lastDistance;
        Vector3 priorHip;
        float slip,depth;
        int jitter;
        Vector3 priorStep;
        Vector3 priorFoot;
        Vector3 initial,atHit,localHit,lastFist,lastNpc;
        string flags,trace;
        string Folder=>Path.Combine(Application.dataPath,"../Runs");
        int index;
        void ResetMetrics(){
            hits=received=damage=serial=0;contact=ground=reaction=recovered=slot=action=answer=-1;
            lastAttack=npcStart=playerStart=-100;impactSpeed=peak=guard=attack=firstDistance=0;
            obstacle=fell=lost=blocked=through=false;flags=trace="";gate.Reset();
            stable=jitter=0;priorStep=Vector3.zero;depth=slip=localPeak=maxSpeed=lastDistance=0;priorFoot=rig.Pos[3];priorHip=initial=rig.Pos[0];lastNpc=rig.Pos[16];lastFist=Vector3.zero;
        }
        void Mark(int id,int i,Vector3 force,int cost){
            if(!gate.Accept(id,i>=0))return;
            if(contact<0){
                slot=i;contact=frame;atHit=rig.Pos[0];localHit=rig.Pos[i]-atHit;
                firstDistance=Vector3.Distance(Flat(scene==2?car.transform.position:player.position),Flat(atHit));
            }
            if(force.sqrMagnitude>0) body.Hit(i,force);
            damage+=cost;hits++;trace+=" hit@"+frame+"="+i+"#"+body.Part(i);
        }
        void Shot(int i,BulletHitInfo hit){
            Mark(gun.Shots,i,UnityAxes.ToUnity(hit.Velocity).normalized*7.5f,(int)hit.Damage);
        }
        static Vector3 Flat(Vector3 v)=>new Vector3(v.x,0,v.z);
        static float Extend(int age)=>age<0||age>=26?0:Mathf.Clamp01(Mathf.Min(age/10f,(26-age)/16f));
        void Tick(Cmd cmd){
            yaw+=cmd.look.x;pitch=Mathf.Clamp(pitch+cmd.look.y,-75,75);
            if(scene!=2){
                Vector3 move=Quaternion.Euler(0,yaw,0)*new Vector3(cmd.move.x,0,cmd.move.y);
                var delta=Vector3.ClampMagnitude(move,1)*(cmd.hold?2.15f:3.48f)*dt;
                Vector3 away=Flat(player.position-rig.Pos[0]);
                if((away+delta).magnitude>=.62f||Vector3.Dot(away,delta)>0)walker.Move(delta+Vector3.down*.01f);
                CameraPose();
            }
            if(scene==0)Duel(cmd);
            if(scene==1){
                Physics.SyncTransforms();int ammo=gun.Magazine;
                string result=gun.BenchStep(cmd.fire,cmd.hold,cmd.reload,dt);
                if(!auto && (cmd.fire||cmd.reload||frame%120==0))Debug.Log("I13 INPUT frame="+frame+" pos="+player.position+" view="+view.transform.forward+
                    " fire="+cmd.fire+" aim="+gun.IsAiming+" r="+cmd.reload+" result="+result+" mag="+gun.Magazine+" reserve="+gun.Reserve);
                if(cmd.fire){if(action<0)action=frame;trace+=" trigger@"+frame+"="+ammo+">"+gun.Magazine;}
            }
            if(scene==2)Drive(cmd);
            else {
                Physics.Simulate(dt);
                body.Step();rig.Apply(body,origin,guard,attack);
            }
            if(scene==0 && frame-npcStart<=12 && frame>npcStart){
                var head=view.transform.position;
                var point=cmd.hold?head+view.transform.forward*.215f:head;
                if(DistanceToSweep(point,lastNpc,rig.Pos[16])<.235f && gate.Accept(-npcStart-1,true)){
                    received++;trace+=(cmd.hold?" parry@":" reply@")+frame;
                    if(!cmd.hold)pitch-=2;
                }
            }
            lastNpc=rig.Pos[16];
            Vector3 hip=rig.Pos[0];peak=Mathf.Max(peak,(hip-initial).magnitude);
            if(contact>=0){
                float delta=(rig.Pos[slot]-hip-localHit).magnitude;
                localPeak=Mathf.Max(localPeak,delta);
                if(reaction<0&&((hip-atHit).magnitude>.025f||(rig.Pos[slot]-hip-localHit).magnitude>.025f))reaction=frame+1;
                if(ground<0 && (hip.y<.21f||rig.Pos[10].y<.22f||rig.Pos[12].y<.14f))ground=frame;
                if(!body.Support)lost=true;
                if(hip.y<.5f)fell=true;
                stable=hip.y>.8f && body.Support && rig.Pos[12].y-hip.y>.53f && (hip-priorHip).magnitude<.026f?stable+1:0;
                if(fell && recovered<0 && stable>=30)recovered=frame;
                if(body.Support && rig.Pos[3].y<.08f && priorFoot.y<.08f)
                    slip=Mathf.Max(slip,Flat(rig.Pos[3]-priorFoot).magnitude);
                if(slip>.045f)Flag("slide");
                if((hip-priorHip).magnitude>.75f)Flag("jump");
                var step=hip-priorHip;
                if(Vector3.Dot(step,priorStep)<-.0001f && ++jitter>=4)Flag("jitter");
                priorStep=step;
                if(frame-contact==60 && scene==0)lastDistance=Flat(hip-player.position).magnitude;
            }
            priorFoot=rig.Pos[3];priorHip=hip;
            if(hip.y<-.04f)Flag("below_floor");
            if((rig.Pos[12]-hip).magnitude>1.05f)Flag("separation");
            if(scene==2 && contact>=0){
                // Track intrusion of each displayed segment centre in both chassis boxes.
                foreach(var centre in rig.Pos){
                    var q=car.transform.InverseTransformPoint(centre);
                    depth=Mathf.Max(depth,CarDepth(q));
                }
                if(depth>.08f)Flag("penetration");
                var p=car.transform.InverseTransformPoint(hip);
                if(Mathf.Abs(p.x)<.66f && Mathf.Abs(p.z)<1.6f && p.y>.32f && p.y<.86f)through=true;
            }
            CameraPose();frame++;
        }
        public static float PanelDepth(Vector3 point,int j){
            var p=point-NativeBody.Center(j);var half=NativeBody.Half(j);
            return Mathf.Min(half.x-Mathf.Abs(p.x),Mathf.Min(half.y-Mathf.Abs(p.y),half.z-Mathf.Abs(p.z)));
        }
        static float CarDepth(Vector3 point)=>Mathf.Max(PanelDepth(point,0),PanelDepth(point,1));
        void Flag(string s){if(!flags.Contains(s))flags+=s+" ";}
        static float DistanceToSweep(Vector3 p,Vector3 from,Vector3 to){
            var d=to-from;return (p-from-d*Mathf.Clamp01(Vector3.Dot(p-from,d)/Mathf.Max(.000001f,d.sqrMagnitude))).magnitude;
        }
        void Duel(Cmd cmd){
            var dif=Flat(player.position-rig.Pos[0]);float dist=dif.magnitude;
            bool upright=rig.Pos[0].y>.7f && body.Support;
            bool defend=auto&&!exchange?(trial==2||trial==3)&&frame<49:frame%174>90 && frame%174<137;
            if(upright && dist>.855f && frame-npcStart>27 && (!auto||trial!=1))
                origin+=dif.normalized*Mathf.Min(dist-.85f,dt*1.15f);
            guard=Mathf.MoveTowards(guard,upright&&defend?1:0,dt*9);
            if(upright&&!defend && frame-lastAttack>62 && (((!auto||exchange) && dist<.94f)||(auto&&trial==3&&frame>50))){
                npcStart=lastAttack=frame;if(answer<0)answer=frame;
            }
            attack=upright?Extend(frame-npcStart):0;
            if(cmd.fire && !cmd.hold && frame-playerStart>=27){
                playerStart=frame;serial++;if(action<0)action=frame;
            }
            int age=frame-playerStart;
            glove.localPosition=Vector3.Lerp(cmd.hold?new Vector3(-.12f,-.04f,.25f):new Vector3(-.18f,-.16f,.34f),
                new Vector3(0,-.02f,.86f),Extend(age));
            guardHand.localPosition=cmd.hold?new Vector3(.125f,-.04f,.25f):new Vector3(.18f,-.16f,.34f);
            if(age>0 && age<=10){
                Physics.SyncTransforms();var d=glove.position-lastFist;
                if(Physics.SphereCast(lastFist,.075f,d.normalized,out var hit,d.magnitude,1<<9,QueryTriggerInteraction.Collide)){
                    int i=hit.collider.GetComponent<Segment>().slot;
                    bool block=guard>.5f && (i==15||i==16||i==19||i==20);
                    if(block)blocked=true;
                    Mark(serial,i,view.transform.forward*(block?3:11),block?0:12);
                }
            }
            lastFist=glove.position;
        }
        void Drive(Cmd cmd){
            if(action<0 && cmd.move.y>0)action=frame;
            var t=car.transform;var rb=car.GetComponent<Rigidbody>();
            var beforePose=new Pose(t.position,t.rotation);
            Vector3 start=t.TransformPoint(NativeBody.Center(0));
            float before=car.Speed*3.6f;maxSpeed=Mathf.Max(maxSpeed,before);
            car.SetControls(cmd.move,cmd.hold);car.StepChassis();
            Physics.SyncTransforms();Physics.Simulate(dt);
            Vector3 end=t.TransformPoint(NativeBody.Center(0)),d=end-start;
            if(contact<0 && d.sqrMagnitude>.0000001f){
                Vector3 half=NativeBody.Half(0);
                if(Physics.BoxCast(start,half,d.normalized,out var hit,t.rotation,d.magnitude,1<<9,QueryTriggerInteraction.Collide)){
                    impactSpeed=before;
                    Mark(1,hit.collider.GetComponent<Segment>().slot,Vector3.zero,0);
                }
            }
            // Sweep is for detection only. Native contact response owns the impulse.
            if((study || Moving) && contact>=0) StudyStep(beforePose,new Pose(t.position,t.rotation),rb);
            else {
                if(contact>=0)body.Car(new Pose(t.position,t.rotation),origin,rb.linearVelocity,default,default,false);
                body.Step();rig.Apply(body,origin,guard,attack);
            }
        }
        Cmd Script(){
            Cmd c=default;
            if(scene==0){
                c.fire=frame==32 || (trial==3 && frame==93);
                if(trial==1 && frame>=26&&frame<37)c.move.y=-1;
                if(trial==3 && frame>48&&frame<69)c.hold=true;
            }else if(scene==1){
                c.hold=frame>12 && frame<100;c.fire=frame==52||trial==7&&(frame==73||frame==94);
                if(frame<14)c.move.y=1;
                if(frame>=32 && frame<60)c.move.x=1;
                if(frame>=105 && frame<131)c.move.x=-1;
                c.reload=frame==114;
                if(frame==30 || (trial==7 && (frame==71||frame==92))){
                    var aim=new Vector3(trial==5?.21f:trial==8?-2.4f:trial==9?2.85f:trial==6?.115f:0,
                        trial==6?.59f:trial==5?1.19f:1.285f,0);
                    var q=Quaternion.LookRotation(aim-new Vector3(frame==30?.7525f:1.0033f,1.635f,-4.188f)).eulerAngles;
                    c.look=new Vector2(Mathf.DeltaAngle(yaw,q.y),Mathf.DeltaAngle(pitch,q.x));
                }
            }else{
                float target=trial==12?30:80;
                c.move.y=car.Speed*3.6f<target?1:0;
                if(contact>=0 && frame-contact>45)c.hold=true;
            }
            return c;
        }
        void Probe(){
            foreach(bool useOpen in new[]{false,true}){
                sdk=useOpen;scene=0;ResetRun(false);
                var start=rig.Bone[12].position;
                body.Hit(12,Vector3.forward*12);
                for(int i=0;i<10;i++)body.Step();
                rig.Apply(body,origin,0,0);
                float change=Vector3.Distance(start,rig.Bone[12].position);
                if(change<.01f||!rig.Root.GetComponentInChildren<SkinnedMeshRenderer>().enabled)throw new Exception("D2 stuck");
                Debug.Log("I13 PROBE "+body.Name+" D2 head="+change);
                ProbePistol();
            }
        }
        void ProbePistol(){
            scene=1;ResetRun(false);
            for(int n=0;n<13;n++)Tick(default);
            Tick(new Cmd{fire=true});
            if(gun.Shots!=0 || gun.Magazine!=8 || !gun.BenchDrawn)throw new Exception("PM draw boundary");
            Tick(new Cmd{fire=true,hold=true});
            if(gun.Shots!=1 || gun.Magazine!=7 || gun.ActiveBullets!=1 || !gun.IsAiming)
                throw new Exception("PM shot after draw");
            ResetRun(false);
            for(int n=0;n<16;n++)Tick(default);
            if(gun.Shots!=0 || gun.ActiveBullets!=0 || hits!=0 || gun.Magazine!=8 || gun.Reserve!=40)
                throw new Exception("PM reset");
            Debug.Log("I13 PM "+body.Name+" frame13=8 frame14=7 reset=8/40");
        }
        const string Header="engine,version,mode,case,pair,seed,step,action,contact,zone,slot,native,hits,damage,reaction_s,hip_max_m,fall,recovery,reason,kph,ground_frame,support_lost,guard,distance_m,answer,received,flags,trace,local_peak_m,range_1s_m,max_kph,foot_slip_m,depth_m,reversals";
        string Output=>Path.Combine(Folder,study?"cars.csv":exchange?"exchange.csv":"pairs.csv");
        // Input tape only. The same distance and timing logic as interactive mode drives the opponent.
        void FreeFight(){
            if(index>=2)return;
            for(int n=0;n<5;n++){
                Cmd c=default;
                if(frame<6 || (frame>=154 && frame<164))c.move.y=1;
                if(frame>=137 && frame<147)c.move.y=-1;
                c.fire=frame==49||frame==99||frame==184;
                c.hold=(frame>=20 && frame<44)||(frame>=145 && frame<181);
                Tick(c);
            }
            ScreenCapture.CaptureScreenshot(Path.Combine(Folder,"free"+(sdk?"B":"A")+frame.ToString("D4")+".png"));
            if(frame==240){
                Save();
                if(++index==2){Debug.Log("I13 EXCHANGE 2");Application.Quit();return;}
                sdk=true;ResetRun(false);
            }
        }
        void PrepareOutput(){
            Directory.CreateDirectory(Folder);File.WriteAllText(Output,Header+(study?",variant":"")+"\n");
            if(study) BeginStudy();
        }
        void NextTrial(int id){
            index=id;trial=id/6;pair=id/2%3+1;sdk=id%2==1;scene=trial<4?0:trial<10?1:2;
            capture=!study&&Arg("-film")&&pair==1&&(trial==3||trial==7||trial==10||trial==11||trial==5||trial==8||trial==12||trial==0);
            side=scene==2;ResetRun(false);
        }
        bool FilmWindow=>scene!=2?frame<=144:car.transform.position.z>-14 && (contact<0?car.transform.position.z<5:frame-contact<133);
        void Batch(){
            if(index>=84)return;
            for(int n=0;n<1600;n++){
                Tick(Script());
                if(capture && frame%5==0 && FilmWindow){
                    string file=Path.Combine(Folder,Cases[trial]+(sdk?"B":"A")+frame.ToString("D4")+".png");
                    ScreenCapture.CaptureScreenshot(file);return;
                }
                if(scene==2?(contact<0?car.transform.position.z>15||frame>=1500:frame-contact>=240):frame>=270){
                    Save();
                    if(++index==84){
                        if(study){samples.Dispose();Debug.Log("I13 STUDY 24");Application.Quit();return;}
                        Debug.Log("I13 COMPLETE 84");if(Arg("-pairs"))Application.Quit();else{auto=false;menu=true;ResetRun(false);}return;}
                    NextTrial(index);return;
                }
            }
        }
        void Save(){
            if(through)Flag("hip_inside_car");
            if(scene==2 && contact<0 && trial!=13)Flag("no_car_contact");
            if(scene==1)trace+=" shots="+gun.Shots+" mag="+gun.Magazine+" reserve="+gun.Reserve;
            string row=string.Join(",",new object[]{body.Name,body.Version,body.Mode,exchange?"free":Cases[trial],pair,seed,dt,action,contact,
                slot<0?"none":Officer.Zone(slot),slot,slot<0?-1:body.Part(slot),hits,damage,reaction<0?"NA":((reaction-contact)*dt).ToString("F3"),
                peak.ToString("F4"),fell,!fell?"NA":recovered<0?"not_observed":recovered.ToString(),hits==0?(obstacle?"obstacle":"miss"):blocked?"guard":fell?"native_fall":"native",
                impactSpeed.ToString("F2"),ground,lost,blocked,firstDistance.ToString("F3"),answer,received,flags,trace,localPeak.ToString("F4"),scene==0&&contact>=0?lastDistance.ToString("F3"):"NA",maxSpeed.ToString("F2"),slip.ToString("F3"),depth.ToString("F4"),jitter});
            if(study)row+=","+Variant;
            File.AppendAllText(Output,row+"\n");Debug.Log("I13 "+row);
        }
    }
}
