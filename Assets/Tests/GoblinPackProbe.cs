#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using Boxsand;
using Boxsand.Environment;
using Boxsand.Frontier;
using Boxsand.Magic;
using UnityEngine;
using UnityEngine.InputSystem;
using static Boxsand.GoblinMove;
using static UnityEngine.Vector3;

public sealed partial class MatterProbe
{
    IEnumerator packTrial;
    static void Place(GoblinAgent a,Vector3 point)
    {
        var cc=a.GetComponent<CharacterController>();
        cc.enabled=false;a.transform.position=point;cc.enabled=true;
        Physics.SyncTransforms();
    }
    void Shoot(GoblinAgent a,int shots)
    {
        var beam=new SpellRecipe("probe");
        beam.Add(Rune.Beam);
        var point=a.transform.position+up*.76f;
        for(int i=0;i<shots;i++)spells.Cast(beam,point-forward*.8f,forward,point);
    }

    void CheckWakeLimit(Vector3 origin, SpellCaster caster, OrbitCamera orbit)
    {
        var roster=new GoblinRoster(caster,spells,orbit,new GoblinStats(),portal.expedition);
        try{
            // Five saved packs overlap the wake radius. The last pack is farthest.
            using var data=new MemoryStream();
            using var w=new BinaryWriter(data);
            w.Write(0x47424C01);w.Write(5);
            for(int p=0;p<5;p++)for(int i=-1;i<=1;i++){
                var point=origin+forward*(2+p*2)+right*(i*1.5f);
                for(int j=0;j<2;j++){w.Write(point.x);w.Write(point.y);w.Write(point.z);}
                w.Write(0f);w.Write(80+p);w.Write(true);
            }
            data.Position=0;
            using var r=new BinaryReader(data);
            roster.Read(r);
            roster.Stream(origin);
            Check(roster.Active.Count==12 && roster.Active.All(a=>a.Health<84) && roster.Count==5,
                "nearest twelve wake, remaining pack stays saved");
            if(roster.Active.Count!=12)return;
            Check(roster.Summon(new Ray(origin,down),true)=="주변에 고블린이 너무 많습니다","wake and summon share limit");
            var kept=roster.Active[3];
            for(int i=0;i<3;i++)Place(roster.Active[i],origin+right*50+forward*i*2);
            roster.Shift(zero); // Force the next dormant scan without advancing combat.
            roster.Stream(origin);
            Check(roster.Active.Count==12 && roster.Active.Contains(kept) &&
                roster.Active.Count(a=>a.Health==84&&a.Watching)==3 && roster.Count==5,
                "free slots wake waiting survivors with health and watch state intact");
        }finally{roster.Clear();}
    }

