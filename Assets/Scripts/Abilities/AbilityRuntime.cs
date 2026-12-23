using System;
using System.Collections.Generic;
using UnityEngine;

namespace Boxsand.Magic
{
    public sealed partial class SpellWorld : IAbilityWorld
    {
        readonly List<LuaCast> casts=new(8);
        readonly List<LuaCast> idle=new(4);
        internal void Prepare(LuaCast c)
        {
            if(!c.Reusable(c.recipe))return;
            c.Attach(this);rigs.Warm(c.plans,c.recipe.permit?.modelMask??0);
            if(idle.Count==4)idle.RemoveAt(0);
            idle.Add(c);
        }
        LuaCast Acquire(SpellRecipe s)
        {
            int seed=UnityEngine.Random.Range(1,1000000);
            for(int i=idle.Count-1;i>=0;i--){
                var c=idle[i];if(!c.Reusable(s))continue;
                idle.RemoveAt(i);c.Restart(seed);return c;
            }
            return new LuaCast(s,this,seed);
        }
        readonly Dictionary<string,float> ready=new();
        readonly Collider[] nearby=new Collider[32];
        readonly AbilityShapes shapes=new();
        readonly AbilityRigs rigs=new();
        readonly AbilityParticles motes=new();
        PlayerMotor wizard;
        SpellCaster controller;
        float elapsed,noticeEnd,passiveCheck;
        int commandFrame,commandCount;
        string message,toggle;
        internal string AbilityNotice=>Time.unscaledTime<noticeEnd?message:null;
        internal string AbilityLog
        {
            get{
                var s=book.Current;
                if(!s.Scripted&&casts.Count==0&&motes.Count==0&&motes.ArcCount==0)return "";
                int commands=0,events=0;
                foreach(var c in casts){commands+=c.metrics.commands;events+=c.metrics.events;}
                string text=$"Lua   실행 {casts.Count}   ·   호출 {commands}   ·   사건 {events}\n";
                if(motes.Count>0||motes.ArcCount>0)text+=$"입자 {motes.Count}   ·   궤적 {motes.ArcCount}\n";
                if(s.Approved)text+=$"{s.permit.Summary}   ·   남은 시간 {Remaining(s):0.0}초   ·   평가 {s.permit.score:0.#}\n";
                if(wizard&&wizard.Factor("visibility")==0)text+="은신 중   ·   소음 "+wizard.Factor("noise").ToString("P0")+"\n";
                return text;
            }
        }
        internal float Remaining(SpellRecipe s)=>ready.TryGetValue(s.key,out float time)?Mathf.Max(0,time-Time.time):0;
        internal void Inform(string msg){message=msg;noticeEnd=Time.unscaledTime+1.6f;}
        internal void InitMagic()
        {
            wizard=player.GetComponent<PlayerMotor>();
            controller=FindFirstObjectByType<SpellCaster>();
            wizard.Struck+=ScriptHurt;
        }
        void ScriptHurt(Vector3 point,Vector3 stroke,float power,Vector3 source)=>Notify("on_hurt");
        void OnDestroy()
        {
            if(wizard)wizard.Struck-=ScriptHurt;
            DisposePlacements();shapes.Dispose();rigs.Dispose();motes.Dispose();
        }
        void Abort(LuaCast cast,Exception error)
        {
            cast.Close(error.Message);
            if(toggle==cast.recipe.key)toggle=null;
            Record("Lua   "+error.Message);
            Inform(error.Message.StartsWith("설치")?error.Message:"능력 중단 · F3에서 사유 확인");
        }
        void Notify(string name)
        {
            for(int i=0;i<casts.Count;i++){
                var c=casts[i];
                try{c.Signal(name);}catch(Exception e){Abort(c,e);}
            }
        }
        internal bool CastScript(SpellRecipe recipe,Vector3 at,Vector3 dir,Vector3 aim,float charge,bool auto=false)
        {
            if(!recipe.Approved){if(!auto)Inform("검증 필요 · Tab에서 능력을 확인하세요");return false;}
            if(recipe.mode=="toggle"&&!auto&&toggle==recipe.key){
                toggle=null;foreach(var c in casts)if(c.recipe.key==recipe.key)c.Close();
                Inform("능력 해제");return false;
            }
            if(recipe.mode=="passive"&&!auto){Inform("선택 중 자동 발동");return false;}
            if(Remaining(recipe)>0){if(!auto)Inform("재사용 대기 중");return false;}
            if(casts.Count>=8){Inform("동시 시전 한도");return false;}
            var cost=recipe.permit;
            if(cost.deploys&&placements.Count==Capacity){
                bool full=true;foreach(var p in placements)if(!p.gameObject.activeSelf)full=false;
                if(full){if(!auto)Inform("설치물 한도 4개");return false;}
            }
            if(!wizard.Vitals.Spend(cost.stamina)){
                if(!auto)Inform("기력 부족");
                if(toggle==recipe.key)toggle=null;
                return false;
            }
            ready[recipe.key]=Time.time+cost.cooldown;
            LuaCast cast=null;
            try{
                cast=Acquire(recipe);cast.serialId=++nextOwner;
                casts.Add(cast);if(recipe.mode=="toggle")toggle=recipe.key;
                Record("시전   "+recipe.title);
                CastSound?.Invoke(at);effects.Cast(at,recipe);Signal(Rune.OnCast);
                cast.Begin(at,dir,aim,charge);
                return true;
            }catch(Exception e){
                if(cast!=null)Abort(cast,e);else Inform("Lua 실행 실패");
                return false;
            }
        }
        void ClearMagic()
        {
            foreach(var c in casts)c.Close();
            ClearPlacements();motes.Clear();
            casts.Clear();toggle=null;elapsed=0;message=null;
        }
        void StepMagic(float dt)
        {
            if(!wizard||wizard.Vitals.Defeated){if(casts.Count!=0||placements.Count!=0)ClearMagic();return;}
            var selected=book.Current;
            if(toggle!=selected.key)toggle=null;
            if(selected.Approved&&(selected.mode=="passive"||toggle==selected.key)&&Time.time>=passiveCheck){
                passiveCheck=Time.time+.25f;
                bool running=false;
                foreach(var cast in casts)if(!cast.ended&&cast.recipe==selected)running=true;
                if(!running&&Remaining(selected)<=0){
                    var origin=player.position+Vector3.up*1.3f;
                    CastScript(selected,origin,controller.AimDirection,controller.AbilityAim,1,true);
                }
            }
            UpdatePlacements(dt);rigs.Tick(this,dt);motes.Tick(dt);
            if(casts.Count==0)return;
            shapes.Tick(dt);
            elapsed+=dt;
            while(elapsed>=LuaCast.Step){
                elapsed-=LuaCast.Step;
                for(int i=casts.Count-1;i>=0;i--){
                    var c=casts[i];
                    if((c.recipe.mode is "passive" or "toggle")&&c.recipe!=selected)c.Close();
                    try{if(!c.Done)c.Advance();}catch(Exception e){Abort(c,e);}
                    if(c.Done){
                        c.Close();casts.RemoveAt(i);
                        Prepare(c);
                    }
                }
            }
        }
        internal void ScriptContact(SpellBody b,Vector3 point,bool expired)
        {
            if(b.script==null)return;
            var c=b.script;
            try{c.Hit(b.handle,point,expired,b.node.motion is PathMode.Ricochet or PathMode.Pierce);}catch(Exception e){Abort(c,e);}
        }

