using UnityEditor;
using UnityEngine;

namespace Boxsand.EditorTools
{
    // All offsets are in centimetres, as in Sculpt. One shared palette and one draw per coat.
    public static class GrazerBuilder
    {
        const int Russet=0xa77c58,Honey=0xbd9470,Chestnut=0x795641,Bib=0xdfc8a5,
            Horn=0x765e49,Tine=0xb29975,Hoof=0x423a38,Face=0xb68a65;
        const int Fur=0x94867c,Flank=0x80746f,Mist=0xc2b4a4,Tuft=0xe0d5c4,
            Inside=0xb18b83,Clay=0xa79a8b,Tip=0x574f50;
        static Vector3 V(float x,float y,float z)=>new(x,y,z);

        public static void Bake()
        {
            Save("Deer",false);
            Save("Rabbit",true);
            AssetDatabase.SaveAssets();
        }

        static void Save(string name,bool rabbit)
        {
            var host=new GameObject(name);
            try{
                var b=new Sculpt(host.transform,rabbit?Clay:Face);
                var hips=b.Joint("Hips",host.transform,rabbit?V(0,20,-10):V(0,103,-38));
                var chest=b.Joint("Chest",hips,rabbit?V(0,-1,10):V(0,-1,38));
                var neck=b.Joint("Neck",chest,rabbit?V(0,3,10):V(0,7,38));
                var head=b.Joint("Head",neck,rabbit?V(0,6.5f,6):V(0,44,25));
                var tail=b.Joint("Tail",hips,rabbit?V(0,1,-11):V(0,10,-19));
                if(rabbit)Rabbit(b,hips,chest,neck,head,tail);
                else Deer(b,hips,chest,neck,head,tail);
                for(int i=0;i<4;i++)Limb(b,i<2?chest:hips,i<2,i%2*2-1,rabbit);
                var file="Assets/Art/"+name+".asset";
                var saved=AssetDatabase.LoadAssetAtPath<Mesh>(file);
                var mesh=b.Finish(saved);
                mesh.name=name;
                if(saved)EditorUtility.SetDirty(saved);
                else AssetDatabase.CreateAsset(mesh,file);
                var skin=host.AddComponent<SkinnedMeshRenderer>();
                skin.sharedMesh=mesh;
                skin.bones=b.bones.ToArray();
                skin.rootBone=host.transform;
                skin.sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Goblins/Palette.mat");
                skin.localBounds=rabbit?new Bounds(V(0,.23f,0),V(.78f,.76f,.91f)):
                    new Bounds(V(0,1,0),V(3.4f,2.85f,3.6f));
                HerbivoreView.RestPose(host.transform,rabbit);
                if(!skin.sharedMaterial||!PrefabUtility.SaveAsPrefabAsset(host,"Assets/Resources/Characters/"+name+".prefab"))
                    throw new System.InvalidOperationException(name+" bake failed");
                Debug.Log($"GRAZER {name} {mesh.vertexCount} vertices, {mesh.triangles.Length/3} triangles, {b.bones.Count} bones");
            }finally{Object.DestroyImmediate(host);}
        }

        static void Deer(Sculpt b,Transform hips,Transform chest,Transform neck,Transform head,Transform tail)
        {
            b.Use(hips);
            b.Loft(Russet,16,(-22,6,9,1),(-16,16,18,1),(-5,21,22,0),(8,22,23,0),
                (23,20,20,0),(42,19,19,-1),(55,13,15,0));
            b.Loft(Bib,12,(-23,6,8,-1),(-19,14,14,-2),(-14,16,13,-5),(-6,12,9,-7));
            b.Use(chest);
            b.Loft(Russet,16,(-19,16,16,0),(-6,20,21,0),(16,22,25,-1),
                (32,21,27,-1),(45,17,23,0),(52,10,15,1),(54,4,8,2));
            b.Loft(Honey,12,(-25,7,3,-16),(-8,13,5,-17),(14,14,7,-20),(31,14,6,-21),(44,6,4,-17));
            b.Use(neck);
            b.Form(Russet,14,(-20,12,15,-4),(-3,18,21,-2),(10,17,20,1),
                (23,13,16,9),(37,10,12,18),(49,9,10,25));
            b.Form(Bib,12,(-20,3,3,13),(-1,11,7,16),(17,10,7,18),(34,8,7,24),(42,7,6,30));
            b.Use(head);
            b.Loft(Face,18,(-12,5,7,3),(-8,10,12,2),(0,12,14,2),(7,11,12,1),
                (13,9,9,-2),(19,7,7,-6),(26,6,5.6f,-8),(29,5,4.6f,-8),(30,3,2.8f,-8));
            for(int s=-1;s<=1;s+=2){
                b.Use(head);
                // Swept beams, forward brow tines and a forked crown.
                Vector3 P(float x,float y,float z)=>V(x*s,y,z);
                var a=P(6,11,0);var c=P(13,23,-3);var d=P(24,32,-12);
                var e=P(30,43,-18);var g=P(30,54,-20);
                b.Pole(Horn,a,c,3.5f,2.8f);
                b.Pole(Horn,c,d,3,2.5f);
                b.Pole(Horn,d,e,2.6f,2.1f);
                b.Pole(Horn,e,g,2.2f,1.4f);
                b.Pole(Tine,g,P(26,64,-18),1.55f,.18f);
                void Fork(Vector3 p,Vector3 mid,Vector3 tip){
                    b.Pole(Horn,p,mid,2.1f,1.4f,7);
                    b.Pole(Tine,mid,tip,1.46f,.15f,7);
                }
                Fork(c,P(14,29,6),P(12,39,12));
                Fork(d,P(22,42,-3),P(19,52,-1));
                Fork(e,P(37,51,-12),P(40,61,-8));
                b.Use(b.Joint(s<0?"Ear L":"Ear R",head,P(9,7,-4)));
                b.Form(Chestnut,10,(-3,3,2,0),(4,5,3,0),(12,5.3f,2.6f,-1),(18,3.4f,1.7f,-1),(23,.5f,.4f,0));
                b.Form(Bib,8,(2,1,1,2),(9,3.8f,1,1.4f),(15,3,1,1),(21,.3f,.4f,.5f));
            }
            b.Use(tail);
            b.Form(Honey,10,(-21,1,1,-10),(-14,6,4,-9),(-3,6,5,-4),(4,3,3,0));
            b.Pole(Bib,V(0,-4,-2),V(0,-23,-10),5,.5f);
        }

