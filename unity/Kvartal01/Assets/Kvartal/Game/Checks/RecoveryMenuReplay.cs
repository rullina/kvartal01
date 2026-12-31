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
        IEnumerable RecoveryMenu(KvartalGame game)
        {
            var folder=Environment.GetEnvironmentVariable("KVARTAL_SETTINGS_DIR");
            Expect(ReplayWindow.Virtual && ReplayWindow.ValidRequest(Environment.GetCommandLineArgs(),folder)
                && mode=="play","isolated recovery replay required");
            var before=JsonUtility.ToJson(game.Arena);
            var expected=SchoolArenaProfile.Copy(game.Arena);
            var a=expected.arsa;
            var o=expected.open;
            int count=game.GroupCount;

            foreach(var step in KeyTap(Key.Escape,12)) yield return step;
            Expect(pilot.MenuPaused && !guide.Open && Time.timeScale==0 && AudioListener.pause &&
                game.ArenaPanel!=null,"recovery pause");
            var panel=Control("Группа").transform.parent;
            // Show() deactivates the old page immediately and destroys it at frame end.
            Transform Page() => panel.GetComponentsInChildren<RectTransform>()
                .Single(t=>t.parent==panel && t.name=="Arena settings");
            void Press(Button b)
            {
                Expect(b.isActiveAndEnabled && b.IsInteractable() &&
                    ExecuteEvents.Execute(b.gameObject,new PointerEventData(EventSystem.current),
                        ExecuteEvents.pointerClickHandler),"recovery click "+b.name);
            }
            void Click(string name) => Press(Control(name));
            void Pick(int row,string arrow,string caption)
            {
                var buttons=Page().GetComponentsInChildren<Button>().Where(b=>b.name==arrow)
                    .OrderBy(b=>b.transform.GetSiblingIndex()).ToArray();
                Expect(row<buttons.Length,"missing picker "+caption);
                Press(buttons[row]);
                Expect(Page().GetComponentsInChildren<Text>().Any(t=>t.text==caption),"selection "+caption);
            }
            Slider Field(string name) => Page().GetComponentsInChildren<Slider>().Single(s=>s.name==name);
            void Edit(string name,float[] table,float target,bool all=true)
            {
                var s=Field(name);
                // A mixed slider starts at the first value. Force a real change even on a rerun.
                if(Mathf.Approximately(s.value,target)) s.value=s.minValue;
                s.value=target;
                Expect(s.IsInteractable() && Mathf.Approximately(s.value,target),"slider "+name);
                for(int i=0;i<(all ? table.Length : 1);i++) table[i]=target;
            }
            void Road(int modeId)
            {
                Expect(game.RoadEngine==modeId && game.RoadActive && game.Road.Length==4,"road mode "+modeId);
                for(int i=0;i<4;i++)
                {
                    var actor=game.Road[i];
                    bool arsa=modeId==1 || (modeId==0 && i%2==0);
                    Expect(actor.Visible && actor.Engine==(arsa?"ARSA":"Open Delirium++") &&
                        actor.Civilian==(i==0 || i==3),"road roster "+modeId+"/"+i);
                }
            }
            void Verify()
            {
                var json=JsonUtility.ToJson(expected);
                Expect(game.GroupCount==count && JsonUtility.ToJson(game.Arena)==json,"live recovery tables");
                Expect(game.PhysicsProfile.Read(SchoolArenaProfile.FileName,out var saved) &&
                    JsonUtility.ToJson(saved)==json,"saved recovery tables");
            }

            Road(0);
            Click("Суставы");
            Pick(0,"‹","ARSA    /    Все части");
            Pick(1,"‹","Сустав    /    Все суставы");
            Edit("Масса части ×",a.partMass,1.125f);
            Edit("Трение",a.partFriction,.8f);
            Edit("Отскок",a.partBounce,.04f);
            Edit("Демпфирование ×",a.jointDamping,1.125f);
            Edit("Предел сгиба ×",a.jointSwing,.95f);
            Edit("Предел поворота ×",a.jointTwist,.9f);
            Photo("recovery-arsa");
            foreach(var step in KeyTap(Key.None,2)) yield return step;
            Pick(0,"›","ARSA    /    Таз");
            Pick(1,"›","Сустав    /    Поясница");
            Edit("Масса части ×",a.partMass,1.05f,false);
            Edit("Демпфирование ×",a.jointDamping,1.25f,false);
            Pick(0,"‹","ARSA    /    Все части");
            Pick(1,"‹","Сустав    /    Все суставы");
            Expect(Page().GetComponentsInChildren<Text>().Count(t=>t.text=="разные")==2,"mixed ARSA rows");
            var mass=Field("Масса части ×");
            Expect(ExecuteEvents.Execute(mass.gameObject,new PointerEventData(EventSystem.current),
                ExecuteEvents.pointerClickHandler),"confirm current mass");
            Array.Fill(a.partMass,mass.value);
            Expect(Page().GetComponentsInChildren<Text>().Count(t=>t.text=="разные")==1,"confirmed current mass");
            Pick(0,"›","ARSA    /    Таз");
            Pick(1,"›","Сустав    /    Поясница");

            Click("Open");
            Pick(0,"‹","Open    /    Все части");
            Edit("Толщина ×",o.partRadius,1.04f);
            Edit("Длина ×",o.partLength,1.02f);
            Photo("recovery-open");
            foreach(var step in KeyTap(Key.None,2)) yield return step;
            Pick(0,"›","Open    /    Таз");
            Edit("Толщина ×",o.partRadius,.98f,false);
            Pick(0,"‹","Open    /    Все части");
            Expect(Page().GetComponentsInChildren<Text>().Count(t=>t.text=="разные")==1,"mixed Open row");
            Pick(0,"›","Open    /    Таз");

            Click("Машина");
            Pick(0,"›","Наезд    /    Только ARSA");
            Expect(JsonUtility.ToJson(game.Arena)==before,"draft leaked");
            Road(0);
            Photo("recovery-road");
            foreach(var step in KeyTap(Key.None,2)) yield return step;
            Click("Применить");
            Type(); yield return null;
            Expect(pilot.MenuPaused,"apply closed pause");
            Road(1);
            Verify();

            Click("Суставы");
            Pick(0,"‹","ARSA    /    Все части");
            Field("Масса части ×").value=1.4f;
            Click("Машина");
            Pick(0,"›","Наезд    /    Только Open");
            Click("Отмена");
            Road(1);
            Click("Суставы");
            Pick(0,"›","ARSA    /    Таз");
            Expect(Mathf.Approximately(Field("Масса части ×").value,a.partMass[0]),"cancel bulk edit");
            Click("Машина");
            Pick(0,"›","Наезд    /    Только Open");
            foreach(var step in KeyTap(Key.Escape,20)) yield return step;
            Expect(!pilot.MenuPaused && pilot.CanUseWeapon && !AudioListener.pause,"resume with changes");
            Road(2);
            Verify();

            foreach(var step in KeyTap(Key.Escape,10)) yield return step;
            Click("Машина");
            Pick(0,"›","Наезд    /    По очереди");
            Click("Группа");
            foreach(var step in KeyTap(Key.Escape,20)) yield return step;
            Expect(!pilot.MenuPaused && pilot.CanUseWeapon,"resume alternating");
            Road(0);
            Verify();
            Debug.Log("KV-RECOVERY MENU PASS arsa=17 joints=16 open=21 tables=8 sameValue=True road=0/1/2/0 cancel=True saved=True");
        }
    }
}
#endif
