#if KVARTAL_ONE_MAP
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Kvartal.Game.Checks
{
    public sealed partial class GameReplay
    {
        IEnumerable StandingFire(KvartalGame game)
        {
            foreach(var step in KeyTap(Key.F2,32)) yield return step;
            foreach(var key in new[]{Key.F7,Key.Y,Key.F7}) foreach(var step in KeyTap(key,12)) yield return step;
            foreach(int index in new[]{1,2})
            {
                foreach(var step in KeyTap(Key.F4,24)) yield return step;
                var rig=game.Focus;
                Expect(rig.Slot==index,"standing station");
                if(rig.Civilian) foreach(var step in KeyTap(Key.F10,32)) yield return step;
                foreach(var step in KeyTap(Key.F8,55)) yield return step;
                Expect(!rig.Provoked && rig.Fired==0 && game.GroundReturn,"unprovoked standing fighter");
                foreach(var step in AimRound(()=>rig.Part(rig.AimPart(false,true)).position)) yield return step;
                foreach(var step in KeyTap(Key.None,120)) yield return step;
                Debug.Log($"KV-STANDING engine={rig.Engine} alert={rig.Provoked} shots={rig.Fired} hits={rig.Confirmed} hp={health.Hp}");
                Expect(rig.Provoked && rig.Pose.OnFeet && rig.Confirmed>0,"standing return fire");
                foreach(var step in KeyTap(Key.F9,25)) yield return step;
            }
        }
        IEnumerable GuardFire(KvartalGame game)
        {
            foreach(var step in KeyTap(Key.F2,30)) yield return step;
            var rig=game.Focus;
            Expect(rig.Civilian && !game.GroundReturn,"civilian start");
            foreach(var step in KeyTap(Key.F8,10)) yield return step;
            foreach(var step in KeyTap(Key.O,235)) yield return step;
            Expect(rig.Alive && rig.Pose.Grounded && rig.UnableToStand && rig.Fired==0,"unarmed casualty");
            foreach(var step in KeyTap(Key.F10,30)) yield return step;
            foreach(var step in KeyTap(Key.O,210)) yield return step;
            Expect(rig.Fired==0 && rig.UnableToStand && rig.Pose.Grounded && health.Hp==100,"passive armed casualty");
            foreach(var step in KeyTap(Key.F9,32)) yield return step;
            foreach(var key in new[]{Key.F7,Key.Y,Key.F7}) foreach(var step in KeyTap(key,16)) yield return step;
            Expect(!rig.Civilian && game.GroundReturn && !game.ReturnFire && !rig.UnableToStand && health.Hp==100,"armed lane");
            foreach (int index in new[]{0,2})
            {
                if(index==2)
                {
                    for (int i=0;i<2;i++) foreach(var step in KeyTap(Key.F4,20)) yield return step;
                    rig=game.Focus;
                    foreach(var step in KeyTap(Key.F10,35)) yield return step;
                }
                float before=(float)health.Hp;
                Expect(rig.Slot==index && !rig.Civilian && rig.Pose.OnFeet,"armed fighter");
                foreach(var step in KeyTap(Key.O,160)) yield return step;
                Expect(rig.Fired==0 && !rig.Provoked,"fall without attack");
                foreach(var step in KeyTap(Key.Digit1,36)) yield return step;
                foreach(var step in AimRound(()=>rig.Part(rig.AimPart(false,true)).position)) yield return step;
                Expect(rig.Provoked,"actual shot did not reach fighter");
                foreach(var step in KeyTap(Key.None,122)) yield return step;
                Debug.Log($"KV-RETALIATE engine={rig.Engine} shots={rig.Fired} hits={rig.Confirmed} hp={health.Hp} grounded={rig.Pose.Grounded}");
                Expect(rig.Fired>0 && rig.Confirmed>0 && health.Hp<before && rig.Pose.Grounded,"return fire");
                int last=rig.Fired;
                foreach(var key in new[]{Key.F7,Key.Y,Key.F7}) foreach(var step in KeyTap(key,12)) yield return step;
                foreach(var step in KeyTap(Key.None,90)) yield return step;
                Expect(!game.GroundReturn && !rig.Provoked && rig.Fired==last,"disable did not stop retaliation");
                foreach(var step in KeyTap(Key.F9,80)) yield return step;
                if(index==0)
                    foreach(var key in new[]{Key.F7,Key.Y,Key.F7}) foreach(var step in KeyTap(key,12)) yield return step;
                Expect(rig.Fired==0 && rig.Life>99 && !rig.UnableToStand,"stop firing");
            }
        }

        IEnumerable CheckReaction(KvartalGame game,bool severe)
        {
            foreach(var step in KeyTap(Key.F2,24)) yield return step;
            if(severe)
            {
                foreach(var key in new[]{Key.F7,Key.G,Key.F7}) foreach(var step in KeyTap(key,14)) yield return step;
                Expect(game.TargetDrill && !game.GroundReturn,"isolated range mode");
            }
            foreach(int index in new[]{0,2})
            {
                if (index==2)
                    for(int j=0;j<2;j++) foreach(var step in KeyTap(Key.F4,18)) yield return step;
                var rig=game.Focus;
                Expect(rig.Slot==index && rig.Alive && rig.Pose.OnFeet,"initial stance");
                if (rig.Civilian) foreach(var step in KeyTap(Key.F10,25)) yield return step;
                if (rig.Panel.activeSelf) foreach(var step in KeyTap(Key.F8,10)) yield return step;
                if (!severe)
                {
                    foreach(var step in KeyTap(Key.P,22)) yield return step;
                    Expect(rig.Braces>0 && rig.Alive,"missing counterforce");
                    Debug.Log($"KV-PUSH engine={rig.Engine} braces={rig.Braces} alive={rig.Alive}");
                    foreach(var step in KeyTap(Key.F9,36)) yield return step;
                    if (rig.Panel.activeSelf) foreach(var step in KeyTap(Key.F8,10)) yield return step;
                }
                foreach(var step in KeyTap(severe ? Key.O : Key.I,4)) yield return step;
                for(int j=0;j<480;j++)
                {
                    Type(dy:j<12 ? -2.25f : (!severe && j>=298 && j<310 ? 1.45f : 0));
                    yield return null;
                    var p=rig.Pose;
                    if(j%120==0)
                        Debug.Log($"KV-POSE id={index} frame={j} tick={p.Tick} hip={p.Pelvis.Y:F2} chest={p.Chest.Y:F2} up={p.TorsoUp:F2} z={p.Chest.Z:F2} feet={p.OnFeet} prone={p.Grounded} rise={rig.Recovered}");
                    if(j==155) Photo("ground"+index);
                    if(j==372 && !severe) Photo("stood"+index);
                }
                Expect(rig.Alive && rig.Fell && rig.UnableToStand==severe,"fall and trauma");
                Expect(severe ? rig.Pose.Grounded && !rig.Recovered : rig.Pose.Standing && rig.Recovered,"recovery");
                Expect(rig.Hits==0,"training shot hit its shooter");
                Expect(rig.Fired==(severe?6:0) && rig.Fired==rig.Confirmed && health.Hp==100,"training fire");
                Debug.Log($"KV-REACTION engine={rig.Engine} severe={severe} alive={rig.Alive} fell={rig.Fell} grounded={rig.Pose.Grounded} recovered={rig.Recovered} disabled={rig.UnableToStand} hp={rig.Life:F1} civilian={rig.Civilian} shots={rig.Fired} hits={rig.Confirmed}");
                foreach(var step in KeyTap(Key.F9,30)) yield return step;
                Expect(rig.Fired==0 && rig.Confirmed==0 && rig.Life>99 && !rig.UnableToStand && !rig.Fell && rig.Pose.Standing,"reaction reset");
            }
        }
    }
}
#endif
