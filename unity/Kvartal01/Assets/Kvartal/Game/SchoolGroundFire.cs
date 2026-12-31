#if KVARTAL_ONE_MAP
using System;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.DemoPistol;
using UnityEngine;

namespace Kvartal.Game
{
    public sealed partial class SchoolFixtures
    {
        GameObject weapon,plate;
        Vector3 muzzleOffset;
        long nextShot;
        int Hand => mode==1 ? 10 : 20;
        internal int Fired { get; private set; }
        internal int Confirmed { get; private set; }
        const string Training="range-prone",Hostile="fighter-prone";
        internal bool Provoked {get;set;}
        bool HostileMode => owner.GroundReturn && Provoked && !Civilian;
        string Shooter => Hostile+(RoadUnit ? roadId+3 : Slot);
        static bool PlayerHit(BulletHitInfo hit) => hit.Collider is UnityBulletCollider receiver &&
            receiver.Target is Kvartal.DemoReactions.D2HealthReceiver;

        void ResetFire()
        {
            if (range && range.Simulation!=null) range.Simulation.HitLanded-=OnTrainingHit;
            if (plate) { plate.SetActive(false); Destroy(plate); }
            if (weapon) { weapon.SetActive(false); Destroy(weapon); }
            weapon=plate=null;
            Provoked=false;
            nextShot=0;
            Fired=Confirmed=0;
        }

        void OnTrainingHit(BulletHitInfo hit)
        {
            if ((hit.Source==Training && plate && hit.Collider is UnityBulletCollider c && c.Collider.gameObject==plate) ||
                (hit.Source==Shooter && PlayerHit(hit)))
            {
                Confirmed++;
                Debug.Log($"KV-GROUND HIT engine={backend.BackendId} confirmed={Confirmed} grounded={Pose.Grounded}");
            }
        }

        void DrawSidearm()
        {
            var artRoot=range.CompanionGear;
            if (!artRoot || !artRoot.TryGetComponent(out D1View view) || !view.pistol)
                throw new InvalidOperationException("Missing school sidearm");
            weapon=new GameObject("Пистолет");
            weapon.transform.SetParent(dots.transform,false);
            var pistol=Instantiate(view.pistol,weapon.transform,false).transform;
            pistol.localPosition=Vector3.zero;
            pistol.localRotation=Quaternion.Inverse(artRoot.transform.rotation)*view.pistol.transform.rotation;
            pistol.localScale=view.pistol.transform.lossyScale;
            pistol.gameObject.SetActive(true);
            Bounds bounds=default;
            bool any=false;
            foreach(var mesh in pistol.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mesh.sharedMesh) continue;
                var b=mesh.sharedMesh.bounds;
                for (int i=0;i<8;i++)
                {
                    var sign=new Vector3((i&1)*2-1,(i&2)-1,(i&4)/2-1);
                    Vector3 point=weapon.transform.InverseTransformPoint(mesh.transform.TransformPoint(
                        b.center+Vector3.Scale(b.extents,sign)));
                    if (any) bounds.Encapsulate(point); else bounds=new Bounds(point,Vector3.zero);
                    any=true;
                }
            }
            if (!any || bounds.size.z<=0) throw new InvalidOperationException("Invalid pistol mesh");
            float scale=.18f/bounds.size.z;
            pistol.localScale*=scale;
            pistol.localPosition=new Vector3(0,.028f,.033f)-bounds.center*scale;
            muzzleOffset=new Vector3(0,.028f+bounds.extents.y*scale-.016f,.14f);
            nextShot=native.Tick+38;
            range.Simulation.HitLanded+=OnTrainingHit;
            if (RoadUnit || GroupMember) return;
            plate=Box("Мишень",lane+new Vector3(1.16f,.84f,4.4f),new Vector3(.53f,.72f,.065f),accent);
            plate.AddComponent<BulletSurface>().surface=SurfaceKinds.Metal;
            var pole=Box("Стойка",plate.transform.position-Vector3.up*.62f,new Vector3(.055f,.56f,.055f),slate);
            pole.transform.SetParent(plate.transform,true);
        }

