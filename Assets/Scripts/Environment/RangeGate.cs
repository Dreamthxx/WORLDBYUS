using Boxsand.Magic;
using UnityEngine;
using UnityEngine.InputSystem;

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
        internal GoblinRoster Goblins=>Exploring?expedition.goblins:practice;
        internal bool Practicing=>!Exploring&&practice.Count>0;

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
            if(observe){practice.ObserveNearest(out _);practice.RestartPractice();}
        }
#endif
        int dismissedFrame=-1;
        internal void Dismiss()
        {
            if(practice==null||practice.Count==0)return;
            dismissedFrame=Time.frameCount;
            practice.Clear();
            caster.Motor.Dueling=false;
            caster.Motor.ResetPractice();
            world.Effects.ClearImpacts();
            Report("고블린 연습 종료");
        }
        // OrbitCamera updates rotation in Update and its boom in LateUpdate.
        // Sample both together, using exactly the same reticle as spell casting.
        bool summon,watch,mixed,leaders;
        void GoblinKey(Keyboard keyboard)
        {
            leaders=keyboard.f4Key.wasPressedThisFrame;
            if(leaders&&(keyboard.altKey.isPressed||keyboard.ctrlKey.isPressed))return;
            if(keyboard.ctrlKey.isPressed){
                if(!Exploring)Dismiss();
                return;
            }
            summon=true;watch=keyboard.shiftKey.isPressed;mixed=!keyboard.altKey.isPressed;
        }
        void LateUpdate()
        {
            if(summon){
                summon=false;
                if(!caster.Motor.Suspended&&!caster.Motor.Vitals.Defeated&&dismissedFrame!=Time.frameCount)
                    Summon();
            }
            if(!Exploring)practice.CleanPractice();
            Goblins.Reveal();
        }
        void Summon()
        {
            string message=!leaders&&watch&&Goblins.ObserveNearest(out bool observing)
                ?(observing?"순찰 관찰    Shift + F6  전투":"고블린 전투 전환")
                :Goblins.Summon(caster.ReticleRay(),watch,mixed,leaders);
            if(Exploring)expedition.Notice(message);
            else Report(message);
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

        string ToggleExperiments()
        {
            caster.Cancel();
            book.Experiment(!book.Experimenting);
            return book.Experimenting ? "1  물     2  번개     3  냉기     4  석벽     5  화염" : "내 마법으로 복귀";
        }

        void Report(string value)
        {
            status=value;
            announcement=Time.time+1.55f;
        }

        void OnContact(Vector3 at,Vector3 forward,Inscription node)
        {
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
            practice=new GoblinRoster(caster,world,orbit,goblin);
            terrain.BindAudio(world.Effects,caster.Motor.transform,orbit.transform);
        }

        void OnEnable()
        {
            world.sampleAt=at=>Exploring?expedition.matter.SampleAt(at):Inside?terrain.Surface.SampleAt(at):null;
            world.Sense=Sense;
            world.Contact+=OnContact;
            world.Exploded+=OnExplosion;
            world.Cleared+=Restore;
        }
        void OnDisable()
        {
            Dismiss();
            world.sampleAt=null;world.Sense=null;
            world.Contact-=OnContact;
            world.Exploded-=OnExplosion;
            world.Cleared-=Restore;
        }
        bool Sense(Vector3 at,float radius,Inscription n,out Vector3 point)
        {
            if(Exploring)return expedition.matter.Sense(at,radius,n,out point);
            point=at;
            return Inside && terrain.Surface.Sense(at,radius,n,out point);
        }
        void OnExplosion(Vector3 at,float radius,Aspect aspect)
        {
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
            practice.RestartPractice();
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

        void Update()
        {
            if(caster.Motor.Suspended || caster.Motor.Vitals.Defeated || Time.deltaTime<=0||dismissedFrame==Time.frameCount)return;
            if(Keyboard.current is { } keys&&(keys.f6Key.wasPressedThisFrame||keys.f4Key.wasPressedThisFrame))GoblinKey(keys);
            if(Exploring){
                if(Keyboard.current?.gKey.wasPressedThisFrame==true)expedition.Notice(ToggleExperiments());
                Hint=expedition.Status;return;
            }
            Vector3 p=transform.InverseTransformPoint(caster.Motor.transform.position);
            if(Mathf.Abs(p.x)<1.98f && Mathf.Abs(p.z)<.82f && p.y<3.85f)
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
                status=enter ? "월드 상호작용 연습장    G  실험용 슬롯    B  수조    R  복원" : "표적 연습장";
                Hint=null;
                return;
            }
            var motor=caster.Motor;
            if(Inside)
            {
                if(Keyboard.current?.bKey.wasPressedThisFrame==true)
                {
                    if(terrain.FillTank(motor.transform.position))
                    {
                        book.Experiment(true);
                        book.Slot=4;
                        Report("수조  17,248 L    벽 하단을 조준해 폭파하세요");
                    }
                    else Report("R로 복원 후 시작 지점에서 B를 누르세요");
                }
                if(Keyboard.current?.gKey.wasPressedThisFrame==true)Report(ToggleExperiments());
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
            Hint=Mathf.Abs(p.x)<4.8f && Mathf.Abs(p.z)<5 ?
                (Inside ? "관문 통과   /   표적 연습장으로 복귀" : "관문 통과   /   월드 상호작용 연습장") :
                motor.Shocked ? "감전   ·   이동 둔화 / 대시 불가" :
                motor.OnIce ? "빙판   ·   미끄러짐" : Time.time<announcement ? status : null;
        }
    }
}
