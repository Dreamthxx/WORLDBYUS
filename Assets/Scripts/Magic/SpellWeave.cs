using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Boxsand.Magic
{
    // The cross-sections stay in object space. A single shared mesh carries
    // both the bright spine and its changing penumbra, from every view.
    internal static class SpellWeave
    {
        static Material surface,filaments;
        static readonly Dictionary<int,Mesh> cache=new();
        internal static void Attach(MeshRenderer renderer,EffectStyle v,bool zone=false,bool hit=false,bool ray=false){
            if(!surface)surface=new Material(Resources.Load<Shader>("SpellWeave"));
            if(!filaments){
                filaments=new Material(surface){renderQueue=3001};
                filaments.SetFloat("_WriteDepth",0);
            }
            int key=zone?1000+(int)v.area:hit?2000+(int)v.bloom:ray?3000+(int)v.ray:(int)v.heart;
            if(!cache.TryGetValue(key,out var mesh)||!mesh){
                var m=new Loom();
                if(zone)m.Area(v.area);
                else if(hit)m.Impact(v.bloom);
                else if(ray)m.Ray(v.ray);
                else m.Head(v.heart);
                mesh=m.Finish("Weave "+key,zone||hit?1.55f:ray?3:4);
                cache[key]=mesh;
            }
            renderer.GetComponent<MeshFilter>().sharedMesh=mesh;
            renderer.sharedMaterial=zone||hit||ray?filaments:surface;
        }
        internal static MeshRenderer Create(Transform root){
            var child=new GameObject("Spell volume"){layer=root.gameObject.layer};
            child.transform.SetParent(root,false);
            child.AddComponent<MeshFilter>();
            var renderer=child.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            renderer.lightProbeUsage=UnityEngine.Rendering.LightProbeUsage.Off;
            renderer.reflectionProbeUsage=UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return renderer;
        }
        sealed class Loom
        {
            readonly List<Vector3> points=new(),centres=new();
            readonly List<Vector4> paint=new(),motion=new();
            readonly List<int> triangles=new();
            static Vector3 Axis(float theta)=>new(Cos(theta),Sin(theta),0);
            static Vector3 Forward(float z)=>Vector3.forward*z;
            // Sweep a closed section along a curved spine. The two vectors allow
            // round rods, thin leaves, folded vanes and bevelled crystal faces.
            void Band(int rows,int sides,System.Func<float,(Vector3 p,Vector3 u,Vector3 v)> shape,
                float shade,float edge,float spin=0,float ripple=0,float seed=0,float drift=0){
                int first=points.Count;
                for(int i=0;i<=rows;i++){
                    float f=(float)i/rows;
                    var (p,u,v)=shape(f);
                    for(int j=0;j<sides;j++){
                        float a=2*PI*j/sides;
                        centres.Add(p);points.Add(p+Cos(a)*u+Sin(a)*v);
                        paint.Add(new Vector4(shade,edge,Cos(a),f));
                        motion.Add(new Vector4(spin,ripple,seed,drift));
                        if(i==rows)continue;
                        int l=first+i*sides+j,h=first+i*sides+(j+1)%sides;
                        triangles.Add(l);triangles.Add(h);triangles.Add(l+sides);
                        triangles.Add(h);triangles.Add(h+sides);triangles.Add(l+sides);
                    }
                }
            }
            static float Arch(float f)=>Max(0,Sin(PI*f));
            static Vector3 Side(float a)=>Axis(a+PI*.5f);
            void Gem(Vector3 at,float radius,float length,int sides,float shade,float spin=0,bool round=false){
                Band(round?9:4,sides,f=>{
                    float w=radius*(round?Arch(f):f<.5f?f*2:(1-f)*2);
                    return (at+Forward(length*(round?Cos(PI*f):1-2*f)),Vector3.right*w,Vector3.up*w);
                },shade,.54f,spin);
            }
            internal void Head(Heart h){
                switch(h){
                    case Heart.Lance:Lance();break;
                    case Heart.Thorn:
                        Band(8,6,f=>{
                            float w=Arch(f)*(.25f+.8f*f);
                            return (Forward(2.03f-2.81f*f),Vector3.right*w,Vector3.up*w);
                        },.78f,.7f,1.5f);
                        for(int j=0;j<3;j++){
                            float a=2*PI*j/3;
                            Band(5,4,f=>(Axis(a)*(.2f+1.02f*f)+Forward(.4f-1.43f*f),Axis(a)*(.18f*Arch(f)),Side(a)*(.52f*Arch(f))),.31f,.47f,1.5f);
                        }
                        break;
                    case Heart.Facet:case Heart.Shard:
                        Gem(Vector3.zero,.72f,1.53f,5,.75f,2.3f);
                        for(int j=0;j<(h==Heart.Shard?2:4);j++){
                            float a=2.4f*j;
                            Band(4,4,f=>{
                                float w=Arch(f)*(.24f+.06f*(j%3));
                                return (Axis(a)*(.37f+.59f*f)+Forward(.55f-1.63f*f+.17f*(j%3)),Axis(a)*w,Side(a)*w);
                            },.12f+.19f*(j%3),.72f,2.3f);
                        }
                        break;
                    case Heart.Wing:case Heart.Crescent:
                        // Keep a short cutting edge. The two tips of a wing
                        // flex around the keel rather than spinning as one disk.
                        bool wing=h==Heart.Wing;
                        if(wing)Gem(Vector3.zero,.37f,.92f,6,.64f);
                        for(int j=0;j<(wing?2:1);j++){
                            float sign=j==0?1:-1;
                            Band(16,5,f=>{
                                float x=wing?f*sign:2*f-1;
                                float w=Arch(f)*(wing?.28f:.35f);
                                return (new Vector3(x*(wing?1.66f:2.14f),wing?.19f*Arch(f):0,
                                    (wing?.58f:.94f)-(wing?1.11f:1.68f)*x*x),
                                    Forward(w),Vector3.up*w*.68f);
                            },.79f,.52f,wing?0:1.4f,0,j,wing?6:0);
                        }
                        break;
                    case Heart.Satellite:case Heart.Rune:case Heart.Husk:
                        Gem(Vector3.zero,.79f,.9f,10,h==Heart.Husk?.02f:.8f,1,true);
                        for(int j=0;j<3;j++){
                            float a=j*PI*2/3;
                            Band(12,4,f=>{
                                float t=a+f*1.85f;
                                float w=.133f*Arch(f);
                                float r=h==Heart.Satellite?1.32f+.19f*Sin(16*f+j):1.25f;
                                return (Axis(t)*r+Forward((f-.5f)*(h==Heart.Rune?1.84f:.65f)),Axis(t)*w,Forward(w*1.7f));
                            },h==Heart.Husk?.85f:.37f,.53f,h==Heart.Rune?-4:6);
                        }
                        break;
                    case Heart.Drop:
                        Band(13,11,f=>{
                            float r=Arch(f)*(1.24f-.87f*f);
                            return (Forward(1.03f-f*2.26f),Vector3.right*r,Vector3.up*r);
                        },.65f,.81f,1,.047f);
                        break;
                    case Heart.Flame:
                        Gem(Vector3.zero,.67f,.89f,9,.83f,0,true);
                        for(int j=0;j<4;j++){
                            float a=j*PI*.5f;
                            Band(9,5,f=>{
                                float w=Arch(f)*(.35f-.16f*f);
                                float t=a+f*1.16f;
                                return (Axis(t)*(.53f+.19f*Arch(f))+Forward(.56f-f*(j%2==0?1.87f:1.59f)),
                                    Axis(t)*w,Side(t)*w);
                            },.27f,.68f,1.6f,.21f,j);
                        }
                        break;
                    case Heart.Comet:
                        Gem(Vector3.zero,.74f,1.06f,8,.79f,1.2f,true);
                        for(int j=0;j<2;j++){
                            float a=j*PI;
                            Band(12,4,f=>{
                                float t=a+2.46f*f,w=.18f*Arch(f);
                                return (Axis(t)*(.42f+.54f*Arch(f))+Forward(.9f-1.97f*f),Axis(t)*w,Side(t)*w);
                            },.29f,.64f,2.1f,.032f,j);
                        }
                        break;
                }
            }
            // Each volume uses local +Z as its axis, including slanted or vertical wards.
            internal void Area(AreaSkin kind){
                int n=kind switch{AreaSkin.Dial=>12,AreaSkin.Cage=>8,AreaSkin.Bloom=>7,AreaSkin.Bastion=>6,_=>5};
                for(int j=0;j<n;j++){
                    float a=j*2*PI/n;
                    float sign=j%2==0?1:-1;
                    float phase=Repeat(.37f+j*.618034f,1);
                    float spin=kind switch{
                        AreaSkin.Dial=>-.18f,AreaSkin.Cage=>.13f,AreaSkin.Bastion=>.16f,
                        AreaSkin.Halo=>.32f,AreaSkin.Tide=>.39f+phase*.46f,
                        AreaSkin.Well=>1.24f+phase,_=>.43f+.14f*sign};
                    Band(14,4,f=>{
                        float s=Arch(f),x=2*f-1;
                        float t=a,r=1,z=0,w=.055f,h=.033f;
                        switch(kind){
                            case AreaSkin.Cage:
                                t+=.41f*x;r=.89f*s;z=.94f*Cos(f*PI);w=.064f;h=.05f;break;
                            case AreaSkin.Bastion:
                                t+=.48f*x;r=.91f-.08f*x*x;z=.17f*x;w=.038f;h=.19f;break;
                            case AreaSkin.Crown:
                                t+=.59f*x;r=.81f-.17f*s;z=(.41f+.36f*phase)*s-.07f;h=.11f;break;
                            case AreaSkin.Bloom:
                                t+=.29f*Sin(f*PI*2);r=.34f+.61f*s;z=.47f*x+.19f*s;w=.065f;h=.041f;break;
                            case AreaSkin.Lens:
                                t+=.54f*x;r=.92f-.07f*x*x;z=.34f*Sin(2*t);w=.09f;h=.13f;break;
                            case AreaSkin.Dial:
                                t+=.07f*x;r=.54f+f*.42f;z=sign*.08f*s;w=.055f;h=.086f;break;
                            case AreaSkin.Tide:
                                t+=1.53f*x;r=.96f-.26f*phase-.08f*f;z=.046f*Sin(t*3)+.05f*x;w=.066f;h=.041f;break;
                            case AreaSkin.Coil:
                                t+=5*f;r=.8f*s+.1f;z=.80f*x;w=.041f;h=.033f;break;
                            case AreaSkin.Halo:
                                t+=1.38f*f;r=.93f;z=.12f*Sin(t*3);w=.052f;h=.026f;break;
                            case AreaSkin.Well:
                                t+=3.45f*f;r=.15f+.84f*f*f;z=.16f*x;w=.093f;h=.055f;break;
                        }
                        var u=kind is AreaSkin.Cage or AreaSkin.Dial?Side(t):Axis(t);
                        var v=kind==AreaSkin.Cage?Axis(t):Forward(1);
                        return (Axis(t)*r+Forward(z),u*w*s,v*h*s);
                    },.34f+.18f*(j%3),.43f,spin,0,phase,3);
                }
                if(kind==AreaSkin.Well)Gem(Vector3.zero,.21f,.26f,7,.05f,-2);
                for(int j=0;j<3;j++){
                    float a=2*PI*j/3;
                    Band(22,4,f=>{
                        float t=a+2*f;
                        var p=Axis(t)*(kind==AreaSkin.Dial?.56f:.98f);
                        p.z=kind==AreaSkin.Lens?.39f*Sin(2*t):.025f*Cos(6*t);
                        return (p,Axis(t)*(.021f*Arch(f)),Forward(.016f*Arch(f)));
                    },.74f,.4f,-.37f,0,j/3f,3);
                }
                for(int j=0;j<14;j++){
                    float a=j*2.4f;
                    var pos=Axis(a)*(.62f+.31f*Abs(Sin(j*18)))+Forward(.16f*Cos(a*3));
                    Band(3,4,f=>(pos+Forward((f-.5f)*.078f),Axis(a)*(.024f*Arch(f)),Side(a)*(.024f*Arch(f))),
                        .72f,.5f,.24f,0,j/14f,5);
                }
            }
            internal void Impact(Bloom b){
                int n=b switch{Bloom.Gust=>5,Bloom.Ripple=>6,Bloom.Fold=>7,Bloom.Star=>8,_=>12};
                for(int j=0;j<n;j++){
                    float seed=Repeat(.61f+j*.618034f,1);
                    float a=j*2*PI/n+(seed-.5f)*.33f;
                    Band(b is Bloom.Ripple or Bloom.Gust or Bloom.Fold or Bloom.Fracture?14:7,4,f=>{
                        float t=a,s=Arch(f);
                        float z=.042f+.39f*seed*f,r=f*(.64f+.4f*seed),w=.071f,h=.052f;
                        switch(b){
                            case Bloom.Star:r=f*(j%2==0?1.17f:.57f);w=.092f*(1-f);break;
                            case Bloom.Fracture:r=f;t+=.11f*Sin(f*43+j);w=.037f;h=.033f;break;
                            case Bloom.Flare:
                                t+=f*(.2f+.3f*seed);r=(.25f+.59f*f)*(.49f+.55f*seed);
                                z=.04f+f*(.12f+.66f*(1-seed));w=.029f+.025f*seed;h=.038f;break;
                            case Bloom.Corona:t+=(f-.5f)*.63f;r=.78f+.13f*seed;z=.04f+.21f*s*seed;w=.06f;h=.043f;break;
                            case Bloom.Fold:t+=2.59f*f;r=f*f;w=.082f;break;
                            case Bloom.Ripple:t+=f*1.83f;r=.98f-seed*.37f;z=.05f+.035f*Sin(4*t);w=.068f;h=.026f;break;
                            case Bloom.Gust:t+=2.4f*f;r=.4f+.5f*f;z=.46f*Cos(t+j);w=.15f;h=.035f;break;
                            case Bloom.Break:r=.48f+f*.43f;z+=s*.11f;w=.077f;h=.098f;break;
                            case Bloom.Splinter:r=.22f+.8f*f;z=.55f*(seed-.4f)*f;w=.09f;h=.105f;break;
                            case Bloom.Rise:r=.41f+.36f*seed;z=f*(.67f+seed*.5f);t+=f*.96f;w=.066f;break;
                        }
                        return (Axis(t)*r+Forward(z),(b is Bloom.Ripple or Bloom.Corona or Bloom.Gust?Axis(t):Side(t))*s*w,Forward(h*s));
                    },.44f+.35f*seed,.75f,b==Bloom.Fold?-3:b==Bloom.Gust?3:.22f,0,seed,
                        b==Bloom.Fold?-2:b is Bloom.Ripple or Bloom.Corona or Bloom.Gust?-3:b is Bloom.Rise or Bloom.Flare?-4:-1);
                }
            }
            internal void Ray(RaySkin kind){
                int n=kind switch{RaySkin.Cable=>2,RaySkin.Thread=>1,RaySkin.Splines=>5,_=>3};
                for(int j=0;j<n;j++){
                    float a=j*2*PI/n;
                    Band(28,4,f=>{
                        float t=a,r=.6f,w=.14f;
                        switch(kind){
                            case RaySkin.Braid:t+=f*17;break;
                            case RaySkin.Thread:t+=f*12;r=.47f;w=.083f;break;
                            case RaySkin.Current:t+=Sin(f*14);r=.82f;w=.19f;break;
                            case RaySkin.Splines:t+=f*3;r=.95f+.37f*Sin(f*25);break;
                            case RaySkin.Cable:t+=f*26;r=.42f;w=.17f;break;
                            case RaySkin.Forked:t+=Sin(f*181+j);r=1.34f;break;
                        }
                        float s=Arch(f);
                        return (Axis(t)*r*s+Forward(f),Axis(t)*(w*s),Side(t)*w*.85f*s);
                    },.42f,.67f,kind==RaySkin.Cable?-3:1.2f,kind==RaySkin.Current?.33f:.08f,j*.321f,4);
                }
                for(int j=0;j<9;j++){
                    float a=j*2.4f;
                    Band(2,4,f=>(Axis(a)*(.7f+.37f*Sin(a))+Forward(.042f*(f-.5f)),
                            Axis(a)*.13f*Arch(f),Side(a)*.13f*Arch(f)),.84f,.4f,3,0,j/9f,2);
                }
            }
            void Lance(){
                Band(6,6,f=>{
                    float w=.64f*Pow(Abs(Sin(f*PI)),2)*(1.45f-f);
                    return (Forward(2.16f-3.18f*f),Vector3.right*w,Vector3.up*w);
                },.94f,.9f,2);
                for(int i=0;i<4;i++){
                    float a=i*PI*.5f;
                    Band(10,4,f=>{
                        float w=Sin(f*PI);
                        var r=Axis(a+f*f*.84f);
                        return (Forward(1.01f-2.16f*f)+r*(.12f+.58f*w+.15f*f),r*.15f*w,Axis(a+f*f*.84f+PI*.5f)*.29f*w);
                    },.28f,.86f,2);
                }
            }
            internal Mesh Finish(string name,float span){
                var mesh=new Mesh{name=name};
                mesh.SetVertices(points);mesh.SetUVs(2,centres);mesh.SetUVs(0,paint);mesh.SetUVs(1,motion);mesh.SetTriangles(triangles,0);
                mesh.bounds=new Bounds(Vector3.zero,Vector3.one*span*2);
                mesh.UploadMeshData(true);
                return mesh;
            }
        }
    }
}
