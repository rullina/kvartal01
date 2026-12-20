using System;
using UnityEngine;

namespace Kvartal.I13
{
    public sealed partial class NativeBody
    {
        void OpenCar(bool moving,Vector3 angular){
            Check(nm_world_set_boxes(w,boxes,2));
            if(moving){
                // Angular velocity is an axial vector under the Y/Z reflection.
                spins[0]=spins[3]=-angular.x;spins[1]=spins[4]=-angular.z;spins[2]=spins[5]=-angular.y;
                Check(nm_world_set_box_spins(w,spins,2));
            }
        }
        void OpenStep(float seconds){
            Check(nm_agent_step(a,w,seconds));
            if(nm_agent_get_part_transforms(a,raw,21)!=21) throw new Exception("Open++ pose");
            Check(nm_agent_support_status(a,telemetry,16));
            Support=telemetry[1]>0;
        }
    }
}