        static void Rabbit(Sculpt b,Transform hips,Transform chest,Transform neck,Transform head,Transform tail)
        {
            b.Use(hips);
            b.Loft(Fur,16,(-14,4,6,-2),(-12,8,10,-1),(-7,11,13,-1),
                (0,12,14,-1),(8,11,13,-2),(16,8,9,-3),(21,5,6,-2));
            b.Use(chest);
            b.Loft(Fur,14,(-5,10,10,0),(3,10.8f,11.7f,-1),(10,9,10.5f,-1),(16,6,7,-1),(18,3,4,0));
            b.Form(Mist,12,(-12,3,5,4),(-9,8,10,7),(-2,8.5f,8,11),(7,6,6,12),(10,5,4,13));
            b.Use(neck);
            b.Form(Fur,12,(-7,7,8,-1),(0,8,8,0),(7,7,7,4),(10,5,5,5));
            b.Use(head);
            b.Loft(Clay,18,(-9,3,5,1),(-6,7,8,1),(-1,9,9,0),(4,9.2f,8,-.5f),
                (8,7.6f,6.2f,-1.4f),(12,5,4,-2.3f),(14,3,2.4f,-2.3f),(14.5f,1.6f,1.5f,-2.2f));
            for(int s=-1;s<=1;s+=2){
                b.Use(b.Joint(s<0?"Ear L":"Ear R",head,V(s*3.8f,6,-3)));
                b.Form(Fur,10,(-2,2,2,0),(4,3.2f,2.3f,0),(13,3.7f,2,-1),
                    (18,3,1.5f,-1),(21,1.7f,1,-.7f),(22,.45f,.4f,-.5f));
                b.Form(Inside,10,(1,.5f,.5f,2),(6,2.1f,.65f,1.65f),(13,2.7f,.7f,.65f),(18,2,.55f,.34f),(20,.4f,.3f,.35f));
                b.Form(Tip,9,(18,3.05f,1.58f,-1),(21,1.8f,1.1f,-.7f),(22.4f,.55f,.45f,-.6f));
            }
            b.Use(tail);
            b.Oval(Tuft,V(0,1,-2.5f),V(5.2f,5.7f,5.5f),0,0,12);
        }

        static void Limb(Sculpt b,Transform parent,bool front,int s,bool rabbit)
        {
            string side=s<0?" L":" R";
            var upper=b.Joint((front?"Shoulder":"Hip")+side,parent,rabbit?
                V(s*(front?5:7),front?0:1,front?10:0):V(s*13,front?-1:0,front?35:0));
            var lower=b.Joint((front?"Elbow":"Knee")+side,upper,V(0,rabbit?(front?-9:-13.5f):(front?-35:-40),0));
            var ankle=b.Joint((front?"Wrist":"Hock")+side,lower,V(0,rabbit?(front?-8:-13):(front?-36:-37),0));
            var foot=b.Joint((front?"Forepaw":"Hindpaw")+side,ankle,V(0,rabbit?(front?-4.5f:-10):(front?-30:-32),0));
            b.Use(upper);
            if(rabbit){
                if(front)b.Form(Fur,10,(-11,2.5f,3,0),(-7,3.2f,4,0),(0,4.2f,5,0),(4,2,3,0));
                else b.Form(Flank,12,(-16,3,4,0),(-13,5,6,0),(-7,6.8f,8.5f,0),(0,6.5f,8,0),(7,4.5f,5,0),(9,2,2,0));
                b.Use(lower);
                b.Pole(front?Mist:Fur,V(0,1,0),V(0,front?-9:-14,0),front?2.8f:4.5f,front?1.9f:2.6f);
                b.Use(ankle);
                b.Pole(Mist,V(0,.8f,0),V(0,front?-4.5f:-10,0),front?1.9f:2.6f,2.1f);
                b.Use(foot);
                b.Oval(Tuft,V(0,0,front?1.6f:2.5f),V(2.7f,2.1f,front?4.3f:5.4f));
                return;
            }
            b.Form(Russet,12,(-39,4,5,0),(-29,7,10,0),(-14,front?8:11,front?12:16,0),
                (0,front?9:11,front?13:15,0),(12,7,10,0),(17,3,5,0));
            b.Use(lower);
            b.Form(Honey,10,(-39,3,3.5f,0),(-34,3.4f,3.8f,0),(-28,2.8f,3.3f,0),(-14,4,5,0),(-3,5.4f,6.6f,0),(4,4,5,0));
            b.Use(ankle);
            b.Form(Chestnut,9,(-33,3.3f,3.2f,0),(-27,3,3,0),(-20,2.2f,2.5f,0),(-6,2.6f,2.8f,0),(0,3.6f,4.3f,0),(4,3,3,0));
            b.Use(foot);
            b.Form(Hoof,10,(-5,4.2f,6,2),(-3,4.4f,6.2f,2),(3,3.4f,4.1f,0),(5,3,3.4f,0));
        }
    }
}
