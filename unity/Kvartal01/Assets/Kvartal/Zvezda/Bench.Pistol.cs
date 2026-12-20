using System;
using UnityEngine;
using Kvartal.Contracts;
using Kvartal.DemoPistol;
using Kvartal.Core.Ballistics;

namespace Kvartal.I13
{
    public partial class Bench
    {
        void ResetPistol(){
            var obj=new GameObject("D1");
            obj.AddComponent<D1View>().artPrefab=gunTemplate;
            gun=obj.AddComponent<D1Session>();gun.BenchSeed=seed;
            gun.BindGameplay(view,player,(1<<8)|(1<<9),new PlayerHealth());
            gun.CameraKick+=kick=>{pitch+=kick.x;yaw+=kick.y;};
            gun.HitLanded+=hit=>{if(!hit.IsTarget && hit.Collider is UnityBulletCollider c && c.Collider.gameObject==cover) obstacle=true;};
        }
        void Shot(int i,BulletHitInfo hit){
            Mark(gun.Shots,i,UnityAxes.ToUnity(hit.Velocity).normalized*7.5f,(int)hit.Damage);
        }
        void PistolTick(Cmd cmd){
            Physics.SyncTransforms();int ammo=gun.Magazine;
            string result=gun.BenchStep(cmd.fire,cmd.hold,cmd.reload,dt);
            if(!auto && (cmd.fire||cmd.reload||frame%120==0))Debug.Log("I13 INPUT frame="+frame+" pos="+player.position+" view="+view.transform.forward+
                " fire="+cmd.fire+" aim="+gun.IsAiming+" r="+cmd.reload+" result="+result+" mag="+gun.Magazine+" reserve="+gun.Reserve);
            if(cmd.fire){if(action<0)action=frame;trace+=" trigger@"+frame+"="+ammo+">"+gun.Magazine;}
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
        // Called once per input frame, before recording the command for replay.
        partial void PistolInput(ref Vector2 motion,ref bool fire,ref bool hold);
    }
}
