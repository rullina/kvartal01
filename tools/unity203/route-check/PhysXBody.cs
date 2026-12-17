using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using Kvartal.Route;
using MagicPhysX;
using static MagicPhysX.NativeMethods;

// Real PhysX 5 CCT, not Unity. The same signed Z conversion and movement interface
// apply in both. The #6 chairs remain frozen here so a blocked aisle fails the test.
sealed unsafe class PhysXBody : IRouteBody, IDisposable
{
    // MagicPhysX 1.0.0 generates the derived CCT fields with MSVC padding.
    // The pinned Linux x64 build uses the Itanium ABI (base tail padding reused).
    [StructLayout(LayoutKind.Explicit)]
    struct LinuxCapsule
    {
        [FieldOffset(132)] public float Radius;
        [FieldOffset(136)] public float Height;
    }

    readonly PxFoundation* foundation;
    readonly PxPhysics* sdk;
    readonly PxDefaultCpuDispatcher* dispatcher;
    readonly PxScene* scene;
    readonly PxMaterial* material;
    readonly PxControllerManager* controllers;
    readonly PxController* walker;

    public bool Grounded { get; private set; }
    public int Door103 { get; set; } = 1;
    public int Door203 { get; set; } = 1;
    public int Moves { get; private set; }
    public int Resets { get; private set; }
    public Feet Position
    {
        get
        {
            var p = PxController_getFootPosition(walker);
            return new Feet((float)p.x, (float)p.y, -(float)p.z);
        }
    }

    public PhysXBody()
    {
        foundation = physx_create_foundation();
        sdk = physx_create_physics(foundation);
        var settings = PxSceneDesc_new(PxPhysics_getTolerancesScale(sdk));
        dispatcher = phys_PxDefaultCpuDispatcherCreate(1, null, PxDefaultCpuDispatcherWaitForWorkMode.WaitForWork, 0);
        settings.cpuDispatcher = (PxCpuDispatcher*)dispatcher;
        settings.filterShader = get_default_simulation_filter_shader();
        settings.gravity = new PxVec3 { y = -RouteRun.Gravity };
        scene = sdk->CreateSceneMut(&settings);
        material = sdk->CreateMaterialMut(.5f, .5f, 0);
        var plan = new RoutePlan();
        foreach (var b in plan.Solids) Add(b);
        foreach (var b in RoutePlan.Car()) Add(b);
        LoadRoom();
        controllers = phys_PxCreateControllerManager(scene, false);
        var capsule = PxCapsuleControllerDesc_new_alloc();
        capsule->material = material;
        if (!OperatingSystem.IsLinux() || RuntimeInformation.ProcessArchitecture != Architecture.X64)
            throw new PlatformNotSupportedException("Linux x64 CCT required");
        var shape = (LinuxCapsule*)capsule;
        shape->Height = RouteRun.Height - 2*RouteRun.Radius;
        shape->Radius = RouteRun.Radius;
        capsule->contactOffset = RouteRun.Skin;
        capsule->stepOffset = RouteRun.Step;
        capsule->slopeLimit = (float)Math.Cos(50*Math.PI/180);
        capsule->position = new PxExtendedVec3 {x=15, y=1.1, z=-20.55};
        if (!PxCapsuleControllerDesc_isValid(capsule)) throw new Exception("Invalid CCT");
        walker = PxControllerManager_createController_mut(controllers, (PxControllerDesc*)capsule);
        if (walker==null || PxCapsuleController_getRadius((PxCapsuleController*)walker) != RouteRun.Radius ||
            PxCapsuleController_getHeight((PxCapsuleController*)walker) != RouteRun.Height - 2*RouteRun.Radius)
            throw new Exception("Unexpected capsule dimensions");
        Console.WriteLine($"PhysX 5 capsule, {plan.Solids.Count} route boxes + car + #6");
    }

    void Add(Block b, double yaw = 0)
    {
        var c = b.Centre;
        var s = b.Size;
        double a = b.Pitch * Math.PI / 360;
        var q = new PxQuat { x=(float)Math.Sin(a), y=(float)Math.Sin(yaw/2), w=(float)(Math.Cos(a)*Math.Cos(yaw/2)) };
        var pose = PxTransform_new_4(c.X, c.Y, -c.Z, q);
        var shape = PxBoxGeometry_new(s.X/2, s.Y/2, s.Z/2);
        var identity = PxTransform_new_2(PxIDENTITY.PxIdentity);
        var actor = phys_PxCreateStatic(sdk, &pose, (PxGeometry*)&shape, material, &identity);
        if (actor == null) throw new Exception(b.Name);
        scene->AddActorMut((PxActor*)actor, null);
    }

    void LoadRoom()
    {
        using var slice = JsonDocument.Parse(File.ReadAllBytes("../reference/slice.json"));
        using var layout = JsonDocument.Parse(File.ReadAllBytes("../Unity/Assets/Layout203.json"));
        var boxes = slice.RootElement.GetProperty("boxes");
        var deltaX = layout.RootElement.GetProperty("columnStep").GetSingle() - 1.35f;
        var deltaZ = layout.RootElement.GetProperty("rowShiftZ");
        int count=0;
        foreach (var b in boxes.EnumerateArray())
        {
            if (b.GetProperty("layer").GetInt32()!=1) continue; // open leaf and posters
            string tag = b.GetProperty("tag").GetString();
            float[] p = b.GetProperty("pose").Deserialize<float[]>();
            float[] s = b.GetProperty("size").Deserialize<float[]>();
            if (tag=="Desk" || tag=="Chair")
            {
                var body = b.GetProperty("bodyPose");
                float x = body[0].GetSingle(), z = body[2].GetSingle();
                if (x >= -5)
                {
                    p[0] += MathF.Round((x-(tag=="Chair"?.48f:0)+4.5f)/1.35f)*deltaX;
                    p[2] += deltaZ[z<8.5f ? 0 : z<11 ? 1 : 2].GetSingle();
                }
            }
            Add(new Block(tag, null, p[0],p[1],p[2], s[0],s[1],s[2]), Math.Atan2(p[5], p[3]));
            count++;
        }
        if (count != 350) throw new Exception("Wrong room layer count "+count);
    }

    public void Restore(RouteSave point)
    {
        Door103 = point.Door103;
        Door203 = point.Door203;
        var p = new PxExtendedVec3 { x = point.At.X, y = point.At.Y, z = -point.At.Z };
        if (!PxController_setFootPosition_mut(walker, &p)) throw new Exception("Cannot place");
        Grounded = false;
        Resets++;
    }

    public void Move(float dx, float dy, float dz)
    {
        var offset = new PxVec3 { x = dx, y = dy, z = -dz };
        var filters = PxControllerFilters_new(null, null, null);
        var flags = PxController_move_mut(walker, &offset, 0, RouteRun.Dt, &filters, null);
        Grounded = (flags & PxControllerCollisionFlags.CollisionDown) != 0;
        Moves++;
    }

    public void Dispose()
    {
        PxController_release_mut(walker);
        PxControllerManager_release_mut(controllers);
        PxScene_release_mut(scene);
        PxBase_release_mut((PxBase*)material);
        PxDefaultCpuDispatcher_release_mut(dispatcher);
        PxPhysics_release_mut(sdk);
        PxFoundation_release_mut(foundation);
    }
}