    IEnumerator PackTrial()
    {
        portal=FindFirstObjectByType<RangeGate>();
        walker=FindFirstObjectByType<HumanMotor>();
        spells=FindFirstObjectByType<SpellWorld>();
        FindFirstObjectByType<LabControls>().HitPause=false;
        TrialKeyboard();var keys=trialKeys;
        var orbit=FindFirstObjectByType<OrbitCamera>();
        orbit.FreeAim=false;
        walker.Relocate(new Vector3(0,.05f,-5.4f));
        yield return null;
        walker.Vitals.Damage(11);
        orbit.ResetView(17,-12);
        var caster=FindFirstObjectByType<SpellCaster>();
        var ray=caster.ReticleRay();
        Physics.Raycast(ray,out var target,30,spells.SpellMask,QueryTriggerInteraction.Ignore);
        var mark=target.point;
        portal.Summon(ray,false,false);
        yield return null;
        var actors=portal.Goblins.Active;
        Check(actors.Count==3&&Distance(mark,actors[0].transform.position)<.25f&&walker.Vitals.Health==89,
            "reticle pack without healing "+portal.Hint);

        if(actors.Count!=3)yield break;
        Check(actors.All(a=>a.Role==GoblinRole.Brawler&&a.GetComponent<SkinnedMeshRenderer>().sharedMesh==
            actors[0].GetComponent<SkinnedMeshRenderer>().sharedMesh),"original squad shares one mesh");
        mark=new Vector3(0,0,-.4f);
        int mask=0,starts=0,after=0;
        float lastAttack=-10;
        bool spaced=true,flanked=false;
        var previous=new GoblinMove[3];
        for(int t=0;t<280;t++){
            yield return null;
            walker.Vitals.Heal(100);
            for(int i=0;i<3;i++){
                var a=actors[i];
                if(a.Move==Circle&&Mathf.Abs(a.transform.position.x)>2)flanked=true;
                if(a.Move!=previous[i]&&a.Move is Swing or Smash or Leap or Throw){
                    Debug.Log($"PACK attack {t} member {i} {a.Move} {a.transform.position}");
                    spaced&=Time.time-lastAttack>.74f;lastAttack=Time.time;
                    starts++;mask|=1<<i;
                    if(t>180)after++;
                }
                previous[i]=a.Move;
            }
            if(t==180){Shoot(actors[0],8);Check(actors[0].Health==0,"pack loses one member");}
        }
        Check(mask==7&&flanked&&starts>=4&&spaced&&after>0,
            $"alternating attacks, flank and handoff {mask} {flanked} {starts} {spaced} {after}");
        spells.Clear();
        Check(portal.Goblins.Alive==3,"practice restart");
        var survivor=actors[2];
        walker.Relocate(mark-forward*4);
        Place(survivor,mark+up*.05f);
        survivor.transform.rotation=Quaternion.LookRotation(-forward);
        actors[0].ChangeHealth(-actors[0].MaxHealth);
        actors[1].ChangeHealth(-actors[1].MaxHealth);
        for(int i=0;i<40;i++)yield return null;
        Check(survivor.Fleeing&&survivor.transform.position.z>mark.z+2&&
            !survivor.CanApproach&&survivor.HitsTaken==0,"last survivor runs from contact");
        survivor.Watch(true);
        for(int i=0;i<6;i++)yield return null;
        Check(!survivor.Retreating&&survivor.Watching&&survivor.Move==Idle,"observation stops flight");
        survivor.Watch(false);
        spells.Clear();
        var striker=actors[0];var ally=actors[1];var spare=actors[2];
        ally.Watch(true);spare.Watch(true);
        Place(striker,mark+up*.04f);striker.transform.rotation=Quaternion.LookRotation(-forward);
        walker.Relocate(mark-forward*1.05f+up*.04f);
        for(int t=0;t<80&&striker.Move!=Swing;t++)yield return null;
        Check(striker.Move==Swing,"swing committed before ally crosses");
        var intercept=walker.transform.position;
        walker.Relocate(mark+right*4);
        Place(ally,intercept);
        for(int t=0;t<20;t++)yield return null;
        Check(ally.Health==86&&striker.Health==100&&spells.Hits==0&&ally.Watching,
            "club damages ally once without retarget or spell credit "+ally.Health);
        spells.Clear();
        Place(striker,mark+up*.04f);striker.transform.rotation=Quaternion.LookRotation(-forward);
        walker.Relocate(mark-forward*9+up*.04f);
        for(int t=0;t<95&&!striker.InFlight;t++)yield return null;
        Check(striker.InFlight,"stone released");
        var stone=Member<GameObject>(striker,"stone");
        var velocity=Member<Vector3>(striker,"rockSpeed");
        Place(ally,stone.transform.position+velocity.normalized*.78f-up*.65f);
        for(int t=0;t<10;t++)yield return null;
        Check(ally.Health==91&&striker.Health==100&&walker.Vitals.Health==100&&spells.Hits==0,
            "stone stops at ally "+ally.Health);
        portal.Dismiss();
        yield return null;
        Check(actors.Count==0&&!walker.Dueling,"dismiss clears practice");
        BeginMatter();yield return null;
        var message=portal.Goblins.Summon(new Ray(new Vector3(0,3,-2),down),true);
        Check(portal.Inside&&actors.Count==3,"sector 02 "+message);
        if(actors.Count!=3)yield break;
        var guard=actors[0];
        guard.Watch(false);
        guard.transform.rotation=Quaternion.LookRotation(-forward);
        walker.Relocate(new Vector3(0,.04f,-6.2f));
        for(int t=0;t<60&&guard.Move!=Brace;t++)yield return null;
        Check(guard.Move==Brace,"shield raises while advancing");
        Shoot(guard,1);
        Check(guard.Health==126&&guard.Move==Brace,"front guard reduces direct shot "+guard.Health);
        var beam=new SpellRecipe("rear");
        beam.Add(Rune.Beam);
        var rear=guard.transform.position+up*.76f;
        spells.Cast(beam,rear+forward*.8f,-forward,rear);
        Check(guard.Health==112&&guard.Move==Flinch,"rear bypasses shield and interrupts "+guard.Health);
        Shoot(guard,9);
        Check(guard.Health==0,"shield defeated");
        for(int i=0;i<55;i++)yield return null;
        Check(guard&&!guard.GetComponent<CharacterController>().enabled&&
            !guard.GetComponent<TrainingTarget>().enabled,"settled corpse has neither collision nor targeting");
        for(int i=0;i<103;i++)yield return null;
        Check(!guard&&actors.Count==2,"practice corpse removed after timeout");
        spells.Clear();
        Check(actors.Count==3&&actors.Any(a=>a.Role==GoblinRole.Shield&&a.Health==130),
            "practice reset recreates expired member");
        portal.Dismiss();
        var library=new WorldLibrary(Path.Combine(Application.temporaryCachePath,"PackTrial"));
        var first=library.Create("무리",1957);
        var second=library.Create("빈 월드",1957);
        portal.EnterWorld(first);
        cavern=portal.expedition;
        for(int t=0;t<300&&(walker.WaitingForGround||t<50);t++)yield return null;
        var start=walker.transform.position;
        actors=portal.Goblins.Active;
        orbit.ResetView(17,-12);
        portal.Summon(caster.ReticleRay(),true);
        yield return null;
        var heading=ProjectOnPlane(caster.View.transform.forward,up).normalized;
        Check(actors.Count==3&&actors.All(a=>a.Watching),"world observation "+start+" "+portal.Hint);
        if(actors.Count!=3){portal.LeaveWorld();yield break;}
        for(int i=0;i<18;i++)yield return null;
        var center=actors[0].transform.position+up*.68f;
        Shot("GoblinRolesWorld",center-heading*3.8f+up*.72f+Cross(up,heading)*.44f,center,38);
        Shot("GoblinRolesWide",start-heading*3.2f+up*2.45f+Cross(up,heading)*2.25f,center,38);
        Check(actors[0].Role==GoblinRole.Shield&&actors[1].Role==GoblinRole.Scout&&actors[2].Role==GoblinRole.Slinger,
            "three different roles");
        Shoot(actors[0],1);Shoot(actors[1],8);
        Check(actors[0].Health==116&&actors[1].Health==0,"world wounded and dead");
        spells.Clear();
        Check(portal.Goblins.Alive==2&&actors[0].Health==116,"world R preserves pack");
        var saved=actors[0].transform.position;
        // Force a nonzero anchor even when the spawn lies in chunk zero.
        var initial=walker.transform.position;
        walker.Relocate(initial+right*19);
        var oldAnchor=cavern.store.anchor;
        cavern.Recenter();
        var shift=(Vector3)(oldAnchor-cavern.store.anchor)*Boxsand.Frontier.Grid.Step;
        walker.Relocate(initial+shift);
        Check(shift!=zero&&Distance(actors[0].transform.position,saved+shift)<.01f,"origin shift");
        saved+=shift;
        portal.Goblins.Stream(walker.transform.position+right*62);
        Check(actors.Count==0&&portal.Goblins.Count==1,"unloaded members release rigs");
        cavern.Save();
        portal.LeaveWorld();
        portal.EnterWorld(second);
        Check(portal.Goblins.Count==0,"same seed isolated");
        for(int t=0;t<300&&(walker.WaitingForGround||t<50);t++)yield return null;
        orbit.ResetView(17,-12);
        portal.Summon(caster.ReticleRay(),false);
        yield return null;
        actors=portal.Goblins.Active;
        Check(actors.Count==3&&actors.All(a=>!a.Watching),"F7 direct combat summon");
        bool capture=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-packFrames")>=0;
        var look=start+up*.84f+forward*1.55f;
        var eye=look+new Vector3(5.6f,5.25f,-6.5f);
        int fighters=0;bool withdrew=false;
        for(int t=0;t<180;t++){
            yield return null;
            if(capture&&t%2==0)Shot("GoblinRolesAction"+t.ToString("D3"),eye,look,45);
            if(actors[1].Move==Withdraw)withdrew=true;
            for(int i=0;i<actors.Count;i++)
                if(actors[i].Move is Stab or Thrust or Sling)fighters|=1<<i;
        }
        Check(fighters==7&&withdrew,"all specialists attack and scout disengages in world "+fighters);
        Check(actors.All(a=>a.HitsTaken>0),"knife, spear and sling can connect in combat");
        walker.Vitals.Refill();
        foreach(var a in actors)a.Watch(true);
        var slain=actors[2];
        Shoot(slain,6);
        for(int i=0;i<158;i++)yield return null;
        Check(!slain&&actors.Count==2,"world corpse removed on timer");
        CheckWakeLimit(walker.transform.position,caster,orbit);
        portal.LeaveWorld();
        portal.EnterWorld(first);
        for(int t=0;t<300&&portal.Goblins.Active.Count!=2;t++)yield return null;
        actors=portal.Goblins.Active;
        Check(actors.Count==2&&actors.Any(a=>a.Role==GoblinRole.Shield&&a.Health==116&&Distance(a.transform.position,saved)<.3f)
            &&actors.Any(a=>a.Role==GoblinRole.Slinger&&a.Health==64&&a.Watching),"revisit restores exact survivors, position and patrol");
        portal.expedition.Respawn();
        Check(portal.Goblins.Alive==2,"world retry keeps survivors");
        portal.LeaveWorld();
        Check(portal.Goblins.Active.Count==0&&!TrainingTarget.All.Any(x=>x.Mobile),"world targets released");
        using(var legacy=new BinaryReader(new MemoryStream()))
            portal.Goblins.Read(legacy);
        Check(portal.Goblins.Count==0,"optional empty legacy tail");
        using(var data=new MemoryStream()){
            using var w=new BinaryWriter(data);
            w.Write(0x47424C01);w.Write(1);
            for(int i=0;i<3;i++){
                for(int k=0;k<7;k++)w.Write(0f);
                w.Write(i==1?0:86);w.Write(true);
            }
            data.Position=0;
            using var r=new BinaryReader(data);
            portal.Goblins.Read(r);
            var old=Member<System.Collections.Generic.List<GoblinPack>>(portal.Goblins,"packs")[0];
            Check(old.members.All(m=>m.role==GoblinRole.Brawler)&&old.members[0].hp==86&&old.members[1].hp==0,
                "previous saves retain original brawlers and casualties");
            portal.Goblins.Clear();
        }
        InputSystem.RemoveDevice(keys);
        library.Delete(first);library.Delete(second);
    }
}
#endif
