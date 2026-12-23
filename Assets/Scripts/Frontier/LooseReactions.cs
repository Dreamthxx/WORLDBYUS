using System.Collections.Generic;
using Boxsand.Environment;
using Boxsand.Magic;
using UnityEngine;
using static Boxsand.Frontier.Grid;

namespace Boxsand.Frontier
{
    internal sealed partial class WildMatter
    {
        readonly List<Vector3Int> changedCells=new();
        readonly HashSet<Vector3Int> visitedCells=new();
        readonly Queue<Vector3Int> nextCells=new();

        // A second cut operates in the body's own lattice, independent of its new pose.
        void Split(Piece part,int index)
        {
            part.Unload();pieces.RemoveAt(index);
            visitedCells.Clear();
            foreach(var start in part.cells.Keys){
                if(!visitedCells.Add(start))continue;
                var island=new Piece{origin=part.origin,position=part.position,rotation=part.rotation,spin=part.spin};
                nextCells.Enqueue(start);
                while(nextCells.Count>0){
                    var key=nextCells.Dequeue();
                    island.cells.Add(key,part.cells[key]);
                    foreach(var f in Faces)
                        if(part.cells.ContainsKey(key+f)&&visitedCells.Add(key+f))nextCells.Enqueue(key+f);
                }
                Measure(island);
                island.velocity=part.velocity+Vector3.Cross(part.spin,part.rotation*(island.center-part.center));
                pieces.Add(island);
            }
        }
        void StrikeBodies(Vector3 at,float radius,Aspect aspect)
        {
            for(int i=pieces.Count-1;i>=0;i--){
                var part=pieces[i];part.Capture();
                Vector3 delta=part.Point(part.center)-at;
                float reach=radius+part.radius;
                if(delta.sqrMagnitude>reach*reach)continue;
                changedCells.Clear();
                foreach(var pair in part.cells){
                    var d=part.Point(Offset(part,pair.Key))-at;
                    if(d.sqrMagnitude<radius*radius)changedCells.Add(pair.Key);
                }
                bool cut=false;
                foreach(var key in changedCells){
                    var v=part.cells[key];
                    var point=part.Point(Offset(part,key));
                    var d=point-at;
                    int power=Mathf.CeilToInt(250*Mathf.Sqrt(Mathf.Max(0,1-d.magnitude/radius)));
                    v.health-=(short)Mathf.Max(0,power-MatterRules.Get(v.kind).resistance);
                    if(v.health>0){part.cells[key]=v;continue;}
                    Removed++;lastBreak=db.At(point);breakTick=tick;
                    Scatter(point,v,aspect,d.normalized);
                    part.cells.Remove(key);cut=true;
                }
                var dv=(delta.normalized+Vector3.up*.45f)*Mathf.Min(6,14/Mathf.Sqrt(part.mass))*
                    Mathf.Clamp01(1-delta.magnitude/reach);
                if(cut){
                    part.Unload();
                    part.velocity+=dv;
                    Split(part,i);
                }else if(part.body)part.body.AddForceAtPosition(dv,at,ForceMode.VelocityChange);
                else part.velocity+=dv;
            }
        }
        void TouchBodies(Vector3 at,float radius,Vector3 forward,Aspect aspect)
        {
            foreach(var part in pieces){
                part.Capture();
                var delta=part.Point(part.center)-at;
                if(delta.magnitude>radius+part.radius)continue;
                if(aspect==Aspect.Wind){
                    if(part.body)part.body.AddForceAtPosition(forward.normalized*3,at,ForceMode.VelocityChange);
                    continue;
                }
                changedCells.Clear();
                foreach(var pair in part.cells)
                    if((part.Point(Offset(part,pair.Key))-at).sqrMagnitude<radius*radius)changedCells.Add(pair.Key);
                foreach(var key in changedCells){
                    var v=part.cells[key];
                    if(aspect==Aspect.Fire && !v.protectedFire && (v.flammable || MatterRules.Get(v.kind).fuel>0)){
                        v.flame=3.4f;v.heat=430;part.hot=true;
                    }else if(aspect==Aspect.Frost){v.flame=0;v.heat=-10;}
                    part.cells[key]=v;
                }
            }
        }
        void BurnBodies()
        {
            for(int i=pieces.Count-1;i>=0;i--){
                var part=pieces[i];
                if(!part.body||!part.hot)continue;
                part.Capture();changedCells.Clear();
                foreach(var pair in part.cells)if(pair.Value.flame>0)changedCells.Add(pair.Key);
                part.hot=changedCells.Count>0;
                bool cut=false;
                foreach(var key in changedCells){
                    var v=part.cells[key];
                    var point=part.Point(Offset(part,key));
                    var p=db.At(point);var water=db.Get(p);
                    if(water.Fluid&&water.kind==Medium.Water){
                        v.heat=18;v.flame=0;part.cells[key]=v;continue;
                    }
                    v.flame-=.05f;
                    if(flashes<5){
                        flashes++;SurfaceFire.Emit(flames,point,Vector3.up,.65f,.42f);
                        audio.Feed(Bed.Fire,point,.3f);
                    }
                    if(v.flame<2.5f){
                        foreach(var dir in Faces){
                            if(part.cells.TryGetValue(key+dir,out var other)&&other.flame<=0&&!other.protectedFire &&
                                (other.flammable||MatterRules.Get(other.kind).fuel>0)){
                                other.flame=3.4f;other.heat=430;part.cells[key+dir]=other;
                            }
                            Ignite(p+dir,db.Get(p+dir));
                        }
                    }
                    if(v.flame<=0 && (v.flammable||MatterRules.Get(v.kind).fuel>0)){
                        part.cells.Remove(key);cut=true;
                    }else part.cells[key]=v;
                }
                if(cut)Split(part,i);
            }
        }
    }
}
