using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Kvartal.DemoCompare.Contracts;

namespace Kvartal.DemoCompare.BackendOpen
{
    // A room owns the loaded SDK. Its actors must release their agents and worlds before it closes.
    public sealed partial class OpenSdk : IDisposable
    {
        public const string Revision = "2ff3653bf97b6edf44e1572fbdea45a8fd4b871c";
        const string WindowsSha = "3e17d200afa3a0ea03639ec098af95b1a139d6de2e20cd2567ee06382498ee15";
        const string LinuxSha = "f47f53e7645f243ef4d6be73a65a642dcc106317332bd70d34ae5ced6f47c75b";
        static readonly bool Windows = RuntimeInformation.IsOSPlatform(OSPlatform.Windows);
        static readonly bool Linux = RuntimeInformation.IsOSPlatform(OSPlatform.Linux);

        IntPtr library;
        public string LoadedPath { get; }
        public string Sha256 { get; }
        public int Version { get; }
        public static string FileName => Windows ? "delirium_physics.dll" : "libdelirium_room.so";

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int ReadInt();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int UnlockOwn(IntPtr profile);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int BufferCall([Out] byte[] data, int size);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int InitCharacter(byte[] data);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate IntPtr BuildCharacter(byte[] data);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate IntPtr NewWorld();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate void Destroy(IntPtr handle);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Count(IntPtr handle);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int AddFloor(IntPtr world, float x, float y, float z, float half);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate IntPtr NewAgent(IntPtr build, IntPtr position, float yaw, float seed);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int SetMode(IntPtr agent, int mode);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Balance(IntPtr agent, IntPtr world, IntPtr set, IntPtr look);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate int Tick(IntPtr agent, IntPtr world, float seconds);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate int ReadFrame(IntPtr agent, [Out] float[] frame, int parts);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate int Raycast(IntPtr agent, float[] from, float[] to, [Out] float[] point, [Out] float[] normal);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate int ApplyImpulse(IntPtr agent, int part, float[] point, float[] impulse);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate int Leash(IntPtr agent, int part, float[] point, float[] target, float length);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate int Unleash(IntPtr agent, int part);

        readonly BufferCall lastError;
        readonly NewWorld newWorld;
        readonly AddFloor addFloor;
        readonly NewAgent newAgent;
        readonly SetMode setMode;
        readonly Balance balance;
        internal readonly Destroy DestroyWorld, DestroyAgent;
        internal readonly Tick Step;
        internal readonly ReadFrame Snapshot;
        internal readonly Raycast Probe;
        internal readonly ApplyImpulse Impulse;
        internal readonly Leash Grab;
        internal readonly Unleash Release;
        IntPtr build;
        byte[] character;
        int liveActors;
        readonly Destroy destroyBuild;

        public OpenSdk(string path)
        {
            if (RuntimeInformation.ProcessArchitecture != Architecture.X64 || !(Windows || Linux))
                throw new PlatformNotSupportedException("Open Delirium++: Requires Windows x64 or Linux x64.");

            LoadedPath = Path.GetFullPath(path);
            if (!File.Exists(LoadedPath))
                throw new FileNotFoundException("Open Delirium++: SDK file not found at " + LoadedPath);
            using (var file = File.OpenRead(LoadedPath))
            using (var sha = SHA256.Create())
                Sha256 = BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "").ToLowerInvariant();
            if (Sha256 != (Windows ? WindowsSha : LinuxSha))
                throw new InvalidDataException("Open Delirium++: Library SHA-256 differs from the expected hash for SDK " + Revision + ".");

            library = Windows ? Native.LoadLibraryEx(LoadedPath, IntPtr.Zero, 0x1100) : Native.DlOpen(LoadedPath, 2);
            if (library == IntPtr.Zero)
            {
                var message = Windows ? new Win32Exception().Message : Marshal.PtrToStringAnsi(Native.DlError());
                throw new DllNotFoundException("Open Delirium++: " + LoadedPath + " · " + message);
            }

