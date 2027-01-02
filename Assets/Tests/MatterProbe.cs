#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using Boxsand.Environment;
using Boxsand.Magic;
using static Boxsand.Environment.TerrainVolume;
using System;
using System.Reflection;

// Invoked only by MatterCheck.Run in an isolated editor batch session.
[DefaultExecutionOrder(90)]
public sealed partial class MatterProbe:MonoBehaviour
{
    VoxelTerrain world;
    ElementSurface field;
    TerrainVolume grid;
    FragmentPool debris;
    int frame,errors;
    long volume;
    float before;
    Vector3 middle=new(0,.1f,0),wood=new(3.7f,1.3f,-1.5f);
    static T Member<T>(object ob,string key)=>(T)ob.GetType().GetField(key,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(ob);
    void Check(bool ok,string label)
    {
        if(!ok)errors++;
        Debug.Log($"MAT {frame} {ok} {label}");
    }
    void Start(){
        if(!Application.isBatchMode){enabled=false;return;}
        Time.captureFramerate=30;
        UnityEngine.Random.InitState(5319);
        if(Array.IndexOf(System.Environment.GetCommandLineArgs(),"-effectCheck")>=0)packTrial=EffectTrial();
        else if(Array.IndexOf(System.Environment.GetCommandLineArgs(),"-beamCheck")>=0)packTrial=BeamTrial();
        else if(Array.IndexOf(System.Environment.GetCommandLineArgs(),"-terrainActions")>=0)packTrial=TerrainActions();
        else if(Array.IndexOf(System.Environment.GetCommandLineArgs(),"-actionCheck")>=0)packTrial=ActionTrial();
        else if(Array.IndexOf(System.Environment.GetCommandLineArgs(),"-habitat")>=0)packTrial=HabitatTrial();
        else if(Array.IndexOf(System.Environment.GetCommandLineArgs(),"-grazer")>=0)packTrial=GrazerTrial();
        else if(Array.IndexOf(System.Environment.GetCommandLineArgs(),"-ecology")>=0)packTrial=EcologyTrial();
        else if(Array.IndexOf(System.Environment.GetCommandLineArgs(),"-activeIndex")>=0)packTrial=ActiveIndexTrial();
        else if(Array.IndexOf(System.Environment.GetCommandLineArgs(),"-wolfCheck")>=0)packTrial=WolfTrial();
        else if(Array.IndexOf(System.Environment.GetCommandLineArgs(),"-goblinLeaders")>=0)packTrial=LeaderTrial();
        else if(Array.IndexOf(System.Environment.GetCommandLineArgs(),"-goblinPack")>=0)packTrial=PackTrial();
        else if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-goblinOnly")>=0)BeginGoblinTrial();
        else BeginMatter();
    }
    void BeginMatter()
    {
        var gate=FindFirstObjectByType<RangeGate>();
        Member<GameObject>(gate,"deck").SetActive(false);
        Member<GameObject>(gate,"targets").SetActive(false);
        world=gate.Ground;
        world.gameObject.SetActive(true);
        grid=Member<TerrainVolume>(world,"terrain");
        field=world.Surface;
        debris=Member<FragmentPool>(world,"debris");
        field.Actor=FindFirstObjectByType<SpellCaster>().Motor.transform;
        world.ResetGround();
    }
    void Stats(Medium m,out int count,out int units,out float height,out float farthest,out float speed)
    {
        count=units=0;height=0;farthest=0;speed=0;
        for(int i=0;i<field.sites.Length;i++)
        {
            var a=field.sites[i];
            if(a.fill==0 || a.kind!=m)continue;
            var p=Center(Coords(i));count++;units+=a.fill;height+=p.y*a.fill;
            speed=Mathf.Max(speed,a.Velocity.magnitude);farthest=Mathf.Max(farthest,-p.z);
        }
        if(units>0)height/=units;
    }
    void Alter(Process op,Vector3 at,float strength=6,float time=1)
    {
        var recipe=new SpellRecipe("Check");
        var n=recipe.Add(Rune.Alter);n.process=op;n.strength=strength;n.radius=3.5f;n.time=time;
        if(!JsonUtility.FromJson<SpellRecipe>(JsonUtility.ToJson(recipe)).Valid())throw new Exception("invalid "+op);
        field.Alter(n,at,Vector3.forward);
    }
    void Shot(string name,Vector3 eye,Vector3 aim,float fov=47)
    {
        var cam=new GameObject("fixture camera").AddComponent<Camera>();
        cam.CopyFrom(Camera.main);cam.enabled=false;
        if(name=="WaterInside"||name=="WaterOutside")cam.cullingMask&=~LayerMask.GetMask("Player");
        cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(aim-eye));
        cam.fieldOfView=fov;cam.aspect=1.6f;
        var tex=RenderTexture.GetTemporary(1152,720,24);
        var previous=RenderTexture.active;
        using var actorInk=name.StartsWith("Goblin")?new Boxsand.Frontier.ContourPass(cam):null;
        using var waterView=walker&&walker.Gate?new Boxsand.WaterView(cam,FindFirstObjectByType<SpellCaster>()):null;
        cam.targetTexture=tex;cam.Render();RenderTexture.active=tex;
        var frameTex=new Texture2D(1152,720,TextureFormat.RGB24,false);
        frameTex.ReadPixels(new Rect(0,0,1152,720),0,0);frameTex.Apply();
        System.IO.File.WriteAllBytes("Logs/"+name+".png",frameTex.EncodeToPNG());
        if(name is "StormStudy" or "FireStudy" or "RandomBank" or "Grove0" or "TimberYard0C" or "Lodge0B" or "Depth4C" or "Lodge4" or "PoolC" or "Quarry8")
            MeasureView(name,cam,tex,frameTex);
        if(name=="RandomBank")CheckContours(cam,tex,frameTex);
        if(name=="GoblinFight58"){
            var burst=GameObject.Find("Body impact").GetComponent<MeshRenderer>();
            Check(burst.enabled,"impact visible at contact");
            burst.enabled=false;
            MeasureView("GoblinNoBurst",cam,tex,frameTex);
            burst.enabled=true;
            MeasureView("GoblinBurst",cam,tex,frameTex);
        }
        if(name=="GoblinFight56"){
            var wake=GameObject.Find("Club wake").GetComponent<MeshRenderer>();
            Check(wake.enabled,"leap trail visible at peak");
            wake.enabled=false;
            MeasureView("GoblinNoWake",cam,tex,frameTex);
            wake.enabled=true;
            MeasureView("GoblinWake",cam,tex,frameTex);
        }
        cam.targetTexture=null;
        RenderTexture.active=previous;RenderTexture.ReleaseTemporary(tex);
        Destroy(frameTex);Destroy(cam.gameObject);
    }
    void MeasureView(string name,Camera camera,RenderTexture target,Texture2D shot)
    {
        using var outline=name.StartsWith("Goblin")?null:new Boxsand.Frontier.ContourPass(camera);
        var times=new double[7];
        for(int batch=-1;batch<times.Length;batch++){
            var watch=System.Diagnostics.Stopwatch.StartNew();
            for(int i=0;i<4;i++)camera.Render();
            RenderTexture.active=target;
            shot.ReadPixels(new Rect(0,0,1,1),0,0,false);
            watch.Stop();
            if(batch>=0)times[batch]=watch.Elapsed.TotalMilliseconds/4;
        }
        Array.Sort(times);
        Debug.Log($"MAT view {name} {times[3]:F2} ms");
    }
    void CheckContours(Camera camera,RenderTexture target,Texture2D shot)
    {
        var original=shot.GetPixels32();
        int Changed()
        {
            camera.Render();RenderTexture.active=target;
            shot.ReadPixels(new Rect(0,0,target.width,target.height),0,0);shot.Apply();
            var result=shot.GetPixels32();
            int changed=0;
            for(int i=0;i<result.Length;i++)
                if(Math.Abs(original[i].g-result[i].g)>10)changed++;
            return changed;
        }
        // A second actor behind the lens exercises multi-actor culling.
        var extra=GameObject.CreatePrimitive(PrimitiveType.Capsule);
        extra.transform.position=camera.transform.position-camera.transform.forward*4;
        var body=extra.GetComponent<MeshRenderer>();
        var originalPaint=new Material(Shader.Find("Universal Render Pipeline/Lit"));
        body.sharedMaterial=originalPaint;
        var actor=extra.AddComponent<Boxsand.ToonEntity>();
        actor.SendMessage("Start");
        Check(actor.pieces.Count==1&&body.sharedMaterial.shader.name=="Boxsand/Entity cel","second actor uses same cel shader");
        using(new Boxsand.Frontier.ContourPass(camera)){
            int pixels=Changed();
            Check(pixels>400&&pixels<original.Length/40,"character silhouette coverage "+pixels);
            System.IO.File.WriteAllBytes("Logs/ContourSample.png",shot.EncodeToPNG());
        }
        actor.enabled=false;
        Check(body.sharedMaterial==originalPaint&&!Boxsand.ToonEntity.Visible.Contains(actor),"actor release restores material");
        extra.SetActive(false);Destroy(extra);Destroy(originalPaint);
        Check(Changed()<100,"outline disabled restores original");
        int originalMask=camera.cullingMask;
        camera.cullingMask&=~LayerMask.GetMask("Player");
        Changed();
        original=shot.GetPixels32();
        using(new Boxsand.Frontier.ContourPass(camera))
            Check(Changed()<100,"camera hides silhouette with player");
        camera.cullingMask=originalMask;
        var pose=camera.transform;
        var focus=walker.transform.position+Vector3.up*.94f;
        for(int i=0;i<4;i++){
            var direction=Quaternion.Euler(0,55+i*90,0)*walker.transform.forward;
            pose.position=focus+direction*3.24f+Vector3.up*.43f;
            pose.LookAt(focus);
            camera.fieldOfView=41;
            Changed();
            System.IO.File.WriteAllBytes("Logs/PlainRobe"+i+".png",shot.EncodeToPNG());
            using var outline=new Boxsand.Frontier.ContourPass(camera);
            Changed();
            System.IO.File.WriteAllBytes("Logs/InkRobe"+i+".png",shot.EncodeToPNG());
        }
        var times=new[]{new double[5],new double[5]};
        for(int batch=0;batch<5;batch++)for(int k=0;k<2;k++){
            int mode=k^(batch&1);
            using var pass=mode==1?new Boxsand.Frontier.ContourPass(camera):null;
            void Sync(){
                RenderTexture.active=target;
                shot.ReadPixels(new Rect(0,0,1,1),0,0,false);
            }
            camera.Render();Sync();
            var watch=System.Diagnostics.Stopwatch.StartNew();
            for(int i=0;i<4;i++)camera.Render();
            Sync();watch.Stop();
            times[mode][batch]=watch.Elapsed.TotalMilliseconds/4;
        }
        Array.Sort(times[0]);Array.Sort(times[1]);
        Debug.Log($"MAT contour time {times[0][2]:F2} -> {times[1][2]:F2} ms");
    }
    void LateUpdate()
    {
        try{
        if(packTrial!=null){
            frame++;
            if(packTrial.MoveNext())return;
            Debug.Log("MAT PACK DONE errors="+errors);enabled=false;EditorApplication.Exit(errors);return;
        }
        if(duel||trialKeys!=null){
            if(!GoblinTrial())return;
            Debug.Log("MAT GOBLIN DONE errors="+errors);enabled=false;EditorApplication.Exit(errors);return;
        }
        int t=++frame;
        if(t==5)Check(world.FillTank(new Vector3(0,0,-5.5f)),"tank");
        if(t==17){
            volume=field.WaterUnits;
            Check(volume==2156*255 && field.Pending==0,"at rest "+volume+" pending="+field.Pending);
            world.Explode(new Vector3(0,.26f,-2),1.56f,Aspect.Wind);
        }
        if(t==29||t==65||t==130){
            Stats(Medium.Water,out var count,out var units,out var h,out var dist,out var speed);
            Check(units==volume && units==field.WaterUnits,"breach units="+units+" active="+field.Pending+" count="+count+" dist="+dist+" speed="+speed);
            if(t==65)Check(dist>2.25,"jet");
        }
        if(t==44)Shot("FlowCheck",new Vector3(4,2.8f,-6.5f),new Vector3(0,.55f,-1.3f));
        if(t==144)Shot("Suspended",new Vector3(2.3f,2.9f,-1.3f),new Vector3(0,2.2f,2.6f));
        if(t==425)Shot("Falling",new Vector3(2.3f,2.4f,-3.6f),new Vector3(0,1.49f,0));
        if(t==400)Shot("Hanging",new Vector3(1.67f,2.78f,-2.8f),new Vector3(0,3.14f,0));
        if(t==480)Shot("EmberCheck",new Vector3(.8f,2.2f,-5.4f),wood);
        if(t==132){
            world.ResetGround();
            Check(field.SplashAt(new Vector3(0,2.25f,3),Vector3.forward,1.2f),"wall jet");
            Stats(Medium.Water,out _,out _,out before,out _,out _);volume=field.WaterUnits;
            Alter(Process.Halt,new Vector3(0,2,2),1,.55f);
        }
        if(t==143){
            Stats(Medium.Water,out _,out _,out float h,out _,out _);
            Check(before>1.4f && Mathf.Abs(h-before)<.001f,"suspended at "+h);
        }
        if(t==180){
            Stats(Medium.Water,out _,out _,out float h,out _,out _);
            Check(h<.55f && field.WaterUnits==volume,"fall y="+h+" units="+field.WaterUnits);
            world.ResetGround();
            Check(field.Pour(middle,1.3f),"pool");
            volume=field.WaterUnits;
        }
        if(t==185)Check(field.Electrify(middle,.37f)>15,"conduct "+field.LastSpread);
        if(t==190){field.Chill(middle,3,-30);Check(field.Frozen>0,"frozen "+field.Frozen);}
        if(t==196){field.Heat(middle,3,20);Check(field.WaterUnits==volume && field.Frozen==0,"thaw remaining="+field.Frozen+" volume="+field.WaterUnits+" target="+volume);world.ResetGround();
            Check(debris.Spawn(wood+Vector3.up*1.25f,Vector3.down,new Cargo{kind=Medium.Wood,heat=520,fuel=2,fill=150}),"ember");}
        if(t==216){Check(world.Burning>0,"wood ignited "+world.Burning);world.ResetGround();
            field.Pour(middle,1.1f);
            debris.Spawn(middle+Vector3.up,Vector3.down,new Cargo{kind=Medium.Wood,heat=500,fuel=2,fill=100});}
        if(t==235){Check(world.Burning==0 && !world.SenseDebris(middle,2,new Inscription(Rune.Observe){condition=Condition.Fire},out _),"extinguished");
            world.ResetGround();
            field.Generate(new Inscription(Rune.Matter){medium=Medium.Gas,pattern=Pattern.Sphere,count=1,radius=.85f,degrees=50},middle,Vector3.up);
            Stats(Medium.Gas,out var n,out var units,out before,out _,out _);volume=units;
            Check(n>0,"gas start "+n+" "+units);}
        if(t==257){Stats(Medium.Gas,out var n,out var units,out float h,out _,out _);
            Check(n>10 && units==volume && h>before,"gas n="+n+" units="+units+" y="+h);world.ResetGround();
            // Remove the lower four layers of the pillar within the destruction budget.
            Check(world.Construct(new Inscription(Rune.Build){radius=.6f,height=2.6f,structure=Structure.Pillar},middle,Vector3.forward,new Vector3(10,0,0)),"pillar");
            for(int x=69;x<75;x++)for(int z=70;z<74;z++)for(int y=12;y<16;y++)
                if(grid.cells[Index(x,y,z)].Solid)for(int i=0;i<5;i++)world.Corrode(Index(x,y,z));
        }
        if(t>=258 && t<269){
            for(int x=69;x<75;x++)for(int z=70;z<74;z++)for(int y=12;y<16;y++)
                if(grid.cells[Index(x,y,z)].Solid)for(int i=0;i<5;i++)world.Corrode(Index(x,y,z));
            if(world.MovingBlocks>0)Alter(Process.Halt,middle,1,.5f);
        }
        if(t==274)Shot("Detached",new Vector3(2.5f,1.5f,-4),new Vector3(0,1.25f,0));
        if(t==271){Check(world.MovingBlocks>0,"moving "+world.MovingBlocks+" collapsed="+world.Collapsed);}
        if(t==311){Check(world.MovingBlocks==0 && world.Collapsed>0,"landed "+world.MovingBlocks+" pieces="+debris.Active);
            world.ResetGround();
            field.Generate(new Inscription(Rune.Matter){medium=Medium.Rock,pattern=Pattern.Sphere,count=1,radius=.65f},middle+Vector3.up,Vector3.up);
            Alter(Process.Launch,middle,5);Alter(Process.Accelerate,middle,1.5f);Alter(Process.Reflect,middle);
            Stats(Medium.Rock,out _,out _,out _,out _,out float speed);
            Check(speed>4,"velocity x1.5 "+speed);
            Alter(Process.Gravity,middle,2);
        }
        if(t==326){world.ResetGround();field.Generate(new Inscription(Rune.Matter){medium=Medium.Oil,pattern=Pattern.Pool,count=2,radius=.9f},middle,Vector3.forward);
            debris.Spawn(middle+Vector3.up,Vector3.down,new Cargo{kind=Medium.Wood,heat=450,fuel=2,fill=120});}
        if(t==348){
            int oil=0;foreach(var s in field.sites)if(s.kind==Medium.Oil && s.burn>0)oil++;
            Check(oil>0,"burning oil "+oil);world.ResetGround();
            world.ApplyFire(wood,1);world.Explode(wood,1.1f,Aspect.Fire);
            Check(world.SenseDebris(wood,3,new Inscription(Rune.Observe){condition=Condition.Fire},out _),"explosion carries fire "+debris.Active);}
        if(t==365){world.ResetGround();
            Check(field.Count==0 && field.WaterUnits==0 && field.Pending==0 && debris.Active==0 && world.MovingBlocks==0 && world.Burning==0,"reset");
            var spells=FindFirstObjectByType<SpellBook>();
            var lab=FindFirstObjectByType<SpellWorld>();
            Check(spells.Lookup("lab-cinders").Valid() && spells.Lookup("lab-hanging-water").Valid(),"examples");
            lab.Cast(spells.Lookup("lab-hanging-water"),middle+Vector3.up,Vector3.forward,middle);
        }
        if(t==390){
            Stats(Medium.Water,out _,out var units,out var h,out _,out _);
            Check(h>2.5f && units>0,"held water example "+h+" L="+units*8f/255);
        }
        if(t==459){
            Stats(Medium.Water,out _,out var units,out var h,out _,out _);
            Check(h<1 && units>0,"released water example "+h);
            world.ResetGround();
            FindFirstObjectByType<SpellWorld>().Cast(FindFirstObjectByType<SpellBook>().Lookup("lab-cinders"),middle+Vector3.up,Vector3.forward,wood);
        }
        if(t==477)Check(debris.Active>0,"cinders "+debris.Active);
        if(t==510){
            world.ResetGround();
            world.FillTank(new Vector3(0,0,-6));
            for(int i=0;i<4;i++)field.SimulateMatter();
            world.Explode(new Vector3(0,.26f,-2),1.56f,Aspect.Wind);
            for(int i=0;i<30;i++)field.SimulateMatter();
            var watch=new System.Diagnostics.Stopwatch();
            int sum=0;
            long mem=GC.GetAllocatedBytesForCurrentThread();
            watch.Start();
            for(int i=0;i<120;i++){
                sum+=field.Pending;
                field.SimulateMatter();
            }
            watch.Stop();
            long allocated=GC.GetAllocatedBytesForCurrentThread()-mem;
            Debug.Log($"MAT profile mean_ms={watch.Elapsed.TotalMilliseconds/120} mean_cells={sum/120} pending={field.Pending} bytes={allocated}");
            for(int i=0;i<240;i++)field.SimulateMatter();
            Stats(Medium.Water,out var count,out var units,out var h,out var dist,out _);
            Check(units==2156*255,"long flow units="+units+" pending="+field.Pending+" dist="+dist+" h="+h+" count="+count);
            world.ResetGround();
            field.Pour(middle,1.5f);
            for(int i=0;i<180;i++)field.SimulateMatter();
            Check(field.Pending==0,"resting pool "+field.Pending);
            field.Chill(middle,2,-35);
            debris.Spawn(middle+Vector3.up,Vector3.down,new Cargo{kind=Medium.Wood,heat=530,fuel=2,fill=124});
        }
        if(t==536){
            int melted=0;foreach(var a in field.sites)if(a.fill>0 && a.kind==Medium.Water)melted++;
            Check(melted>0,"ember melted ice "+melted);
            world.ResetGround();
            field.Generate(new Inscription(Rune.Matter){medium=Medium.Water,pattern=Pattern.Pool,count=4,radius=1.1f},middle,Vector3.down);
            volume=field.WaterUnits;
            Alter(Process.Invert,middle,1,.8f);
        }
        if(t==555){Stats(Medium.Water,out _,out var units,out float h,out _,out _);
            Check(h>1 && units==volume,"inverted y="+h);world.ResetGround();
            field.Generate(new Inscription(Rune.Matter){medium=Medium.Metal,pattern=Pattern.Sphere,count=3,radius=.85f},middle,Vector3.up);
            field.Heat(middle,.25f,760);}
        if(t==578){int transferred=0;
            for(int i=0;i<field.sites.Length;i++){
                var a=field.sites[i];if(a.kind==Medium.Metal && a.degrees>40 && (Center(Coords(i))-middle).magnitude>.3f)transferred++;
            }
            Check(transferred>0,"heated metal neighbours "+transferred);
            world.ResetGround();
            var skill=new SpellRecipe("물구슬");skill.Add(Rune.Flood);
            FindFirstObjectByType<SpellWorld>().Cast(skill,Vector3.up,Vector3.down,Vector3.zero);
            volume=field.WaterUnits;
            Stats(Medium.Water,out int count,out _,out float h,out _,out _);
            Check(count>200 && h>1 && Mathf.Abs(volume-118*Mathf.PI*169)<2,"orb cells="+count+" units="+volume+" y="+h);
        }
        if(t==583)Shot("OrbBirth",new Vector3(2.6f,1.8f,-3.4f),new Vector3(0,1.15f,0));
        if(t==613){
            Stats(Medium.Water,out _,out int units,out float h,out _,out _);
            Check(h<.45f && volume==units,"orb landed units="+units+" y="+h);
            Shot("OrbLanding",new Vector3(2.6f,1.8f,-3.4f),new Vector3(0,1.15f,0));
            world.ResetGround();
            Check(field.WaterOrb(new Vector3(0,2,3),Vector3.forward,1965),"wall orb");
            Stats(Medium.Water,out _,out _,out h,out _,out _);
            Check(h>1.8f && h<2.2f && field.WaterUnits>62000,"wall orb stays elevated y="+h);
            world.ResetGround();
        }
        if(t is 615 or 633 or 654 or 667) ProbeRuneCasting(t-615);
        if(t>=670&&!checkingWorlds)checkingWorlds=ProbeCaverns(t-670);
        if(checkingWorlds&&!checkingDepth)checkingDepth=ProbeLibrary();
        if(checkingDepth&&!checkingSites)checkingSites=ProbeDepth();
        if(checkingSites&&!checkingLand)checkingLand=ProbeSites();
        if(checkingLand&&ProbeLand()){
            Debug.Log("MAT DONE errors="+errors);enabled=false;EditorApplication.Exit(errors);}
        }catch(Exception e){enabled=false;Debug.LogException(e);EditorApplication.Exit(1);}
    }

