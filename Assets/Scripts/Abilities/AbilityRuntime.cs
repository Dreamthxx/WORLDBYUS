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
        HumanMotor wizard;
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
            wizard=player.GetComponent<HumanMotor>();
            controller=FindFirstObjectByType<SpellCaster>();
            wizard.Struck+=ScriptHurt;
        }
        void ScriptHurt(Vector3 point,Vector3 stroke,float power,Vector3 source)=>Notify("on_hurt");
        void OnDestroy()
        {
            ReleaseActions(null);
            if(wizard)wizard.Struck-=ScriptHurt;
            DisposePlacements();shapes.Dispose();rigs.Dispose();motes.Dispose();trails.Dispose();
        }
        void Abort(LuaCast cast,Exception error)
        {
            cast.Close(error.Message);
            if(toggle==cast.recipe.key)toggle=null;
            Record($"Lua   {cast.recipe.title}   {cast.age:0.00}초   {error.Message}");
            int reason=error.Message.IndexOf("설치",StringComparison.Ordinal);
            if(reason<0)reason=error.Message.IndexOf("지형을 바꿀",StringComparison.Ordinal);
            if(reason<0)reason=error.Message.IndexOf("이동할 공간",StringComparison.Ordinal);
            Inform(reason>=0?error.Message.Substring(reason):"능력 중단 · F1 개발자 도구에서 사유 확인");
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
            if(cost.deploys&&placements.Count==PlacementLimit){
                bool full=true;foreach(var p in placements)if(!p.gameObject.activeSelf)full=false;
                if(full){if(!auto)Inform($"설치물 한도 {PlacementLimit}개");return false;}
            }
            if(wizard.Vitals.Defeated||wizard.Vitals.Stamina<cost.stamina){
                if(!auto)Inform("기력 부족");
                if(toggle==recipe.key)toggle=null;
                return false;
            }
            LuaCast cast=null;
            try{
                cast=Acquire(recipe);cast.serialId=++nextOwner;
                starting=cast;committed=invalidTarget=false;manualStart=!auto;
                try{
                    cast.Begin(at,dir,aim,charge);
                    if(invalidTarget||!committed&&!auto&&cast.NoTargetAction){
                        cast.Close();Prepare(cast);
                        Inform(cast.CheckedTerrain?"조건에 맞는 지형이나 빈 공간을 찾지 못했습니다":"대상을 찾을 수 없습니다");
                        return false;
                    }
                    CommitStart(cast);
                }finally{starting=null;opening.Clear();}
                if(!auto&&!cost.presentation.OnPull&&!cast.metrics.Ran(Op.CastMotion))wizard.PlaySuggested(cast,cost.presentation);
                Publish(recipe,cast.eventId,cast.eventSlot,at,dir,charge,cast);
                foreach(var item in initialEffects)Publish(recipe,cast.eventId,cast.eventSlot,item.at,item.direction,charge,cast,item);
                initialEffects.Clear();
                return true;
            }catch(Exception e){
                initialEffects.Clear();
                if(cast!=null)Abort(cast,e);else Inform("Lua 실행 실패");
                return false;
            }
        }
        internal void FollowHands(IRigJoints hands,in MotionFrame pose,Vector3 forward){
            if(wizard&&hands!=null)rigs.FollowHands(wizard,hands,pose,forward);
        }
        void ClearMagic()
        {
            foreach(var c in casts)c.Close();
            if(wizard)wizard.ClearCastPose();
            ClearPlacements();motes.Clear();
            casts.Clear();toggle=null;elapsed=0;message=null;
        }
        void StepMagic(float dt)
        {
            if(!wizard||wizard.Vitals.Defeated){if(casts.Count!=0||placements.Count!=0)ClearMagic();return;}
            var selected=book.Current;
            if(toggle!=selected.key)toggle=null;
            if(!wizard.Piloting&&!PrimaryCaptured&&selected.Approved&&(selected.mode=="passive"||toggle==selected.key)&&Time.time>=passiveCheck){
                passiveCheck=Time.time+.25f;
                bool running=false;
                foreach(var cast in casts)if(!cast.ended&&cast.recipe==selected)running=true;
                if(!running&&Remaining(selected)<=0){
                    var origin=controller.Muzzle;
                    CastScript(selected,origin,(controller.AbilityAim-origin).normalized,controller.AbilityAim,1,true);
                }
            }
            UpdatePlacements(dt);SyncBindings();rigs.Tick(this,dt);StepActions();motes.Tick(dt);
            foreach(var p in placements)if(p.Alive&&p.form=="decoy"){
                bool visible=!rigs.Replaces(p);
                if(visible!=p.hull.enabled)p.hull.enabled=visible;
            }
            if(casts.Count==0)return;
            SamplePrimary();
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
                pressed=false;
            }
        }
        internal void ScriptContact(SpellBody b,Vector3 point,bool expired,Collider collider=null,Vector3 normal=default)
        {
            if(b.script==null)return;
            var c=b.script;
            try{
                string kind=null;
                int target=collider?Identify(c,collider,out kind):0;
                c.Hit(b.handle,point,expired,b.node.motion is PathMode.Ricochet or PathMode.Pierce,target,kind,normal);
            }catch(Exception e){Abort(c,e);}
        }

        Vector3 IAbilityWorld.Player=>player.position;
        Vector3 IAbilityWorld.Aim=>controller.AbilityAim;
        Vector3 IAbilityWorld.Muzzle=>controller.Muzzle;
        Vector3? IAbilityWorld.ModelMuzzle(LuaCast owner,int id)=>rigs.ModelMuzzle(owner,id);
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
            if(owner==pendingPull)pendingPull=null;
            wizard?.EndCastPose(owner);
            if(beamOwner==owner)StopBeam();
            effects?.EndVolumes(owner);
            ReleaseBindings(owner);
            if(owner.error!=null||owner.recipe.mode is "toggle" or "passive")
                foreach(var p in placements)if(p.serial==owner.serialId)Retire(p);
            shapes.Clear(owner);rigs.Clear(owner);
            EndConditions(owner);ReleaseActions(owner);
            if(wizard)wizard.EndMagic(owner);
            foreach(var b in active)if(b.script==owner){b.dead=true;b.script=null;}
        }
        ITerrainCells IAbilityWorld.Ground=>wizard&&wizard.Gate?wizard.Gate.TerrainCells:null;
        internal bool CanArrive(Vector3 at){
            if(!wizard||wizard.Linked||wizard.Piloting||wizard.MoveCaptured||wizard.Vitals.Defeated)return false;
            if(!Exploring&&(at.x*at.x+at.z*at.z>12.5f*12.5f||at.y< -2||at.y>32))return false;
            var grid=((IAbilityWorld)this).Ground;
            if(grid!=null&&!grid.Empty(at,new Vector3(.84f,1.9f,.84f)))return false;
            return wizard.EmptyAt(at);
        }
        internal void Arrive(Vector3 at){
            float distance=Vector3.Distance(at,player.position);
            var controller=player.GetComponent<CharacterController>();
            controller.enabled=false;
            player.position=at;
            wizard.Moved();
            controller.enabled=true;
            wizard.SetMotion(Vector3.zero);
            if(Exploring)wizard.Gate.expedition.Arrived();
            Physics.SyncTransforms();
            Warped?.Invoke(distance);
        }
        internal Func<Vector3,Vector3,Inscription,bool> tryBuild;
        LuaCast starting,pendingPull;
        // Queries can return early from on_cast. Defer the cost and the visual prelude until
        // the first real action. Never replay Lua or undo a launched projectile on a miss.
        readonly List<AbilityCommand> opening=new(4);
        bool committed,manualStart,invalidTarget;
        void CommitStart(LuaCast cast){
            if(committed)return;
            var recipe=cast.recipe;
            var cost=recipe.permit;
            if(!wizard.Vitals.Spend(cost.stamina))throw new InvalidOperationException("기력 부족");
            if(manualStart)message=null;
            committed=true;
            ready[recipe.key]=Time.time+cost.cooldown;
            // An old channel can leave a fractional tick behind when it closes.
            // A new cast after idle must not inherit that time.
            if(casts.Count==0)elapsed=0;
            casts.Add(cast);if(recipe.mode=="toggle")toggle=recipe.key;
            Record("시전   "+recipe.title);
            CastSound?.Invoke(cast.origin);effects.Cast(cast.origin,recipe,cast.Appearance);Signal(Rune.OnCast);
            cast.eventId=++noticeSerial;cast.eventSlot=EquippedSlot(recipe);
            if(manualStart)pendingPull=cost.presentation.OnPull?cast:null;
            foreach(var cue in opening)ApplyCommand(cast,cue);
        }
        readonly List<AbilityCommand> initialEffects=new(12);
        void IAbilityWorld.Apply(LuaCast owner,in AbilityCommand c)
        {
            if(owner==starting&&!committed){
                if(invalidTarget)return;
                if(c.op==Op.Possess&&!ControlTarget(owner,c.id)){invalidTarget=true;return;}
                if(LuaCast.OpeningCue(c.op)){
                    opening.Add(c);return;
                }
                // Terrain availability can only be decided at the live contact.
                // Resolution is synchronous and must happen once, before payment.
                if(c.op is Op.Spawn or Op.Build or Op.Sculpt or Op.Warp){
                    ApplyCommand(owner,c);
                    CommitStart(owner);
                    return;
                }
                CommitStart(owner);
            }
            ApplyCommand(owner,c);
            if(owner==pendingPull&&CastPresentation.PullContact(c)){
                pendingPull=null;
                if(!owner.metrics.Ran(Op.CastMotion))wizard.PlaySuggested(owner,owner.recipe.permit.presentation);
            }
            if(casts.Count<2||owner.Responding||c.op is not (Op.Bolt or Op.Beam or Op.Strike or Op.Blast))return;
            if(starting==owner){
                if(initialEffects.Count<12)initialEffects.Add(c);
            }else Publish(owner.recipe,owner.eventId,owner.eventSlot,c.at,c.direction,owner.charge,owner,c);
        }
        void ApplyCommand(LuaCast owner,in AbilityCommand c)
        {
            if(commandFrame!=Time.frameCount){commandFrame=Time.frameCount;commandCount=0;}
            commandCount+=c.op is Op.Sculpt or Op.Alter or Op.Build or Op.Matter or Op.Blast or Op.Draw or Op.Flow or Op.Field?6:1;
            if(commandCount>64||!Allow(1))throw new InvalidOperationException("프레임 연산 한도");
            var f=new CastFrame{at=c.at,forward=c.direction,aim=c.at,castId=latestCastId};
            if(c.op is not (Op.Build or Op.Matter or Op.Sculpt or Op.Aura))Cue(c);
            switch(c.op){
                case Op.Aura:
                    var volume=effects.Next();
                    volume.Area(c.at,c.direction,c.radius,c.duration,c.aspect,c.look);
                    volume.Bind(owner,c);break;
                case Op.Capture:case Op.Focus:case Op.Detach:case Op.Follow when c.id==0:
                    BindControl(owner,c);break;
                case Op.Rate:case Op.Delta:case Op.Angular:case Op.Velocity:
                    Properties(owner,c);break;
                case Op.Kick when c.id>0&&OwnedPlacement(owner,c.id):
                    Properties(owner,c);break;
                case Op.ChannelBeam:StartBeam(owner,c);break;
                case Op.CastMotion:wizard.BeginCastPose(owner,BodyProfile.Human.Clip(c.count),c.speed,c.size);break;
                case Op.Possess:TakeControl(owner,c);break;
                case Op.Spin:StartSpin(owner,c);break;
                case Op.Affect:case Op.Kick:case Op.Flow:case Op.Field:ContactSystem(owner,c);break;
                case Op.Figure:rigs.Add(this,owner,c);break;
                case Op.Ribbon:case Op.Emit:motes.Burst(transform,c);break;
                case Op.Motion:case Op.Bone:case Op.Offset:case Op.Pose:case Op.Follow:rigs.Change(owner,c);break;
                case Op.Spawn:Place(owner,c);break;
                case Op.Arm:case Op.Harm:case Op.Repair:
                    var p=OwnedPlacement(owner,c.id);if(!p)break;
                    if(c.op==Op.Arm)p.Arm(c);
                    else if(c.op==Op.Harm)p.Damage(c.power);
                    else p.hp=Mathf.Min(p.maxHp,p.hp+c.power);
                    break;
                case Op.State:wizard.SetFactor(owner,c.shape,c.power,c.duration);break;
                case Op.Lift:case Op.Strike:
                    if(c.op==Op.Strike){
                        if(!effects.Explosion(c.at,c.aspect,c.radius,c.look))
                            motes.Impact(transform,c.at,Vector3.up,c.aspect,c.look);
                    }
                    foreach(var t in TrainingTarget.All){
                        if(t.Defeated||Vector3.Distance(c.at,t.Point)>c.radius+.35f)continue;
                        if(c.op==Op.Strike)Strike(t,true,c.aspect,t.Point,t.Point-c.at,look:c.look,flash:(t.Point-c.at).sqrMagnitude>.64f);
                        else if(t.TryGetComponent<ILaunchReaction>(out var lift))lift.Launch(c.power);
                    }
                    break;
                case Op.Bolt:
                    var spec=c.Spec(Rune.Bolt);
                    var b=Launch(owner.recipe,spec,f);
                    if(!b)throw new InvalidOperationException("투사체 한도");
                    b.script=owner;b.handle=c.id;
                    Sounds.Play(SoundEvent.Bolt,c.at,spec,b);break;
                case Op.Build:
                    var build=c.Spec(Rune.Build);
                    if(tryBuild==null||!tryBuild(c.at,c.direction,build))
                        throw new InvalidOperationException("설치할 수 없습니다. 지면과 빈 공간을 확인하세요");
                    Sounds.Play(SoundEvent.Matter,c.at,build);
                    Cue(c);
                    break;
                case Op.Sculpt:
                    if(((IAbilityWorld)this).Ground.Sculpt(c,player.position)>0)Cue(c);
                    else if(owner==starting&&!committed)
                        throw new InvalidOperationException("지형을 바꿀 수 없습니다. 재질과 위치를 확인하세요.");
                    break;
                case Op.Warp:
                    var feet=c.at+Vector3.up*.05f;
                    if(!CanArrive(feet))throw new InvalidOperationException("이동할 공간이 막혔거나 조작이 연결돼 있습니다.");
                    var warp=c.Spec(Rune.Warp);
                    Sounds.Play(SoundEvent.Warp,player.position+Vector3.up,warp);
                    effects.Pop(player.position+Vector3.up,c.aspect,1.4f,false,c.look);
                    Arrive(feet);
                    effects.Pop(player.position+Vector3.up,c.aspect,1.4f,false,c.look);
                    break;
                case Op.Blast:case Op.Beam:case Op.Matter:case Op.Alter:
                    var kind=c.op switch{Op.Blast=>Rune.Blast,
                        Op.Beam=>Rune.Beam,Op.Matter=>Rune.Matter,_=>Rune.Alter};
                    if(c.op==Op.Alter){
                        Contact?.Invoke(c.at,c.direction,c.Spec(kind));
                    }else Execute(owner.recipe,c.Spec(kind),f);
                    break;
                case Op.Heal:wizard.Vitals.Heal(c.power);break;
                case Op.Guard:wizard.Ward(owner,c.power,c.duration);break;
                case Op.Dash:wizard.Push(c.direction*c.power);break;
                case Op.Buff:wizard.Recover(owner,c.power,c.duration);break;
                case Op.Pop:effects.Pop(c.at,c.aspect,c.radius,false,c.look);break;
                case Op.Line:effects.Line(c.at,c.direction,c.aspect,c.radius,c.look);break;
                case Op.Sound:Sounds.Play(SoundEvent.Hit,c.at,c.Spec(Rune.Bolt));break;
                case Op.Shape:shapes.Add(owner,c,transform);break;
                case Op.Impulse:case Op.Physics:case Op.Rotate:case Op.Shade:
                case Op.Resize:case Op.Remove:case Op.Move:
                    if(c.op is Op.Physics or Op.Impulse&&OwnedPlacement(owner,c.id)){
                        Properties(owner,c);break;
                    }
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
                var enemy=target.GetComponent<EntityMotor>();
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
