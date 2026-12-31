// Offline checks. Link the production Contracts, Drive and Game/MudSoil.cs with KVARTAL_ONE_MAP.
// A planar force integrator isolates suspension and tyre behaviour. Unity owns full pitch, roll and collisions.
using System;
using System.Linq;
using System.Numerics;
using System.Collections.Generic;
using System.Globalization;
using Kvartal.Vehicles.Drive;
using Kvartal.Game;

sealed class MudChecks : IChassisBody, IGroundProbe
{
    public double Mass {get;}
    public Vector3 Position {get; set;}
    public Quaternion Rotation => Quaternion.Identity;
    public Vector3 LinearVelocity {get;set;}
    public Vector3 AngularVelocity {get;set;}
    public bool Sleeping {get;set;}
    readonly Chassis car;
    readonly MudSoil soil;
    readonly int slot;
    Vector3 force;
    int casts, reactions, samples, prints;
    bool air, wet;
    float strength = 1;
    double dt = .02;
    double maxStep, peakSpeed, maxSink;
    static int assertions;

    public void ApplyCentralForce(Vector3 f) => force+=f;
    public void ApplyForce(Vector3 f,Vector3 offset) => force+=f;
    public bool Raycast(Vector3 from,Vector3 to,out GroundRayHit hit)
    {
        casts++;
        hit=default;
        if(air || from.Y<0 || to.Y>0 || from.Y<=to.Y) return false;
        hit.Position=new Vector3(from.X,0,from.Z);
        hit.Normal=Vector3.UnitY;
        return true;
    }
    public int Surface(Vector3 p) => 0;

    static void Check(bool pass,string label)
    {
        assertions++;
        if(!pass) throw new Exception(label);
    }

    static MudSoil Field()
    {
        var field=new MudSoil();
        Array.Fill(field.Cover,1f);
        return field;
    }

    MudChecks(DriveSpec spec,bool muddy=true,MudSoil field=null,int offset=0)
    {
        Mass=spec.Kg;
        wet=muddy;
        soil=field??Field();
        slot=offset;
        soil.Print=(_,_,_,_)=>prints++;
        car=new Chassis(spec,this,this);
        car.ChangeMode(DriveMode.Driver);
        car.Supports=new WheelSupportSet {Loaded=h=>reactions++};
        car.MudAt=p=>{samples++;return wet&&Math.Abs(p.Z)<5.2 && Math.Abs(p.X)<3?strength:0;};
        car.RutAt=p=>soil.Read(p.X,p.Z);
    }

    void Step(int pedal=0,bool hand=false,bool integrate=true)
    {
        force=Vector3.Zero;
        samples=casts=reactions=0;
        car.Command(pedal>0?1:0,pedal<0?1:0,0,hand);
        var before=car.Wheels.Select(w=>w.MudSink).ToArray();
        car.Step(dt);
        for(int i=0;i<4;i++)
        {
            var w=car.Wheels[i];
            Check(double.IsFinite(w.LoadN) && double.IsFinite(w.Speed) && w.MudSink>=0 &&
                w.MudSink<=.10800001 && w.Travel>=-car.Spec.Droop && w.Travel<=car.Spec.Bump,"wheel bounds");
            if(w.Touching && w.LoadN>=40 && w.Mud>.01999)
            {
                var p=w.MudPoint;
                soil.Travel(slot+i,p.X,p.Z,(float)w.Mud,(float)w.LoadN,(float)w.GroundSpeed,
                    (float)(w.Speed-w.GroundSpeed),(float)dt);
            }
            else soil.Break(slot+i);
            maxStep=Math.Max(maxStep,Math.Abs(w.MudSink-before[i]));
            maxSink=Math.Max(maxSink,w.MudSink);
        }
        if(!integrate || Sleeping) return;
        LinearVelocity+=(force/(float)Mass-Vector3.UnitY*9.8f)*(float)dt;
        Position+=LinearVelocity*(float)dt;
        peakSpeed=Math.Max(peakSpeed,Math.Abs(LinearVelocity.Y));
    }

