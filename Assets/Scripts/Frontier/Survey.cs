using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using Boxsand.Magic;
using static Boxsand.Frontier.Grid;

namespace Boxsand.Frontier
{
    // Surface observations are independent of streamed chunks. No map operation samples
    // undiscovered geology. XZ is in metres, height is stored in half-metre cells.
    internal sealed class Survey : IDisposable
    {
        internal enum Land : byte { Grass, Stone, Water, Wall, Wood, Ice, Hazard, Drop }
        internal readonly struct Sample
        {
            public readonly int y;
            public readonly Land land;
            public readonly bool visited;
            public Sample(int y,Land land,bool visited){this.y=y;this.land=land;this.visited=visited;}
        }
        sealed class Tile
        {
            public readonly Dictionary<Vector3Int,Sample> cells=new();
            public bool dirty;
            public int used;
        }
        readonly Dictionary<Vector2Int,Tile> cache=new();
        readonly HashSet<Vector2Int> files=new();
        readonly List<Vector2Int> remove=new();
        readonly WorldStore db;
        readonly string folder;
        internal readonly List<Vector3Int> pins=new();
        internal readonly List<Vector3Int> trail=new();
        internal int low=0,high=40;
        bool routeDirty;
        int index,nearIndex;
        float scanAt,volumeAt;
        int scansLeft;
        int geometry=-1;
        Vector3 lastView,lastEye;
        bool lastGrounded,volumeDirty=true;
        internal int Revision {get;private set;}
        internal int ScanCount {get;private set;}
#if UNITY_EDITOR
        internal bool SweepComplete=>geometry>=0&&scansLeft==0&&!volumeDirty;
#endif
        internal int Uploads {get;private set;}
        const int Size=64;
        readonly Texture3D memory;
        readonly byte[] voxels=new byte[Size*Size*Size];
        internal Vector3Int feet;
        internal int mapY;
        internal bool showTrail=true;
        internal Survey(WorldStore store,Material stone,Material plants,Material water)
        {
            db=store;
            folder=Path.Combine(db.Folder,"Survey");
            Directory.CreateDirectory(folder);
            foreach(var path in Directory.EnumerateFiles(folder,"*_*.bin")){
                var parts=Path.GetFileNameWithoutExtension(path).Split('_');
                if(parts.Length==2 && int.TryParse(parts[0],out int x) && int.TryParse(parts[1],out int z))
                    files.Add(new Vector2Int(x,z));
            }
            LoadRoute();
            memory=new Texture3D(Size,Size,Size,TextureFormat.R8,false){name="Survey visibility",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            memory.SetPixelData(voxels,0);memory.Apply(false);
            stone.SetTexture("_Survey",memory);plants.SetTexture("_Survey",memory);water.SetTexture("_Survey",memory);
        }
        static Vector2Int Id(int x,int z)=>new(x>>5,z>>5);
        string FileFor(Vector2Int id)=>Path.Combine(folder,$"{id.x}_{id.y}.bin");
        Tile Open(Vector2Int id,bool create=false)
        {
            if(!cache.TryGetValue(id,out var page)){
                var stored=files.Contains(id);
                if(!create&&!stored)return null;
                page=new Tile();
                if(stored){
                    using var r=new BinaryReader(File.OpenRead(FileFor(id)));
                    WorldStore.Verify(r);
                    int count=r.ReadInt32();
                    for(int i=0;i<count;i++){
                        int x=(id.x<<5)+r.ReadByte(),z=(id.y<<5)+r.ReadByte(),y=r.ReadInt32();
                        byte flags=r.ReadByte();
                        page.cells[new Vector3Int(x,y>>2,z)]=new Sample(y,(Land)(flags&127),flags>=128);
                    }
                }
                cache.Add(id,page);
            }
            page.used=Time.frameCount;
            return page;
        }
        void SaveTile(Vector2Int id,Tile tile)
        {
            if(!tile.dirty)return;
            WorldStore.Atomic(FileFor(id),w=>{
                w.Write(tile.cells.Count);
                foreach(var kv in tile.cells){
                    w.Write((byte)(kv.Key.x&31));w.Write((byte)(kv.Key.z&31));w.Write(kv.Value.y);
                    w.Write((byte)((int)kv.Value.land|(kv.Value.visited?128:0)));
                }
            });
            tile.dirty=false;files.Add(id);
        }
        string RouteFile=>Path.Combine(folder,"route.bin");
        void LoadRoute()
        {
            if(!File.Exists(RouteFile))return;
            using var r=new BinaryReader(File.OpenRead(RouteFile));WorldStore.Verify(r);
            low=r.ReadInt32();high=r.ReadInt32();showTrail=r.ReadBoolean();
            void Read(List<Vector3Int> list){
                int n=r.ReadInt32();
                for(int i=0;i<n;i++)list.Add(new Vector3Int(r.ReadInt32(),r.ReadInt32(),r.ReadInt32()));
            }
            Read(pins);Read(trail);
        }
        internal void Save()
        {
            foreach(var pair in cache)SaveTile(pair.Key,pair.Value);
            if(!routeDirty)return;
            WorldStore.Atomic(RouteFile,w=>{
                w.Write(low);w.Write(high);w.Write(showTrail);
                void Write(List<Vector3Int> list){
                    w.Write(list.Count);
                    foreach(var p in list){w.Write(p.x);w.Write(p.y);w.Write(p.z);}
                }
                Write(pins);Write(trail);
            });
            routeDirty=false;
        }
        internal void ToggleTrail(){showTrail=!showTrail;routeDirty=true;Revision++;}
        internal void TogglePin(Vector3Int cell,float radius)
        {
            int nearest=-1;
            for(int i=0;i<pins.Count;i++){
                var d=pins[i]-cell;
                float distance=new Vector2(d.x,d.z).magnitude*Step;
                if(Mathf.Abs(d.y)*Step<=2 && distance<=radius){nearest=i;radius=distance;}
            }
            Revision++;
            if(nearest<0)pins.Add(cell);else pins.RemoveAt(nearest);
            routeDirty=true;
        }
        void Remember(int x,int y,int z,Land land,bool visited)
        {
            var tile=Open(Id(x,z),true);
            var key=new Vector3Int(x,y>>2,z);
            if(tile.cells.TryGetValue(key,out var old)){
                visited|=old.visited;
                if(old.y==y&&old.land==land&&old.visited==visited)return;
            }
            if(visited||old.visited)volumeDirty=true;
            Revision++;
            tile.cells[key]=new Sample(y,land,visited);
            tile.dirty=true;
            if(y*Step<low+4||y*Step>high-4){
                low=Math.Min(low,(y>>1)-5);high=Math.Max(high,(y>>1)+5);routeDirty=true;
            }
        }
        // One spatially interleaved part of the disc per tick. Only the first visible
        // surface is recorded. Looking at a wall never reveals the floor behind it.
        const int Mask=1|(1<<4);
        void Observe(Vector3 actor,Vector3 facing,int x,int z,bool grounded)
        {
            var point=new Vector3(x+.5f,actor.y,z+.5f);
            var delta=point-actor;
            if(delta.sqrMagnitude>900)return;
            if(delta.sqrMagnitude>49 && Vector3.Dot(delta,facing)<0)return;
            var eye=actor+Vector3.up*1.52f;
            bool floorHit=Physics.Raycast(point+Vector3.up*2.35f,Vector3.down,out var ground,32,Mask,QueryTriggerInteraction.Ignore);
            Vector3 target=floorHit?ground.point+Vector3.up*.14f:point;
            Vector3 ray=target-eye;
            if(ray.sqrMagnitude>900){floorHit=false;ray=point-eye;}
            bool wall=Physics.Raycast(eye,ray,out var block,ray.magnitude,Mask,QueryTriggerInteraction.Ignore);
            var hit=wall?block:ground;
            if(!wall&&!floorHit){
                // A shaft can extend beyond the probing distance. Its mouth
                // is visible, but the landing far below is still unknown.
                if(grounded&&delta.sqrMagnitude<=49){
                    var hole=db.At(point);
                    ClearAbove(hole.x>>1,feet.y-16,hole.z>>1);
                    Remember(hole.x>>1,feet.y,hole.z>>1,Land.Drop,true);
                }
                return;
            }
            if(hit.collider is not MeshCollider || hit.rigidbody)return;
            var cell=db.At(hit.point-hit.normal*.18f);
            var at=db.At(hit.point+hit.normal*.015f);
            var kind=db.Get(cell).kind;
            Land land=hit.collider.gameObject.layer==4?
                (kind==Medium.Lava||kind==Medium.Acid?Land.Hazard:Land.Water):
                kind==Medium.Wood?Land.Wood:kind==Medium.Ice?Land.Ice:
                hit.normal.y<.56f?Land.Wall:at.y*Step>=MeadowBasin.Lake && hit.normal.y>.84f?Land.Grass:Land.Stone;
            bool close=(hit.point-actor).sqrMagnitude<=49;
            if(!wall)ClearAbove(at.x>>1,at.y,at.z>>1);
            Remember(at.x>>1,at.y,at.z>>1,land,close);
            if(grounded&&!wall && actor.y-hit.point.y>7)
                Remember(at.x>>1,feet.y,at.z>>1,Land.Drop,false);
        }
        // Only discard stale observations in the verified open interval. Keep
        // upper bridges and any caves below the surface in separate height bins.
        void ClearAbove(int x,int y,int z)
        {
            var page=Open(Id(x,z));
            if(page==null)return;
            for(int j=(y>>2)+1;j<=((feet.y+4)>>2);j++){
                var key=new Vector3Int(x,j,z);
                if(page.cells.TryGetValue(key,out var old)&&old.y<=feet.y+4 &&
                    !(old.land==Land.Drop&&old.y==feet.y&&feet.y-y>14))
                {
                    if(old.visited)volumeDirty=true;
                    Revision++;
                    page.dirty|=page.cells.Remove(key);
                }
            }
        }
        internal void Track(Vector3 actor,Vector3 facing,bool ready,CavernStream stream,bool grounded)
        {
            feet=db.At(actor);
            var now=Time.unscaledTime;
            if(!ready)return;
            // Complete a full interleaved sweep after motion or a collider change.
            // A slow rescan still catches changes to non-terrain occluders.
            if(geometry!=stream.Revision||grounded!=lastGrounded||
               (actor-lastEye).sqrMagnitude>.0025f||(facing-lastView).sqrMagnitude>.0003f){
                geometry=stream.Revision;lastGrounded=grounded;lastEye=actor;lastView=facing;
                scansLeft=19; // 200 samples per scan cover all 3721 columns.
                scanAt=Mathf.Min(scanAt,now+.032f);
            }
            if(now<scanAt)return;
            scanAt=now+(scansLeft>0?.032f:.35f);
            ScanCount++;
            if(trail.Count==0 || (trail[^1]-feet).sqrMagnitude>=16){
                trail.Add(feet);routeDirty=true;
                if(trail.Count>16384)trail.RemoveRange(0,1024);
            }
            int y=Mathf.RoundToInt(feet.y*Step);
            if(Math.Abs(mapY-y)>=2||DepthBands.At(mapY)!=DepthBands.At(y))mapY=y;
            if(y<low+3||y>high-3){low=Math.Min(low,y-5);high=Math.Max(high,y+5);routeDirty=true;}
            if(!stream.SurveyReady(actor))return;
            if(scansLeft>0)scansLeft--;
            int X=Mathf.FloorToInt(actor.x),Z=Mathf.FloorToInt(actor.z);
            for(int j=0;j<58;j++){
                nearIndex=(nearIndex+37)%225;
                Observe(actor,facing,X+nearIndex%15-7,Z+nearIndex/15-7,grounded);
            }
            for(int j=0;j<200;j++){
                index=(index+157)%3721;
                int dx=index%61-30,dz=index/61-30;
                if(Math.Abs(dx)>7||Math.Abs(dz)>7)Observe(actor,facing,X+dx,Z+dz,grounded);
            }
            if(now<volumeAt)return;
            volumeAt=now+.32f;
            UpdateVolume();
            remove.Clear();
            foreach(var kv in cache)if(Time.frameCount-kv.Value.used>180)remove.Add(kv.Key);
            foreach(var id in remove){SaveTile(id,cache[id]);cache.Remove(id);}
        }
        Vector3Int corner;
        internal Vector4 VolumeOrigin {
            get {
                var local=(Vector3)(corner*4-db.anchor)*Step;
                return new Vector4(local.x,local.y,local.z,1f/(Size*2));
            }
        }
        // One stamp per occupied 2 m cell. Extend surface visits up to the
        // canopy, but keep the shorter underground band for stacked galleries.
        readonly byte[] marked=new byte[Size*Size*Size];
        void UpdateVolume()
        {
            var origin=new Vector3Int((feet.x>>2)-Size/2,(feet.y>>2)-Size/2,(feet.z>>2)-Size/2);
            if(!volumeDirty&&origin==corner)return;
            volumeDirty=false;corner=origin;Uploads++;
            Array.Clear(voxels,0,voxels.Length);
            Array.Clear(marked,0,marked.Length);
            int x0=corner.x*2,z0=corner.z*2;
            for(int tx=x0>>5;tx<=((x0+2*Size-1)>>5);tx++)for(int tz=z0>>5;tz<=((z0+2*Size-1)>>5);tz++){
                var tile=Open(new Vector2Int(tx,tz));
                if(tile==null)continue;
                foreach(var kv in tile.cells){
                    var sample=kv.Value;
                    if(!sample.visited||sample.land==Land.Drop)continue;
                    int x=(kv.Key.x>>1)-corner.x,y=kv.Key.y-corner.y,z=(kv.Key.z>>1)-corner.z;
                    if(x<2||z<2||x>=Size-2||z>=Size-2||y<1||y>=Size-1)continue;
                    int k=x+Size*(y+Size*z);
                    if(marked[k]!=0)continue;
                    marked[k]=1;
                    int top=sample.y>=12*Units?5:2;
                    for(int j=-1;j<=top&&y+j<Size-1;j++){
                        int vertical=j<0?60:j==top?72:j==top-1?24:0;
                        for(int h=-2;h<=2;h++)for(int i=-2;i<=2;i++){
                            int value=255-vertical-34*(i*i+h*h);
                            int a=k+i+Size*(j+h*Size);
                            if(voxels[a]<value)voxels[a]=(byte)value;
                        }
                    }
                }
            }
            memory.SetPixelData(voxels,0);memory.Apply(false);
        }
        internal void Visit(int left,int right,int bottom,int top,Action<Vector3Int,Sample> draw)
        {
            for(int x=left>>5;x<=right>>5;x++)for(int z=bottom>>5;z<=top>>5;z++){
                var tile=Open(new Vector2Int(x,z));
                if(tile==null)continue;
                foreach(var e in tile.cells){
                    var p=e.Key;
                    if(p.x>=left&&p.x<=right&&p.z>=bottom&&p.z<=top)draw(p,e.Value);
                }
            }
        }
        public void Dispose(){UnityEngine.Object.Destroy(memory);}
    }
}
