#if KVARTAL_SCHOOL
using System;
using System.IO;
using Visuals = Kvartal.DemoCompare.ActorView;
using Kvartal.DemoCompare.BackendArsa;
using Kvartal.DemoCompare.BackendOpen;
using Kvartal.DemoCompare.Contracts;
using Kvartal.DemoRange;
using Kvartal.DemoReactions;
using Kvartal.Game.PredatorArt;
using Kvartal.Vehicles.Pilot;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Kvartal.Game
{
    // The same fixtures run alone or on the full map. They never own the player.
    public sealed partial class SchoolFixtures : MonoBehaviour
    {
        CourtyardRange range;
        SchoolSite site;
        TavdaWorld world;
        Transform standRoot;
        public string Engine => status;
        public bool Visible => standRoot && standRoot.gameObject.activeSelf;
        public bool NearStand => Visible && (range.Pilot.PlayerPosition - lane).sqrMagnitude < 12 * 12;
        public void Stow()
        {
            if (!world || !Visible) return;
            if (preview) Preview();
            if (sample) Sample();
            ClearNative();
            mode=0;
            status="—";
            Hits=0;
            LastId=-1;
            if(wall) wall.SetActive(false);
            standRoot.gameObject.SetActive(false);
        }
        Vector3 Ground(float x, float z) => world ? world.Street(x, z) : site.Ground(x, z);
        Material slate, amber, accent;
        GameObject wall, preview, dots;
        ShepherdPresentation dog;
        DemoSession native;
        OpenSdk sdk;
        Visuals.PartPose[] markers;
        Visuals.MannequinView display;
        GameObject sample;
        AssetBundle bundle;
        public GameObject Panel => wall;
        int mode;
#if KVARTAL_ONE_MAP
        internal int Slot { get; private set; }
        internal int Preset {get; private set;}
        internal bool Dragging => dragging;
        internal string Response => Preset==0 ? "Обычный" : Preset==1 ? "Мягкий" : "Жёсткий";
        float Strength => Preset==0 ? 1f : Preset==1 ? .65f : 1.35f;
        internal bool Focused => owner && owner.Focus==this;
        internal bool Civilian {get; private set;}
        Visuals.ArsaModelView fitted;
        internal bool Fitted => fitted!=null;
        internal float Life => Visible && backend is ISandboxBody body ? body.Health : 0;
        internal bool Alive => Visible && backend is ISandboxBody body && !body.Down && body.Health>SandboxRules.DownHealth;
        internal bool Pinned => Visible && Held;
        internal bool Owns(object contact) => contact is NativeHit hit && hit.Owner==this;
        internal void OpenStation(int slot)
        {
            Slot=slot;
            Civilian=slot!=1;
            Show();
            wall.SetActive(true);
            SelectLane(slot==2 ? 2 : 1);
        }
        internal void ChangeSuit()
        {
            Civilian=!Civilian;
            ResetLane();
        }
#endif
        float carry;
        long command;
        bool guide = true, credits;
        string status = "—";
        GUIStyle label;
        Vector3 lane;
        static Material Finish(Color color)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", .25f);
            return m;
        }

        GameObject Box(string name, Vector3 center, Vector3 size, Material finish)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.layer = Kvartal.Contracts.CollisionLayers.ToUnityLayer(Kvartal.Contracts.CollisionLayers.World);
            go.transform.SetParent(standRoot, true);
            go.transform.position = center;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = finish;
            return go;
        }

        internal void Install(KvartalGame game, SchoolSite parcel, TavdaWorld joined = null, float offset = 0)
        {
            range = game.Range;
            site = parcel;
            world = joined;
            standRoot = world ? new GameObject("Школа № 1 · полигон").transform : range.Yard;
            standRoot.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            slate = Finish(new Color(.23f,.28f,.32f));
            amber = Finish(new Color(.98f,.60f,.13f));
            lane = (world ? Ground(1263+offset,-390) : Ground(1237,-326)) + Vector3.up*.08f;
            Box("Stand pad",lane-Vector3.up*.04f,new Vector3(world ? 3.15f : 5,.08f,6),slate);
            wall = Box("Removable panel",lane+new Vector3(0,1.25f,-.265f),new Vector3(2.1f,2.5f,.14f),slate);
            wall.AddComponent<Kvartal.Core.Ballistics.BulletSurface>().surface = Kvartal.Contracts.SurfaceKinds.Concrete;
            wall.transform.rotation=Quaternion.Euler(0,180,0);
            // The upper segment sits farther forward than the chest. Fit a shallow backing
            // strip there, keeping the bolt length, required exposed tail and break load unchanged.
            var strip=Box("Upper backing",lane+new Vector3(0,1.76f,-.175f),
                new Vector3(.5f,.32f,.04f),amber);
            strip.AddComponent<Kvartal.Core.Ballistics.BulletSurface>().surface = Kvartal.Contracts.SurfaceKinds.Concrete;
            strip.transform.SetParent(wall.transform,true);
            if (world)
            {
                strip.GetComponent<Renderer>().sharedMaterial=world.Concrete;
                wall.GetComponent<Renderer>().sharedMaterial=world.Concrete;
                // Match the backstop to the chest depth of the Open and armored ARSA rigs.
                if (offset>0) wall.transform.position+=Vector3.forward*.072f;
                else if (offset<0) wall.transform.position+=Vector3.forward*.038f;
                accent=Finish(offset==0 ? new Color(.12f,.55f,.76f) :
                    offset<0 ? new Color(.08f,.66f,.40f) : new Color(.98f,.49f,.10f));
                var bar=Box("Lane colour",wall.transform.position+Vector3.up*1.17f,new Vector3(2.11f,.12f,.15f),accent);
                bar.transform.SetParent(wall.transform,true);
                Destroy(bar.GetComponent<Collider>());
                for (int i=0; i<2; i++)
                {
                    var line=Box("Lane edge",lane+new Vector3((i==0?-1:1)*1.48f,.002f,0),
                        new Vector3(.05f,.003f,5.9f),accent);
                    Destroy(line.GetComponent<Collider>());
                }
            }
            wall.SetActive(false);
            owner = game;
            if (world) return;
            SelectLane(1);
            Physics.SyncTransforms();
            Checks.GameReplay.Install(game.Revision,range.Pilot,range.View,range.Yard,range.Session,null,
                range.Health,Array.Empty<SwatActor>(),null,null,null,null);
        }

        KvartalGame owner;
        void Face(Vector3 center, float pitch=5, float yaw=180, float distance=3.6f)
        {
            if (world)
            {
                Visit(center + new Vector3(0,.04f,distance), yaw, pitch);
                return;
            }
            var walker = range.Pilot.WalkingController;
            walker.enabled = false;
            walker.transform.position = center + new Vector3(0,.04f,distance);
            walker.enabled = true;
            var angles = range.View.transform.eulerAngles;
            range.Pilot.AddLookOffset(new Vector2(Mathf.DeltaAngle(angles.y,yaw), Mathf.DeltaAngle(pitch,angles.x)));
            Physics.SyncTransforms();
        }

        public bool Visit(Vector3 feet, float yaw, float pitch = 0)
        {
            if (!world || !world.Online || !range.Pilot.CanUseWeapon) return false;
            world.PrepareVisit(feet);
            if (Physics.CheckCapsule(feet + Vector3.up * .32f, feet + Vector3.up * 1.43f, .28f,
                NivaPilotCar.RoadMask | (1 << Kvartal.Contracts.CollisionLayers.ToUnityLayer(Kvartal.Contracts.CollisionLayers.Vehicle)),
                QueryTriggerInteraction.Ignore))
            {
                Debug.LogWarning($"KV-ONE occupied destination at={feet:F2}");
                return false;
            }
            return range.Pilot.Visit(feet, yaw, pitch);
        }

        public void Show()
        {
            if (Visible) return;
            standRoot.gameObject.SetActive(true);
            if (!world) SelectLane(1);
            Physics.SyncTransforms();
        }

        public bool VisitLane()
        {
            bool visited = Visit(lane + new Vector3(0,.04f,3.6f),180,5);
            if (visited)
            {
                Show();
                Debug.Log("KV-SCHOOL lane");
            }
            return visited;
        }

        public void SetPanel(bool active)
        {
            wall.SetActive(active);
            if (active) ResetLane();
            Physics.SyncTransforms();
        }

        void Preview()
        {
            if (preview)
            {
                Destroy(preview);
                dog = null;
                Debug.Log("KV-SCHOOL preview=off");
                return;
            }
            preview = new GameObject("Shepherd preview");
            preview.transform.position = Ground(1220,-322);
            dog = ShepherdPresentation.Attach(preview.transform);
            if (dog == null) throw new InvalidOperationException("Missing Shepherd");
            preview.transform.rotation = Quaternion.Euler(0, -67, 0);
            Face(preview.transform.position,16,191);
            Debug.Log("KV-SCHOOL preview=Shepherd");
        }

        void ClearNative()
        {
            if (range && range.Session)
            {
#if KVARTAL_ONE_MAP
                if (world) range.Session.ReleaseLane(dots ? dots.transform : null);
                else
#endif
                range.Session.SetSchoolShots(null);
            }
#if KVARTAL_ONE_MAP
            arenaFx?.Dispose();
            arenaFx=null;
            vehicle=null;
            ResetLoad();
            CarHits=SurfaceTicks=VehicleSteps=0;
            Deepest=PeakHeight=0;
            response=null;
            ResetReaction();
            fitted=null;
            dragging=false;
#endif
            if (dots) { dots.SetActive(false); Destroy(dots); }
            Held = false;
            backend = null;
            native?.Dispose();
            native = null;
            carry = 0;
            command = 0;
        }

        static void Require(Reply r)
        {
            if (!r.Ok) throw new InvalidOperationException(r.Reason);
        }

        internal void ResetLane() => SelectLane(mode);

        internal void SelectLane(int selection)
        {
            if (selection is not (1 or 2)) throw new InvalidOperationException("Native school actor required");
            ClearNative();
            mode=selection;
            Hits=0;
            LastId=-1;
            bool arsa = mode == 1;
            if (!arsa && sdk == null)
            {
                var loaded = new OpenSdk(Path.GetFullPath(Path.Combine(Application.dataPath,
                    "Plugins","x86_64",OpenSdk.FileName)));
                // Keep the verified module mapped through Windows thread teardown.
                // Switching mannequins destroys only the agent and its world.
                const uint pin = 1;
                if (!GetModuleHandleExW(pin, loaded.LoadedPath, out _))
                {
                    loaded.Dispose();
                    throw new InvalidOperationException("Could not retain the Open SDK module");
                }
                sdk = loaded;
            }
            bool prepareDuringRise = false;
#if KVARTAL_ONE_MAP
            prepareDuringRise = RoadUnit;
#endif
            backend = arsa ? (IRoomBackend)new ArsaBackend() : new OpenBackend(sdk, prepareDuringRise);
            native = new DemoSession(backend);
            status = arsa ? "ARSA" : "Open Delirium++";
            Require(native.Init(new SessionConfig(60,0,ArsaBackend.Flat,
                arsa ? ArsaBackend.Standard : OpenBackend.Lead,status)));
            dots = new GameObject(status);
            Require(native.Snapshot(out var frame));
            markers = new Visuals.PartPose[frame.Parts.Count];
            display = dots.AddComponent<Visuals.MannequinView>();
            Show(frame);
#if KVARTAL_ONE_MAP
            // The art binds against the neutral reference. The tuned pose must be applied afterwards.
            if (world)
            {
                TuneBody();
                Require(native.Snapshot(out var tuned));
                Show(tuned);
            }
#endif
            if (frame.BackendId != (arsa ? "arsa" : "open")) throw new InvalidDataException("Wrong engine");
            if (!world) range.Session.SetSchoolShots(this);
            Debug.Log($"KV-SCHOOL native={frame.BackendId} parts={markers.Length} revision={frame.Revision}");
        }

        void Show(NativeSnapshot frame)
        {
#if KVARTAL_ONE_MAP
            TrackRoadSurface(frame);
#endif
            for (int i=0;i<markers.Length;i++)
            {
                var p=frame.Parts[i].Position;
                var q=frame.Parts[i].Orientation ?? throw new InvalidDataException("Missing orientation");
                markers[i]=new Visuals.PartPose(frame.Parts[i].PartId, lane+new Vector3(p.X,p.Y,p.Z),
                    new Quaternion(q.X,q.Y,q.Z,q.W));
            }
#if KVARTAL_ONE_MAP
            if (world)
            {
                if (fitted==null)
                {
                    var model=Resources.Load<GameObject>("DemoCompareModels/"+(Civilian ? "Civilian" : "Tactical"));
                    injury.BindAdultRig(model ? model.name : null,Civilian);
                    fitted=new Visuals.ArsaModelView(model,dots.transform,Source,markers,lane,!Civilian,true);
                    if (GroupMember && !Civilian)
                    {
                        if (arenaNumber%3!=0) fitted.TintUniform(arenaNumber%3);
                    }
                    else TintClothes();
                    Debug.Log($"KV-CAMPUS MODEL {status} type={model.name} skins={fitted.Renderers.Length}");
                }
                else fitted.Present(markers, wall && wall.activeSelf ? wall.transform.position.z + .07f : (float?)null);
                if (!display.ApplySnapshot(Source,markers,false)) throw new InvalidDataException("Invalid native anchors");
                return;
            }
#endif
            if (!display.ApplySnapshot(mode==1 ? Visuals.PoseSource.Arsa : Visuals.PoseSource.Open,markers))
                throw new InvalidDataException("Invalid native pose");
        }

        // One optional local Win64 mesh bundle. Never instantiate bundled behaviours.
        void Sample()
        {
            if (sample)
            {
                Destroy(sample);
                bundle.Unload(true);
                bundle=null;
                Debug.Log("KV-SCHOOL sample=off");
                return;
            }
            var path=Path.Combine(Application.dataPath,"..","Fixtures","sample");
            if (!File.Exists(path)) { status="Нет Fixtures/sample"; return; }
            bundle=AssetBundle.LoadFromFile(path);
            if (!bundle) { status="Ошибка пакета"; return; }
            var mesh=bundle.LoadAsset<Mesh>("sample");
            if (!mesh || mesh.vertexCount>500000 || mesh.bounds.size.magnitude>5)
            {
                bundle.Unload(true);
                bundle=null;
                status="Проверьте сетку";
                return;
            }
            sample=new GameObject("Mesh preview");
            sample.AddComponent<MeshFilter>().sharedMesh=mesh;
            var materials=new Material[mesh.subMeshCount];
            Array.Fill(materials,amber);
            sample.AddComponent<MeshRenderer>().sharedMaterials=materials;
            var point=Ground(1222,-324);
            if (mesh.bounds.size.z > mesh.bounds.size.x)
                sample.transform.rotation=Quaternion.Euler(0,90,0);
            sample.transform.position=point+Vector3.up*1.3f-sample.transform.rotation*mesh.bounds.center;
            Face(point,12,192,1.5f);
            Debug.Log($"KV-SCHOOL sample={mesh.name} vertices={mesh.vertexCount}");
        }

        void Update()
        {
            if (Time.timeScale<=0 || range.Pilot.MenuPaused) return;
#if KVARTAL_ONE_MAP
            if (RoadUnit || GroupMember) return;
#endif
            var k=Keyboard.current;
#if KVARTAL_ONE_MAP
            // Pilot authorization is frame scoped and only valid after the pilot Update.
            grabRequested=world && Focused && NearStand && range.Pilot.CanUseWeapon &&
                Kvartal.Contracts.ReplayWindow.Focused && k?.hKey.isPressed==true;
#endif
            try
            {
                if (k!=null && Kvartal.Contracts.ReplayWindow.Focused && range.Pilot.CanUseWeapon)
                {
                    if (world && (!NearStand || k.mKey.wasPressedThisFrame)) return;
#if KVARTAL_ONE_MAP
                    if (world)
                    {
                        if (!Focused) return;
                        if (k.f10Key.wasPressedThisFrame) ChangeSuit();
                        if (k.iKey.wasPressedThisFrame || k.oKey.wasPressedThisFrame)
                        {
                            Trip(k.oKey.wasPressedThisFrame);
                            return;
                        }
                        if (k.f3Key.wasPressedThisFrame)
                        {
                            Preset=(Preset+1)%3;
                            ResetLane();
                            Debug.Log($"KV-CAMPUS RESPONSE engine={Engine} multiplier={Strength:F2}");
                        }
                        if (k.f4Key.wasPressedThisFrame) { owner.NextLane(); return; }
                    }
#endif
                    if (!world && k.f10Key.wasPressedThisFrame) Sample();
                    if (!world && k.f2Key.wasPressedThisFrame) { Face(lane); Debug.Log("KV-SCHOOL lane"); }
                    if (!world && k.f3Key.wasPressedThisFrame) Preview();
                    if (!world && k.f4Key.wasPressedThisFrame) { SelectLane(mode==1 ? 2 : 1); Face(lane); }
                    if (!world && k.f5Key.wasPressedThisFrame) credits=!credits;
                    if (!world && k.f6Key.wasPressedThisFrame) guide=!guide;
                    if (k.f8Key.wasPressedThisFrame)
                    {
                        SetPanel(!wall.activeSelf);
                        Debug.Log("KV-SCHOOL panel="+wall.activeSelf);
                    }
                    if (!world && k.f9Key.wasPressedThisFrame)
                    {
                        ResetLane();
                        Debug.Log("KV-SCHOOL reset");
                    }
                    if (native!=null && k.pKey.wasPressedThisFrame)
                    {
                        Require(native.Snapshot(out var frame));
                        var p=frame.Parts[0].Position;
                        var start=new Vec3(p.X,p.Y,p.Z+2);
                        var end=new Vec3(p.X,p.Y,p.Z-2);
#if KVARTAL_ONE_MAP
                        if (world)
                        {
                            var probe=ProbeAttached(ref start,end);
                            if (probe.Status==Status.Miss) return;
                            Require(probe);
                        }
#endif
                        float push=95;
#if KVARTAL_ONE_MAP
                        if (world) push=Arsa ? owner.Arena.handPushArsa : owner.Arena.handPushOpen;
#endif
                        if (push<=0) return;
                        var hit=native.Contact(new ContactCommand(native.Epoch,native.Tick,++command,start,end,push));
#if KVARTAL_ONE_MAP
                        if (world && hit.Ok && hit.Event.HasValue)
                            Impact(hit.Event.Value.PartId,0,Vector3.back,push);
#endif
                        Debug.Log($"KV-SCHOOL shove={hit.Ok} event={hit.Event.HasValue} tick={native.Tick} mode={status}");
                    }
                }
                dog?.Pose(0,false,false,0,false,Time.deltaTime);
            }
            catch (Exception e) { Fault(e); }
        }

        void Fault(Exception e)
        {
            ClearNative();
            status="Недоступно · F4";
            Debug.LogError("KV-SCHOOL fixture "+e);
        }