            try
            {
                if (Windows)
                {
                    var actual = new StringBuilder(32768);
                    var pathLength = Native.GetModuleFileName(library, actual, actual.Capacity);
                    if (pathLength == 0 || pathLength >= actual.Capacity ||
                        !string.Equals(Path.GetFullPath(actual.ToString()), LoadedPath, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException("Open Delirium++: Windows loaded the library from an unexpected path.");
                }

                lastError = Export<BufferCall>("nm_last_error");
                Version = Export<ReadInt>("nm_version")();
                if (Version <= 0) throw new InvalidDataException("Open Delirium++: The SDK did not report a version.");
                newWorld = Export<NewWorld>("nm_world_create");
                addFloor = Export<AddFloor>("nm_world_add_floor");
                newAgent = Export<NewAgent>("nm_agent_create");
                setMode = Export<SetMode>("nm_agent_set_mode");
                balance = Export<Balance>("nm_agent_task_balance");
                DestroyWorld = Export<Destroy>("nm_world_destroy");
                DestroyAgent = Export<Destroy>("nm_agent_destroy");
                destroyBuild = Export<Destroy>("nm_build_destroy");
                Step = Export<Tick>("nm_agent_step");
                Snapshot = Export<ReadFrame>("nm_agent_get_part_transforms");
                Probe = Export<Raycast>("nm_agent_raycast");
                Impulse = Export<ApplyImpulse>("nm_agent_apply_impulse");
                Grab = Export<Leash>("nm_agent_leash");
                Release = Export<Unleash>("nm_agent_unleash");

                // SDK's supplied own-data profile, as in the local I-13 harness.
                Check(Export<UnlockOwn>("nm_unlock_own")(IntPtr.Zero));
                if (Export<ReadInt>("nm_numbers_are_provisional")() != 1)
                    throw new InvalidOperationException("Open Delirium++: Expected the own-data profile.");
                character = new byte[131072];
                int length = Check(Export<BufferCall>("nm_own_character")(character, character.Length));
                if (length <= 0 || length >= character.Length)
                    throw new InvalidOperationException("Open Delirium++: Incomplete character definition.");
                Check(Export<InitCharacter>("nm_init_character")(character));
                build = Export<BuildCharacter>("nm_build_from_character")(character);
                if (build == IntPtr.Zero || Export<Count>("nm_build_part_count")(build) != OpenBackend.PartCount)
                    throw new InvalidOperationException("Open Delirium++: Expected a native rig with 21 parts.");
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        // A native floor is limited to 100 m each way. Keep the original mesh
        // around spawn, then append disjoint 40 m tiles ahead of a moving body.
        internal const int TileHalf = 20;
        const int FloorMargin = 6;
        internal static float FloorCentre(float at, bool tiled = false) =>
            Math.Abs(at) < (tiled ? TileHalf - FloorMargin : 90f) ? 0f : (float)Math.Round(at);

        internal void ExtendFloor(IntPtr world, float centreX, float centreY,
            System.Collections.Generic.HashSet<(int, int)> tiles, float x, float y, bool tiled = false)
        {
            const int half = TileHalf, size = 2 * half, margin = FloorMargin;
            float initialHalf = tiled ? TileHalf : FloorHalf;
            x -= centreX;
            y -= centreY;
            if (Math.Abs(x) < initialHalf - margin && Math.Abs(y) < initialHalf - margin) return;
            int Column(float coordinate) => (int)Math.Floor((coordinate + half) / size);
            int x1 = Column(x + margin), y1 = Column(y + margin);
            for (int i = Column(x - margin); i <= x1; ++i)
            for (int j = Column(y - margin); j <= y1; ++j)
            {
                int dx = i * size, dy = j * size;
                if (Math.Abs(dx) < initialHalf && Math.Abs(dy) < initialHalf || tiles.Contains((i,j))) continue;
                Check(addFloor(world, centreX + dx, centreY + dy, 0f, half));
                tiles.Add((i,j));
            }
        }

        // tuning null: the SDK's own fighter. x, y: where it stands, in the SDK's axes.
        internal const int WarmupSteps = 45;
        internal void CreatePair(out IntPtr world, out IntPtr agent, BodyTuning tuning = null,
            float x = 0f, float y = 0f, bool warmUp = true, bool tiled = false)
        {
            if (library == IntPtr.Zero || build == IntPtr.Zero)
                throw new InvalidOperationException("Open Delirium++: The SDK is closed.");
            var own = build;
            var place = IntPtr.Zero;
            world = agent = IntPtr.Zero;
            try
            {
                if (tuning != null)
                {
                    own = BuildFor(tuning);
                    Surface(tuning.open);
                }
                world = newWorld();
                if (world == IntPtr.Zero) throw new InvalidOperationException("Open Delirium++: Failed to create the world.");
                Check(addFloor(world, FloorCentre(x, tiled), FloorCentre(y, tiled), 0f, tiled ? TileHalf : FloorHalf));
                // Rotate the default build to face Unity +Z and use the same fixed seed after reset.
                if (x != 0f || y != 0f)
                {
                    place = Marshal.AllocHGlobal(3 * sizeof(float));
                    Marshal.Copy(new[] { x, y, 0f }, 0, place, 3);
                }
                agent = newAgent(own, place, (float)Math.PI, .5f);
                if (agent == IntPtr.Zero) throw new InvalidOperationException("Open Delirium++: Failed to create the dummy.");
                Check(setMode(agent, 0)); // LEAD
                if (tuning != null) Override(agent, tuning.open);
                Check(balance(agent, world, IntPtr.Zero, IntPtr.Zero));
                if (tuning != null) Hold(agent, tuning.open);
                if (warmUp)
                    for (int i = 0; i < WarmupSteps; i++) Check(Step(agent, world, 1f / 60));
                liveActors++;
            }
            catch
            {
                DestroyHandles(world, agent);
                world = agent = IntPtr.Zero;
                throw;
            }
            finally
            {
                if (place != IntPtr.Zero) Marshal.FreeHGlobal(place);
                // The agent copies its build.
                if (own != build && own != IntPtr.Zero) destroyBuild(own);
            }
        }

        internal void DestroyPair(IntPtr world, IntPtr agent)
        {
            if (agent == IntPtr.Zero) return;
            DestroyHandles(world, agent);
            liveActors--;
        }

        void DestroyHandles(IntPtr world, IntPtr agent)
        {
            if (agent != IntPtr.Zero) DestroyAgent(agent);
            if (world != IntPtr.Zero) DestroyWorld(world);
        }

        T Export<T>(string name) where T : Delegate
        {
            var address = Windows ? Native.GetProcAddress(library, name) : Native.DlSym(library, name);
            if (address == IntPtr.Zero) throw new EntryPointNotFoundException("Open Delirium++: " + name);
            return Marshal.GetDelegateForFunctionPointer<T>(address);
        }

        internal int Check(int code)
        {
            if (code >= 0) return code;
            var message = new byte[1024];
            lastError(message, message.Length);
            var detail = Encoding.UTF8.GetString(message).TrimEnd('\0');
            throw new InvalidOperationException("Open Delirium++: " + code + " " + detail);
        }

        public void Dispose()
        {
            if (library == IntPtr.Zero) return;
            if (liveActors != 0) throw new InvalidOperationException("Open Delirium++: Dispose active worlds first.");
            if (build != IntPtr.Zero)
            {
                destroyBuild(build);
                build = IntPtr.Zero;
            }
            if (Windows) Native.FreeLibrary(library);
            else Native.DlClose(library);
            library = IntPtr.Zero;
        }

        static class Native
        {
            [DllImport("kernel32.dll", EntryPoint = "LoadLibraryExW", CharSet = CharSet.Unicode, SetLastError = true)]
            internal static extern IntPtr LoadLibraryEx(string file, IntPtr reserved, uint flags);
            [DllImport("kernel32.dll", EntryPoint = "GetModuleFileNameW", CharSet = CharSet.Unicode, SetLastError = true)]
            internal static extern uint GetModuleFileName(IntPtr handle, StringBuilder path, int capacity);
            [DllImport("kernel32.dll", ExactSpelling = true)] internal static extern IntPtr GetProcAddress(IntPtr handle, string name);
            [DllImport("kernel32.dll")] internal static extern bool FreeLibrary(IntPtr handle);
            [DllImport("libdl.so.2", EntryPoint = "dlopen")] internal static extern IntPtr DlOpen(string file, int flags);
            [DllImport("libdl.so.2", EntryPoint = "dlsym")] internal static extern IntPtr DlSym(IntPtr handle, string name);
            [DllImport("libdl.so.2", EntryPoint = "dlclose")] internal static extern int DlClose(IntPtr handle);
            [DllImport("libdl.so.2", EntryPoint = "dlerror")] internal static extern IntPtr DlError();
        }
    }
}
