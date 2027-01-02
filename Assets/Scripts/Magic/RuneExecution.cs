using UnityEngine;

namespace Boxsand.Magic
{
    public sealed partial class SpellWorld
    {
        void Children(SpellRecipe recipe, Inscription parent, CastFrame f)
        {
            f.depth++;
            foreach (var node in recipe.nodes)
            {
                if (node.parent != parent.id) continue;
                if (!Allow(f.depth)) return;
                Execute(recipe, node, f);
            }
        }

        SpellBody Launch(SpellRecipe recipe, Inscription n, CastFrame f)
        {
            if (active.Count >= maxBodies)
            {
                warningUntil = Time.unscaledTime + 1;
                return null;
            }
            var b = pool.Count == 0 ? Instantiate(bodyPrefab, transform) : pool.Pop();
            b.gameObject.SetActive(true);
            b.Launch(recipe, n, f, ++serial,trails);
            active.Add(b);
            // Snapshot the launch, not the moving body's age. A scheduled
            // follow-up survives impacts, freezing and recycling of this body.
            foreach(var link in recipe.nodes)
            {
                if(link.parent!=n.id || link.rune!=Rune.Delay)continue;
                if(!Allow(f.depth+1))break;
                if(link.time==0)RunEvent(b,link);
                else Schedule(recipe,link,Context(b),link.time);
            }
            return b;
        }

        void Schedule(SpellRecipe recipe, Inscription n, CastFrame f, float delay)
        {
            if (timers.Count >= maxBodies * 3)
            {
                warningUntil = Time.unscaledTime + 1;
                return;
            }
            timers.Add(new Pending { recipe = recipe, node = n, frame = f, time = delay,
                ownerId = f.owner ? f.owner.serial : -1, subjectId = f.subject ? f.subject.serial : -1 });
        }

