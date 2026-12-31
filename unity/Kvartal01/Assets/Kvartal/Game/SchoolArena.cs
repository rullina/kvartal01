#if KVARTAL_ONE_MAP
using System;
using System.Collections.Generic;
using Kvartal.DemoCompare.ActorView;
using Kvartal.DemoCompare.Contracts;
using Kvartal.DemoCompare.RoomRuntime;
using Kvartal.Vehicles.Pilot;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Kvartal.Game
{
    public sealed partial class KvartalGame
    {
        internal SchoolArenaProfile PhysicsProfile { get; private set; }
        internal ArenaSettings Arena => PhysicsProfile.Active;
        internal int GroupCount => NativeActors.Length - Lanes.Length - Road.Length;
        internal SchoolFixtures GroupAt(int index) => NativeActors[Lanes.Length + Road.Length + index];
        internal Vector3 GroupEntry { get; private set; }
        internal bool InGroup
        {
            get
            {
                if (GroupCount<=0) return false;
                var player=Range.Pilot.PlayerPosition;
                if ((player-GroupEntry).sqrMagnitude<13*13) return true;
                for(int i=0;i<GroupCount;i++)
                    if ((player-GroupAt(i).Lane).sqrMagnitude<36) return true;
                return false;
            }
        }
        internal bool MoveToGroup;
        internal int LaunchCarFrame=-1;
        internal SchoolArenaPanel ArenaPanel;
        internal readonly RoomHitFeedback.VolumePool HitVolumes = new();

        void InstallArena(CourtyardMenuActions menu)
        {
            GroupEntry=Range.Pilot.District.Street(1280,-384)+Vector3.up*.09f;
            BuildGroup();
            ApplyShared();
            menu.ConfigurePhysics=parent => ArenaPanel ??= new SchoolArenaPanel(this,parent);
            menu.SavePhysics=()=> ArenaPanel==null || ArenaPanel.Commit();
        }

        void ApplyShared()
        {
            roadCar.mass=Arena.carMass;
            BloodStyle.Use(Arena);
            BloodStyle.Viewer=Range.View.transform;
            if (Arena.hideHitBlood)
                foreach (var actor in NativeActors) if (actor) actor.HideBlood();
        }

        internal void ApplyArena(ArenaSettings previous) => ApplyArena(previous,RoadEngine);

        internal void ApplyArena(ArenaSettings previous,int roadEngine,int[] presets=null)
        {
            ApplyShared();
            bool bodies = previous.civilianMass!=Arena.civilianMass || previous.armoredMass!=Arena.armoredMass ||
                JsonUtility.ToJson(previous.arsa)!=JsonUtility.ToJson(Arena.arsa) ||
                JsonUtility.ToJson(previous.open)!=JsonUtility.ToJson(Arena.open);
            if (bodies || presets!=null)
                for (int i=0;i<Lanes.Length;i++)
                {
                    int preset=presets?[i] ?? 0;
                    if (bodies || Lanes[i].Preset!=preset) Lanes[i].ApplyProfile(preset);
                }
            if (bodies || previous.arsaCivilians!=Arena.arsaCivilians || previous.arsaArmored!=Arena.arsaArmored ||
                previous.openCivilians!=Arena.openCivilians || previous.openArmored!=Arena.openArmored)
                BuildGroup();
            if (roadEngine!=RoadEngine) SelectRoadEngine(roadEngine);
            else if (bodies && RoadActive) ResetRoad();
            Debug.Log($"KV-ARENA APPLY rebuild={bodies} group={GroupCount} car={roadCar.mass:F1}");
        }

        internal void BuildGroup()
        {
            ReleaseGroup();
            groupCaption=null;
            var city=Range.Pilot.District;
            int keep=Lanes.Length+Road.Length;
            var next=new List<SchoolFixtures>(keep+SchoolArenaProfile.Count(Arena));
            for (int i=0;i<keep;i++) next.Add(NativeActors[i]);
            int slot=0;
            try
            {
                Add(1,true,Arena.arsaCivilians);
                Add(1,false,Arena.arsaArmored);
                Add(2,true,Arena.openCivilians);
                Add(2,false,Arena.openArmored);
            }
            catch
            {
                for (int i=keep;i<next.Count;i++) next[i].RemoveMember();
                throw;
            }
            for (int i=keep;i<NativeActors.Length;i++) NativeActors[i].RemoveMember();
            NativeActors=next.ToArray();
            Debug.Log($"KV-ARENA GROUP c1={Arena.arsaCivilians} a1={Arena.arsaArmored} c2={Arena.openCivilians} a2={Arena.openArmored} total={GroupCount} at={GroupEntry:F1}");

            void Add(int engine,bool civilian,int count)
            {
                for (int j=0;j<count;j++)
                {
                    var member=gameObject.AddComponent<SchoolFixtures>();
                    int id=next.Count;
                    next.Add(member);
                    Vector3 at;
                    do
                    {
                        if(slot>=156) throw new InvalidOperationException("Для группы недостаточно места");
                        int row=slot/10, col=slot%10;
                        float x=1280+((col%2==0 ? 1:-1)*((col+1)/2))*1.38f+(row%2)*.48f;
                        at=city.Street(x,-390-row*2.05f)+Vector3.up*.08f;
                        slot++;
                    }
                    while(Physics.CheckCapsule(at+Vector3.up*.33f,at+Vector3.up*1.48f,.30f,
                        NivaPilotCar.RoadMask,QueryTriggerInteraction.Ignore));
                    int armored=engine==1 ? Arena.arsaArmored : Arena.openArmored;
                    member.SetupGroup(this,id,engine,civilian,at,ArenaResponse.Number(civilian,j,armored));
                }
            }
        }
        internal void ArenaShortcuts(Keyboard k)
        {
            var pilot=Range.Pilot;
            GroupInput(k);
            if (pilot.IsDriving)
            {
                if (k.kKey.wasPressedThisFrame && LaunchCarFrame!=Time.frameCount &&
                    pilot.ActiveCar && pilot.ActiveCar.Speed<.7f)
                {
                    var body=pilot.ActiveCar.GetComponent<Rigidbody>();
                    body.linearVelocity=body.transform.forward*(Arena.carRamSpeed/3.6f);
                    LaunchCarFrame=Time.frameCount;
                    Debug.Log($"KV-ARENA DRIVE speed={body.linearVelocity.magnitude*3.6f:F1}");
                }
                return;
            }
            if (!pilot.CanUseWeapon) return;
            if (k.kKey.wasPressedThisFrame || MoveToGroup)
            {
                MoveToGroup=false;
                if (GroupCount>0 && Focus.Visit(GroupEntry,180,4))
                {
                    SelectStation(1);
                    Debug.Log($"KV-ARENA VISIT units={GroupCount}");
                }
            }
        }
    }

    public sealed partial class SchoolFixtures
    {
        internal bool GroupMember { get; private set; }
        internal float ConfiguredMass { get; private set; }
        internal float ConfiguredStrength { get; private set; }
        RoomHitFeedback arenaFx;
        static bool warnedArt;
        static bool arenaFxReady => Resources.Load<Shader>("DemoCompareActor319/C2Surface") &&
            Resources.Load<Shader>("DemoCompareActor319/Wound");
        bool sleeping;
        int arenaNumber;
        ArenaResponse response;
        internal void SetupGroup(KvartalGame game,int id,int engine,bool civilian,Vector3 origin,int number)
        {
            owner=game;
            range=game.Range;
            world=range.Pilot.District;
            GroupMember=true;
            arenaNumber=number;
            Civilian=civilian;
            Slot=id;
            lane=origin;
            DismembermentEnabled=game.Lanes[0].DismembermentEnabled;
            standRoot=new GameObject("Группа "+(id-6)).transform;
            SelectLane(engine);
        }

        internal void RemoveMember()
        {
            enabled=false;
            Stow();
            Destroy(this);
        }

        internal void ApplyProfile(int preset=0)
        {
            Preset=preset;
            if (Visible) ResetLane();
        }

        void TuneBody()
        {
            // Presets may change one actor's strength but must never mutate shared data.
            var config=owner.Arena;
            if (Preset!=0) config=SchoolArenaProfile.Copy(config);
            var body=config.Body(!Civilian);
            if (Preset!=0)
            {
                body.arsa.muscle=Mathf.Clamp(body.arsa.muscle*Strength,.25f,2f);
                body.open.strength=Mathf.Clamp(body.open.strength*Strength,.1f,3f);
            }
            if (GroupMember) body.recoveryDelay=ArenaResponse.Delay(arenaNumber,Arsa);
            response=new ArenaResponse(Arsa,!Civilian,body.mass,GroupMember ? arenaNumber : Slot);
            Require(Body.Tune(body));
            ConfiguredMass=body.mass;
            ConfiguredStrength=Arsa ? body.arsa.muscle : body.open.strength;
            sleeping=false;
            if (!GroupMember)
                Debug.Log(FormattableString.Invariant($"KV-ARENA NATIVE engine={backend.BackendId} civilian={Civilian} kg={ConfiguredMass:F5} strength={ConfiguredStrength:F3} substeps={body.arsa.substeps} floor={(Arsa?body.arsa.floorFriction:body.open.floorFriction):F3}"));
        }

        static HitKind Category(VisualSlot slot)
        {
            switch (slot)
            {
                case VisualSlot.Head:
                case VisualSlot.Neck:
                    return HitKind.Head;
                case VisualSlot.LeftUpperArm:
                case VisualSlot.LeftForearm:
                case VisualSlot.LeftHand:
                case VisualSlot.RightUpperArm:
                case VisualSlot.RightForearm:
                case VisualSlot.RightHand:
                    return HitKind.Arm;
                case VisualSlot.LeftThigh:
                case VisualSlot.LeftShin:
                case VisualSlot.LeftFoot:
                case VisualSlot.RightThigh:
                case VisualSlot.RightShin:
                case VisualSlot.RightFoot:
                    return HitKind.Leg;
                default:
                    return HitKind.Torso;
            }
        }

        HitKind Classify(VisualSlot slot,bool knife,Vector3 from,Vector3 direction)
        {
            if (knife) return HitKind.Knife;
            var part=Category(slot);
            if (Civilian) return part;
            if (part==HitKind.Head) return HitKind.Helmet;
            if (part==HitKind.Torso)
            {
                if (fitted.TrySkin(from-direction*.4f,direction,.8f,out var hit))
                    return hit.Zone==HitZone.Plate ? HitKind.Plate : HitKind.Vest;
                return slot==VisualSlot.Chest ? HitKind.Plate : HitKind.Vest;
            }
            return part;
        }

        internal void HideBlood() => arenaFx?.ClearBlood();

        // Shafts bypass Surface. Use only their original segment, never a longer ray through cover.
        SkinHit? ShaftSkin(int id,Vec3 a,Vec3 b,Vector3 point,float limit)
        {
            var start=Scene(a);
            var ray=Scene(b)-start;
            if (fitted!=null && ray.sqrMagnitude>1e-8f &&
                fitted.TrySkin(start,ray.normalized,Mathf.Min(ray.magnitude,limit),out var skin) &&
                skin.Part==id && !PartDetached(id) && (skin.Point-point).sqrMagnitude<=.16f)
                return skin;
            return null;
        }

        void NativeFeedback(Vector3 point,int id,Vector3 direction,bool armor,bool through,SkinHit? visual)
        {
            if(fitted==null || direction.sqrMagnitude<.001f) return;
            // A missing visual effect must never abort a native hit.
            if (!arenaFxReady)
            {
                if(!warnedArt) Debug.LogWarning("KV-ARENA missing contact shaders");
                warnedArt=true;
                return;
            }
            arenaFx ??= new RoomHitFeedback(dots.transform,lane.y-.08f,true,owner.HitVolumes);
            var hit=visual ?? new SkinHit(point,-direction,0,id,armor?HitZone.SoftArmor:HitZone.Open,-1);
            if (!Civilian && hit.Zone!=HitZone.Open) armor=true;
            arenaFx.Play(hit.Point,hit.Normal,armor);
            string effect=armor ? "armor" : "off";
            if (!armor && !owner.Arena.hideHitBlood)
            {
                float floor=world.Ground(new Vector2(hit.Point.x,hit.Point.z),out var surface)
                    ? surface.y : RoadUnit ? lane.y : lane.y-.08f;
                effect=arenaFx.Bleed(fitted,hit,direction,through,floor);
            }
            Debug.Log($"KV-ARENA FX hit={visual.HasValue} armor={armor} own={BloodStyle.Own} effect={effect} slot={Slot}");
        }

        bool RestingGroup()
        {
            if (!GroupMember) return false;
            arenaFx?.Draw();
            if (Hits!=0 || Held || CarHits!=0 || dragging || Provoked || reacting || response.Active) return false;
            if (!sleeping && native.Tick>=30 && Pose.Standing) sleeping=true;
            return sleeping && vehicle==null && !owner.NearbyCar(Scene(Pose.Pelvis));
        }
    }
}
#endif
