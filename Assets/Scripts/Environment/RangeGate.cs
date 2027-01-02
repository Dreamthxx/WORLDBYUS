using System.Collections.Generic;
using Boxsand.Magic;
using UnityEngine;

namespace Boxsand.Environment
{
    // Both sectors reuse the camera, spell book, and exterior. Only one play area is live.
    [DefaultExecutionOrder(-8)]
    public sealed class RangeGate : MonoBehaviour
    {
        [SerializeField] GameObject deck,targets;
        [SerializeField] TextMesh sign;
        [SerializeField] VoxelTerrain terrain;
        [SerializeField] SpellCaster caster;
        [SerializeField] SpellWorld world;
        [SerializeField] OrbitCamera orbit;
        [SerializeField] Renderer veil;
        [SerializeField] SpellBook book;
        float announcement,nextShock;
        int nextReaction=-1;
        int allowance;
        string status;

        internal Frontier.Expedition expedition;
        [SerializeField] GoblinStats goblin=new();
        GoblinRoster practice;
        WolfRoster den;
        GrazerRoster meadow;
        internal GrazerRoster Grazers=>Exploring?expedition.grazers:meadow;
        readonly List<(EntityMotor actor,float distanceSq)> nearby=new(20);
        internal WolfRoster Wolves=>Exploring?expedition.wolves:den;
        internal int EnemiesAlive=>Goblins.Alive+Wolves.Alive+Grazers.Alive;
        internal GoblinRoster Goblins=>Exploring?expedition.goblins:practice;
        internal bool Practicing=>!Exploring&&(practice.Count>0||den.Count>0||meadow.Count>0);

#if UNITY_EDITOR
        // The motion regression uses one actor and a fixed starting mark.
        internal GoblinAgent Opponent=>practice.Active.Count>0?practice.Active[0]:null;
        internal void ToggleDuel(bool observe=false)
        {
            if(Opponent&&!observe){Dismiss();return;}
            if(!Opponent){
                var mark=new Vector3(0,.035f,1.2f);
                if(Vector3.ProjectOnPlane(mark-caster.Motor.transform.position,Vector3.up).sqrMagnitude<12)mark.z=-4.4f;
                practice.Solo(mark);
            }
            if(observe){
                if(Opponent.Health>0)Opponent.TogglePatrol();
                practice.RestartPractice();
            }
        }
#endif
        int dismissedFrame=-1;
        internal void Dismiss()
        {
            if(practice==null||practice.Count==0&&den.Count==0&&meadow.Count==0)return;
            dismissedFrame=Time.frameCount;
            practice.Clear();den.Clear();meadow.Clear();
            caster.Motor.Dueling=false;
            caster.Motor.ResetPractice();
            world.Effects.ClearImpacts();
            Report("무리 연습 종료");
        }
        void LateUpdate()
        {
            if(!Exploring){practice.CleanPractice();den.CleanPractice();meadow.CleanPractice();}
            Goblins.Reveal();
        }
        internal void Summon(Ray aim,bool watch,bool mixed=true,bool leaders=false)
        {
            if(CanSummon(leaders?5:3))Notify(Goblins.Summon(aim,watch,mixed,leaders));
        }
        // R restores the dead, so reserve room for the entire practice roster.
        bool CanSummon(int size)
        {
            if(Kitchen!=null)return false;
            if(Exploring||practice.Reserved+den.Count*3+meadow.Count*2+size<=18)return true;
            Notify("연습장은 최대 18마리까지 소환할 수 있습니다");
            return false;
        }
        internal void SummonWolves(Ray aim,bool watch)
        {
            if(CanSummon(3))Notify(Wolves.Summon(aim,watch));
        }
        internal void SummonGrazers(Ray aim,bool rabbit,bool watch)
        {
            if(CanSummon(2))Notify(Grazers.Summon(aim,rabbit,watch));
        }
        internal void TogglePatrol()
        {
            var player=caster.Motor;
            player.Neighbors.Query(player.transform.position,30,nearby,player);
            EnemyMotor nearest=null;
            float best=30*30;
            foreach(var (actor,d) in nearby){
                // Preserve goblin priority on ties and the wolf's strict distance limit.
                if(actor is not EnemyMotor candidate||d>best)continue;
                if(d==best&&candidate is not GoblinAgent)continue;
                nearest=candidate;best=d;
            }
            nearby.Clear();
            if(!nearest){Notify("주변에 살아 있는 무리가 없습니다");return;}
            bool observing=nearest.TogglePatrol();
            Notify(observing?"가까운 무리 관찰 시작":nearest is HerbivoreAgent?"가까운 무리 경계 재개":"가까운 무리 전투 전환");
        }
        void Notify(string message)
        {
            if(Exploring)expedition.Notice(message);
            else Report(message);
        }
        internal void FillTank()
        {
            if(!Inside||Exploring)return;
            if(!terrain.FillTank(caster.Motor.transform.position)){
                Report("R로 복원한 후 시작 지점에서 수조를 채우세요");
                return;
            }
            book.Experiment(true);
            book.Slot=4;
            Report("수조  17,248 L    벽 하단을 조준해 폭파하세요");
        }
        internal GiantKitchen Kitchen {get;private set;}
        bool kitchenInside,changingKitchen;
        Vector3 kitchenReturn;
        Quaternion kitchenFacing;
        internal void KitchenKey()
        {
            var player=caster.Motor;
            if(Exploring||player.Suspended||player.Vitals.Defeated)return;
            caster.Cancel();
            Dismiss();
            changingKitchen=true;
            try{world.Clear();}finally{changingKitchen=false;}
            book.Experiment(false);
            Hint=null;
            if(Kitchen==null){
                kitchenInside=Inside;
                kitchenReturn=player.transform.position;
                kitchenFacing=player.transform.rotation;
                terrain.gameObject.SetActive(false);
                deck.SetActive(false);targets.SetActive(false);
                orbit.KitchenView(true);
                Kitchen=new GiantKitchen(player,orbit,world.Effects);
                Report("거인의 주방    ·    F8  복귀    R  처음부터");
            }else{
                Kitchen.Close();
                Kitchen=null;
                terrain.gameObject.SetActive(kitchenInside);
                deck.SetActive(!kitchenInside);targets.SetActive(!kitchenInside);
                if(kitchenInside)terrain.Surface.Actor=player.transform;
                player.Relocate(kitchenReturn);
                player.transform.rotation=kitchenFacing;
                orbit.KitchenView(false);
                Report("연습장으로 복귀");
            }
        }