    static void Rest(DriveSpec s)
    {
        var r=new MudChecks(s);
        for(int j=0;j<180;j++) r.Step();
        double sink=-r.Position.Y;
        var w=r.car.Wheels[0];
        double hub=sink-w.Travel;
        double target=.052*Math.Sqrt(s.Kg*9.8/12000);
        Check(Math.Abs(sink-target)<.003 && hub>.037 && r.prints==0 && r.soil.Deposits==0,"settled at rest");
        Check(r.maxStep<.0033 && r.peakSpeed<.26 && r.Sleeping,"bounded load and sleep");
        Check(r.samples==0 && r.casts==0 && r.force==Vector3.Zero,"sleep");
        var parked=r.Position;
        for(int j=0;j<120;j++) r.Step();
        Check(r.Position==parked && r.soil.Peak==0,"idle sinking");
        r.wet=false;
        r.Sleeping=false;
        for(int j=0;j<130;j++) r.Step();
        Check(Math.Abs(r.Position.Y)<.002 && r.car.Wheels.All(t=>t.MudSink<.0002) &&
            r.maxStep<=.004161 && r.peakSpeed<.28,"smooth exit");
        Console.WriteLine($"REST kg={s.Kg} body_mm={1000*sink:F2} hub_mm={1000*hub:F2} exit_mm={r.Position.Y*1000:F3} max_step_mm={1000*r.maxStep:F3} max_vy={r.peakSpeed:F3} stamps={r.prints}");
        r=new MudChecks(s);
        for(int i=0;i<170;i++) r.Step();
        r.car.ClearMud();
        r.car.MudAt=r.car.RutAt=null;
        r.soil.Clear();
        Check(r.car.Wheels.All(t=>t.Mud==0 && t.MudSink==0 && t.Rut==0 && t.ShearSpeed==0),"clear");
        for(int i=0;i<150;i++)
        {
            r.Step();
            if(i<2 || i==149) Console.WriteLine($"CLEAR i={i} sleep={r.Sleeping} Y={r.Position.Y:F5} speed={r.peakSpeed:F4} load={r.force.Y:F3} casts={r.casts} soil={r.soil.Deposits}");
        }
        Check(Math.Abs(r.Position.Y)<.002 && r.peakSpeed<.42 && r.soil.Deposits==0,"clear at rest");
        r.car.Reset();
        Check(r.car.Wheels.All(t=>t.Speed==0 && t.Spin==0 && t.Travel==0 && t.MudSink==0),"repair reset");
    }

    static void Exclusions(DriveSpec spec)
    {
        var r=new MudChecks(spec);
        var h=r.car.Wheels[0].Hub;
        var balls=Enumerable.Repeat(new SupportBall(0,new Vector3(h.X,.04f,h.Z),.06f),9).ToList();
        r.car.Supports.Replace(0,balls);
        r.Step(integrate:false);
        Check(r.reactions==1 && r.samples==3 && r.car.Wheels[0].Mud==0 && r.car.Wheels[0].MudSink==0,"body");
        r.car.Supports.Clear();
        r.air=true;
        for(int i=0;i<24;i++) r.Step(1,integrate:false);
        Check(r.car.Wheels.All(w=>!w.Touching && w.LoadN==0 && w.Mud==0 && w.MudSink==0) &&
            r.samples==0 && r.prints==0 && r.soil.Peak==0,"airborne");
        r.air=false;
        r.Position=new Vector3(0,.149f,0);
        for(int i=0;i<24;i++) r.Step(1,integrate:false);
        Check(r.car.Wheels.All(w=>w.LoadN<40 && w.Mud==0 && w.MudSink==0 && w.ShearSpeed==0) &&
            r.soil.Deposits==0,"unloaded");
        r=new MudChecks(spec);
        for(int i=0;i<40;i++) r.Step(1,integrate:false);
        Check(r.car.Wheels.Any(w=>Math.Abs(w.Speed)>1) && r.soil.Deposits==0,"stationary spin cannot dig");
        Console.WriteLine($"EXCLUSIONS kg={spec.Kg} 9_balls_one_contact air unloaded idle_spin PASS");
    }

