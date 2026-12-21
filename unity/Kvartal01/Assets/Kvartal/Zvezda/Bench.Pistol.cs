using UnityEngine;
using Kvartal.Contracts;
using Kvartal.DemoPistol;
using Kvartal.Core.Ballistics;

namespace Kvartal.I13
{
    public partial class Bench
    {
        void ResetPistol(){
            pistolWaitForAimRelease = true;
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
            float pitchBeforeShot = pitch, yawBeforeShot = yaw;
            string result=gun.BenchStep(cmd.fire,cmd.hold,cmd.reload,dt);
            if (pistolTrace) TracePistolTick(cmd, result, pitchBeforeShot, yawBeforeShot);
            if(!auto && (cmd.fire||cmd.reload||frame%120==0))Debug.Log("I13 INPUT frame="+frame+" pos="+player.position+" view="+view.transform.forward+
                " fire="+cmd.fire+" aim="+gun.IsAiming+" r="+cmd.reload+" result="+result+" mag="+gun.Magazine+" reserve="+gun.Reserve);
            if(cmd.fire){if(action<0)action=frame;trace+=" trigger@"+frame+"="+ammo+">"+gun.Magazine;}
        }
        // Called once per input frame, before recording the command for replay.
        partial void PistolInput(ref Vector2 motion,ref bool fire,ref bool hold);
    }
}
