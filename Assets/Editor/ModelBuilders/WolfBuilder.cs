using UnityEditor;
using UnityEngine;

namespace Boxsand.EditorTools
{
    public static class WolfBuilder
    {
        const int Coat=0x817b70,Saddle=0x514f4d,Shadow=0x37373a,Guard=0x66635e,
            Cream=0xcfc1a6,Fawn=0xa99a82,Mask=0x91897a;
        static Vector3 V(float x,float y,float z)=>new(x,y,z);

        public static void Bake()
        {
            const string file="Assets/Art/Wolf.asset";
            var host=new GameObject("Wolf");
            try{
                var b=new Sculpt(host.transform,Mask);
                var hips=b.Joint("Hips",host.transform,V(0,63,-31));
                var chest=b.Joint("Chest",hips,V(0,1,31));
                var head=b.Joint("Head",chest,V(0,21,54));
                var tail=b.Joint("Tail",hips,V(0,6,-12));
                var tip=b.Joint("Brush",tail,V(0,-19,-28));
                b.Use(hips);
                b.Loft(Coat,12,(-16,6,8,1),(-9,13,14,0),(4,15,16,0),(26,13,13,1),(43,12,15,0));
                b.Loft(Guard,10,(-15,4,4,5),(-5,12,9,7),(24,12,8,8),(43,9,7,10));
                b.Use(chest);
                b.Loft(Coat,12,(-14,12,12,0),(4,15,17,0),(25,18,21,0),(39,15,19,2),(48,6,11,4));
                b.Loft(Saddle,12,(-19,6,3,11),(1,12,7,11),(23,17,12,13),(39,12,11,13));
                b.Form(Guard,12,(-12,10,11,32),(0,20,19,30),(12,21,22,29),(24,16,20,35),(32,11,14,42),(33,8,10,47));
                b.Form(Cream,10,(-21,2,3,36),(-10,11,9,39),(4,16,11,41),(18,12,11,46),(23,8,9,49));
                for(int i=0;i<2;i++){
                    int s=i*2-1;
                    b.Use(chest);
                    b.Pole(Fawn,V(s*10,10,43),V(s*14,-11,33),8,1);
                    b.Pole(Guard,V(s*13,17,35),V(s*21,0,18),8,1);
                    b.Pole(Saddle,V(s*9,22,35),V(s*13,18,6),8,.4f);
                    b.Pole(Guard,V(s*8,26,38),V(s*10,27,16),6,.5f);
                    Face(b,head,s);
                    Limb(b,chest,true,s);
                    Limb(b,hips,false,s);
                }
                b.Use(head);
                // A single unbroken clay surface. The brow folds into the bridge.
                b.Loft(Mask,20,(-13,6,7,1),(-8,12,12,1),(0,14.5f,13.7f,1),(6,14,12.7f,1),
                    (10,12.8f,11,.6f),(13,10,8,-1),(16,8.3f,6.4f,-2.6f),(21,7,5.4f,-3.2f),
                    (25,6,4.8f,-3.2f),(27,4.7f,3.7f,-3),(28,2.5f,2,-3));
                b.Use(tail);
                b.Loft(Guard,10,(-34,8,8,-22),(-20,10,12,-11),(-6,9,9,-2),(4,6,6,0));
                b.Use(tip);
                b.Loft(Coat,10,(-29,5,6,-16),(-17,10,11,-12),(-6,11,11,-5),(5,7,7,3));
                b.Loft(Shadow,9,(-40,.6f,.7f,-18),(-29,6,7,-17),(-17,8,9,-13));
                var saved=AssetDatabase.LoadAssetAtPath<Mesh>(file);
                var mesh=b.Finish(saved);
                mesh.name="Wolf";
                if(saved)EditorUtility.SetDirty(saved);
                else AssetDatabase.CreateAsset(mesh,file);
                var skin=host.AddComponent<SkinnedMeshRenderer>();
                skin.sharedMesh=mesh;
                skin.bones=b.bones.ToArray();
                skin.rootBone=host.transform;
                skin.sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Goblins/Palette.mat");
                skin.localBounds=new Bounds(V(0,.6f,0),V(1.9f,1.95f,2.7f));
                if(!skin.sharedMaterial||!PrefabUtility.SaveAsPrefabAsset(host,"Assets/Resources/Characters/Wolf.prefab"))
                    throw new System.InvalidOperationException("Wolf bake failed");
                AssetDatabase.SaveAssets();
                Debug.Log($"WOLF baked {mesh.vertexCount} vertices, {b.bones.Count} bones");
            }finally{Object.DestroyImmediate(host);}
        }

        static void Face(Sculpt b,Transform head,int s)
        {
            b.Use(head);
            b.Pole(Mask,V(s*8,-2,4),V(s*18,-10,-7),7,.6f);
            b.Pole(Mask,V(s*9,2,1),V(s*19,-4,-9),7,.7f);
            b.Use(b.Joint(s<0?"Ear L":"Ear R",head,V(s*9,9,-1)));
            b.Form(Saddle,7,(-4,7,6,0),(3,7,5,0),(10,4,3,-1),(16,.6f,.7f,-2));
            b.Form(Guard,7,(1,4,2,4),(6,3,1,3),(13,.35f,.6f,0));
        }

        static void Limb(Sculpt b,Transform trunk,bool front,int s)
        {
            string side=s<0?" L":" R";
            var upper=b.Joint((front?"Shoulder":"Hip")+side,trunk,V(s*11,front?2:0,front?30:0));
            var lower=b.Joint((front?"Elbow":"Knee")+side,upper,V(0,front?-30:-29,0));
            var hock=b.Joint((front?"Wrist":"Hock")+side,lower,V(0,front?-26:-28,0));
            var paw=b.Joint((front?"Forepaw":"Hindpaw")+side,hock,V(0,front?-11:-16,0));
            b.Use(upper);
            b.Form(front?Guard:Coat,10,(-32,4,5,0),(-23,7,9,0),(-10,front?8:10,front?11:14,0),(3,8,11,0),(9,4,6,0));
            b.Use(lower);
            b.Pole(front?Coat:Fawn,V(0,2,0),V(0,-27,0),6,3.6f);
            b.Oval(Fawn,V(0,-14,0),V(5,10,5),0,0,7);
            b.Use(hock);
            b.Oval(Fawn,Vector3.zero,V(4.2f,5,4.3f),0,0,7);
            b.Pole(Cream,V(0,0,0),V(0,front?-11:-16,0),3.8f,4.2f,8);
            b.Use(paw);
            b.Form(Cream,9,(-4,5,8,3),(-1,5.6f,8.5f,3),(3,4,6,1),(5,3,3,0));
            for(int j=-1;j<=1;j++)b.Oval(Guard,V(j*2.6f,-2,10),V(1,1,1.6f),0,0,6);
        }
    }
}
