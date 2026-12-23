using System;
using System.Collections.Generic;
using System.Threading;
using Boxsand.Magic;
using UnityEngine;
using static Boxsand.Frontier.Grid;
using static System.Math;

namespace Boxsand.Frontier
{
    internal enum SiteKind { Camp, Lodge, Mine, Bridge, Quarry, Forge, Well, TimberYard, Fishery, Shelter, Nursery, Hoist, Boiler }
    internal enum Part { Plank, Ramp, Seat, Wall, Post, Beam, Roof, Stone, Rail, Fence, Lantern, Torch, Fire, Crate, Cart, Iron, Forge,
        Drum, Log, Sawbuck, Stump, Masonry, Windlass, Net, Basket, Canvas, Curtain, Bedding, Bed, Pulley,
        Rope, Pipe, Vessel, Cap, Gauge }

    // Plans are immutable after publication. Physics and mesh jobs independently
    // query the same half-metre cells, including across seams and after eviction.
    internal sealed class Outposts
    {
        const int Span=128; // cells
        readonly Outpost[] cache=new Outpost[256];
        readonly Geology map;
        internal Outposts(Geology map)=>this.map=map;
        internal Outpost At(Vector3Int cell,int level)
        {
            int x=cell.x>>7,z=cell.z>>7;
            var id=new Vector3Int(x,level,z);
            int index=(x&7)+8*(z&7)+64*(level&3);
            var plan=Volatile.Read(ref cache[index]);
            if(plan!=null&&plan.id==id)return plan;
            plan=new Outpost(map,id,Span);
            Volatile.Write(ref cache[index],plan);
            return plan;
        }
    }

