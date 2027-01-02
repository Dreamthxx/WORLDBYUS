using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;
using static Boxsand.ChefMotion;

namespace Boxsand.EditorTools
{
    // Offline surface test. AABB trees reject distant pairs, then segment/triangle
    // tests check both directions. Keep the shipped meshes out of the physics world.
    public static class KitchenClearance
    {
        sealed class Part
        {
            internal readonly string name;
            readonly Transform root;
            readonly Vector3[] source,world;
            readonly List<Vector3> relaxed=new();
            readonly int[] index;
            readonly Node tree;
            readonly Vector3[] centres;

            sealed class Node
            {
                internal Bounds box;
                internal Node a,b;
                internal int start,end;
            }
            readonly int[] order;
            internal Part(Transform t,string name,Func<Vector3,bool> include=null){
                root=t;this.name=name;
                var mesh=t.GetComponent<MeshFilter>().sharedMesh;
                source=mesh.vertices;index=mesh.triangles;
                mesh.GetUVs(1,relaxed);
                world=new Vector3[source.Length];
                centres=new Vector3[index.Length/3];
                var ids=new List<int>();
                for(int i=0;i<centres.Length;i++){
                    int k=3*i;
                    var c=(source[index[k]]+source[index[k+1]]+source[index[k+2]])/3;
                    if(include!=null&&!include(c))continue;
                    centres[i]=c;
                    ids.Add(i);
                }
                order=ids.ToArray();
                tree=Build(0,order.Length);
            }
            Node Build(int start,int end){
                var n=new Node{start=start,end=end};
                if(end-start<=6)return n;
                var b=new Bounds(centres[order[start]],zero);
                for(int i=start+1;i<end;i++)b.Encapsulate(centres[order[i]]);
                int axis=b.size.x>b.size.y?0:1;
                if(b.size.z>b.size[axis])axis=2;
                Array.Sort(order,start,end-start,Comparer<int>.Create((x,y)=>centres[x][axis].CompareTo(centres[y][axis])));
                int mid=(start+end)/2;
                n.a=Build(start,mid);n.b=Build(mid,end);
                return n;
            }
            internal void Update(float open=0){
                var m=root.localToWorldMatrix;
                for(int i=0;i<source.Length;i++)world[i]=m.MultiplyPoint3x4(open>0?Vector3.Lerp(source[i],relaxed[i],open):source[i]);
                Fit(tree);
            }
            void Fit(Node n){
                if(n.a==null){
                    var v=world[index[3*order[n.start]]];var lo=v;var hi=v;
                    for(int i=n.start;i<n.end;i++){
                        int k=3*order[i];
                        for(int j=0;j<3;j++){
                            v=world[index[k+j]];
                            lo=Vector3.Min(lo,v);hi=Vector3.Max(hi,v);
                        }
                    }
                    n.box.SetMinMax(lo,hi);
                }else{
                    Fit(n.a);Fit(n.b);n.box=n.a.box;n.box.Encapsulate(n.b.box);
                }
            }
            static bool Pierce(Vector3 from,Vector3 to,Vector3 a,Vector3 b,Vector3 c){
                var d=to-from;var ab=b-a;var ac=c-a;
                var p=Cross(d,ac);
                float det=Dot(ab,p);
                if(Abs(det)<1e-8f)return false;
                var t=from-a;
                float u=Dot(t,p)/det;
                if(u<0||u>1)return false;
                var q=Cross(t,ab);
                float v=Dot(d,q)/det;
                if(v<0||v+u>1)return false;
                float f=Dot(ac,q)/det;
                return f>.00001f&&f<.99999f;
            }
            internal bool Crosses(Part other)=>Hit(tree,other,other.tree);
            bool Hit(Node a,Part p,Node b){
                if(!a.box.Intersects(b.box))return false;
                if(a.a!=null&&(b.a==null||a.end-a.start>=b.end-b.start))
                    return Hit(a.a,p,b)||Hit(a.b,p,b);
                if(b.a!=null)return Hit(a,p,b.a)||Hit(a,p,b.b);
                for(int i=a.start;i<a.end;i++){
                    int k=order[i]*3;
                    var x=world[index[k]];var y=world[index[k+1]];var z=world[index[k+2]];
                    var lo=Vector3.Min(x,Vector3.Min(y,z));
                    var hi=Vector3.Max(x,Vector3.Max(y,z));
                    for(int j=b.start;j<b.end;j++){
                        int h=p.order[j]*3;
                        var r=p.world[p.index[h]];var s=p.world[p.index[h+1]];var t=p.world[p.index[h+2]];
                        // Long, thin faces on the props share very loose leaf bounds.
                        if(r.x<lo.x&&s.x<lo.x&&t.x<lo.x||r.x>hi.x&&s.x>hi.x&&t.x>hi.x||
                           r.y<lo.y&&s.y<lo.y&&t.y<lo.y||r.y>hi.y&&s.y>hi.y&&t.y>hi.y||
                           r.z<lo.z&&s.z<lo.z&&t.z<lo.z||r.z>hi.z&&s.z>hi.z&&t.z>hi.z)continue;
                        if(Pierce(x,y,r,s,t)||Pierce(y,z,r,s,t)||Pierce(z,x,r,s,t)||
                           Pierce(r,s,x,y,z)||Pierce(s,t,x,y,z)||Pierce(t,r,x,y,z))return true;
                    }
                }
                return false;
            }
        }

