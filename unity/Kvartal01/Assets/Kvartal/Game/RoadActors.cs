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
        // The Niva's lower native box and chassis have the same footprint and floor.
        // Check the solver pose, independent of the interpolated camera and the 5.75 m search.
        static float RoadHullGap(Rigidbody car,SchoolFixtures actor,bool wholeBody,out bool under)
        {
            var inverse=Quaternion.Inverse(car.rotation);
            var half=NivaPilotCar.ColliderSize*.5f;
            float gap=float.PositiveInfinity;
            under=false;
            int count=wholeBody ? actor.PartCount : 2;
            for(int i=0;i<count;i++)
            {
                int part=wholeBody || i==0 ? i : actor.AimPart(false,true);
                var p=inverse*(actor.Part(part).position-car.position)-NivaPilotCar.ColliderCenter;
                float edge=Mathf.Max(Mathf.Abs(p.x)-half.x,Mathf.Abs(p.z)-half.z);
                gap=Mathf.Min(gap,edge);
                // A low pelvis or chest actually under the chassis. Match the hull depth tolerance.
                if(edge<=0 && p.y<=-half.y+.05f) under=true;
            }
            return gap;
        }

        IEnumerable ClearRoadObstruction(KvartalGame game,Rigidbody car,long[] since)
        {
            int mask=0;
            var life=new float[game.Road.Length];
            for(int i=0;i<game.Road.Length;i++)
            {
                var a=game.Road[i];
                life[i]=a.Life;
                float gap=RoadHullGap(car,a,false,out bool under);
                if(since[i]==0 || !under || a.UnableToStand) continue;
                Expect(a.Pose.Tick-since[i]>=120 && a.Fell && a.Alive && a.Pose.Grounded &&
                    !a.Recovered && game.NearbyCar(a.Part(0).position)==car,"sustained road obstruction");
                mask|=1<<i;
                Debug.Log(FormattableString.Invariant($"KV-ROAD BLOCKED id={i} tick={a.Pose.Tick} held={a.Pose.Tick-since[i]} gap={gap:F3} tyres={a.TyreSteps}"));
            }
            if(mask==0)
            {
                Debug.Log("KV-ROAD OBSTRUCTION observed=False");
                yield break;
            }
            // Preserve the original deadline for every unobstructed actor.
            for(int i=0;i<game.Road.Length;i++)
                if((mask&(1<<i))==0)
                {
                    var a=game.Road[i];
                    Expect(a.UnableToStand ? a.Pose.Grounded : a.Pose.Standing && a.Recovered,"unobstructed recovery");
                }

            var start=car.position;
            var forward=car.rotation*Vector3.forward;
            var released=new long[game.Road.Length];
            int brake=0,wait=0,stood=0;
            bool braking=false;
            for(int frame=0;;frame++)
            {
                Expect(pilot.IsDriving && pilot.ActiveCar==guide.Niva && game.RoadHits==4,"road clearance driver or impact");
                bool clear=true, recovered=true;
                for(int i=0;i<game.Road.Length;i++)
                {
                    var a=game.Road[i];
                    Expect(a.CarHits==1 && a.Alive && a.Fired==0 && a.Life>=life[i]-.01f,"additional road injury");
                    if((mask&(1<<i))==0) continue;
                    float gap=RoadHullGap(car,a,false,out _);
                    if(gap<=0) released[i]=0;
                    else if(released[i]==0)
                    {
                        released[i]=a.Pose.Tick;
                        Debug.Log(FormattableString.Invariant($"KV-ROAD CLEAR id={i} tick={a.Pose.Tick} gap={gap:F3} travel={Vector3.Dot(car.position-start,forward):F3}"));
                    }
                    if(a.Pose.Standing || a.Recovered)
                        Expect(gap>0 && released[i]>0 && a.Pose.Tick>released[i],"stood before chassis cleared");
                    float margin=RoadHullGap(car,a,true,out _);
                    if(a.Pose.Standing && a.Recovered && (stood&(1<<i))==0)
                    {
                        stood|=1<<i;
                        Debug.Log(FormattableString.Invariant($"KV-ROAD STAND id={i} tick={a.Pose.Tick} after={a.Pose.Tick-released[i]} anchors={margin:F3} tyres={a.TyreSteps}"));
                    }
                    clear &= margin>.12f && !game.NearbyCar(a.Part(0).position);
                    recovered &= a.Pose.Standing && a.Recovered && !a.UnableToStand;
                }
                if(!braking && clear && Vector3.Dot(car.position-start,forward)>1f) braking=true;
                if(!braking) Expect(frame<360,"Niva did not drive clear");
                else if(car.linearVelocity.magnitude>.09f || brake<20)
                    Expect(++brake<300,"Niva failed to stop after clearance");
                else
                {
                    Expect(clear && guide.Niva.Contacts==4,"obstruction returned after braking");
                    if(recovered)
                    {
                        Debug.Log(FormattableString.Invariant($"KV-ROAD RECOVERED mask={mask} hits={game.RoadHits} travel={Vector3.Dot(car.position-start,forward):F3} wait={wait}"));
                        break;
                    }
                    Expect(++wait<960,"road recovery after clearance");
                }
                Type(braking ? Key.Space : Key.W);
                yield return null;
            }
        }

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
            var niva=!patrol && game.RoadEngine==1 ? guide.Niva.GetComponent<Rigidbody>() : null;
            var since=niva ? new long[game.Road.Length] : null;
            for(int wait=0;wait<960;wait++)
            {
                bool settled=true;
                foreach(var unit in game.Road)
                    settled &= unit.UnableToStand ? unit.Pose.Grounded : unit.Pose.Standing && unit.Recovered;
                if(niva)
                    for(int i=0;i<game.Road.Length;i++)
                    {
                        var a=game.Road[i];
                        RoadHullGap(niva,a,false,out bool under);
                        if(since[i]!=0) Expect(!a.Pose.Standing && !a.Recovered,"stood under parked Niva");
                        if(!under || !a.Pose.Grounded || niva.linearVelocity.magnitude>.15f) since[i]=0;
                        else if(since[i]==0) since[i]=a.Pose.Tick;
                        Expect(game.RoadHits==4 && a.CarHits==1 && a.Fired==0,"repeat contact while parked");
                    }
                if(wait>120 && settled) break;
                Type();
                yield return null;
            }
            if(niva) foreach(var step in ClearRoadObstruction(game,niva,since)) yield return step;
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