    internal sealed class Outpost
    {
        internal readonly Vector3Int id;
        internal readonly Dictionary<Vector3Int,Part> blocks=new();
        internal readonly Vector3Int right,forward;
        internal readonly SiteKind kind;
        internal readonly Vector3Int origin;
        internal static Medium Material(Part part)=>part switch{
            Part.Stone or Part.Fire or Part.Forge or Part.Ramp or Part.Masonry=>Medium.Rock,
            Part.Lantern or Part.Iron or Part.Cart or Part.Pipe or Part.Vessel or Part.Cap or Part.Gauge=>Medium.Metal,
            _=>Medium.Wood
        };
        internal static bool HasWick(Part part)=>part is Part.Fire or Part.Forge or Part.Torch or Part.Lantern;
        internal static Voxel Cell(Part part)
        {
            var value=Voxel.Stone(Material(part));
            if(HasWick(part)){
                value.construction|=2;
                value.flame=1;
                value.heat=(short)(part==Part.Lantern?245:part==Part.Forge?760:480);
            }
            return value;
        }
        internal bool UnderFootprint(Vector3 at)
        {
            if(blocks.Count==0)return false;
            var delta=at-Center(origin);
            if(Abs(delta.y)>5)return false;
            float x=Abs(Vector3.Dot(delta,right)),z=Vector3.Dot(delta,forward);
            if(kind==SiteKind.Bridge)return x<1.6f&&Abs(z)<9.5f;
            return x<(kind==SiteKind.Camp?2:3.6f)&&Abs(z)<4.4f||x<1.3f&&z<0&&z>-7;
        }
        internal Outpost(Geology map,Vector3Int id,int span)
        {
            this.id=id;
            int level=id.y,key=unchecked(map.Seed+level*719+1701);
            float Pick(int salt)=>Geology.Hash(id.x,id.z,unchecked(key+salt));
            float density=map.settlements?.28f:.52f;
            if(level==0&&map.climate){
                var area=map.SurfaceField(map.Landscape(id.x*span+64,id.z*span+64));
                density=Clamp(-.47f+area.soil*.87f-area.rock*.39f,-.75f,.32f);
            }
            if(Pick(0)>density)return;
            var zone=DepthBands.OfLevel(level);
            float choice=Pick(1);
            kind=zone switch{
                DepthZone.Surface=>choice<-.22f?SiteKind.Lodge:SiteKind.Camp,
                DepthZone.Cave=>choice<.39f?SiteKind.Mine:SiteKind.Camp,
                DepthZone.Underworld=>choice<.35f?SiteKind.Lodge:SiteKind.Camp,
                DepthZone.Crystal=>choice<.65f?SiteKind.Quarry:SiteKind.Mine,
                _=>choice<.55f?SiteKind.Forge:SiteKind.Quarry
            };
            bool varied=map.settlements&&Pick(101)>0;
            if(varied)kind=zone switch{
                DepthZone.Surface=>choice<-.38f?SiteKind.Well:choice<.34f?SiteKind.TimberYard:SiteKind.Shelter,
                DepthZone.Cave=>choice<.05f?SiteKind.Shelter:SiteKind.Hoist,
                DepthZone.Underworld=>choice<.47f?SiteKind.Nursery:SiteKind.Shelter,
                DepthZone.Crystal=>SiteKind.Hoist,
                _=>SiteKind.Boiler
            };
            forward=Pick(2)<0?Vector3Int.forward:Vector3Int.right;
            if(Pick(3)<0)forward=-forward;
            right=new Vector3Int(forward.z,0,-forward.x);
            // Use a dry shelf. Reject faults, overhangs, spawn areas and trees
            // instead of replacing existing terrain or draining a lake.
            bool Ground(int x,int z,out float y,out bool wet)
            {
                var column=map.Landscape(x,z);
                var s=map.Layer(column,level);
                y=s.floor;
                wet=level==0?y<MeadowBasin.Lake&&s.meadow.weight>.99f:s.pond>y;
                if(level==0){
                    if(y>(map.climate?44:27)||s.meadow.weight<.99f||s.meadow.rift<2||s.meadow.arch<1.5f||s.meadow.trunkRadius>0)return false;
                    if(x>-62&&x<62&&z>-44&&z<78)return false;
                }else if(s.wall<4||s.spire<3||s.below<2||s.above<2||s.roof-y<7||y<DepthBands.Centre(level)-18)return false;
                return Geology.Sample(column,s,y+2,out _)<0 && Geology.Sample(column,s,y-.4f,out _)>0;
            }
            for(int attempt=0;attempt<16;attempt++){
                int cx=id.x*span+span/2+(int)(Pick(10+attempt*2)*46);
                int cz=id.z*span+span/2+(int)(Pick(11+attempt*2)*46);
                if(!Ground(cx,cz,out float mid,out bool pool))continue;
                var centre=new Vector3Int(cx,0,cz);
                if(map.subsurface&&level>0&&!pool){
                    var ground=map.Layer(map.Landscape(cx,cz),level).cave;
                    // A damp ledge for growing mushrooms; a dry, hot seam for a furnace.
                    if(kind==SiteKind.Nursery&&(ground.moisture<.43f||ground.heat>.6f))continue;
                    if(kind is SiteKind.Forge or SiteKind.Boiler && ground.heat<.48f)continue;
                    if(kind==SiteKind.Quarry&&ground.hardness<.38f)continue;
                    if(kind is SiteKind.Lodge or SiteKind.Camp or SiteKind.Shelter && ground.heat>.73f)continue;
                }
                if(pool){
                    if(zone==DepthZone.Volcanic)continue;
                    float water=level==0?MeadowBasin.Lake:DepthBands.Centre(level)-12;
                    bool spanFound=false;
                    for(int turn=0;turn<2&&!spanFound;turn++){
                        if(turn==1){var old=right;right=forward;forward=-old;}
                        bool clear=true;
                        for(int i=-12;i<=12&&clear;i+=2)for(int j=-2;j<=2;j+=2){
                            var q=centre+forward*i+right*j;
                            if(!Ground(q.x,q.z,out float h,out bool submerged)||h>water+1.1f||
                                (Abs(i)==12&&(submerged||h<water-.1f))){clear=false;break;}
                        }
                        spanFound=clear;
                    }
                    if(!spanFound)continue;
                    origin=centre+Vector3Int.up*(int)Ceiling((water+1)*Units);
                    kind=SiteKind.Bridge;
                    break;
                }
                if(level==0&&mid<14)continue;
                int reach=kind==SiteKind.Camp?4:6;
                float lo=mid,hi=mid;
                bool valid=true;
                for(int z=-reach;z<=reach&&valid;z+=reach)for(int x=-reach;x<=reach;x+=reach){
                    if(!Ground(cx+x,cz+z,out float y,out bool wet)||wet){valid=false;break;}
                    lo=Min(lo,y);hi=Max(hi,y);
                }
                if(!valid||hi-lo>(kind==SiteKind.Camp?.84f:varied?1.04f:1.6f))continue;
                if(level==0){
                    if(map.climate){
                        // Check neighbouring tree owners as well, especially along seams.
                        var a=map.At(centre-new Vector3Int(10,0,10));
                        var b=map.At(centre+new Vector3Int(10,0,10));
                        for(int i=a.x;i<=b.x;i++)for(int j=a.z;j<=b.z;j++)
                            foreach(var t in map.Region(i,j).grove)
                                if(Abs(t.tree.x-(cx+.5f)*Step)<4.1f&&Abs(t.tree.z-(cz+.5f)*Step)<4.1f)valid=false;
                    }else foreach(var tree in map.At(centre).grove)
                        if(Abs(tree.tree.x-cx*Step)<4.6f&&Abs(tree.tree.z-cz*Step)<4.6f){valid=false;break;}
                    if(!valid)continue;
                }
                if(varied&&level==0){
                    // Drying nets face the nearest accessible stretch of shoreline.
                    foreach(var dir in new[]{forward,right,-forward,-right}){
                        var bank=centre+dir*14;
                        if(!Ground(bank.x,bank.z,out _,out bool wet)||!wet)continue;
                        forward=-dir;right=new Vector3Int(forward.z,0,-forward.x);
                        kind=SiteKind.Fishery;break;
                    }
                    bool forest=map.climate?map.SurfaceField(map.Landscape(cx,cz)).woodland>.39f:
                        map.At(centre).habitat==Valley.Habitat.Woodland;
                    if(kind!=SiteKind.Fishery&&forest&&choice<.65f)
                        kind=SiteKind.TimberYard;
                }
                origin=centre+Vector3Int.up*(int)Ceiling(hi*Units);
                break;
            }
            if(origin==default)return;
            Vector3Int CellAt(int u,int h,int v)=>origin+u*right+v*forward+h*Vector3Int.up;
            void Put(int u,int h,int v,Part part)
            {
                var p=CellAt(u,h,v);
                if((p.x>>7)!=id.x||(p.z>>7)!=id.z||Geology.Level((p.y+.5f)*Step)!=level)return;
                var terrain=map.Terrain(p);
                if(!terrain.Solid&&!terrain.Fluid)blocks[p]=part;
            }
            void Foot(int x,int z,int top=0,Part part=Part.Post)
            {
                for(int y=top;y>=-6;y--){
                    var p=CellAt(x,y,z);
                    var terrain=map.Terrain(p);
                    if(terrain.Solid||terrain.Fluid)break;
                    Put(x,y,z,part);
                }
            }
            void Deck(int halfX,int halfZ)
            {
                for(int z=-halfZ;z<=halfZ;z++)for(int x=-halfX;x<=halfX;x++)Put(x,0,z,Part.Plank);
                foreach(int x in new[]{-halfX,halfX})foreach(int z in new[]{-halfZ,halfZ})Foot(x,z,-1);
            }
            // Half a metre per cell, with a 1:2 slope for the character controller.
            void Approach(int end,int count=8)
            {
                for(int x=-1;x<=1;x++)for(int i=0;i<count;i++){
                    int z=end+Sign(end)*(i+1),y=-(i/2);
                    var baseCell=map.Terrain(CellAt(x,y,z));
                    if(baseCell.Solid||baseCell.Fluid)break;
                    Put(x,y,z,Part.Ramp);
                    Foot(x,z,y-1,Part.Stone);
                }
            }
            void Arch(int z,bool broken)
            {
                foreach(int x in new[]{-4,4}){
                    int top=broken&&x==4?2:6;
                    Foot(x,z,top);
                }
                for(int x=-5;x<=(broken?-2:5);x++)Put(x,7,z,Part.Beam);
            }
            int FirstAir(int x,int z){
                int y=1;
                while(y>-5&&!map.Terrain(CellAt(x,y-1,z)).Solid)y--;
                return y;
            }
            void Place(int x,int z,Part part)=>Put(x,FirstAir(x,z),z,part);
            void Beacon(int x,int z){
                int top=FirstAir(x,z)+2;
                Foot(x,z,top);
                Put(x,top+1,z,Part.Torch);
            }
            if(kind==SiteKind.Well){
                // A stone-lined cistern with a hand-cranked rope drum.
                for(int x=-2;x<=2;x++)for(int z=-2;z<=2;z++){
                    int d=x*x+z*z;
                    if(d>=3&&d<=6)Foot(x,z,0,Part.Masonry);
                }
                foreach(int x in new[]{-2,2})for(int y=1;y<=4;y++)Put(x,y,0,Part.Post);
                for(int x=-1;x<=1;x++)Put(x,3,0,Part.Windlass);
                Put(0,2,0,Part.Rope);
                Put(0,1,0,Part.Basket);
                Place(3,-2,Part.Drum);
                Place(4,-1,Part.Basket);
            }else if(kind==SiteKind.TimberYard){
                int floor=-5;
                for(int z=1;z<=3;z++)for(int x=-4;x<=3;x++)floor=Max(floor,FirstAir(x,z));
                for(int z=1;z<=3;z++)for(int x=-4;x<=3;x++){
                    if(Abs(x)==3)Foot(x,z,floor-1);
                    for(int y=0;y<=(z==2?2:1);y++)
                        if(x<3||y==0)Put(x,floor+y,z,Part.Log);
                }
                foreach(int x in new[]{-3,1}){Foot(x,-2,-1);Put(x,0,-2,Part.Sawbuck);}
                for(int x=-4;x<=2;x++)Put(x,1,-2,Part.Log);
                Place(4,-3,Part.Stump);Place(-5,0,Part.Drum);
            }else if(kind==SiteKind.Fishery){
                foreach(int x in new[]{-4,4})Foot(x,1,5);
                for(int x=-3;x<=3;x++)for(int y=1;y<=4;y++)Put(x,y,1,Part.Net);
                Place(-3,-2,Part.Drum);
                Place(-2,-3,Part.Basket);Place(3,-1,Part.Basket);
                Beacon(5,-3);
            }else if(kind==SiteKind.Shelter){
                // A ribbed canvas canopy. Leave a walkable central aisle.
                for(int z=0;z<=5;z++){
                    for(int x=-3;x<=3;x++){
                        int h=Abs(x) switch{3=>2,2=>4,_=>5};
                        if(Abs(x)==3)Foot(x,z,h,Part.Canvas);
                        else {
                            Put(x,h,z,Part.Canvas);
                            if(Abs(x)==2)Put(x,3,z,Part.Canvas);
                        }
                    }
                }
                for(int x=-2;x<=2;x++)Foot(x,5,Abs(x)==2?2:4,Part.Curtain);
                for(int z=1;z<=4;z++)Place(-1,z,Part.Bedding);
                Place(3,-1,Part.Drum);Place(4,-2,Part.Crate);
                Place(0,-4,Part.Fire);
            }else if(kind==SiteKind.Nursery){
                foreach(int x in new[]{-3,3}){
                    for(int z=-3;z<=3;z++){
                        Put(x,0,z,Part.Bed);
                        if(Abs(z)==3||z==0)Foot(x,z,-1);
                    }
                    Foot(x,4,3);
                }
                for(int x=-2;x<=2;x++)Put(x,3,4,Part.Beam);
                Place(0,4,Part.Drum);Place(2,-4,Part.Basket);
            }else if(kind==SiteKind.Hoist){
                for(int x=-4;x<=-2;x++)for(int z=-1;z<=1;z++)Foot(x,z,0,Part.Stone);
                for(int h=1;h<=8;h++)Put(-3,h,0,Part.Post);
                for(int x=-5;x<=4;x++)Put(x,9,0,Part.Beam);
                Put(4,8,0,Part.Pulley);
                for(int h=4;h<=7;h++)Put(4,h,0,Part.Rope);
                Put(4,3,0,Part.Basket);
                Put(-3,3,-1,Part.Windlass);
                Place(-1,-3,Part.Crate);Place(-1,-4,Part.Basket);
                Beacon(-5,-3);
            }else if(kind==SiteKind.Boiler){
                for(int x=-1;x<=1;x++)for(int z=-1;z<=1;z++)Foot(x,z,0,Part.Stone);
                Put(0,1,0,Part.Forge);
                foreach(int x in new[]{-1,1})Put(x,1,0,Part.Iron);
                for(int h=2;h<=5;h++)for(int x=-1;x<=1;x++)for(int z=-1;z<=1;z++)
                    Put(x,h,z,h==5?Part.Cap:Part.Vessel);
                Put(0,4,-2,Part.Gauge);
                for(int h=6;h<=8;h++)Put(0,h,0,Part.Pipe);
                for(int x=2;x<=5;x++)Put(x,3,0,Part.Pipe);
                Foot(5,0,2,Part.Pipe);Place(-4,-1,Part.Drum);Place(-3,-2,Part.Crate);
            }else if(kind==SiteKind.Bridge){
                Deck(2,12);Approach(-12,6);Approach(12,6);
                foreach(int x in new[]{-2,2}){
                    for(int z=-11;z<=11;z++){
                        if((z+11)%11==0)Put(x,1,z,Part.Post);
                        Put(x,2,z,Part.Fence);
                    }
                    Put(x,3,x<0?-11:11,Part.Lantern);
                }
            }else if(kind==SiteKind.Lodge){
                Deck(5,5);Approach(-5);
                for(int x=-4;x<=4;x++)for(int y=1;y<=6;y++){
                    if(Abs(x)>1||y>4)Put(x,y,-3,Abs(x)==4?Part.Post:Part.Wall);
                    Put(x,y,4,Abs(x)==4?Part.Post:Part.Wall);
                }
                foreach(int x in new[]{-4,4})for(int z=-2;z<=3;z++)for(int y=1;y<=6;y++){
                    if(y>=3&&y<=4&&z>=0&&z<=1)continue;
                    Put(x,y,z,Part.Wall);
                }
                for(int x=-5;x<=5;x++){
                    int h=10-(Abs(x)+1)/2;
                    for(int z=-5;z<=5;z++){
                        if(Pick(48)>.3f&&x>1&&z>1)continue;
                        Put(x,h,z,Part.Roof);
                        if(Abs(x)<5&&(z==-3||z==4))for(int y=7;y<h;y++)Put(x,y,z,Part.Wall);
                        if(Abs(x)%2==1&&z!=-3&&z!=4)Put(x,h-1,z,Part.Beam);
                    }
                }
                foreach(int x in new[]{-4,4})for(int h=1;h<=6;h++)Put(x,h,-5,Part.Post);
                for(int x=-4;x<=4;x++)Put(x,7,-5,Part.Beam);
                Put(-3,5,-4,Part.Lantern);Put(-3,5,-3,Part.Post);
                Put(3,1,-4,Part.Crate);Put(-3,1,3,Part.Crate);
                for(int h=1;h<=11;h++)Put(3,h,3,Part.Stone);
            }else if(kind==SiteKind.Mine||kind==SiteKind.Quarry){
                bool mine=kind==SiteKind.Mine;
                Arch(4,false);Arch(-3,!mine);
                for(int z=-7;z<=7;z++){
                    if(mine||z<2){
                        for(int x=-2;x<=2;x++)Put(x,0,z,Part.Rail);
                        if(z%3==0||Abs(z)==7){Foot(-1,z,-1);Foot(1,z,-1);}
                    }
                    if(mine&&z>=-3&&z<=4)foreach(int x in new[]{-4,4})Put(x,7,z,Part.Beam);
                }
                for(int x=-1;x<=1;x++)for(int z=0;z<=2;z++)Put(x,1,z,Part.Cart);
                Put(-3,4,4,Part.Lantern);
                Foot(5,-4,0,Part.Stone);Put(5,1,-4,Part.Crate);
                Foot(4,5,0,Part.Stone);Put(4,1,5,Part.Crate);
                if(!mine){
                    for(int x=-5;x<=5;x++)for(int z=4;z<=6;z++)Put(x,5,z,Part.Plank);
                    Foot(-3,-4,2);Put(-3,3,-4,Part.Torch);
                }
            }else if(kind==SiteKind.Forge){
                Deck(5,4);Approach(-4);
                for(int y=1;y<=8;y++){
                    int r=y<5?2:1;
                    for(int x=-r;x<=r;x++)for(int z=-r;z<=r;z++){
                        if(Abs(x)!=r&&Abs(z)!=r&&(y!=4||(x==0&&z==0)))continue;
                        if(Abs(x)<=1&&z==-2&&y<=2)continue;
                        Put(x,y,z+1,y==4||y==7?Part.Iron:Part.Stone);
                    }
                }
                Put(0,1,0,Part.Forge);
                if(map.settlements){
                    for(int x=-2;x<=2;x++)for(int z=-1;z<=3;z++)Put(x,0,z,Part.Stone);
                }
                for(int z=-3;z<=3;z++)Foot(-5,z,2+(z&1),Part.Stone);
                Foot(4,-3,2,Part.Iron);Put(4,3,-3,Part.Torch);
            }else{
                Put(0,FirstAir(0,0),0,Part.Fire);
                foreach(int x in new[]{-3,3}){
                    int top=-5;
                    for(int z=-1;z<=2;z++)top=Max(top,FirstAir(x,z));
                    for(int z=-1;z<=2;z++){
                        Put(x,top,z,Part.Seat);
                        if(z==-1||z==2)Foot(x,z,top-1);
                    }
                }
                Put(-3,FirstAir(-3,3),3,Part.Crate);
                Beacon(3,3);
            }
        }
    }
}