        public static void Run()
        {
            CharacterBake.BakeKitchen();
            var room=UnityEngine.Object.Instantiate(Resources.Load<GameObject>("Galley")).transform;
            try{Review(room);}finally{UnityEngine.Object.DestroyImmediate(room.gameObject);}
        }
        static void Review(Transform room)
        {
            var rig=new ChefRig(room.Find("Chef"));
            var first=room.Find("Cleaver");
            var other=UnityEngine.Object.Instantiate(first,room,false);
            var board=room.Find("Board");var wok=room.Find("Wok");
            var tools=new[]{new Part(first,"R"),new Part(other,"L"),new Part(wok,"wok"),
                new Part(board,"board"),new Part(wok.Find("Range"),"range")};
            var body=new[]{new Part(rig.chest,"chest"),new Part(rig.chest.Find("Belt"),"waist"),new Part(rig.head,"head"),
                new Part(rig.right.shoulder,"sleeveR"),new Part(rig.left.shoulder,"sleeveL"),
                new Part(rig.right.elbow,"armR"),new Part(rig.left.elbow,"armL"),
                new Part(rig.right.wrist,"handR"),new Part(rig.left.wrist,"handL")};
            var edges=new[]{new Part(first,"edgeR",v=>v.x>=4),new Part(other,"edgeL",v=>v.x>=4)};
            var props=new Part(room.Find("Hall"),"fixtures",v=>v.y> -6.9f&&Abs(v.x)>18&&Abs(v.x)<73&&Abs(v.z)<60&&v.y<55);
            props.Update();
            var panBowl=new Part(wok,"bowl",v=>v.y<3.5f||Abs(v.x)>4.9f);
            var plank=new Part(board,"plank",v=>v.z<12.1f||Abs(v.x)>4.9f);
            var bar=new Part(board,"bar",v=>v.z>12.1f&&v.y>0);
            var doorL=room.Find("Door L");var doorR=room.Find("Door R");
            var leaves=new[]{new Part(doorL,"doorL"),new Part(doorR,"doorR")};
            // Only the grasped section of each pull can touch its glove.
            bool Solid(Vector3 p)=>p.z<5.5f||Abs(Abs(p.x)-8)>5;
            var panels=new[]{new Part(doorL,"panelL",Solid),new Part(doorR,"panelR",Solid)};
            var passage=new Part(room.Find("Passage"),"passage");
            var pipes=new Part(room.Find("Hall"),"pipes",v=>v.z>=60&&v.z<68);
            passage.Update();pipes.Update();
            var errors=new Dictionary<string,(int count,float begin,float end)>();
            int samples=0;
            float worst=0;
            void Sample(string label,float t,float chop,float fence,float swap,Vector3 target,Mood mood,float yaw){
                samples++;
                var ex=new Exchange(swap,mood);
                var r=Knife(1,chop,fence,target,ex,t);
                var l=Knife(-1,chop,fence,target,ex,t);
                first.SetLocalPositionAndRotation(r.position,r.rotation);
                other.SetLocalPositionAndRotation(l.position,l.rotation);
                board.SetLocalPositionAndRotation(ex.board,ex.rotation);
                wok.localPosition=ex.pan;
                bool entry=label=="intro";
                if(entry)ChefEntrance.Enter(rig,doorL,doorR,first,other,t);
                else Pose(rig,chop,swap,fence,target,yaw,0,.88f,t,ex,r,l);
                void Issue(string problem){
                    string key=label+" "+problem;
                    errors.TryGetValue(key,out var s);
                    errors[key]=(s.count+1,s.count==0?t:s.begin,t);
                }
                void Check(Part a,Part b){
                    if(a.Crosses(b))Issue(a.name+"/"+b.name);
                }
                foreach(var part in tools)part.Update();
                foreach(var part in edges)part.Update();
                for(int j=0;j<body.Length;j++)
                    body[j].Update(j<7?0:entry?ChefEntrance.Open(j==7?1:-1,t):OpenHand(swap,ex,fence,j==7));
                if(entry){
                    foreach(var part in leaves)part.Update();
                    foreach(var part in panels)part.Update();
                    for(int j=0;j<body.Length;j++){
                        Check(passage,body[j]);Check(pipes,body[j]);
                        for(int i=0;i<2;i++)Check(j==i+7?panels[i]:leaves[i],body[j]);
                    }
                    Check(leaves[0],leaves[1]);
                }
                for(int j=3;j<body.Length;j++){
                    Check(props,body[j]);
                    Check(body[2],body[j]);
                    if(j>=5){Check(body[0],body[j]);Check(body[1],body[j]);}
                }
                for(int j=3;j<body.Length;j+=2)
                    for(int k=4;k<body.Length;k+=2)Check(body[j],body[k]);
                foreach(var part in tools)Check(props,part);
                for(int i=0;i<tools.Length;i++){
                    var tool=tools[i];
                    for(int j=0;j<body.Length;j++){
                        // A grasp has intentional palm/handle contact. Check the
                        // cutting blade separately from its haft and the bar.
                        if(j>=7&&i==j-7&&WallAway(fence,i==0)<.55f)Check(edges[i],body[j]);
                        else if(!(swap>0&&((i==2&&j==7)||(i==3&&j==8))))Check(tool,body[j]);
                    }
                }
                if(swap>0){
                    panBowl.Update();plank.Update();
                    Check(panBowl,body[7]);Check(plank,body[8]);
                }else{
                    bar.Update();
                    Check(tools[0],bar);Check(tools[1],bar);
                }
                Check(tools[0],tools[1]);
                Check(tools[0],tools[2]);Check(tools[1],tools[2]);
                Check(tools[2],tools[3]);Check(tools[3],tools[4]);
                if(chop==0&&fence==0){Check(tools[0],tools[3]);Check(tools[1],tools[3]);}
                for(int i=0;i<2;i++){
                    var wrist=i==0?rig.right.wrist:rig.left.wrist;
                    var anchor=wrist.TransformPoint(-GripOffset(i==0?1:-1));
                    float error=0;
                    if(entry){
                        int side=i==0?-1:1;
                        if(t<=4.4f)error=Distance(anchor,ChefEntrance.Door(side,t)+ChefEntrance.Handle(side));
                        else if(t>=(i==0?10.05f:10.29f))error=Distance(anchor,i==0?first.position:other.position);
                    }
                    else if(WallAway(fence,i==0)==0&&(swap<=1.26f||swap>=12.74f))error=Distance(anchor,i==0?r.position:l.position);
                    else if(ex.hold>.9999f&&!(mood==Mood.Furious&&i==1&&swap>3.04f&&swap<7))
                        error=Distance(anchor,i==0?ex.pan+PanGrip:ex.board+ex.rotation*BoardGrip);
                    worst=Max(error,worst);
                    if(error>.045f)Issue(i==0?"right hand detached":"left hand detached");
                }
            }
            bool quick=Array.IndexOf(System.Environment.GetCommandLineArgs(),"-quickKitchen")>=0;
            void Sweep(string action,float duration,Vector3 target=default,Mood mood=Mood.Calm){
                float yaw=Clamp(-Atan2(target.x,26-target.z)*Rad2Deg,-50,50);
                for(int i=0;i<=RoundToInt(duration*20);i+=quick?4:1){
                    float t=i*.05f;
                    Sample(action,t,action.StartsWith("cut")?t:0,action.StartsWith("wall")?t:0,
                        action.StartsWith("swap")?t:0,target,mood,yaw);
                }
            }
            if(Array.IndexOf(System.Environment.GetCommandLineArgs(),"-entranceOnly")<0){
                ReviewExhibit();
            }
            Sweep("intro",ChefEntrance.Duration);
            for(int i=0;i<160;i+=quick?4:1){
                float t=3.77f+i/120f;
                Sample("intro",t,0,0,0,zero,Mood.Calm,0);
            }
            void ReviewExhibit(){
                Sweep("wall",FenceDuration);
                foreach(int x in new[]{-1,1})foreach(int z in new[]{-1,1})foreach(int y in new[]{-1,1})
                    Sweep($"wall{x}/{z}/{y}",FenceDuration,new Vector3(.65f*x,2*y,.65f*z));
                foreach(float start in new[]{4.34f,6.75f}){
                    for(int i=0;i<=100;i+=quick?4:1){
                        float t=start+i/120f;
                        Sample("wall let go",t,0,t,0,zero,Mood.Calm,0);
                    }
                }
                foreach(float contact in new[]{First,Second}){
                    for(int i=-36;i<=18;i+=quick?4:1){
                        float t=contact+i/120f;
                        Sample("strike",t,0,t,0,zero,Mood.Calm,0);
                    }
                }
                foreach(Mood mood in Enum.GetValues(typeof(Mood)))Sweep("swap"+mood,SwapDuration,default,mood);
                // The closest pass is when the thumb clears the heel of the knife.
                for(int i=0;i<=54;i+=quick?4:1){
                    float t=1.17f+i/120f;
                    Sample("release",t,0,0,t,zero,Mood.Calm,0);
                }
                for(int i=0;i<60;i+=quick?4:1){
                    float t=3.01f+i/120f;
                    Sample("throw",t,0,0,t,zero,Mood.Furious,0);
                }
                foreach(float x in new[]{-17.9f,-9,0,9,17.9f})
                    foreach(float z in new[]{-11.9f,0,11.9f})Sweep($"cut{x}/{z}",ChopDuration,new Vector3(x,0,z));
            }
            foreach(var p in errors)Debug.Log($"CLEARANCE {p.Key}: {p.Value.count}, {p.Value.begin:F2}-{p.Value.end:F2}");
            Debug.Log($"CLEARANCE samples={samples} groups={errors.Count} gripError={worst:F4}");
            if(errors.Count>0)throw new InvalidOperationException("Unexpected kitchen mesh contacts");
        }
    }
}