        bool returningInside;
        public bool Exploring=>expedition && expedition.Active;
#if UNITY_EDITOR
        internal void ToggleWild(string path)
        {
            if(Exploring)LeaveWorld();
            else EnterWorld(Frontier.WorldSlot.Legacy(path,Frontier.MeadowBasin.Seed));
        }
#endif
        internal void LeaveWorld()
        {
            caster.Cancel();book.Experiment(false);
            world.Clear();expedition.End();
            targets.SetActive(!returningInside);
            terrain.gameObject.SetActive(returningInside);
            if(returningInside)terrain.Surface.Actor=caster.Motor.transform;
            Hint=null;Report("연습장으로 복귀");
        }
        internal void EnterWorld(Frontier.WorldSlot slot)
        {
            caster.Cancel();book.Experiment(false);
            Dismiss();
            returningInside=Inside;
            terrain.gameObject.SetActive(false);targets.SetActive(false);world.Clear();
            if(!expedition)expedition=new GameObject("Caverns").AddComponent<Frontier.Expedition>();
            expedition.gameObject.SetActive(true);
            try{
                expedition.Begin(caster,world,orbit,slot,terrain.GetComponentInChildren<SurfaceFire>(true),goblin);
            }catch{
                expedition.AbortLoad();
                targets.SetActive(!returningInside);
                terrain.gameObject.SetActive(returningInside);
                throw;
            }
        }

        internal void ToggleExperiments()
        {
            caster.Cancel();
            book.Experiment(!book.Experimenting);
            Notify(book.Experimenting ? "1  물     2  번개     3  냉기     4  석벽     5  화염" : "내 마법으로 복귀");
        }

        void Report(string value)
        {
            status=value;
            announcement=Time.time+1.55f;
        }

