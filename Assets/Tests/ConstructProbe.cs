#if UNITY_EDITOR
using System;
using UnityEngine;
using UnityEditor;
using UnityEngine.UIElements;
using Boxsand;
using Boxsand.Environment;
using Boxsand.Magic;

public sealed class ConstructProbe:MonoBehaviour
{
    bool captured,designs;
    bool captureSequence;
    SpellRecipe launcher;
    Mesh original;
    Quaternion wingAngle;
    Transform wing;
    int frame,shots;
    float hiddenAt;bool reset;
    SpellWorld world;
    RangeGate gate;
    HumanMotor motor;
    LabControls controls;
    SpellWorkshop workshop;
    RenderTexture board;
    Construct tower;
    static void Check(bool ok,string message)
    {
        if(!ok)throw new Exception("ABILITY_CHECK failed "+message);
        Debug.Log("ABILITY_CHECK "+message);
    }
    void Start()
    {
        designs=Array.IndexOf(System.Environment.GetCommandLineArgs(),"-designCheck")>=0;
        captureSequence=Array.IndexOf(System.Environment.GetCommandLineArgs(),"-frames")>=0;
        Time.captureFramerate=30;UnityEngine.Random.InitState(882);
        world=FindFirstObjectByType<SpellWorld>();gate=FindFirstObjectByType<RangeGate>();
        motor=FindFirstObjectByType<SpellCaster>().Motor;controls=FindFirstObjectByType<LabControls>();
        workshop=FindFirstObjectByType<SpellWorkshop>();
    }
    void Cast(SpellRecipe s){
        var trial=AbilityTrial.Run(s);trial.Approve(s);trial.Warm(world);
        motor.Vitals.Refill();
        Check(world.CastScript(s,motor.transform.position+Vector3.up,Vector3.forward,Vector3.zero,1),s.title+" "+world.AbilityNotice);
    }
    static void Capture(string name,RenderTexture texture){
        var prev=RenderTexture.active;RenderTexture.active=texture;
        var image=new Texture2D(texture.width,texture.height,TextureFormat.RGB24,false);
        image.ReadPixels(new Rect(0,0,texture.width,texture.height),0,0);image.Apply();
        System.IO.File.WriteAllBytes("Logs/"+name+".png",image.EncodeToPNG());Destroy(image);
        RenderTexture.active=prev;
    }
    void Shot(string name){
        var camera=new GameObject("Sample").AddComponent<Camera>();
        camera.CopyFrom(Camera.main);camera.enabled=false;
        var focus=motor.transform.position+new Vector3(0,.85f,1.42f);
        camera.transform.position=focus+new Vector3(4.7f,2.4f,1.92f);
        if(designs){
            bool bow=name.StartsWith("Ballista");
            focus=motor.transform.position+(bow?new Vector3(.05f,.82f,2.05f):new Vector3(0,1.39f,1.65f));
            camera.transform.position=focus+(bow?new Vector3(3.18f,3.78f,4.98f):new Vector3(4.76f,1.37f,5.85f));
        }
        if(name.StartsWith("Scout")){
            focus=tower.transform.position+new Vector3(0,.63f,0);
            camera.transform.position=focus+new Vector3(1.85f,.77f,2.74f);
        }
        if(name=="FieldGun"){
            focus=tower.transform.position+Vector3.up*.68f;
            camera.transform.position=focus+new Vector3(3.2f,1.53f,2.33f);
        }
        using var contour=new Boxsand.Frontier.ContourPass(camera);
        camera.transform.LookAt(focus);
        camera.fieldOfView=32;camera.aspect=1.6f;
        var tex=RenderTexture.GetTemporary(1152,720,24);
        camera.targetTexture=tex;camera.Render();Capture(name,tex);
        if(name=="Ballista"||name=="FrostSentry"||name=="FieldGun"){
            if(name=="FrostSentry"){
            var body=tower.hull.GetComponent<MeshFilter>().sharedMesh;
            var head=tower.crown.GetComponent<MeshFilter>().sharedMesh;
            Check(tower.hull.sharedMaterial==tower.crown.sharedMaterial,"shared palette");
            Debug.Log($"ABILITY_CHECK mesh triangles {(body.GetIndexCount(0)+head.GetIndexCount(0))/3}, vertices {body.vertexCount+head.vertexCount}");
            }
            void Visible(bool show){
                if(tower.rig!=null)tower.rig.root.gameObject.SetActive(show);
                else tower.hull.enabled=tower.crown.enabled=show;
            }
            // Alternate visibility at identical game time, camera, seed and resolution.
            // Median CPU submission overhead in the editor, not GPU frame time.
            var baseline=new double[11];var placed=new double[11];
            var timer=new System.Diagnostics.Stopwatch();
            for(int i=0;i<22;i++){
                bool show=(i%4) is 1 or 2;
                Visible(show);
                timer.Restart();camera.Render();timer.Stop();
                (show?placed:baseline)[i/2]=timer.Elapsed.TotalMilliseconds;
            }
            Visible(true);
            Array.Sort(baseline);Array.Sort(placed);
            Debug.Log($"ABILITY_CHECK Render CPU median ms {baseline[5]:0.000} vs {placed[5]:0.000}");
        }
        camera.targetTexture=null;RenderTexture.ReleaseTemporary(tex);Destroy(camera.gameObject);
    }
    void Update(){
        try{Run(++frame);}catch(Exception e){Debug.LogException(e);enabled=false;EditorApplication.Exit(1);}
    }
    void Designs(int t){
        if(Array.IndexOf(System.Environment.GetCommandLineArgs(),"-artCheck")>=0){
            if(t==2)AbilityChecks.Run();
            if(t==3){motor.Relocate(new Vector3(0,.05f,-4));Cast(AbilityExamples.Artillery());tower=world.Placements[0];}
            if(t==12){
                tower.rig.Pose(1,0);tower.rig.Pose(2,-9);
                Shot("FieldGun");
                Debug.Log("ABILITY_CHECK sculpture "+tower.rig.data.plan.triangles);
                tower.rig.SlideTo(3,new Vector3(0,0,-.2f),.12f);
            }
            if(t==18){
                Check(tower.rig.pivots[3].localPosition.z<-.19f,"local recoil");
                world.Clear();
                Cast(AbilityExamples.Scout());tower=world.Placements[0];
                Check(tower.rig.view!=null&&tower.rig.pivots[1].parent==tower.rig.view.At(RigSocket.RightHand),"equipment attached to animated hand");
                Debug.Log("ABILITY_CHECK rig triangles "+tower.rig.view.root.GetComponent<SkinnedMeshRenderer>().sharedMesh.GetIndexCount(0)/3);
            }
            if(t==28){
                Shot("Scout");
                wingAngle=tower.rig.view.At(RigSocket.RightHand).rotation;
                Check(tower.rig.view.profile.TryMotion("Swing",out int swing),"registered club swing");
                tower.rig.Animate(new AbilityCommand{op=Op.Motion,count=swing,speed=1});
            }
            if(t>=29&&t<=60&&t%2==0)Shot("ScoutFrame"+(t-30).ToString("D2"));
            if(t==44)Check(Quaternion.Angle(wingAngle,tower.rig.view.At(RigSocket.RightHand).rotation)>25,"joint swing");
            if(t==65){
                var avatar=tower.rig.view;
                world.Clear();
                Check(!avatar.root.gameObject.activeInHierarchy,"skin hidden on reset");
                Cast(AbilityExamples.Scout());
                Check(avatar==world.Placements[0].rig.view,"pooled skeleton reused");
                Debug.Log("ABILITY_CHECK sculpture passed");
                EditorApplication.Exit(0);
            }
            return;
        }
        if(t==2){
            board=RenderTexture.GetTemporary(1440,900,24);
            workshop.GetComponent<UIDocument>().panelSettings.targetTexture=board;
            controls.Edit(true);workshop.OpenDesignSample();
        }
        if(t==65){
            workshop.VerifyModel();
            Capture("DesignWorkshop",board);
            workshop.GetComponent<UIDocument>().panelSettings.targetTexture=null;
            RenderTexture.ReleaseTemporary(board);controls.Edit(false);
        }
        if(t<=65)return;
        t-=65;
        if(t==10)motor.Relocate(new Vector3(0,.05f,-4));
        if(t==20){shots=world.Launched;launcher=AbilityExamples.Ballista();Cast(launcher);}
        if(t==32){
            tower=world.Placements[0];
            Check(tower.rig!=null&&tower.hp==85&&tower.box.enabled,"Lua custom collider");
            original=tower.rig.filters[0].sharedMesh;
            Shot("Ballista");
        }
        if(t==55)Shot("BallistaB");
        if(t==78){
            Check(world.Launched>shots&&tower.Alive&&tower.hp==85,"custom weapon");
            world.Clear();Check(tower.rig==null,"release custom assembly");
            Cast(AbilityExamples.Wings());
        }
        if(captureSequence&&t>=79&&t<=148)Shot("WingFrame"+(t-79).ToString("D3"));
        if(t==84){
            wing=GameObject.Find("Lua assembly").transform.Find("Part 0/Part 1");
            wingAngle=wing.localRotation;Shot("WingsStart");
        }
        if(t==102){
            Check(Quaternion.Angle(wingAngle,wing.localRotation)>5,"moving hinge");
            Shot("Wings");
        }
        if(t==113)Shot("WingsB");
        if(t==143)Shot("WingsFire");
        if(t==149){
            Check(!wing.gameObject.activeInHierarchy,"released wings");
            world.Clear();gate.ToggleDuel();
        }
        if(t==175){
            Check(gate.Opponent.Sees,"observer");
            Cast(AbilityExamples.Make("감각","test","active",
                "function on_cast() local x,y,z=player() local h=target(x,y,z,14) if h then affect(h,'sight',0,1.1) end state('gravity',0.3,1.1) end",Aspect.Void));
        }
        if(t==184)Check(!gate.Opponent.Sees&&motor.Factor("gravity")==.3f,"perception and gravity");
        if(t==220){
            Check(gate.Opponent.Sees&&motor.Factor("gravity")==1,"modifiers expire");world.Clear();gate.ToggleDuel();
            motor.Relocate(new Vector3(0,.05f,-4));
        }
        if(t==232){Cast(AbilityExamples.Landing());}
        if(t==237)Check(!motor.Grounded,"rising");
        if(t==255)Shot("Landing");
        if(t==282){
            Check(motor.Grounded&&motor.Factor("gravity")==1,"landed and restored gravity");
            world.Clear();
            motor.Vitals.Refill();
            Check(world.CastScript(launcher,motor.transform.position+Vector3.up,Vector3.forward,Vector3.zero,1),"recast approved model");
            Check(world.Placements[0].rig.filters[0].sharedMesh==original,"reused mesh");
            world.Clear();
            if(Array.IndexOf(System.Environment.GetCommandLineArgs(),"-reviewObject")<0){
                Debug.Log("ABILITY_CHECK design passed");EditorApplication.Exit(0);return;
            }
            var generated=AbilityGenerator.Parse(System.IO.File.ReadAllText("Logs/GeneratedObject.lua"),"preview",local:true);
            Cast(generated);
        }
        if(t==310)Shot("Generated");
        if(t==347){
            Shot("GeneratedEffect");
            Debug.Log("ABILITY_CHECK design passed");EditorApplication.Exit(0);
        }
    }
    void Run(int t){
        if(designs){Designs(t);return;}
        if(t==950)throw new Exception("timeout "+(Time.time-hiddenAt)+" scale "+Time.timeScale);
        if(t==5){
            board=RenderTexture.GetTemporary(1440,900,24);
            workshop.GetComponent<UIDocument>().panelSettings.targetTexture=board;
            controls.Edit(true);workshop.CheckBuiltin();
        }
        if(t==30){
            Capture("Mirror",board);
            workshop.GetComponent<UIDocument>().panelSettings.targetTexture=null;
            RenderTexture.ReleaseTemporary(board);controls.Edit(false);
            motor.Relocate(new Vector3(0,.05f,-4));
        }
        if(t==38)Shot("Before");
        if(t==40){
            shots=world.Launched;Cast(AbilityExamples.Sentry());
            tower=world.Placements[0];Check(tower.hp==80&&tower.box.enabled&&tower.crown.enabled,"solid turret");
        }
        if(t==64)Shot("FrostSentry");
        if(t>=68&&t<94&&world.Active>0&&!captured){Shot("FrostVolley");captured=true;}
        if(t==66)Shot("FrostShot");
        if(t==87)Check(world.Launched>shots,"automatic shots");
        if(t==510){
            Check(tower.Alive,"survives script end");shots=world.Launched;
        }
        if(t==555){
            Check(world.Launched>shots,"continues after 15 seconds");
            var beam=new SpellRecipe("check");beam.Add(Rune.Beam);
            world.Cast(beam,tower.Center-Vector3.right*2,Vector3.right,tower.Center);
            Check(tower.hp==66,"beam damage");
            for(int i=0;i<3;i++){var blast=new SpellRecipe("test");blast.Add(Rune.Blast).radius=2;world.Cast(blast,tower.Center,Vector3.up,tower.Center);}
        }
        if(t==560){Check(!tower.Alive&&!tower.box.enabled,"destroyed");shots=world.Launched;}
        if(t==601){
            Check(shots==world.Launched,"destroyed turret stops firing");world.Clear();gate.ToggleDuel();
        }
        if(t==623){
            Check(gate.Opponent.Sees,"seen before");
            Cast(AbilityExamples.Make("단독 은신","test","active","function on_cast() state('visibility',0,0.4) end",Aspect.Void));
        }
        if(t==630)Check(!gate.Opponent.Sees&&!tower.Alive,"stealth without decoy");
        if(t==644){
            Check(gate.Opponent.Sees,"sight restored without decoy");
            hiddenAt=Time.time;Cast(AbilityExamples.Veil());
        }
        if(t==659){
            Debug.Log($"ABILITY_CHECK test time {Time.time-hiddenAt} dt {Time.deltaTime}");
            Check(!gate.Opponent.Sees&&motor.Factor("visibility")==0&&motor.Factor("noise")==0,"hidden");
            Check(motor.GetComponentInChildren<ToonEntity>().Cutaway>.7f,"robe fade");
        }
        if(t>659&&!reset&&Time.time-hiddenAt>1.64f){
            reset=true;
            Debug.Log("ABILITY_CHECK elapsed "+(Time.time-hiddenAt)+" frame "+t+" scale "+Time.timeScale);
            Check(motor.Factor("visibility")==1&&motor.Factor("noise")==1,"stealth timeout");
            world.Clear();Check(!world.Placements[0].Alive,"reset removes decoy");
        }
        if(t>659&&Time.time-hiddenAt>2.4f){
            Check(gate.Opponent.Sees,"sight restored");
            var cover=AbilityExamples.Make("구조물 피격","test","active","function on_cast() local x,y,z=player() spawn(x+2,y,z,'wall',32,0,'Frost',1) end",Aspect.Frost);
            Cast(cover);
            var wall=world.Placements[0];Check(world.ClubHit(wall.Center,wall.Center+Vector3.up*.5f,.1f,14)&&wall.hp==18,"melee damage");
            world.Clear();
            Debug.Log("ABILITY_CHECK construct passed");EditorApplication.Exit(0);
        }
    }
}
namespace Boxsand
{
    public sealed partial class SpellWorkshop
    {
        internal void OpenDesignSample()=>SelectDesign(AbilityExamples.Wings());
        internal void VerifyModel(){
            if(theatre==null||modelImage.image==null||page!=0)throw new Exception("stage UI "+statusLine.text);
            SetPage(1);RenderPage();
            if(displayed==null||page!=1)throw new Exception("model UI "+statusLine.text);
            SetPage(2);
            if(page!=0)throw new Exception("stage UI");
            chartStart=Time.unscaledTime-.7f;RenderPage();
        }
        internal void CheckBuiltin(){
            foreach(var s in book.Examples){
                SelectDesign(s);
                if(description.text.Length<8||report.text.Length<5)throw new Exception("missing description "+s.key);
            }
            SelectDesign(book.Lookup("starter-mirror"));
            chartStart=Time.unscaledTime-1.75f;
            Debug.Log("ABILITY_CHECK builtin descriptions "+book.Examples.Count);
        }
    }
}
#endif