        void GroundCombat()
        {
            if (Civilian || (!HostileMode && (RoadUnit || GroupMember || !owner.TargetDrill)) || !NearStand || range.Pilot.IsDriving ||
                range.Health.IsDowned || !ReplayWindow.Focused)
            {
                if (weapon && weapon.activeSelf) weapon.SetActive(false);
                if (plate && plate.activeSelf) plate.SetActive(false);
                return;
            }
            if (!weapon) DrawSidearm();
            if (!weapon.activeSelf) weapon.SetActive(true);
            bool hostile=HostileMode;
            if (plate && plate.activeSelf==hostile) plate.SetActive(!hostile);
            Vector3 target=hostile ? range.Feet.position+Vector3.up*.97f : plate.transform.position;
            Vector3 chest=Part(AimPart(false,true)).position;
            Vector3 hand=Part(Hand).position;
            Vector3 aim=(target-chest).normalized;
            Vector3 elbowSide=Vector3.Cross(Vector3.up,aim).normalized;
            Vector3 desired=Pose.Grounded
                ? chest+aim*.31f+elbowSide*.18f+Vector3.up*.26f
                : chest+aim*.46f+elbowSide*.12f+Vector3.up*.10f;
            if (native.Tick!=lastAssist)
            {
                lastAssist=native.Tick;
                Assist(Hand,Vector3.ClampMagnitude((desired-hand)*(Pose.Grounded?1.15f:1.65f),.85f));
                int support=mode==1 ? 7 : 16;
                var reach=hand-elbowSide*.08f-Vector3.up*.035f;
                Assist(support,Vector3.ClampMagnitude((reach-Part(support).position)*1.35f,.72f));
                int head=AimPart(false,false);
                if (Part(head).position.y<lane.y+.26f)
                    Assist(head,(Vector3.up+aim*.32f)*.55f);
            }
            var root=weapon.transform;
            Vector3 grip=fitted.RightGrip-elbowSide*.033f-Vector3.up*.018f;
            root.SetPositionAndRotation(grip,Quaternion.LookRotation(target-grip,Vector3.up));
            Vector3 muzzle=root.TransformPoint(muzzleOffset);
            Vector3 direction=(target-muzzle).normalized;
            float kick=Fired==0 ? 0 : Mathf.Clamp01((nextShot-native.Tick-43)/7f);
            root.rotation=Quaternion.LookRotation(direction,Vector3.up)*Quaternion.Euler(-kick*13f,0,0);
            Reaction=Fired==6 ? "Магазин пуст" : hostile ? "Ответный огонь" : $"Огонь лёжа   {Confirmed}/6";
            if (native.Tick<nextShot || Fired>=6 || Vector3.Dot(aim,direction)<.72f || muzzle.y<lane.y+.075f) return;
            var start=UnityAxes.ToCore(muzzle);
            if (!RaycastExcept(this,start,UnityAxes.ToCore(target),false,out var hit) ||
                hit.Collider is not UnityBulletCollider c ||
                (hostile ? c.Target is not Kvartal.DemoReactions.D2HealthReceiver : c.Collider.gameObject!=plate)) return;
            var shot=range.Simulation.Fire(start,UnityAxes.ToCore(direction)*312f,9.81,.015,
                hostile ? 5 : 0,hostile ? Shooter : Training,true);
            // Preflight and the later ballistic segment can sample different poses.
            shot.Shooter=this;
            shot.FromPlayer=!hostile; // The training lane excludes the observer.
            Services.Sfx.Shot(start,"pistol");
            Fired++;
            Assist(Hand,-direction*.46f+Vector3.up*.17f);
            nextShot=native.Tick+50;
            Debug.Log($"KV-GROUND FIRE engine={backend.BackendId} count={Fired} grounded={Pose.Grounded} hand={hand-lane:F2}");
        }
    }
}
#endif
