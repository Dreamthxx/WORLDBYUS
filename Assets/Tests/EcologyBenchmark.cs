#if UNITY_EDITOR || BOXSAND_ECOLOGY_TEST
using System.Collections;
using Boxsand;
using Boxsand.Environment;
using Boxsand.Frontier;
using Boxsand.Magic;
using UnityEngine;
using static UnityEngine.Vector3;

// Identical mixed encounter for the Editor regression and opt-in Windows benchmark.
internal sealed class MixedEncounter
{
    internal readonly EnemyMotor[] actors=new EnemyMotor[18];
    internal readonly GrazerHerd[] groups=new GrazerHerd[3];
    internal readonly WolfPack[] wolves=new WolfPack[2];
    internal readonly GoblinPack[] patrols=new GoblinPack[2];

    internal MixedEncounter(HumanMotor walker,SpellWorld spells,OrbitCamera orbit,Vector3 center)
    {
        var stats=new GoblinStats();
        for(int i=0;i<18;i++){
            var p=center+new Vector3((i%6-2.5f)*2,.06f,(i/6-1)*3);
            if(i<6){
                var group=groups[i/2]??=new GrazerHerd(new Vector2Int(i/2,0),i<4);
                var animal=group.members[i%2];animal.home=animal.position=p;
                animal.actor=new GameObject("grazer").AddComponent<HerbivoreAgent>();
                animal.actor.Setup(walker,spells,animal,zero);
                actors[i]=animal.actor;
            }else if(i<12){
                var group=wolves[(i-6)/3]??=new WolfPack();
                var wolf=group.members[i%3];wolf.home=wolf.position=p;wolf.yaw=180;
                wolf.actor=new GameObject("wolf").AddComponent<WolfAgent>();
                wolf.actor.Setup(walker,spells,wolf,zero);
                actors[i]=wolf.actor;
            }else{
                var group=patrols[(i-12)/3]??=new GoblinPack(3,zero);
                var unit=group.members[i%3];unit.home=unit.position=p;
                unit.role=GoblinRole.Brawler;unit.hp=100;unit.yaw=180;
                unit.actor=GoblinRig.Spawn(unit.role).gameObject.AddComponent<GoblinAgent>();
                unit.actor.Setup(walker,spells,orbit,stats,unit,zero);
                actors[i]=unit.actor;
            }
        }
        Physics.SyncTransforms();
    }
}

#if UNITY_EDITOR
public static class EcologyBuild
{
    public static void Run()
    {
        var options=new UnityEditor.BuildPlayerOptions {
            scenes=new[]{"Assets/Scenes/SampleScene.unity"},
            locationPathName="Logs/EcologyPlayer/FieldCheck.exe",
            target=UnityEditor.BuildTarget.StandaloneWindows64,
            extraScriptingDefines=new[]{"BOXSAND_ECOLOGY_TEST"}
        };
        var report=UnityEditor.BuildPipeline.BuildPlayer(options);
        if(report.summary.result!=UnityEditor.Build.Reporting.BuildResult.Succeeded)
            throw new System.Exception("Ecology player build failed");
    }
}
#else
public sealed class EcologyBenchmark : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Launch()
    {
        if(Application.isBatchMode)new GameObject("Ecology test").AddComponent<EcologyBenchmark>();
    }
    IEnumerator Start()
    {
        yield return null;
        QualitySettings.vSyncCount=0;
        Application.targetFrameRate=-1;
        var portal=FindFirstObjectByType<RangeGate>();
        var walker=FindFirstObjectByType<HumanMotor>();
        var spells=FindFirstObjectByType<SpellWorld>();
        var orbit=FindFirstObjectByType<OrbitCamera>();
        FindFirstObjectByType<LabControls>().HitPause=false;
        var library=new WorldLibrary(System.IO.Path.Combine(Application.temporaryCachePath,"EcologyPlayer"));
        var slot=library.Create("benchmark",1957);
        portal.EnterWorld(slot);
        for(int t=0;t<360&&(walker.WaitingForGround||t<90);t++)yield return null;
        if(walker.WaitingForGround||walker.Suspended){Application.Quit(2);yield break;}
        var center=walker.transform.position+Vector3.up*24;
        var floor=new GameObject("arena");
        floor.transform.position=center+Vector3.down*.5f;
        floor.AddComponent<BoxCollider>().size=new Vector3(25,1,25);
        orbit.enabled=false;
        var cam=Camera.main;
        cam.transform.position=center+Vector3.up*8+Vector3.back*12;
        cam.transform.LookAt(center);
        Debug.Log($"BENCH {SystemInfo.graphicsDeviceName} {SystemInfo.processorType} {Screen.width}x{Screen.height} batch graphics");
        var image=new RenderTexture(1280,720,24);
        cam.targetTexture=image;
        cam.enabled=false;
        var frames=new double[120];
        foreach(int count in new[]{0,18}){
            var encounter=count==0?null:new MixedEncounter(walker,spells,orbit,center);
            for(int i=0;i<40;i++){cam.Render();yield return null;}
            var start=System.GC.GetAllocatedBytesForCurrentThread();
            double last=Time.realtimeSinceStartupAsDouble;
            for(int i=0;i<frames.Length;i++){
                cam.Render();
                yield return null;
                double now=Time.realtimeSinceStartupAsDouble;
                frames[i]=(now-last)*1000;
                last=now;
            }
            long allocated=System.GC.GetAllocatedBytesForCurrentThread()-start;
            System.Array.Sort(frames);
            int live=0;
            if(encounter!=null)foreach(var actor in encounter.actors)if(actor.Health>0)live++;
            Debug.Log($"BENCH start={count} remaining={live} frames={frames.Length} median={frames[60]:F2}ms p95={frames[113]:F2}ms managed={allocated/frames.Length}B/frame");
        }
        cam.targetTexture=null;
        image.Release();
        portal.LeaveWorld();
        library.Delete(slot);
        Application.Quit(0);
    }
}
#endif
#endif