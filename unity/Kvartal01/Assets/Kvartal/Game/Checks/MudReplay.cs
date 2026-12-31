#if KVARTAL_ONE_MAP
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Kvartal.Game.Checks
{
    public sealed partial class GameReplay
    {
        // Test only. Read the texture bound to Living Mud, including both tyre lanes.
        int Ink(SchoolMud mud, bool pair=false, bool diagonal=false)
        {
            var rt=mud.Map;
            var previous=RenderTexture.active;
            var read=new Texture2D(rt.width,rt.height,TextureFormat.RGBA32,false,true);
            try
            {
                RenderTexture.active=rt;
                read.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0,false);
                var samples=read.GetPixels32();
                int left=0,right=0;
                for(int i=0;i<samples.Length;i++)
                    if(samples[i].a>24)
                    {
                        if(i%rt.width<rt.width/2) left++; else right++;
                    }
                Debug.Log($"KV-MUD INK left={left} right={right} tracks={mud.Tracks} steps={mud.Steps}");
                if(pair) Expect(left>500 && right>500,"missing tread lane");
                if(diagonal) CheckBootAxes(samples,rt.width,mud.Steps);
                return left+right;
            }
            finally
            {
                RenderTexture.active=previous;
                Destroy(read);
            }
        }

        // Compare each isolated print's second moments along and across a 45 degree path.
        // A mirrored shoe rotated in the wrong direction is perpendicular to this route.
        void CheckBootAxes(Color32[] pixels,int width,int steps)
        {
            var region=new System.Collections.Generic.List<int>(512);
            int parallel=0,sideways=0;
            for(int i=0;i<pixels.Length;i++)
            {
                if(pixels[i].a<=24) continue;
                region.Clear();
                pixels[i].a=0;
                region.Add(i);
                double u=0,v=0,uu=0,vv=0;
                for(int j=0;j<region.Count;j++)
                {
                    int at=region[j],x=at%width,y=at/width;
                    int along=x+y,across=x-y;
                    u+=along;v+=across;uu+=along*along;vv+=across*across;
                    for(int dy=-1;dy<=1;dy++)
                    for(int dx=-1;dx<=1;dx++)
                    {
                        int next=at+dx+width*dy;
                        if((uint)(x+dx)>=(uint)width || (uint)next>=(uint)pixels.Length || pixels[next].a<=24)
                            continue;
                        pixels[next].a=0;
                        region.Add(next);
                    }
                }
                int count=region.Count;
                if(count<80) continue;
                if(uu-u*u/count > 1.4*(vv-v*v/count)) parallel++;
                else sideways++;
            }
            Debug.Log($"KV-MUD AXES steps={steps} parallel={parallel} sideways={sideways}");
            Expect(parallel>=5 && parallel==steps && sideways==0,"misaligned diagonal boot");
        }

        IEnumerable FaceMud(Vector3 point,float pitch)
        {
            for(int i=0;i<26;i++)
            {
                var angles=view.transform.eulerAngles;
                Type(dx:Mathf.Clamp(Mathf.DeltaAngle(angles.y,Bearing(point-pilot.PlayerPosition)),-12,12),
                    dy:Mathf.Clamp(Mathf.DeltaAngle(pitch,angles.x),-9,9));
                yield return null;
            }
        }

        // Compare rotation and rolling distance on the same fixed ticks.
        sealed class RollMeter : System.IDisposable
        {
            readonly Kvartal.Vehicles.Pilot.NivaPilotCar car;
            double path, tread, angular, elapsed, maxDepth, prior;
            int count;
            readonly double[] depth=new double[5];
            readonly int[] samples=new int[5];

            internal RollMeter(Kvartal.Vehicles.Pilot.NivaPilotCar owner)
            {
                car=owner;
                car.OnMudStep+=Observe;
            }

            void Observe(Kvartal.Vehicles.Pilot.NivaPilotCar owner, Kvartal.Vehicles.Drive.Wheel[] wheels)
            {
                var w=wheels[1];
                if(!w.Touching || w.LoadN<40 || owner.Gear>=0) return;
                double dt=Time.fixedDeltaTime;
                path+=System.Math.Abs(w.GroundSpeed)*dt;
                tread+=System.Math.Abs(w.Speed)*dt;
                if(count>0) angular+=Mathf.Abs(Mathf.DeltaAngle((float)prior*Mathf.Rad2Deg,(float)w.Spin*Mathf.Rad2Deg));
                prior=w.Spin;
                count++;
                maxDepth=System.Math.Max(maxDepth,w.MudSink);
                if(w.Mud>.05 || elapsed>0)
                {
                    int bin=System.Math.Min(4,(int)(elapsed*4));
                    depth[bin]+=w.MudSink;
                    samples[bin]++;
                    elapsed+=dt;
                }
            }

            internal void Report(string vehicle,bool wet)
            {
                double Mm(int i)=>1000*depth[i]/System.Math.Max(1,samples[i]);
                Debug.Log(System.FormattableString.Invariant($"KV-ROLL car={vehicle} wet={wet} samples={count} travel={path:F3} tread={tread:F3} degrees={angular:F1} peakMm={maxDepth*1000:F2} quarterMm={Mm(0):F2},{Mm(1):F2},{Mm(2):F2},{Mm(3):F2}"));
                if(count<12 || path<1 || angular<=0 || (!wet && maxDepth!=0))
                    throw new System.InvalidOperationException("invalid wheel telemetry");
            }
            public void Dispose()=>car.OnMudStep-=Observe;
        }

        IEnumerable MudRun(KvartalGame game,string test)
        {
            var mud=game.Mud;
            Expect(mud && mud.Active && mud.Tracks==0 && Ink(mud)==0,"mud not ready");
            if(test=="muddeep" || test=="mudsteps")
            {
                foreach(var step in test=="muddeep" ? DeepMud(game) : DeepSteps(game)) yield return step;
                yield break;
            }
            if(test=="mudpatrol")
            {
                foreach(var step in VisitStop(8)) yield return step;
                foreach(var step in KeyTap(Key.E,26)) yield return step;
                Expect(pilot.ActiveCar==guide.Patrol && pilot.IsDriving,"patrol entry");
                using var patrolMeter=new RollMeter(guide.Patrol);
                var startPatrol=guide.Patrol.transform.position;
                Debug.Log($"KV-MUD PATROL start={startPatrol:F2} yaw={guide.Patrol.transform.eulerAngles.y:F2}");
                var route=new[]{startPatrol,mud.At(.7f,1),mud.At(-.2f,-9.7f)};
                foreach(var step in WheelTo(route,1,2,true)) yield return step;
                patrolMeter.Report("patrol",true);
                int marks=Ink(mud);
                Debug.Log($"KV-MUD PATROL wheels={mud.ContactMask} stamps={mud.Tracks} pixels={marks} depth={mud.PeakDepth:F3}");
                Expect(mud.ContactMask==240 && mud.Tracks>45 && marks>2000,"patrol wheel imprints");
                Debug.Log($"KV-MUD FILMS patrol={MudFilms(guide.Patrol)}");
                Photo("mud-patrol");
                foreach(var step in KeyTap(Key.None,9)) yield return step;
                yield break;
            }
            foreach(var step in VisitStop(7)) yield return step;
            var target=mud.At(0,0);
            if(test=="mudwalk")
            {
                foreach(var step in WalkTo(mud.At(-2.15f,7.4f))) yield return step;
                foreach(var step in FaceMud(target,22)) yield return step;
                Photo("mud-bank");
                foreach(var step in WalkTo(mud.At(-1.5f,-3.65f))) yield return step;
                foreach(var step in FaceMud(mud.At(-1.75f,1),50)) yield return step;
                Photo("mud-boots");
                int pixels=Ink(mud);
                Expect(mud.Steps>=6 && mud.Tracks==0 && pixels>100,"walking marks");
                foreach(var step in KeyTap(Key.Escape,9)) yield return step;
                Expect(pilot.MenuPaused && Time.timeScale==0,"pause did not open");
                foreach(var step in KeyTap(Key.Escape,14)) yield return step;
                Expect(!pilot.MenuPaused && Time.timeScale>0,"pause did not close");
                Expect(Ink(mud)==pixels,"pause lost bootprints");
                Debug.Log($"KV-MUD WALK PASS steps={mud.Steps} pixels={pixels} pause=True");
                foreach(var step in SwitchModule(Key.J)) yield return step;
                foreach(var step in SwitchModule(Key.J)) yield return step;
                var finish=mud.At(2.25f,.10f);
                foreach(var step in FaceMud(finish,10)) yield return step;
                foreach(var step in WalkTo(finish)) yield return step;
                foreach(var step in FaceMud(mud.At(-.2f,-2.35f),49)) yield return step;
                Photo("mud-diagonal");
                Ink(mud,diagonal:true);
                foreach(var step in KeyTap(Key.None,6)) yield return step;
                yield break;
            }

            bool dry=test=="mudcontrol";
            if(dry)
            {
                foreach(var step in SwitchModule(Key.J)) yield return step;
                Expect(!mud.Active,"disable mud");
            }
            foreach(var step in KeyTap(Key.E,26)) yield return step;
            Expect(pilot.ActiveCar==guide.Niva && pilot.IsDriving,"Niva entry");
            using var meter=new RollMeter(guide.Niva);
            var car=guide.Niva.transform;
            var start=car.position;
            int driven=0;
            bool snapped=false;
            float atTen=-1;
            while(Horizontal(car.position-start)<13.5f && driven<720)
            {
                Type(Key.S);driven++;
                yield return null;
                float travel=Horizontal(car.position-start);
                if(!snapped && travel>10)
                {
                    snapped=true;atTen=guide.Niva.Speed;
                    meter.Report("Niva",!dry);
                    Photo(dry?"dry-drive":"mud-drive");
                }
            }
            Expect(snapped && driven<720,"reverse path");
            int brake=0;
            while(guide.Niva.Speed>.06f || brake<20)
            {
                Expect(++brake<360,"brake after reversing");
                Type(Key.Space);
                yield return null;
            }
            Expect(guide.Niva.Contacts==4,"wheel contact at stop");
            int ink=Ink(mud,!dry);
            Debug.Log(System.FormattableString.Invariant($"KV-MUD DRIVE dry={dry} ticks={driven} brake={brake} stop={guide.Niva.Speed:F3} speed10={atTen:F4} depth={mud.PeakDepth:F3} wheels={mud.ContactMask} stamps={mud.Tracks} pixels={ink}"));
            Expect(dry ? mud.ContactMask==0 && ink==0 && mud.PeakDepth==0 :
                mud.ContactMask==15 && ink>3000 && mud.Tracks>80 && mud.PeakDepth>.9f,"wheel imprint or control");
            foreach(var step in KeyTap(Key.E,25)) yield return step;
            Expect(!pilot.IsDriving,"leave Niva");
            foreach(var step in FaceMud(target,18)) yield return step;
            if(!dry)
            {
                foreach(var step in WalkTo(mud.At(-2.1f,-6.9f))) yield return step;
                foreach(var step in FaceMud(mud.At(0,-3.8f),29)) yield return step;
                Photo("mud-tracks");
                foreach(var step in KeyTap(Key.None,6)) yield return step;
                foreach(var step in KeyTap(Key.F7,9)) yield return step;
                Photo("mud-modules");
                foreach(var step in KeyTap(Key.J,8)) yield return step;
                Expect(!mud.Active && Ink(mud)==0,"mud clear");
                foreach(var step in KeyTap(Key.F7,9)) yield return step;
            }
            foreach(var step in SwitchModule(Key.J)) yield return step;
            Expect(mud.Active && mud.ContactMask==0 && Ink(mud)==0,"mud re-enable");
            Debug.Log($"KV-MUD DRIVE PASS dry={dry} reset=True");
        }
    }
}
#endif