        void Execute(SpellRecipe recipe, Inscription n, CastFrame f)
        {
            SpellBody owner = f.owner;
            SpellBody guest = f.subject && !f.subject.dead ? f.subject : null;
            SpellBody source = guest ? guest : owner;
            switch (n.origin)
            {
                case Origin.Player: f.at = player.position + Vector3.up * 1.32f; break;
                case Origin.Aim: f.at = f.aim; break;
                case Origin.Above: f.at = f.aim + Vector3.up * 8; f.forward = Vector3.down; break;
            }

            switch (n.rune)
            {
                case Rune.Matter:
                case Rune.Alter:
                case Rune.Flood:
                case Rune.Build:
                    Sounds.Play(SoundEvent.Matter,f.at,n);
                    Contact?.Invoke(f.at,f.forward,n);
                    Cue(new AbilityCommand{
                        op=n.rune==Rune.Alter?Op.Alter:n.rune==Rune.Build?Op.Build:Op.Matter,
                        at=f.at,aspect=n.aspect,radius=n.Radius,process=n.process,medium=n.medium,
                        pattern=n.pattern,look=n.look,direction=f.forward});
                    break;
                case Rune.Field:
                    if (n.origin == Origin.Here && !owner) f.at += f.forward * 3.35f;
                    Contact?.Invoke(f.at,f.forward,n);
                    var field=Launch(recipe,n,f);
                    if(field)Sounds.Play(SoundEvent.Field,f.at,n,field,recipe.Root.Faster);
                    break;
                case Rune.Bolt:
                    int shots=n.Shots;
                    Vector3 up=Mathf.Abs(f.forward.y)>.96f?Vector3.right:Vector3.up;
                    for(int i=0;i<shots;i++)
                    {
                        if(i>0 && !Allow(f.depth))break;
                        var ray=f;
                        if(shots>1) ray.forward=Quaternion.AngleAxis((i-(shots-1)*.5f)*6,up)*f.forward;
                        var bolt=Launch(recipe,n,ray);
                        if(!bolt)break;
                        RuneAttack(recipe,n,ray,Op.Bolt);
                        Sounds.Play(SoundEvent.Bolt,f.at,n,bolt,recipe.Root.Faster);
                    }
                    break;
                case Rune.Blast:
                    RuneAttack(recipe,n,f,Op.Blast);
                    Sounds.Play(SoundEvent.Blast,f.at,n);
                    if(!effects.Explosion(f.at,n.aspect,n.Radius,n.look))
                        motes.Impact(transform,f.at,Vector3.up,n.aspect,n.look);
                    Contact?.Invoke(f.at,f.forward,n);
                    ImpactPlacements(f.at,n.Radius);
                    Exploded?.Invoke(f.at,n.Radius,n.aspect);
                    foreach (var t in TrainingTarget.All)
                        if (Vector3.Distance(t.Point, f.at) < n.Radius + .75f) Strike(t, false, n.aspect,t.Point,t.Point-f.at,look:n.look,flash:(t.Point-f.at).sqrMagnitude>.64f);
                    break;
                case Rune.Beam:
                    RuneAttack(recipe,n,f,Op.Beam);
                    Sounds.Play(SoundEvent.Beam,f.at,n,rapid:recipe.Root.Faster);
                    Vector3 end = f.at + f.forward * 65;
                    if (Physics.SphereCast(f.at, n.Radius * .5f, f.forward, out var hit, 65, SpellMask, QueryTriggerInteraction.Ignore))
                    {
                        end = hit.point;
                        Impact(hit,n,f.forward);
                    }
                    effects.Line(f.at,end,n.aspect,n.Radius,n.look);
                    break;
                case Rune.Warp:
                    Vector3 destination = Exploring ? f.aim+Vector3.up*.22f : Vector3.ClampMagnitude(Vector3.ProjectOnPlane(f.aim, Vector3.up), 12);
                    if(Exploring && (destination-player.position).sqrMagnitude>52*52)break;
                    if (!Physics.CheckCapsule(destination + Vector3.up * .48f, destination + Vector3.up * 1.42f, .42f, solids))
                    {
                        Sounds.Play(SoundEvent.Warp,player.position+Vector3.up,n);
                        effects.Pop(player.position + Vector3.up, n.aspect, 1.4f,false);
                        var motor = player.GetComponent<CharacterController>();
                        var previous=player.position;
                        motor.enabled = false;
                        player.position = destination + Vector3.up * .05f;
                        wizard.Moved();
                        motor.enabled = true;
                        Warped?.Invoke(Vector3.Distance(previous,player.position));
                        effects.Pop(player.position + Vector3.up, n.aspect, 1.4f,false);
                    }
                    break;
                case Rune.Fan:
                    for (int i = 0; i < n.count; i++)
                    {
                        var child = f;
                        float a = n.angle >= 359 ? 360f * i / n.count :
                            n.count == 1 ? 0 : n.angle * (i / (n.count - 1f) - .5f);
                        child.forward = Quaternion.AngleAxis(a, Mathf.Abs(f.forward.y) > .96f ? Vector3.right : Vector3.up) * f.forward;
                        Children(recipe, n, child);
                    }
                    break;
                case Rune.Track:
                    var nearest = Closest(f.at, 60);
                    if (nearest)
                    {
                        f.aim = nearest.Point;
                        f.forward = (f.aim - f.at).normalized;
                        if (f.forward.sqrMagnitude > 0) Children(recipe, n, f);
                    }
                    break;
                case Rune.Chance:
                    if (Random.value < n.strength) Children(recipe, n, f);
                    break;
                case Rune.Every:
                    var table = owner ? owner.counts : counters;
                    table.TryGetValue(n, out int value);
                    table[n] = (value + 1) % n.count;
                    if (table[n] == 0) Children(recipe, n, f);
                    break;
                case Rune.Delay:
                    if(n.time==0)Children(recipe,n,f);
                    else Schedule(recipe,n,f,n.time);
                    break;
                case Rune.Repeat:
                    Children(recipe, n, f);
                    for (int i = 1; i < n.count; i++) Schedule(recipe, n, f, i * n.time);
                    break;
                case Rune.Invoke:
                case Rune.Echo:
                case Rune.Recur:
                    var other = n.rune == Rune.Invoke ? book.Lookup(n.link) : n.rune == Rune.Echo ? echo : recipe;
                    if (other != null) Children(other, other.Root, f);
                    break;
                case Rune.Copy:
                    if (!source || source.Field) break;
                    f.forward = Quaternion.AngleAxis(n.angle, Vector3.up) * source.direction;
                    var copy = Launch(source.recipe, source.node, f);
                    if (copy)
                    {
                        effects.Pop(copy.Position,owner?owner.ColorKey:copy.ColorKey,.61f,false);
                        copy.speed = source.speed;
                        copy.radius = source.radius;
                        copy.injections.AddRange(source.injections);
                        Sounds.Play(SoundEvent.Bolt,copy.Position,copy.node,copy);
                    }
                    break;
                case Rune.Capture:
                    if (!guest || !owner || owner.memory.Count >= 24) break;
                    owner.memory.Add(new Payload {
                        recipe = guest.recipe, node = guest.node, direction = guest.direction,
                        speed = guest.speed, radius = guest.radius, effects = guest.injections.ToArray()
                    });
                    Sounds.Play(SoundEvent.Capture,guest.Position,guest.node,guest);
                    effects.Pop(guest.Position, owner.ColorKey, .55f,false);
                    guest.dead = true;
                    break;
                case Rune.Release:
                    if (!owner) break;
                    for (int i = 0; i < owner.memory.Count; i++)
                    {
                        var payload = owner.memory[i];
                        float offset = (i - (owner.memory.Count - 1) / 2f) * Mathf.Min(11, 130f / owner.memory.Count);
                        f.forward = Quaternion.AngleAxis(offset, Vector3.up) * payload.direction;
                        var restored = Launch(payload.recipe, payload.node, f);
                        if (restored)
                        {
                            restored.speed = payload.speed;
                            restored.radius = payload.radius;
                            restored.injections.AddRange(payload.effects);
                            Sounds.Play(SoundEvent.Release,restored.Position,restored.node,restored);
                        }
                    }
                    owner.memory.Clear();
                    break;
                case Rune.Freeze:
                    if (guest)
                    {
                        guest.frozen = n.time;
                        effects.Pop(guest.Position,Aspect.Frost,.83f,false);
                        Sounds.Play(SoundEvent.Freeze,guest.Position,guest.node,guest);
                    }
                    break;
                case Rune.Reflect:
                    if (guest)
                    {
                        guest.direction = -guest.direction;
                        effects.Pop(guest.Position,guest.ColorKey,.81f,false);
                        Sounds.Play(SoundEvent.Reflect,guest.Position,guest.node,guest);
                    }
                    break;
                case Rune.Erase:
                    if (guest)
                    {
                        effects.Pop(guest.Position,guest.ColorKey,.43f,false,new EffectStyle{bloom=Bloom.Fold});
                        guest.dead = true;
                        Sounds.Play(SoundEvent.Erase,guest.Position,guest.node,guest);
                    }
                    break;
                case Rune.Infuse:
                    if (guest && guest.injections.Count < 6)
                    {
                        effects.Pop(guest.Position,owner?owner.ColorKey:guest.ColorKey,.94f,false);
                        guest.injections.Add(new Payload { recipe = recipe, node = n });
                        Sounds.Play(SoundEvent.Infuse,guest.Position,guest.node,guest);
                    }
                    break;
                case Rune.Pull:
                    if (!owner) break;
                    bool pulled=false;
                    foreach (var b in active)
                    {
                        if (b.Field || b.dead || b.frozen > 0) continue;
                        var delta = owner.Position - b.Position;
                        if (delta.magnitude < owner.radius * 2.5f)
                        {
                            b.direction = Vector3.RotateTowards(b.direction, delta.normalized, n.strength * .1f, 0);
                            pulled=true;
                        }
                    }
                    if(pulled)Sounds.Play(SoundEvent.Pull,owner.Position,owner.node,owner);
                    break;
                case Rune.Amplify:
                    if (guest)
                    {
                        effects.Pop(guest.Position,guest.ColorKey,.72f,false,new EffectStyle{bloom=Bloom.Corona});
                        guest.radius = Mathf.Clamp(guest.radius * n.strength, .04f, 2.5f);
                        guest.speed = Mathf.Clamp(guest.speed * n.strength, .1f, 100);
                        Sounds.Play(SoundEvent.Amplify,guest.Position,guest.node,guest);
                    }
                    break;
            }
        }
    }
}
