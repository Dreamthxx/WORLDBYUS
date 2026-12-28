#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using Boxsand;
using Boxsand.Environment;
using Boxsand.Frontier;
using Boxsand.Magic;
using UnityEngine;
using Grid=Boxsand.Frontier.Grid;
using static UnityEngine.Vector3;

public sealed partial class MatterProbe
{
    sealed class Stationary : IEntityController { public EntityInput Read()=>default; }
    sealed class Crossing : IEntityController
    {
        internal Vector3 motion;
        public EntityInput Read()=>new(){velocity=motion};
    }
    IEnumerator EncounterChecks(Vector3 center,OrbitCamera orbit)
    {
        var stats=new GoblinStats();
        WolfAgent Wolf(Vector3 pos){
            var m=new WolfPack().members[0];
            m.home=m.position=pos;
            m.actor=new GameObject("test wolf").AddComponent<WolfAgent>();
            m.actor.Setup(walker,spells,m,zero);
            return m.actor;
        }
        HerbivoreAgent Animal(Vector3 pos){
            var m=new GrazerHerd(default,true).members[0];
            m.home=m.position=pos;
            m.actor=new GameObject("test rabbit").AddComponent<HerbivoreAgent>();
            m.actor.Setup(walker,spells,m,zero);
            return m.actor;
        }
        GoblinAgent Guard(GoblinPack pack,int slot,Vector3 pos,GoblinRole role){
            var m=pack.members[slot];
            m.home=m.position=pos;m.role=role;m.hp=stats.Health(role);
            m.actor=GoblinRig.Spawn(role).gameObject.AddComponent<GoblinAgent>();
            m.actor.Setup(walker,spells,orbit,stats,m,zero);
            return m.actor;
        }
        void Remove(EnemyMotor actor){
            actor.gameObject.SetActive(false);
            Object.Destroy(actor.gameObject);
        }

        var source=Wolf(center+left*7);
        var close=Animal(center+left*4+forward*4);
        var midway=Animal(center+right*3);
        var far=Animal(center+right*6+back*5);
        Physics.SyncTransforms();
        source.ReceiveBlow(2,right,false);
        Check(close.Fleeing&&!midway.Fleeing&&!far.Fleeing,"impact heard at 5m but not 10m or 14m");
        source.ReceiveBlow(100,right,false);
        Check(midway.Fleeing&&!far.Fleeing,"death heard at 10m but not 14m");
        Remove(source);Remove(close);Remove(midway);Remove(far);

        var sentry=Guard(new GoblinPack(1,zero),0,center,GoblinRole.Brawler);
        sentry.Watch(true);
        sentry.ReceiveBlow(5,forward,false);
        Check(sentry.Watching&&!Member<bool>(sentry,"alerted"),"stray blow does not reveal player");
        sentry.SpellHit(sentry.GetComponent<TrainingTarget>(),true);
        Check(!sentry.Watching&&Member<bool>(sentry,"alerted")&&Distance(sentry.LastKnown,walker.transform.position)>10,
            "player hit raises alarm without revealing hidden caster");
        Remove(sentry);

        foreach(var role in new[]{GoblinRole.Slinger,GoblinRole.Shield}){
            var unit=new GoblinPack(2,zero);
            var lead=Guard(unit,0,center,role);
            var wolf=Wolf(center+forward*(role==GoblinRole.Shield?3:7));
            wolf.Control(new Stationary());
            Physics.SyncTransforms();
            for(int i=0;i<9;i++)yield return null;
            var ray=new Ray(lead.transform.position+up*.6f+back*2,forward);
            Check(lead.Sees&&lead.Decision.Contains("열세")&&lead.transform.position.z<center.z-.1f,
                $"{role} backs away alone, {lead.Decision}");
            Check(SpellWorkshop.TargetDetails(ray).Contains(lead.Decision),"F1 ray identifies selected unit and reason");
            var second=Guard(unit,1,center+right*4+back*6,GoblinRole.Shield);
            // Keep the supporting goblin in sight range but out of the line of fire.
            second.transform.rotation=Quaternion.LookRotation(back);
            Physics.SyncTransforms();
            int turns=0;
            bool previous=false,engaged=false;
            for(int i=0;i<150&&wolf.Health==WolfAgent.Life;i++){
                yield return null;
                bool tracking=Member<WolfAgent>(lead,"rival")==wolf;
                if(tracking!=previous)turns++;
                previous=tracking;
                engaged|=lead.Move is GoblinMove.Sling or GoblinMove.Thrust;
            }
            // Five seconds to commit. A thrust begun at the deadline still has
            // its own 0.41-0.64 s contact window. Do not allow a new attempt.
            for(int i=0;i<20&&wolf.Health==WolfAgent.Life&&lead.Move==GoblinMove.Thrust;i++)yield return null;
            Check(engaged&&turns<=4&&wolf.Health==WolfAgent.Life-(role==GoblinRole.Shield?stats.spear:stats.sling),
                $"{role} takes initiative with support, attack={engaged}, target changes={turns}, wolf hp={wolf.Health}, action={lead.Move}");
            Remove(lead);Remove(second);Remove(wolf);
        }

        var cautious=Wolf(center);
        var sample=spells.sampleAt;
        try{
            spells.sampleAt=at=>at.z>center.z+.55f&&at.z<center.z+2.5f?
                new MatterSample(Medium.Wood,500,zero,fire:true):null;
            for(int i=0;i<16;i++)yield return null;
            Check(cautious.Action==MotionId.Fear&&cautious.transform.position.z<center.z-.8f,
                "wolf turns away from burning route");
        }finally{spells.sampleAt=sample;Remove(cautious);}

        int launches=0,hits=0;
        foreach(float lateral in new[]{.25f,-.25f,.6f,-.6f,1.4f,-1.4f,2.6f,-2.6f}){
            var hunter=Wolf(center);
            var target=Animal(center+forward*3);
            var driver=new Crossing{motion=right*lateral};
            target.Control(driver);
            Physics.SyncTransforms();
            for(int t=0;t<75&&hunter.Action!=MotionId.Pounce;t++)yield return null;
            if(hunter.Action==MotionId.Pounce&&target.Travel.sqrMagnitude>.01f)launches++;
            for(int t=0;t<35&&target.Health>0;t++)yield return null;
            if(target.Health==0)hits++;
            Remove(hunter);Remove(target);
        }
        Check(launches==8&&hits>0,$"moving prey lateral speed 0.25-2.6 m/s, first pounce hits={hits}/{launches}");

        var tracker=Wolf(center+back*6);
        var goal=Animal(center+forward*3);
        var alternate=Animal(center+right*4+forward*4);
        var team=tracker.Member.pack;
        goal.Control(new Stationary());alternate.Control(new Stationary());
        Physics.SyncTransforms();
        for(int i=0;i<6;i++)yield return null;
        bool held=team.prey==goal;
        alternate.Shift(left*2+back*5);
        Physics.SyncTransforms();
        for(int i=0;i<12;i++){yield return null;held&=team.prey==goal;}
        Check(held,"target hold resists closer distraction");
        Remove(goal);Remove(alternate);
        var body=tracker.GetComponent<CharacterController>();
        body.enabled=false;tracker.transform.position=center+forward;body.enabled=true;tracker.Moved();
        for(int i=0;i<210;i++)yield return null;
        Check(!team.prey&&!tracker.Sees&&Distance(tracker.transform.position,tracker.Member.home)<3.6f,
            $"lost prey returns hunter to patrol area, distance={Distance(tracker.transform.position,tracker.Member.home):F2}");
        Remove(tracker);
    }
    IEnumerator EcologyTrial()
    {
        portal=FindFirstObjectByType<RangeGate>();
        walker=FindFirstObjectByType<HumanMotor>();
        spells=FindFirstObjectByType<SpellWorld>();
        var orbit=FindFirstObjectByType<OrbitCamera>();
        FindFirstObjectByType<LabControls>().HitPause=false;
        var library=new WorldLibrary(Path.Combine(Application.temporaryCachePath,"EcologyTrial"));
        var slot=library.Create("초식동물",1957);
        portal.EnterWorld(slot);
        for(int t=0;t<320&&(walker.WaitingForGround||t<45);t++)yield return null;
        var field=portal.expedition;
        var map=field.store.map;
        Vector3 Origin()=>(Vector3)field.store.anchor*Grid.Step;
        // Isolate the encounter above the loaded surface. Keep the human out
        // of sight, and do not add these fixtures to the expedition save.
        var center=walker.transform.position+up*24;
        var platform=new GameObject("ecology floor");
        platform.transform.position=center+down*.5f;
        platform.AddComponent<BoxCollider>().size=new Vector3(25,1,25);
        var pack=new WolfPack();
        var m=pack.members[0];
        m.home=m.position=center+up*.06f;
        var hunter=m.actor=new GameObject("hunter").AddComponent<WolfAgent>();
        hunter.Setup(walker,spells,m,zero);
        var herd=new GrazerHerd(default,true){watching=true};
        var prey=herd.members[0];
        prey.home=prey.position=m.position+forward*3;
        var rabbitAgent=prey.actor=new GameObject("prey").AddComponent<HerbivoreAgent>();
        rabbitAgent.Setup(walker,spells,prey,zero);
        var wall=new GameObject("sight barrier");
        wall.transform.position=center+up+forward*1.5f;
        wall.AddComponent<BoxCollider>().size=new Vector3(18,3,.3f);
        Physics.SyncTransforms();
        for(int t=0;t<12;t++)yield return null;
        Check(!hunter.Sees&&rabbitAgent.Health==12,"sight blocked by wall");
        var ear=center+up;
        Check(!CombatAwareness.Audible(ear,center+forward*3,5)&&
            CombatAwareness.Audible(ear,center+forward*3,7),"wall attenuates sound");
        Check(!CombatAwareness.Visible(ear,forward,ear+forward*3,10,null,.37f),"sight requires clear line");
        wall.SetActive(false);
        Check(CombatAwareness.Audible(ear,center+forward*3,5)&&
            CombatAwareness.Visible(ear,forward,ear+forward*3,10,null,.37f)&&
            !CombatAwareness.Visible(ear,back,ear+forward*3,10,null,.37f),"unobstructed hearing and directional sight");
        rabbitAgent.transform.LookAt(new Vector3(hunter.transform.position.x,rabbitAgent.transform.position.y,hunter.transform.position.z));
        herd.watching=false;
        var health=walker.Vitals.Health;
        for(int t=0;t<18&&!rabbitAgent.Fleeing;t++)yield return null;
        Check(rabbitAgent.Fleeing,"rabbit flees predator");
        rabbitAgent.Control(new Stationary());
        hunter.transform.LookAt(new Vector3(rabbitAgent.transform.position.x,hunter.transform.position.y,rabbitAgent.transform.position.z));
        for(int t=0;t<15&&pack.prey!=rabbitAgent;t++)yield return null;
        var seenAt=pack.mark;
        var expires=pack.memory;
        wall.SetActive(true);
        rabbitAgent.Shift(right*2);
        Physics.SyncTransforms();
        for(int t=0;t<12;t++)yield return null;
        Check(expires>Time.time&&pack.mark==seenAt&&!hunter.Sees&&pack.memory==expires&&hunter.Action!=MotionId.Pounce,
            "barrier stops takeoff and pursuit uses only last sighting behind cover");
        for(int t=0;t<80;t++)yield return null;
        Check(pack.prey==null&&pack.memory<Time.time&&rabbitAgent.Health==12,"lost target expires without a blind attack");
        wall.SetActive(false);Object.Destroy(wall);
        rabbitAgent.Shift(-right*2);
        hunter.transform.LookAt(new Vector3(rabbitAgent.transform.position.x,hunter.transform.position.y,rabbitAgent.transform.position.z));
        bool chased=false;
        for(int t=0;t<180&&rabbitAgent.Health>0;t++){
            yield return null;
            chased|=pack.prey==rabbitAgent;
        }
        Check(chased&&rabbitAgent.Health==0&&pack.prey==null&&pack.huntAfter>Time.time&&walker.Vitals.Health==health,
            $"bite and hunt cooldown, chased={chased} victim={rabbitAgent.Health} distance={Distance(hunter.transform.position,rabbitAgent.transform.position)}");
        foreach(var go in new[]{hunter.gameObject,rabbitAgent.gameObject}){go.SetActive(false);Object.Destroy(go);}
        var encounters=EncounterChecks(center+up*.06f,orbit);
        while(encounters.MoveNext())yield return encounters.Current;
        // Three pairs, two wolf packs and two patrols share a small area.
        var encounter=new MixedEncounter(walker,spells,orbit,center);
        var actors=encounter.actors;
        var groups=encounter.groups;
        var wolves=encounter.wolves;
        var patrols=encounter.patrols;
        int Scan(float now){
            int n=0;
            foreach(var group in groups)foreach(var unit in group.members)n+=group.sight.Around(unit.actor,now).Count;
            foreach(var group in wolves)foreach(var unit in group.members)n+=group.sight.Around(unit.actor,now).Count;
            foreach(var group in patrols)foreach(var unit in group.members)n+=group.sight.Around(unit.actor,now).Count;
            return n;
        }
        int expected=Scan(Time.time);
        var watch=new System.Diagnostics.Stopwatch();
        watch.Start();
        long beforeBytes=System.GC.GetAllocatedBytesForCurrentThread();
        int total=0;
        for(int i=1;i<=1000;i++)total+=Scan(Time.time+i*.3f);
        long allocated=System.GC.GetAllocatedBytesForCurrentThread()-beforeBytes;
        watch.Stop();
        Check(expected>=18*18&&total==expected*1000&&allocated==0,
            $"7 packs 18 bodies 1000 scan rounds, {watch.Elapsed.TotalMilliseconds:F2}ms {allocated}B");
        float clock=1000;
        foreach(float cadence in new[]{.10f,.25f,.50f}){
            // Keep advancing between runs so the previous cache cannot mask a scan.
            int rounds=Mathf.RoundToInt(10/cadence);
            watch.Restart();
            beforeBytes=System.GC.GetAllocatedBytesForCurrentThread();
            int queries=0;
            for(int i=0;i<100;i++){
                clock+=12;
                for(int j=0;j<rounds;j++){Scan(clock+j*cadence);queries++;}
            }
            allocated=System.GC.GetAllocatedBytesForCurrentThread()-beforeBytes;
            watch.Stop();
            Check(allocated==0,$"candidate requests every {cadence:F2}s, {queries/100} rounds per 10s, {watch.Elapsed.TotalMilliseconds/100:F3} ms and {allocated} B total allocated");
        }
        foreach(var group in groups)group.sight.Clear();
        foreach(var group in wolves)group.sight.Clear();
        foreach(var group in patrols)group.sight.Clear();
        var first=groups[0].members[0].actor;
        first.Hear(first.transform.position,5);
        Check(groups[0].members[1].actor.Fleeing&&!groups[1].members[0].actor.Fleeing,"no alarm relay to unrelated herd");
        var remote=groups[2].members[1].actor;
        var noise=remote.transform.position+back*.6f;
        portal.Signal(noise,2);
        Check(remote.Fleeing&&!groups[1].members[0].actor.Fleeing,"blast sound limited to audible range");
        var middleHerd=groups[1].members[0].actor;
        var flame=middleHerd.transform.position+back*.65f;
        portal.Signal(flame,1.1f,true);
        Check(middleHerd.Fleeing&&Member<float>(wolves[0].members[0].actor,"fireUntil")==0,"local visible flame, distant wolves unaffected");
        var signal=wolves[0];
        signal.witness=center;signal.memory=Time.time+2.6f;
        Check(signal.Knows(center+right*12,Time.time)&&!signal.Knows(center+right*12.1f,Time.time)&&
            !signal.Knows(center,Time.time+2.61f),"wolf report is local and expires");
        signal.memory=0;
        var witness=patrols[0].members[0].actor;
        var victim=patrols[0].members[1].actor;
        witness.transform.LookAt(victim.transform);
        Physics.SyncTransforms();
        wall=new GameObject("witness cover");
        wall.transform.position=(witness.transform.position+victim.transform.position)*.5f+up;
        wall.AddComponent<BoxCollider>().size=new Vector3(.2f,3,1.6f);
        Physics.SyncTransforms();
        victim.ReceiveBlow(50,right,false);
        Check(victim.Health==50&&Member<float>(witness,"dangerUntil")==0&&Member<float>(patrols[0],"shock")==0,
            "wall hides severe nonfatal injury");
        wall.SetActive(false);Object.Destroy(wall);
        victim.Vitals.Refill();
        victim.ReceiveBlow(50,right,false);
        Check(victim.Health==50&&Member<float>(witness,"dangerUntil")>Time.time&&Member<float>(patrols[0],"shock")==0,
            "visible severe injury without casualty penalty");
        victim.Vitals.Refill();
        witness.Watch(false);
        victim.ReceiveBlow(120,right,false);
        Check(Member<float>(witness,"dangerUntil")>Time.time&&Member<float>(patrols[0],"shock")==16&&
            Member<float>(patrols[1],"shock")==0,"witness sees instant loss, single shock only in its own patrol");
        bool sawWolf=false,sawGrazer=false;
        for(int t=0;t<40;t++){
            yield return null;
            foreach(var team in patrols)foreach(var member in team.members)
                if(member.actor.Sees&&Member<WolfAgent>(member.actor,"rival"))sawWolf=true;
            foreach(var group in wolves)if(group.prey is HerbivoreAgent)sawGrazer=true;
        }
        Check(sawWolf&&sawGrazer&&walker.Vitals.Health==health,"mixed encounter, patrol sees predator and wolves hunt grazers");
        // Measure complete editor frames separately from the isolated grid benchmark.
        // Avoid reflection, assertions and logging while sampling the mixed fight.
        var times=new double[60];
        beforeBytes=System.GC.GetAllocatedBytesForCurrentThread();
        double last=Time.realtimeSinceStartupAsDouble;
        for(int i=0;i<times.Length;i++){
            yield return null;
            double end=Time.realtimeSinceStartupAsDouble;
            times[i]=(end-last)*1000;
            last=end;
        }
        allocated=System.GC.GetAllocatedBytesForCurrentThread()-beforeBytes;
        System.Array.Sort(times);
        Debug.Log($"ECOLOGY mixed encounter, 60 editor frames median={times[30]:F2}ms p95={times[56]:F2}ms managed={allocated/60}B/frame");
        foreach(var actor in actors){actor.gameObject.SetActive(false);Object.Destroy(actor.gameObject);}
        platform.SetActive(false);Object.Destroy(platform);
        // Pre-ecology saves end immediately after the wolf packs.
        using(var bytes=new MemoryStream()){
            using var w=new BinaryWriter(bytes,System.Text.Encoding.UTF8,true);
            w.Write(0x574C4601);w.Write(1);w.Write(-1);w.Write(0);w.Write(0);
            bytes.Position=0;
            using var r=new BinaryReader(bytes);
            var oldWolves=new WolfRoster(walker,spells,field);
            oldWolves.Read(r,hasMore:true);
            var empty=new GrazerRoster(walker,spells,field);
            empty.Read(r);
            Check(empty.Count==0&&oldWolves.legacySites.Contains(new Vector2Int(-1,0)),"legacy save without grazer tail");
        }
        var savedKey=default(Vector2Int);
        foreach(bool rabbit in new[]{false,true}){
            bool found=false;
            int tries=0;
            for(int x=-5;x<=5&&!found&&tries<6;x++)for(int z=-4;z<=4&&!found&&tries<6;z++){
                var key=new Vector2Int(x,z);
                var site=GrazerRoster.Meadow(map,key);
                if(site.point==zero||site.rabbit!=rabbit)continue;
                var p=site.point+back*23;
                var cell=Grid.Cell(p);
                p.y=map.Layer(map.Landscape(cell.x,cell.z),0).floor+1;
                if(p.y<MeadowBasin.Lake+1||Mathf.Abs(p.y-site.point.y)>5)continue;
                tries++;
                Check(GrazerRoster.Meadow(map,key)==site,"seeded patch "+key);
                walker.Relocate(p-Origin());
                orbit.ResetView(12,180);
                for(int t=0;t<125&&!found;t++){
                    yield return null;
                    found=field.grazers.Active.Any(a=>a.Member.herd.key==key);
                }
                if(!found)continue;
                var pair=field.grazers.Active.Where(a=>a.Member.herd.key==key).ToArray();
                Check(pair.Length==2&&pair.All(a=>a.Health==a.MaxHealth)&&
                    field.wolves.Active.Count+field.goblins.Active.Count+field.grazers.Active.Count<=18,
                    "natural "+pair[0].Species.id+" pair");
                var a=pair[0];
                Check(a.RelationTo(pair[1]).attitude==Attitude.Ally&&a.RelationTo(walker).attitude==Attitude.Wary&&
                    SpeciesProfile.Wolf.Toward(a.Species).potentialPrey&&a.Species.Toward(SpeciesProfile.Wolf).attitude==Attitude.Threat,"directional relations");
                a.Hear(a.transform.position,6);
                Check(a.Fleeing&&pair[1].Fleeing,"nearby herd alarm");
                var before=a.transform.position;
                for(int t=0;t<14;t++)yield return null;
                Check(Distance(a.transform.position,before)>.18f,"escape movement "+a.Species.id);
                var aim=a.transform.position+up*(rabbit?.25f:1);
                Shot("Grazer-"+a.Species.id+"Field",aim+(a.transform.right*3+up*1.1f+a.transform.forward*1.4f)*(rabbit?.45f:1.35f),aim,40);
                if(!rabbit)continue;
                savedKey=key;
                a.ChangeHealth(-3);
                pair[1].ChangeHealth(-100);
                Check(a.Health==9&&pair[1].Vitals.Defeated&&
                    a.Member.herd.refillAt==0,"wild survivor has no replacement timer");
            }
            Check(found,"field spawn rabbit="+rabbit+" attempts="+tries);
        }
        portal.LeaveWorld();
        Check(!TrainingTarget.All.Any(t=>t.Mobile),"field cleanup");
        portal.EnterWorld(slot);
        for(int t=0;t<320&&!field.grazers.Active.Any(a=>a.Member.herd.key==savedKey);t++)yield return null;
        var survivors=field.grazers.Active.Where(a=>a.Member.herd.key==savedKey).ToArray();
        Check(survivors.Length==1&&survivors[0].Health==9&&survivors[0].Member.herd.refillAt==0,"saved singleton and injury");
        if(survivors.Length==1){
            var a=survivors[0];
            var absolute=a.transform.position+Origin();
            field.Recenter();
            Check(Distance(a.transform.position+Origin(),absolute)<.001f,"herd origin shift");
            field.grazers.Stream(walker.transform.position+right*100);
            Check(field.grazers.Active.Count==0,"herd sleep");
            field.grazers.Shift(zero);
            field.grazers.Stream(walker.transform.position);
            Check(field.grazers.Active.Count(b=>b.Member.herd.key==savedKey)==1,"no duplicate after sleep");
            var h=a.Member.herd;
            field.grazers.elapsed+=481;
            orbit.ResetView(12,180);
            for(int i=0;i<22;i++)yield return null;
            Check(field.grazers.Active.Count(b=>b.Member.herd.key==savedKey)==1,"no refill while player remains");
            var site=GrazerRoster.Meadow(map,savedKey);
            field.grazers.Shift(zero);
            field.grazers.Stream(site.point-Origin()+back*43);
            for(int i=0;i<100&&field.grazers.Active.Count(b=>b.Member.herd.key==savedKey)<2;i++)yield return null;
            var restored=field.grazers.Active.Where(b=>b.Member.herd.key==savedKey).ToArray();
            Check(restored.Length==1&&restored[0].Health==9,"no refill for injured survivor");
            foreach(var member in restored)member.ChangeHealth(-999);
            Check(System.Math.Abs(h.refillAt-field.grazers.elapsed-480)<.001,"rabbit extinction cooldown");
            field.grazers.Shift(zero);
            field.grazers.Stream(site.point-Origin()+back*43);
            var due=h.refillAt;
            var home=Habitats.Horizontal(h.members[0].home);
            var candidate=Habitats.Alternate(map,savedKey,40,home,due,false);
            portal.LeaveWorld();
            portal.EnterWorld(slot);
            map=field.store.map;
            for(int t=0;t<180&&(walker.WaitingForGround||t<40);t++)yield return null;
            var loaded=Member<System.Collections.Generic.Dictionary<Vector2Int,GrazerHerd>>(field.grazers,"herds")[savedKey];
            Check(loaded.refillAt==due&&Habitats.Alternate(map,savedKey,40,Habitats.Horizontal(loaded.members[0].home),loaded.refillAt,false)==candidate,
                "extinction deadline and alternate site survive reload");
            Check(!field.grazers.Active.Any(b=>b.Member.herd.key==savedKey),"no rabbit before recovery window");
        }
        bool patrol=false;
        int attempts=0;
        for(int x=-7;x<=7&&!patrol&&attempts<6;x++)for(int z=-7;z<=7&&!patrol&&attempts<6;z++){
            var site=Habitats.Plan(map,x,z);
            if(site.group!=Habitats.Group.Patrol)continue;
            var p=site.point+back*23;
            var cell=Grid.Cell(p);
            p.y=map.Layer(map.Landscape(cell.x,cell.z),0).floor+1;
            if(p.y<MeadowBasin.Lake+1||Mathf.Abs(p.y-site.point.y)>5)continue;
            attempts++;
            walker.Relocate(p-Origin());
            orbit.ResetView(12,180);
            for(int t=0;t<100&&!patrol;t++){
                yield return null;
                patrol=field.goblins.Active.Any(g=>g.Member.pack.den!=null&&Distance(g.transform.position+Origin(),site.point)<4);
            }
        }
        Check(patrol,"natural scout patrol attempts="+attempts);
        if(patrol){
            var guard=field.goblins.Active.First(g=>g.Member.pack.den!=null);
            var home=guard.Member.pack.den.home;
            guard.ChangeHealth(-1000);
            var due=guard.Member.pack.den.due;
            Check(due==0,"patrol stays smaller");
            portal.LeaveWorld();
            portal.EnterWorld(slot);
            for(int i=0;i<300&&!field.goblins.Active.Any(g=>g.Member.pack.den!=null);i++)yield return null;
            Check(field.goblins.Active.Count(g=>g.Member.pack.den?.home==home&&g.Member.pack.den.due==due)==2,"persist reduced patrol membership");
        }
        portal.LeaveWorld();
        library.Delete(slot);
    }
}
#endif
