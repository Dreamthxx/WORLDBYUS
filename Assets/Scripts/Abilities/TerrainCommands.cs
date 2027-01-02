using MoonSharp.Interpreter;
using UnityEngine;

namespace Boxsand.Magic
{
    // Work in the current scene frame. All grids have a zero-aligned cell boundary.
    // The world store applies its integer origin only when reading or writing.
    internal interface ITerrainCells
    {
        float Pitch {get;}
        float Datum {get;}
        (Medium? material,bool solid,bool unsafeCell) ReadCell(Vector3 center);
        bool WriteCell(Vector3 center,Medium? fill);
    }

    internal static class TerrainQueries
    {
        internal static float? Column(this ITerrainCells grid,Vector3 top,float bottom,out Medium material)
        {
            material=default;
            if(grid==null)return null;
            float step=grid.Pitch;
            int start=Mathf.FloorToInt(top.y/step);
            top.y=(start+.5f)*step;
            if(grid.ReadCell(top).solid)return null;
            for(int i=start-1;i*step+step>=bottom;i--){
                top.y=(i+.5f)*step;
                var cell=grid.ReadCell(top);
                if(!cell.solid)continue;
                material=cell.material.Value;
                return (i+1)*step;
            }
            return null;
        }
        internal static bool Empty(this ITerrainCells grid,Vector3 feet,Vector3 size)
        {
            if(grid==null)return false;
            float step=grid.Pitch;
            var half=new Vector3(size.x,0,size.z)*.5f;
            var lo=Vector3Int.FloorToInt((feet-half)/step);
            var hi=Vector3Int.CeilToInt((feet+half+Vector3.up*size.y)/step);
            for(int x=lo.x;x<hi.x;x++)for(int z=lo.z;z<hi.z;z++)for(int y=lo.y;y<hi.y;y++){
                var cell=grid.ReadCell(new Vector3(x+.5f,y+.5f,z+.5f)*step);
                if(cell.solid||cell.unsafeCell)return false;
            }
            return true;
        }
        internal static int Sculpt(this ITerrainCells grid,in AbilityCommand c,Vector3 feet)
        {
            if(grid==null)return 0;
            float step=grid.Pitch;
            var origin=Vector3Int.FloorToInt(c.at/step);
            int reach=Mathf.FloorToInt(c.radius/step),changed=0;
            bool dig=c.shape=="Air";
            for(int x=-reach;x<=reach;x++)for(int z=-reach;z<=reach;z++)for(int y=-reach;y<=reach;y++){
                if((x*x+y*y+z*z)*step*step>c.radius*c.radius+.00001f)continue;
                var p=((Vector3)(origin+new Vector3Int(x,y,z))+Vector3.one*.5f)*step;
                var cell=grid.ReadCell(p);
                if(dig!=cell.solid)continue;
                if(!dig){
                    if(cell.unsafeCell)continue;
                    var d=p-feet;
                    if(Mathf.Abs(d.x)<.5f+step*.5f&&Mathf.Abs(d.z)<.5f+step*.5f&&
                        d.y>-.5f*step&&d.y<2+.5f*step)continue;
                }
                if(grid.WriteCell(p,dig?null:c.medium))changed++;
            }
            return changed;
        }
    }

    internal sealed partial class LuaCast
    {
        int terrainReads;
        internal bool CheckedTerrain=>terrainReads>0;
        Vector3 TerrainPoint(Vector3 point)
        {
            var d=point-world.Player;
            if(d.x*d.x+d.z*d.z>52*52||Mathf.Abs(d.y)>2048)
                throw Fault("지형 조회와 이동은 수평 52m, 수직 2048m 이내입니다.");
            return point;
        }
        void TerrainRead()
        {
            QueryTarget();
            if(++terrainReads>48||(work+=9)>100)throw Fault("지형 정밀 조회 한도 · 틱당 연산 100, 시전당 조회 48회");
        }
        void RegisterTerrain()
        {
            Bind("datum",a=>N((world.Ground?.Datum??0)-offset.y));
            Bind("column",a=>{
                TerrainRead();
                var top=TerrainPoint(new Vector3(Num(a,0),Num(a,2),Num(a,1))+offset);
                float bottom=Num(a,3)+offset.y;
                if(top.y<=bottom||top.y-bottom>96)throw Fault("위에서 아래로 최대 96m까지 조회하세요.");
                TerrainPoint(new Vector3(top.x,bottom,top.z));
                var y=world.Ground.Column(top,bottom,out var kind);
                return y.HasValue?DynValue.NewTuple(N(y.Value-offset.y),DynValue.NewString(kind.ToString())):DynValue.Nil;
            });
            Bind("space_free",a=>{
                TerrainRead();
                var at=TerrainPoint(Vec(a,0)+offset);
                var size=new Vector3(Num(a,3,.1f,2),Num(a,4,.1f,4),Num(a,5,.1f,2));
                return DynValue.NewBoolean(world.Ground.Empty(at,size));
            });
            Bind("sculpt",a=>{
                var fill=a.Count==5?a[4].String:null;
                if(fill is not ("Air" or "Rock" or "Wood"))throw Fault("재질은 Air, Rock, Wood 중 하나입니다.");
                return Submit(new AbilityCommand{op=Op.Sculpt,at=Point(a),radius=Num(a,3,0,1.5f),
                    shape=fill,medium=fill=="Wood"?Medium.Wood:Medium.Rock});
            });
        }
    }
}
