#if KVARTAL_ONE_MAP
using System;
using System.Collections;
using Kvartal.DemoCompare.Contracts;
using Kvartal.DemoCompare.BackendOpen;
using Kvartal.Vehicles.Pilot;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Kvartal.Game
{
    public sealed partial class KvartalGame
    {
        public readonly SchoolFixtures[] Road = new SchoolFixtures[4];
        // Session-only. Retain both vehicles, wheel contacts, route and suit order.
        internal int RoadEngine { get; private set; }
        internal static int RoadBackend(int selection,int index) =>
            selection==0 ? index%2+1 : selection;

        internal bool RoadInUse => RoadActive && (Range.Pilot.IsDriving ||
            roadCar.linearVelocity.sqrMagnitude>.49f || roadPatrol.linearVelocity.sqrMagnitude>.49f ||
            Array.Exists(Road,a=>a.Pinned || a.Dragging));

        internal void SelectRoadEngine(int engine)
        {
            if (engine==RoadEngine) return;
            if (engine<0 || engine>2) throw new ArgumentOutOfRangeException(nameof(engine));
            if (RoadInUse)
                throw new InvalidOperationException("Road actors are in use");
            int prior=RoadEngine;
            RoadEngine=engine;
            if (!RoadActive) return;
            try { ResetRoad(); }
            catch { RoadEngine=prior; ResetRoad(); throw; }
        }

        public SchoolFixtures[] NativeActors { get; private set; } = new SchoolFixtures[7];
        internal bool RoadActive => Road[0] && Road[0].Visible;
        internal int RoadHits { get; private set; }
        string roadLast="Разгон от Нивы";
        int latestWheelActor = -1;
        internal int RoadTyreActors
        {
            get
            {
                int count=0;
                foreach(var actor in Road)
                    if (actor && actor.Visible && actor.TyreSteps>0) count++;
                return count;
            }
        }
        internal void RecordTyre(int id) => latestWheelActor=id;
        internal string RoadReport
        {
            get
            {
                string contact=roadLast;
                if(latestWheelActor>=0 && Road[latestWheelActor] is SchoolFixtures actor && actor.Visible && actor.TyreSteps>0)
                    contact=$"№{latestWheelActor+1}  {actor.Engine}  ·  пик {actor.MaxTyreLoad*.001:F1} кН";
                return $"Кузов   {RoadHits}      Под шинами   {RoadTyreActors}/{Road.Length}\n{contact}\nF9   Вернуть людей     F7   Модули";
            }
        }
        Rigidbody roadCar, roadPatrol;
        internal Rigidbody PatrolBody => roadPatrol;

        void SetupRoad(TavdaWorld world,NivaPilotCar first,NivaPilotCar second)
        {
            roadCar=first.GetComponent<Rigidbody>();
            roadPatrol=second.GetComponent<Rigidbody>();
            nivaSupport=BindRoadWheels(first,roadCar);
            patrolSupport=BindRoadWheels(second,roadPatrol);

            Array.Copy(Lanes, NativeActors, Lanes.Length);
            var points=OneMapRoute.Build(world,out int park);
            for(int i=0;i<Road.Length;i++)
            {
                var p=Vector3.Lerp(points[park-i/2],points[park-1-i/2],i%2==0 ? .54f : .96f);
                var actor=gameObject.AddComponent<SchoolFixtures>();
                Road[i]=NativeActors[Lanes.Length+i]=actor;
                actor.SetupDriverTest(this,world,i,world.Street(p.x,p.z));
            }
        }
        internal void ToggleRoad()
        {
            ClearRoadWheels();
            bool active=RoadActive;
            foreach(var a in Road)
                if(active) a.StowRoad(); else a.SpawnRoad();
            latestWheelActor=-1;
            RoadHits=0;
            roadLast="Разгон от Нивы";
        }
        internal void ResetRoad()
        {
            ClearRoadWheels();
            foreach(var a in Road) a.SpawnRoad();
            latestWheelActor=-1;
            RoadHits=0;
            roadLast="Группа восстановлена";
        }
        internal Rigidbody NearbyCar(Vector3 pelvis)
        {
            Rigidbody selected=null;
            float best=5.75f*5.75f;
            Consider(roadCar);
            Consider(roadPatrol);
            return selected;
            void Consider(Rigidbody car)
            {
                if (!car || !car.gameObject.activeInHierarchy || car.isKinematic) return;
                float d=(car.position-pelvis).sqrMagnitude;
                if (d>=best) return;
                selected=car;
                best=d;
            }
        }
        internal void RecordImpact(string engine,float speed)
        {
            latestWheelActor=-1;
            RoadHits++;
            roadLast=$"{engine}   ·   {speed*3.6f:F0} км/ч";
        }
    }

    public sealed partial class SchoolFixtures
    {
        bool RoadUnit;
        int roadId;
        Vector3 roadOrigin;
        Vector2 sampledGround;
        internal float MinRoadHeight { get; private set; }

        // Keep native gravity and contacts on the local plane. Follow the baked
        // terrain under a displaced actor, never the hood, the wheels or debris.
        void TrackRoadSurface(NativeSnapshot frame)
        {
            if (!RoadUnit) return;
            foreach (var part in frame.Parts)
            {
                if (part.PartId!=0) continue;
                var p=part.Position;
                if (backend is OpenBackend open) open.FollowGround(p);
                MinRoadHeight=Mathf.Min(MinRoadHeight,p.Y);
                var flat=new Vector2(lane.x+p.X,lane.z+p.Z);
                if (!Held && (flat-sampledGround).sqrMagnitude>.04f)
                {
                    sampledGround=flat;
                    if (world.Ground(flat,out var ground)) lane.y=ground.y;
                }
                return;
            }
        }
        internal int CarHits {get;private set;}
        internal float BodyTravel {get;private set;}
        Vector3 firstChest;
        internal void SetupDriverTest(KvartalGame game,TavdaWorld city,int index,Vector3 origin)
        {
            RoadUnit=true;
            roadId=index;
            roadOrigin=origin;
            range=game.Range;
            owner=game;
            world=city;
            lane=origin;
            standRoot=new GameObject("Дорога "+(index+1)).transform;
            SpawnRoad();
        }

        internal void StowRoad()
        {
            EndRoadTrace();
            wheelFrame=null;
            Stow();
        }

        internal void SpawnRoad()
        {
            EndRoadTrace();
            wheelFrame=null;
            standRoot.gameObject.SetActive(true);
            lane=roadOrigin;
            sampledGround=new Vector2(lane.x,lane.z);
            MinRoadHeight=float.PositiveInfinity;
            Civilian=roadId==0 || roadId==3;
            SelectLane(KvartalGame.RoadBackend(owner.RoadEngine,roadId));
            firstChest=Part(AimPart(false,true)).position;
            ResetLoad();
            BodyTravel=0;
            CarHits=0;
            Debug.Log($"KV-ROAD READY id={roadId} engine={Engine} at={lane:F2} civilian={Civilian}");
        }

        void TintClothes()
        {
            if(!Civilian && (!RoadUnit || roadId!=1) || !RoadUnit && Slot==2) return;
            var tint=!Civilian ? new Color(.27f,.51f,.95f) : RoadUnit && roadId==3 ? new Color(.3f,.95f,.77f) : new Color(1f,.38f,.19f);
            var block=new MaterialPropertyBlock();
            foreach(var r in fitted.Renderers)
            {
                var mats=r.sharedMaterials;
                for(int i=0;i<mats.Length;i++)
                {
                    string key=(mats[i].name+" "+r.name).ToLowerInvariant();
                    if(!Civilian && (key.Contains("vest") || key.Contains("pant")) || key.Contains("shirt") || key.Contains("cloth") || key.Contains("upper") || key.Contains("top_"))
                    {
                        block.SetColor("_BaseColor",tint);
                        r.SetPropertyBlock(block,i);
                    }
                }
            }
        }

    }
}
namespace Kvartal.Game.Checks
{
    public sealed partial class GameReplay
    {
        IEnumerable DriveContacts(KvartalGame game,Vector3[] route,int park,bool patrol)
        {
            foreach(var key in new[]{Key.F7,Key.T}) foreach(var step in KeyTap(key,10)) yield return step;
            Expect(!game.RoadActive,"road off");
            foreach(var key in new[]{Key.T,Key.F7}) foreach(var step in KeyTap(key,10)) yield return step;
            Expect(game.RoadActive,"road on");
            foreach(var step in VisitStop(patrol ? 8 : 7)) yield return step;
            foreach(var step in KeyTap(Key.E,35)) yield return step;
            Expect(pilot.IsDriving && pilot.ActiveCar==(patrol ? guide.Patrol : guide.Niva) && game.RoadHits==0,"stationary contact");
            Photo("driver");
            int contactFrames=0;
            foreach(var tick in WheelTo(route,park-1,park-3,false))
            {
                if(game.RoadHits>=1 && !roadPhoto){ Photo("bump");roadPhoto=true; }
                if(game.RoadHits>=1 && ++contactFrames==20) Photo("hood");
                if(game.RoadHits>=1 && contactFrames==54) Photo("contact");
                yield return tick;
            }
            int moved=0;
            foreach(var actor in game.Road)
            {
                Debug.Log($"KV-ROAD MOTION engine={actor.Engine} contacts={actor.CarHits} move={actor.BodyTravel:F3}");
                if(actor.CarHits==1 && actor.BodyTravel>.09f && actor.Life<100) moved++;
            }
            Expect(moved==4 && game.RoadHits==4,"native road impacts "+moved);
            foreach(var unit in game.Road)
                Debug.Log(FormattableString.Invariant($"KV-HULL engine={unit.Engine} native={unit.VehicleSteps} surface={unit.SurfaceTicks} deep={unit.Deepest:F3} high={unit.PeakHeight:F3}"));
            for(int wait=0;wait<960;wait++)
            {
                bool settled=true;
                foreach(var unit in game.Road)
                    settled &= unit.UnableToStand ? unit.Pose.Grounded : unit.Pose.Standing && unit.Recovered;
                if(wait>120 && settled) break;
                Type();
                yield return null;
            }
            foreach(var actor in game.Road)
            {
                Debug.Log($"KV-ROAD AFTER engine={actor.Engine} alive={actor.Alive} fell={actor.Fell} standing={actor.Pose.Standing} prone={actor.Pose.Grounded} severe={actor.UnableToStand} hip={actor.Pose.Pelvis.Y:F2} chest={actor.Pose.Chest.Y:F2} up={actor.Pose.TorsoUp:F2} feet={actor.Pose.FootY:F2} offset={actor.Pose.SupportOffset:F2} tick={actor.Pose.Tick} hipPos={actor.Part(0).position:F2} vehicle={game.NearbyCar(actor.Part(0).position)!=null} tyreSteps={actor.TyreSteps} balance={actor.RoadBalanceSteps}");
            }
            foreach (var actor in game.Road)
            {
                Expect(actor.VehicleSteps>0 && actor.SurfaceTicks>0 && actor.Deepest<.05f,"hull contact");
                Expect(actor.Fell && actor.Alive && (actor.UnableToStand ? actor.Pose.Grounded : actor.Pose.Standing && actor.Recovered),
                    "road fall and recovery "+actor.Engine);
                Expect(actor.CarHits==1 && actor.Fired==0,"duplicate impact or attack on driver");
            }
            foreach(var step in KeyTap(Key.F9,24)) yield return step;
            Expect(game.RoadHits==0 && pilot.IsDriving,"driver reset");
            foreach(var actor in game.Road) Expect(actor.CarHits==0 && actor.Alive && actor.Life>=99,"reset actor");
            Debug.Log($"KV-ROAD PASS actors=4 engines={(game.RoadEngine==0?2:1)} driverReset=True");
        }
        bool roadPhoto;
    }
}
#endif