#if KVARTAL_ONE_MAP
        bool dragging, grabRequested;
        float distance;
        void GrabControl()
        {
            var view=range.View.transform;
            bool active=(!GroupMember ? grabRequested && Focused : dragging && owner.HoldingGroup(this))
                && !Held && Kvartal.Contracts.ReplayWindow.Focused;
            if (!active)
            {
                ReleaseHand();
                return;
            }
            if (!dragging)
            {
                Vector3 end=view.position+view.forward*5;
                if (Physics.Raycast(view.position,view.forward,out var stop,5,NivaPilotCar.RoadMask,QueryTriggerInteraction.Ignore))
                    end=stop.point;
                var start=Local(view.position);
                var last=Local(end);
                var probe=ProbeAttached(ref start,last);
                if (!probe.Ok || !probe.Event.HasValue) return;
                var grab=backend.BeginGrab(start,last);
                if (!grab.Ok) return;
                if (!grab.Event.HasValue || grab.Event.Value.PartId!=probe.Event.Value.PartId ||
                    PartDetached(grab.Event.Value.PartId))
                {
                    Require(backend.EndGrab());
                    return;
                }
                distance=Vector3.Distance(view.position,Scene(grab.Event.Value.Point.Value));
                dragging=true;
            }
            var destination=view.position+view.forward*distance;
            if (GroupMember)
            {
                destination.y=Mathf.Max(destination.y,lane.y+.06f);
                var segment=destination-view.position;
                if (Physics.Raycast(view.position,segment.normalized,Mathf.Max(0,segment.magnitude-.01f),
                    NivaPilotCar.RoadMask,QueryTriggerInteraction.Ignore))
                {
                    ReleaseHand();
                    return;
                }
            }
            Require(backend.MoveGrab(Local(destination)));
        }
