#if KVARTAL_ONE_MAP
using System;
using Kvartal.DemoRange;
using Kvartal.DemoReactions;
using Kvartal.Game.FirstAid;
using Kvartal.Game.Injuries;
using Kvartal.Game.WoundVisuals;
using Kvartal.Vehicles.Pilot;
using UnityEngine;

namespace Kvartal.Game
{
    public sealed partial class KvartalGame
    {
        CourtyardLighting lightRig;
        public D2Encounter Team { get; private set; }
        public SchoolParticipants Pedestrians { get; private set; }
        public Predators.PredatorEncounter Fauna { get; private set; }
        public YarikCompanion Companion { get; private set; }
        public int Station { get; private set; } = -1;
        public const float SquadX=1248, SquadZ=-386, WoodX=1265, WoodZ=-375, AnimalX=1281, AnimalZ=-374;
        public readonly SchoolFixtures[] Lanes=new SchoolFixtures[3];
        public SchoolFixtures Focus {get; private set;}
        int switchFrame=-1;
        bool groundReturn;
        internal bool GroundReturn
        {
            get => groundReturn;
            set
            {
                if (groundReturn==value) return;
                groundReturn=value;
                if (Fauna) Fauna.ClearAttackState();
                foreach(var actor in NativeActors) if(actor) actor.Provoked=false;
            }
        }
        internal bool TargetDrill {get;set;}
        public bool ReturnFire {get; private set;}
        public void SelectStation(int id) => Station=id>=3 && id<=5 ? id : -1;
        public void AimLane(SchoolFixtures target)
        {
            if (!target || !target.Visible) return;
            Focus=target;
            SelectStation(1);
        }
        public void NextLane()
        {
            if (switchFrame==Time.frameCount) return;
            switchFrame=Time.frameCount;
            for (int i=1;i<=Lanes.Length;i++)
            {
                var next=Lanes[(Focus.Slot+i)%Lanes.Length];
                if (!next.Visible || !next.VisitLane()) continue;
                AimLane(next);
                return;
            }
        }

        public bool Installed(int id) => id switch
        {
            0 or 1 or 2 => Lanes[id].Visible,
            3 => Team.gameObject.activeSelf,
            4 => Fauna.gameObject.activeSelf,
            5 => Destruction.gameObject.activeSelf,
            6 => Pedestrians.gameObject.activeSelf,
            7 => Companion.gameObject.activeSelf,
            8 => ReturnFire,
            _ => false
        };

        public void Flip(int id)
        {
            bool was=Installed(id);
            if (id<3)
            {
                var slot=Lanes[id];
                if (was) slot.Stow();
                else slot.OpenStation(id);
                if (!was || !Focus.Visible) Focus=Array.Find(Lanes,x=>x.Visible) ?? slot;
            }
            if (id==3)
            {
                if (was) Team.ResetEncounter();
                Team.gameObject.SetActive(!was);
            }
            if (id==4)
            {
                Fauna.gameObject.SetActive(!was);
                if (!was) Fauna.ResetEncounter();
            }
            if (id==5)
            {
                if (was) { Fire.ResetFire(); Destruction.ResetDamage(); }
                Destruction.gameObject.SetActive(!was);
            }
            if (id==6) Pedestrians.gameObject.SetActive(!was);
            if (id==7) Companion.gameObject.SetActive(!was);
            if (id==8 && Team.Officers.Count>0) ReturnFire=!was;
            if (!Installed(3) && Station==5 || !Installed(4) && Station==4 || !Installed(5) && Station==3)
                Station=-1;
            Physics.SyncTransforms();
            Debug.Log($"KV-CAMPUS SWITCH id={id} active={Installed(id)}");
        }

        internal void ResetStation()
        {
            if (Station==3)
            {
                Destruction.ResetDamage();
                Fire.ResetFire();
            }
            if (Station==4) Fauna.ResetEncounter();
            if (Station==5) Team.ResetEncounter();
        }

        static Transform Point(Transform parent,string label,Vector3 position, float yaw=0)
        {
            var node=new GameObject(label).transform;
            node.SetParent(parent,false);
            node.SetLocalPositionAndRotation(position,Quaternion.Euler(0,yaw,0));
            return node;
        }

