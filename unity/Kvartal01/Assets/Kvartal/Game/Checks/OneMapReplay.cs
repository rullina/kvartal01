#if KVARTAL_ONE_MAP
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Kvartal.Vehicles.Pilot;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Kvartal.Game.Checks
{
    // Dedicated Win64 Player. Real input events and fixed steps, no transform writes.
    public sealed partial class GameReplay
    {
        IEnumerator mapTest;
        int testFrame;
        OneMapGuide guide;
        TavdaWorld city;
        SchoolFixtures stand;
        Vector3 previousMapPoint;
        float metres, maxDelta;
        int sceneHandle, steps, noWheels, wheelFrames;
        string sector;
        readonly HashSet<string> passed = new HashSet<string>();

        void Expect(bool ok, string reason)
        {
            if (!ok) throw new InvalidOperationException($"one-map {reason} t={testFrame} player={pilot.PlayerPosition:F3} yaw={view.transform.eulerAngles.y:F2} speed={pilot.VehicleSpeed:F2}");
        }

        void Type(Key action = Key.None, Key second = Key.None, float dx = 0, float dy = 0, bool fire = false)
        {
            InputSystem.QueueStateEvent(keyboard, action == Key.None ? default : second == Key.None ?
                new KeyboardState(action) : new KeyboardState(action, second));
            var pointer = new MouseState {delta = new Vector2(dx,dy)/.18f};
            InputSystem.QueueStateEvent(mouse, fire ? pointer.WithButton(MouseButton.Left) : pointer);
            Expect(city && city.Online && guide && pilot.gameObject.scene.handle == sceneHandle && bindings == 1 &&
                city.Repairs == 0, "world changed or safety reset");
            var p = pilot.IsDriving ? pilot.ActiveCar.transform.position : pilot.PlayerPosition;
            var area = city.CellAt(p);
            Expect(area!=null,"outside Tavda");
            if (sector != area)
            {
                sector = area;
                passed.Add(area);
                Debug.Log($"KV-ONE AT {area} frame={testFrame} p={p:F2} loaded={city.ActiveGroups}");
            }
            if (pilot.IsDriving)
            {
                wheelFrames++;
                if (pilot.ActiveCar.Contacts<3) noWheels++;
            }
            float step = Horizontal(p - previousMapPoint);
            if (step < 1) { metres += step; steps++; }
            maxDelta = Mathf.Max(maxDelta, step);
            previousMapPoint = p;
        }

        IEnumerable KeyTap(Key action, int settle = 6)
        {
            Type(action);
            yield return null;
            for (int i=0;i<settle;i++) { Type(); yield return null; }
        }

        static float Bearing(Vector3 v) => Mathf.Atan2(v.x,v.z)*Mathf.Rad2Deg;
        IEnumerable WalkTo(Vector3 point, float tolerance = .33f)
        {
            float best = float.PositiveInfinity;
            int last = testFrame;
            while (true)
            {
                var d = point - pilot.PlayerPosition;
                float distance = Horizontal(d);
                if (distance <= tolerance) break;
                if (distance < best-.04f) { best = distance; last = testFrame; }
                if (testFrame-last >= (timing==null?175:350))
                    Expect(false, $"walk blocked to={point:F2} remaining={distance:F2}");
                float turn = Mathf.DeltaAngle(view.transform.eulerAngles.y, Bearing(d));
                bool onward = Mathf.Abs(turn) <= 24;
                Type(onward ? Key.W : Key.None, onward && distance > 3 ? Key.LeftShift : Key.None,
                    Mathf.Clamp(turn,-12,12));
                yield return null;
            }
            for (int i=0;i<5;i++) { Type(); yield return null; }
            Expect(!pilot.IsDriving && pilot.WalkingController.enabled, "lost walker");
        }

        IEnumerable WheelTo(Vector3[] route, int start, int end, bool reverse, bool parkOnReturn = false)
        {
            var car = pilot.ActiveCar;
            var tr = car.transform;
            var steeringBody = (parkOnReturn || (!reverse && car==guide.Patrol)) ? car.GetComponent<Rigidbody>() : null;
            int sign = end>start ? 1 : -1;
            float high = 0;
            int at = start, last = testFrame;
            float lastBest = float.PositiveInfinity;
            while (true)
            {
                var delta = route[at] - tr.position;
                float remaining = Horizontal(delta);
                if (at == end && remaining < 3.2f) break;
                if (remaining < 3.0f && at!=end)
                {
                    at+=sign;
                    lastBest=float.PositiveInfinity;
                    continue;
                }
                if (remaining < lastBest-.1f) { lastBest=remaining; last=testFrame; }
                if (testFrame-last >= (timing==null?230:460))
                    Expect(false, $"car stuck at={at} target={route[at]:F2} car={tr.position:F2} heading={tr.eulerAngles.y:F1}");
                var before = at-sign<0 || at-sign>=route.Length ? new Vector3(0,0,-9) : route[at-sign];
                var along = Vector3.ProjectOnPlane(route[at]-before, Vector3.up).normalized;
                float ahead = Mathf.Clamp(3.4f+car.Speed*.65f,4.1f,7f);
                float left = Vector3.Dot(route[at]-tr.position,along);
                Vector3 lookAt = route[at]-along*Mathf.Clamp(left-ahead,0,Horizontal(route[at]-before));
                if (left<ahead && at!=end)
                {
                    var next = Vector3.ProjectOnPlane(route[at+sign]-route[at],Vector3.up);
                    lookAt = route[at]+Vector3.ClampMagnitude(next,ahead-left);
                }
                float turn = Mathf.DeltaAngle(tr.eulerAngles.y+(reverse?180:0),Bearing(lookAt-tr.position))*(reverse?-1:1);
                // Anticipate yaw while the driver releases A or D. The same
                // correction requires opposite steering when reversing.
                if (steeringBody)
                {
                    float lead = Mathf.Clamp(steeringBody.angularVelocity.y*Mathf.Rad2Deg*.16f,-9f,9f);
                    turn += reverse ? lead : -lead;
                }
                float target = at==end ? Mathf.Clamp(remaining*.55f,2.6f,5) :
                    reverse || at<8 ? 4.3f : 6.1f;
                // Approach the last turn over uneven wheel supports without
                // accelerating back to 5 m/s on the final waypoint.
                if (parkOnReturn && (at == end || at + sign == end)) target = Mathf.Min(target,3.4f);
                high = Mathf.Max(high,car.Speed);
                Key pedal = car.Speed < target ? (reverse? Key.S:Key.W) : Key.None;
                Key steer = Mathf.Abs(turn) < 1.8f ? Key.None : turn>0 ? Key.D : Key.A;
                if (testFrame%180==0) Debug.Log($"KV-ONE CAR waypoint={at} p={tr.position:F2} kmh={car.Speed*3.6f:F1} yaw={tr.eulerAngles.y:F1} steer={steer} angle={turn:F1} wheels={car.Contacts}");
                Type(pedal == Key.None ? steer:pedal, pedal == Key.None ? Key.None:steer);
                yield return null;
            }
            int brake = 0;
            while (car.Speed>.09f || brake<20)
            {
                Expect(++brake < (timing==null?300:600),"brake");
                Type(Key.Space);
                yield return null;
            }
            Expect(car.Contacts==4 && car.Speed<.15f && high>2.7f,"wheel contact or motion");
            Debug.Log($"KV-ONE PARK p={tr.position:F3} speed={car.Speed:F2} high={high:F2} wheels={car.Contacts} samples={wheelFrames} low={noWheels}");
        }

        void Photo(string id)
        {
            if (captureProfile==null) return;
            string path=Path.Combine(captureProfile,"one-"+id+".png");
            if (File.Exists(path)) throw new IOException("capture already exists");
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log($"KV-ONE PHOTO {id} frame={testFrame} at={pilot.PlayerPosition:F2}");
        }

        IEnumerable CheckMap()
        {
            Photo("start");
            foreach (var frame in KeyTap(Key.Digit4,28)) yield return frame;
            int ammo=session.Magazine;
            var weapon=session.Selected;
            float before=Time.timeScale;
            bool sound=AudioListener.pause;
            var home=guide.Niva.transform.position;
            Expect(ammo==12,"bow not ready");
            foreach (var frame in KeyTap(Key.M)) yield return frame;
            Expect(guide.Open && !pilot.CanUseWeapon && Time.timeScale==0 && AudioListener.pause,"map did not pause");
            Photo("local");
            foreach (var frame in KeyTap(Key.Tab)) yield return frame;
            Photo("full");
            foreach (var frame in KeyTap(Key.Digit6,6)) yield return frame;
            foreach (var frame in KeyTap(Key.Space,10)) yield return frame;
            Expect(!guide.Open && guide.Destination==5 && Time.timeScale==before && AudioListener.pause==sound &&
                pilot.CanUseWeapon && DistanceFromHome()<.15f, "marker, input gate or audio state");
            foreach (var frame in KeyTap(Key.M)) yield return frame;
            foreach (var frame in KeyTap(Key.Escape,10)) yield return frame;
            Expect(!guide.Open && !pilot.MenuPaused && pilot.CanUseWeapon,"map escape leaked");
            string[] areas={"Школа № 1","Школа № 1","Школа № 1","Школа № 1","Школа № 1","Школа № 1","Q01","Q01"};
            foreach (int id in new[]{1,2,3,4,5,6,7,0})
            {
                foreach (var frame in KeyTap(Key.M,4)) yield return frame;
                Expect(guide.Open,"open " + id);
                foreach (var frame in KeyTap((Key)((int)Key.Digit1+id),4)) yield return frame;
                double start=Time.realtimeSinceStartupAsDouble;
                foreach (var frame in KeyTap(Key.Enter,24)) yield return frame;
                Expect(!guide.Open && !pilot.MenuPaused && pilot.CanUseWeapon && guide.Area==areas[id],"arrival " + id + " " +guide.Area);
                Expect(session.Selected==weapon && session.Magazine==ammo && session.Shots==0 &&
                    health.Hp==100 && Vector3.Distance(guide.Niva.transform.position,home)<.17f,"continuity at " + id);
                if (id==6 || id==7)
                {
                    var vehicle=id==6?guide.Niva:guide.Patrol;
                    Expect(Horizontal(pilot.PlayerPosition-vehicle.transform.position)<2.5f,"door side");
                }
                Debug.Log($"KV-ONE STOP {id} area={guide.Area} ammo={ammo} hp={health.Hp} duration={Time.realtimeSinceStartupAsDouble-start:F3}");
                Photo("stop-"+id);
            }
            foreach (var frame in KeyTap(Key.Escape,10)) yield return frame;
            Expect(pilot.MenuPaused && !guide.Open && Time.timeScale==0,"pause");
            Photo("pause");
            foreach (var frame in KeyTap(Key.Escape,10)) yield return frame;
            Expect(!pilot.MenuPaused && pilot.CanUseWeapon,"resume");
            foreach (var frame in KeyTap(Key.M)) yield return frame;
            foreach (var frame in KeyTap(Key.Digit8)) yield return frame;
            foreach (var frame in KeyTap(Key.Enter,16)) yield return frame;
            foreach (var frame in KeyTap(Key.E,15)) yield return frame;
            Expect(pilot.IsDriving && pilot.ActiveCar==guide.Patrol,"patrol access");
            var parked=guide.Patrol.transform.position;
            foreach (var frame in KeyTap(Key.M)) yield return frame;
            Photo("patrol-map");
            foreach (var frame in KeyTap(Key.Digit2)) yield return frame;
            foreach (var frame in KeyTap(Key.Enter,12)) yield return frame;
            Expect(guide.Open && pilot.ActiveCar==guide.Patrol && Vector3.Distance(parked,guide.Patrol.transform.position)<.1f,"driving teleport");
            foreach (var frame in KeyTap(Key.Escape)) yield return frame;
            foreach (var frame in KeyTap(Key.F2)) yield return frame;
            Expect(stand.Visible && pilot.ActiveCar==guide.Patrol && city.CellAt(pilot.PlayerPosition)=="Q01","F2 in car");
            foreach (var frame in KeyTap(Key.C,16)) yield return frame;
            Photo("patrol");
            foreach(var step in KeyTap(Key.F7)) yield return step;
            foreach(var step in KeyTap(Key.Digit0)) yield return step;
            Expect(guide.Niva.isActiveAndEnabled && guide.Patrol.isActiveAndEnabled && pilot.IsDriving,"seated car removal");
            foreach(var step in KeyTap(Key.F7)) yield return step;
            foreach (var frame in KeyTap(Key.C,10)) yield return frame;
            foreach (var frame in KeyTap(Key.E,45)) yield return frame;
            Expect(!pilot.IsDriving && pilot.CanUseWeapon,"patrol exit");
            float DistanceFromHome()=> (pilot.PlayerPosition-spawn).magnitude;
        }

        // A fresh parking brake puts the chassis to sleep before it updates its wheel counters.
        // Probe the actual four pivots and require support, level attitude and no parked drift.
        IEnumerable Together(KvartalGame game, bool bolt)
        {
            foreach(var step in KeyTap(bolt ? Key.Digit5 : Key.Digit4,36)) yield return step;
            foreach(var step in KeyTap(Key.F2,20)) yield return step;
            for (int i=0;i<3;i++)
            {
                var rig=game.Focus;
                Expect(rig.Slot==i && rig.Alive && !rig.Pinned && rig.Panel.activeSelf,"ready "+i);
                if (bolt)
                {
                    foreach(var step in KeyTap(Key.R,18)) yield return step;
                    for (int n=0;n<250 && session.IsReloading;n++) { Type(); yield return null; }
                    Expect(session.Magazine==1,"bolt loaded");
                }
                for (int j=0;j<(bolt?1:88);j++) { Type(fire:true); yield return null; }
                for (int j=0;j<52;j++) { Type(); yield return null; }
                Debug.Log($"KV-CAMPUS TOGETHER engine={rig.Engine} alive={rig.Alive} pinned={rig.Pinned} hp={rig.Life:F1} shots={session.Shots} active={session.ActiveShafts}");
                rig.VerifyFrame();
                Photo("live-"+i);
                Expect(session.Shots==i+1 && session.ActiveShafts==i+1 && rig.Pinned && rig.Alive,"live shot "+i);
                if (i<2) foreach(var step in KeyTap(Key.F4,21)) yield return step;
            }
            foreach (var member in game.Lanes) Expect(member.Pinned && member.Alive && member.Fired==0,"concurrent holds");
            foreach(var step in KeyTap(Key.F7)) yield return step;
            foreach(var step in KeyTap(Key.Digit2)) yield return step;
            foreach(var step in KeyTap(Key.F7,16)) yield return step;
            Expect(session.ActiveShafts==2 && game.Lanes[0].Pinned && game.Lanes[2].Pinned && !game.Lanes[1].Visible,"isolation");
            foreach(var step in KeyTap(Key.F8,29)) yield return step;
            Expect(!game.Lanes[2].Pinned && game.Lanes[2].Alive && game.Lanes[0].Pinned,"independent release");
            foreach(var step in KeyTap(Key.F4,28)) yield return step;
            Expect(game.Focus.Slot==0,"skip hidden");
            foreach(var step in KeyTap(Key.F9,21)) yield return step;
            Expect(session.ActiveShafts==1 && !game.Lanes[0].Pinned && game.Lanes[0].Life>99,"reset only one");
            Debug.Log($"KV-CAMPUS INDEPENDENT bolt={bolt} alive=3 held=3 removed=1 released=1 reset=1");
        }

        IEnumerable OnFoot(KvartalGame game)
        {
            // No map, fast travel, direct deployment or station activation.
            Expect(game.Station==-1,"start without station");
            foreach(var point in new[]{city.Street(1256,-385),city.Street(1256,-394),city.Street(1248,-396)})
                foreach(var step in WalkTo(point)) yield return step;
            Type(dx:Mathf.DeltaAngle(view.transform.eulerAngles.y,0));
            yield return null;
            foreach(var step in KeyTap(Key.None,25)) yield return step;
            int count=0;
            foreach(var block in game.Team.GetComponentsInChildren<MeshRenderer>())
            {
                if (block.name!="Concrete barrier") continue;
                var p=view.WorldToViewportPoint(block.bounds.center);
                if(p.z>0 && p.x>0 && p.x<1 && p.y>0 && p.y<1) count++;
            }
            Photo("foot");
            Expect(game.Station==-1 && count==3 && maxDelta<1 && metres>20,"field on foot");
            Debug.Log($"KV-CAMPUS FOOT officers={game.Team.Officers.Count} barriers={count} menu=False distance={metres:F2}");
        }

        IEnumerable Campus(KvartalGame game)
        {
            void Ready()
            {
                foreach(var unit in game.Lanes)
                {
                    Expect(unit.Fitted && unit.Visible && unit.Alive && unit.Panel.activeSelf,"missing rig "+unit.Engine);
                }
                CheckSchoolRoster(game);
                Expect(game.Team.Window.isActiveAndEnabled,"field glass");
                Expect(game.Fauna.Dog.gameObject.activeInHierarchy && game.Fauna.Wolf.gameObject.activeInHierarchy,"animal");
            }
            Ready();
            foreach(var checkedRig in game.Lanes) checkedRig.VerifyFrame();
            Photo("opening");
            foreach(var step in KeyTap(Key.F7)) yield return step;
            Expect(guide.Open && Time.timeScale==0,"F7");
            Photo("modules");
            foreach(int i in new[]{0,1,2,3,4,5,6,7,8})
            {
                bool before=game.Installed(i);
                foreach(var step in KeyTap((Key)((int)Key.Digit1+i))) yield return step;
                Expect(i==8 ? !game.Installed(i) : game.Installed(i)!=before,"toggle "+i);
                foreach(var step in KeyTap((Key)((int)Key.Digit1+i))) yield return step;
                Expect(game.Installed(i)==before,"restore "+i);
            }
            foreach(var step in KeyTap(Key.Digit0,8)) yield return step;
            Expect(!guide.Niva.isActiveAndEnabled && !guide.Patrol.isActiveAndEnabled,"remove cars");
            foreach(var step in KeyTap(Key.Digit0,8)) yield return step;
            Expect(guide.Niva.isActiveAndEnabled && guide.Patrol.isActiveAndEnabled,"restore cars");
            foreach(var step in KeyTap(Key.F7,55)) yield return step;
            Ready();
            foreach(var step in KeyTap(Key.F2,16)) yield return step;
            for(int i=0;i<3;i++)
            {
                var rig=game.Focus;
                Expect(rig.Slot==i,"F4 wrong station "+rig.Slot);
                Photo("actor-"+i);
                bool was=rig.Civilian;
                foreach(var step in KeyTap(Key.F10,13)) yield return step;
                Expect(was!=rig.Civilian && rig.Fitted,"skin swap");
                Photo("swap-"+i);
                foreach(var step in KeyTap(Key.F10,15)) yield return step;
                for (int j=1;j<=3;j++)
                {
                    foreach(var step in KeyTap(Key.F3,14)) yield return step;
                    Expect(rig.Preset==j%3 && rig.Alive,"response preset");
                }
                for (int j=0;j<22;j++)
                {
                    Type(Key.H,dx:j>7 ? .20f : 0);
                    yield return null;
                    if (j==7) Expect(rig.Dragging,"no hand grab on "+rig.Engine);
                }
                foreach(var step in KeyTap(Key.None,8)) yield return step;
                Expect(!rig.Dragging,"stale grab");
                Debug.Log($"KV-CAMPUS GRAB {rig.Engine} held=True released=True");
                foreach(var step in KeyTap(Key.F9,12)) yield return step;
                foreach(var step in KeyTap(Key.P,26)) yield return step;
                foreach(var step in KeyTap(Key.F9,18)) yield return step;
                foreach(var step in KeyTap(Key.F8)) yield return step;
                Expect(!rig.Panel.activeSelf,"remove support");
                foreach(var step in KeyTap(Key.F8)) yield return step;
                foreach(var step in KeyTap(Key.F4,23)) yield return step;
            }
            foreach(var step in KeyTap(Key.M)) yield return step;
            Photo("map");
            foreach(var step in KeyTap(Key.Tab)) yield return step;
            Photo("road");
            foreach(var step in KeyTap(Key.M)) yield return step;
            foreach(var stop in new[]{3,4,5,6,7,8,1,2})
            {
                foreach(var step in VisitStop(stop)) yield return step;
                Photo("stop-"+stop);
                foreach(var step in KeyTap(Key.None,18)) yield return step;
            }
            Ready();
            Debug.Log($"KV-CAMPUS PASS modules=10 lanes=3 officers={game.Team.Officers.Count} cells=2");
        }

        IEnumerator CheckOneMap(string test)
        {
            while (!pilot.CanUseWeapon) yield return null;
            city = pilot.District;
            guide = FindFirstObjectByType<OneMapGuide>();
            var owner=FindFirstObjectByType<KvartalGame>();
            stand = owner.Lanes[0];
            sceneHandle = pilot.gameObject.scene.handle;
            previousMapPoint = pilot.PlayerPosition;
            Expect(guide && stand && city && FindObjectsByType<NivaPilot>(FindObjectsSortMode.None).Length==1 &&
                FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length==1 &&
                FindObjectsByType<Camera>(FindObjectsSortMode.None).Length==1 &&
                guide.Niva && guide.Patrol && guide.Niva!=guide.Patrol, "player, camera or car identity");
            Expect(pilot.InTavda && pilot.gameObject.scene.name=="Tavda" && stand.Visible && stand.NearStand &&
                UnityEngine.SceneManagement.SceneManager.sceneCount==1 &&
                !GameObject.Find("Daytime courtyard") && !FindFirstObjectByType<CourtyardMission>() &&
                !FindFirstObjectByType<SchoolSite>() && checkpoint==null && save==null && load==null &&
                city.CellAt(pilot.PlayerPosition)=="Q01" && city.ActiveGroups==6,
                "wrong spawn, fixture visible, or unexpected mission");
            var route = OneMapRoute.Build(city,out int park);
            CheckSchoolRoster(owner);
            Debug.Log($"KV-ONE BEGIN {test} scene={sceneHandle} route={route.Length} park={park} pilot={pilot.GetInstanceID()}");
            for (int i=0;i<18;i++) { Type(); yield return null; }
            if (test=="mud" || test=="mudwalk" || test=="mudpatrol" || test=="mudcontrol" || test=="muddeep" || test=="mudsteps")
            {
                foreach(var step in MudRun(owner,test)) yield return step;
            }
            else if (test=="recoverymenu")
            {
                foreach(var step in RecoveryMenu(owner)) yield return step;
            }
            else if (test=="recoverygroup")
            {
                foreach(var step in RecoveryGroup(owner)) yield return step;
            }
            else if (test=="profile" || test=="restore")
            {
                foreach(var step in ProfileCheck(owner,test=="restore")) yield return step;
            }
            else if (test=="wheels" || test=="offroad")
            {
                foreach (var step in Wheels(owner,route,park,test=="offroad")) yield return step;
            }
            else if (test=="limbs")
            {
                foreach (var step in LimbChecks(owner)) yield return step;
            }
            else if (test=="bodies")
            {
                foreach (var step in AnimalChecks(owner)) yield return step;
            }
            else if (test=="united")
            {
                foreach (var step in United(owner,route,park)) yield return step;
            }
            else if (test=="campus" || test=="lane" || test=="fit")
            {
                foreach(var step in Campus(owner)) yield return step;
            }
            else if (test=="people" || test=="team" || test=="damage" || test=="cars" || test=="animals")
            {
                var game=FindFirstObjectByType<KvartalGame>();
                Expect(game && game.Station==-1 && game.Destruction.isActiveAndEnabled &&
                    game.Team.isActiveAndEnabled && game.Fauna.isActiveAndEnabled,"clean world");
                var sequence=test switch
                {
                    "people"=>CheckResidents(game),
                    "damage"=>CheckDamage(game),
                    "cars"=>CheckCars(game),
                    "team"=>CheckTeam(game),
                    _=>CheckAnimals(game)
                };
                foreach(var frame in sequence) yield return frame;
            }
            else if (test=="sound")
            {
                foreach (var frame in CheckAudio()) yield return frame;
            }
            else if (test=="map")
            {
                foreach (var frame in CheckMap()) yield return frame;
            }
            else if (test=="carcrowd" || test=="patrolcrowd")
            {
                foreach(var tick in DriveGroup(owner,test=="patrolcrowd")) yield return tick;
            }
            else if (test=="contactarsa" || test=="contactopen")
            {
                bool arsa=test=="contactarsa";
                owner.SelectRoadEngine(arsa ? 1 : 2);
                foreach(var tick in DriveContacts(owner,route,park,!arsa)) yield return tick;
                foreach(var actor in owner.Road) Expect(actor.GroupArsa==arsa,"road engine after F9");
            }
            else if (test=="presets")
            {
                foreach(var frame in CheckMuscleImport(owner)) yield return frame;
            }
            else if (test=="bloodmenu")
            {
                foreach(var frame in BloodMenu(owner)) yield return frame;
            }
            else if (test=="bumpers")
            {
                foreach (var frame in CheckBumpers()) yield return frame;
            }
            else if (test=="drivetrain" || test=="patroldrive")
            {
                foreach (var frame in CheckDrivetrain(test=="patroldrive")) yield return frame;
            }
            else if (test=="range")
            {
                foreach (var frame in CheckRange()) yield return frame;
            }
            else if (test=="forward")
            {
                foreach (var frame in KeyTap(Key.F11,28)) yield return frame;
                foreach (var frame in CheckForward(route,park)) yield return frame;
                foreach (var actor in owner.Road)
                {
                    var min=actor.MinRoadHeight;
                    Debug.Log(FormattableString.Invariant($"KV-ROAD GROUND engine={actor.Engine} min={min:F4}"));
                    Expect(float.IsFinite(min) && min>-.20f, "road actor below native ground "+actor.Engine);
                }
            }
            else if (test=="arsenal")
            {
                foreach (var frame in CheckArsenal()) yield return frame;
            }
            else if (test=="carry")
            {
                foreach (var frame in CheckCarry()) yield return frame;
            }
            else if (test=="together" || test=="bolts")
            {
                foreach(var step in Together(owner,test=="bolts")) yield return step;
            }
            else if (test=="standing")
            {
                foreach(var tick in StandingFire(owner)) yield return tick;
            }
            else if (test=="retaliate")
            {
                foreach(var tick in GuardFire(owner)) yield return tick;
            }
            else if (test=="balance" || test=="injury")
            {
                foreach(var tick in CheckReaction(owner,test=="injury")) yield return tick;
            }
            else if (test=="traffic" || test=="patrol")
            {
                foreach(var tick in DriveContacts(owner,route,park,test=="patrol")) yield return tick;
            }
            else if (test=="restart")
            {
                foreach(var step in KeyTap(Key.Digit4,34)) yield return step;
                for(int i=0;i<85;i++) {Type(fire:true); yield return null;}
                foreach(var step in KeyTap(Key.None,35)) yield return step;
                Expect(session.Shots==1,"no dirty ammo");
                foreach (var step in CheckParkedTransfer()) yield return step;
                Expect(session.Shots == 1, "ammo retained during vehicle change");
                foreach(var step in KeyTap(Key.F7)) yield return step;
                foreach(var step in KeyTap(Key.Digit2)) yield return step;
                Expect(!owner.Lanes[1].Visible,"module still present");
                foreach(var step in KeyTap(Key.Backspace)) yield return step;
                Expect(guide.Open && !owner.Lanes[1].Visible,"unconfirmed restart");
                Photo("confirm");
                foreach(var step in KeyTap(Key.Backspace,45)) yield return step;
                throw new InvalidOperationException("reset was not triggered");
            }
            else if (test=="fresh")
            {
                Expect(!owner.GroundReturn && !guide.Open && Time.timeScale==1 && session.Shots==0 && session.ActiveShafts==0 &&
                    health.Hp==100 && !pilot.IsDriving && guide.Niva.isActiveAndEnabled,"dirty state");
                foreach(var unit in owner.Lanes)
                    Expect(unit.Visible && unit.Alive && !unit.Pinned && unit.Life>99 && unit.Panel.activeSelf,"dirty rig");
                Expect(guide.Niva.HasCenterLock && !guide.Niva.CenterLocked && !guide.Niva.LowRange &&
                    guide.Niva.Gear == 1 && !guide.Patrol.HasCenterLock && !guide.Patrol.CenterLocked &&
                    !guide.Patrol.LowRange, "dirty transfer after restart");
                Debug.Log("KV-TRANSFER fresh=True high=True unlocked=True");
                Debug.Log("KV-SUITE CLEAN camera=1 player=1 hp=100 shots=0 holds=0 rigs=3");
            }
            else if (test=="foot")
            {
                foreach(var step in OnFoot(owner)) yield return step;
            }
            else if (test=="walk")
            {
                foreach(var step in KeyTap(Key.F11,30)) yield return step;
                maxDelta=0;
                for(int i=route.Length-3;i>=2;i--)
                    foreach (var step in WalkTo(i==park ? city.Street(1215.5f,-221) : route[i])) yield return step;
                for(int i=3;i<route.Length-1;i++)
                    foreach (var step in WalkTo(i==park ? city.Street(1215.5f,-221) : route[i])) yield return step;
                Expect(guide.AtGate && stand.Visible && maxDelta<.5f && metres>620 && passed.Contains("Q02"),"walk continuity");
            }
            else throw new InvalidOperationException("unknown journey");
            CheckSchoolRoster(owner);
            Debug.Log(FormattableString.Invariant($"KV-ONE END test={test} metres={metres:F2} maxStep={maxDelta:F3} frames={steps} wheelFrames={wheelFrames} lowWheels={noWheels} area={guide.Area} scene={sceneHandle} loads={city.LoadedGroups} unloads={city.ReleasedGroups} recoveries={city.Repairs} hp={health.Hp:F1}"));
        }
    }
}
#endif
