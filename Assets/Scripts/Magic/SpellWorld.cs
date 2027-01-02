using System.Collections.Generic;
using UnityEngine;

namespace Boxsand.Magic
{
    public sealed partial class SpellWorld : MonoBehaviour
    {
        [SerializeField] SpellBook book;
        [SerializeField] SpellBody bodyPrefab;
        [SerializeField] SpellEffects effects;
        [SerializeField] Transform player;
        [SerializeField] LayerMask solids = 1;
        [SerializeField, Range(12, 256)] int maxBodies = 96;
        [SerializeField, Range(100, 3000)] int operationsPerFrame = 850;
        [SerializeField, Range(4, 32)] int maxDepth = 18;

        readonly List<SpellBody> active = new();
        readonly Stack<SpellBody> pool = new();
        readonly List<Pending> timers = new();
        readonly Dictionary<Inscription, int> counters = new();
        int serial, operations, frame = -1;
        float warningUntil;
        SpellRecipe lastSpell, echo;
        Vector3 lastStep;
        int latestCastId;
        public int Active => active.Count;
        public int Limit => maxBodies;
        public int SolidMask => solids;
        public int SpellMask => solids.value | (1<<4);
        public event System.Action<Vector3,Vector3,Inscription> Contact;
        public delegate bool Sensor(Vector3 center,float radius,Inscription spec,out Vector3 point);
        public Sensor Sense { get; set; }
        internal void Observe(SpellBody body, Vector3 position)
        {
            if(Sense==null)return;
            foreach(var n in body.recipe.nodes)
            {
                if(n.parent!=body.node.id || n.rune!=Rune.Observe)continue;
                if(!Sense(position,body.radius,n,out Vector3 at))
                {
                    body.counts.Remove(n);
                    continue;
                }
                if(body.counts.ContainsKey(n))continue;
                body.counts[n]=1;
                var f=Context(body);
                f.at=at;
                Record($"#{body.serial}   {body.recipe.title} / {n.condition}");
                Children(body.recipe,n,f);
            }
        }
        public int Hits { get; private set; }
        public event System.Action<TrainingTarget, bool> Struck;
        internal event System.Action<float> Warped;
        internal event System.Action<Vector3> CastSound;
        public event System.Action Cleared;
        public event System.Action<Vector3,float,Aspect> Exploded;
        public SpellEffects Effects => effects;
        internal SpellBody PreviewBody=>bodyPrefab;
        internal Mesh PreviewPiece(string form,Aspect aspect)=>Piece(form,aspect);
        public int Chain { get; private set; }
        public float ChainLife => Mathf.Clamp01(1 - (Time.time - lastHit) / 1.65f);
        float lastHit = -10;
        public int Stored { get; private set; }
        public int Frozen { get; private set; }
        public bool Limited => Time.unscaledTime < warningUntil;
        readonly Queue<string> history = new();
        string historyText;
        public string History => historyText ??= string.Join("\n", history);
        void Record(string message)
        {
            if (history.Count == 5) history.Dequeue();
            history.Enqueue(message);
            historyText=null;
        }
        public int Launched => serial;
        // Only the nearest luminous body or a brief impact contributes to the outdoor light grid.
        internal bool TrySpellLight(Vector3 eye,out Vector4 position,out Vector4 color)
        {
            float best=16*16;
            position=color=default;
            var pulse=effects.Pulse;
            if(pulse.enabled){
                Vector3 p=pulse.transform.position;
                float distance=(p-eye).sqrMagnitude;
                if(distance<best){
                    position=new Vector4(p.x,p.y,p.z,1/8f);
                    color=pulse.color.linear*(pulse.intensity*.52f);
                    best=distance;
                }
            }
            foreach(var body in active){
                if(body.dead)continue;
                Vector3 p=body.Position;
                float distance=(p-eye).sqrMagnitude;
                if(distance>=best)continue;
                var a=body.ColorKey;
                var look=body.node.look.Resolve(a);
                if(body.Field?look.area==AreaSkin.Well:look.heart==Heart.Husk)continue;
                float r=Mathf.Min(3.4f,1.8f+2*body.radius);
                position=new Vector4(p.x,p.y,p.z,1/(r*r));
                color=Color.Lerp(look.Dark(a),look.Light(a),.34f).linear*(a is Aspect.Fire or Aspect.Sun?.86f:.44f);
                best=distance;
            }
            if(best>=256)return false;
            color*=Mathf.Clamp01((256-best)/112);
            return true;
        }
        internal bool Exploring;
        internal bool OutOfRange(Vector3 p)=>Exploring?(p-player.position).sqrMagnitude>60*60:p.sqrMagnitude>10000;
        internal void Shift(Vector3 delta)
        {
            lastStep+=delta;
            foreach(var cast in casts)cast.offset+=delta;
            trails.Shift(delta);
            effects.Shift(delta);shapes.Shift(delta);rigs.Shift(delta);motes.Shift(delta);
            foreach(var p in placements)if(p.Alive)p.transform.position+=delta;
            foreach(var b in active)b.Shift(delta);
            for(int i=0;i<timers.Count;i++){
                var item=timers[i];item.frame.at+=delta;item.frame.aim+=delta;timers[i]=item;
            }
        }

