#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Boxsand;
using Boxsand.Environment;
using Boxsand.Magic;
using UnityEngine;
using static UnityEngine.Vector3;

public sealed partial class MatterProbe
{
    void CheckActiveCells()
    {
        var grid=new ActiveIndex<object>();
        var hits=new List<(object actor,float distanceSq)>(1024);
        var entries=new ActiveIndex<object>.Entry[1003];
        for(int i=0;i<entries.Length;i++)entries[i]=new(grid,new object());
        entries[0].Move(left*4);
        entries[1].Move(right*3);
        entries[2].Move(forward);
        int placed=0;
        foreach(int far in new[]{0,100,1000}){
            while(placed<far){
                entries[3+placed].Move(left*(64+placed*32));
                placed++;
            }
            grid.Query(zero,4,hits);
            Check(grid.Count==3+far&&grid.CellsChecked==8&&grid.CandidatesChecked==3&&hits.Count==3,
                $"active far={far} cells={grid.CellsChecked} candidates={grid.CandidatesChecked}");
        }
        entries[1].Move(up*4.01f);
        entries[2].Move(right*3+forward*3);
        grid.Query(zero,4,hits);
        Check(hits.Count==1&&hits[0].distanceSq==16&&hits[0].actor==entries[0].actor,"sphere boundary, height and diagonal");
        entries[0].Move(left*16.01f);
        grid.Query(zero,4,hits);
        Check(hits.Count==0,"old position cleared immediately");
        grid.Query(left*16,1,hits);
        Check(hits.Count==1&&hits[0].actor==entries[0].actor,"negative cell crossing");
        grid.Query(left*16,1,hits,entries[0].actor);
        Check(hits.Count==0,"exclude self");

        for(int i=0;i<entries.Length;i++)entries[i].Move(one);
        grid.Query(one,0,hits);
        Check(grid.CandidatesChecked==entries.Length&&hits.Count==entries.Length&&
            hits.Select(h=>h.actor).Distinct().Count()==entries.Length,"dense cell without truncation or duplicates");
        foreach(int i in new[]{0,500,1002}){
            entries[i].Remove();entries[i].Remove();
        }
        grid.Query(one,0,hits);
        Check(hits.Count==1000&&grid.Count==1000&&hits.All(h=>h.actor!=entries[500].actor),
            $"unlink first, middle and last, crowded candidates={grid.CandidatesChecked}");
        for(int i=0;i<entries.Length;i++)entries[i].Remove();
        Check(grid.Count==0,"empty after release");

        for(int i=0;i<19;i++)entries[i].Move(one);
        void Pass(){
            entries[0].Move(left);
            grid.Query(zero,4,hits);
            entries[0].Move(one);
            grid.Query(zero,4,hits);
        }
        for(int i=0;i<32;i++)Pass();
        long before=System.GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<500;i++)Pass();
        long bytes=System.GC.GetAllocatedBytesForCurrentThread()-before;
        Check(hits.Count==19&&bytes==0,$"active 1000 warmed moves and queries, managed bytes={bytes}");
    }

    void CheckRelations(GoblinAgent goblin,WolfAgent wolf,WolfAgent packmate)
    {
        var hunt=wolf.RelationTo(goblin);
        var danger=goblin.RelationTo(wolf);
        Check(hunt.attitude==Attitude.Wary&&hunt.potentialPrey&&danger.attitude==Attitude.Threat&&
            !danger.potentialPrey,"wolf and goblin relations are directional");
        Check(wolf.RelationTo(packmate).attitude==Attitude.Ally&&wolf.RelationTo(wolf).attitude==Attitude.Neutral&&
            wolf.Species.Toward(packmate.Species).attitude==Attitude.Wary,"pack overrides same species without targeting self");
        Check(wolf.RelationTo(walker).attitude==Attitude.Hostile&&goblin.RelationTo(walker).attitude==Attitude.Hostile
            &&walker.RelationTo(wolf).attitude==Attitude.Neutral,"human exception overrides tool user, no forced response");
        var unknown=new SpeciesProfile("test-unknown");
        var small=new SpeciesProfile("test-small",SpeciesTraits.Small);
        var predator=new SpeciesProfile("test-predator",SpeciesTraits.Predator|SpeciesTraits.ToolUser);
        Check(wolf.Species.Toward(unknown).attitude==Attitude.Neutral&&!wolf.Species.Toward(unknown).potentialPrey&&
            unknown.Toward(wolf.Species).attitude==Attitude.Neutral,"unclassified species default to neutral");
        Check(wolf.Species.Toward(small).potentialPrey&&wolf.Species.Toward(small).attitude==Attitude.Neutral&&
            goblin.Species.Toward(predator).attitude==Attitude.Threat&&wolf.Species.Toward(predator).attitude==Attitude.Wary,
            "new species inherit food and social rules without pair entries");
    }

    IEnumerator ActiveIndexTrial()
    {
        CheckActiveCells();
        portal=FindFirstObjectByType<RangeGate>();
        walker=FindFirstObjectByType<HumanMotor>();
        spells=FindFirstObjectByType<SpellWorld>();
        var orbit=FindFirstObjectByType<OrbitCamera>();
        var caster=FindFirstObjectByType<SpellCaster>();
        var grid=walker.Neighbors;
        var hits=new List<(EntityMotor actor,float distanceSq)>();
        bool At(EntityMotor actor){
            grid.Query(actor.transform.position,.001f,hits);
            return hits.Count(h=>h.actor==actor)==1;
        }
        orbit.FreeAim=false;
        walker.Relocate(new Vector3(0,.05f,-5.4f));
        yield return null;
        orbit.ResetView(17,-12);
        portal.SummonWolves(caster.ReticleRay(),true);
        var wolves=portal.Wolves.Active;
        Check(wolves.Count==3,"wolves in shared play area");
        if(wolves.Count!=3)yield break;
        portal.Goblins.Solo(walker.transform.position+right*2);
        var goblin=portal.Opponent;
        var wolf=wolves[0];
        CheckRelations(goblin,wolf,wolves[1]);
        grid.Query(wolf.transform.position,30,hits,wolf);
        Check(grid.Count==5&&hits.Count==4&&hits.Any(h=>h.actor==walker)&&hits.Any(h=>h.actor==goblin)&&
            hits.All(h=>h.actor!=wolf),"wolf query includes human, goblin and other wolves");
        portal.TogglePatrol();
        Check(goblin.Watching&&wolf.Watching,"closest group across species");
        var group=goblin.PackIdentity;
        walker.InputDriver.Transfer(goblin);
        Check(walker.Piloting&&grid.Count==5&&At(walker)&&At(goblin),"possession retains two distinct bodies");
        Check(goblin.Species==SpeciesProfile.Goblin&&goblin.PackIdentity==group&&wolf.RelationTo(goblin).potentialPrey
            &&wolf.RelationTo(walker).attitude==Attitude.Hostile,"possession leaves species, pack and relations intact");
        walker.InputDriver.Transfer(null);
        Check(!goblin.Directed&&goblin.PackIdentity==group&&wolf.RelationTo(goblin).potentialPrey,"release retains identity");
        walker.Relocate(left*35);
        Check(At(walker)&&grid.Count==5,"teleport changes cell immediately");
        walker.LinkBody(true,right*35);
        Check(At(walker),"linked body changes cell");
        walker.LinkBody(false,zero);
        walker.enabled=false;
        Check(grid.Count==4&&!At(walker),"disabled player leaves grid");
        walker.enabled=true;
        Check(grid.Count==5&&At(walker),"enabled player rejoins once");
        walker.Vitals.Damage(1000);
        wolf.ChangeHealth(-1000);
        goblin.ChangeHealth(-1000);
        Check(grid.Count==2&&!At(walker)&&!At(wolf)&&!At(goblin),"death removes all three before corpse cleanup");
        spells.Clear();
        Check(grid.Count==5&&At(walker)&&At(goblin)&&wolves.All(w=>At(w)),"restart restores exactly five bodies");
        portal.Goblins.Solo(left*5);
        var stranger=portal.Goblins.Active[1];
        Check(stranger.Species==goblin.Species&&stranger.PackIdentity!=goblin.PackIdentity&&
            stranger.RelationTo(goblin).attitude==Attitude.Neutral,"separate goblin packs do not share an alliance");
        portal.Dismiss();
        Check(grid.Count==1&&At(walker),"dismiss removes all enemies");
    }
}
#endif
