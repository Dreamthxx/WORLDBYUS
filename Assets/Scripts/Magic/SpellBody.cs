using System.Collections.Generic;
using UnityEngine;

namespace Boxsand.Magic
{
    // A live spell keeps its source recipe even when the player edits a later version.
    public sealed class SpellBody : MonoBehaviour
    {
        [SerializeField] SpellVisual visual;
        internal SpellVisual Display=>visual;
        internal Material CoreMaterial=>visual.CoreMaterial;
        internal LuaCast script;
        internal int handle;
        internal AbilityCommand physicsSpec;
        internal float rate=1,rateLeft;
        internal SpellRecipe recipe;
        internal Inscription node;
        internal Vector3 direction, previous, aim, pivot;
        internal float speed, age, frozen, radius;
        internal int depth, serial, parentId, castId;
        internal bool dead;
        internal readonly HashSet<int> visitors = new();
        internal readonly HashSet<Collider> pierced = new();
        internal readonly List<Payload> injections = new();
        internal readonly List<Payload> memory = new();
        internal readonly Dictionary<Inscription,int> counts = new();
        internal Vector3 Position => transform.position;
        internal bool Field => node.rune == Rune.Field;
        internal Aspect ColorKey => node.aspect;
        Vector3 orbit;
        bool close, sensor;
        int passes, rebounds;
        float lifetime;

        internal void Launch(SpellRecipe source, Inscription spec, CastFrame frame, int id,SpellTrails trails)
        {
            recipe = source;
            node = spec;
            sensor=false;
            foreach(var n in source.nodes)if(n.parent==spec.id && n.rune==Rune.Observe)sensor=true;
            serial = id;
            castId = frame.castId;
            parentId = frame.owner ? frame.owner.serial : -1;
            depth = frame.depth;
            speed = spec.Speed;
            radius = spec.Radius;
            lifetime = spec.Lifetime;
            passes = spec.Bonus(Boost.Pierce);
            rebounds = spec.Bonus(Boost.Bounce);
            direction = frame.forward;
            aim = frame.aim;
            age = frozen = 0;
            close = dead = false;
            previous = pivot = frame.at;
            orbit = direction * 1.7f;
            transform.position = frame.at;
            if (!Field && spec.motion == PathMode.Orbit) transform.position += orbit;
            visual.Begin(spec.aspect,Field,radius,spec.look,trails,direction);
        }

        internal void Shift(Vector3 delta)
        {
            transform.position+=delta;aim+=delta;previous+=delta;pivot+=delta;
        }

        internal void Recycle()
        {
            visual.LeaveTrail();
            visitors.Clear();
            counts.Clear();
            memory.Clear();
            injections.Clear();
            pierced.Clear();
            script=null;handle=0;physicsSpec=default;rate=1;rateLeft=0;
            recipe = null;
            node = null;
            gameObject.SetActive(false);
        }

        internal void Tick(SpellWorld world, float dt)
        {
            previous = Position;
            if(rateLeft>0){rateLeft-=dt;dt*=rate;if(dt<=0)return;}
            if (frozen > 0)
            {
                frozen -= dt;
                if(frozen<=0)world.Effects.Audio.Spells.Play(SoundEvent.Resume,Position,node,this);
                return;
            }
            float before = age;
            age += dt;
            if (!Field) Travel(world, dt);
            if (dead) return;
            if(sensor && (!Field || before==0 || (int)(before*10)!=(int)(age*10)))world.Observe(this,Position);
            if(Field)visual.Stored(memory.Count);
            visual.Animate(age, direction, radius);
            bool nearby = false;
            foreach (var n in recipe.nodes)
            {
                if (n.parent != node.id) continue;
                switch (n.rune)
                {
                    case Rune.After when before < n.time && age >= n.time:
                    case Rune.Pulse when (int)(before / n.time) != (int)(age / n.time):
                        world.RunEvent(this, n);
                        break;
                    case Rune.Near:
                        if (world.Closest(Position, n.radius))
                        {
                            nearby = true;
                            if (!close) world.RunEvent(this, n);
                        }
                        break;
                }
            }
            close = nearby;
            if (age >= lifetime || world.OutOfRange(Position)) world.Finish(this);
        }

        void Travel(SpellWorld world, float dt)
        {
            switch (node.motion)
            {
                case PathMode.Seek:
                    var enemy = world.Closest(Position, 40);
                    if (enemy) direction = Vector3.RotateTowards(direction, (enemy.Point - Position).normalized, dt * 6, 0);
                    break;
                case PathMode.Accelerate: speed = Mathf.Min(100, speed + dt * 17); break;
                case PathMode.Falling:
                    var velocity = direction * speed + Vector3.down * (12 * dt);
                    speed = velocity.magnitude;
                    direction = velocity.normalized;
                    break;
            }
            if(physicsSpec.power>0){
                var v=physicsSpec.BodyStep(direction*speed,dt);
                speed=v.magnitude;direction=v.normalized;
            }
            Vector3 next = Position + direction * (speed * dt);
            if (node.motion == PathMode.Orbit)
            {
                next = pivot + Quaternion.AngleAxis(age * speed * 20, Vector3.up) * orbit;
                direction = (next - Position).normalized;
            }

            Vector3 delta = next - Position;
            if (delta.sqrMagnitude < .000001f) return;
            if (Physics.SphereCast(Position, radius, delta.normalized, out var hit, delta.magnitude,
                world.SpellMask, QueryTriggerInteraction.Ignore))
            {
                transform.position = hit.point + hit.normal * (radius + .025f);
                if (pierced.Contains(hit.collider)) { transform.position=next; return; }
                if (node.motion == PathMode.Pierce || passes>0) pierced.Add(hit.collider);
                if(sensor)world.Observe(this,hit.point);
                var kind=node.motion==PathMode.Ricochet || rebounds>0 ? SoundEvent.Bounce :
                    node.motion==PathMode.Pierce || passes>0 ? SoundEvent.Pierce : SoundEvent.Hit;
                world.Impact(hit,node,direction,this,kind);
                world.ScriptContact(this,hit.point,false,hit.collider,hit.normal);
                world.Fire(this, Rune.Hit, point:hit.point);
                if (node.motion == PathMode.Ricochet || rebounds>0)
                {
                    if (rebounds>0) rebounds--;
                    direction = Vector3.Reflect(direction, hit.normal);
                    if(physicsSpec.power>0)speed*=physicsSpec.spin;
                    world.Fire(this, Rune.Bounce);
                    return;
                }
                if (passes>0) passes--;
                else if (node.motion != PathMode.Pierce)
                {
                    world.Finish(this);
                    return;
                }
            }
            transform.position = next;
        }
    }

    internal struct CastFrame
    {
        public Vector3 at, forward, aim;
        public SpellBody owner, subject;
        public int depth, castId;
    }

    internal struct Payload
    {
        public SpellRecipe recipe;
        public Inscription node;
        public Vector3 direction;
        public float speed, radius;
        public Payload[] effects;
    }
}
