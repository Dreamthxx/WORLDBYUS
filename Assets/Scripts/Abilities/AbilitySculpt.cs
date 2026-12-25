using UnityEngine;
using MoonSharp.Interpreter;

namespace Boxsand.Magic
{
    internal sealed partial class ConstructMesh
    {
        // Same ring orientation and elliptical sections as GoblinRig.Sculpt.
        // Share the vertices between rows to shade rounded volumes continuously.
        internal void Section(Vector3 center,Quaternion rotation,float rx,float rz,int sides,
            Color color,bool bottom,bool top,float bevel=0){
            int first=vertices.Count;
            for(int i=0;i<sides;i++){
                Vector3 pt;
                if(bevel>0){
                    int corner=i/2;
                    float x=corner<2?1:-1,z=corner==0||corner==3?1:-1;
                    bool alongX=i%4==0||i%4==3;
                    pt=new Vector3(x*(rx-(alongX?bevel:0)),0,z*(rz-(alongX?0:bevel)));
                }else{
                    float a=i*2*Mathf.PI/sides;
                    pt=new Vector3(rx*Mathf.Sin(a),0,rz*Mathf.Cos(a));
                }
                vertices.Add(center+rotation*pt);colors.Add(color);
            }
            void Tri(int a,int b,int c){
                indices.Add(a);indices.Add(b);indices.Add(c);
            }
            if(!bottom)for(int i=0;i<sides;i++){
                int a=first+i,b=first+(i+1)%sides;
                Tri(a-sides,b-sides,a);Tri(b-sides,b,a);
            }
            if(bottom||top)for(int i=1;i<sides-1;i++){
                if(bottom)Tri(first,first+i+1,first+i);
                else Tri(first,first+i,first+i+1);
            }
        }

        // Flat shading and continuous ink require different normals on cut edges.
        // Build the shell directions once on upload, never during animation.
        void InkNormals(Mesh mesh){
            var normals=mesh.normals;
            var sums=new System.Collections.Generic.Dictionary<Vector3Int,Vector3>();
            Vector3Int Key(int i)=>Vector3Int.RoundToInt(vertices[i]*10000);
            for(int i=0;i<normals.Length;i++){
                var key=Key(i);sums.TryGetValue(key,out var n);sums[key]=n+normals[i];
            }
            for(int i=0;i<normals.Length;i++)normals[i]=sums[Key(i)].normalized;
            mesh.SetUVs(2,normals);
        }
    }

    internal sealed partial class LuaCast
    {
        void RegisterSculpt(){
            DesignBind("oval",a=>Volume(a,false));
            DesignBind("bevel",a=>Volume(a,true));
            DesignBind("form",a=>{
                // form(part,pigment,sides, y,rx,rz,cx,cz, ...), in rest coordinates.
                int rows=(a.Count-3)/5;
                if(rows<2||rows>12||a.Count!=3+rows*5)throw Fault("form에는 y,rx,rz,cx,cz 단면 2~12개가 필요합니다");
                int sides=Index(a,2,5,20);
                var g=drawing.parts[GeometryPart(a)].geometry;
                var col=Pigment.Get(a[1].String).linear;
                Budget((2*sides*rows-4)*repeats*(mirroring?2:1));
                for(int i=0;i<repeats;i++)for(int m=0;m<=(mirroring?1:0);m++){
                    var rot=Quaternion.Euler(0,360f*i/repeats,0);
                    float last=-6;
                    for(int j=0;j<rows;j++){
                        int at=3+j*5;float y=Num(a,at,-5,5);
                        if(y<=last)throw Fault("form의 단면 높이는 아래에서 위로 증가해야 합니다");
                        last=y;
                        var center=new Vector3(Num(a,at+3,-5,5)*(m==1?-1:1),y,Num(a,at+4,-5,5));
                        float rx=Num(a,at+1,.002f,2),rz=Num(a,at+2,.002f,2);
                        g.Section(rot*center,rot,rx,rz,sides,col,j==0,j==rows-1);
                    }
                }
            });
        }
        void Volume(CallbackArguments a,bool cut){
            if(a.Count is not (9 or 12))throw Fault("oval/bevel(part,P,x,y,z,width,height,depth,sides/cut[,pitch,yaw,roll])");
            var g=drawing.parts[GeometryPart(a)].geometry;
            var p=LocalPoint(a,2);
            var h=new Vector3(Num(a,5,.01f,4),Num(a,6,.01f,4),Num(a,7,.01f,4))*.5f;
            var rot=a.Count==12?Vec(a,9):Vector3.zero;
            int sides=cut?8:Index(a,8,5,16),rows=cut||sides<=7?4:6;
            float lip=cut?Num(a,8,.001f,.85f*Mathf.Min(h.x,Mathf.Min(h.y,h.z))):0;
            var col=Pigment.Get(a[1].String).linear;
            if(!cut)col.a=.18f;
            Budget((2*sides*rows-4)*repeats*(mirroring?2:1));
            for(int i=0;i<repeats;i++)for(int m=0;m<=(mirroring?1:0);m++){
                var yaw=Quaternion.Euler(0,360f*i/repeats,0);
                var q=yaw*Quaternion.Euler(rot.x,m==1?-rot.y:rot.y,m==1?-rot.z:rot.z);
                var center=yaw*new Vector3(m==1?-p.x:p.x,p.y,p.z);
                for(int j=0;j<rows;j++){
                    bool end=j==0||j==rows-1;
                    float a0=Mathf.PI*(.035f+.93f*j/(rows-1));
                    float height=cut?(j<2?-1:1)*(h.y-(end?0:lip)):-h.y*Mathf.Cos(a0);
                    float r=cut?1:Mathf.Sin(a0),inset=cut&&end?lip*.82f:0;
                    var tone=col;
                    if(cut){
                        // Keep broad faces planar and use the rim to catch light.
                        float bright=j==0?.68f:j==1?.9f:j==2?1:1.16f;
                        tone*=bright;tone.a=1;
                    }
                    g.Section(center+q*(Vector3.up*height),q,h.x*r-inset,h.z*r-inset,sides,tone,
                        j==0,j==rows-1,end?lip*.42f:lip);
                }
            }
        }
    }
}