        readonly List<(EntityMotor actor,float distanceSq)> witnesses=new(20);
        internal void Signal(Vector3 at,float range,bool fire=false)
        {
            var hero=caster.Motor;
            // Hearing modifiers reach 2x. The grid records feet, not ear height.
            float radius=fire?range:range*2+2;
            hero.Neighbors.Query(at,Mathf.Min(ActiveIndex<EntityMotor>.MaxRadius,radius),witnesses,hero);
            foreach(var (actor,_) in witnesses)if(actor is EnemyMotor enemy){
                if(fire)enemy.SeeFire(at);
                else enemy.Hear(at,range);
            }
            witnesses.Clear();
        }
        void HearCast(Vector3 at)=>Signal(at,13);
        void HearDash()=>Signal(caster.Motor.transform.position,9*caster.Motor.Factor("noise"));
        void OnContact(Vector3 at,Vector3 forward,Inscription node)
        {
            if(node.aspect==Aspect.Fire)Signal(at,4+(node.rune==Rune.Blast?node.Radius:0),true);
            if(Exploring){expedition.matter.Contact(at,forward,node);return;}
            bool create=node.rune is Rune.Flood or Rune.Build or Rune.Matter or Rune.Alter;
            if(!Inside)
            {
                if(create)Report("관문 너머 02 구역에서 사용할 수 있습니다");
                return;
            }
            if(nextReaction!=Time.frameCount){nextReaction=Time.frameCount;allowance=10;}
            if(allowance<=0)return;
            bool area=node.rune is Rune.Field or Rune.Blast;
            float r=area ? Mathf.Min(node.Radius,4) : Mathf.Clamp(node.Radius*7,.95f,3);
            var pools=terrain.Surface;
            if(node.rune==Rune.Matter)
            {
                allowance-=3;
                if(!pools.Generate(node,at,forward))Report("생성 공간을 확보하세요");
                return;
            }
            if(node.rune==Rune.Alter)
            {
                allowance-=3;
                pools.Alter(node,at,forward);
                if(node.process is Process.Absorb or Process.Release)
                    Report($"저장량   {pools.StoredUnits(node.medium)*8f/255:0.#} L");
                return;
            }
            if(create || node.aspect==Aspect.Water)
            {
                allowance-=3;
                if(node.rune==Rune.Build && node.origin==Origin.Player)
                {
                    var dir=Vector3.ProjectOnPlane(forward,Vector3.up).normalized;
                    at=caster.Motor.transform.position+dir*(node.radius+1.2f);
                }
                if(!create)
                {
                    pools.SplashAt(at,forward,r);
                    return;
                }
                if(node.rune==Rune.Flood)
                {
                    if(!pools.WaterOrb(at,forward,node.FloodLitres))Report("물구슬을 만들 공간이 부족합니다");
                    return;
                }
                if(node.rune==Rune.Build)
                {
                    Vector3 point=terrain.GroundPoint(at,forward);
                    bool placed=terrain.Construct(node,point,forward,caster.Motor.transform.position);
                    if(placed)terrain.Sound.HitAt(Reaction.Raise,point,.9f);
                    Report(placed?"구조물 생성":"빈 지면을 조준하세요");
                }
                return;
            }
            switch(node.aspect)
            {
                case Aspect.Wind:
                    allowance--;
                    pools.Wind(at,r,forward);
                    break;
                case Aspect.Storm:
                    allowance-=2;
                    int cells=pools.Electrify(at,area ? r : .18f);
                    if(cells>0)Report($"전류 확산   {cells}칸   ·   3초");
                    break;
                case Aspect.Frost:
                    allowance-=2;
                    pools.Chill(at,r,node.Temperature);
                    Report(node.Temperature>pools.Threshold ? $"냉기 {node.Temperature}°C   ·   결빙 기준 {pools.Threshold}°C 이하" :
                        $"결빙   {node.Temperature}°C");
                    break;
                case Aspect.Fire:
                    allowance--;
                    terrain.ApplyFire(at,node.rune==Rune.Blast?r*.64f:r);
                    break;
            }
        }
        public bool Inside => terrain.gameObject.activeSelf;
        public VoxelTerrain Ground => terrain;
        public string Hint { get; private set; }

        void Start()
        {
            caster.Motor.Dashed+=HearDash;
            practice=new GoblinRoster(caster,world,orbit,goblin);
            den=new WolfRoster(caster.Motor,world);
            meadow=new GrazerRoster(caster.Motor,world);
            caster.Motor.Gate=this;
            terrain.BindAudio(world.Effects,caster.Motor.transform,orbit.transform);
        }

