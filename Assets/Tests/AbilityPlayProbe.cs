#if UNITY_EDITOR
using System;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEditor;
using Boxsand;
using Boxsand.Magic;
using Boxsand.Environment;

[DefaultExecutionOrder(98)]
public sealed class AbilityPlayProbe : MonoBehaviour
{
    int frame;
    RenderTexture board;
    SpellWorld world;
    SpellCaster caster;
    RangeGate gate;
    LabControls controls;
    SpellWorkshop workshop;
    UIDocument doc;
    int blasts,contacts,hits;
    string folder;
    readonly Vector3Int river=new(4,26,48);
    SpellRecipe prepared;
    System.Threading.Tasks.Task<AbilityTrial> pending;
    void Start()
    {
        if(!Application.isBatchMode){enabled=false;return;}
        Time.captureFramerate=30;
        world=FindFirstObjectByType<SpellWorld>();caster=FindFirstObjectByType<SpellCaster>();
        gate=FindFirstObjectByType<RangeGate>();controls=FindFirstObjectByType<LabControls>();
        workshop=FindFirstObjectByType<SpellWorkshop>();doc=workshop.GetComponent<UIDocument>();
        world.Exploded+=(p,r,a)=>blasts++;
        world.Contact+=(p,d,s)=>{contacts++;if(s.rune==Rune.Bolt)hits++;};
    }
    static void Require(bool ok,string msg)
    {
        if(!ok)throw new Exception("ABILITY_CHECK failed "+msg);
        Debug.Log("ABILITY_CHECK OK "+msg);
    }
    void Update()
    {
        try{Run(++frame);}catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);enabled=false;}
    }
    void CheckBook()
    {
        string path=System.IO.Path.GetFullPath("Logs/ability-book-"+Guid.NewGuid().ToString("N")+".json");
        SpellBook Book(){
            var g=new GameObject("isolated ability book");
            g.SetActive(false);
            var obj=g.AddComponent<SpellBook>();
            typeof(SpellBook).GetField("path",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(obj,path);
            g.SetActive(true);return obj;
        }
        var book=Book();
        var legacy=new SpellRecipe("original");legacy.Add(Rune.Bolt);
        Require(book.Save(legacy,true),"original spell save");
        var skill=AbilityExamples.Gravity();
        skill.prompt="저장 실험";AbilityTrial.Run(skill).Approve(skill);
        book.Slot=3;Require(book.Save(skill,true),"script save");
        Destroy(book.gameObject);
        var reloaded=Book();
        Require(reloaded.Equipped(0).title=="original"&&reloaded.Equipped(3).lua==skill.lua&&
            reloaded.Equipped(3).prompt=="저장 실험"&&reloaded.Equipped(3).report.mana>0,"both formats restored");
        var original=reloaded.Current;
        reloaded.Preview(skill);
        Require(reloaded.Current==skill,"preview overlays equipped slot");
        reloaded.EndPreview();
        Require(reloaded.Current==original,"preview restores equipped slot");
        var other=reloaded.Equipped(3);
        Require(reloaded.Equip(other)&&reloaded.Current==other,"equip refreshes occupied slot");
        Require(reloaded.Remove(other.key)&&reloaded.Equip(original)&&reloaded.Current==original,"delete and re-equip");
        Destroy(reloaded.gameObject);
    }
    void CheckPlacement(){
        var motor=caster.Motor;
        var spell=AbilityExamples.Make("기둥","경사면","active",
            "function on_cast() cast_motion('GroundCast') local x,y,z=origin() spawn(x,y,z,'pillar',35,8,'Neutral',1) end",Aspect.Neutral);
        AbilityTrial.Run(spell).Approve(spell);
        motor.Vitals.Refill();
        var at=motor.transform.position+Vector3.right*3;
        var ramp=new GameObject("placement slope");
        ramp.transform.SetPositionAndRotation(at+Vector3.up*.4f,Quaternion.Euler(0,0,32));
        var box=ramp.AddComponent<BoxCollider>();box.size=new Vector3(3,.3f,3);
        var obstruction=new GameObject("placement blocker");
        obstruction.transform.position=at+Vector3.up*1.55f;
        obstruction.AddComponent<BoxCollider>().size=new Vector3(.9f,1.2f,.9f);
        Physics.SyncTransforms();
        float before=motor.Vitals.Mana;
        bool Cast()=>world.CastScript(spell,at,Vector3.forward,at,1);
        Require(!Cast()&&world.Remaining(spell)==0&&motor.Vitals.Mana==before,"blocked pillar costs nothing");
        obstruction.SetActive(false);
        Physics.SyncTransforms();
        Require(Cast()&&world.Remaining(spell)>0&&motor.Vitals.Mana<before,"immediate retry on slope");
        var pillar=world.Placements[0];
        Require(pillar.Alive&&pillar.transform.position.y>at.y+.7f,"pillar clears uphill corner");
        world.Clear();Destroy(obstruction);Destroy(ramp);
    }
    void CheckWorldBuild(){
        var motor=caster.Motor;
        var store=gate.expedition.store;
        var cell=store.At(motor.transform.position)+new Vector3Int(10,7,0);
        var at=store.Local(cell);
        var spell=AbilityExamples.Make("지형 기둥","경사면","active",
            "function on_cast() local x,y,z=origin() build(x,y,z,'Pillar',1,2) end",Aspect.Neutral);
        AbilityTrial.Run(spell).Approve(spell);
        motor.Vitals.Refill();
        float before=motor.Vitals.Mana;
        bool Cast()=>world.CastScript(spell,at,Vector3.forward,at,1);
        for(int x=-1;x<=1;x++)for(int z=-1;z<=1;z++)for(int y=-2;y<=6;y++)
            store.Put(cell+new Vector3Int(x,y,z),Boxsand.Frontier.Voxel.Stone(Medium.Rock,false));
        Require(!Cast()&&world.Remaining(spell)==0&&motor.Vitals.Mana==before,"buried terrain build costs nothing");
        for(int x=-1;x<=1;x++)for(int z=-1;z<=1;z++)for(int y=x+1;y<=6;y++)
            store.Put(cell+new Vector3Int(x,y,z),default);
        Require(Cast()&&world.Remaining(spell)>0&&motor.Vitals.Mana<before,"uneven terrain build and payment");
        Require(store.Get(cell+Vector3Int.left).built&&store.Get(cell+Vector3Int.up).built&&
            store.Get(cell+Vector3Int.right+Vector3Int.up*2).built,"three stepped foundations");
    }
    void CheckSculpt(Vector3 point){
        var actor=caster.Motor;
        var arena=(IAbilityWorld)world;
        Require(!arena.Sample(point).HasValue,"empty before sculpt");
        foreach(string material in new[]{"Wood","Air"}){
            var brush=AbilityExamples.Make("brush"+material,"test","active",
                "function on_cast() local x,y,z=origin() sculpt(x,y,z,0,'"+material+"') end",Aspect.Neutral);
            AbilityTrial.Run(brush).Approve(brush);
            actor.Vitals.Refill();
            Require(world.CastScript(brush,point,Vector3.forward,point,1),"live sculpt "+material+" "+world.AbilityNotice);
            Require(material=="Air"?!arena.Sample(point).HasValue:arena.Sample(point)?.kind==Medium.Wood,"read after "+material);
        }
    }
    Vector3 expectedExit;
    void CheckDeepTravel(){
        var motor=caster.Motor;
        var field=gate.expedition;
        var store=field.store;
        var start=motor.transform.position;
        var grid=gate.TerrainCells;
        var top=new Vector3(start.x,grid.Datum+64,start.z);
        var y=grid.Column(top,grid.Datum+3,out var material);
        Require(y.HasValue&&material!=Medium.Wood,"live surface query "+y);
        // Keep the centre line of each column open, but obstruct the first
        // two landing volumes. Exercise all three probes in the same cast.
        var surface=store.At(new Vector3(start.x,y.Value+.25f,start.z));
        var stone=Boxsand.Frontier.Voxel.Stone(Medium.Rock,false);
        foreach(int dx in new[]{0,6,-6}){
            for(int x=-1;x<=1;x++)for(int z=-1;z<=1;z++)for(int j=-1;j<=5;j++)
                store.Put(surface+new Vector3Int(dx+x,j,z),j<0?stone:default);
            if(dx>=0)store.Put(surface+new Vector3Int(dx+1,1,0),stone);
        }
        expectedExit=new Vector3(start.x-3,y.Value+.25f,start.z)-Vector3.up*grid.Datum;
        var entry=new Vector3(start.x,grid.Datum-265,start.z);
        var cell=store.At(entry);
        for(int x=-2;x<=2;x++)for(int z=-2;z<=7;z++)for(int j=-1;j<=5;j++)
            store.Put(cell+new Vector3Int(x,j,z),j<0?Boxsand.Frontier.Voxel.Stone(Medium.Rock,false):default);
        Require(world.CanArrive(entry),"valid deep feet");
        world.Arrive(entry);
        field.Recenter();
        var here=motor.transform.position;
        Require(grid.Datum>200&&!world.CanArrive(here-Vector3.up),"rebase and reject rock");
        var blocked=AbilityExamples.Make("blocked","test","active","function on_cast() local x,y,z=player() warp(x,y-1,z) end",Aspect.Neutral);
        AbilityTrial.Run(blocked).Approve(blocked);
        motor.Vitals.Refill();
        var before=motor.Vitals.Mana;
        Require(!world.CastScript(blocked,here,Vector3.forward,here,1)&&motor.Vitals.Mana==before&&
            world.Remaining(blocked)==0&&motor.transform.position==here,"blocked warp leaves position and cost untouched");
        CheckSculpt(here+Vector3.forward*2+Vector3.up);
        var gateSpell=AbilityExamples.SurfaceGate();
        AbilityTrial.Run(gateSpell).Approve(gateSpell);
        motor.Vitals.Refill();
        Require(world.CastScript(gateSpell,here+Vector3.up,Vector3.forward,here+Vector3.forward,1),"deep portal "+world.AbilityNotice);
        motor.Relocate(here+Vector3.forward*2);
    }
    void Run(int t)
    {
        if(t==5){
            board=RenderTexture.GetTemporary(1440,900,24,RenderTextureFormat.ARGB32);
            doc.panelSettings.targetTexture=board;
            var example=AbilityExamples.SustainedBeam();
            AbilityTrial.Run(example).Approve(example);
            FindFirstObjectByType<SpellBook>().Preview(example);
            controls.Edit(true);
            prepared=AbilityExamples.Gravity();
            pending=System.Threading.Tasks.Task.Run(()=>AbilityTrial.Run(prepared));
        }
        if(t==60){
            // Pin the workshop preview to its sustained pose.
            typeof(SpellWorkshop).GetField("chartStart",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)
                .SetValue(workshop,Time.unscaledTime-1.6f);
            doc.rootVisualElement.Q("abilityChart").MarkDirtyRepaint();
        }
        if(t>=25&&t<70)return;
        if(t>=70)t-=45;
        if(t==25){
            var root=doc.rootVisualElement;
            Require(root.Q("editor").childCount==1 && root.Q("editor")[0].name=="forge","only ability forge mounted");
            Require(root.Q("forge").resolvedStyle.width>100&&root.Q<TextField>("abilityKey").isPasswordField,"prompt / key");
            Require(root.Q<Label>("abilityStatus").text.Contains("검증 완료"),root.Q<Label>("abilityStatus").text);
            var shelf=root.Q<ScrollView>("abilityShelf");
            Require(shelf.Q<Button>("toggleBasics")!=null&&shelf.Query<Label>(className:"entryName").ToList().Count==
                7+FindFirstObjectByType<SpellBook>().Saved.Count,"seven examples, saved spells and collapsed basics");
            void ToggleBasics(){
                var button=shelf.Q<Button>("toggleBasics");
                using var submit=NavigationSubmitEvent.GetPooled();
                submit.target=button;
                button.SendEvent(submit);
            }
            int count=shelf.Query<Label>(className:"entryName").ToList().Count;
            ToggleBasics();
            Require(shelf.Query<Label>(className:"entryName").ToList().Count==count+FindFirstObjectByType<SpellBook>().Examples.Count,
                "basic spells available on demand");
            ToggleBasics();
            Require(shelf.Query<Label>(className:"entryName").ToList().Count==count,"collapse basics");
            var prev=RenderTexture.active;RenderTexture.active=board;
            var image=new Texture2D(board.width,board.height,TextureFormat.RGB24,false);
            image.ReadPixels(new Rect(0,0,board.width,board.height),0,0);image.Apply();
            System.IO.File.WriteAllBytes("Logs/AbilityWorkshop.png",image.EncodeToPNG());Destroy(image);
            RenderTexture.active=prev;
            doc.panelSettings.targetTexture=null;RenderTexture.ReleaseTemporary(board);
            controls.Edit(false);
            FindFirstObjectByType<SpellBook>().EndPreview();
            CheckPlacement();
            var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
            foreach(string name in new[]{"deck","targets"})((GameObject)typeof(RangeGate).GetField(name,flags).GetValue(gate)).SetActive(false);
            gate.Ground.gameObject.SetActive(true);
            gate.Ground.Surface.Actor=caster.Motor.transform;
            world.Clear();
        }
        if(t==32){
            var s=prepared;pending.Result.Approve(s);pending.Result.Warm(world);
            var origin=new Vector3(0,3,0);
            var v=caster.Motor.Vitals;
            v.Spend(v.Stamina);
            float old=v.Mana;
            Require(world.CastScript(s,origin,Vector3.down,Vector3.zero,1)&&v.Mana==old-s.permit.mana&&v.Stamina==0,"cast costs only mana with empty stamina");
            Require(!world.CastScript(s,origin,Vector3.down,Vector3.zero,1),"cooldown");
            CheckBook();
        }
        if(t==73)Require(hits==1&&contacts>=3,"direct contact and force");
        if(t==150){
            Require(blasts==1&&gate.Ground.Removed>0,"terrain excavation");
            world.Clear();caster.Motor.Vitals.Refill();
            var ice=AbilityExamples.Make("결빙","물 실험","active",
                "function on_cast() matter(0,0.1,0,'Water',6,18,'Pool',1,1) after(0.2,function() alter(0,0.1,0,2,'Cool',-40) end) end",Aspect.Frost);
            AbilityTrial.Run(ice).Approve(ice);
            Require(world.CastScript(ice,Vector3.up,Vector3.down,Vector3.zero,1),"water and cooling");
        }
        if(t==155)Require(gate.Ground.Surface.WaterUnits>0,"water before cooling");
        if(t==160)Require(world.Sense(Vector3.zero,2,new Inscription(Rune.Observe){condition=Condition.Freeze},out _),"freeze event");
        if(t==166){
            Require(gate.Ground.Surface.Frozen>0&&world.Sense(Vector3.zero,2,new Inscription(Rune.Observe){medium=Medium.Ice,condition=Condition.Touch},out _),"ice persists");
            world.Clear();Require(world.Active==0,"reset");
            var noExit=AbilityExamples.SurfaceGate();
            AbilityTrial.Run(noExit).Approve(noExit);
            var motor=caster.Motor;
            motor.Vitals.Refill();
            var mana=motor.Vitals.Mana;
            Require(!world.CastScript(noExit,motor.transform.position,Vector3.forward,Vector3.forward,1)&&
                world.Remaining(noExit)==0&&mana==motor.Vitals.Mana&&world.AbilityNotice.Contains("지형"),"missing exit costs nothing");
            CheckSculpt(new Vector3(2,1.5f,0));
            folder=System.IO.Path.GetFullPath("Logs/AbilityWorld-"+Guid.NewGuid().ToString("N"));
            gate.ToggleWild(folder);
            Require(gate.Exploring,"enter isolated world");
        }
        if(t==174){
            var store=gate.expedition.store;
            Require(store.Get(river).Fluid,"natural river");
            var point=store.Local(river);
            Require(((IAbilityWorld)world).Sample(point)?.kind==Medium.Water,"live river sample");
            string code=FormattableString.Invariant($"function on_cast() alter({point.x},{point.y},{point.z},1.5,'Cool',-40) end");
            var freeze=AbilityExamples.Make("강 결빙","물 실험","active",code,Aspect.Frost);
            AbilityTrial.Run(freeze).Approve(freeze);
            caster.Motor.Vitals.Refill();
            Require(world.CastScript(freeze,caster.Motor.transform.position,Vector3.forward,point,1),"world cast");
            Require(store.Get(river).kind==Medium.Ice,"world frozen");
            Require(((IAbilityWorld)world).Sample(point)?.kind==Medium.Ice,"updated river sample");
            CheckWorldBuild();
            var body=caster.Motor;
            body.Vitals.Refill();
            body.Vitals.SpendMana(19);
            body.Vitals.Spend(24);
            body.Inventory.Select(2);
            Require(((IAbilityWorld)world).Measure(null,0,"mana")==81,"Lua observes mana independently");
            gate.LeaveWorld();
            Require(body.Inventory.Selected==0&&body.Vitals.Mana==100,"practice isolated from world");
        }
        if(t==190){
            gate.ToggleWild(folder);
            Require(gate.expedition.store.Get(river).kind==Medium.Ice,"world save / reload");
            var body=caster.Motor;
            Require(body.Inventory.Selected==2&&body.Vitals.Mana==81&&body.Vitals.Stamina==76,"restore both resources and selected item");
            CheckDeepTravel();
        }
        if(t==214){
            var actual=caster.Motor.transform.position+(Vector3)gate.expedition.store.anchor*.5f;
            Require(Vector3.Distance(expectedExit,actual)<1,"deep portal arrival "+actual+" expected "+expectedExit+" "+world.AbilityNotice);

            gate.LeaveWorld();
            Debug.Log("ABILITY_CHECK play passed");EditorApplication.Exit(0);
        }
    }
}
#endif
