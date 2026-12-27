using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Boxsand
{
    // One palette, one skinned surface. Rig coordinates below are in centimetres,
    // in each joint's rest frame. Only the builder runs when spawning.
    internal sealed partial class GoblinRig
    {
        internal readonly Transform root,hips,chest,head,club;
        internal readonly Transform[] ears=new Transform[2],arms=new Transform[2],
            wrists=new Transform[2],hands=new Transform[2],legs=new Transform[2],
            knees=new Transform[2],feet=new Transform[2];
        readonly Transform knot;
        readonly Mesh mesh;
        readonly Material paint;
        float hitTint;
        static readonly int HitId=Shader.PropertyToID("_HitTint");
        internal void HitTint(float value)
        {
            hitTint=value;
            paint.SetFloat(HitId,value);
        }
        internal void FadeHit(float dt)
        {
            if(hitTint>0)HitTint(Max(0,hitTint-dt*5));
        }
        const int Skin=0x788365, Hair=0x3b3e38, Brass=0xa88753, Hide=0x735444,
            Strap=0x453738, Red=0x854738, Wine=0x633832, Cloth=0x49454a, Wrap=0xa99a80;

        static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
        static Quaternion Turn(float x,float y=0,float z=0)=>Quaternion.Euler(x,y,z);
        internal Vector3 Tip=>club.TransformPoint(0,.55f,0);
        internal GoblinRig(Transform actor,bool pooled=false)
        {
            root=actor;
            var b=new Sculpt(actor);
            hips=b.Joint("Hips",actor,V(0,46,0));
            chest=b.Joint("Spine",hips,V(0,6,0));
            head=b.Joint("Head",chest,V(0,35,7));
            knot=b.Joint("Scarf",chest,V(-7,29,-9));
            for(int i=0;i<2;i++){
                int s=i*2-1;
                string side=i==0?" L":" R";
                ears[i]=b.Joint("Ear"+side,head,V(s*10.8f,12.9f,-1));
                arms[i]=b.Joint("Shoulder"+side,chest,V(s*16,22,0));
                wrists[i]=b.Joint("Elbow"+side,arms[i],V(0,-22,0));
                hands[i]=b.Joint("Grip"+side,wrists[i],V(0,-23,0));
                legs[i]=b.Joint("Hip"+side,hips,V(s*8,0,0));
                knees[i]=b.Joint("Knee"+side,legs[i],V(0,-23,0));
                feet[i]=b.Joint("Ankle"+side,knees[i],V(0,-22,0));
            }
            club=b.Joint("Knotted cudgel",hands[1],Vector3.zero);
            Face(b);
            Gear(b);
            Limbs(b);
            mesh=b.Finish();
            paint=new Material(Resources.Load<Shader>("EntityCel")){name="Briar • cel"};
            paint.SetColor("_BaseColor",Color.white);
            paint.SetFloat("_Palette",1);
            var skin=actor.gameObject.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh=mesh;
            skin.bones=b.bones.ToArray();
            skin.rootBone=actor;
            skin.sharedMaterial=paint;
            skin.localBounds=new Bounds(Vector3.up*.7f,new Vector3(3,3,3));
            if(pooled)ToonEntity.Palette(actor).pieces.Add((skin,1,false));
            else actor.gameObject.AddComponent<ToonEntity>();
        }
        internal void Dispose(){
            Object.Destroy(mesh);
            Object.Destroy(paint);
        }

        void Face(Sculpt b)
        {
            b.Use(head);
            b.Cast(Skin,Resources.Load<Mesh>("GoblinHead"));
            // A low, swept-back knot leaves the cheek and brow unobstructed.
            b.Form(Hair,20,(13,9.7f,6.4f,-7.9f),(19,12.6f,11,-4.6f),
                (23,11.86f,13,-2.3f),(26,10.3f,11.8f,-2.6f),(28,7.4f,9,-3.8f),(29,4,5,-4));
            b.Pole(Strap,V(0,25,-9),V(0,29,-14),4.6f,3.8f,9);
            b.Pole(Wine,V(0,27,-12),V(0,30,-15),4.2f,3.9f);
            b.Pole(Hair,V(0,30,-14),V(0,30,-20),3.8f,5);
            b.Pole(Hair,V(0,30,-20),V(0,21,-26),5,.75f);
            for(int i=0;i<2;i++){
                int s=i*2-1;
                b.Use(ears[i]);
                b.Ear(s);
                if(i==0){
                    Vector3 Ring(float a)=>V(-5+1.5f*Cos(a),-4.3f+2*Sin(a),-1);
                    for(int k=0;k<10;k++)b.Pole(Brass,Ring(k*PI/5),Ring((k+1)*PI/5),.39f,.39f,5);
                }
            }
        }
        void Gear(Sculpt b)
        {
            b.Use(chest);
            b.Form(Skin,12,(23,12,8,0),(29,8,7,2),(37,7,7,5),(42,7,6,6));
            b.Form(0x594a40,12,(-5,13,11,0),(7,12,10,0),(18,16,12,0),(23,17,11,0),(27,10,9,1));
            b.Pole(Strap,V(-13,26,4),V(9,2,8),3.4f,3);
            b.Pole(Hide,V(-13,24,8),V(9,2,10),2.6f,2.6f);
            b.Pole(Brass,V(-4,16,12),V(-1,13,12),3.2f,3.3f,6);
            b.Form(Wine,12,(22,13,12,1),(25,17,13,1),(30,12,10,3),(32,9,8,3));
            b.Form(Red,14,(26,16,13,2),(29,16,13,2),(32,13,12,3),(34,10,10,4));
            b.Oval(Red,V(-10,25,-9),V(6,5,5));
            b.Use(knot);
            b.Pole(Red,V(0,0,0),V(-12,-16,-8),5.5f,3,5);
            b.Pole(Wine,V(-12,-16,-8),V(-10,-25,-12),3,.3f,5);
            b.Use(hips);
            b.Form(Cloth,12,(-7,16,12,0),(4,14,11,0),(9,12,10,0));
            for(int j=0;j<9;j++){
                var q=Turn(0,j*40);
                b.Oval(j==0?Wine:j%2==0?0x745140:0x5a4037,q*V(0,-3,13),V(6,10+(j%3),1.7f),j*40,-5,7,-16);
            }
            b.Form(Strap,14,(1,15,13,0),(2,16,14,0),(8,15.4f,12.7f,0),(9,14,12,0));
            b.Oval(Brass,V(0,5,14),V(4.8f,4,1.5f),0,0,8);
            b.Oval(Strap,V(0,5,15),V(2.5f,2,1),0,0,8);
            b.Oval(Hide,V(15,1,3),V(6,8,7));
            b.Oval(0x85624d,V(16,4,4),V(6.4f,5,7.2f));
            b.Oval(Brass,V(19,2,10),V(1,1,1),0,0,5);
            b.Use(club);
            b.Pole(0x73492e,V(0,-14,0),V(0,54,0),2.3f,4.2f,8);
            b.Form(0x704934,9,(22,3,3,0),(38,6,5,1),(53,8,7,2),(61,7,6,2),(62,5,5,2));
            b.Pole(0x977255,V(0,61,2),V(0,62.5f,2),6,6,9);
            b.Pole(Hide,V(3,41,0),V(10,49,0),3.5f,2,7);
            for(int i=-2;i<4;i++)b.Pole(i%2==0?Wrap:0x977453,V(0,i*4,0),V(0,i*4+4,0),2.85f,2.9f,8);
            b.Pole(Strap,V(0,34,1),V(0,39,1),6,6.6f);
            b.Pole(0x504347,V(0,51,2),V(0,56,2),8.4f,8.2f,9);
            for(int i=0;i<6;i++)b.Oval(Brass,Turn(0,i*60)*V(0,0,8)+V(0,53.5f,2),V(1,1,1),0,0,5);
        }

        void Limbs(Sculpt b)
        {
            for(int i=0;i<2;i++){
                int s=i*2-1;
                b.Use(legs[i]);
                b.Pole(Cloth,V(0,1,0),V(0,-21,0),8.2f,5.7f);
                b.Pole(Strap,V(0,-14,0),V(0,-19,0),7,6.4f);
                b.Use(knees[i]);
                b.Oval(Skin,Vector3.zero,V(5.8f,6,6));
                b.Pole(Skin,Vector3.zero,V(0,-19,0),5.3f,4);
                b.Pole(Hide,V(0,-7,0),V(0,-23,0),6,5.6f);
                b.Pole(Strap,V(0,-7,0),V(0,-11,0),6.7f,6.4f);
                b.Pole(0x917650,V(0,-16,0),V(0,-18,0),6.1f,6.1f);
                b.Use(feet[i]);
                b.Form(Hide,10,(-6,6,10,4),(-3,6,10,4),(2,5.7f,8,2),(5,5,5,0));
                b.Form(0x372d2e,10,(-6,6,10,4),(-4,6.5f,10.5f,4),(-3,6.4f,10.2f,4));
                b.Use(arms[i]);
                b.Oval(Skin,Vector3.zero,V(7.3f,7,7));
                b.Pole(Skin,Vector3.zero,V(0,-22,0),6.5f,4.6f);
                if(i==0){
                    b.Form(Strap,9,(-8,9,9,0),(-4,10,10,0),(5,9,9,0),(9,3,4,0));
                    b.Form(Hide,9,(-4,10.6f,10.6f,0),(1,10,10,0),(7,7,7,0),(9,4,4,0));
                    b.Oval(Brass,V(-4,-2,9),V(1.5f,1.5f,1.5f),0,0,6);
                }else b.Pole(Wine,V(0,-8,0),V(0,-12,0),6.4f,6.1f);
                b.Use(wrists[i]);
                b.Oval(Skin,Vector3.zero,V(5.55f,5.4f,5.55f));
                b.Pole(Skin,V(0,0,0),V(0,-20,0),4.85f,4.5f);
                for(int j=0;j<4;j++)
                    b.Pole(j==0||j==3?Strap:i==1?Hide:Wrap,V(0,-6-j*3,0),V(0,-9-j*3,0),6.3f-.3f*j,6.1f-.3f*j);
                b.Use(hands[i]);
                b.Oval(Skin,Vector3.zero,V(5.7f,6,6));
                for(int j=-1;j<=1;j++)
                    b.Oval(Skin,V(-2*s,j*3.2f,3.3f),V(4.6f,2.2f,3.4f),0,0,7);
                b.Oval(Skin,V(-4*s,2,-.7f),V(3,4.6f,3),0,-s*23,7);
            }
        }

        sealed class Sculpt
        {
            readonly Transform origin;
            internal readonly List<Transform> bones=new();
            readonly List<Matrix4x4> bind=new();
            readonly List<Vector3> points=new();
            readonly List<Color32> colors=new();
            readonly List<BoneWeight> weights=new();
            readonly List<int> indices=new();
            int joint;
            Matrix4x4 frame;
            internal Sculpt(Transform root)=>origin=root;
            internal Transform Joint(string name,Transform parent,Vector3 offset)
            {
                var t=new GameObject(name).transform;
                t.SetParent(parent,false);
                t.localPosition=offset*.01f;
                bones.Add(t);
                bind.Add(t.worldToLocalMatrix*origin.localToWorldMatrix);
                return t;
            }
            internal void Use(Transform t)
            {
                joint=bones.IndexOf(t);
                frame=origin.worldToLocalMatrix*t.localToWorldMatrix;
            }
            void Add(int c,Vector3 point)
            {
                points.Add(frame.MultiplyPoint3x4(point*.01f));
                Color tone=new Color32((byte)(c>>16),(byte)(c>>8),(byte)c,255);
                var tint=tone.linear;
                // Alpha controls soft modelling of unpainted clay in EntityCel.
                if(c==Skin)tint.a=0;
                colors.Add(tint);
                weights.Add(new BoneWeight{boneIndex0=joint,weight0=1});
            }
            void Tri(int a,int b,int c){indices.Add(a);indices.Add(b);indices.Add(c);}
            // Rings wind from +Z to +X as seen in the local tangent frame.
            void Ring(int color,int n,Vector3 center,float width,float depth,Quaternion q,bool first)
            {
                int k=points.Count;
                for(int j=0;j<n;j++){
                    float t=j*(2*PI/n);
                    Add(color,center+q*V(width*Sin(t),0,depth*Cos(t)));
                    if(first)continue;
                    int u=k+j,v=k+(j+1)%n;
                    Tri(u-n,v-n,u);Tri(v-n,v,u);
                }
            }
            void Cap(int n,int rows)
            {
                int first=points.Count-n*rows,last=points.Count-n;
                for(int j=1;j<n-1;j++){
                    Tri(first,first+j+1,first+j);
                    Tri(last,last+j,last+j+1);
                }
            }
            internal void Form(int c,int n,params (float y,float w,float d,float z)[] rings)
            {
                for(int i=0;i<rings.Length;i++){
                    var r=rings[i];
                    Ring(c,n,V(0,r.y,r.z),r.w,r.d,Quaternion.identity,i==0);
                }
                Cap(n,rings.Length);
            }
            internal void Pole(int c,Vector3 from,Vector3 to,float bottom,float top,int n=9)
            {
                var q=Quaternion.FromToRotation(Vector3.up,to-from);
                Ring(c,n,from,bottom,bottom,q,true);
                Ring(c,n,to,top,top,q,false);
                Cap(n,2);
            }
            internal void Oval(int c,Vector3 o,Vector3 size,float yaw=0,float roll=0,int n=10,float pitch=0)
            {
                var q=Turn(pitch,yaw,roll);
                int m=n<=7?4:6;
                for(int k=0;k<m;k++){
                    float r=PI*(.035f+.93f*k/(m-1));
                    Ring(c,n,o+q*V(0,-size.y*Cos(r),0),size.x*Sin(r),size.z*Sin(r),q,k==0);
                }
                Cap(n,m);
            }
            internal void Cast(int color,Mesh shape)
            {
                int start=points.Count;
                foreach(var p in shape.vertices)Add(color,p*100);
                foreach(var index in shape.triangles)indices.Add(start+index);
            }
            internal void Ear(int side)
            {
                // One pigment from rim to bowl. Sweep the tips back along the skull.
                Vector3[] edge={V(-2,3,1),V(4,5,0),V(10,7,-3),V(16,9.6f,-7),V(17,9.8f,-8),
                    V(16.5f,8,-8),V(14,3,-6),V(10,-2,-4),V(5,-4.75f,-1),V(0,-5,0),V(-2,-2,0)};
                int start=points.Count,n=edge.Length;
                var center=V(5,1,-1);
                void Point(Vector3 p)=>Add(Skin,V(side*p.x,p.y,p.z));
                void Face(int a,int b,int c){if(side>0)Tri(a,c,b);else Tri(a,b,c);}
                foreach(var v in edge)Point(v);
                foreach(var v in edge)Point(Vector3.Lerp(v,center,.25f)+V(0,0,1.3f));
                Point(center-V(0,0,.9f));Point(center-V(0,0,3.2f));
                for(int j=0;j<n;j++){
                    int u=start+j,v=start+(j+1)%n;
                    Face(u,v,u+n);Face(v,v+n,u+n);
                    Face(u+n,v+n,start+2*n);Face(v,u,start+2*n+1);
                }
            }
            internal Mesh Finish()
            {
                var result=new Mesh{name="Briar • goblin scout"};
                result.SetVertices(points);result.SetColors(colors);result.SetTriangles(indices,0);
                result.boneWeights=weights.ToArray();result.bindposes=bind.ToArray();
                result.RecalculateNormals();
                return result;
            }
        }
    }
}
