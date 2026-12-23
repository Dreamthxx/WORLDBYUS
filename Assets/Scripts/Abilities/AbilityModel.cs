using System;
using UnityEngine;

namespace Boxsand.Magic
{
    // This data is descriptive. Only a fresh, successful trial grants a runtime permit.
    [Serializable]
    internal sealed class AbilityReport
    {
        public const int Api=3, Revision=3;
        public bool conceals,deploys,armed,requestsLift;
        public float durability,hidden;
        public int triangles,particles,ribbons;
        [NonSerialized] internal ulong executed;
        [NonSerialized] internal int modelMask;
        [NonSerialized] internal bool buried,overlap;
        internal bool Ran(Op op)=>(executed&(1UL<<(int)op))!=0;
        public int api=Api, revision=Revision, scenarios, commands, events, bodies, targets, changed, destroyed;
        public float damage, healing, guard, distance, control, matter, load, seconds, score, stamina, cooldown;
        public string Summary => $"기력 {stamina:0}   ·   재사용 {cooldown:0.0}초";
        public string Details => $"실험 {scenarios}종   ·   최대 적중 {targets}   ·   피해 추정 {damage:0}\n회복 {healing:0}   ·   방어 {guard:0}   ·   " +
            $"이동 {distance:0.#}m   ·   제어 {control:0.#}\n물질 표본 변화 {changed}   ·   파괴 {destroyed}\n" +
            $"생성 {bodies}   ·   호출 {commands}   ·   사건 {events}\n평가 {score:0.#}   ·   {seconds:0.#}초";
        public void Merge(AbilityReport x)
        {
            scenarios++;buried|=x.buried;overlap|=x.overlap;modelMask|=x.modelMask;executed|=x.executed;ribbons=Math.Max(ribbons,x.ribbons);
            triangles=Math.Max(triangles,x.triangles);particles=Math.Max(particles,x.particles);
            conceals|=x.conceals;deploys|=x.deploys;armed|=x.armed;requestsLift|=x.requestsLift;
            durability=Math.Max(durability,x.durability);hidden=Math.Max(hidden,x.hidden);
            commands=Math.Max(commands,x.commands); events=Math.Max(events,x.events);
            bodies=Math.Max(bodies,x.bodies); targets=Math.Max(targets,x.targets);
            damage=Math.Max(damage,x.damage); healing=Math.Max(healing,x.healing); guard=Math.Max(guard,x.guard);
            distance=Math.Max(distance,x.distance); control=Math.Max(control,x.control);
            matter=Math.Max(matter,x.matter); changed=Math.Max(changed,x.changed);
            destroyed=Math.Max(destroyed,x.destroyed); load=Math.Max(load,x.load); seconds=Math.Max(seconds,x.seconds);
        }
    }

    internal static class AbilityCost
    {
        // Coefficients are provisional. Keep the cost curve separate from the runtime limits.
        internal static void Price(AbilityReport r,string mode)
        {
            r.score=(r.load + r.damage*.26f + r.healing*.6f + r.guard*.35f + r.control*.45f +
                r.distance*.6f + r.changed*.09f + r.destroyed*.22f + r.matter*.2f + r.seconds*.4f +
                r.commands*.025f + r.events*.025f) * (mode=="passive"?1.35f:mode=="toggle"?1.15f:1);
            r.stamina=Mathf.Clamp(Mathf.Ceil(3+Mathf.Sqrt(r.score)*3),4,85);
            r.cooldown=Mathf.Ceil((.35f+r.score*.042f)*10)/10;
        }
    }

    internal enum Op { Bolt, Blast, Beam, Build, Matter, Alter, Force, Stop, Warp, Heal, Guard, Dash,
        Pop, Line, Sound, Shape, Velocity, Remove, Reflect, Buff, Draw, Time, Resize, Move, Physics, Impulse, Rotate, Shade, Spawn, Arm, Repair, Harm, State, Lift, Strike, Figure, Pose, Follow, Emit, Affect, Kick, Flow, Field, Ribbon }

    internal struct AbilityCommand
    {
        internal Op op;
        internal Vector3 at, direction, size;
        internal Vector3 BodyStep(Vector3 velocity,float dt)=>Vector3.ClampMagnitude((velocity+direction*dt)/(1+speed*dt),65);
        internal Aspect aspect;
        internal Medium medium,product;
        internal Process process;
        internal Pattern pattern;
        internal Structure structure;
        internal PathMode motion;
        internal float radius, power, duration, speed, spin;
        internal int count, degrees, id,model;
        internal Color startColor,endColor;
        internal string shape;
        internal float Weight => op switch {
            Op.Ribbon=>1+duration*.5f, Op.Figure=>1+duration*.2f, Op.Emit=>.2f+count*duration*.06f,
            Op.Affect=>duration*(1+Mathf.Abs(1-power)*5),
            Op.Kick=>direction.magnitude*.5f, Op.Flow=>radius*radius+direction.magnitude*.3f,
            Op.Field=>radius*.6f+(direction.magnitude+Mathf.Abs(power)+Mathf.Abs(spin))*.23f,
            Op.Spawn=>power*.35f+(duration==0?26:duration*.3f)+spin*3,
            Op.Arm=>12+radius*.42f+14/duration,Op.Repair=>power*.28f,
            Op.State=>duration*Mathf.Abs(1-power)*(shape is "damage" or "fire"?10:5),
            Op.Lift or Op.Strike=>radius*2+power*.4f,
            Op.Blast=>4+radius*radius*1.4f, Op.Bolt=>4+radius*2+duration*(motion is PathMode.Ricochet or PathMode.Pierce?2:.3f),
            Op.Beam=>6+radius*2, Op.Build=>6+radius*radius*power,
            Op.Matter=>5+count*2, Op.Alter=>1+radius*radius*.5f+(process==Process.Convert?8:0),
            Op.Heal or Op.Guard=>power, Op.Warp or Op.Dash=>10,
            Op.Force or Op.Draw=>1+Mathf.Abs(power)*radius*.09f,
            Op.Time or Op.Stop or Op.Reflect=>2+radius*duration,
            Op.Buff=>power*duration, Op.Shape=>1+duration*.2f,
            _=>.25f
        };
        internal Inscription Spec(Rune kind) => new(kind){
            aspect=aspect, radius=radius, speed=speed, time=duration, strength=power, count=count,
            degrees=degrees, medium=medium, product=product, process=process, pattern=pattern,
            structure=structure, height=power, motion=motion
        };
    }

    internal interface IAbilityWorld
    {
        Vector3 Player {get;}
        Vector3 Aim {get;}
        float Health {get;}
        float Durability(LuaCast owner,int id);
        float State(string name);
        int Target(LuaCast cast,Vector3 at,float range,int nth);
        Vector3? Location(LuaCast cast,int id,bool velocity);
        float Measure(LuaCast cast,int id,string key);
        bool Trace(Vector3 at,Vector3 dir,float range,out Vector3 hit,out Vector3 normal);
        MatterSample? Sample(Vector3 at);
        Vector3? Nearest(Vector3 at,float radius);
        bool Sense(Vector3 at,float radius,Medium medium,Condition condition,int degrees);
        Vector3? Position(LuaCast owner,int id);
        void Apply(LuaCast owner,in AbilityCommand action);
        void End(LuaCast owner);
    }
}
