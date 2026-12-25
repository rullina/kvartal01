using System.IO;
using UnityEngine;

namespace Kvartal.I13
{
    public partial class Bench
    {
        // Same seed, input and chassis clock. Only the adapter changes after the sweep.
        bool study,movingCar;
        StreamWriter samples;
        bool Moving=>study?pair==3:!auto&&movingCar;
        string Variant=>Moving?"moving":study&&pair==2?"split":"baseline";
        void BeginStudy(){
            samples=new StreamWriter(Path.Combine(Folder,"segments.csv"));
            samples.WriteLine("case,engine,variant,frame,sub,steps,hip_changed,slot,part,box,display_m,raw_m,flags_sdk,car_z,hip_z");
        }
        void StudyStep(Pose start,Pose end,Rigidbody rb){
            int count=Moving || pair==2?4:1;
            for(int n=1;n<=count;n++){
                float u=(float)n/count;
                var pose=n==count?end:new Pose(Vector3.Lerp(start.position,end.position,u),
                                               Quaternion.Slerp(start.rotation,end.rotation,u));
                var com=pose.position+pose.rotation*rb.centerOfMass;
                body.Car(pose,origin,rb.linearVelocity,rb.angularVelocity,com,Moving);
                Vector3 hip=body.P[0];
                body.Step(dt/count);
                rig.Apply(body,origin,0,0);
                if(!study)continue;
                // LEAD banks small dt. A repeated pose is a sample, not another solved contact.
                bool changed=!hip.Equals(body.P[0]);
                var inverse=Quaternion.Inverse(pose.rotation);
                for(int i=0;i<rig.Pos.Length;i++){
                    var shown=inverse*(rig.Pos[i]-pose.position);
                    var raw=inverse*(origin+body.RawPoint(i)-pose.position);
                    for(int j=0;j<2;j++){
                        float a=PanelDepth(shown,j),b=PanelDepth(raw,j);
                        // Keep a pelvis reference on every call, even after leaving the vehicle.
                        if((i!=0 || j!=0) && a<-.18f && b<-.18f)continue;
                        samples.WriteLine($"{Cases[trial]},{body.Name},{Variant},{frame},{n},{count},{changed},{i},{body.Part(i)},{j},{a:F6},{b:F6},{body.PartContact(i)},{pose.position.z:F5},{rig.Pos[0].z:F5}");
                    }
                }
            }
        }
    }
}
