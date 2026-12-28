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
    IEnumerator LeaderTrial()
    {
        portal=FindFirstObjectByType<RangeGate>();
        walker=FindFirstObjectByType<HumanMotor>();
        spells=FindFirstObjectByType<SpellWorld>();
        FindFirstObjectByType<LabControls>().HitPause=false;
        TrialKeyboard();
        var orbit=FindFirstObjectByType<OrbitCamera>();
        orbit.FreeAim=false;
        var start=new Vector3(0,.05f,-5.4f);
        walker.Relocate(start);
        yield return null;
        orbit.ResetView(17,-12);
        portal.Summon(FindFirstObjectByType<SpellCaster>().ReticleRay(),true,leaders:true);
        yield return null;
        var team=portal.Goblins.Active;
        Check(team.Count==5&&team.All(a=>a.Watching),"warband observation "+portal.Hint);
        if(team.Count!=5)yield break;
        var chief=team.Single(a=>a.Role==GoblinRole.Chief);
        var mage=team.Single(a=>a.Role==GoblinRole.Shaman);
        Check(team.All(a=>a.Species==SpeciesProfile.Goblin&&(a==chief||chief.RelationTo(a).attitude==Attitude.Ally)),
            "five roles share one species and pack alliance");
        Check(chief.Health==240&&mage.Health==92&&chief.GetComponent<CharacterController>().bounds.size.y>1.6f,
            "leader stats and collider size");
        var rig=chief.Rig;
        float span=Distance(rig.arms[0].position,rig.arms[1].position);
        Check(span>.74f&&chief.GetComponent<CharacterController>().bounds.size.x>.97f,
            "broad chief shoulders and body "+span);
        void Reset(bool shaman,bool leader,float distance=5){
            spells.Clear();walker.Relocate(start);
            for(int i=0;i<team.Count;i++){
                var a=team[i];
                a.Watch(true);
                Place(a,new Vector3(-7,.035f,i*1.8f-4));
            }
            void Enable(GoblinAgent a,Vector3 pos){
                Place(a,pos);a.transform.rotation=Quaternion.LookRotation(-forward);
                a.Watch(false);
            }
            if(shaman)Enable(mage,start+forward*6);
            if(leader)Enable(chief,start+forward*distance+(shaman?right*2:zero));
        }
        Reset(false,true);
        for(int i=0;i<80&&chief.Move!=Charge;i++)yield return null;
        Check(chief.Move==Charge,"chief signals a rush");
        walker.Relocate(start+right*3.5f);
        for(int i=0;i<49;i++)yield return null;
        Check(chief.HitsTaken==0&&Mathf.Abs(chief.transform.position.x)<.1f,"fixed heading leaves a dodge window");
        Reset(false,true);
        for(int i=0;i<83;i++)yield return null;
        Check(chief.HitsTaken==1&&walker.Vitals.Health==79,"single rush impact "+walker.Vitals.Health);
        Reset(false,true);
        for(int i=0;i<80&&chief.Move!=Charge;i++)yield return null;
        var bystander=team.Single(a=>a.Role==GoblinRole.Shield);
        Place(bystander,start+forward*2);
        for(int i=0;i<49;i++)yield return null;
        Check(bystander.Health==109&&walker.Vitals.Health==100,"charge stops at first ally "+bystander.Health);
        Reset(false,true,1.55f);
        int braced=0;
        float slip=0;
        for(int i=0;i<77;i++){
            yield return null;
            if(chief.Move!=Maul)continue;
            float age=Member<float>(chief,"age");
            if(age<.4f||age>.96f)continue;
            braced++;
            slip=Mathf.Max(slip,Distance(rig.hands[0].position,rig.club.TransformPoint(down*.16f)));
        }
        Check(braced>10&&slip<.02f,"hammer stays in both hands "+braced+" frames slip "+slip);
        Check(chief.HitsTaken==1&&walker.Vitals.Health==70,"swept hammer head "+walker.Vitals.Health);
        Reset(true,false);
        for(int i=0;i<65&&mage.Move!=Thorns;i++)yield return null;
        Check(mage.Move==Thorns&&Distance(mage.Mark,start)<.25f,"ground mark under player");
        walker.Relocate(start+right*2.4f);
        for(int i=0;i<39;i++)yield return null;
        Check(walker.Vitals.Health==100,"ground mark does not track movement");
        Reset(true,false);
        for(int i=0;i<74;i++)yield return null;
        Check(mage.HitsTaken==1&&walker.Vitals.Health==84,"thorn hit once "+walker.Vitals.Health);
        Reset(true,false);
        for(int i=0;i<65&&mage.Move!=Thorns;i++)yield return null;
        Shoot(mage,1);
        for(int i=0;i<38;i++)yield return null;
        Check(walker.Vitals.Health==100&&mage.Health==78,"interrupt cancels eruption");
        Reset(true,false);
        for(int i=0;i<65&&mage.Move!=Thorns;i++)yield return null;
        var barrier=new GameObject("Raised cover");
        barrier.transform.position=start+forward*3+up;
        barrier.AddComponent<BoxCollider>().size=new Vector3(3,2,.32f);
        Physics.SyncTransforms();
        for(int i=0;i<40;i++)yield return null;
        Check(walker.Vitals.Health==100,"new wall breaks ground spell");
        barrier.SetActive(false);Destroy(barrier);
        Reset(true,false);
        for(int i=0;i<65&&mage.Move!=Thorns;i++)yield return null;
        walker.Relocate(start+right*3);
        Place(bystander,start+right*.65f);
        for(int i=0;i<38;i++)yield return null;
        Check(bystander.Health==114&&walker.Vitals.Health==100,"roots hit a crossing ally "+bystander.Health);
        Reset(true,true,3.2f);
        Shoot(chief,3);
        for(int i=0;i<60&&mage.Move!=Mend;i++)yield return null;
        Check(mage.Move==Mend,"shaman responds to wounded ally");
        for(int i=0;i<34;i++)yield return null;
        Check(chief.Health==226,"mend restores 28 HP "+chief.Health);

        // The same squad holds its ground with a leader, then splits by role.
        Reset(false,false);
        for(int i=0;i<team.Count;i++){
            var a=team[i];
            Place(a,start+forward*4+right*((i-2)*1.55f));
            a.transform.rotation=Quaternion.LookRotation(-forward);
            a.Watch(false);
        }
        for(int i=0;i<6;i++)yield return null;
        var scout=team.Single(a=>a.Role==GoblinRole.Scout);
        var controls=FindFirstObjectByType<LabControls>();
        var hud=FindFirstObjectByType<SpellWorkshop>();
        var panel=Member<UnityEngine.UIElements.VisualElement>(hud,"monitor");
        var details=Member<UnityEngine.UIElements.Label>(hud,"stats");
        Check(panel.style.display.value==UnityEngine.UIElements.DisplayStyle.None,"morale hidden by default");
        controls.Diagnostics=true;
        int beforeLoss=scout.Morale;
        var origin=scout.transform.position;
        chief.ChangeHealth(-chief.MaxHealth);
        for(int i=0;i<24;i++)yield return null;
        Check(beforeLoss>=75&&scout.Morale<30&&scout.Retreating&&!scout.Fleeing&&
            bystander.Morale>=30&&!scout.Rallied&&scout.transform.position.z>origin.z+.2f&&
            Dot(scout.transform.forward,-forward)>.6f,
            $"leader loss, guard holds and scout backs away {beforeLoss}->{scout.Morale} guard {bystander.Morale}");
        Check(panel.style.display.value==UnityEngine.UIElements.DisplayStyle.Flex&&details.text.Contains("사기")&&
            details.text.Contains("후퇴"),"diagnostics show morale and retreat");
        controls.Diagnostics=false;
        mage.ChangeHealth(-mage.MaxHealth);
        var retreatStart=scout.transform.position;
        for(int i=0;i<35;i++)yield return null;
        Check(scout.Fleeing&&!scout.CanApproach&&Dot(scout.transform.forward,forward)>.5f&&
            scout.transform.position.z>retreatStart.z+1.5f&&walker.Vitals.Health==100,
            $"rapid losses turn retreat into flight {scout.Morale} {scout.Label} {scout.transform.position}");
        Check(panel.style.display.value==UnityEngine.UIElements.DisplayStyle.None,"diagnostics hide morale again");
        var pack=Member<GoblinPack>(scout,"pack");
        Check(pack.Resolve(scout,Time.time+30,55)>30&&pack.Resolve(scout,Time.time+30,55)<beforeLoss,
            "shock subsides while missing allies still count");
        Reset(false,false);
        Check(team.All(a=>a.Health==a.MaxHealth&&!a.Retreating&&a.Morale==60),
            "practice reset clears panic and restores casualties");

        // Select a ranged specialist inside a real pack. Unlike the original
        // duelist, the shaman has neither a melee trail nor a throwable stone.
        Reset(false,false);
        Place(mage,start+forward*3);
        Place(chief,start+forward*5);
        var control=AbilityExamples.Make("무리 조종","가장 가까운 고블린 조종","active",
            @"function on_cast()
 local x,y,z=player()
 local h=mobile_target(x,y,z,16)
 if h then
  affect(h,'damage',0.5,3)
  possess(h,3)
 end
end",Aspect.Void);
        AbilityTrial.Run(control).Approve(control);
        Check(spells.CastScript(control,start+up,forward,mage.transform.position,1)
            &&walker.Pilot==mage&&walker.Piloting,"Lua selects nearest shaman in five-member squad");
        Shoot(mage,1);
        Check(mage.Health==85&&chief.Health==240&&team.Count==5,"only possessed shaman has reduced damage");
        spells.Clear();
        Check(!walker.Piloting&&mage.Health==92&&mage.conditions.Factor("damage")==1,
            "practice reset releases control and clears modifiers");
        Place(mage,start+forward*3);
        Place(chief,start+forward*5);
        mage.ChangeHealth(-mage.MaxHealth);
        yield return null;
        Check(mage&&mage.Health==0&&mage.Move==Dead&&team.Count==5,"skill death retains a temporary corpse");
        for(int i=0;i<170&&team.Count==5;i++)yield return null;
        Check(team.Count==4&&!walker.Piloting,"skill corpse cleanup preserves other members");
        portal.Dismiss();
        var library=new WorldLibrary(Path.Combine(Application.temporaryCachePath,"GoblinLeaders"));
        var slot=library.Create("다섯 고블린",1957);
        portal.EnterWorld(slot);
        for(int i=0;i<300&&(walker.WaitingForGround||i<55);i++)yield return null;
        orbit.ResetView(17,-12);
        portal.Summon(FindFirstObjectByType<SpellCaster>().ReticleRay(),false,leaders:true);
        yield return null;
        team=portal.Goblins.Active;
        Check(team.Count==5&&team.All(a=>!a.Watching),"direct warband in open world");
        if(team.Count!=5){portal.LeaveWorld();library.Delete(slot);yield break;}
        chief=team.Single(a=>a.Role==GoblinRole.Chief);
        mage=team.Single(a=>a.Role==GoblinRole.Shaman);
        var focus=chief.transform.position;
        var point=walker.transform.position;
        var look=point+up*.95f+forward*2.45f;
        bool frames=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-leaderFrames")>=0;
        bool rally=false,roots=false;
        for(int i=0;i<225;i++){
            yield return null;
            walker.Vitals.Heal(100);
            if(i==3){
                Shot("GoblinLeaders",focus+new Vector3(3,1.5f,-5.9f),focus+up*.9f,34);
                Shot("GoblinLeadersSide",focus+new Vector3(-3.6f,1.72f,-5.5f),focus+up*.96f,35);
            }
            if(frames&&i%2==0)Shot("GoblinRally"+i.ToString("D3"),look+new Vector3(8,5,-6),look,43);
            rally|=team.Any(a=>a.Rallied);roots|=mage.Move==Thorns;
            if(i==80){
                var p=mage.transform.position;
                Shot("GoblinShaman",p+mage.transform.TransformDirection(-1.55f,1.35f,3.85f),p+up*.99f,37);
            }
        }
        Check(rally&&roots,$"full squad rallies {rally} and casts {roots}");
        portal.expedition.Save();
        portal.LeaveWorld();
        portal.EnterWorld(slot);
        for(int i=0;i<300&&portal.Goblins.Active.Count<5;i++)yield return null;
        team=portal.Goblins.Active;
        Check(team.Count==5&&team.Select(a=>a.Role).Distinct().Count()==5&&team.Any(a=>a.Role==GoblinRole.Chief)
            &&team.Any(a=>a.Role==GoblinRole.Shaman),"five roles persist across re-entry");
        chief=team.Single(a=>a.Role==GoblinRole.Chief);
        mage=team.Single(a=>a.Role==GoblinRole.Shaman);
        if(frames){
            // A separate still of the two specialists, taken after the live fight.
            foreach(var a in team)a.Watch(true);
            for(int i=0;i<45;i++)yield return null;
            var center=point+forward*3;
            for(int i=0;i<team.Count;i++){
                var a=team[i];
                var spot=center+(a==chief?right*1.13f:a==mage?-right*1.12f:right*(6+i));
                if(Physics.Raycast(spot+up*2,down,out var ground,5,1,QueryTriggerInteraction.Ignore))
                    spot=ground.point+up*.04f;
                Place(a,spot);a.transform.rotation=Quaternion.Euler(0,a==chief?195:163,0);
                a.Watch(true);
            }
            for(int i=0;i<11;i++)yield return null;
            Shot("GoblinDuo",center+new Vector3(.1f,1.5f,-4.8f),center+up*1.02f,33);
        }
        portal.LeaveWorld();library.Delete(slot);InputSystem.RemoveDevice(trialKeys);
        using var bytes=new MemoryStream();
        using var w=new BinaryWriter(bytes);
        w.Write(0x47424C02);w.Write(1);
        for(int i=1;i<=3;i++){
            for(int k=0;k<7;k++)w.Write(0f);
            w.Write(i==2?0:48);w.Write(false);w.Write((byte)i);
        }
        bytes.Position=0;
        using var r=new BinaryReader(bytes);
        portal.Goblins.Read(r);
        var oldPack=Member<System.Collections.Generic.List<GoblinPack>>(portal.Goblins,"packs")[0];
        Check(oldPack.members.Length==3&&oldPack.members[1].hp==0&&oldPack.members[2].role==GoblinRole.Slinger,
            "fixed-size mixed pack save compatibility");
        portal.Goblins.Clear();
    }
}
#endif
