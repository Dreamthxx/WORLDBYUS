using System;
using System.Collections.Generic;
using MoonSharp.Interpreter;
using UnityEngine;

namespace Boxsand.Magic
{
    // The script only sees numbers, strings, closures and the explicitly registered functions.
    internal sealed partial class LuaCast
    {
        internal const float Step=.05f, Lifetime=15;
        readonly Script vm;
        readonly MoonSharp.Interpreter.Coroutine runner;
        IAbilityWorld world;
        internal void Attach(IAbilityWorld host)=>world=host;
        readonly List<Timer> timers=new(8);
        readonly Dictionary<int,DynValue> impacts=new();
        readonly DynValue[] args=new DynValue[6];
        internal IEnumerable<string> RegisteredNames=>api.Keys;
        internal AbilityReport metrics=new();
        readonly DynValue init;
        readonly string compiled;
        readonly Dictionary<string,DynValue> api=new();
        internal bool Reusable(SpellRecipe s)=>ended&&error==null&&s==recipe&&s.lua==compiled;
        internal readonly SpellRecipe recipe;
        internal int serialId;
        internal Vector3 origin, aim, forward, offset;
        internal float charge, age;
        internal bool ended;
        internal string error;
        int serial, apiCalls, work, callbacks;
        float tick;
        Vector3[] history;
        int historyIndex;
        bool executing,inCast;
        // Only consulted before the first gameplay action. A successful ray can hit a
        // wall, a board, or the wrong material. Lua decides whether to accept it.
        bool queriedTarget,startedAction;
        float nextFlowCue;
        internal EffectStyle Appearance=>appearance;
        internal static bool OpeningCue(Op op)=>op is Op.Aura or Op.CastMotion or Op.Sound or Op.Emit or Op.Ribbon or Op.Line or Op.Pop;
        internal bool RejectedOpening=>!startedAction&&stopping&&(queriedTarget||metrics.commands==0);
        internal bool NoTargetAction=>RejectedOpening||
            queriedTarget&&timers.Count==0&&(recipe.permit.steered||metrics.commands==0&&!Listening&&!watches&&update.IsNil());
        void QueryTarget(){if(inCast)queriedTarget=true;}
        internal const float BeamPeriod=.25f;
        internal float beamLimit;

        DynValue update;
        System.Random random;
        struct Timer { internal DynValue fn; internal float next,interval; internal int left; internal bool reaction; }

        static Exception Fault(string text)=>new InvalidOperationException(text);
        static void CheckSource(string code)
        {
            if(string.IsNullOrWhiteSpace(code)||code.Length>5000)throw Fault("Lua 길이 제한 5,000자");
            // No concatenation, bytecode, variadic expansion or dynamically growing collections.
            if(code.Contains("_ENV")||code.Contains("_G")||code.Contains("MoonSharp_dump_b64")||
                System.Text.RegularExpressions.Regex.Matches(code,@"\b(function|then|do|repeat|not|return)\b").Count>96)
                throw Fault("Lua 중첩 또는 환경 접근 제한");
            int nesting=0, chain=0;
            foreach(var raw in code.Split('\n')){
                int cut=raw.IndexOf("--",StringComparison.Ordinal);
                string line=cut<0?raw:raw.Substring(0,cut);
                if(line.Length>512||line.Contains("..")||line.IndexOfAny(new[]{'[',']','{','}','\\','\0'})>=0)
                    throw Fault("긴 행, 테이블, 이스케이프, 문자열 연결은 지원하지 않습니다");
                foreach(char c in line){
                    if(c=='('&&++nesting>24)throw Fault("중첩 제한");
                    if(c==')')nesting--;
                    if("+-*/^%".IndexOf(c)>=0 && ++chain>400)throw Fault("수식 제한");
                }
            }
            if(code.Contains("..")||code.IndexOfAny(new[]{'[',']','{','}','\\','\0'})>=0||
               code.StartsWith("MoonSharp_dump_b64::",StringComparison.Ordinal))throw Fault("지원하지 않는 Lua 형식");
        }

