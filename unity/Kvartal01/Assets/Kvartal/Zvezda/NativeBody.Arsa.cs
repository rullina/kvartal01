using System;
using UnityEngine;

namespace Kvartal.I13
{
    public sealed partial class NativeBody
    {
        void ArsaCar(bool moving,Vector3 angular){
            if(moving){
                spins[0]=angular.x;spins[1]=angular.y;spins[2]=angular.z;
                if(kv_car_moving(w,boxes,spins)<0)throw new Exception("kv_car_moving");
                movingPanels=true;
            }
            else if(kv_car(w,boxes)<0)throw new Exception("kv_car");
        }
        void ArsaStep(float seconds){
            arsa_world_step(w,seconds);
            if(arsa_world_get_transforms(w,raw,(UIntPtr)147).ToUInt64()!=(movingPanels?133UL:119UL) ||
              arsa_world_get_ragdoll_telemetry(w,telemetry,(UIntPtr)16).ToUInt64()!=16) throw new Exception("ARSA pose");
            Support=telemetry[5]+telemetry[6]>0;
        }
    }
}
