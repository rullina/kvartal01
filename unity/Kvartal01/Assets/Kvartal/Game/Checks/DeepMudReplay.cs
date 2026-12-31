#if KVARTAL_ONE_MAP
using System.Collections;
using System.Linq;
using Kvartal.Vehicles.Drive;
using Kvartal.Vehicles.Pilot;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Mathf = UnityEngine.Mathf;

namespace Kvartal.Game.Checks
{
    public sealed partial class GameReplay
    {
        // Films are independent of the accumulated contact dose. An old player
        // with only DLLs swapped can exercise physics but cannot render new shaders.
        int MudFilms(NivaPilotCar car)
        {
            int mask=0;
            foreach(var r in car.GetComponentsInChildren<MeshRenderer>())
            {
                if(!r.enabled || r.name!="Wet soil film" || !r.sharedMaterial ||
                    r.sharedMaterial.shader.name!="Hidden/Kvartal/SoilFilm") continue;
                int slot=4;
                for(int i=0;i<4;i++)
                    if(r.transform.IsChildOf(car.WheelPivot(i))) { slot=i; break; }
                mask|=1<<slot;
            }
            return mask;
        }

        // Replay-only. Use the existing pilot and streets, no teleports or synthetic loads.
        IEnumerable DeepMud(KvartalGame game)
        {
            var mud=game.Mud;
            foreach(var f in VisitStop(7)) yield return f;
            foreach(var f in KeyTap(Key.E,26)) yield return f;
            var car=guide.Niva;
            Expect(pilot.IsDriving && pilot.ActiveCar==car,"deep mud entry");
            Vector3 origin=mud.At(0,0), forward=mud.At(0,1)-origin, side=mud.At(1,0)-origin;
            float Along(Vector3 point) => Vector3.Dot(point-origin,forward);
            float first=0, repeat=0, adjacent=0, virgin=0, oldCut=0, newCut=0, firstError=1, repeatError=1;
            float reverseSlip=0, forwardSlip=0, idle=0, roll=0, maxSink=0, lastSink=0;
            Vector3 lane=default;
            int phase=0, invalid=0, observed=0;
            void Read(NivaPilotCar vehicle, Wheel[] wheels)
            {
                float sink=0;
                for(int i=0;i<4;i++)
                {
                    var w=wheels[i];
                    if((!w.Touching || w.LoadN<40) && w.Mud!=0) invalid++;
                    sink+=(float)w.MudSink*.25f;
                    if(w.Mud<.75 || w.LoadN<40 || !w.Touching) continue;
                    observed++;
                    var p=new Vector3(w.MudPoint.X,w.MudPoint.Y,-w.MudPoint.Z);
                    float error=Mathf.Abs(Along(p)-1.65f);
                    if(i==1 && phase==0 && error<firstError)
                    {
                        firstError=error;
                        first=(float)w.MudSink;
                        virgin=(float)w.Rut;
                        lane=p;
                    }
                    if(i==1 && phase==2 && Horizontal(p-lane)<repeatError)
                    {
                        repeatError=Horizontal(p-lane);
                        repeat=(float)w.MudSink;
                        newCut=(float)w.Rut;
                    }
                    float slip=(float)(w.Speed-w.GroundSpeed);
                    if(phase==0 && w.GroundSpeed<0 && car.Gear<0)
                        reverseSlip=Mathf.Max(reverseSlip,-slip);
                    if(phase==2 && w.GroundSpeed>=0 && w.GroundSpeed<2 && car.Gear>0)
                        forwardSlip=Mathf.Max(forwardSlip,slip);
                }
                lastSink=sink;
                maxSink=Mathf.Max(maxSink,sink);
            }

            car.OnMudStep+=Read;
            try
            {
                int t=0;
                while(Along(car.transform.position)>-.48f)
                {
                    Expect(++t<1500,"reverse approach blocked");
                    Type(car.Speed<1.85f ? Key.S : Key.None);
                    yield return null;
                }
                for(t=0;t<240 && (car.Speed>.035f || t<20);t++)
                {
                    Type(Key.Space);
                    yield return null;
                }
                Expect(t<240 && car.Contacts==4 && firstError<.14f,"wet brake or first pass");
                phase=1;
                foreach(var f in KeyTap(Key.None,95)) yield return f;
                idle=lastSink;
                int settled=mud.Deposits;
                oldCut=mud.Rut(lane);
                adjacent=mud.Rut(lane+side*.43f);
                foreach(var f in KeyTap(Key.None,28)) yield return f;
                Expect(idle>.033f && Mathf.Abs(idle-lastSink)<.004f && settled==mud.Deposits,
                    "settling or idle marks");
                Expect(oldCut>virgin+.08f && oldCut>adjacent+.15f && adjacent<.05f,"shared rut locality");
                Photo("mud-settled");
                foreach(var f in KeyTap(Key.Escape,8)) yield return f;
                int count=mud.Sprays, ink=Ink(mud);
                foreach(var f in KeyTap(Key.None,20)) yield return f;
                Expect(pilot.MenuPaused && Time.timeScale==0 && mud.Deposits==settled && mud.Sprays==count &&
                    Ink(mud)==ink && mud.Rut(lane)==oldCut,"pause changed soil");
                foreach(var f in KeyTap(Key.Escape,9)) yield return f;
                phase=2;
                var pivot=car.WheelPivot(1);
                var prior=pivot.localRotation;
                bool snapped=false;
                t=0;
                while(Along(car.transform.position)<8)
                {
                    Expect(++t<1400,"forward departure blocked");
                    Type(car.Speed<2.55f ? Key.W : Key.None);
                    yield return null;
                    if(car.Gear>0 && car.Speed<2)
                    {
                        roll+=Quaternion.Angle(prior,pivot.localRotation);
                        if(!snapped && forwardSlip>.55f && mud.Clods>0)
                        {
                            Photo("mud-spin");
                            snapped=true;
                        }
                    }
                    prior=pivot.localRotation;
                }
                phase=3;
                foreach(var f in KeyTap(Key.None,55)) yield return f;
                Debug.Log(System.FormattableString.Invariant($"KV-MUD DEEP first={first:F4} repeat={repeat:F4} lateralError={repeatError:F3} virgin={virgin:F3} track={oldCut:F3} adjacent={adjacent:F3} return={newCut:F3} idle={idle:F4} max={maxSink:F4} exit={lastSink:F4} reverseSlip={reverseSlip:F2} forwardSlip={forwardSlip:F2} rollDeg={roll:F1} dirt={mud.Dirt:F3} sprays={mud.Sprays} unloadedErrors={invalid} observations={observed}"));
                Debug.Log($"KV-MUD FILMS niva={MudFilms(car)}");
                Expect(repeatError<.13f && newCut>virgin+.08f && repeat>first+.003f,"repeat did not deepen support");
                Expect(maxSink<=.1081f && invalid==0 && observed>40 && lastSink<.004f &&
                    mud.Rut(lane)>=oldCut && mud.PeakRut<=1,"dry exit or unsupported contact");
                Expect(reverseSlip>.25f && forwardSlip>.55f && roll>30 && snapped && mud.Sprays>0 &&
                    mud.Dirt>.05f && Ink(mud,true)>2500,"missing powered spin, deposits or spray");
            }
            finally {car.OnMudStep-=Read;}
            foreach(var f in SwitchModule(Key.J)) yield return f;
            Expect(!mud.Active && mud.Deposits==0 && mud.PeakRut==0 && mud.Rut(lane)==0 && mud.Clods==0 &&
                mud.Sprays==0 && mud.Dirt==0 && mud.PeakSink==0 && MudFilms(car)==0 && Ink(mud)==0,"deep mud clear");
            foreach(var f in SwitchModule(Key.J)) yield return f;
            Expect(mud.Active && mud.PeakRut==0 && Ink(mud)==0,"deep mud re-enable");
            Debug.Log("KV-MUD DEEP PASS");
        }