        void StartTavda()
        {
            var pilot=range.Pilot;
            var world=pilot.District;
            var health=range.Health;
            if (!world || !world.Online || !pilot.InTavda || gameObject.scene.name!="Tavda" ||
                range.Yard.childCount!=0 || FindFirstObjectByType<CourtyardMission>() ||
                GameObject.Find("Daytime courtyard") || UnityEngine.SceneManagement.SceneManager.sceneCount!=1)
                throw new InvalidOperationException("The game requires a clean Tavda scene.");
            var services=range.Yard;
            services.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            services.localScale=Vector3.one;
            var niva=VehicleContactSource.ConfiguredCar(pilot);
            var patrol=PatrolVehicle.Install(pilot);
            world.BindPatrol(patrol);
            range.BindDriverCars(niva,patrol);
            bool Active() => CanPlay && !health.IsDowned;
            VehiclePersonContacts.Install(niva,pilot,health,Active);
            VehiclePersonContacts.Install(patrol,pilot,health,Active);
            menu=CourtyardMenuActions.For(pilot);
            menu.Downed=()=>health.IsDowned;
            menu.Archery=true;
            lightRig=new CourtyardLighting(range.View,RenderSettings.sun);
            bool evening=false;
            void SetLight(bool value)
            {
                lightRig.Apply(value);
                if (!value) RenderSettings.sun.transform.rotation=Quaternion.Euler(43,153,0);
                RenderSettings.fogColor=value ? new Color(.27f,.316f,.366f) : new Color(.69f,.775f,.815f);
                evening=value;
            }
            menu.IsEvening=()=>evening;
            menu.SetEvening=SetLight;
            SetLight(false);
            wounds=new WoundSystem(health,range.Feet);
            stains=gameObject.AddComponent<WoundStains>();
            stains.Bind(wounds);
            gameObject.AddComponent<ArrowContacts>().Bind(range.Session,wounds);
            menu.StainIntensity=()=>stains.Intensity;
            var preference=new StainPreference(Environment.GetEnvironmentVariable("KVARTAL_SETTINGS_DIR"),
                System.IO.Path.Combine(Application.persistentDataPath,"Tavda"),()=>1f,ApplyStainIntensity,Debug.LogWarning);
            menu.SetStainIntensity=preference.Change;
            aid=gameObject.AddComponent<PlayerFirstAid>();
            aid.Install(wounds,pilot,Active,()=>range.Session.IsReloading || range.Session.IsAiming,()=>stains.Intensity);
            menu.TreatmentHint=PlayerFirstAid.Controls;

            // Freestanding equipment only. No wall, plane or road is part of the district terrain.
            var equipment=Point(services,"Материалы",world.Street(WoodX,WoodZ));
            equipment.gameObject.SetActive(false);
            Destruction=CourtyardDestruction.InstallStand(equipment,range.Feet);
            Fire=CourtyardFire.Install(Destruction,pilot,health,Active);

            var animals=Point(services,"Животные",world.Street(AnimalX,AnimalZ));
            animals.gameObject.SetActive(false);
            Fauna=Predators.PredatorEncounter.Install(animals,pilot,range.Feet,health,range.Simulation,
                ()=>animals.gameObject.activeInHierarchy,()=>suspended || Transition);
            Fauna.AttackAllowed=()=>GroundReturn;
            Fauna.Dog.BindWounds(wounds);
            Fauna.Wolf.BindWounds(wounds);

            var field=Point(services,"Укрытия",world.Street(SquadX,SquadZ));
            Point(field,"Pane",new Vector3(-3,.68f,4));
            Team=D2Encounter.InstallCoverOnly(field);
            foreach (var post in field.GetComponentsInChildren<Transform>(true))
                if (post.name.StartsWith("Cover",StringComparison.Ordinal))
                    post.position=world.Street(post.position.x,post.position.z);
            foreach (var r in field.GetComponentsInChildren<MeshRenderer>(true))
                if (r.name=="Concrete barrier") r.sharedMaterial=world.Concrete;
            field.gameObject.SetActive(false);

            var street=Point(services,"Прохожие",world.Street(1247,-369));
            var persons=Point(street,"Test characters",Vector3.zero);
            Point(persons,"In passage",new Vector3(-2.75f,0,0),90);
            Point(persons,"Pedestrian 2",new Vector3(1.75f,0,1.65f),-135);
            Point(persons,"Pedestrian 3",new Vector3(1.45f,0,-1.65f),10);
            Point(street,"End of passage",new Vector3(2.75f,0,0));
            Pedestrians=range.InstallStreetAdults(street,world.WalkingSurface);
            wounds.BindAdults(street);

            PhysicsProfile=new SchoolArenaProfile();
            for(int i=0;i<Lanes.Length;i++)
            {
                var member=gameObject.AddComponent<SchoolFixtures>();
                Lanes[i]=member;
                member.Install(this,null,world,i==0 ? 0 : i==1 ? -3.3f : 3.3f);
                member.OpenStation(i);
            }
            SetupRoad(world,niva,patrol);
            Mud=SchoolMud.Install(this,world,niva,patrol);
            Focus=Lanes[0];
            InstallArena(menu);
            var lane=Focus;
            range.Session.SetSchoolShots(lane);
            Flip(5);
            Flip(4);
            Flip(3);
            var guide=gameObject.AddComponent<OneMapGuide>();
            guide.Install(this,world,lane,niva,patrol);
            menu.Objective=guide.Objective;
            Companion=YarikCompanion.Install(services,range.CompanionMaterial,range.CompanionGear,range.Feet,
                pilot,Team.Officer,range.Simulation,OneMapRoute.ToParking(world));
            Companion.StandOpen=()=>Focus.NearStand;
            Physics.SyncTransforms();
            Debug.Log($"KV-GAME START sha={revision} scene={gameObject.scene.name}");
            Debug.Log($"KV-ONE READY runtime={revision} baked={revision} scene={gameObject.scene.handle} pilot={pilot.GetInstanceID()} backends=arsa,open");
            Debug.Log($"KV-TAVDA ONLY course=0 road=0 mission=0 saves={menu.Save!=null || menu.Load!=null || menu.SlotLabel!=null} encounters={Station} stand={lane.Visible} cells=2 adults=3 cars=2");
            Checks.GameReplay.Install(Revision,pilot,range.View,services,range.Session,null,health,
                Team.Officers,null,null,null,null);
        }
    }
}
#endif
