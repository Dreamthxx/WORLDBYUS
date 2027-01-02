using Boxsand.Magic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Boxsand
{
    public sealed partial class SpellWorkshop
    {
        sealed class Tile
        {
            public VisualElement box, fill;
            public SpellGlyph glyph;
        }

        sealed class Popup
        {
            public TrainingTarget target;
            public Label label;
            public int amount;
            public float born = -5;
        }

        [SerializeField] Environment.RangeGate gate;
        readonly Tile[] belt = new Tile[SpellBook.SlotCount];
        readonly Popup[] popups = new Popup[8];
        Label equipped,equippedText;
        VisualElement slotCard;
        VisualElement guide,manual,movement,monitor;
        Label hits, stats, history, notice, chainCount, dashLabel;
        VisualElement cross, chain, chainBar, dashBar;
        VisualElement healthFill,staminaFill,manaFill;
        readonly VisualElement[] itemSlots=new VisualElement[PlayerInventory.Capacity];
        readonly Image[] itemIcons=new Image[PlayerInventory.Capacity];
        Label itemName;
        InventoryItem shownItem;
        Label resourceDetails;
        int lastStamina=-1,lastMana=-1;
        VisualElement healthLine;
        const float EnemyWidth=68,EnemyHeight=6;
        const float EnemyDuration=1.6f,EnemyFade=.35f;
        HealthBar life;
        sealed class EnemyBar
        {
            internal EnemyMotor actor;
            internal readonly VisualElement plate;
            internal readonly HealthBar life;
            internal bool visible;
            internal float until,y;
            internal EnemyBar(VisualElement plate,VisualElement fill,VisualElement loss)
            {
                this.plate=plate;
                plate.style.width=EnemyWidth;plate.style.height=EnemyHeight;
                life=new HealthBar(fill,loss);
            }
        }
        readonly System.Collections.Generic.List<EnemyBar> bars=new();
        VisualElement deathScreen;
        internal ScreenInk Ink {get;private set;}
        float deathAt;

        // The foreground always shows current HP, even on repeated hits.
        sealed class HealthBar
        {
            readonly VisualElement fill,loss;
            internal float value=-1,limit;
            float trail,holdUntil;
            // The trail and the plate fade share the same clock, including slow motion.
            internal bool Fresh=>Time.time<holdUntil;
            internal HealthBar(VisualElement bar,VisualElement delayed){fill=bar;loss=delayed;}
            internal void Update(float hp,float max)
            {
                bool changed=value!=hp||max!=limit;
                if(changed){
                    if(hp<value&&max==limit)holdUntil=Time.time+.35f;
                    else {trail=hp;holdUntil=0;}
                    value=hp;limit=max;
                    fill.style.width=Length.Percent(100*hp/max);
                }
                if(trail>hp&&!Fresh){
                    trail=Mathf.MoveTowards(trail,hp,Time.deltaTime*max*1.25f);
                    loss.style.width=Length.Percent(100*trail/max);
                }else if(changed)loss.style.width=Length.Percent(100*trail/max);
            }
        }
        float hitTime = -5, switchTime, refresh;
        bool experimentBar, manualSignal;
        int shownChain = -1, shownHits = -1;
        SpellRecipe displayedSpell;
        int lastSlot = -1, targetSlot;
        static readonly Color ReticleInk = new(.12f,.18f,.22f);
        static readonly Color Jade = new(.47f,.86f,.76f);

        static VisualElement Box(VisualElement parent, string css)
        {
            var box = new VisualElement();
            box.AddToClassList(css);
            parent.Add(box);
            return box;
        }

        static void Display(VisualElement el, bool on) =>
            el.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;

        static Color Accent(SpellRecipe recipe) => Color.Lerp(SpellVisual.Tint(SpellVisual.First(recipe)),new Color(1,.94f,.8f),.28f);

        void InitHud()
        {
            Ink=new ScreenInk{Gain=Application.isBatchMode?1:Mathf.Clamp01(PlayerPrefs.GetFloat("Lab.ScreenInk",1))};
            hud.Insert(0,Ink);
            world.Warped+=Ink.Warp;
            deathScreen=root.Q("deathScreen");
            Bind("retry",controls.Retry);
            Bind("endPractice",controls.EndPractice);
            Bind("mainMenu",ReturnToTitle);
            slotCard=root.Q("slotCard");
            equipped=root.Q<Label>("equippedName");
            equippedText=root.Q<Label>("equippedText");
            equipped.enableRichText=equippedText.enableRichText=false;
            guide=root.Q("guide");manual=root.Q("manual");movement=root.Q("movement");monitor=root.Q("monitor");
            hits = root.Q<Label>("hits");
            stats = root.Q<Label>("stats");
            history = root.Q<Label>("history");
            notice = root.Q<Label>("notice");
            cross = root.Q("reticle");
            chain = root.Q("chain");
            chainBar = root.Q("chainBar");
            chainCount = root.Q<Label>("chainCount");
            dashBar = root.Q("dashBar");
            dashLabel = root.Q<Label>("dashLabel");
            healthFill=root.Q("healthFill");staminaFill=root.Q("staminaFill");
            manaFill=root.Q("manaFill");
            itemName=root.Q<Label>("itemName");
            shownItem=null;
            Display(itemName,false);
            var row=root.Q("items");
            for(int i=0;i<itemSlots.Length;i++){
                var slot=itemSlots[i]=Box(row,"slot");
                var icon=itemIcons[i]=new Image();
                icon.AddToClassList("itemIcon");
                slot.Add(icon);
                Text(slot,(6+i).ToString(),"number");
            }
            resourceDetails=root.Q<Label>("resourceDetails");
            healthLine=root.Q("healthLine");
            life=new HealthBar(healthFill,root.Q("healthLoss"));
            bars.Clear();
            bars.Add(new EnemyBar(root.Q("enemyPlate"),root.Q("enemyFill"),root.Q("enemyLoss")));
            VitalMark("heartMark",new Color32(178,70,55,255),
                new(11,20),new(1,10),new(1,5),new(5,2),new(8,2),new(11,5),new(14,2),new(17,2),new(21,5),new(21,10));
            VitalMark("staminaMark",new Color32(88,119,55,255),
                new(11,1),new(19,1),new(12,9),new(19,9),new(5,22),new(9,12),new(3,12));
            VitalMark("manaMark",new Color32(48,120,145,255),
                new(11,0),new(18,10),new(19,14),new(17,19),new(11,22),new(5,19),new(3,14),new(4,10));
            root.Q("dashIcon").Add(new SpellGlyph("dash",RuneEtching.Mint,20));
            root.Q("scopeIcon").Add(new SpellGlyph("target",Jade,21));
            for (int i=0;i<belt.Length;i++)
            {
                var tile = belt[i] = new Tile();
                tile.box = Box(root.Q("slots"),"slot");
                tile.glyph = new SpellGlyph("spark",Color.white,33);
                tile.box.Add(tile.glyph);
                Text(tile.box,(i+1).ToString(),"number");
                tile.fill = Box(Box(tile.box,"cooldown"),"progress");
            }
            for (int i=0;i<popups.Length;i++)
            {
                popups[i] = new Popup { label = Text(hud,"","hitText") };
                Display(popups[i].label,false);
            }
            cross.generateVisualContent += DrawCross;
            world.Struck += OnHit;
            world.Cleared += ClearHits;
            InitSettings();
            InitAtlas();
            InitWorlds();
        }

        void ClearHits()
        {
            Ink.ResetEffects();
            hitTime = -5;
            foreach (var p in popups) { p.born = -5; Display(p.label,false); }
        }

        void OnHit(TrainingTarget t, bool direct)
        {
            if(!direct)Ink.Strike(t.Point,caster.View);
            hitTime = Time.unscaledTime;
            if(t.Mobile){refresh=0;return;}
            Popup pop = null;
            foreach (var candidate in popups)
                if (candidate.target == t && hitTime - candidate.born < .24f) { pop = candidate; break; }
            if (pop == null)
            {
                pop = popups[targetSlot++%popups.Length];
                pop.target = t;
                pop.amount = 0;
            }
            pop.born = hitTime;
            pop.amount++;
            pop.label.text = pop.amount > 1 ? $"{pop.amount} HIT" : "HIT";
            Display(pop.label,true);
            refresh = 0;
        }

        float HitPulse => Mathf.Clamp01(1 - (Time.unscaledTime-hitTime)/.21f);

        void DrawCross(MeshGenerationContext context)
        {
            var p = context.painter2D;
            var center = new Vector2(36,36);
            float hit = HitPulse;
            float gap = (controls.CameraRig.Precision ? 4 : 7) + caster.Recovery*5;
            void Tick(Vector2 a,Vector2 b,Color color,float width)
            {
                p.lineWidth = width;
                p.strokeColor = color;
                p.BeginPath(); p.MoveTo(a); p.LineTo(b); p.Stroke();
            }
            for (int i=0;i<4;i++)
            {
                var dir = i==0 ? Vector2.right : i==1 ? Vector2.up : i==2 ? Vector2.left : Vector2.down;
                var side = new Vector2(-dir.y,dir.x);
                Tick(center+dir*(gap-1),center+dir*(gap+7),ReticleInk,4);
                Tick(center+dir*gap,center+dir*(gap+6),caster.OverTarget ? new Color(1,.65f,.17f) : Color.white,2);
                if (hit > 0)
                {
                    var diagonal = (dir+side)*.7071f;
                    float r = 9 + (1-hit)*6;
                    Tick(center+diagonal*r,center+diagonal*(r+12),new Color(.09f,.1f,.14f,hit),5);
                    Tick(center+diagonal*r,center+diagonal*(r+11),new Color(1,1,1,Mathf.Sqrt(hit)),2.8f);
                }
            }
            Tick(center-Vector2.right*2,center+Vector2.right*2,ReticleInk,4);
            Tick(center-Vector2.right,center+Vector2.right,Color.white,2);
        }

        static string Hint(SpellRecipe recipe) => recipe.RequiresPress ? "좌클릭  ·  단발" : "좌클릭  ·  연사";

        void SelectSlot()
        {
            experimentBar=book.Experimenting;
            displayedSpell=book.Current;
            manualSignal=displayedSpell.nodes.Exists(n=>n.rune==Rune.Signal);
            lastSlot = book.Slot;
            switchTime = Time.unscaledTime;
            var current=displayedSpell;
            equipped.text=current.Scripted?current.title:current.title+"    ·    "+Hint(current);
            if(!current.Scripted||current.Approved)
                equipped.text+=$"    ·    마나 {(current.Scripted?current.permit.mana:SpellRecipe.RuneManaCost):0}";
            equippedText.text=!string.IsNullOrWhiteSpace(current.description)?current.description:
                current.Scripted?"Lua로 만든 능력입니다.":RuneSummary(current);
            Display(slotCard,true);slotCard.style.opacity=1;
            for (int i=0; i<belt.Length; i++)
            {
                bool on = lastSlot == i;
                var tile = belt[i];
                var recipe = book.Equipped(i);
                var color = Accent(recipe);
                tile.glyph.Set(recipe,color);
                tile.box.EnableInClassList("active",on);
                tile.box.MarkDirtyRepaint();
                tile.fill.style.backgroundColor = color;
                tile.fill.style.width = Length.Percent(100);
                tile.box.style.scale = new Scale(Vector3.one);
            }
        }

        void VitalMark(string id,Color color,params Vector2[] shape)
        {
            root.Q(id).generateVisualContent+=ctx=>{
                var pen=ctx.painter2D;
                float scale=ctx.visualElement.contentRect.width/22;
                pen.fillColor=color;pen.BeginPath();pen.MoveTo(shape[0]*scale);
                for(int i=1;i<shape.Length;i++)pen.LineTo(shape[i]*scale);
                pen.ClosePath();pen.Fill();
            };
        }

        readonly VisualElement[] objectBars=new VisualElement[SpellWorld.PlacementLimit];
        readonly HealthBar[] objectFills=new HealthBar[SpellWorld.PlacementLimit];
        readonly Label[] objectValues=new Label[SpellWorld.PlacementLimit];
        void DrawConstructs(Vector2 size)
        {
            var view=caster.View;
            var live=world.Placements;
            for(int i=0;i<live.Count;i++){
                var obj=live[i];
                var box=objectBars[i];
                bool show=obj.Alive&&(controls.Diagnostics||obj.showUntil>Time.time);
                Vector3 pos=default;
                if(show){
                    var top=obj.Center+Vector3.up*(obj.box.size.y*.5f+.24f);
                    pos=view.WorldToViewportPoint(top);
                    show=pos.z>view.nearClipPlane&&pos.x>0&&pos.x<1&&pos.y>0&&pos.y<1&&
                        (!Physics.Linecast(view.transform.position,top,out var hit,1,QueryTriggerInteraction.Ignore)||hit.collider==obj.box);
                }
                if(!show){if(box!=null&&box.style.display.value!=DisplayStyle.None)Display(box,false);continue;}
                if(box==null){
                    box=objectBars[i]=Box(hud,"constructHP");box.pickingMode=PickingMode.Ignore;
                    objectValues[i]=Text(box,"","constructValue");
                    var track=Box(box,"constructTrack");var loss=Box(track,"damageLoss");
                    var fill=Box(track,"resourceFill");fill.style.backgroundColor=(Color)new Color32(206,98,78,255);
                    objectFills[i]=new HealthBar(fill,loss);
                }
                Display(box,true);Display(objectValues[i],controls.Diagnostics);
                if(controls.Diagnostics)objectValues[i].text=$"{obj.hp:0}/{obj.maxHp:0}";
                objectFills[i].Update(obj.hp,obj.maxHp);
                box.style.translate=new Translate(Mathf.Round(pos.x*size.x-34),Mathf.Round((1-pos.y)*size.y-24));
            }
        }
        void DrawHealth(Vector2 size)
        {
            var v=caster.Motor.Vitals;
            life.Update(v.Health,v.Stats.maxHealth);
            healthLine.EnableInClassList("hurt",life.Fresh);
            if(!gate)return;
            var actors=gate.Goblins.Active;
            // Keep a bar bound to its actor even when an earlier member despawns.
            foreach(var bar in bars){
                if(bar.actor&&bar.actor.isActiveAndEnabled)continue;
                if(bar.visible){bar.visible=false;Display(bar.plate,false);}
                bar.actor=null;
            }
            var wolves=gate.Wolves.Active;
            var grazers=gate.Grazers.Active;
            for(int i=0;i<actors.Count+wolves.Count+grazers.Count;i++){
                int j=i-actors.Count;
                EnemyMotor enemy=j<0?actors[i]:j<wolves.Count?wolves[j]:grazers[j-wolves.Count];
                EnemyBar slot=null;
                foreach(var bar in bars){
                    if(bar.actor==enemy){slot=bar;break;}
                    if(!bar.actor&&slot==null)slot=bar;
                }
                if(slot==null){
                    var plate=new VisualElement{pickingMode=PickingMode.Ignore};
                    plate.AddToClassList("enemyPlate");
                    hud.Insert(1,plate);
                    var loss=Box(plate,"damageLoss");loss.AddToClassList("enemyLoss");
                    var fill=Box(plate,"resourceFill");fill.AddToClassList("enemyFill");
                    slot=new EnemyBar(plate,fill,loss);
                    bars.Add(slot);
                }
                if(slot.actor!=enemy){
                    slot.actor=enemy;slot.until=0;slot.life.value=-1;
                    slot.life.Update(enemy.Health,enemy.MaxHealth);
                }
                DrawEnemy(slot,size);
            }
        }
        void DrawEnemy(EnemyBar bar,Vector2 size)
        {
            var enemy=bar.actor;
            var enemyLife=bar.life;
            var enemyPlate=bar.plate;
            bool show=false;
            if(enemy){
                if(enemy.Health<enemyLife.value)bar.until=Time.time+EnemyDuration;
                else if(enemy.Health>=enemy.MaxHealth)bar.until=0;
                enemyLife.Update(enemy.Health,enemy.MaxHealth);
            }
            // Idle enemies require no projection or occlusion query.
            float remaining=bar.until-Time.time;
            if(enemy&&enemy.Health>0&&remaining>0){
                var view=caster.View;
                var pos=view.WorldToViewportPoint(enemy.BarAnchor);
                float x=pos.x*size.x,y=(1-pos.y)*size.y;
                show=pos.z>view.nearClipPlane&&x>0&&x<size.x&&y>0&&y<size.y&&
                    enemy.BarVisibleFrom(view.transform.position);
                if(show){
                    var reticle=caster.Reticle;
                    float aimY=(1-reticle.y/Screen.height)*size.y;
                    if(Mathf.Abs(x-reticle.x*size.x/Screen.width)<EnemyWidth*.5f+24&&y>aimY-26&&y<aimY+EnemyHeight+22)
                        y=aimY-26;
                    if(!bar.visible||Mathf.Abs(y-bar.y)>110)bar.y=y;
                    else bar.y=Mathf.Lerp(bar.y,y,1-Mathf.Exp(-Time.unscaledDeltaTime*23));
                    float left=Mathf.Clamp(x-EnemyWidth*.5f,0,Mathf.Max(0,size.x-EnemyWidth));
                    enemyPlate.style.translate=new Translate(Mathf.Round(left),Mathf.Round(Mathf.Max(0,bar.y-EnemyHeight)));
                    enemyPlate.style.opacity=(enemyLife.Fresh?.96f:.76f)*Mathf.SmoothStep(0,1,remaining/EnemyFade);
                }
            }
            if(show!=bar.visible){bar.visible=show;Display(enemyPlate,show);}
        }

        void DrawInventory()
        {
            var bag=caster.Motor.Inventory;
            for(int i=0;i<itemSlots.Length;i++){
                var sprite=bag[i]?bag[i].icon:null;
                if(itemIcons[i].sprite!=sprite)itemIcons[i].sprite=sprite;
                itemSlots[i].EnableInClassList("active",bag.Selected==i);
            }
            var item=bag[bag.Selected];
            Display(itemName,item&&(!gate||!gate.CanInteract));
            if(shownItem==item)return;
            shownItem=item;
            itemName.text=item?"E   "+item.displayName:"";
        }

        void DrawVitals()
        {
            var v=caster.Motor.Vitals;
            var limits=v.Stats;
            int sp=limits.maxStamina>0?Mathf.RoundToInt(100*v.Stamina/limits.maxStamina):0;
            int mana=limits.maxMana>0?Mathf.RoundToInt(100*v.Mana/limits.maxMana):0;
            if(lastStamina!=sp){
                lastStamina=sp;
                staminaFill.style.width=Length.Percent(sp);
            }
            if(lastMana!=mana){
                lastMana=mana;
                manaFill.style.width=Length.Percent(mana);
            }
            Display(resourceDetails,controls.Diagnostics);
            if(controls.Diagnostics){
                resourceDetails.text=$"체력 {Mathf.CeilToInt(v.Health)}/{Mathf.CeilToInt(limits.maxHealth)}    기력 {Mathf.FloorToInt(v.Stamina)}/{Mathf.FloorToInt(limits.maxStamina)}    마나 {Mathf.FloorToInt(v.Mana)}/{Mathf.FloorToInt(limits.maxMana)}";
            }
        }

        internal bool EndDuel()
        {
            if(!gate||!gate.Practicing)return false;
            gate.Dismiss();
            return true;
        }
        internal void ReturnToSpawn()
        {
            if(gate&&gate.Exploring)gate.expedition.Respawn();
        }
        internal void ShowDeath(bool open)
        {
            Display(deathScreen,open);
            Display(hud,!open);
            refresh=0;
            if(!open)return;
            deathAt=Time.unscaledTime;
            deathScreen.style.opacity=0;
            root.Q<Label>("deathReason").text=caster.Motor.Vitals.DeathReason;
            Display(root.Q("endPractice"),gate&&gate.Practicing);
            root.Q<Label>("deathKeys").text="R  다시 시작";
        }

        void LateUpdate()
        {
            if(caster.Motor.Suspended||caster.Motor.Vitals.Defeated)Ink.ResetEffects();
            else Ink.Tick(caster.Motor,caster.View);
            if(controls.ChoosingWorld){PumpWorld();return;}
            if(controls.InMenu)return;
            if(controls.DeathOpen){
                if(deathScreen.style.opacity.value<1)
                    deathScreen.style.opacity=Mathf.SmoothStep(0,1,(Time.unscaledTime-deathAt)/.32f);
                return;
            }
            if(caster.Motor.Vitals.Defeated){Display(hud,false);return;}
            if (controls.Editing || controls.HelpOpen) return;
            DrawAtlas();
            if(controls.Mapping)return;
            if (lastSlot != book.Slot || experimentBar!=book.Experimenting || displayedSpell!=book.Current) SelectSlot();
            float now = Time.unscaledTime;
            var size = new Vector2(hud.resolvedStyle.width, hud.resolvedStyle.height);
            DrawHealth(size);DrawConstructs(size);
            Display(cross,!caster.Observing);
            Vector2 point = caster.Reticle;
            cross.style.left = point.x*size.x/Screen.width - 36;
            cross.style.top = (1-point.y/Screen.height)*size.y - 36;
            cross.MarkDirtyRepaint();
            foreach (var pop in popups)
            {
                if (!pop.target || now-pop.born > .55f)
                {
                    if (pop.label.style.display.value != DisplayStyle.None) Display(pop.label,false);
                    continue;
                }
                float t = (now-pop.born)/.55f;
                var pos = caster.View.WorldToViewportPoint(pop.target.Point+Vector3.up*.93f);
                pop.label.style.left = size.x*pos.x-52;
                pop.label.style.top = size.y*(1-pos.y)-26-36*t;
                pop.label.style.opacity = pos.z > 0 ? 1-Mathf.SmoothStep(0,1,(t-.52f)*2.1f) : 0;
                pop.label.style.scale = new Scale(Vector3.one*(1+.31f*Mathf.Exp(-t*10)));
            }
            var active = belt[book.Slot];
            float reload=displayedSpell.Approved?Mathf.Clamp01(world.Remaining(displayedSpell)/displayedSpell.permit.cooldown):caster.Recovery;
            active.fill.style.width = Length.Percent((1-reload)*100);
            active.box.style.scale = new Scale(Vector3.one*(1-.045f*Mathf.Exp(-(now-switchTime)*18)));
            dashBar.style.width = Length.Percent(100*caster.Motor.DashReady);
            Display(chain,world.ChainLife>0);
            chain.EnableInClassList("recording",controls.Diagnostics);
            chainBar.style.width = Length.Percent(world.ChainLife*100);
            float since=now-switchTime;
            if(controls.Diagnostics||since<2.8f){
                if(slotCard.style.display.value!=DisplayStyle.Flex)Display(slotCard,true);
                slotCard.style.opacity=controls.Diagnostics?1:Mathf.SmoothStep(1,0,(since-2.55f)*4);
            }else if(slotCard.style.display.value!=DisplayStyle.None)Display(slotCard,false);
            if (now < refresh&&(history.style.display.value==DisplayStyle.Flex)==controls.Diagnostics) return;
            refresh = now+.08f;
            if(toolsOpen&&!folded)RefreshSceneTools();
            DrawVitals();
            DrawInventory();
            var vitals=caster.Motor.Vitals;
            bool guideOn=now<guideUntil;
            Display(guide,guideOn&&!CanMap);
            Display(monitor,controls.Diagnostics);
            Display(manual,world.Stored>0 || manualSignal);
            Display(movement,!vitals.Defeated&&(guideOn || caster.Motor.DashReady<1 || !caster.Motor.CanEvade));
            if(controls.Diagnostics){
                if(shownHits!=world.Hits){
                    shownHits=world.Hits;
                    hits.text=shownHits.ToString("D2");
                }
                stats.text=gate&&gate.Exploring?gate.expedition.Stats:gate&&gate.Inside?
                    $"파괴  {gate.Ground.Removed:N0}    연소  {gate.Ground.Burning}    {(book.Experimenting?"실험 슬롯":"내 마법")}" : $"활성  {world.Active} / {world.Limit}";
                if(gate&&gate.Goblins.Count>0){
                    var roster=gate.Goblins;
                    string detail=$"고블린  {roster.Count}무리    주변 생존 {roster.Alive}";
                    int shown=0;
                    foreach(var a in roster.Active){
                        if(a.Health<=0)continue;
                        string state=a.Directed?"조종":a.Watching?"관찰":$"사기 {a.Morale}  {(a.Rallied?"고무·":"")}{a.Label}";
                        detail+=$"\n{a.RoleName}  {a.Health}/{a.MaxHealth}    {state}";
                        if(++shown==5)break;
                    }
                    detail=detail.TrimEnd();
                    stats.text=gate.Exploring||gate.Inside?stats.text+"\n"+detail:detail;
                }
            }
            if(controls.Diagnostics&&gate)
                stats.text+=TargetDetails(caster.View.ScreenPointToRay(caster.Reticle));
            if(controls.Diagnostics&&gate&&gate.Wolves.Alive>0){
                stats.text+=$"\n늑대    주변 생존 {gate.Wolves.Alive}";
                foreach(var wolf in gate.Wolves.Active)
                    if(wolf.Health>0)stats.text+=$"\n늑대  {wolf.Health}/{wolf.MaxHealth}    {(wolf.Directed?"조종":wolf.Watching?"관찰":wolf.Label)}";
            }
            if(shownChain!=world.Chain){
                shownChain=world.Chain;
                chainCount.text=$"{shownChain}   COMBO";
            }
            dashLabel.text = caster.Motor.Diving?"잠수":caster.Motor.Swimming?"수영":caster.Motor.Climbing?"등반":caster.Motor.DashReady<1?"회복 중":!caster.Motor.CanEvade?"기력 부족":caster.Motor.Grounded?"Q  구르기":"Q  대시";
            Display(history,controls.Diagnostics);
            if (controls.Diagnostics) history.text = world.AbilityLog + world.History;
            notice.text = world.AbilityNotice??world.ControlHint??(caster.Motor.Piloting ? "적 조종 중     WASD  이동       F  해제" : gate&&gate.Practicing&&gate.EnemiesAlive==0 ? "승리    R  다시 시작    F1  개발자 도구" :
                world.Limited ? "실행 한도 도달    R  초기화" :
                controls.Paused ? "일시 정지" :
                caster.Motor.Diving&&vitals.Stamina<=0 ? "숨이 부족합니다    Space  상승" :
                caster.Motor.OnWaterbed ? "수중 보행    Space  상승" :
                caster.Motor.Swimming ? "Space  상승     C  잠수" :
                caster.Motor.Climbing ? "C  손 놓기" :
                gate && gate.Hint!=null ? gate.Hint :
                !caster.Motor.Grounded && caster.Motor.LimitedFlight && vitals.Stamina<=0 ? "기력 소진    착지 후 회복" :
                world.Stored > 0 ? $"저장한 마법  {world.Stored}    F  방출" :
                world.Frozen > 0 ? $"시간 정지  {world.Frozen}" :
                book.Testing ? "임시 시험    Tab  편집 계속" :
                Time.timeScale < .99f && Time.timeScale >= .1f && HitPulse == 0 && !life.Fresh ? $"×{Time.timeScale:0.##}    T  시간 조절" :
                "");
            Display(notice,notice.text.Length>0);
        }

        internal static string TargetDetails(Ray ray)
        {
            if(!Physics.Raycast(ray,out var hit,30,1,QueryTriggerInteraction.Ignore)||
                !hit.collider.TryGetComponent<EnemyMotor>(out var selected)||selected.Health<=0)return string.Empty;
            return $"\n조준  {selected.Profile.name}  {selected.Health}/{selected.MaxHealth}    {(selected.Directed?"조종":selected.Decision)}";
        }

        Button perspective;
        void InitSettings()
        {
            var grid = root.Q("settings");
            var keys = Box(grid,"settingsColumn");
            var options = Box(grid,"settingsColumn");
            Text(keys,"조작 키","section");Text(options,"화면과 소리","section");
            void Key(string name,string action)
            {
                var row = Box(keys,"shortcut");
                Text(row,name,"bold"); Text(row,action,"minor");
            }
            Key("WASD  /  Shift","이동  /  달리기");
            Key("Space  /  Q","점프·비행·부상 / 구르기·대시");
            Key("좌클릭 / 우클릭","시전·연사 / 조준");
            Key("V","시점 전환");
            Key("Alt  /  Alt + 휠","자유 관찰  /  3인칭 거리");
            Key("C","앉기·슬라이딩·급강하·잠수");
            Key("휠 · 1 – 5","마법 선택");
            Key("6 – 8  /  E","소지품 선택  /  사용 · 관문 통과");
            Key("F  /  R","수동 발동  /  초기화");
            Key("Tab","능력 공방");
            Key("F1","조작과 설정");
            Key("F3","좌표 · 지역 환경");
            Key("F5","월드 저장");
            Key("M","탐사 지도");
            Key("Esc","게임 메뉴  /  뒤로");

            var rig = controls.CameraRig;
            perspective=Btn(options,"시점  ·  "+rig.ViewLabel,()=>{rig.Cycle();perspective.text="시점  ·  "+rig.ViewLabel;});
            void Adjust(string name,float min,float max,float value,System.Action<float> apply)
            {
                var label = Text(options,$"{name}     {value:P0}","section");
                var slider = new Slider(min,max) { value = value };
                slider.RegisterValueChangedCallback(e => { label.text = $"{name}     {e.newValue:P0}"; apply(e.newValue); });
                options.Add(slider);Gauge(slider);
            }
            void Switch(string name,bool state,System.Action<bool> apply)
            {
                var toggle = new Toggle(name) { value = state };
                toggle.AddToClassList("switch");
                var rail=Box(toggle,"switchTrack");
                rail.pickingMode=PickingMode.Ignore;
                Box(rail,"switchKnob").pickingMode=PickingMode.Ignore;
                toggle.RegisterValueChangedCallback(e => apply(e.newValue));
                options.Add(toggle);
            }
            Adjust("시점 감도",.2f,2.5f,rig.Sensitivity,v=>rig.Sensitivity=v);
            Adjust("화면 반동",0,1.5f,rig.Feedback,v=>rig.Feedback=v);
            Adjust("화면 가장자리 효과",0,1,Ink.Gain,v=>Ink.Gain=v);
            Adjust("효과음",0,1.5f,world.Effects.Gain,v=>world.Effects.Gain=v);
            Switch("저전력  ·  30 FPS / 720p",controls.LowPower,controls.SetLowPower);
            Switch("직격 순간 감속",controls.HitPause,v=>controls.HitPause=v);
            Switch("자유 연습 비행 제한",caster.Motor.LimitPracticeFlight,v=>caster.Motor.LimitPracticeFlight=v);
            Switch("자유 조준",rig.FreeAim,v=>rig.FreeAim=v);
            Text(options,"자유 조준을 켜면 커서가 조준점이 되고 우클릭을 누르는 동안만 시점이 회전합니다.","info");
            InitDeveloperTools(keys);
            Bind("resume",()=>controls.Help(false));
        }

        public void ShowHelp(bool active)
        {
            if(active){
                openTools.SetEnabled(!controls.Editing&&!controls.InMenu);
                perspective.text="시점  ·  "+controls.CameraRig.ViewLabel;
            }
            helpMotion.Set(active);
            Display(hud,!active&&!controls.InMenu&&!controls.Editing&&!controls.Mapping&&!controls.ChoosingWorld&&!controls.DeathOpen);
        }
    }
}
