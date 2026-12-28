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
        portal.TogglePatrol();
        int attacks=0,participants=0,damageEvents=0;
        bool flanked=false,miss=false;
        float life=100;
        for(int i=0;i<285;i++){
            yield return null;
            int count=wolves.Count(w=>w.Action==MotionId.Pounce);
            if(count>1)miss=true;
            for(int j=0;j<wolves.Count;j++)if(wolves[j].Action==MotionId.Pounce)participants|=1<<j;
            if(count>0)attacks++;
            if(walker.Vitals.Health<life){damageEvents++;life=walker.Vitals.Health;}
            var p=walker.transform.position;
            if(Angle(wolves[1].transform.position-p,wolves[2].transform.position-p)>93)flanked=true;
            if(i==62)Shot("WolfHunt",p+new Vector3(3,3,-6),p+up*.7f,55);
            if(walker.Vitals.Defeated)break;
        }
        Check(flanked&&!miss&&attacks>0&&participants is 3 or 5 or 6 or 7,
            $"split and alternate, flanked={flanked} participants={participants} concurrent={miss}");
        Check(damageEvents>=1&&life==100-16*damageEvents,"bite damage "+life);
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
        for(int k=0;k<4&&portal.Wolves.Count==1;k++){
            var den=WolfRoster.DenPoint(map,k%2==0?1:-2,k/2);
            if(den==zero)continue;
            var point=den+right*23;
            var cell=Boxsand.Frontier.Grid.Cell(point);
            point.y=map.Layer(map.Landscape(cell.x,cell.z),0).floor+1;
            walker.Relocate(point-(Vector3)portal.expedition.store.anchor*.5f);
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
public sealed partial class MotionProbe
{
    static void CheckWolf(CharacterView view)
    {
        const float dt=1f/30;
        var root=view.root;
        var origin=root.position;
        Transform hip=view.At(RigSocket.Hips),chest=view.At(RigSocket.Chest);
        Transform front=view.At(RigSocket.LeftHand),back=view.At(RigSocket.LeftFoot);
        Transform Fore(RigSocket id)=>view.At(id==RigSocket.LeftFoot?RigSocket.LeftHand:RigSocket.RightHand);
        void Require(bool ok,string test){
            if(!ok)throw new System.Exception("Wolf "+test);
            Debug.Log("MOTION_CHECK Wolf "+test);
        }
        void Reset(){
            root.SetPositionAndRotation(zero,Quaternion.identity);
            view.ResetPose();
        }
        void Frame(MotionId id,int i,Vector3 hit=default,MotionPreset preset=MotionPreset.Normal){
            if(!view.profile.TryMotion(id.ToString(),out int n))throw new System.Exception("Missing wolf "+id);
            var clip=view.profile.Clip(n);
            view.Evaluate(clip,i*dt,dt,view.NominalVelocity(clip),0,hit,true,preset);
        }
        Reset();
        var rest=new IdleCheck(view.At,view.profile);
        var anchor=front.position;
        float drift=0;
        for(int i=0;i<180;i++){
            Frame(MotionId.Idle,i);rest.Sample();
            drift=Mathf.Max(drift,Distance(anchor,front.position));
        }
        rest.Verify("Wolf");
        Require(drift<.002f,"M1001 forepaw drift "+drift);
        Reset();
        for(int i=0;i<90;i++){
            Frame(MotionId.Look,i);
            if(i==28)CheckGaze("Wolf",view.At,1);
            if(i==62)CheckGaze("Wolf",view.At,-1);
        }
        Reset();
        var rear=new WalkCheck(view.At,.04f);
        var leading=new WalkCheck(Fore,.04f);
        for(int i=0;i<78;i++){
            Frame(MotionId.Walk,i);
            leading.Sample();rear.Sample();
        }
        leading.Verify("Wolf fore");rear.Verify("Wolf hind");
        Reset();
        float spread=1,lift=0;
        for(int i=0;i<=60;i++){
            Frame(MotionId.Turn,i);
            spread=Mathf.Min(spread,Distance(front.position,view.At(RigSocket.RightHand).position),
                Distance(back.position,view.At(RigSocket.RightFoot).position));
            lift=Mathf.Max(lift,front.position.y);
        }
        Require(spread>.07f&&lift>.085f&&Mathf.Abs(hip.position.y-.63f)<.015f,"M2002 spacing "+spread);
        Reset();
        for(int i=0;i<=8;i++)Frame(MotionId.Jump,i);
        Require(front.position.y-root.position.y>.14f&&back.position.y-root.position.y>.14f,"M3002 tuck");
        Reset();
        for(int i=0;i<=4;i++)Frame(MotionId.Fall,i);
        float high=back.position.y-root.position.y;
        for(int i=5;i<=16;i++)Frame(MotionId.Fall,i);
        Require(back.position.y-root.position.y<high-.075f,"M3003 extend");
        float Land(MotionPreset preset){
            Reset();
            float low=1;
            for(int i=0;i<=33;i++){
                Frame(MotionId.Land,i,default,preset);
                low=Mathf.Min(low,hip.position.y);
            }
            Require(Mathf.Abs(hip.position.y-.63f)<.01f,"M3004 return");
            return low;
        }
        Require(Land(MotionPreset.Normal)>Land(MotionPreset.Strong)+.04f,"M3004 compression");
        foreach(var dir in new[]{left,right,forward,Vector3.back}){
            Reset();
            for(int i=0;i<=9;i++)Frame(MotionId.Hit,i,dir);
            float impact=Dot(chest.up,dir);
            for(int i=10;i<=27;i++)Frame(MotionId.Hit,i,dir);
            Require(impact>.20f&&Mathf.Abs(Dot(chest.up,dir))<.04f,"M7001 "+dir);
        }
        Reset();
        var rightHind=view.At(RigSocket.RightFoot);
        float initial=rightHind.position.x;
        for(int i=0;i<=14;i++)Frame(MotionId.Hit,i,right,MotionPreset.Strong);
        Require(rightHind.position.x>initial+.12f,"M7001 strong recovery step");
        Reset();
        for(int i=0;i<=17;i++)Frame(MotionId.Pounce,i);
        Require(root.position.y>.4f&&front.position.z-root.position.z>.57f,"M4018 reach");
        root.position=zero;
        for(int i=0;i<=36;i++)Frame(MotionId.Death,i);
        var still=front.position;
        var head=view.At(RigSocket.Head);
        var facing=head.rotation;
        for(int i=37;i<=66;i++)Frame(MotionId.Death,i);
        Require(hip.position.y<.2f&&Mathf.Abs(chest.up.y)<.1f&&Distance(still,front.position)<.001f&&
            Quaternion.Angle(facing,head.rotation)<.1f,"M7003 interrupted pounce and held collapse");
        Reset();
        Require(hip.position.y>.6f&&chest.up.y>.99f,"M7003 reset");
        root.position=origin;view.ResetPose();
    }
}
#endif
