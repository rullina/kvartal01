#if KVARTAL_ONE_MAP
using System;
using System.Collections;
using System.Linq;
using Kvartal.Contracts;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Kvartal.Game.Checks
{
    public sealed partial class GameReplay
    {
        IEnumerable CheckMuscleImport(KvartalGame game)
        {
            var folder=Environment.GetEnvironmentVariable("KVARTAL_SETTINGS_DIR");
            Expect(ReplayWindow.Virtual && ReplayWindow.ValidRequest(Environment.GetCommandLineArgs(),folder)
                && mode=="play","isolated preset replay");
            string before=JsonUtility.ToJson(game.Arena);
            foreach(var f in KeyTap(Key.F2,32)) yield return f;
            var actor=game.Focus;
            float strength=actor.ConfiguredStrength;
            foreach(var f in KeyTap(Key.F3,36)) yield return f;
            Expect(actor.Preset==1 && actor.ConfiguredStrength<strength,"local strength override");
            foreach(var f in KeyTap(Key.Escape,12)) yield return f;
            void Click(string caption)
            {
                var button=FindObjectsByType<Button>(FindObjectsSortMode.None)
                    .Single(b=>b.name==caption && b.gameObject.activeInHierarchy);
                Expect(ExecuteEvents.Execute(button.gameObject,new PointerEventData(EventSystem.current),
                    ExecuteEvents.pointerClickHandler),"button "+caption);
            }
            Click("С полигона");
            Click("Отмена");
            Expect(actor.Preset==1 && JsonUtility.ToJson(game.Arena)==before,"cancel touched override");
            Click("Удары");
            var slider=FindObjectsByType<Slider>(FindObjectsSortMode.None)
                .Single(s=>s.name=="Толчок Open" && s.gameObject.activeInHierarchy);
            float changed=slider.value>50 ? 40 : 55;
            slider.value=changed;
            Click("Применить");
            Expect(actor.Preset==1 && game.Arena.handPushOpen==changed,"weapon-only edit cleared override");
            Click("С полигона");
            Click("Применить");
            foreach(var f in KeyTap(Key.Escape,20)) yield return f;
            Expect(actor.Preset==0 && Mathf.Abs(actor.ConfiguredStrength-strength)<.001f &&
                JsonUtility.ToJson(game.Arena)==before && JsonUtility.ToJson(new SchoolArenaProfile().Active)==before,
                "full profile did not restore physical settings");
            Debug.Log($"KV-IMPORT F3=1 cancel=1 weapons=1 legacy=0 strength={strength:F3} restored=True");
        }

        IEnumerable BloodMenu(KvartalGame game)
        {
            var folder=Environment.GetEnvironmentVariable("KVARTAL_SETTINGS_DIR");
            Expect(ReplayWindow.Virtual && ReplayWindow.ValidRequest(Environment.GetCommandLineArgs(),folder)
                && mode=="play" && game.HitVolumes.Available,"isolated blood menu with supported pack");
            string before=JsonUtility.ToJson(game.Arena);
            var actors=game.NativeActors.ToArray();
            var original=game.Arena;
            void Press(Button button)
            {
                Expect(button && button.isActiveAndEnabled && button.IsInteractable() &&
                    ExecuteEvents.Execute(button.gameObject,new PointerEventData(EventSystem.current),
                    ExecuteEvents.pointerClickHandler),"blood menu button");
            }
            void Click(string label) => Press(FindObjectsByType<Button>(FindObjectsSortMode.None)
                .Single(b=>b.name==label && b.gameObject.activeInHierarchy));
            void Choice(string label)
            {
                var word=FindObjectsByType<Text>(FindObjectsSortMode.None)
                    .Single(t=>t.text==label && t.gameObject.activeInHierarchy);
                Press(word.transform.parent.GetChild(word.transform.GetSiblingIndex()+1).GetComponent<Button>());
            }
            void Verify(bool hidden,bool own)
            {
                var saved=new SchoolArenaProfile();
                Expect(pilot.MenuPaused && Time.timeScale==0 && saved.Origin=="Школа" &&
                    game.Arena.hideHitBlood==hidden && game.Arena.ownBlood==own &&
                    saved.Active.hideHitBlood==hidden && saved.Active.ownBlood==own &&
                    game.NativeActors.SequenceEqual(actors),"visual settings or population changed");
            }
            bool hidden=original.hideHitBlood, own=original.ownBlood;
            foreach(var f in KeyTap(Key.Escape,10)) yield return f;
            Click("Удары");
            foreach(var f in KeyTap(Key.None,5)) yield return f;
            Photo("blood-menu");
            Choice("Показывать кровь");
            Click("Отмена");
            Expect(JsonUtility.ToJson(game.Arena)==before,"cancel visual change");
            Choice("Показывать кровь");
            Click("Применить");
            Verify(!hidden,own);
            Choice("Свой эффект вместо KriptoFX");
            Choice("Показывать кровь");
            Click("Применить");
            Verify(hidden,!own);
            foreach(var f in KeyTap(Key.None,5)) yield return f;
            Photo("blood-switch");
            Choice("Свой эффект вместо KriptoFX");
            foreach(var f in KeyTap(Key.Escape,12)) yield return f;
            Expect(!pilot.MenuPaused && Time.timeScale>0 && JsonUtility.ToJson(game.Arena)==before &&
                JsonUtility.ToJson(new SchoolArenaProfile().Active)==before,"restore exact blood settings");
            Debug.Log($"KV-BLOOD MENU cancel=True visible=True own=True pack=True actors={actors.Length} restored=True");
        }

        IEnumerable ProfileCheck(KvartalGame game,bool reload)
        {
            var a=game.Arena;
            var group=game.NativeActors.Skip(7).ToArray();
            Expect(group.Length==SchoolArenaProfile.Count(a) && group.All(member=>member.Visible && member.Alive && member.Fitted),"arena roster");
            Expect(group.Count(m=>m.Engine=="ARSA" && m.Civilian)==a.arsaCivilians &&
                group.Count(m=>m.Engine=="ARSA" && !m.Civilian)==a.arsaArmored &&
                group.Count(m=>m.Engine=="Open Delirium++" && m.Civilian)==a.openCivilians &&
                group.Count(m=>m.Engine=="Open Delirium++" && !m.Civilian)==a.openArmored,"arena engine and suit");
            foreach(var m in game.NativeActors)
                Expect(Mathf.Abs(m.ConfiguredMass-(m.Civilian?a.civilianMass:a.armoredMass))<.001f,"mass across modules");
            if(reload)
            {
                Expect(game.PhysicsProfile.Origin=="Школа" && game.GroupCount==4 && a.arsa.substeps==12 &&
                    Mathf.Abs(a.arsa.jointDamping[0]-1.25f)<.005f &&
                    Mathf.Abs(a.open.strength-.85f)<.005f && a.open.behaviour[0].set,"school profile reload");
                Debug.Log("KV-ARENA RELOAD saved=True units=4");
                yield break;
            }
            Photo("original");
            foreach (var step in KeyTap(Key.K,40)) yield return step;
            Expect(game.InGroup && group.Length>0,"arena visit");
            Photo("roster");
            var target=group[0];
            foreach(var step in KeyTap(Key.Digit1,55)) yield return step;
            foreach(var step in AimRound(()=>target.Part(target.Engine=="ARSA"?2:10).position)) yield return step;
            Expect(target.Life<100 && !target.Provoked,"live group shot");
            foreach(var step in KeyTap(Key.F9,35)) yield return step;
            Expect(game.GroupAt(0).Life>99 && game.GroupCount==group.Length,"group reset");
            foreach (var step in KeyTap(Key.Escape,12)) yield return step;
            Expect(pilot.MenuPaused && game.ArenaPanel!=null,"physics on escape");
            Photo("physics");
            for (int i=0;i<4;i++) { Type(); yield return null; }
            void Click(string label)
            {
                var b=FindObjectsByType<Button>(FindObjectsSortMode.None).Single(z=>z.name==label && z.gameObject.activeInHierarchy);
                ExecuteEvents.Execute(b.gameObject,new PointerEventData(EventSystem.current),ExecuteEvents.pointerClickHandler);
            }
            void Value(string name,float v)
            {
                var s=FindObjectsByType<Slider>(FindObjectsSortMode.None).Single(z=>z.name==name && z.gameObject.activeInHierarchy);
                s.value=v;
            }
            foreach(var name in new[]{"ARSA · гражданские","ARSA · в броне","Open · гражданские","Open · в броне"}) Value(name,1);
            Value("Боец в броне, кг",96.5f);
            Click("ARSA");Value("Подшаги",12);Value("Сила мышц",.9f);
            Type(); yield return null;
            Photo("arsa");
            for (int i=0;i<4;i++) { Type(); yield return null; }
            Click("Суставы");Value("Демпфирование ×",1.25f);
            Click("Open");Value("Сила мышц",.85f);
            Type(); yield return null;
            Photo("open");
            for (int i=0;i<4;i++) { Type(); yield return null; }
            Click("Баланс");Value("Жёсткость ног",11.5f);
            Click("Удары");Value("Толчок Open",55);
            Click("Машина");Value("Масса Нивы, кг",1300);
            Click("Клавиши");
            Click("Группа");
            Expect(game.GroupCount==group.Length,"draft must stay separate");
            Click("Применить");
            Type(); yield return null;
            Expect(game.GroupCount==4 && pilot.MenuPaused && game.Arena.open.behaviour[0].set &&
                Mathf.Abs(game.Lanes[0].ConfiguredStrength-.9f)<.001f &&
                Mathf.Abs(game.Lanes[2].ConfiguredStrength-.85f)<.001f &&
                Mathf.Abs(game.Lanes[1].ConfiguredMass-96.5f)<.001f &&
                Mathf.Abs(guide.Niva.GetComponent<Rigidbody>().mass-1300)<.1f,"arena live apply");
            foreach(var name in new[]{"ARSA · гражданские","ARSA · в броне","Open · гражданские","Open · в броне"}) Value(name,0);
            Click("Применить");
            Expect(game.GroupCount==0 && game.NativeActors.Length==7,"empty native group");
            CheckSchoolRoster(game);
            foreach(var name in new[]{"ARSA · гражданские","ARSA · в броне","Open · гражданские","Open · в броне"}) Value(name,1);
            foreach(var step in KeyTap(Key.Escape,28)) yield return step;
            Expect(!pilot.MenuPaused && game.GroupCount==4 && game.NativeActors.All(m=>m.Visible && m.Fitted),"resume and rebuild");
            Photo("changed");
            Debug.Log($"KV-ARENA PASS original={group.Length} edited={game.GroupCount} native={game.NativeActors.Length} source={game.PhysicsProfile.Origin}");
        }
    }
}
#endif