        struct Pending
        {
            public SpellRecipe recipe;
            public Inscription node;
            public CastFrame frame;
            public int ownerId, subjectId;
            public float time;
        }

        void Start()
        {
            InitMagic();
            // Warm the pool before the first fan or impact.
            for (int i = 0; i < Mathf.Min(12,maxBodies); i++)
            {
                var body = Instantiate(bodyPrefab,transform);
                body.gameObject.SetActive(false);
                pool.Push(body);
            }
        }

        bool Allow(int depth)
        {
            if (Time.frameCount != frame)
            {
                operations = 0;
                frame = Time.frameCount;
            }
            if (++operations <= operationsPerFrame && depth <= maxDepth) return true;
            warningUntil = Time.unscaledTime + 1.2f;
            return false;
        }

        public void Clear()
        {
            ClearMagic();
            foreach (var b in active) Return(b);
            active.Clear();trails.Clear();
            timers.Clear();
            counters.Clear();
            foreach (var t in TrainingTarget.All) t.ResetHits();
            lastSpell = echo = null;
            effects.Clear();
            Hits = Chain = Stored = Frozen = 0;
            lastHit = -10;
            Cleared?.Invoke();
            history.Clear();
            historyText=null;
            warningUntil = 0;
        }

        public void Cast(SpellRecipe recipe, Vector3 muzzle, Vector3 forward, Vector3 aim)
        {
            if(recipe.Scripted){CastScript(recipe,muzzle,forward,aim,1);return;}
            pendingPull=null;
            echo = lastSpell;
            if (!recipe.nodes.Exists(n => n.rune == Rune.Echo)) lastSpell = recipe;
            Record("시전  ·  " + recipe.title);
            var f = new CastFrame { castId = ++latestCastId, at = muzzle, forward = forward.normalized, aim = aim };
            Signal(Rune.OnCast);
            CastSound?.Invoke(muzzle);
            effects.Cast(muzzle, recipe);
            Publish(recipe,-f.castId,EquippedSlot(recipe),muzzle,f.forward,1);
            Children(recipe, recipe.Root, f);
        }

        public void Signal(Rune kind)
        {
            if(kind==Rune.OnMove)Notify("on_move");else if(kind==Rune.Signal)Notify("on_signal");
            int count = active.Count;
            for (int i = 0; i < count; i++)
                if (!active[i].dead && active[i].frozen <= 0) Fire(active[i], kind);
        }

        internal TrainingTarget Closest(Vector3 at, float distance)
        {
            TrainingTarget best = null;
            float sqr = distance * distance;
            foreach (var t in TrainingTarget.All)
            {
                if(t.Defeated)continue;
                float d = (t.Point - at).sqrMagnitude;
                if (d < sqr) { sqr = d; best = t; }
            }
            return best;
        }

        void Strike(TrainingTarget target, bool direct, Aspect color,Vector3 point,Vector3 direction,bool sustainedHit=false,EffectStyle look=default,bool flash=true)
        {
            if(target.Defeated)return;
            Hits++;
            Chain = ChainLife > 0 ? Chain + 1 : 1;
            lastHit = Time.time;
            target.Strike(direct,direction);
            effects.Confirm(target.Mobile?point:target.Point, color, direct, target.Mobile,direction,sustainedHit,look,flash);
            if(target.Mobile&&target.TryGetComponent<EnemyMotor>(out var enemy))enemy.SpellHit(target,direct);
            Struck?.Invoke(target, direct);
        }

        CastAudio Sounds=>effects.Audio.Spells;

        void Cue(in AbilityCommand cmd){
            if(!SpellCue.Describe(cmd,out var cue))return;
            cue.Show(effects.Next());
            SpellCue.Spray(motes,transform,cmd);
        }

