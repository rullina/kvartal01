#if KVARTAL_ONE_MAP
using System;
using System.IO;
using Kvartal.DemoCompare.Contracts;
using Kvartal.DemoCompare.RoomRuntime;
using UnityEngine;

namespace Kvartal.Game
{
    // The old arena file is an import source only. Replays use an isolated directory.
    internal sealed class SchoolArenaProfile
    {
        internal const string LegacyFile = "demo-arena-settings.json";
        internal const string FileName = "school-arena-settings.json";
        internal ArenaSettings Active { get; private set; }
        internal string Origin { get; private set; }
        readonly string folder;
        internal SchoolArenaProfile()
        {
            folder = Environment.GetEnvironmentVariable("KVARTAL_SETTINGS_DIR");
            if (string.IsNullOrWhiteSpace(folder)) folder = Application.persistentDataPath;
            if (Read(FileName, out var school)) { Active = school; Origin = "Школа"; }
            else if (Read(LegacyFile, out var old)) { Active = old; Origin = "Физический полигон"; }
            else { Active = new ArenaSettings(); Origin = "Заводские"; }
            Debug.Log(FormattableString.Invariant($"KV-ARENA LOAD school={Origin=="Школа"} legacy={Origin=="Физический полигон"} count={Count(Active)} civilian={Active.civilianMass:F4} armored={Active.armoredMass:F4}"));
        }
        internal static ArenaSettings Copy(ArenaSettings src) =>
            JsonUtility.FromJson<ArenaSettings>(JsonUtility.ToJson(src));
        internal static int Count(ArenaSettings a) =>
            a.arsaCivilians + a.arsaArmored + a.openCivilians + a.openArmored;
        internal bool Read(string name, out ArenaSettings value)
        {
            value = null;
            try
            {
                var path = Path.Combine(folder, name);
                if (!File.Exists(path)) return false;
                var input = JsonUtility.FromJson<ArenaSettings>(File.ReadAllText(path));
                Validate(input);
                value = input;
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"KV-ARENA INVALID {name} {ex.Message}");
                return false;
            }
        }

        internal static void Validate(ArenaSettings a)
        {
            void Range(float v,float lo,float hi)
            {
                if (!(v>=lo && v<=hi)) throw new ArgumentException("Значение вне диапазона");
            }
            void ArrayRange(float[] entries, float min, float max)
            {
                foreach (var v in entries) Range(v,min,max);
            }
            if (a==null || !a.Sound()) throw new ArgumentException("Неверный формат профиля");
            foreach (var count in new[]{a.arsaCivilians,a.arsaArmored,a.openCivilians,a.openArmored})
                Range(count,0,ArenaSettings.MaxPerKind);
            Range(a.armoredMass,40,180); Range(a.civilianMass,40,180);
            Range(a.carMass,800,2000); Range(a.carDent,0,6); Range(a.carDamage,0,3);
            Range(a.carRamSpeed,10,90); Range(a.bloodSize,.1f,1.2f); Range(a.bloodSpeed,.5f,3);
            ArrayRange(a.push,0,190); ArrayRange(a.damage,0,100);
            Range(a.handPushArsa,0,190); Range(a.handPushOpen,0,190);
            var r=a.arsa;
            Range(r.muscle,.25f,2); Range(r.height,1.5f,2.1f); Range(r.gravity,0,20);
            Range(r.floorFriction,.02f,1.5f); Range(r.substeps,1,24); Range(r.iterations,1,16);
            r.substeps=Mathf.Round(r.substeps); r.iterations=Mathf.Round(r.iterations);
            ArrayRange(r.partMass,.1f,5); ArrayRange(r.partFriction,0,2); ArrayRange(r.partBounce,0,1);
            ArrayRange(r.jointDamping,0,8); ArrayRange(r.jointSwing,.1f,2); ArrayRange(r.jointTwist,.1f,2);
            var o=a.open;
            Range(o.strength,.1f,3); Range(o.floorFriction,0,3); Range(o.floorBounce,0,1);
            Range(o.holdStiffness,0,60); Range(o.holdDamping,0,3); Range(o.holdGravity,0,1);
            ArrayRange(o.partRadius,.35f,2.5f); ArrayRange(o.partLength,.35f,2.5f);
            var standard=OpenTuning.Behaviour();
            for(int i=0;i<standard.Length;i++)
            {
                var saved=o.behaviour[i];
                var entry=standard[i];
                if (saved==null || saved.name!=entry.name || saved.message!=entry.message)
                    throw new ArgumentException("Неизвестная настройка Open");
                if (!saved.set) continue;
                Range(saved.value,entry.min,entry.max);
                entry.value=saved.value;
                entry.set=true;
            }
            o.behaviour=standard;
        }

        internal void Commit(ArenaSettings next, Action<ArenaSettings> install)
        {
            var candidate=Copy(next);
            Validate(candidate);
            Directory.CreateDirectory(folder);
            var destination=Path.Combine(folder,FileName);
            var temp=destination+"."+Guid.NewGuid().ToString("N")+".tmp";
            File.WriteAllText(temp,JsonUtility.ToJson(candidate,true));
            var prior=Active;
            try
            {
                Active=candidate;
                install(prior);
                if (File.Exists(destination)) File.Replace(temp,destination,null);
                else File.Move(temp,destination);
                Origin="Школа";
            }
            catch
            {
                Active=prior;
                install(candidate);
                throw;
            }
            finally { if(File.Exists(temp)) File.Delete(temp); }
        }
    }
}
#endif
