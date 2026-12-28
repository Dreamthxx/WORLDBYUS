#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using Boxsand;
using Boxsand.Environment;
using Boxsand.Frontier;
using Boxsand.Magic;
using UnityEngine;
using static UnityEngine.Vector3;

public sealed partial class MatterProbe
{
    IEnumerator WolfTrial()
    {
        portal=FindFirstObjectByType<RangeGate>();
        walker=FindFirstObjectByType<HumanMotor>();
        spells=FindFirstObjectByType<SpellWorld>();
        FindFirstObjectByType<LabControls>().HitPause=false;
        var orbit=FindFirstObjectByType<OrbitCamera>();
        var caster=FindFirstObjectByType<SpellCaster>();
        orbit.FreeAim=false;
        walker.Relocate(new Vector3(0,.05f,-5.4f));
        yield return null;
        orbit.ResetView(17,-12);
        portal.SummonWolves(caster.ReticleRay(),true);
        var wolves=portal.Wolves.Active;
        Check(wolves.Count==3&&portal.Practicing,"wolf summon "+portal.Hint);
        if(wolves.Count!=3)yield break;
        for(int i=0;i<45;i++)yield return null;
        Check(wolves.All(w=>w.Watching&&!w.Sees)&&walker.Vitals.Health==100,"watch patrol");
        // Stagger the approach distances, with clear lanes for the first two wolves.
        var start=walker.transform.position;
        var offsets=new[]{new Vector3(-1.35f,.06f,3.95f),new Vector3(1.7f,.06f,5.55f),new Vector3(-2.6f,.06f,8.4f)};
        for(int i=0;i<3;i++){
            var wolf=wolves[i];
            var body=wolf.GetComponent<CharacterController>();
            body.enabled=false;
            wolf.transform.position=start+offsets[i];
            wolf.transform.rotation=Quaternion.LookRotation(ProjectOnPlane(-offsets[i],up));
            body.enabled=true;wolf.Moved();
        }
        Physics.SyncTransforms();
        portal.TogglePatrol();
        int attacks=0,damageEvents=0,overlap=0;
        var first=new[]{-1,-1,-1};
        var last=new[]{-1000,-1000,-1000};
        var pouncing=new bool[3];
        bool cooled=true;
        void Bitten(Vector3 point,Vector3 stroke,float strength,Vector3 recoil)=>damageEvents++;
        walker.Struck+=Bitten;
        for(int i=0;i<140;i++){
            yield return null;
            int count=0;
            for(int j=0;j<3;j++){
                bool jumping=wolves[j].Action==MotionId.Pounce;
                if(jumping)count++;
                if(jumping&&!pouncing[j]){
                    if(first[j]<0)first[j]=i;
                    cooled&=i-last[j]>=49;
                    last[j]=i;
                    attacks++;
                }
                pouncing[j]=jumping;
            }
            if(count>1)overlap++;
            if(i==17)Shot("WolfHunt",start+new Vector3(4,3,-4),start+up*.7f+forward*1.5f,55);
            if(walker.Vitals.Defeated)break;
        }
        walker.Struck-=Bitten;
        Check(first[0]>=0&&first[0]<15&&first[1]>first[0]&&first[1]<30&&first[2]>first[0]&&first[2]<75&&overlap>0,
            $"rush on approach at frames {first[0]}/{first[1]}/{first[2]}, overlapping frames={overlap}");
        Check(cooled&&attacks>=4,$"personal recovery, attacks={attacks}");
        Check(damageEvents>=1&&damageEvents<=attacks&&walker.Vitals.Health==Mathf.Max(0,100-16*damageEvents),
            $"bite damage, hits={damageEvents} life={walker.Vitals.Health}");
        spells.Clear();
        yield return null;
        var victim=wolves[0];
        var center=victim.transform.position+up*.6f;
        var flame=new SpellRecipe("wolf fire");
        flame.Add(Rune.Blast).aspect=Aspect.Fire;
        var at=center+forward*1.1f;
        spells.Cast(flame,at,forward,at);
        for(int i=0;i<22;i++)yield return null;
        Check(wolves.Any(w=>w.Action==MotionId.Fear)&&Distance(victim.transform.position,at)>1.4f,"fire retreat");
        victim.ChangeHealth(-100);
        Check(victim.Action==MotionId.Death&&victim.GetComponent<TrainingTarget>().Defeated,"death interrupts");
        for(int i=0;i<130;i++)yield return null;
        Check(wolves.Count==2,"corpse release");
        spells.Clear();
        Check(wolves.Count==3&&wolves.All(w=>w.Health==70),"practice restart");
        portal.Dismiss();
        Check(!portal.Practicing&&wolves.Count==0,"dismiss");
        var library=new WorldLibrary(Path.Combine(Application.temporaryCachePath,"WolfTrial"));
        var slot=library.Create("늑대",1957);
        portal.EnterWorld(slot);
        for(int i=0;i<320&&(walker.WaitingForGround||i<50);i++)yield return null;
        Shot("SightAfter",new Vector3(9.8f,20.6f,2.25f),new Vector3(3,17,33),47);
        orbit.ResetView(17,-12);
        portal.SummonWolves(caster.ReticleRay(),true);
        wolves=portal.Wolves.Active;
        Check(wolves.Count==3,"world summon "+portal.Hint);
        if(wolves.Count==3){
            wolves[0].ChangeHealth(-14);
            wolves[1].ChangeHealth(-100);
            portal.TogglePatrol();
            portal.LeaveWorld();
            portal.EnterWorld(slot);
            for(int i=0;i<320&&portal.Wolves.Active.Count<2;i++)yield return null;
            wolves=portal.Wolves.Active;
            Check(wolves.Count==2&&wolves.All(w=>w.Watching)&&wolves.Any(w=>w.Health==56),"survivors and patrol after reload");
            var roster=portal.Wolves;
            var p=walker.transform.position;
            roster.Stream(p+forward*100);
            Check(wolves.Count==0,"distance sleep");
            roster.Shift(zero);roster.Stream(p);
            Check(wolves.Count==2,"spatial wake");
        }
        var map=portal.expedition.store.map;
        int attempts=0;
        for(int k=0;k<160&&portal.Wolves.Count==1&&attempts<6;k++){
            var site=Habitats.Plan(map,k%2==0?1+k%6:-2-k%6,k/6-8);
            if(site.group!=Habitats.Group.Wolves)continue;
            var den=site.point;
            var point=den+back*23;
            attempts++;
            var cell=Boxsand.Frontier.Grid.Cell(point);
            point.y=map.Layer(map.Landscape(cell.x,cell.z),0).floor+1;
            walker.Relocate(point-(Vector3)portal.expedition.store.anchor*.5f);
            orbit.ResetView(15,180);
            for(int i=0;i<180&&portal.Wolves.Count==1;i++)yield return null;
            var local=den-(Vector3)portal.expedition.store.anchor*.5f;
            Debug.Log($"WOLF den={local} player={walker.transform.position} waiting={walker.WaitingForGround} ready={portal.expedition.stream.Ready(local)} count={portal.Wolves.Count} active={portal.Wolves.Active.Count}");
        }
        Check(portal.Wolves.Count>1&&portal.Wolves.Active.Count==3,"natural surface pack while old pack sleeps");
        portal.LeaveWorld();
        library.Delete(slot);
        Check(!TrainingTarget.All.Any(t=>t.Mobile),"no live targets after exit");
    }
}
#endif
