using System;
using System.Collections;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Kvartal.I13
{
    public sealed partial class NativeBody
    {
        [DllImport(B)] static extern int nm_build_part_info(IntPtr build,int part,IntPtr mass,
            out float radius,out float half,IntPtr parent);
        [DllImport(B)] static extern int nm_agent_get_part_body(IntPtr agent,int part,IntPtr mass,
            IntPtr inertia,[Out] float[] size);

        // Radius of an enclosing sphere. Positive lower clearance rules out the floor
        // even when contact flags are shared or retained from an earlier step.
        internal float FootBound(){
            Check(nm_build_part_info(b,6,IntPtr.Zero,out float radius,out float half,IntPtr.Zero));
            var size=new float[3];
            int shape=nm_agent_get_part_body(a,6,IntPtr.Zero,IntPtr.Zero,size);
            Check(shape);
            return shape==2?new Vector3(size[0],size[1],size[2]).magnitude:radius+half;
        }
    }

    public partial class Bench
    {
        // Separate batch entry. Setup has already built the street and camera.
        void Start(){
            if(!Arg("-openStudy") || auto || Arg("-probe") || error!=null)return;
            enabled=false;
            auto=side=sdk=true;
            menu=false;
            scene=2;
            StartCoroutine(OpenMatrix());
        }

        IEnumerator OpenMatrix(){
            string[] names={"direct80","edge80","direct30","pass","left30","right30",
                            "yaw-30","yaw+30","left80","right80","yaw-80","yaw+80"};
            string[] modes={"baseline","split","moving","sweep"};
            Directory.CreateDirectory(Folder);
            // Reuse StudyStep and its four calls. Keep the stock segments.csv untouched.
            samples=new StreamWriter(Stream.Null);
            using(var summary=new StreamWriter(Path.Combine(Folder,"open.csv")))
            using(var path=new StreamWriter(Path.Combine(Folder,"open-path.csv"))){
                summary.WriteLine("case,seed,variant,kph,contact,hits,steps,display_m,raw_m,foot_m,hip_max_m,fall,ground,recovery,shifts,flags");
                path.WriteLine("case,seed,variant,frame,hip_x,hip_y,hip_z,hip_distance,head_y,support,display_m,display_slot,raw_m,raw_slot,foot_m,foot_y,floor_min_m,front_m,flags_sdk,back_s");
                for(int c=0;c<names.Length;c++)
                for(int s=1;s<=3;s++)
                for(int mode=0;mode<modes.Length;mode++){
                    try{
                        OpenTrial(c,s,mode,names[c]+","+(1300+s)+","+modes[mode],summary,path);
                        summary.Flush();
                        path.Flush();
                    }catch(Exception e){Fail(e);yield break;}
                    yield return null; // let Unity destroy the previous rig and car
                }
            }
            Debug.Log("I13 OPEN 144");
            Application.Quit();
        }

        void OpenTrial(int c,int s,int mode,string key,StreamWriter summary,StreamWriter path){
            // ResetRun uses pair for the seed outside study, StudyStep uses it for the mode.
            study=false;
            trial=c<4?10+c:c<8?12:10;
            pair=s;
            ResetRun(false);
            study=true;
            pair=Math.Min(mode+1,3);
            body.OpenSweep=mode==3;
            if(c>=4){
                int kind=c%4;
                float sign=kind%2==0?-1:1;
                var turn=Quaternion.Euler(0,kind>=2?sign*10:0,0);
                // Rotate the street with the approach, keeping the stationary D2 at (0,0).
                // A diagonal start 174 m away would otherwise miss the road entirely.
                transform.rotation=turn;
                var start=car.transform.position;
                if(kind<2)start.x=sign*.88f;
                car.transform.SetPositionAndRotation(turn*start,turn);
                Physics.SyncTransforms();
            }
            float rawPeak=0,footPeak=0,bound=body.FootBound();
            int shifts=0;
            do{
                Tick(Script());
                if(contact>=0 || c==3){
                    var t=car.transform;
                    float shown=0,raw=0;
                    int displaySlot=-1,rawSlot=-1;
                    for(int i=0;i<rig.Pos.Length;i++){
                        float d=CarDepth(t.InverseTransformPoint(rig.Pos[i]));
                        float r=CarDepth(t.InverseTransformPoint(origin+body.RawPoint(i)));
                        if(d>shown){shown=d;displaySlot=i;}
                        if(r>raw){raw=r;rawSlot=i;}
                    }
                    var hip=rig.Pos[0]-initial;
                    var foot=t.InverseTransformPoint(origin+body.RawPoint(6));
                    float entry=PanelDepth(foot,0);
                    float front=NativeBody.Half(0).z-foot.z;
                    rawPeak=Mathf.Max(rawPeak,raw);
                    footPeak=Mathf.Max(footPeak,entry);
                    if(body.OpenLeadTime>0)shifts++;
                    path.WriteLine($"{key},{frame-1},{hip.x:F6},{rig.Pos[0].y:F6},{hip.z:F6},{hip.magnitude:F6},{rig.Pos[12].y:F6},{body.Support},"+
                        $"{shown:F6},{displaySlot},{raw:F6},{rawSlot},{entry:F6},{rig.Pos[6].y:F6},{rig.Pos[6].y-bound:F6},{front:F6},{body.PartContact(6)},{body.OpenLeadTime:F8}");
                }
            }while(contact<0?car.transform.position.z<=15 && frame<1500:frame-contact<240);
            int steps=contact<0?frame:frame-contact;
            string recovery=!fell?"NA":recovered<0?"not_observed":recovered.ToString();
            string row=$"{key},{impactSpeed:F2},{contact},{hits},{steps},{depth:F6},{rawPeak:F6},{footPeak:F6},{peak:F4},{fell},{ground},{recovery},{shifts},{flags}";
            summary.WriteLine(row);
            Debug.Log("I13 OPEN "+row);
        }
    }
}