    int launchedBefore;
    void ProbeRuneCasting(int tick)
    {
        if(tick==0)
        {
            var area=new SpellRecipe("진입");
            var enter=area.Add(Rune.Enter,area.Add(Rune.Field));
            area.Add(Rune.Capture,area.Add(Rune.Chance,enter));
            Check(SpellCompiler.Valid(area),"nested capture accepts entry");
            enter.rune=Rune.Pulse;
            Check(!SpellCompiler.Valid(area),"nested capture rejects missing entry");

            var boosted=new SpellRecipe("강화 사격");
            var bolt=boosted.Add(Rune.Bolt);
            bolt.sockets=new[]{new Socket(Boost.Volley,2),new Socket(Boost.Haste,30)};
            var saved=SpellCompiler.Practice(boosted);
            Check(saved!=null && saved.nodes[1].Shots==3 &&
                Mathf.Approximately(saved.nodes[1].Speed,bolt.speed*1.3f),"saved rune socket bonuses");
            bolt.sockets[0]=new Socket(Boost.Volley,5);
            Check(!SpellCompiler.Valid(boosted) && saved?.nodes[1].Shots==3,"invalid bonus rejected, snapshot isolated");
            return;
        }
        var lab=FindFirstObjectByType<SpellWorld>();
        if(tick==18)
        {
            var instant=new SpellRecipe("연쇄 사격");
            var first=instant.Add(Rune.Bolt);
            first.time=.1f;
            var delay=instant.Add(Rune.Delay,first);
            delay.time=1;
            instant.Add(Rune.Bolt,delay).origin=Boxsand.Magic.Origin.Player;
            var delayed=SpellCompiler.Practice(instant);
            delay.time=0;
            Check(SpellCompiler.Valid(instant) && delayed!=null,"instant and timed casts valid");
            lab.Clear();
            Vector3 muzzle=Vector3.up*1.55f;
            launchedBefore=lab.Launched;
            lab.Cast(instant,muzzle,Vector3.forward,Vector3.forward*2);
            Check(lab.Launched==launchedBefore+2,"immediate two shots");
            lab.Clear();
            launchedBefore=lab.Launched;
            lab.Cast(delayed,muzzle,Vector3.forward,Vector3.forward*2);
            Check(lab.Launched==launchedBefore+1,"first shot");
        }
        if(tick==39)Check(lab.Launched==launchedBefore+1 && lab.Active==0,"wait after expiry");
        if(tick==52)
        {
            Check(lab.Launched==launchedBefore+2,"second shot after expiry");
            lab.Clear();
        }
    }
}
#endif
