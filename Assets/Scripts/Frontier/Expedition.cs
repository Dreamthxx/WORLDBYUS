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
        readonly List<Renderer> hidden=new();
        readonly List<Collider> disabled=new();
        SpellCaster caster;
        SpellWorld world;
        HumanMotor motor;
        OrbitCamera orbit;
        Camera lens;
        Vector3 home;
        Color background;
        CameraClearFlags clear;
        Material stone,water,plants,sky,originalSky;
        Texture2D grain;
        // A 64 KiB tile shared by terrain, vegetation and water. Hardware
        // filtering interpolates the four noise corners with one lookup.
        static Texture2D MakeGrain()
        {
            var tex=new Texture2D(256,256,TextureFormat.R8,false,true){
                name="World grain",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Repeat};
            var bytes=tex.GetRawTextureData<byte>();
            uint seed=5319;
            for(int i=0;i<bytes.Length;i++){
                seed^=seed<<13;seed^=seed>>17;seed^=seed<<5;
                bytes[i]=(byte)(seed>>24);
            }
            tex.Apply(false,true);
            return tex;
        }
        Mesh chip;
        FlowEffects spray;
        ParticleSystem flames;
        WorldAcoustics audioBus;
        internal CavernStream stream;
        internal WorldStore store;
        internal WildMatter matter;
        internal Survey survey;
        internal GoblinRoster goblins;
        internal WolfRoster wolves;
        internal GrazerRoster grazers;
        internal ActiveIndex<EntityMotor> Neighbors=>motor.Neighbors;
        internal Habitats habitats {get;private set;}
        internal bool SafeGround(Vector3 feet,float height)
        {
            var low=store.At(feet+Vector3.up*.15f);
            var top=store.At(feet+Vector3.up*height);
            for(int y=low.y;y<=top.y;y++){
                var v=store.Get(new Vector3Int(low.x,y,low.z));
                if(v.Fluid||v.flame>0||v.Solid&&v.built)return false;
            }
            return store.Get(low+Vector3Int.down).flame<=0;
        }
        internal static int RemainingCapacity(int guards,int predators,int grazers)
            =>Mathf.Max(0,18-guards-predators-grazers);
        internal int FreeSlots=>RemainingCapacity(goblins.Active.Count,wolves.Active.Count,grazers.Active.Count);
        int placementFrame=-1;
        internal bool TryPlacement()
        {
            if(placementFrame==Time.frameCount)return false;
            placementFrame=Time.frameCount;
            return true;
        }
        internal bool Hidden(Vector3 feet,float height)
        {
            var point=feet+Vector3.up*(height*.5f);
            var v=lens.WorldToViewportPoint(point);
            return v.z<=0||v.x<-.08f||v.x>1.08f||v.y<-.12f||v.y>1.12f||
                Physics.Linecast(lens.transform.position,feet+Vector3.up*height,1,QueryTriggerInteraction.Ignore)&&
                Physics.Linecast(lens.transform.position,point,1,QueryTriggerInteraction.Ignore);
        }
        internal bool Active=>stream!=null;
        float saveAt,pruneAt,refresh;
        string message;
        float until;
        DepthZone zone;
        // Coordinates and diagnostics are independently optional. Sample once
        // per refresh even when the coordinate label is updated every frame.
        string environmentText,statsText;
        internal string EnvironmentReadout {
            get {
                if(!Active)return null;
                if(environmentText==null){
                    var pos=motor.transform.position;
                    var at=store.At(pos);
                    environmentText=EnvironmentAt(at,store.map.At(at),pos.y+store.anchor.y*Step);
                }
                return environmentText;
            }
        }
        string EnvironmentAt(Vector3Int at,Valley valley,float y)
        {
            var map=store.map;
            var column=map.Landscape(at.x,at.z);
            if(zone==DepthZone.Surface){
                if(!map.climate)return $"지상 · {valley.Name}";
                var field=map.SurfaceField(column);
                return $"지상 · {Geology.LandscapeName(field)}\n기온 {Geology.Air(field,y):0}°C   지면 습도 {field.moisture:0%}";
            }
            if(!map.subsurface)return zone.Name();
            var cave=map.Layer(column,Geology.Level(y)).cave;
            return $"{zone.Name()} · {cave.Name}\n기온 {cave.Temperature(y):0}°C   지면 습도 {cave.moisture:0%}\n지열 {cave.heat:0%}   암반 강도 {cave.hardness:0%}";
        }
        static float Blend(float y,float edge)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(edge+9,edge-9,y));
        static Color CavernMist(float y)
        {
            var edges=DepthBands.Boundaries;
            var color=Color.Lerp(new Color(.36f,.505f,.54f),new Color(.255f,.39f,.395f),Blend(y,edges.x));
            color=Color.Lerp(color,new Color(.32f,.345f,.48f),Blend(y,edges.y));
            return Color.Lerp(color,new Color(.415f,.30f,.26f),Blend(y,edges.z));
        }
        public string Status {get;private set;}
        public string Stats => !Active ? null : statsText ??=
            $"시드 {store.map.Seed}\n"+
            $"청크  {stream.Count}   대기  {stream.Pending}    물질  {matter.LastWork} / {matter.Pending}    파편  {matter.Debris}    덩어리  {matter.BodyCount}\n"+
            $"메모리  {UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()/1048576} MB";
        internal void Begin(SpellCaster user,SpellWorld spells,OrbitCamera cameraRig,WorldSlot slot,SurfaceFire fire,GoblinStats tuning)
        {
            caster=user;world=spells;orbit=cameraRig;motor=caster.Motor;lens=caster.View;
            home=motor.transform.position;
            store=new WorldStore(slot);
            goblins=new GoblinRoster(caster,world,orbit,tuning,this);
            wolves=new WolfRoster(motor,world,this);
            grazers=new GrazerRoster(motor,world,this);
            habitats=new Habitats(this);
            if(!stone){
                stone=new Material(Resources.Load<Shader>("MeadowStone")){enableInstancing=true};
                stone.SetVector("_DepthEdges",DepthBands.Boundaries);
                plants=new Material(Resources.Load<Shader>("MeadowFlora"));
                water=new Material(Shader.Find("Boxsand/Element surface")){renderQueue=2950};
                water.SetFloat("_DepthWrite",1);water.SetFloat("_Faces",0);water.SetFloat("_Cavern",1);
                grain=MakeGrain();
                stone.SetTexture("_WorldGrain",grain);
                plants.SetTexture("_WorldGrain",grain);
                water.SetTexture("_WorldGrain",grain);
                chip=Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                spray=gameObject.AddComponent<FlowEffects>();spray.Init(water);
                audioBus=gameObject.AddComponent<WorldAcoustics>();
                flames=fire.CopyFlames(transform);
            }
            audioBus.Bind(world.Effects,motor.transform,orbit.transform);
            survey=new Survey(store,stone,plants,water);
            matter=new WildMatter(store,audioBus,spray,flames,transform,stone,plants);
            motor.Inventory.Clear();
            bool saved=store.Resume(out var start,r=>{
                matter.LoadMotion(r);
                if(motor.Vitals.Read(r))motor.Inventory.Read(r,Resources.Load<InventoryItem>);
                goblins.Read(r,hasMore:true);
                wolves.Read(r,hasMore:true);
                grazers.Read(r);
                habitats.Read(r);
            });
            if(!saved)motor.Vitals.Refill();
            bool moved=saved && RecoverPosition(ref start);
            float yaw=-5;
            if(!saved)start=store.map.Region(0,0).Landing(store.map,out yaw);
            // Keep the actor, workshop and casting rig, isolate practice-only scenery.
            foreach(var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                if(r.enabled&&!Keep(r.transform)){r.enabled=false;hidden.Add(r);}
            foreach(var c in FindObjectsByType<Collider>(FindObjectsSortMode.None))
                if(c.enabled&&!Keep(c.transform)){c.enabled=false;disabled.Add(c);}
            clear=lens.clearFlags;background=lens.backgroundColor;
            originalSky=RenderSettings.skybox;
            if(!sky)sky=new Material(Resources.Load<Shader>("FrontierSky"));
            RenderSettings.skybox=sky;
            lens.clearFlags=CameraClearFlags.Skybox;
            stream=new CavernStream(store,transform,stone,water,plants);
            motor.Exploring=true;motor.WaitingForGround=true;
            world.Exploring=true;
            motor.Relocate(start);
            orbit.ResetView(10,yaw);
            matter.observer=store.At(start);
            stream.Centre(Chunk(matter.observer));
            saveAt=Time.unscaledTime+20;pruneAt=refresh=0;
            zone=DepthBands.At(start.y+store.anchor.y*Step);
            environmentText=statsText=null;
            Notice(moved?"저장 위치가 막혀 근처 빈 공간으로 이동했습니다":
                zone.Name()+"\nM 지도    F3 환경    Esc 메뉴");
        }
        internal void Arrived()
        {
            // Recenter on the next Update, outside the Lua callback. The new
            // terrain may have no colliders until the streaming jobs finish.
            var p=motor.transform.position;
            matter.observer=store.At(p);
            stream.Centre(Chunk(matter.observer));
            motor.WaitingForGround=!stream.Ready(p)||!stream.Ready(p+Vector3.down*2);
            environmentText=statsText=null;
            refresh=pruneAt=0;
        }
        internal void Respawn()
        {
            var start=store.map.Region(0,0).Landing(store.map,out float yaw)-(Vector3)store.anchor*Step;
            RecoverPosition(ref start,true);
            motor.Relocate(start);
            motor.ResetPractice();
            motor.WaitingForGround=true;
            if(start.sqrMagnitude>192*192)Recenter();
            orbit.ResetView(10,yaw);
            Save();
        }
        static bool Hot(Voxel voxel)=>voxel.flame>0||voxel.Fluid&&voxel.kind==Medium.Lava;
        // Terrain edits or moving objects may have blocked the last saved position.
        // Allow feet on sloped surfaces and keep valid airborne positions unchanged.
        bool RecoverPosition(ref Vector3 position,bool respawning=false)
        {
            var from=store.At(position);
            bool blocked=respawning;
            for(int i=1;i<=3;i++)
                blocked|=store.Get(store.At(position+Vector3.up*(i*Step))).Solid;
            if(!blocked)return false;
            bool Clear(Vector3Int feet)
            {
                for(int x=-1;x<=1;x++)for(int z=-1;z<=1;z++)for(int y=0;y<5;y++){
                    var voxel=store.Get(feet+new Vector3Int(x,y,z));
                    if(voxel.Solid||voxel.Fluid||Hot(voxel))return false;
                }
                return true;
            }
            // Look for a dry landing nearby before returning to the valley centre.
            for(int radius=0;radius<=8;radius++)
            for(int x=-radius;x<=radius;x++)for(int z=-radius;z<=radius;z++){
                if(Mathf.Max(Mathf.Abs(x),Mathf.Abs(z))!=radius)continue;
                var column=from+new Vector3Int(x*Units,0,z*Units);
                for(int j=0;j<=32;j++){
                    var feet=column+Vector3Int.up*((j%2==0?1:-1)*((j+1)/2));
                    var ground=store.Get(feet+Vector3Int.down);
                    if(!ground.Solid||Hot(ground)||!Clear(feet))continue;
                    position=store.Local(feet)+Vector3.up*.25f;
                    return true;
                }
            }
            var center=store.map.At(from).center;
            var p=Cell(new Vector3(center.x,20,center.y));
            while(!Clear(p))p+=Vector3Int.up;
            position=store.Local(p);
            return true;
        }
        bool Keep(Transform t)=>t.IsChildOf(motor.transform)||t.IsChildOf(world.transform)
            ||t.IsChildOf(world.Effects.transform)||t.IsChildOf(transform)||t.IsChildOf(lens.transform);
        internal void Notice(string text){message=text;until=Time.unscaledTime+6;}
        internal void Save()
        {
            if(!Active||!motor)return;
            survey.Save();
            store.Flush(motor.transform.position,w=>{
                matter.SaveMotion(w);
                motor.Vitals.Write(w);
                motor.Inventory.Write(w);
                goblins.Write(w);
                wolves.Write(w);
                grazers.Write(w);
                habitats.Write(w);
            });
            saveAt=Time.unscaledTime+20;
        }
        internal void AbortLoad()
        {
            if(Active)return;
            goblins?.Clear();goblins=null;
            wolves?.Clear();wolves=null;
            grazers?.Clear();grazers=null;habitats=null;
            survey?.Dispose();survey=null;
            matter?.ClearBodies();matter=null;store=null;
            gameObject.SetActive(false);
        }
        internal void End()
        {
            Save();
            goblins.Clear();goblins=null;
            wolves?.Clear();wolves=null;
            grazers?.Clear();grazers=null;habitats=null;
            survey.Dispose();survey=null;
            matter.ClearBodies();
            stream.Dispose();stream=null;
            foreach(var r in hidden)if(r)r.enabled=true;
            foreach(var c in disabled)if(c)c.enabled=true;
            hidden.Clear();disabled.Clear();
            if(sky&&RenderSettings.skybox==sky)RenderSettings.skybox=originalSky;
            lens.clearFlags=clear;lens.backgroundColor=background;
            audioBus.ResetSound();spray.Clear();flames.Clear();
            motor.WaitingForGround=motor.Exploring=world.Exploring=false;
            motor.Inventory.Clear();
            motor.Relocate(home);motor.ResetPractice();orbit.ResetView();
            store=null;matter=null;gameObject.SetActive(false);
        }
        internal void Recenter()
        {
            var offset=Chunk(Cell(motor.transform.position))*N;
            Vector3 delta=-(Vector3)offset*Step;
            store.anchor+=offset;
            motor.Shift(delta);stream.Shift(delta);world.Shift(delta);goblins.Shift(delta);wolves.Shift(delta);grazers.Shift(delta);
            matter.Shift(delta);refresh=0;spray.Clear();flames.Clear();orbit.Shift(delta);
            Physics.SyncTransforms();
        }
        void Lighting(Valley valley,Vector4 drift,Vector3 anchor)
        {
            // Retain the skylight above the basin in earlier saves.
            var offset=new Vector2(drift.x-anchor.x,drift.z-anchor.z);
            var center=valley.center+offset;
            var sun=store.map.climate?Vector4.zero:new Vector4(center.x,center.y,9/valley.aperture,valley.home?1:0);
            stone.SetVector("_Well",sun);plants.SetVector("_Well",sun);water.SetVector("_Well",sun);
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
            goblins.Stream(p);wolves.Stream(p);grazers.Stream(p);
            if(!motor.Suspended&&!motor.WaitingForGround)habitats.Stream(p);
            float now=Time.unscaledTime;
            if(now>=pruneAt){stream.Evict();pruneAt=now+1;}
            if(now>=saveAt)Save();
            if(!motor.Suspended && Keyboard.current?.f5Key.wasPressedThisFrame==true){Save();Notice("탐사 위치와 월드 저장 완료");}
            matter.Advance(Time.deltaTime);
            matter.UpdateBodies(stream,p);
            var feet=store.Get(at+Vector3Int.down);
            motor.OnIce=feet.Solid&&feet.kind==Medium.Ice;
            var body=store.Get(at);
            motor.Shocked=feet.charge>0||body.charge>0;
            if(Hot(feet)||Hot(body))motor.TouchFire();
            float worldY=p.y+store.anchor.y*Step;
            var current=DepthBands.At(worldY);
            if(current!=zone){
                zone=current;
                message=zone.Name();until=now+2.6f;
                refresh=0;
            }
            float surface=Mathf.SmoothStep(0,1,Mathf.InverseLerp(2,14,worldY));
            var mist=Color.Lerp(CavernMist(worldY),new Color(.73f,.835f,.87f),surface);
            Shader.SetGlobalFloat("_EntityCave",1-surface);
            var air=mist.linear;
            Shader.SetGlobalVector("_SpellAir",new Vector4(air.r,air.g,air.b,1));
            sky.SetColor("_Horizon",mist);
            sky.SetFloat("_Daylight",surface);
            lens.backgroundColor=mist;
            var a=(Vector3)store.anchor*Step;
            var drift=new Vector4(a.x%4096,a.y,a.z%4096,a.y);
            var actor=new Vector4(p.x,p.y,p.z,surface);
            stone.SetVector("_Drift",drift);stone.SetColor("_Mist",mist);stone.SetVector("_Actor",actor);
            plants.SetVector("_Drift",drift);plants.SetColor("_Mist",mist);plants.SetVector("_Actor",actor);
            water.SetColor("_Mist",mist);water.SetVector("_Drift",drift);
            survey.Track(p,lens.transform.forward,!motor.WaitingForGround&&!motor.Suspended,stream,motor.Grounded);
            var corner=survey.VolumeOrigin;
            stone.SetVector("_SurveyOrigin",corner);plants.SetVector("_SurveyOrigin",corner);
            water.SetVector("_SurveyOrigin",corner);water.SetVector("_Actor",actor);
            stream.Sunlight(p);
            stream.Illuminate(p,flames,spray,audioBus,world);
            if(chip)matter.DrawChips(chip,stone);
            if(now<refresh)return;
            refresh=now+.22f;
            Lighting(store.map.At(at),drift,a);
            Status=motor.WaitingForGround?"주변 지형을 불러오는 중":motor.Shocked?"감전":motor.OnIce?"빙판":
                now<until?message:null;
            environmentText=statsText=null;
        }
        void OnApplicationQuit()=>Save();
        void OnApplicationPause(bool paused){if(paused)Save();}
        void OnDisable(){
            Shader.SetGlobalInt("_GlowCount",0);Shader.SetGlobalFloat("_EntityCave",0);
            Shader.SetGlobalVector("_SpellAir",Vector4.zero);
            if(Active)Save();
        }
        void OnDestroy(){
            goblins?.Clear();wolves?.Clear();grazers?.Clear();
            survey?.Dispose();
            matter?.ClearBodies();
            stream?.Dispose();
            if(sky&&RenderSettings.skybox==sky)RenderSettings.skybox=originalSky;
            if(sky)Destroy(sky);
            if(grain)Destroy(grain);
            if(stone)Destroy(stone);
            if(water)Destroy(water);
            if(plants)Destroy(plants);
        }
    }
}