    static void Drive(DriveSpec spec,int direction,bool low=false)
    {
        var d=new MudChecks(spec,false);
        var r=new MudChecks(spec);
#if MERGED
        if(low) Check(r.car.TryToggleRange() && d.car.TryToggleRange(),"low");
#endif
        for(int i=0;i<65;i++) {d.Step();r.Step();}
        double slip=0,rotation=0;
        int driven=0;
        for(int i=0;i<145;i++)
        {
            d.Step(direction);r.Step(direction);
            var wheel=r.car.Wheels[1];
            double delta=direction*(wheel.Speed-wheel.GroundSpeed);
            if(Math.Abs(wheel.GroundSpeed)<1.5) slip=Math.Max(slip,delta);
            if(delta>.1) driven++;
            rotation+=direction*wheel.Speed*r.dt/spec.Radius;
            if(driven>=41) break;
        }
        double dry=-direction*d.Position.Z, wet=-direction*r.Position.Z;
        Console.WriteLine($"DRIVE kg={spec.Kg} dir={direction} low={low} dry_m={dry:F3} wet_m={wet:F3} slip_mps={slip:F3} tread_rad={rotation:F2} stamps={r.prints}");
        Check(driven>=41 && wet>0 && wet<dry*.84 && slip>1 && rotation>wet/spec.Radius+1,"genuine driven slip");
        Check(r.soil.Peak>0 || Math.Abs(r.Position.Z)<.08,"movement deposited no pressure");
        for(int j=0;j<110 && Math.Abs(r.Position.Z)<.34;j++) r.Step(direction);
        Check(r.prints>0 && r.soil.Peak>0,"moving tyre");
        double start=Math.Abs(r.LinearVelocity.Z);
        int brakes=0;
        while(Math.Abs(r.LinearVelocity.Z)>.08 && brakes++<90) r.Step(-direction);
        Check(Math.Abs(r.LinearVelocity.Z)<.09 && start>.08 && brakes<90,"service brake");
        r.Step(0,true);
        Check(r.car.Wheels[1].Speed==0 && r.car.Wheels[3].Speed==0,"handbrake");
        Console.WriteLine($"BRAKE kg={spec.Kg} dir={direction} from_mps={start:F3} ticks={brakes} stop_mps={Math.Abs(r.LinearVelocity.Z):F4}");
    }

    static double Pass(MudSoil soil,DriveSpec spec,int sign,float offset,int slot,out double compression)
    {
        var r=new MudChecks(spec,true,soil,slot);
        double y=0,sink=0;
        int count=0;
        for(int i=0;i<=600;i++)
        {
            var p=r.Position; p.Z=sign*(6-i*.02f);p.X=offset;r.Position=p;
            var v=r.LinearVelocity; v.Z=-sign; r.LinearVelocity=v;
            r.Step();
            if(Math.Abs(p.Z)<1.3f)
            {
                y-=r.Position.Y;
                sink+=r.car.Wheels.Average(w=>w.MudSink);
                count++;
            }
        }
        r.Position=new Vector3(offset,r.Position.Y,-sign*8);
        for(int j=0;j<120;j++) r.Step();
        Check(r.car.Wheels.All(t=>t.MudSink<.0002 && t.Mud==0) && Math.Abs(r.Position.Y)<.002,"pass exit");
        Check(r.maxStep<.00417 && r.prints>=140,"continuous track");
        compression=sink/count;
        return y/count;
    }