        void OnEnable()
        {
            world.sampleAt=at=>Exploring?expedition.matter.SampleAt(at):Inside?terrain.Surface.SampleAt(at):null;
            world.Sense=Sense;
            world.Contact+=OnContact;
            world.CastSound+=HearCast;
            if(practice!=null)caster.Motor.Dashed+=HearDash;
            world.Exploded+=OnExplosion;
            world.Cleared+=Restore;
        }
        void OnDisable()
        {
            Dismiss();
            world.sampleAt=null;world.Sense=null;
            world.Contact-=OnContact;
            world.CastSound-=HearCast;
            if(caster.Motor)caster.Motor.Dashed-=HearDash;
            world.Exploded-=OnExplosion;
            world.Cleared-=Restore;
        }
        bool Sense(Vector3 at,float radius,Inscription n,out Vector3 point)
        {
            if(Exploring)return expedition.matter.Sense(at,radius,n,out point);
            point=at;
            return Inside && terrain.Surface.Sense(at,radius,n,out point);
        }
        internal float WaterDepth(Vector3 foot)=>Exploring?expedition.matter.WaterDepth(foot):
            Inside?terrain.Surface.WaterDepth(foot):0;
        internal void WaterStep(Vector3 at){if(Exploring)expedition.matter.StepInWater(at);}
        void OnExplosion(Vector3 at,float radius,Aspect aspect)
        {
            Signal(at,15+radius);
            caster.Motor.Blast(at,radius);
            if(Exploring){
                expedition.matter.Blast(at,radius,aspect);
                if((caster.Motor.transform.position-at).sqrMagnitude<225)orbit.Impact(.45f);
                return;
            }
            if(!Inside)return;
            int old=terrain.Removed;
            terrain.Explode(at,radius,aspect);
            if(old!=terrain.Removed)orbit.Impact(Mathf.Clamp(radius*.35f,.3f,1.1f));
        }

        void Restore()
        {
            if(Exploring)return;
            caster.Motor.ResetPractice();
            if(changingKitchen)return;
            if(Kitchen!=null){Kitchen.Restart();return;}
            practice.RestartPractice();den.RestartPractice();meadow.RestartPractice();
            if(!Inside)return;
            terrain.ResetGround();
            announcement=nextShock=0;
            Spawn();
        }

        void Spawn()
        {
            caster.Motor.Relocate(new Vector3(0,.06f,-5.47f));
            orbit.ResetView();
        }

        bool interact;
        internal void Interact()=>interact=true;
        static bool InReach(Vector3 p)=>Mathf.Abs(p.x)<1.98f&&Mathf.Abs(p.z)<2.5f&&p.y<3.85f;

        void Update()
        {
            bool use=interact;
            interact=false;
            if(caster.Motor.Suspended || caster.Motor.Vitals.Defeated || Time.deltaTime<=0||dismissedFrame==Time.frameCount)return;
            if(Exploring){Hint=expedition.Status;return;}
            if(Kitchen!=null){
                Kitchen.Tick(Time.deltaTime);
                Hint=Time.time<announcement?status:null;
                return;
            }
            Vector3 p=transform.InverseTransformPoint(caster.Motor.transform.position);
            if(InReach(p)&&(Mathf.Abs(p.z)<.82f||use))
            {
                Dismiss();
                bool enter=!Inside;
                caster.Cancel();
                world.Clear();
                book.Experiment(false);
                deck.SetActive(!enter);
                targets.SetActive(!enter);
                terrain.gameObject.SetActive(enter);
                sign.text=enter ? "S E C T O R     /     0 2" : "S E C T O R     /     0 1";
                var tint=new MaterialPropertyBlock();
                tint.SetFloat("_Return",enter?1:0);
                veil.SetPropertyBlock(tint);
                if(enter){terrain.Surface.Actor=caster.Motor.transform;Spawn();}
                announcement=Time.time+4;
                status=enter ? "월드 상호작용 연습장    F1  개발자 도구    R  복원" : "표적 연습장";
                Hint=null;
                return;
            }
            var motor=caster.Motor;
            if(Inside)
            {
                terrain.Surface.Footing(motor.transform.position,out bool ice,out bool shock);
                if(terrain.TouchesFire(motor.transform.position))motor.TouchFire();
                motor.OnIce=ice;
                motor.Shocked=shock;
                if(shock && Time.time>=nextShock)
                {
                    nextShock=Time.time+.36f;
                    terrain.Sound.HitAt(Reaction.Flick,motor.transform.position,.8f);
                    world.Effects.Pop(motor.transform.position+Vector3.up*.16f,Aspect.Storm,.7f,false);
                    orbit.Impact(.36f);
                }
            }
            Hint=InReach(p)?"E   관문 통과":Mathf.Abs(p.x)<4.8f && Mathf.Abs(p.z)<5 ?
                (Inside ? "관문 통과   /   표적 연습장으로 복귀" : "관문 통과   /   월드 상호작용 연습장") :
                motor.Shocked ? "감전   ·   이동 둔화 / 회피 불가" :
                motor.OnIce ? "빙판   ·   미끄러짐" : Time.time<announcement ? status : null;
        }
    }
}
