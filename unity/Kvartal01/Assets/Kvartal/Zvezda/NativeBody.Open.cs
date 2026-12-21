using System;
using UnityEngine;

namespace Kvartal.I13
{
    public sealed partial class NativeBody
    {
        // Only the opt-in moving car uses this. Keep the three reference modes intact.
        static readonly bool useSweep = Array.IndexOf(Environment.GetCommandLineArgs(), "-openSweep") >= 0
            && Array.IndexOf(Environment.GetCommandLineArgs(), "-carStudy") < 0;
        internal bool OpenSweep = useSweep;
        internal float OpenLeadTime { get; private set; }

        void OpenCar(bool moving,Vector3 angular){
            OpenLeadTime=0;
            if(moving && OpenSweep && !Support && P[0].y>=.5f){
                // Undo the Y/Z reflection to compare with the last solved pose in Unity axes.
                var rotation=new Quaternion(-boxes[3],-boxes[5],-boxes[4],boxes[6]);
                var center=new Vector3(boxes[0],boxes[2],boxes[1]);
                var speed=new Vector3(boxes[10],boxes[12],boxes[11]);
                var inverse=Quaternion.Inverse(rotation);
                float travel=Vector3.Dot(speed,rotation*Vector3.forward)*Dt;
                float back=Mathf.Max(P7OPENContact.TimeBack(inverse*(P[3]-center),travel),
                                     P7OPENContact.TimeBack(inverse*(P[6]-center),travel));
                if(back>0 && !LowerPanelOccupied(inverse,center-speed*Dt))OpenLeadTime=back;
                // One rigid translation, no change to size, spin, velocity or the real chassis.
                var delta=speed*OpenLeadTime;
                for(int j=0;j<26;j+=13){
                    boxes[j]-=delta.x;boxes[j+1]-=delta.z;boxes[j+2]-=delta.y;
                }
            }
            Check(nm_world_set_boxes(w,boxes,2));
            if(moving){
                // Angular velocity is an axial vector under the Y/Z reflection.
                spins[0]=spins[3]=-angular.x;spins[1]=spins[4]=-angular.z;spins[2]=spins[5]=-angular.y;
                Check(nm_world_set_box_spins(w,spins,2));
            }
        }
        // Do not resample a front crossing while an existing lower-panel contact
        // needs the end pose. Estimate the step start with the same linear sweep.
        bool LowerPanelOccupied(Quaternion inverse,Vector3 start){
            var half=Half(0);
            foreach(var point in P){
                var p=inverse*(point-start);
                if(Mathf.Abs(p.x)<half.x && Mathf.Abs(p.y)<half.y && Mathf.Abs(p.z)<half.z)
                    return true;
            }
            return false;
        }

        void OpenStep(float seconds){
            Check(nm_agent_step(a,w,seconds));
            if(nm_agent_get_part_transforms(a,raw,21)!=21) throw new Exception("Open++ pose");
            Check(nm_agent_support_status(a,telemetry,16));
            Support=telemetry[1]>0;
        }
    }

    public static class P7OPENContact
    {
        // LEAD samples one obstacle pose per 60 Hz step. If the front would pass a
        // foot centre, present the face 2 cm short of that centre, within the foot.
        // The earliest crossing wins. This is a frozen-foot estimate, not CCD.
        public static float TimeBack(Vector3 foot,float travel){
            const float margin=.02f;
            var half=NativeBody.Half(0);
            float crossed=half.z-foot.z;
            if(crossed<=0 || crossed+margin>=travel ||
                Mathf.Abs(foot.x)>=half.x || Mathf.Abs(foot.y)>=half.y)return 0;
            return (crossed+margin)*NativeBody.Dt/travel;
        }
    }
}