#endif
        void FixedUpdate()
        {
            if (range.Pilot.MenuPaused) return;
#if KVARTAL_ONE_MAP
            // Retaliation can probe other actors inside FixedUpdate. Keep that path serial.
            if (GroupMember && !owner.GroundReturn)
            {
                owner.StepGroup(Time.fixedTimeAsDouble);
                return;
            }
#endif
            BeginActorTick();
        }

#if KVARTAL_ONE_MAP
        // Only pristine standing fixtures can rest. Recheck inputs and both
        // vehicle contacts each fixed step. Never queue missed simulation time.
        bool RestWhileDriving()
        {
            if (GroupMember || !world || !range.Pilot.IsDriving || RoadDiagnostics ||
                native.Tick < 120 || !Pose.Standing || Held || dragging || grabRequested ||
                vehicle != null || shotPanel != null || Hits != 0 || CarHits != 0 ||
                TyreSteps != 0 || Fell || UnableToStand || Provoked || reacting ||
                response.Active || LooseCount != 0 || weapon || plate || !Alive || Life < 100)
                return false;
            Vector3 point = PartPosition(0);
            return (point - range.Pilot.PlayerPosition).sqrMagnitude > 48 * 48 && !owner.NearbyCar(point);
        }
#endif

        internal void BeginActorTick()
        {
            if (native==null) return;
            try
            {
#if KVARTAL_ONE_MAP
                if (RestingGroup()) return;
                if (!GroupMember) arenaFx?.Draw();
                if (world && !RoadUnit && (!GroupMember || dragging)) GrabControl();
                if (RestWhileDriving()) return;
#endif
                carry+=Time.fixedDeltaTime;
                AdvanceActor();
            }
            catch (Exception e) { Fault(e); }
        }

