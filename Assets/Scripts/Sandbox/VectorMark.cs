using System;
using System.Collections.Generic;
using UnityEngine;

namespace Boxsand
{
    // Data-only drawing instructions. Coordinates stay inside a 40-unit square.
    internal sealed class VectorMark
    {
        internal struct Layer {
            internal string paint;
            internal bool mirror;
            internal Vector2[] points;
        }
        internal readonly List<Layer> layers=new();
        internal static VectorMark Read(string lua){
            const string prefix="-- glyph:";
            int offset=lua.IndexOf(prefix,StringComparison.Ordinal);
            if(offset<0||offset>0&&lua[offset-1]!='\n')return null;
            offset+=prefix.Length;
            int end=lua.IndexOf('\n',offset);
            int count=(end<0?lua.Length:end)-offset;
            if(count is <8 or >480)return null;
            var drawing=new VectorMark();
            var min=Vector2.one*40;var max=Vector2.zero;
            int budget=96;
            foreach(var raw in lua.Substring(offset,count).Split('/')){
                var tokens=raw.Trim().Split(' ',StringSplitOptions.RemoveEmptyEntries);
                if(tokens.Length<2||drawing.layers.Count>=12)return null;
                string paint=tokens[0].TrimEnd('*');
                if(paint is not ("body" or "light" or "dark" or "edge" or "gold" or "stone" or "metal" or "glow"))return null;
                bool mirror=tokens[0].EndsWith("*",StringComparison.Ordinal);
                var path=new List<Vector2>();
                bool curve=false;
                Vector2 control=default;
                for(int i=1;i<tokens.Length;i++){
                    var token=tokens[i];
                    bool q=token.StartsWith("Q",StringComparison.Ordinal);
                    if(q&&(curve||path.Count==0))return null;
                    var pair=(q?token.Substring(1):token).Split(',');
                    if(--budget<0||pair.Length!=2||!int.TryParse(pair[0],out int x)||!int.TryParse(pair[1],out int y)||
                        x<1||x>39||y<1||y>39)return null;
                    var to=new Vector2(x,y);
                    if(q){control=to;curve=true;continue;}
                    if(curve){
                        var from=path[^1];
                        for(int n=1;n<8;n++){
                            float t=n/8f;
                            path.Add(Vector2.Lerp(Vector2.Lerp(from,control,t),Vector2.Lerp(control,to,t),t));
                        }
                        curve=false;
                    }
                    if(path.Count==0||path[^1]!=to)path.Add(to);
                    min=Vector2.Min(min,to);max=Vector2.Max(max,to);
                    if(mirror){min.x=Mathf.Min(min.x,40-x);max.x=Mathf.Max(max.x,40-x);}
                }
                if(curve||path.Count<3)return null;
                float area=0;
                for(int i=0;i<path.Count;i++){
                    var a=path[i];var b=path[(i+1)%path.Count];area+=a.x*b.y-b.x*a.y;
                }
                if(Mathf.Abs(area)<2)return null;
                drawing.layers.Add(new Layer{paint=paint,mirror=mirror,points=path.ToArray()});
            }
            return max.x-min.x>=14&&max.y-min.y>=14?drawing:null;
        }
    }
}
