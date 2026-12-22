using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Boxsand.Environment;
using Boxsand.Magic;
using static Boxsand.Frontier.Grid;

namespace Boxsand.Frontier
{
    [DefaultExecutionOrder(-35)]
    public sealed class Expedition : MonoBehaviour
    {
        const int Seed=7471;
        readonly List<Renderer> hidden=new();
        readonly List<Collider> disabled=new();
        SpellCaster caster;
        SpellWorld world;
        PlayerMotor motor;
        OrbitCamera orbit;
        Camera lens;
        Vector3 home;
        Color background;
        CameraClearFlags clear;
        Material rock,water,chipMaterial,meadowStone,plants;
        bool meadow;
        Mesh chip;
        FlowEffects spray;
        ParticleSystem flames;
        WorldAcoustics audioBus;
        internal CavernStream stream;
        internal WorldStore store;
        internal WildMatter matter;
        internal bool Active=>stream!=null;
        float saveAt,pruneAt,refresh,frameTime;
        string message;
        float until;
        public string Status {get;private set;}
        public string Stats {get;private set;}
        internal void Begin(SpellCaster user,SpellWorld spells,OrbitCamera cameraRig,string folder,SurfaceFire fire,bool glade)
        {
            caster=user;world=spells;orbit=cameraRig;motor=caster.Motor;lens=caster.View;
            home=motor.transform.position;
            meadow=glade;
            store=new WorldStore(folder,glade?MeadowBasin.Seed:Seed);
            if(glade && !meadowStone){
                meadowStone=new Material(Resources.Load<Shader>("MeadowStone"));
                plants=new Material(Resources.Load<Shader>("MeadowFlora"));
            }
            if(!rock)
            {
                rock=new Material(Resources.Load<Shader>("CavernStone"));
                water=new Material(Shader.Find("Boxsand/Element surface")){renderQueue=2950};
                water.SetFloat("_DepthWrite",1);water.SetFloat("_Faces",2);water.SetFloat("_Cavern",1);
                chipMaterial=new Material(rock){enableInstancing=true};
                chip=Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                spray=gameObject.AddComponent<FlowEffects>();spray.Init(water);
                audioBus=gameObject.AddComponent<WorldAcoustics>();
                flames=fire.CopyFlames(transform);
            }
            water.SetFloat("_Cavern",glade?2:1);
            audioBus.Bind(world.Effects,motor.transform,orbit.transform);
            matter=new WildMatter(store,audioBus,spray,flames);
            bool saved=store.Resume(out var start,matter.LoadMotion);
            if(!saved){
                var floor=new Vector3Int(16,-47,16);
                while(!store.Get(floor).Solid && floor.y>-90)floor+=Vector3Int.down;
                start=store.Local(floor)+Vector3.up*1.35f;
            }
            // Keep the actor, workshop and casting rig, isolate practice-only scenery.
            foreach(var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                if(r.enabled&&!Keep(r.transform)){r.enabled=false;hidden.Add(r);}
            foreach(var c in FindObjectsByType<Collider>(FindObjectsSortMode.None))
                if(c.enabled&&!Keep(c.transform)){c.enabled=false;disabled.Add(c);}
            clear=lens.clearFlags;background=lens.backgroundColor;
            lens.clearFlags=CameraClearFlags.SolidColor;
            stream=new CavernStream(store,transform,glade?meadowStone:rock,water,glade?plants:null);
            motor.Exploring=true;motor.WaitingForGround=true;
            world.Exploring=true;
            motor.Relocate(start);
            if(glade)orbit.ResetView(10,-5);else orbit.ResetView();
            matter.observer=store.At(start);
            stream.Centre(Chunk(matter.observer));
            saveAt=Time.unscaledTime+20;pruneAt=0;
            Notice(glade?"지하 초원    G  실험 슬롯    F7  저장 후 복귀":"지하 탐사    G  실험 슬롯    H  월드 정보    F6  저장 후 복귀");
        }
        bool Keep(Transform t)=>t.IsChildOf(motor.transform)||t.IsChildOf(world.transform)
            ||t.IsChildOf(world.Effects.transform)||t.IsChildOf(transform)||t.IsChildOf(lens.transform);
        internal void Notice(string text){message=text;until=Time.unscaledTime+6;}
        internal void Save()
        {
            if(!Active||!motor)return;
            store.Flush(motor.transform.position,matter.SaveMotion);
            saveAt=Time.unscaledTime+20;
        }
        internal void End()
        {
            Save();
            stream.Dispose();stream=null;
            foreach(var r in hidden)if(r)r.enabled=true;
            foreach(var c in disabled)if(c)c.enabled=true;
            hidden.Clear();disabled.Clear();
            lens.clearFlags=clear;lens.backgroundColor=background;
            audioBus.ResetSound();spray.Clear();flames.Clear();
            motor.WaitingForGround=motor.Exploring=world.Exploring=false;
            motor.Relocate(home);orbit.ResetView();
            store=null;matter=null;gameObject.SetActive(false);
        }
        internal void Recenter()
        {
            var offset=Chunk(Cell(motor.transform.position))*N;
            Vector3 delta=-(Vector3)offset*Step;
            store.anchor+=offset;
            motor.Shift(delta);stream.Shift(delta);world.Shift(delta);
            matter.Shift(delta);spray.Clear();flames.Clear();orbit.ResetView();
            Physics.SyncTransforms();
        }
        float Crown(int i)
        {
            var v=store.Get(store.map.tips[i]);
            return v.Solid && v.kind==Medium.Wood && !v.built && v.flame<=0?1:0;
        }
        void Update()
        {
            if(!Active)return;
            if(motor.transform.position.sqrMagnitude>192*192)Recenter();
            Vector3 p=motor.transform.position;
            var at=store.At(p);
            matter.observer=at;
            stream.Centre(Chunk(at));stream.Pump();
            motor.WaitingForGround=!stream.Ready(p)||!stream.Ready(p+Vector3.down*2)
                ||!stream.Ready(p+motor.Travel*.22f);
            float now=Time.unscaledTime;
            if(now>=pruneAt){stream.Evict();pruneAt=now+1;}
            if(now>=saveAt)Save();
            if(!motor.Suspended && Keyboard.current?.f5Key.wasPressedThisFrame==true){Save();Notice("탐사 위치와 월드 저장 완료");}
            matter.Advance(Time.deltaTime);
            var feet=store.Get(at+Vector3Int.down);
            motor.OnIce=feet.Solid&&feet.kind==Medium.Ice;
            motor.Shocked=feet.charge>0||store.Get(at).charge>0;
            if(chip)matter.DrawChips(chip,chipMaterial);
            var mist=Color.Lerp(new Color(.225f,.295f,.33f),new Color(.78f,.817f,.825f),Mathf.SmoothStep(0,1,Mathf.InverseLerp(-18,10,at.y*.5f)));
            if(meadow)mist=Color.Lerp(new Color(.36f,.505f,.54f),new Color(.84f,.87f,.84f),Mathf.InverseLerp(-20,8,at.y*.5f));
            lens.backgroundColor=mist;
            var a=(Vector3)store.anchor*Step;
            var drift=new Vector4(a.x%4096,a.y%4096,a.z%4096,a.y);
            rock.SetColor("_Mist",mist);rock.SetVector("_Drift",drift);rock.SetVector("_Actor",p);
            if(meadow){
                meadowStone.SetVector("_Drift",drift);meadowStone.SetColor("_Mist",mist);meadowStone.SetVector("_Actor",p);
                plants.SetVector("_Drift",drift);plants.SetColor("_Mist",mist);plants.SetVector("_Actor",p);
            }
            water.SetColor("_Mist",mist);water.SetVector("_Drift",drift);
            chipMaterial.SetColor("_Mist",mist);chipMaterial.SetVector("_Drift",drift);
            frameTime=Mathf.Lerp(frameTime,Time.unscaledDeltaTime,.09f);
            if(now<refresh)return;
            refresh=now+.22f;
            if(meadow && ((Vector3)store.anchor).sqrMagnitude<256*256)
                meadowStone.SetVector("_Crowns",new Vector4(Crown(0),Crown(1),Crown(4),Crown(3)));
            Status=motor.WaitingForGround?"주변 지형을 불러오는 중":motor.Shocked?"감전":motor.OnIce?"빙판":
                now<until?message:null;
            Stats=$"XYZ   {at.x*.5f:0}   {at.y*.5f:0}   {at.z*.5f:0} m      {1/Mathf.Max(.001f,frameTime):0} FPS\n"+
                $"청크  {stream.Count}   대기  {stream.Pending}    물질  {matter.LastWork} / {matter.Pending}    파편  {matter.Debris}\n"+
                $"메모리  {UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()/1048576} MB    G  실험    F5  저장    {(meadow?"F7":"F6")}  복귀";
        }
        void OnApplicationQuit()=>Save();
        void OnApplicationPause(bool paused){if(paused)Save();}
        void OnDisable(){if(Active)Save();}
        void OnDestroy(){
            stream?.Dispose();
            if(rock)Destroy(rock);if(water)Destroy(water);if(chipMaterial)Destroy(chipMaterial);
            if(meadowStone)Destroy(meadowStone);if(plants)Destroy(plants);
        }
    }
}
