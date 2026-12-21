using System;
using UnityEngine;

namespace Kvartal.I13
{
    public sealed partial class NativeBody
    {
        // Only set by the isolated ARSA matrix. Observe the previous solved substep
        // before entering the next one, after Officer.Apply has completed.
        internal Action P7ArsaBeforePanel;
        internal Vector3? P7ArsaTranslationOnly;

        void ArsaCar(bool moving,Vector3 angular){
            P7ArsaBeforePanel?.Invoke();
            if(moving){
                if(P7ArsaTranslationOnly is Vector3 speed){
                    // Remove both spin and its contribution at the two box centres.
                    angular=Vector3.zero;
                    for(int k=10;k<26;k+=13){
                        boxes[k]=speed.x;boxes[k+1]=speed.y;boxes[k+2]=speed.z;
                    }
                }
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