        internal void Impact(RaycastHit contact, Inscription node,Vector3 forward,SpellBody body=null,
            SoundEvent kind=SoundEvent.Hit)
        {
            var at=contact.point;
            var hit=contact.collider;
            var color=node.aspect;
            if(hit.TryGetComponent<Construct>(out var placed))placed.Damage(14);
            var target = hit.GetComponentInParent<TrainingTarget>();
            Layer surface=target?Layer.Metal:Layer.Rock;
            if(!target && hit.gameObject.layer==4)surface=Layer.Water;
            else if(!target && hit.GetComponentInParent<Boxsand.Environment.VoxelTerrain>() is { } terrain)
                surface=terrain.ImpactLayer(at,contact.normal);
            if(!target&&Exploring&&sampleAt?.Invoke(at-contact.normal*.08f) is MatterSample matter){
                surface=matter.kind switch{
                    Medium.Water=>Layer.Water,Medium.Sand or Medium.Powder=>Layer.Dust,
                    Medium.Wood=>Layer.Wood,Medium.Metal=>Layer.Metal,_=>surface};
            }
            Sounds.Play(kind,at,node,body,surface:surface);
            motes.Impact(transform,at,contact.normal,color,node.look,target?Layer.Count:surface);
            effects.Contact(at,contact.normal,color,node.look);
            Contact?.Invoke(at,forward,node);
            if (target) Strike(target, true, color,at,forward,look:node.look,flash:false);
        }

        internal void Finish(SpellBody b)
        {
            if (b.dead) return;
            b.dead = true;
            ScriptContact(b,b.Position,true);
            Fire(b, Rune.Expire);
            foreach (var extra in b.injections) Children(extra.recipe, extra.node, Context(b));
            if (b.Field)
            {
                effects.Pop(b.Position,b.ColorKey,b.radius,false,b.node.look);
                Sounds.Play(SoundEvent.Close,b.Position,b.node,b);
            }
        }

        internal void Fire(SpellBody b, Rune kind, SpellBody subject = null, Vector3? point = null)
        {
            foreach (var n in b.recipe.nodes)
                if (n.parent == b.node.id && n.rune == kind) RunEvent(b, n, subject, point);
        }

        CastFrame Context(SpellBody b) => new CastFrame
        {
            owner = b, castId = b.castId, forward = b.direction, aim = b.aim, at = b.Position, depth = b.depth
        };

        internal void RunEvent(SpellBody b, Inscription n, SpellBody subject = null, Vector3? point = null)
        {
            var f = Context(b);
            f.subject = subject;
            if(point.HasValue)f.at=point.Value;
            if (subject) { f.at = subject.Position; f.forward = subject.direction; }
            Record($"#{b.serial}   {b.recipe.title} / {n.rune}");
            Children(b.recipe, n, f);
        }

        readonly SpellTrails trails=new();
        void Return(SpellBody b)
        {
            b.Recycle();
            pool.Push(b);
        }

        void LateUpdate()
        {
            CheckBeam();
            if (Time.deltaTime <= 0)
            {
                Sounds.Update(active,player,true);
                return;
            }
            if ((player.position - lastStep).sqrMagnitude > 1)
            {
                lastStep = player.position;
                Signal(Rune.OnMove);
            }
            StepMagic(Mathf.Min(Time.deltaTime,.1f));
            int steps = Mathf.Clamp(Mathf.CeilToInt(Time.deltaTime * 60), 1, 6);
            float dt = Mathf.Min(Time.deltaTime, .1f) / steps;
            for (int step = 0; step < steps; step++) Simulate(dt);
            trails.Render(transform);
            Sounds.Update(active,player,false);
        }

        void OnDisable()
        {
            ClearMagic();trails.Hide();
            if(effects && effects.Audio!=null)Sounds.Clear();
        }

        void Simulate(float dt)
        {
            trails.Advance(dt);
            for (int i = timers.Count - 1; i >= 0; i--)
            {
                var item = timers[i];
                item.time -= dt;
                if (item.time > 0) { timers[i] = item; continue; }
                timers.RemoveAt(i);
                var f = item.frame;
                if (f.owner && (f.owner.dead || f.owner.serial != item.ownerId)) f.owner = null;
                if (f.subject && (f.subject.dead || f.subject.serial != item.subjectId)) f.subject = null;
                Children(item.recipe, item.node, f);
            }

            int count = active.Count;
            for (int i = 0; i < count; i++)
            {
                var b = active[i];
                if (!b.dead) b.Tick(this, dt);
            }
            for (int i = 0; i < count; i++)
            {
                var field = active[i];
                if (!field.Field || field.dead) continue;
                for (int j = 0; j < count; j++)
                {
                    var other = active[j];
                    if (other.Field || other.dead || other.parentId == field.serial || field.visitors.Contains(other.serial)) continue;
                    // Include the swept segment so quick shots cannot skip a thin field.
                    Vector3 line = other.Position - other.previous;
                    float t = Mathf.Clamp01(Vector3.Dot(field.Position - other.previous, line) / (line.sqrMagnitude + .00001f));
                    if ((other.previous + t * line - field.Position).sqrMagnitude > field.radius * field.radius) continue;
                    field.visitors.Add(other.serial);
                    Fire(field, Rune.Enter, other);
                }
            }
            Stored = Frozen = 0;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var b = active[i];
                if (b.dead) { Return(b); active.RemoveAt(i); }
                else
                {
                    Stored += b.memory.Count;
                    if (b.frozen > 0) Frozen++;
                }
            }
        }
    }
}
