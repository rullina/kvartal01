#if KVARTAL_ONE_MAP
using System;
using System.Collections.Generic;
using Kvartal.DemoCompare.Contracts;
using Kvartal.DemoCompare.RoomRuntime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Kvartal.Game
{
    // Lives on the existing pause canvas. All pages edit a draft, never a running solver.
    internal sealed class SchoolArenaPanel
    {
        readonly KvartalGame game;
        readonly RectTransform root;
        readonly Font font=Resources.Load<Font>("KvartalPauseFont") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        readonly List<Button> pages=new();
        readonly Text status, summary;
        readonly Color accent=new(.40f,.91f,.79f), ink=new(.94f,.97f,.98f), dim=new(.63f,.74f,.78f);
        readonly Color slate=new(.14f,.21f,.26f), teal=new(.025f,.37f,.32f);
        ArenaSettings draft;
        RectTransform content;
        int tab, arsaPart, joint, openPart, action;
        float y;
        bool pending, mudPending, syncPresets;
        float mudStrength=1, mudDepth=1;

        void ReadMud()
        {
            if (game.Mud) {mudStrength=game.Mud.Strength; mudDepth=game.Mud.DepthScale;}
            mudPending=false;
        }
        void ApplyMud()
        {
            if (mudPending && game.Mud) game.Mud.Tune(mudStrength,mudDepth);
            mudPending=false;
        }
        const float Mid=123,Width=434;
        static readonly string[] PageTitles={"Группа","ARSA","Суставы","Open","Баланс","Удары","Машина","Клавиши"};
        static readonly string[] ArsaNames={"Таз","Поясница","Грудь","Шея","Голова","Левое плечо","Левое предплечье","Левая кисть","Правое плечо","Правое предплечье","Правая кисть","Левое бедро","Левая голень","Левая стопа","Правое бедро","Правая голень","Правая стопа","Все части"};
        static readonly string[] JointNames={"Поясница","Грудь","Шея","Голова","Левое плечо","Левый локоть","Левое запястье","Правое плечо","Правый локоть","Правое запястье","Левое бедро","Левое колено","Левая лодыжка","Правое бедро","Правое колено","Правая лодыжка","Все суставы"};
        static readonly string[] OpenNames={"Таз","Левое бедро","Левая голень","Левая стопа","Правое бедро","Правая голень","Правая стопа","Позвоночник 1","Позвоночник 2","Позвоночник 3","Грудь","Шея","Голова","Левая ключица","Левое плечо","Левое предплечье","Левая кисть","Правая ключица","Правое плечо","Правое предплечье","Правая кисть","Все части"};
        static readonly string[] Hits={"Бронепластина","Жилет","Шлем","Голова","Корпус","Рука","Нога","Нож"};
        static readonly string[] Behaviour={"Жёсткость ног","Предел наклона","Длина шага","Высота шага","Жёсткость тела","Гашение качки","Жёсткость верха","Гашение верха","Размах плеча","Размах локтя","Руки при толчке","Вращение тела"};
        int balancePage;
        int roadEngine;
        static readonly string[] RoadModes={"По очереди","Только ARSA","Только Open"};

        internal SchoolArenaPanel(KvartalGame owner,RectTransform panel)
        {
            root=panel;
            game=owner;
            draft=SchoolArenaProfile.Copy(owner.Arena);
            roadEngine=game.RoadEngine;
            ReadMud();
            Box(root,"Separator",-101,252,1,465,new Color(.19f,.28f,.31f));
            Label(root,"Физика",-15,28,155,36,22,accent);
            summary=Label(root,"",194,28,290,32,14,dim,TextAnchor.MiddleRight);
            for(int i=0;i<PageTitles.Length;i++)
            {
                int n=i;
                pages.Add(ButtonAt(root,PageTitles[n],-40+(n%4)*109,67+(n/4)*34,104,30,()=>Show(n)));
            }
            status=Label(root,"",Mid,427,Width,32,13,dim);
            ButtonAt(root,"С полигона",-32,468,124,36,Import);
            ButtonAt(root,"Стандарт",88,468,106,36,()=>{mudStrength=mudDepth=1;mudPending=true;SetDraft(new ArenaSettings(),"Заводские настройки");});
            ButtonAt(root,"Отмена",193,468,93,36,()=>{draft=SchoolArenaProfile.Copy(game.Arena);roadEngine=game.RoadEngine;pending=syncPresets=false;ReadMud();Show(tab);});
            ButtonAt(root,"Применить",293,468,99,36,()=>Commit(),true);
            Show(0);
        }

        static void Place(RectTransform r,Transform parent,float x,float y,float w,float h)
        {
            r.SetParent(parent,false);
            r.anchorMin=r.anchorMax=new Vector2(.5f,1);
            r.anchoredPosition=new Vector2(x,-y);
            r.sizeDelta=new Vector2(w,h);
        }
        Image Box(Transform parent,string name,float x,float top,float w,float h,Color color)
        {
            var node=new GameObject(name,typeof(RectTransform),typeof(Image));
            var image=node.GetComponent<Image>();
            Place(image.rectTransform,parent,x,top,w,h);
            image.color=color;
            image.raycastTarget=false;
            return image;
        }
        Text Label(Transform parent,string caption,float x,float top,float w,float h,int size,Color color,TextAnchor align=TextAnchor.MiddleLeft)
        {
            var text=new GameObject(caption,typeof(RectTransform),typeof(Text)).GetComponent<Text>();
            Place(text.rectTransform,parent,x,top,w,h);
            text.font=font;
            text.fontSize=size;
            text.alignment=align;
            text.color=color;
            text.raycastTarget=false;
            text.supportRichText=false;
            text.text=caption;
            text.resizeTextForBestFit=true;
            text.resizeTextMinSize=Math.Max(11,size-3);
            text.resizeTextMaxSize=size;
            return text;
        }
        Button ButtonAt(Transform parent,string caption,float x,float top,float w,float h,Action click,bool primary=false)
        {
            var image=Box(parent,caption,x,top,w,h,Color.white);
            image.raycastTarget=true;
            var button=image.gameObject.AddComponent<Button>();
            button.targetGraphic=image;
            var colors=button.colors;
            colors.fadeDuration=0;
            colors.normalColor=primary?teal:slate;
            colors.highlightedColor=new Color(.18f,.36f,.43f);
            colors.pressedColor=new Color(.04f,.30f,.28f);
            colors.selectedColor=new Color(.11f,.39f,.49f);
            button.colors=colors;
            Label(image.transform,caption,0,h*.5f,w-5,h-1,14,ink,TextAnchor.MiddleCenter);
            button.onClick.AddListener(()=>click());
            return button;
        }

        void SetDraft(ArenaSettings a,string text)
        {
            draft=a;
            syncPresets=true;
            roadEngine=0;
            pending=true;
            Show(tab);
            status.text=text+"   ·   Применить или Esc";
        }
        void Import()
        {
            if(game.PhysicsProfile.Read(SchoolArenaProfile.LegacyFile,out var source))
                SetDraft(source,"Настройки старого полигона");
            else status.text="Сохранение полигона не найдено или повреждено";
        }
        void Caption()
        {
            summary.text=$"{game.PhysicsProfile.Origin}    /    {SchoolArenaProfile.Count(draft)} чел.";
            status.text=pending ? "Esc применит изменения. Новые тела заменят старые." :
                mudPending ? "Esc применит настройки грязи до выхода из игры." :
                "Esc   Продолжить      ·      Настройки школы хранятся отдельно";
        }
        void Changed()
        {
            pending=true;
            Caption();
        }
        internal bool Commit()
        {
            if (!pending)
            {
                ApplyMud();
                Caption();
                return true;
            }
            try
            {
                int prior=game.RoadEngine;
                if (prior!=roadEngine && game.RoadInUse)
                {
                    status.text="Остановите машины, выйдите и освободите людей на дороге.";
                    return false;
                }
                // Commit calls install after staging and calls it again on rollback.
                // A full profile replaces local F3 overrides even when its body tables match.
                // Keep each override for rollback. Slider-only edits keep their existing policy.
                var priorPresets=Array.ConvertAll(game.Lanes,lane=>lane.Preset);
                int[] presets=syncPresets ? new int[priorPresets.Length] : null;
                int target=roadEngine;
                game.PhysicsProfile.Commit(draft,previous=>
                {
                    int next=target;
                    target=prior;
                    var selected=presets;
                    presets=priorPresets;
                    game.ApplyArena(previous,next,selected);
                });
                ApplyMud();
                pending=syncPresets=false;
                Caption();
                status.text="Сохранено   ·   K у школы перенесёт к группе";
                return true;
            }
            catch(Exception error)
            {
                status.text="Не применено. Измените значения или нажмите «Отмена».";
                Debug.LogWarning("KV-ARENA APPLY failed "+error.Message);
                return false;
            }
        }
        void Show(int selected)
        {
            tab=selected;
            if(content) { content.gameObject.SetActive(false); UnityEngine.Object.Destroy(content.gameObject); }
            content=(RectTransform)new GameObject("Arena settings",typeof(RectTransform)).transform;
            Place(content,root,0,252,718,504);
            content.SetSiblingIndex(pages[^1].transform.GetSiblingIndex()+1);
            for(int i=0;i<pages.Count;i++)
            {
                var colors=pages[i].colors;
                colors.normalColor=tab==i?teal:slate;
                pages[i].colors=colors;
            }
            Caption();
            y=139;
            switch (tab)
            {
                case 0: Group(); break;
                case 1: Arsa(); break;
                case 2: Parts(); break;
                case 3: Open(); break;
                case 4: Balance(); break;
                case 5: Weapons(); break;
                case 6: Car(); break;
                default: Help(); break;
            }
            var items=root.GetComponentsInChildren<Selectable>();
            for(int i=0;i<items.Length;i++)
            {
                var nav=items[i].navigation;
                nav.mode=Navigation.Mode.Explicit;
                nav.selectOnDown=items[(i+1)%items.Length];
                nav.selectOnUp=items[(i+items.Length-1)%items.Length];
                items[i].navigation=nav;
            }
            if (EventSystem.current && root.gameObject.activeInHierarchy)
                EventSystem.current.SetSelectedGameObject(pages[tab].gameObject);
        }
        void Note(string text, int h=30)
        {
            Label(content,text,Mid,y,Width,h,14,dim);
            y+=h;
        }
        void Row(string label,float value,float lo,float hi,Action<float> save,bool whole=false,string format="0.00",bool mixed=false,bool mudOnly=false)
        {
            Label(content,label,-1,y,187,28,15,ink);
            var number=Label(content,"",308,y,63,28,15,accent,TextAnchor.MiddleRight);
            var obj=DefaultControls.CreateSlider(new DefaultControls.Resources());
            obj.name=label;
            Place((RectTransform)obj.transform,content,182,y,172,27);
            var slider=obj.GetComponent<Slider>();
            slider.minValue=lo;
            slider.maxValue=hi;
            slider.wholeNumbers=whole;
            slider.SetValueWithoutNotify(value);
            slider.fillRect.GetComponent<Image>().color=accent;
            slider.transform.Find("Background").GetComponent<Image>().color=new Color(.25f,.34f,.39f);
            var colors=slider.colors;
            colors.selectedColor=new Color(1f,.72f,.28f);
            slider.colors=colors;
            number.text=mixed ? "разные" : slider.value.ToString(whole?"0":format);
            void Set(float v)
            {
                mixed=false;
                save(v);
                number.text=v.ToString(whole?"0":format);
                if (mudOnly) {mudPending=true;Caption();}
                else Changed();
            }
            slider.onValueChanged.AddListener(Set);
            if (mixed)
            {
                // A click on the current thumb confirms the first value for the whole table.
                var click=new EventTrigger.Entry {eventID=EventTriggerType.PointerClick};
                click.callback.AddListener(data=>{
                    if (mixed && slider.IsInteractable() && data is PointerEventData pointer &&
                        pointer.button==PointerEventData.InputButton.Left) Set(slider.value);
                });
                obj.AddComponent<EventTrigger>().triggers.Add(click);
            }
            y+=tab==3 ? 30 : 32;
        }
        void Choice(string label,bool value,Action<bool> set)
        {
            Label(content,label,42,y,270,27,15,ink);
            Button button=null;
            button=ButtonAt(content,value?"Включено":"Выключено",258,y,164,27,()=>{
                value=!value;
                set(value);
                button.GetComponentInChildren<Text>().text=value?"Включено":"Выключено";
                Changed();
            });
            y+=32;
        }
        void Pick(string label,int id,string[] names,Action<int> set)
        {
            void Select(int step) { set((id+names.Length+step)%names.Length); Show(tab); }
            ButtonAt(content,"‹",-75,y,36,30,()=>Select(-1));
            ButtonAt(content,"›",321,y,36,30,()=>Select(1));
            Label(content,label+"    /    "+names[id],Mid,y,348,32,15,accent,TextAnchor.MiddleCenter);
            y+=36;
        }
        void Group()
        {
            var a=draft;
            Row("ARSA · гражданские",a.arsaCivilians,0,20,v=>a.arsaCivilians=(int)v,true);
            Row("ARSA · в броне",a.arsaArmored,0,20,v=>a.arsaArmored=(int)v,true);
            Row("Open · гражданские",a.openCivilians,0,20,v=>a.openCivilians=(int)v,true);
            Row("Open · в броне",a.openArmored,0,20,v=>a.openArmored=(int)v,true);
            Row("Гражданский, кг",a.civilianMass,40,180,v=>a.civilianMass=v);
            Row("Боец в броне, кг",a.armoredMass,40,180,v=>a.armoredMass=v);
            Note("Счётчики управляют группой. Масса действует и у стенок, и на дороге. Для отключения группы поставьте четыре нуля.",46);
            ButtonAt(content,"К группе   ·   K",Mid,389,Width,32,()=>{
                if(SchoolArenaProfile.Count(draft)==0 || game.Range.Pilot.IsDriving)
                { status.text="Добавьте бойцов и выйдите из машины"; return; }
                if(!Commit()) return;
                game.MoveToGroup=true;
                game.Range.Pilot.ResumeSchool();
            },true);
        }
        void Arsa()
        {
            var a=draft.arsa;
            Row("Гравитация, м/с²",a.gravity,0,20,v=>a.gravity=v);
            Row("Трение пола",a.floorFriction,.02f,1.5f,v=>a.floorFriction=v);
            Row("Подшаги",a.substeps,1,24,v=>a.substeps=v,true);
            Row("Итерации",a.iterations,1,16,v=>a.iterations=v,true);
            Row("Рост, м",a.height,1.5f,2.1f,v=>a.height=v);
            Row("Сила мышц",a.muscle,.25f,2,v=>a.muscle=v);
            Choice("Самостоятельный подъём",a.autoGetUp,v=>a.autoGetUp=v);
            Note("Масса частей тела и ограничения суставов находятся на соседней вкладке.",43);
        }
        // The final item is an explicit bulk edit. Opening a tab or changing
        // selection alone must never flatten an individually tuned table.
        void PartRow(string label,float[] table,int id,float low,float high)
        {
            bool all=id==table.Length;
            float initial=table[all ? 0 : id];
            Row(label,initial,low,high,v=>ArenaTable.Set(table,id,v),
                mixed:all && Array.Exists(table,v=>v!=initial));
        }

        void Parts()
        {
            var a=draft.arsa;
            Pick("ARSA",arsaPart,ArsaNames,v=>arsaPart=v);
            PartRow("Масса части ×",a.partMass,arsaPart,.1f,5);
            PartRow("Трение",a.partFriction,arsaPart,0,2);
            PartRow("Отскок",a.partBounce,arsaPart,0,1);
            Pick("Сустав",joint,JointNames,v=>joint=v);
            PartRow("Демпфирование ×",a.jointDamping,joint,0,8);
            PartRow("Предел сгиба ×",a.jointSwing,joint,.1f,2);
            PartRow("Предел поворота ×",a.jointTwist,joint,.1f,2);
        }
        void Open()
        {
            var o=draft.open;
            Row("Сила мышц",o.strength,.1f,3,v=>o.strength=v);
            Row("Трение пола",o.floorFriction,0,3,v=>o.floorFriction=v);
            Row("Отскок от пола",o.floorBounce,0,1,v=>o.floorBounce=v);
            Row("Удержание позы",o.holdStiffness,0,60,v=>o.holdStiffness=v);
            Row("Гашение движения",o.holdDamping,0,3,v=>o.holdDamping=v);
            Row("Компенсация веса",o.holdGravity,0,1,v=>o.holdGravity=v);
            Pick("Open",openPart,OpenNames,v=>openPart=v);
            PartRow("Толщина ×",o.partRadius,openPart,.35f,2.5f);
            PartRow("Длина ×",o.partLength,openPart,.35f,2.5f);
        }
        void Balance()
        {
            var o=draft.open;
            Pick("Open",balancePage,new[]{"Баланс и шаг","Корпус и руки"},v=>balancePage=v);
            for(int i=balancePage*6;i<balancePage*6+6;i++)
            {
                var p=o.behaviour[i];
                if (p.toggle) Choice(Behaviour[i],p.value>.5f,b=>{p.value=b?1:0;p.set=true;});
                else Row(Behaviour[i],p.value,p.min,p.max,v=>{p.value=v;p.set=true;});
            }
            ButtonAt(content,"Сбросить настройки баланса Open",Mid,386,Width,34,()=>{
                o.behaviour=OpenTuning.Behaviour();Changed();Show(tab);
            });
        }
        void Weapons()
        {
            var a=draft;
            Pick("Попадание",action,Hits,v=>action=v);
            Row("Импульс",a.push[action],0,190,v=>a.push[action]=v);
            Row("Урон",a.damage[action],0,100,v=>a.damage[action]=v);
            Row("Толчок ARSA",a.handPushArsa,0,190,v=>a.handPushArsa=v);
            Row("Толчок Open",a.handPushOpen,0,190,v=>a.handPushOpen=v);
            Choice("Показывать кровь",!a.hideHitBlood,v=>a.hideHitBlood=!v);
            if (game.HitVolumes.Available)
                Choice("Свой эффект вместо KriptoFX",a.ownBlood,v=>a.ownBlood=v);
            else Note(a.ownBlood ? "Выбран свой эффект. KriptoFX недоступен."
                : "Выбран KriptoFX. Пока доступен только свой эффект.",32);
            Row("Масштаб эффекта",a.bloodSize,.1f,1.2f,v=>a.bloodSize=v);
            Row("Скорость эффекта",a.bloodSpeed,.5f,3,v=>a.bloodSpeed=v);
        }
        void Car()
        {
            var a=draft;
            Row("Масса Нивы, кг",a.carMass,800,2000,v=>a.carMass=v,true);
            Row("Сила вмятин",a.carDent,0,6,v=>a.carDent=v);
            Row("Урон при наезде ×",a.carDamage,0,3,v=>a.carDamage=v);
            Row("Заезд с места, км/ч",a.carRamSpeed,10,90,v=>a.carRamSpeed=v,true);
            Pick("Наезд",roadEngine,RoadModes,v=>{roadEngine=v;Changed();});
            if(game.Mud)
            {
                Row("Вязкость грязи, %",mudStrength*100,25,100,v=>mudStrength=v*.01f,true,mudOnly:true);
                Row("Глубина грязи, %",mudDepth*100,50,140,v=>mudDepth=v*.01f,true,mudOnly:true);
            }
            y+=15;
            Note(game.Mud
                ? "До выхода из игры. Смена движка вернёт бойцов на дорогу.\nM → 7   Нива     S   Назад в грязь     F7 → J   Грязь\nK   Разгон     R   Ремонт     F7 → L   Уложить бойцов"
                : "Смена движка заново ставит бойцов на дороге.\nM → 7 или 8   К машине     K   Разгон     R   Ремонт\nF7 → L   Уложить группу поперёк колеи",54);
        }
        void Help()
        {
            Note("K    К группе физики       F2    К стенкам       F4    Смена бойца");
            Note("Поднять в группе    Shift+F9   ARSA     Ctrl+F9   Open",25);
            Note("P    Толчок        H    Захват        F8    Стенка        F9    Сброс");
            Note("I    Подсечка        O    Травма        F10    Смена модели");
            Note("F3    Сила мышц выбранной цели относительно профиля");
            Note("1–5    Оружие        ЛКМ    Атака        R    Перезарядка");
            Note("M   Карта     E   Сесть или выйти     N   Пониженная на Ниве");
            Note("F7    Модули        Y    Ответ после попадания        X    Травмы");
            Note("F6   Скрыть подсказки    F11   К воротам    Enter   Выбрать");
        }
    }
}
#endif