        internal LuaCast(SpellRecipe source,IAbilityWorld host,int seed)
        {
            recipe=source; world=host; random=new System.Random(seed);
            CheckSource(source.lua);
            vm=new Script(CoreModules.None);
            Register();RegisterTerrain();RegisterEffects();RegisterDesign();RegisterSystems();RegisterPrimitives();RegisterActors();RegisterEvents();
            // One reusable coroutine per cast. Every resume has a VM instruction quota,
            // including the top level. Never expose the dispatcher or yield to user code.
            var loop=vm.LoadString(@"local wait=...
                local f,a,b,c,d,e=wait()
                while true do f(a,b,c,d,e) f,a,b,c,d,e=wait() end");
            runner=vm.CreateCoroutine(loop).Coroutine;
            runner.AutoYieldCounter=3500;
            runner.Resume(DynValue.NewCallback((_,a)=>DynValue.NewYieldReq(Array.Empty<DynValue>())));
            compiled=source.lua;
            init=vm.LoadString(compiled,null,"ability");
            Initialize();CompilePlans();
        }

        // Re-enter the compiled chunk with empty globals. Each run creates fresh locals
        // and closures. Failed or interrupted interpreters are never pooled.
        internal void Restart(int seed)
        {
            if(!Reusable(recipe))throw Fault("재사용할 수 없는 Lua 상태");
            random=new System.Random(seed);
            ResetSystems();stopping=false;writes=0;
            age=tick=charge=0;
            nextFlowCue=0;appearance=default;styleCount=auraCount=terrainReads=serial=apiCalls=work=callbacks=historyIndex=0;
            executing=ended=false; offset=Vector3.zero;
            metrics=new AbilityReport();
            vm.Globals.Clear();
            foreach(var pair in api)vm.Globals.Set(pair.Key,pair.Value);
            Initialize();
        }

        void Initialize()
        {
            Call(init);
            if(vm.Globals.Get("on_cast").Type!=DataType.Function)throw Fault("function on_cast() 필요");
            update=vm.Globals.Get("on_tick");
            onSpell=vm.Globals.Get("on_spell");onEffect=vm.Globals.Get("on_effect");
            pending=head=reactionShots=0;reaction=false;current=default;
        }

        internal void Begin(Vector3 at,Vector3 direction,Vector3 destination,float charged=1)
        {
            origin=at; forward=direction.normalized; aim=destination; charge=charged;
            if(recipe.lua.Contains("past")){
                history??=new Vector3[101];history[0]=world.Player;
            }
            executing=true;
            beamLimit=0;
            Watch();
            queriedTarget=startedAction=false;inCast=true;
            try{Call(vm.Globals.Get("on_cast"));}
            finally{inCast=false;}
            if(beamLimit>0&&(stopping||link!=0||metrics.Ran(Op.Possess)||metrics.Ran(Op.Capture)))
                throw Fault("channel_beam은 finish, 탑승, 빙의, 입력 캡처와 함께 시작할 수 없습니다");
        }

        static DynValue N(float x)=>DynValue.NewNumber(x);
        static DynValue Triple(Vector3 p)=>DynValue.NewTuple(N(p.x),N(p.y),N(p.z));
        void Call(DynValue fn,float a=0,float b=0,float c=0,float d=0,int target=0)
        {
            if(fn==null||fn.IsNil()||stopping||ended)return;
            if(fn.Type!=DataType.Function||++metrics.events>360||++callbacks>20)throw Fault("콜백 한도 초과");
            args[0]=fn;args[1]=N(a);args[2]=N(b);args[3]=N(c);args[4]=N(d);args[5]=target==0?DynValue.Nil:N(target);
            runner.Resume(args);
            if(runner.State!=CoroutineState.Suspended)throw Fault("Lua 명령 한도 초과");
        }

        internal void Signal(string name)=>Call(vm.Globals.Get(name));
        string contactKind;
        Vector3 contactNormal;
        int contactTarget;
        internal void Hit(int id,Vector3 at,bool expired,bool keep=false,int target=0,string kind="world",Vector3 normal=default)
        {
            if(ended||!impacts.TryGetValue(id,out var fn))return;
            if(keep&&!expired)impacts[id]=DynValue.Nil;
            else impacts.Remove(id);
            var p=at-offset;
            contactKind=expired?null:kind;contactNormal=normal;contactTarget=target;
            reaction=(reactionShots&(1<<id))!=0;
            try{Call(expired?vm.Globals.Get("on_expire"):fn,p.x,p.y,p.z,id,target);}
            finally{reaction=false;contactKind=null;contactTarget=0;}
        }
        internal void Forget(int id)=>impacts.Remove(id);
        internal bool Done => stopping || ended || age>=Lifetime || beamLimit>0&&age+.0001f>=beamLimit || (timers.Count==0 && impacts.Count==0 &&
            !Listening && !watches && update.IsNil() && vm.Globals.Get("on_hurt").IsNil() && vm.Globals.Get("on_signal").IsNil() &&
            vm.Globals.Get("on_move").IsNil() && age>=tick);
        internal void Advance()
        {
            if(ended)return;
            work=callbacks=0;
            age+=Step;metrics.seconds=age;
            if(history!=null)history[++historyIndex%history.Length]=world.Player-offset;
            for(int i=timers.Count-1;i>=0;i--){
                var t=timers[i];
                if(t.next>age+.0001f)continue;
                if(--t.left==0)timers.RemoveAt(i);
                else { t.next+=t.interval; timers[i]=t; }
                reaction=t.reaction;
                try{Call(t.fn,age,t.left);}finally{reaction=false;}
            }
            if(pending!=0)Deliver();
            DispatchChanges();
            Call(update,Step,age);
        }
        internal void Close(string reason=null)
        {
            if(ended)return;
            if(inbox!=null)Array.Clear(inbox,0,inbox.Length);
            pending=0;
            ended=true; error=reason; world.End(this); timers.Clear();impacts.Clear();
        }

        void Bind(string name,Func<CallbackArguments,DynValue> action)
        {
            var callback=DynValue.NewCallback((_,a)=>{
                if(designing?name is not ("sin" or "cos" or "min" or "max" or "abs" or "sqrt" or "turn" or "cross" or "normalize" or "lerp"):!executing)throw Fault("함수 안에서만 API를 호출하세요");
                if(designing){
                    if(++designCalls>180)throw Fault(name+" · 설계 호출 180회 초과");
                }else{
                    if(++apiCalls>7800)throw Fault(name+" · 시전당 API 호출 7,800회 초과");
                    if(++work>96)throw Fault(name+" · 한 틱 연산 한도 초과");
                }
                try{return action(a);}
                catch(InvalidOperationException e){throw new InvalidOperationException(name+" · "+e.Message,e);}
            });
            api.Add(name,callback);vm.Globals.Set(name,callback);
        }
        static float Num(CallbackArguments a,int i,float lo=-10000,float hi=10000,float? fallback=null)
        {
            if(i>=a.Count&&fallback.HasValue)return fallback.Value;
            if(i>=a.Count||a[i].Type!=DataType.Number||!float.IsFinite((float)a[i].Number))
                throw Fault($"{i+1}번째 인수에 유한한 수 필요");
            var n=(float)a[i].Number;
            if(n<lo||n>hi)throw Fault($"{i+1}번째 인수 {n:0.####} · 허용 범위 {lo:0.####} ~ {hi:0.####}");
            return n;
        }
        static Vector3 Vec(CallbackArguments a,int i)=>new(Num(a,i),Num(a,i+1),Num(a,i+2));
        Vector3 Point(CallbackArguments a,int i=0)
        {
            var v=Vec(a,i)+offset;
            if((world.Player-v).sqrMagnitude>60*60)throw Fault("시전자 반경 60m 초과");
            return v;
        }
        static T Kind<T>(CallbackArguments a,int i,T fallback=default) where T:struct,Enum
        {
            if(i>=a.Count)return fallback;
            if(a[i].Type!=DataType.String||!Enum.TryParse(a[i].String,true,out T v)||!Enum.IsDefined(typeof(T),v))
                throw Fault($"알 수 없는 {typeof(T).Name}");
            return v;
        }
        DynValue Schedule(CallbackArguments a,bool repeat)
        {
            float interval=Num(a,0,Step,Lifetime);
            int count=repeat?(int)Num(a,1,1,120):1;
            int i=repeat?2:1;
            if(timers.Count>=24||interval*count+age>Lifetime+.001f||i>=a.Count||a[i].Type!=DataType.Function)
                throw Fault("예약 한도 24개 · 시전 후 15초 이내 · 함수 필요");
            timers.Add(new Timer{next=age+interval,interval=interval,left=count,fn=a[i],reaction=Responding});
            return DynValue.Nil;
        }

        DynValue Submit(AbilityCommand c,DynValue hit=null)
        {
            if(stopping)return DynValue.Nil;
            c.look=appearance;
            if(c.op is Op.Heal or Op.Buff or Op.Guard or Op.Lift or Op.Dash or Op.Flow or Op.Time or Op.Draw or Op.Stop or Op.Reflect or Op.Force or Op.Field)
                c.aspect=SpellVisual.First(recipe);
            if(c.op is Op.Kick or Op.Affect or Op.Possess or Op.Harm or Op.Repair or Op.Delta){
                c.aspect=SpellVisual.First(recipe);
                if(Anchor(c.id) is Vector3 point)c.at=point;
                else c.skipCue=true;
            }
            if(!c.skipCue&&c.op is Op.Flow or Op.Field or Op.Kick or Op.Affect or Op.Harm or Op.Repair or Op.Delta){
                c.skipCue=age<nextFlowCue;
                if(!c.skipCue)nextFlowCue=age+.22f;
            }
            if(c.op==Op.Follow&&c.id==0)link=c.count;
            if(c.op==Op.Detach)link=0;
            if(c.op is Op.Capture or Op.Focus||link!=0)tick=Lifetime;
            if(c.op is Op.Angular or Op.Velocity or Op.Impulse or Op.Kick or Op.Physics &&
               c.id>0&&types[c.id]==Op.Spawn)tick=Lifetime;
            bool projectile=c.op==Op.Bolt;
            if(projectile||c.op is Op.Shape or Op.Spawn or Op.Figure){
                if(++metrics.bodies>24)throw Fault("생성 한도 24개");
                c.id=++serial;
                models[c.id]=c.model;types[c.id]=c.op;
                if(c.op==Op.Spawn){live[c.id]=true;tracked=c.id;}
                if(projectile){
                    if(hit!=null&&!hit.IsNil()&&hit.Type!=DataType.Function)throw Fault("충돌 함수 필요");
                    if(Responding)reactionShots|=1<<c.id;
                    impacts.Add(c.id,hit??vm.Globals.Get("on_hit"));
                }
            }
            if(c.op==Op.Remove)impacts.Remove(c.id);
            if(c.op is Op.Aura or Op.CastMotion or Op.Rate or Op.Shape or Op.Buff or Op.Guard or Op.Figure or Op.Affect or Op.Spin or Op.Possess or Op.Ribbon or Op.Emit)tick=Mathf.Max(tick,age+c.duration);
            if(c.op==Op.State){
                tick=Mathf.Max(tick,age+c.duration);
            }
            if(c.op==Op.Lift)metrics.requestsLift=true;
            if(c.op==Op.Spawn){
                metrics.deploys=true;metrics.durability+=c.power;
                // Only the trial needs to tick an otherwise idle, autonomous deployment.
                if(world is AbilityTrial || recipe.mode is "toggle" or "passive")
                    tick=Mathf.Max(tick,Mathf.Min(Lifetime,age+(c.duration==0?Lifetime:c.duration)));
            }
            if(c.model!=0){
                var plan=Plan(c.model);
                if(plan.actor){
                    if(++metrics.skins>2)throw Fault("시전당 캐릭터 모델 2개 제한");
                    metrics.load+=24;
                }
                metrics.modelMask|=1<<c.model;
                metrics.triangles+=plan.triangles;
                if(metrics.triangles>12288)throw Fault("시전당 삼각형 12288개 제한");
                metrics.load+=plan.triangles*.002f+plan.count*.45f;
            }
            if(inCast&&!OpeningCue(c.op))startedAction=true;
            metrics.executed|=1UL<<(int)c.op;
            if(c.op==Op.Ribbon&&++metrics.ribbons>32)throw Fault("시전당 리본 32개 제한");
            if(c.op==Op.Emit&&(metrics.particles+=c.count)>512)throw Fault("시전당 파편 512개 제한");
            metrics.load+=c.Weight;
            work+=c.op is Op.Sculpt or Op.Alter or Op.Build or Op.Matter or Op.Blast or Op.Force or Op.Draw or Op.Flow or Op.Field?16:2;
            // Trial load is a price estimate. Motion, collision and input may differ during play.
            // Changing a transform or actuator does not create another world effect.
            if(c.op is Op.Velocity or Op.Angular or Op.Pose or Op.Offset or Op.Bone or Op.Motion or Op.Shade or Op.Rotate||c.op==Op.Move&&types[c.id]!=Op.Bolt){
                if(++writes>1500)throw Fault("시전당 연속 제어 1500회 초과");
            }
            if(++metrics.commands-writes>440)throw Fault("시전당 효과 명령 440개 초과");
            if(work>100)throw Fault("한 틱 연산량 100 초과 · 무거운 명령을 여러 틱으로 나누세요");
            if(metrics.load>480)throw Fault("시전당 부하 480 초과 · 범위 또는 반복 횟수를 줄이세요");
            world.Apply(this,c);
            return c.id!=0?N(c.id):DynValue.Nil;
        }
    }
}
