using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;
using Boxsand.Environment;

namespace Boxsand.Magic
{
    // Worker-only test arena. No reference to a scene, static target list, save or Unity random state.
    // The sparse metre samples estimate exposure. They do not pretend to reproduce the voxel mesh.
    internal sealed partial class AbilityTrial : IAbilityWorld
    {
        internal struct Mark {
            internal float time;
            internal AbilityCommand cmd;
            internal Vector3 at=>cmd.at;
            internal Op op=>cmd.op;
            internal int id=>cmd.id;
        }
        internal readonly List<Vector3> path=new(),targetPath=new();
        internal readonly List<Mark> preview=new();
        internal readonly AbilityReport result=new();
        public Vector3 Player {get;private set;}
        public Vector3 Aim {get;private set;}
        public Vector3 Muzzle=>Player+BodyProfile.Human.cast.estimate;
        public Vector3? ModelMuzzle(LuaCast owner,int id){
            ref var body=ref bodies[id];
            if(body.left<=0)return null;
            var profile=owner.Plan(body.spec.model).profile;
            return body.spec.at+Quaternion.Euler(0,body.yaw,0)*(profile.cast.estimate*profile.Scale);
        }
        public float Health {get;private set;}
        struct Body { internal Dynamics motion;internal float yaw; internal AbilityCommand spec,settings; internal Vector3 v; internal float left,slow,scale,hp,next; }
        readonly Body[] bodies=new Body[25];
        readonly Vector3[] enemies=new Vector3[6];
        struct Cell { internal Vector3 at,v; internal Medium kind; internal bool gone,hot;internal float chargedUntil;internal int temperature; }
        // Preserve the 10m downrange target area and the 5m behind the caster.
        const int GridWidth=11, GridDepth=16, Slice=GridWidth*GridDepth;
        readonly Cell[] cells=new Cell[2*Slice];
        int scenario,targets;
        bool recording;
        float shield,guardUntil,clock;
        readonly Dictionary<string,(float value,float end)> states=new();
        public float State(string name)=>states.TryGetValue(name,out var state)&&clock<state.end?state.value:1;
        public float Durability(LuaCast owner,int id)=>bodies[id].left>0?bodies[id].hp:0;
        AbilityReport r;
        LuaCast session;
        internal static AbilityTrial Run(SpellRecipe recipe,CancellationToken cancel=default)
        {
            var arena=new AbilityTrial();
            for(int k=0;k<9;k++){
                cancel.ThrowIfCancellationRequested();
                arena.Test(recipe,k,cancel);
            }
            if(arena.result.Ran(Op.Capture)){
                arena.noInput=true;arena.Test(recipe,0,cancel);
                arena.result.manualFire=arena.activeShots>arena.quietShots;
                arena.result.driven=arena.moved>arena.quietMove+.01f;
                arena.result.steered|=arena.steering>arena.quietSteering+.01f;
            }
            if(arena.result.commands==0)throw new InvalidOperationException("실험에서 동작이 확인되지 않았습니다");
            arena.result.presentation=CastPresentation.FromTrial(recipe,arena);
            AbilityCost.Price(arena.result,recipe.mode);
            return arena;
        }
        internal void Warm(SpellWorld host)
        {
            if(session==null||!host)return;
            host.Prepare(session);session=null;
        }
        internal void Approve(SpellRecipe recipe)
        {
            recipe.blueprints=session.plans;
            recipe.report=recipe.permit=result;
            recipe.validatedCode=recipe.lua;recipe.validatedMode=recipe.mode;
        }
        void Test(SpellRecipe recipe,int k,CancellationToken cancel)
        {
            states.Clear();effects.Clear();clock=0;travel=Vector3.zero;
            Array.Clear(drift,0,drift.Length);Array.Clear(hurt,0,hurt.Length);
            recording=preview.Count==0;
            if(recording){path.Clear();targetPath.Clear();}
            scenario=k;ResetBindings(); Player=Vector3.zero;Health=k==7?18:75;shield=guardUntil=0;
            Aim=new Vector3(0,k==3?0:1,k==6?2:8);
            targets=k==1?6:k is 3 or 4 or 5?0:1;
            for(int i=0;i<targets;i++)enemies[i]=Aim+new Vector3(i%3,i==0?0:.1f,i/3);
            Array.Clear(bodies,0,bodies.Length);
            for(int i=0;i<cells.Length;i++){
                cells[i]=new Cell{at=new Vector3(i%GridWidth-5,i/Slice-1,(i/GridWidth)%GridDepth-5),temperature=k==7?-20:k==8?900:18,kind=k switch{
                    3=>Medium.Water,4=>Medium.Wood,5=>Medium.Metal,6=>Medium.Oil,7=>Medium.Ice,8=>Medium.Lava,_=>Medium.Rock}};
            }
            if(session==null)session=new LuaCast(recipe,this,177+k);
            else session.Restart(177+k);
            var cast=session;r=cast.metrics;
            if(recording){path.Add(Player);if(targets>0)targetPath.Add(enemies[0]);}
            var origin=Muzzle;
            cast.Begin(origin,(Aim-origin).normalized,Aim,k==2?.2f:1);
            for(int t=1;t<=300&&!cast.Done;t++){
                cancel.ThrowIfCancellationRequested();
                if(State("visibility")==0){r.conceals=true;r.hidden+=LuaCast.Step;}
                clock=t*LuaCast.Step;
                StepActors();SampleSpell(t);cast.Advance();
                if(recording){path.Add(Player);if(targets>0)targetPath.Add(enemies[0]);}
                if(k==8)Aim=Player+new Vector3(8*Mathf.Sin(clock*2),1,8*Mathf.Cos(clock*2));
                if(k==2)enemies[0].x=Mathf.Sin(t*.12f)*2*Factor(0,"speed");
                // Also exercise fast movement and repeated collisions without F release.
                if(k==8&&t%3==0&&t%10!=0)cast.Signal("on_move");
                if(t%10==0){
                    if(k==3||k==7)Player+=Vector3.forward*.25f;
                    cast.Signal("on_move");
                    if(k!=8&&t%20==0&&(!recording||!cast.Listening)&&(!r.Ran(Op.Capture)||t==100))cast.Signal("on_signal");
                    if(t%30==0){
                        if(cast.age<=guardUntil){float blocked=Mathf.Min(shield,15);shield-=blocked;r.guard+=blocked;}
                        cast.Signal("on_hurt");
                    }
                }
                for(int i=1;i<bodies.Length;i++){
                    ref var b=ref bodies[i];
                    if(b.left<=0)continue;
                    float dt=LuaCast.Step*(b.slow>0?b.scale:1);b.slow-=LuaCast.Step;
                    b.left-=dt;
                    ref var c=ref b.spec;
                    if(c.op==Op.Spawn){
                        if(b.left<=0)continue;
                        StepBody(ref b,dt);
                        if(k==7&&t%20==0)b.hp=Mathf.Max(0,b.hp-14);
                        if(b.hp<=0){b.left=0;continue;}
                        if(b.settings.op==Op.Arm&&c.shape is ("turret" or "custom"))r.armed=true;
                        if(b.settings.op==Op.Arm&&(b.next-=dt)<=0&&Nearest(c.at,b.settings.radius) is Vector3 target){
                            b.next=b.settings.duration;r.targets++;r.damage+=14;
                            if(recording){
                                float y=c.model>0?cast.Plan(c.model).muzzle:1.15f;
                                Vector3 from=c.model>0&&cast.Plan(c.model).actor?ModelMuzzle(cast,c.id).Value:
                                    c.at+Vector3.up*Mathf.Max(.8f,y),delta=target-from;
                                Record(new AbilityCommand{op=Op.Bolt,id=24+i,at=from,direction=delta.normalized,
                                    radius=.118f,duration=delta.magnitude/b.settings.speed,speed=b.settings.speed,
                                    shape="turretShot",aspect=b.settings.aspect},cast.age);
                            }
                        }
                        continue;
                    }
                    if(c.op==Op.Figure&&b.settings.op==Op.Follow){
                        var at=Location(cast,b.settings.count,false);
                        if(at.HasValue)c.at=at.Value+b.settings.direction;else b.left=0;
                    }
                    if(c.op!=Op.Bolt)continue;
                    if(c.motion==PathMode.Falling)b.v.y-=12*dt;
                    if(c.motion==PathMode.Accelerate)b.v=b.v.normalized*Mathf.Min(100,b.v.magnitude+17*dt);
                    if(c.motion==PathMode.Seek&&Nearest(c.at,40) is Vector3 q)b.v=(q-c.at).normalized*c.speed;
                    if(b.settings.power>0)b.v=b.settings.BodyStep(b.v,dt);
                    Vector3 next=c.at+b.v*dt;
                    if(c.motion==PathMode.Orbit)next=origin+new Vector3(Mathf.Sin(cast.age*c.speed*.35f),0,Mathf.Cos(cast.age*c.speed*.35f))*1.7f;
                    int struck=0;
                    Vector3 normal=next.y<=0?Vector3.up:-b.v.normalized;
                    bool hit=next.y<=0||next.z>=(scenario==8?8:Aim.z)+.4f||Mathf.Abs(next.x)>10;
                    for(int j=0;j<targets;j++){
                        Vector3 segment=next-c.at;
                        float f=Mathf.Clamp01(Vector3.Dot(enemies[j]-c.at,segment)/(segment.sqrMagnitude+.00001f));
                        if(Vector3.Distance(enemies[j],c.at+segment*f)>c.radius+.55f)continue;
                        struck=-1-j;
                        next=c.at+segment*f; hit=true;
                        normal=(next-enemies[j]).normalized;
                        if(normal.sqrMagnitude<.01f)normal=-b.v.normalized;
                        HitSample(j,14);break;
                    }
                    c.at=next;
                    if(recording){var sample=c;sample.speed=-1;Record(sample,cast.age);}
                    if(hit&&b.left>0&&c.motion is (PathMode.Ricochet or PathMode.Pierce)){
                        cast.Hit(i,next,false,true,struck,struck<0?"actor":"world",normal);
                        if(c.motion==PathMode.Ricochet)b.v=-b.v*(b.settings.power>0?b.settings.spin:1);
                        else c.at+=b.v.normalized*(c.radius+1.2f);
                    }else if(hit||b.left<=0){
                        if(recording)Record(new AbilityCommand{op=Op.Remove,id=i,at=next,aspect=c.aspect,power=hit?1:0},cast.age);
                        b.left=0;cast.Hit(i,next,!hit,false,struck,struck<0?"actor":"world",normal);}
                }
            }
            cast.Close();result.Merge(r);
        }
        public Vector3? Nearest(Vector3 at,float radius)
        {
            Vector3? best=null;
            for(int i=0;i<targets;i++){float d=Vector3.Distance(at,enemies[i]);if(d<radius){best=enemies[i];radius=d;}}
            return best;
        }
        public Vector3? Position(LuaCast owner,int id)=>bodies[id].left>0?bodies[id].spec.at:null;
        public bool Sense(Vector3 at,float radius,Medium medium,Condition condition,int degrees)
        {
            foreach(var s in cells){
                if((s.at-at).sqrMagnitude>radius*radius)continue;
                if(condition==Condition.Destroy&&s.gone)return true;
                if(s.gone)continue;
                int temperature=s.temperature;
                if(condition switch { Condition.Freeze=>s.kind==Medium.Ice,Condition.Fire=>s.hot,Condition.Hot=>temperature>=degrees,
                    Condition.Cold=>temperature<=degrees,Condition.Shock=>s.chargedUntil>clock,_=>s.kind==medium })return true;
            }
            return false;
        }
        void Record(in AbilityCommand c,float time)
        {
            if(preview.Count<8192)preview.Add(new Mark{time=time,cmd=c});
        }
        public void Apply(LuaCast owner,in AbilityCommand c)
        {
            if(c.model!=0){
                var model=owner.Plan(c.model);
                if(model.overlap)r.overlap=true;
                if(scenario==0&&c.op==Op.Figure&&model.bounds.min.y+c.at.y<-.05f)r.buried=true;
            }
            if(recording){
                Record(c,owner.age);
            }
            if(c.op==Op.CastMotion){
                var action=BodyProfile.Human.Clip(c.count).action;
                r.drinks|=action==MotionId.Drink;
                r.eats|=action==MotionId.Eat;
            }
            if(ApplyPrimitive(c))return;
            switch(c.op){
                case Op.Possess:
                    if(-c.id<=targets){r.steered=true;r.control+=c.duration*4;}
                    return;
                case Op.Spin:
                    if(c.id==0)r.spinSelf=true;
                    else if(bodies[c.id].left>0){
                        var objId=bodies[c.id].settings.op==Op.Follow?bodies[c.id].settings.count:c.id;
                        if(objId>0&&bodies[objId].spec.shape=="decoy")r.spinClone=true;
                    }
                    return;
                case Op.Affect:
                    if(-c.id<=targets){effects[(-c.id-1,c.shape)]=(c.power,clock+c.duration);r.control+=c.duration*Mathf.Abs(1-c.power);}
                    return;
                case Op.Kick:Impart(c.id,c.direction);return;
                case Op.Field:Field(c);return;
                case Op.Flow:break;
                case Op.Follow:bodies[c.id].settings=c;return;
                case Op.Figure:
                    int figures=0;foreach(var item in bodies)if(item.left>0&&item.spec.op==Op.Figure)figures++;
                    if(figures>=12)throw new InvalidOperationException("동시 모델 12개 제한");
                    bodies[c.id]=new Body{spec=c,left=c.duration,yaw=c.spin};return;
                case Op.State:states[c.shape]=(c.power,clock+c.duration);return;
                case Op.Spawn:
                    if(c.duration>0&&c.duration<.1f)throw new InvalidOperationException("설치 시간은 최소 0.1초입니다");
                    if(c.shape=="decoy")r.decoy=true;
                    int live=0;foreach(var item in bodies)if(item.left>0&&item.spec.op==Op.Spawn)live++;
                    if(live>=4)throw new InvalidOperationException("설치물 한도 4개");
                    bodies[c.id]=new Body{spec=c,hp=c.power,left=c.duration==0?float.PositiveInfinity:c.duration};
                    bodies[c.id].motion.grounded=c.at.y<=.001f;return;
                case Op.Arm:
                    if(bodies[c.id].spec.op!=Op.Spawn)throw new InvalidOperationException("설치물 ID가 필요합니다");
                    if(bodies[c.id].left<=0)return;
                    bodies[c.id].settings=c;bodies[c.id].next=.2f;return;
                case Op.Harm:case Op.Repair:
                    ref var obj=ref bodies[c.id];
                    if(obj.spec.op!=Op.Spawn)throw new InvalidOperationException("설치물 ID가 필요합니다");
                    if(obj.hp>0)obj.hp=Mathf.Clamp(obj.hp+(c.op==Op.Harm?-c.power:c.power),0,obj.spec.power);
                    if(obj.hp<=0)obj.left=0;return;
                case Op.Lift:case Op.Strike:
                    for(int j=0;j<targets;j++)if(Vector3.Distance(enemies[j],c.at)<=c.radius+.35f){
                        if(c.op==Op.Strike){HitSample(j,14);}else r.control+=c.power;
                    }
                    return;
                case Op.Bolt:case Op.Shape:
                    if(c.op==Op.Bolt){
                        r.shots++;
                        r.throwsOnCast|=owner.age==0&&c.motion!=PathMode.Orbit&&(c.at-owner.origin).sqrMagnitude<.01f;
                        if(scenario==8&&Vector3.Dot(c.direction,(Aim-c.at).normalized)<.92f)r.offAxis=true;
                    }
                    bodies[c.id]=new Body{spec=c,v=c.direction*c.speed,left=c.duration};return;
                case Op.Physics:bodies[c.id].settings=c;return;
                case Op.Impulse:
                    float mass=bodies[c.id].settings.power;
                    bodies[c.id].v=Vector3.ClampMagnitude(bodies[c.id].v+c.direction/(mass>0?mass:1),65);return;
                case Op.Remove:bodies[c.id].left=0;return;
                case Op.Move:bodies[c.id].spec.at=c.at;return;
                case Op.Rotate:bodies[c.id].yaw=c.direction.y;return;
                case Op.Velocity:bodies[c.id].v=c.direction;return;
                case Op.Guard:shield=c.power;guardUntil=owner.age+c.duration;return;
                case Op.Heal:r.healing+=Mathf.Min(100-Health,c.power);Health=Mathf.Min(100,Health+c.power);return;
                case Op.Dash:Impart(0,c.direction*c.power);return;
                case Op.Warp:r.distance+=Vector3.Distance(c.at,Player);Player=c.at;return;
                case Op.Matter:r.matter+=c.count*8;break;
                case Op.Build:r.matter+=4*c.radius*c.power;break;
                case Op.ChannelBeam:
                    // Reserve the full hold in the trial. Live play may release sooner.
                    if(Nearest(c.at,60) is Vector3 target&&Vector3.Dot((target-c.at).normalized,c.direction)>.94f){
                        int pulses=Mathf.CeilToInt(c.duration/LuaCast.BeamPeriod);
                        r.damage+=14*pulses;r.targets+=pulses;
                    }
                    return;
                case Op.Beam:
                    if(Nearest(c.at,60) is Vector3 q&&Vector3.Dot((q-c.at).normalized,c.direction)>.94f){r.damage+=14;r.targets++;}
                    return;
                case Op.Blast:case Op.Draw:case Op.Force:case Op.Reflect:case Op.Time:case Op.Stop:
                    for(int j=0;j<targets;j++){
                        var d=enemies[j]-c.at;
                        if(d.magnitude>c.radius+.75f)continue;
                        if(c.op==Op.Blast){HitSample(j,23);}
                        else {
                            r.control+=c.duration+Mathf.Abs(c.power)*.25f;
                            if(c.op is Op.Draw or Op.Force)Displace(j,d.normalized*(c.op==Op.Draw?-c.power:c.power)*.15f);
                        }
                    }
                    if(c.op is Op.Stop or Op.Time)for(int i=1;i<bodies.Length;i++){
                        if(bodies[i].spec.op!=Op.Bolt||Vector3.Distance(c.at,bodies[i].spec.at)>c.radius)continue;
                        bodies[i].scale=c.power;bodies[i].slow=c.duration;
                    }
                    if(c.op is not (Op.Draw or Op.Blast))return;
                    break;
                case Op.Alter:break;
                default:return;
            }
            for(int i=0;i<cells.Length;i++){
                ref var s=ref cells[i];float d=Vector3.Distance(c.at,s.at);
                if(d>c.radius)continue;
                if(c.op==Op.Matter||c.op==Op.Build){
                    s.kind=c.op==Op.Matter?c.medium:c.structure==Structure.TimberWall?Medium.Wood:Medium.Rock;
                    s.temperature=c.op==Op.Matter?c.degrees:18;s.chargedUntil=0;s.hot=false;
                    s.gone=false;r.changed++;continue;
                }
                if(s.gone)continue;
                var rule=MatterRules.Get(s.kind);
                if(c.op==Op.Blast){
                    if(250*Mathf.Sqrt(Mathf.Max(0,1-d/c.radius))>rule.resistance+rule.strength){s.gone=true;r.destroyed++;}
                    continue;
                }
                var p=c.op==Op.Draw?Process.Pull:c.process;
                if(p==Process.Cool){
                    s.temperature=c.degrees;s.hot=false;
                    if(s.kind==Medium.Steam)s.kind=Medium.Water;
                    if(s.kind==Medium.Lava)s.kind=Medium.Rock;
                    if(s.kind==Medium.Water&&c.degrees<=-10){
                        s.kind=Medium.Ice;s.chargedUntil=0;s.v=Vector3.zero;
                    }
                }else if(p==Process.Heat){
                    s.temperature=c.degrees;
                    if(s.kind==Medium.Ice)s.kind=Medium.Water;
                    else if(s.kind==Medium.Water&&c.degrees>=100)s.kind=Medium.Steam;
                    else if(c.degrees>=rule.ignition)s.hot=true;
                }else if(p==Process.Ignite){s.hot=true;s.temperature=Mathf.Max(420,s.temperature);}
                else if(p==Process.Charge&&rule.conductor)s.chargedUntil=clock+3;
                else if(p==Process.Convert&&s.kind==c.medium)s.kind=c.product;
                else if(MatterRules.Motion(p)&&s.kind<=Medium.Acid){
                    s.v=MatterRules.Adjust(s.v,s.at-c.at,c.direction,p,c.op==Op.Flow?c.direction.magnitude:c.power,rule.density);s.at+=s.v*.1f;
                }else continue;
                r.changed++;
            }
        }
        public void End(LuaCast owner){}
    }
}