        IEnumerable DeepSteps(KvartalGame game)
        {
            var mud=game.Mud;
            foreach(var f in VisitStop(7)) yield return f;
            foreach(var f in WalkTo(mud.At(-1.2f,6.9f))) yield return f;
            foreach(var f in WalkTo(mud.At(-.55f,.1f))) yield return f;
            foreach(var f in KeyTap(Key.None,20)) yield return f;
            Expect(mud.WalkSink>.006f && mud.PeakWalkSink<=.0191f && mud.Steps>=4 &&
                mud.Sprays>0 && mud.Deposits==0 && mud.Tracks==0,"grounded gait");
            Expect(Mathf.Abs(pilot.WalkingController.transform.position.y-pilot.PlayerPosition.y-mud.WalkSink)<.001f,
                "sole and collision plane");
            int recorded=mud.Steps;
            float eye=pilot.PlayerPosition.y;
            int flight=0;
            for(int i=0;i<100;i++)
            {
                Type(i==0 ? Key.Space : Key.None);
                yield return null;
                if(pilot.PlayerPosition.y>eye+.07f)
                {
                    flight++;
                    Expect(mud.WalkSink<.001f && mud.Steps==recorded,"prints in flight");
                }
                if(flight>0 && pilot.WalkingController.isGrounded) break;
            }
            Expect(flight>0 && recorded==mud.Steps,"jump or idle step");
            foreach(var f in KeyTap(Key.None,14)) yield return f;
            foreach(var f in FaceMud(mud.At(-.55f,-4),45)) yield return f;
            var start=pilot.PlayerPosition;
            int reverse=0;
            while(Horizontal(pilot.PlayerPosition-start)<2.1f)
            {
                Expect(++reverse<320,"backward walk blocked");
                Type(Key.S);
                yield return null;
            }
            foreach(var f in KeyTap(Key.None,22)) yield return f;
            Expect(mud.Steps>recorded+1 && Mathf.Abs(mud.LeftSteps-mud.RightSteps)<=1 && Ink(mud)>100,
                "left/right reverse steps");
            Photo("mud-steps");
            int before=mud.Steps;
            foreach(var f in KeyTap(Key.Escape,8)) yield return f;
            Expect(pilot.MenuPaused && Time.timeScale==0,"walking pause");
            void Click(string name)
            {
                var b=FindObjectsByType<Button>(FindObjectsSortMode.None).Single(x=>x.name==name);
                ExecuteEvents.Execute(b.gameObject,new PointerEventData(EventSystem.current),ExecuteEvents.pointerClickHandler);
            }
            void Value(string name,float v) =>
                FindObjectsByType<Slider>(FindObjectsSortMode.None).Single(x=>x.name==name).value=v;
            Click("Машина");
            Value("Вязкость грязи, %",50);
            Value("Глубина грязи, %",75);
            Click("Отмена");
            Expect(mud.Strength==1 && mud.DepthScale==1,"mud cancel");
            Value("Вязкость грязи, %",50);
            Value("Глубина грязи, %",75);
            Click("Применить");
            Expect(Mathf.Abs(mud.Strength-.5f)<.001f && Mathf.Abs(mud.DepthScale-.75f)<.001f &&
                mud.Steps==before,"mud sliders");
            Photo("mud-esc");
            foreach(var f in KeyTap(Key.Escape,28)) yield return f;
            Expect(!pilot.MenuPaused && mud.WalkSink<.006f && mud.WalkSink>.001f,"walking depth change");
            foreach(var f in WalkTo(mud.At(-1.2f,7.1f))) yield return f;
            foreach(var f in KeyTap(Key.None,20)) yield return f;
            Expect(mud.WalkSink==0 && mud.PeakRut==0,"walking exit");
            Debug.Log($"KV-MUD STEPS left={mud.LeftSteps} right={mud.RightSteps} backwards={before-recorded} flight={flight} peak={mud.PeakWalkSink:F4} exit={mud.WalkSink:F4} visible={mud.VisibleSteps}");
            foreach(var f in SwitchModule(Key.J)) yield return f;
            Expect(!mud.Active && mud.WalkSink==0 && mud.PeakWalkSink==0 && mud.Steps==0 &&
                mud.Clods==0 && mud.Sprays==0 && Ink(mud)==0,"walk clear");
            Debug.Log("KV-MUD STEPS PASS");
        }
    }
}
#endif