    static void Ruts(int sign)
    {
        var f=Field();
        double a=Pass(f,DriveSpec.Niva(),sign,0,0,out double sa);
        float first=f.Read(.707f,0);
        Check(first>.25 && f.Read(.32f,0)==0 && f.Read(1f,0)==0,"local footprint");
        double b=Pass(f,DriveSpec.Niva(),sign,0,0,out double sb);
        float second=f.Read(.707f,0);
        double c=Pass(f,DriveSpec.Niva(),sign,.45f,0,out double sc);
        double reverse=Pass(f,DriveSpec.Uaz(),-sign,0,4,out double sr);
        Console.WriteLine($"RUT dir={sign} first_mm={1000*a:F2} repeat_mm={1000*b:F2} adjacent_mm={1000*c:F2} other_reverse_mm={1000*reverse:F2} rut={first:F3}->{second:F3} support_mm={1000*sa:F1}/{1000*sb:F1}/{1000*sc:F1}/{1000*sr:F1}");
        Check(second>first && b>a+.009 && sb>sa+.009 && Math.Abs(a-c)<.002 &&
            Math.Abs(sa-sc)<.002 && reverse>a+.008 && sr>sa+.008,"shared repeat versus adjacent");
        for(int i=0;i<6;i++) Pass(f,DriveSpec.Niva(),sign,0,0,out _);
        Check(f.Peak<=1 && f.Peak>.95 && f.Read(.32f,0)==0,"finite cap");
        double marks=f.Deposits;
        f.Travel(0,.1f,0,1,3000,2,4,0);
        f.Travel(0,.2f,0,1,3000,2,4,0);
        Check(f.Deposits==marks,"paused");
        f.Clear();
        Check(f.Deposits==0 && f.Peak==0 && f.Read(.707f,0)==0 && f.Relief((MudSoil.Count-1)/2,.02f)==0,"map reset");
    }

    static void Rate()
    {
        foreach(int hz in new[]{20,30,50,60,100,120,144})
        {
            var f=Field();
            int marks=0;
            f.Print=(_,_,_,_)=>marks++;
            for(int i=0;i<=hz*4;i++) f.Travel(0,0,-4+2f*i/hz,1,3000,2,0,1f/hz);
            Console.WriteLine($"SOIL hz={hz} marks={marks} deposits={f.Deposits} depth={f.Read(0,0):F6}");
            Check(marks==43 && f.Deposits==172 && f.Read(0,0)>.30f && f.Read(0,0)<.4f,"fixed spacing");
            int center=(MudSoil.Count-1)/2;
            Check(f.Relief(center,.025f)<-.006f && f.Relief(center+2,.025f)>0,"visible depression and shoulder");
            int before=f.Deposits;
            for(int i=0;i<=hz*4;i++) f.Travel(0,0,-4+2f*i/hz,0,3000,2,0,1f/hz);
            for(int i=0;i<=hz*4;i++) f.Travel(0,0,-4+2f*i/hz,1,0,2,0,1f/hz);
            Check(f.Deposits==before,"dry or unloaded");
        }
    }

    static void Tuning()
    {
        double Last(float strength,double scale)
        {
            var r=new MudChecks(DriveSpec.Niva()){strength=strength};
            r.car.MudDepthScale=scale;
            for(int i=0;i<150;i++) r.Step();
            return -r.Position.Y;
        }
        double light=Last(.25f,1),half=Last(1,.5),normal=Last(1,1),deep=Last(1,1.4);
        Check(light<half && half<normal && normal<deep && deep<.08,"settings");
        Wheel lowLoad=new Wheel { Mud=1 }, highLoad=new Wheel { Mud=1 };
        for(int i=0;i<150;i++)
        {
            MudContact.Support(lowLoad,1100,3000,0,.15,1,.02);
            MudContact.Support(highLoad,4100,3000,0,.15,1,.02);
        }
        Check(highLoad.MudSink>lowLoad.MudSink+.015,"wheel load");
        Console.WriteLine($"TUNING mm light={1000*light:F1} half={1000*half:F1} normal={1000*normal:F1} deep={1000*deep:F1} load1100N={1000*lowLoad.MudSink:F1} load4100N={1000*highLoad.MudSink:F1}");
    }

    static void Main()
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        foreach(var spec in new[]{DriveSpec.Niva(),DriveSpec.Uaz()})
        {
#if MERGED
            spec.OpenAxleDifferentials=spec.Kg==1210;
#endif
            Rest(spec);
            Exclusions(spec);
            Drive(spec,1);
            Drive(spec,-1);
#if MERGED
            if(spec.LowTransfer>spec.Transfer) {Drive(spec,1,true);Drive(spec,-1,true);}
#endif
        }
        Ruts(1);Ruts(-1);Rate();Tuning();
        Console.WriteLine($"PASS assertions={assertions}");
    }
}