#if KVARTAL_ONE_MAP
        Action<Reply> resumeStep;
        void ResumeActor(Reply result)
        {
            try
            {
                Require(result);
                FinishStep(false);
                AdvanceActor();
            }
            catch (Exception e) { Fault(e); }
        }
#endif

        void AdvanceActor()
        {
            while (carry>=1f/60)
            {
                bool car=false;
#if KVARTAL_ONE_MAP
                if (world && Held && vehicle!=null)
                {
                    Require(Body.Car(null));
                    vehicle=null;
                }
                car=world && !Held && BeforeVehicleStep();
                if (world && response.Active) ApplyArenaResponse(car);
                if (shotPanel!=null && (car || vehicle!=null || Held || dragging || !wall || !wall.activeSelf))
                    shotPanel=null;
                if (shotPanel!=null) Require(Body.Car(shotPanel));
                if (GroupMember && !owner.GroundReturn && !Held && !dragging && !car && vehicle==null)
                {
                    owner.GroupSteps.Add(native,resumeStep ??= ResumeActor);
                    return;
                }
#endif
                Require(native.Step(native.Tick+1));
                FinishStep(car);
            }
            Require(native.Snapshot(out var pose));
            Show(pose);
#if KVARTAL_ONE_MAP
            if (world)
            {
                ReadReaction(pose);
                vehicle?.CheckPose();
            }
#endif
        }

        void FinishStep(bool car)
        {
#if KVARTAL_ONE_MAP
            // A stationary panel must neither deal vehicle damage nor count as
            // overhead cover for Open's get-up check. Never submit an Open car hit.
            if (shotPanel!=null)
            {
                if (Arsa) Require(Body.CarHit());
                Require(Body.Car(null));
            }
            if (world && !Held) Require(Body.AfterStep());
            if (car) Require(Body.CarHit());
#endif
            carry-=1f/60;
#if KVARTAL_ONE_MAP
            // Unity ticks at 50 Hz. A second 60 Hz step must not lose the
            // preceding pose used by the free hand and chest damper.
            if (world && carry>=1f/60 && (GroupMember || !Arsa || response.Bracing))
            {
                Require(native.Snapshot(out var intermediate));
                response.Observe(intermediate);
            }
#endif
        }

        void OnGUI()
        {
            if (world || range.Pilot.MenuPaused || (!guide && !credits)) return;
            label ??= new GUIStyle(GUI.skin.label) {font=Resources.Load<Font>("KvartalPauseFont"),fontSize=15};
            string info=credits ? "© OpenStreetMap contributors · ODbL 1.0    /    Copernicus WorldDEM-30 · DLR\nSchool/TERRAIN_ATTRIBUTION.md" :
                $"Школа № 1   /   {status}   ·   F6 скрыть\nF2   К цели     F8   Стена     F9   Сброс\nF3   Овчарка     F10   Модель из файла\nF4   Сменить движок     P   Толчок\n4   Лук     5   Арбалет     R   Зарядить";
            float x=Screen.width-404;
            GUI.Box(new Rect(x,14,388,credits?76:124),GUIContent.none);
            GUI.Label(new Rect(x+12,22,364,112),info,label);
        }

        [System.Runtime.InteropServices.DllImport("kernel32.dll",
            CharSet = System.Runtime.InteropServices.CharSet.Unicode, ExactSpelling = true)]
        static extern bool GetModuleHandleExW(uint flags, string path, out IntPtr module);

        void OnDestroy()
        {
            ClearNative();
            sdk?.Dispose();
            sdk = null;
            if (bundle) bundle.Unload(true);
            if (world && standRoot) Destroy(standRoot.gameObject);
            Destroy(slate); Destroy(amber); Destroy(accent);
        }
    }

#if KVARTAL_ONE_MAP
    public sealed partial class KvartalGame
    {
        internal readonly SchoolStepBatch GroupSteps = new SchoolStepBatch();
        double groupTime = double.NegativeInfinity;

        // First member callback owns this fixed tick, even if that member's backend failed.
        internal void StepGroup(double now)
        {
            if (groupTime==now) return;
            groupTime=now;
            for (int i=0; i<GroupCount; i++)
            {
                var member=GroupAt(i);
                if (member && member.isActiveAndEnabled) member.BeginActorTick();
            }
            GroupSteps.Run();
        }
    }
#endif
}
#endif