        Vector3 IAbilityWorld.Player=>player.position;
        Vector3 IAbilityWorld.Aim=>controller.AbilityAim;
        float IAbilityWorld.State(string name)=>wizard.Factor(name);
        float IAbilityWorld.Health=>wizard.Vitals.Health;
        Vector3? IAbilityWorld.Nearest(Vector3 at,float radius)=>Closest(at,radius)?.Point;
        bool IAbilityWorld.Sense(Vector3 at,float radius,Medium medium,Condition condition,int degrees)=>
            Sense!=null&&Sense(at,radius,new Inscription(Rune.Observe){medium=medium,condition=condition,degrees=degrees},out _);
        SpellBody Owned(LuaCast owner,int id)
        {
            foreach(var b in active)if(!b.dead&&b.script==owner&&b.handle==id)return b;
            return null;
        }
        Vector3? IAbilityWorld.Position(LuaCast owner,int id)=>Owned(owner,id)?.Position??OwnedPlacement(owner,id)?.transform.position??rigs.Position(owner,id)??shapes.Position(owner,id);
        void IAbilityWorld.End(LuaCast owner)
        {
            if(owner.error!=null||owner.recipe.mode is "toggle" or "passive")
                foreach(var p in placements)if(p.serial==owner.serialId)Retire(p);
            shapes.Clear(owner);rigs.Clear(owner);
            EndConditions(owner);
            if(wizard)wizard.EndMagic(owner);
            foreach(var b in active)if(b.script==owner){b.dead=true;b.script=null;}
        }
        void IAbilityWorld.Apply(LuaCast owner,in AbilityCommand c)
        {
            if(commandFrame!=Time.frameCount){commandFrame=Time.frameCount;commandCount=0;}
            commandCount+=c.op is Op.Alter or Op.Build or Op.Matter or Op.Blast or Op.Draw or Op.Flow or Op.Field?6:1;
            if(commandCount>64||!Allow(1))throw new InvalidOperationException("프레임 연산 한도");
            var f=new CastFrame{at=c.at,forward=c.direction,aim=c.at,castId=latestCastId};
            switch(c.op){
                case Op.Affect:case Op.Kick:case Op.Flow:case Op.Field:ContactSystem(owner,c);break;
                case Op.Figure:rigs.Add(this,owner,c);break;
                case Op.Ribbon:case Op.Emit:motes.Burst(transform,c);break;
                case Op.Pose:case Op.Follow:rigs.Change(owner,c);break;
                case Op.Spawn:Place(owner,c);break;
                case Op.Arm:case Op.Harm:case Op.Repair:
                    var p=OwnedPlacement(owner,c.id);if(!p)break;
                    if(c.op==Op.Arm)p.Arm(c);
                    else if(c.op==Op.Harm)p.Damage(c.power);
                    else p.hp=Mathf.Min(p.maxHp,p.hp+c.power);
                    break;
                case Op.State:wizard.SetFactor(owner,c.shape,c.power,c.duration);break;
                case Op.Lift:case Op.Strike:
                    foreach(var t in TrainingTarget.All){
                        if(t.Defeated||Vector3.Distance(c.at,t.Point)>c.radius+.35f)continue;
                        if(c.op==Op.Strike)Strike(t,true,c.aspect,t.Point,t.Point-c.at);
                        else if(t.TryGetComponent<ILaunchReaction>(out var lift))lift.Launch(c.power);
                        else if(t.TryGetComponent<GoblinDuel>(out var goblin))goblin.MagicInfluence(c.at,c.power,0);
                    }
                    break;
                case Op.Bolt:
                    var spec=c.Spec(Rune.Bolt);
                    var b=Launch(owner.recipe,spec,f);
                    if(!b)throw new InvalidOperationException("투사체 한도");
                    b.script=owner;b.handle=c.id;
                    Sounds.Play(SoundEvent.Bolt,c.at,spec,b);break;
                case Op.Build:case Op.Blast:case Op.Warp:case Op.Beam:case Op.Matter:case Op.Alter:
                    var kind=c.op switch{Op.Build=>Rune.Build,Op.Blast=>Rune.Blast,Op.Warp=>Rune.Warp,
                        Op.Beam=>Rune.Beam,Op.Matter=>Rune.Matter,_=>Rune.Alter};
                    if(c.op==Op.Alter){
                        Contact?.Invoke(c.at,c.direction,c.Spec(kind));
                    }else Execute(owner.recipe,c.Spec(kind),f);
                    break;
                case Op.Heal:wizard.Vitals.Heal(c.power);break;
                case Op.Guard:wizard.Ward(owner,c.power,c.duration);break;
                case Op.Dash:wizard.MagicPush(c.direction*c.power);break;
                case Op.Buff:wizard.Recover(owner,c.power,c.duration);break;
                case Op.Pop:effects.Pop(c.at,c.aspect,c.radius,false);break;
                case Op.Line:effects.Line(c.at,c.direction,c.aspect,c.radius);break;
                case Op.Sound:Sounds.Play(SoundEvent.Hit,c.at,c.Spec(Rune.Bolt));break;
                case Op.Shape:shapes.Add(owner,c,transform);break;
                case Op.Impulse:case Op.Physics:case Op.Rotate:case Op.Shade:
                case Op.Resize:case Op.Remove:case Op.Move:case Op.Velocity:
                    if(c.op==Op.Remove&&OwnedPlacement(owner,c.id) is Construct placed){placed.Damage(placed.hp);break;}
                    if(rigs.Change(owner,c))break;
                    var body=Owned(owner,c.id);
                    if(!body){shapes.Change(owner,c);break;}
                    if(c.op==Op.Physics)body.physicsSpec=c;
                    if(c.op==Op.Impulse){
                        var v=Vector3.ClampMagnitude(body.speed*body.direction+c.direction/(body.physicsSpec.power>0?body.physicsSpec.power:1),65);
                        body.speed=v.magnitude;body.direction=v.normalized;
                    }
                    if(c.op==Op.Remove){body.dead=true;owner.Forget(c.id);}
                    if(c.op==Op.Move)body.transform.position=c.at;
                    if(c.op==Op.Velocity){body.direction=c.direction.normalized;body.speed=c.direction.magnitude;}
                    break;
                default:Area(c);break;
            }
        }
        void Area(in AbilityCommand c)
        {
            float power=c.op==Op.Draw?-c.power:c.power;
            bool slow=c.op is Op.Time or Op.Stop;
            foreach(var b in active){
                if(b.dead||b.Field||(b.Position-c.at).sqrMagnitude>c.radius*c.radius)continue;
                if(slow){b.rate=c.power;b.rateLeft=c.duration;}
                else if(c.op==Op.Reflect)b.direction=-b.direction;
                else {
                    var v=Vector3.ClampMagnitude(b.direction*b.speed+(b.Position-c.at).normalized*power/(b.physicsSpec.power>0?b.physicsSpec.power:1),65);
                    b.direction=v.normalized;b.speed=v.magnitude;
                }
            }
            foreach(var target in TrainingTarget.All){
                if(!target.Mobile||Vector3.Distance(c.at,target.Point)>c.radius)continue;
                var enemy=target.GetComponent<GoblinDuel>();
                if(enemy&&c.op!=Op.Reflect)enemy.MagicInfluence(c.at,power,slow?c.duration:0);
            }
            if(c.op is not (Op.Draw or Op.Force))return;
            int n=Physics.OverlapSphereNonAlloc(c.at,c.radius,nearby,~0,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++){
                var rb=nearby[i].attachedRigidbody;
                if(rb&&!rb.isKinematic)rb.AddForce((rb.worldCenterOfMass-c.at).normalized*power,ForceMode.Impulse);
            }
            if(c.op==Op.Draw){
                var spec=c.Spec(Rune.Alter);spec.process=Process.Pull;
                Contact?.Invoke(c.at,Vector3.down,spec);
            }
        }
    }
}
