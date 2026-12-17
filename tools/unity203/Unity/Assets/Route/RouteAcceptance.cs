using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Kvartal.Route
{
    // Only enabled by --verify-route in a dedicated run directory. Exercise
    // both real scenes, the same menu commands, motor and CharacterController.
    internal sealed class RouteAcceptance
    {
        readonly RouteGame game;
        readonly string directory, report;
        readonly bool cold, probeCurtains;
        readonly WaitForFixedUpdate tick = new WaitForFixedUpdate();
        RouteRun Run => game.Run;
        RouteScene World => game.World;
        RouteUI Menu => game.Menu;

        public RouteAcceptance(RouteGame game, string directory)
        {
            this.game = game;
            this.directory = directory;
            var args = Environment.GetCommandLineArgs();
            cold = Array.IndexOf(args,"--resume-route")>=0;
            probeCurtains = Array.IndexOf(args,"--probe-curtains")>=0;
            report = Path.Combine(directory, cold ? "cold.txt" : "route.txt");
        }

        void Log(string line)
        {
            Debug.Log(line);
            File.AppendAllText(report,line+Environment.NewLine);
        }

        static void Require(bool ok,string condition)
        {
            if (!ok) throw new InvalidOperationException(condition);
        }

        public IEnumerator Execute()
        {
            var checks = (cold ? ColdStart() : Scenarios()).GetEnumerator();
            while (true)
            {
                try { if (!checks.MoveNext()) break; }
                catch (Exception error)
                {
                    Debug.LogException(error);
                    Log("FAIL "+error);
                    Log("Failures: 1");
                    Application.Quit(1);
                    yield break;
                }
                yield return checks.Current;
            }
            Log("Failures: 0");
            Application.Quit(0);
        }

        IEnumerable<object> Frame(string name)
        {
            yield return null;
            yield return new WaitForEndOfFrame();
            int w = Screen.width, h = Screen.height;
            var image = new Texture2D(w,h,TextureFormat.RGB24,false);
            try
            {
                image.ReadPixels(new Rect(0,0,w,h),0,0,false);
                image.Apply(false,false);
                var pixels = image.GetPixels32();
                int min=255, max=0, count=0, pink=0;
                for (int y=h/5; y<4*h/5; y+=5)
                for (int x=w/4; x<9*w/10; x+=5)
                {
                    var p = pixels[x+y*w];
                    int luma = (p.r*3+p.g*6+p.b)/10;
                    min = Math.Min(min,luma);
                    max = Math.Max(max,luma);
                    if (p.r>224 && p.b>224 && p.g<35) pink++;
                    count++;
                }
                File.WriteAllBytes(Path.Combine(directory,name+".png"),image.EncodeToPNG());
                Require(max-min>22 && pink*100<count && w>=960 && h>=540,
                    $"Image {name}: {w}x{h} range={min}-{max} magenta={pink}/{count}");
                Log($"FRAME {name} {w}x{h} range={min}-{max}");
            }
            finally { UnityEngine.Object.Destroy(image); }
        }

        IEnumerable<object> CurtainProbe()
        {
            var visual = World.transform.Find("Visual");
            var details = visual.Find("Details").GetComponent<MeshRenderer>();
            var curtains = visual.Cast<Transform>().Where(child=>child.name=="tulle" || child.name=="drape")
                .Select(child=>child.GetComponent<MeshRenderer>()).ToArray();
            Require(curtains.Length==12 && curtains.All(r=>r && r.sharedMaterial.shader.name=="Kvartal/Room" &&
                r.sharedMaterial.GetTag("RenderType",false)=="Opaque"),"Expected 12 opaque 203 curtains");
            Require(details && details.enabled && details.shadowCastingMode==ShadowCastingMode.On,
                "Expected visible 203 Details with standard shadow casting");
            Log($"CURTAINS camera={World.eye.transform.position:F3} rotation={World.eye.transform.rotation:F5} " +
                $"path={World.eye.actualRenderingPath} cloth={curtains.Length} " +
                $"shadowCasterPass={curtains[0].sharedMaterial.FindPass("ShadowCaster")}");

            var casts = curtains.Select(r=>r.shadowCastingMode).ToArray();
            var receives = curtains.Select(r=>r.receiveShadows).ToArray();
            try
            {
                // Hide the imported window details in the colour pass only.
                details.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                foreach (var t in Frame("inside203_details_hidden")) yield return t;
                details.shadowCastingMode = ShadowCastingMode.On;

                foreach (var r in curtains) r.receiveShadows = false;
                foreach (var t in Frame("inside203_curtains_no_receive")) yield return t;
                for (int i=0; i<curtains.Length; i++) curtains[i].receiveShadows = receives[i];

                foreach (var r in curtains) r.shadowCastingMode = ShadowCastingMode.Off;
                foreach (var t in Frame("inside203_curtains_no_cast")) yield return t;
            }
            finally
            {
                details.shadowCastingMode = ShadowCastingMode.On;
                for (int i=0; i<curtains.Length; i++)
                {
                    curtains[i].shadowCastingMode = casts[i];
                    curtains[i].receiveShadows = receives[i];
                }
            }
        }

        IEnumerable<object> WaitForScene(Phase expected)
        {
            float end = Time.realtimeSinceStartup+90;
            while (game.Busy && Time.realtimeSinceStartup<end) yield return null;
            Require(!game.Busy && Run.Stage==expected && game.Error==null,
                $"Expected {expected}, got {Run.Stage}: {game.Error}");
            bool title = expected==Phase.Title;
            Require(game.backdrop.activeSelf==title && SceneManager.sceneCount==(title?1:2) &&
                (title ? !World : World && World.eye.isActiveAndEnabled), "Scene/camera ownership");
        }

        IEnumerable<object> Freeze(bool capture=false)
        {
            var at = Run.At;
            var rotation = World.eye.transform.rotation;
            var car = World.car.root.position;
            int ticks = Run.Ticks, moves = World.Moves;
            var phase = Run.Stage;
            game.Pause(true);
            Require(Run.Paused && Time.timeScale==0 && AudioListener.pause && !Run.Controlling &&
                Menu.Enabled(Choice.Retry)==(phase==Phase.Walking),"Pause ownership");
            Menu.Select(Choice.Options);
            yield return null;
            Menu.Select(Choice.Back);
            for (int i=0; i<4; i++)
            {
                Run.Look(120,40);
                game.Skip();
                game.Step(0,1);
                yield return null;
            }
            if (capture) foreach (var t in Frame("pause")) yield return t;
            Require(Run.Paused && Run.Ticks==ticks && Run.Stage==phase && World.Moves==moves &&
                World.car.root.position==car && World.eye.transform.rotation==rotation &&
                Run.At.Equals(at),"Movement or clock leaked during pause");
            Menu.Select(Choice.Resume);
            Require(!Run.Paused && !AudioListener.pause && Time.timeScale==1,"Resume");
            Log("PASS RT-06 pause "+phase);
        }

        IEnumerable<object> Start(bool skip,bool capture)
        {
            Require(Run.Stage==Phase.Title && !game.Busy && !World,"Title before new game");
            bool present = File.Exists(game.FileName);
            Menu.Select(Choice.New);
            if (present)
            {
                Require(Menu.Selected==Choice.Cancel && !game.Busy,"Confirm before overwrite");
                Menu.Select(Choice.Cancel);
                Require(Menu.Selected==Choice.Continue,"Cancel lost save");
                Menu.Select(Choice.New);
                Menu.Select(Choice.Confirm);
            }
            Require(game.Busy && Run.Stage==Phase.Loading && !Run.Controlling && !game.Begin(false),"Loading");
            if (capture) foreach (var t in Frame("loading")) yield return t;
            foreach (var t in WaitForScene(Phase.Driving)) yield return t;
            Require(!World.capsule.enabled && World.Restores==0 && World.Moves==0 &&
                World.GetComponent<Room203>()==null && World.GetComponentsInChildren<Rigidbody>().Length==28,
                "203 import or capsule active before handover");
            Log("PASS RT-02 loading and shared 203");
            for (int n=0; n<45; n++) { yield return tick; game.Step(0,1); }
            Require(Run.Ticks==45 && Run.Stage==Phase.Driving && Run.Distance>0 &&
                Run.Distance<17 && World.car.root.position.z < -RouteRun.Park.Z,"Ride did not move");
            if (capture) foreach (var t in Frame("drive")) yield return t;
            foreach (var t in Freeze()) yield return t;
            if (skip) game.Skip();
            else
            {
                for (int n=45; n<383; n++) { yield return tick; game.Step(0,1); }
                Require(Run.Stage==Phase.Driving && Run.Ticks==383,"Ride cut short");
                yield return tick;
                game.Step(0,1);
            }
            var park = RouteRun.Park;
            Require(Run.Stage==Phase.Parked && Run.Ticks==0 &&
                Vector3.Distance(World.car.root.position,new Vector3(park.X,park.Y,-park.Z))<.001f &&
                !World.capsule.enabled && !Run.CanRetry && World.Restores==0,"First press/parking");
            foreach (var t in Freeze()) yield return t;
            if (skip) game.Skip();
            for (int n=0; n<53; n++) { yield return tick; game.Step(0,1); }
            if (skip) game.Skip();
            Require(Run.Stage==Phase.Parked && Run.Ticks==53,"Early press");
            yield return tick;
            game.Step(0,1);
            Require(Run.Stage==Phase.Parked && Run.Ticks==54 && World.Moves==0 && !Run.Controlling,
                "Key was buffered or control transferred early");
            if (capture) foreach (var t in Frame("parked")) yield return t;
            if (skip) game.Skip();
            else
            {
                for (int n=54; n<98; n++) { yield return tick; game.Step(0,1); }
                Require(Run.Stage==Phase.Parked && Run.Ticks==98,"Early automatic handover");
                yield return tick;
                game.Step(0,1);
            }
            Require(Run.Controlling && World.Restores==1 && World.Moves==0 && World.capsule.enabled &&
                Run.Stored && Run.Checkpoint.Id==PointId.Yard && Run.At.DistanceXZ(15,20.55f)<.001f,
                "Handover or yard slot");
            Log(skip ? "PASS RT-04 skip parked, blocked ticks 0/53, accepted 54" :
                "PASS RT-03 full 384+99 ticks");
            CheckHandoverPresentation();
            Log("PASS RT-05 handover "+Run.At);
            if (capture) foreach (var t in Frame("yard")) yield return t;
        }

        void CheckHandoverPresentation()
        {
            const float eyeTolerance = .001f, lidTolerance = .25f;
            float eyeY = World.eye.transform.position.y, feetY = Run.At.Y;
            float eyeHeight = eyeY-feetY;
            bool eyeOk = Mathf.Abs(eyeHeight-RouteRun.Eye)<eyeTolerance;
            Log(FormattableString.Invariant(
                $"RT-05 eye ok={eyeOk} eyeY={eyeY:F6} feetY={feetY:F6} height={eyeHeight:F6} expected={RouteRun.Eye:F6} tolerance={eyeTolerance:F6}"));

            // Euler decompositions can fold X past 90 degrees into Y and Z.
            const float openDegrees = 1.755f*Mathf.Rad2Deg;
            var rotation = World.car.lid.localRotation;
            var expected = Quaternion.AngleAxis(openDegrees,Vector3.right);
            float error = Quaternion.Angle(rotation,expected);
            bool lidOk = error<lidTolerance;
            Log(FormattableString.Invariant(
                $"RT-05 lid ok={lidOk} localRotation={rotation:F5} euler={rotation.eulerAngles:F3} expectedX={openDegrees:F3} errorDeg={error:F3} toleranceDeg={lidTolerance:F3}"));

            bool motorPlaying = World.car.motor.isPlaying;
            Log($"RT-05 engine ok={!motorPlaying} isPlaying={motorPlaying} expected=False");
            Require(eyeOk && lidOk && !motorPlaying,"RT-05 handover presentation");
        }

        string DoorState(RouteDoor door) => FormattableString.Invariant(
            $"feetUnity={World.capsule.transform.position:F3} hinge={door.hinge:F3} panel={door.panel.bounds.center:F3} direction={door.Direction} moving={door.Moving} layer={door.panel.gameObject.layer}");

        void FacePanel(RouteDoor door,string name,string action)
        {
            var v = (door.panel.bounds.center-World.eye.transform.position).normalized;
            var direction = Quaternion.LookRotation(v).eulerAngles;
            Run.Look(Mathf.DeltaAngle(Run.Yaw,direction.y),Mathf.DeltaAngle(Run.Pitch,direction.x));
            World.Present(Run,Menu.Fov,1);
            var target = World.TargetDoor();
            Require(target==door,FormattableString.Invariant(
                $"Door {name} {action} target={target?.leaf.name ?? "none"} look={World.eye.transform.forward:F3} {DoorState(door)}"));
            game.UseDoor();
            Require(door.Moving,$"Door {name} {action} did not start {DoorState(door)}");
        }

        IEnumerable<object> Door(RouteDoor door,string name)
        {
            FacePanel(door,name,"close");
            for (int n=0; n<45; n++) { yield return tick; game.Step(0,0); }
            string closed = $"Door {name} after close {DoorState(door)}";
            Log(closed);
            Require(!door.Moving && door.Direction==0 && door.panel.gameObject.layer==0,closed);
            FacePanel(door,name,"open");
            for (int n=0; n<55; n++) { yield return tick; game.Step(0,0); }
            string opened = $"Door {name} after open {DoorState(door)}";
            Log(opened);
            Require(!door.Moving && door.Direction!=0 && door.panel.gameObject.layer==9,opened);
            Log("PASS RT-10 close/open "+name);
        }

        IEnumerable<object> Walk(bool via, bool tail, bool capture)
        {
            int restores = World.Restores, steps = World.Moves;
            var driver = new RouteWalk(Run,Log);
            foreach (var target in RouteWalk.Path(via,tail))
            {
                if (!tail && via && target.Name=="inside103")
                    foreach (var t in Door(World.lower,"103")) yield return t;
                if (!tail && target.Name=="inside203")
                    foreach (var t in Door(World.upper,"203")) yield return t;
                foreach (float w in driver.Approach(target))
                {
                    yield return tick;
                    game.Step(0,w);
                }
                Require(World.Grounded && World.Restores==restores,"Ground contact/placement at "+target.Name);
                switch (target.Name)
                {
                    case "inside103":
                        Require(Run.Visited103 && !Run.Reached203,"103 visit");
                        if (!cold) foreach (var t in Frame("inside103")) yield return t;
                        break;
                    case "stairs":
                        Require(Run.Checkpoint.Id==(via ? PointId.Stairs : PointId.Yard),"Checkpoint timing");
                        break;
                    case "flight1":
                        Require(Run.Visited103==via && Run.Stored && Run.Checkpoint.Id==PointId.Stairs,
                            "No stairs checkpoint or forced detour");
                        break;
                    case "landing":
                        foreach (var t in Freeze(capture)) yield return t;
                        break;
                    case "outside203":
                        Require(!Run.Reached203,"203 triggered in corridor");
                        break;
                    case "inside203":
                        Require(Run.Reached203 && Mathf.Abs(Run.At.Y-4.35f)<.04f,"203 trigger");
                        break;
                }
                if (capture && (target.Name=="entrance" || target.Name=="flight1" || target.Name=="landing" ||
                    target.Name=="outside203" || target.Name=="inside203"))
                    foreach (var t in Frame(target.Name)) yield return t;
                if (probeCurtains && capture && target.Name=="inside203")
                    foreach (var t in CurtainProbe()) yield return t;
            }
            Require(Run.Visited103==via && World.Restores==restores && World.Moves-steps==Run.Steps &&
                driver.Travel>(tail?17:via?55:38),"Non-continuous walk or wrong branch");
            Log(FormattableString.Invariant(
                $"PASS RT-07 via103={via} stairsStart={tail} metres={driver.Travel:F3} maxXZ={driver.MaxStep:F4} maxY={driver.MaxRise:F4} placements=0"));
        }

        void Restored(RouteSave point)
        {
            Require(Run.Controlling && Run.Checkpoint.Id==point.Id && Run.Visited103==point.Visited103 &&
                !Run.Reached203 && Run.Yaw==point.Yaw && Run.Pitch==point.Pitch &&
                World.Door103==point.Door103 && World.Door203==point.Door203 &&
                Run.At.DistanceXZ(point.At.X,point.At.Z)<.002f && Math.Abs(Run.At.Y-point.At.Y)<.002f,
                "Checkpoint mismatch "+point.Id);
        }

        IEnumerable<object> RetryAndContinue()
        {
            var point = Run.Checkpoint;
            int restores = World.Restores;
            Run.Look(56,12);
            for (int i=0;i<9;i++) { yield return tick; game.Step(0,1); }
            game.Pause(true);
            Menu.Select(Choice.Retry);
            Require(World.Restores==restores+1 && Time.timeScale==1 && !AudioListener.pause,"Retry from pause");
            Restored(point);
            Log("PASS RT-08 retry "+point.Id);
            foreach (var t in Title()) yield return t;
            Require(Menu.Selected==Choice.Continue && Menu.Enabled(Choice.Continue),"Continue disabled");
            Menu.Select(Choice.Continue);
            foreach (var t in WaitForScene(Phase.Walking)) yield return t;
            Restored(point);
            Require(World.Restores==1 && Run.Saves==0 && !World.car.motor.isPlaying,"Continue replayed drive");
            Log("PASS RT-09 reload "+point.Id);
        }

        IEnumerable<object> Title()
        {
            game.Pause(true);
            Menu.Select(Choice.Title);
            foreach (var t in WaitForScene(Phase.Title)) yield return t;
        }

        IEnumerable<object> Scenarios()
        {
            yield return null;
            Require(Run.Stage==Phase.Title && !File.Exists(game.FileName) && !Menu.Enabled(Choice.Continue),
                "Expected a new, isolated run");
            foreach (var t in Frame("menu")) yield return t;
            Log("PASS RT-01 menu, empty slot");
            foreach (bool skip in new[]{false,true})
            foreach (bool via in new[]{false,true})
            {
                Log($"TEST skip={skip} via103={via}");
                bool capture = !skip && !via;
                foreach (var t in Start(skip,capture)) yield return t;
                foreach (var t in Walk(via,false,capture)) yield return t;
                foreach (var t in RetryAndContinue()) yield return t;
                foreach (var t in Title()) yield return t;
            }
            // Exercise the first save separately so no retry is part of the four walks.
            Log("TEST yard");
            foreach (var t in Start(true,false)) yield return t;
            foreach (var t in RetryAndContinue()) yield return t;
            foreach (var t in Walk(true,false,false)) yield return t;
            Require(Run.Stored && Run.Checkpoint.Id==PointId.Stairs && Run.Checkpoint.Visited103,
                "Missing save for process restart");
            Log("PASS RT-11 yard continuation to 203, stairs slot ready");
        }

        IEnumerable<object> ColdStart()
        {
            yield return null;
            var point = Run.Checkpoint;
            Require(Run.Stage==Phase.Title && Menu.Selected==Choice.Continue &&
                point!=null && point.Id==PointId.Stairs && point.Visited103,"Missing cold slot");
            Menu.Select(Choice.Continue);
            foreach (var t in WaitForScene(Phase.Walking)) yield return t;
            Restored(point);
            foreach (var t in Walk(true,true,false)) yield return t;
            foreach (var t in Frame("cold203")) yield return t;
            var driver = new RouteWalk(Run,Log);
            foreach (var target in RouteWalk.Descent())
                foreach (float w in driver.Approach(target)) { yield return tick; game.Step(0,w); }
            Require(World.Restores==1 && World.Grounded && Run.At.Z>20 && Run.At.Y<.1f,"Return to yard");
            Log("PASS RT-12 process restart, stairs to 203 and back to yard");
        }
    }
}
