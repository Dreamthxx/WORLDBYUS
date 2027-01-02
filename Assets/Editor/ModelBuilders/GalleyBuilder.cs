using UnityEngine;
using UnityEditor;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;

namespace Boxsand.EditorTools
{
    internal static class GalleyBuilder
    {
        const int Iron=0x343945, Rim=0xb69160, Oak=0x64483b, Stone=0x565e69, Copper=0x986449;
        static readonly Quaternion Q=Quaternion.identity;
        static Vector3 V(float x,float y,float z)=>new(x,y,z);
        internal static Material Paint(string name,int surface)
        {
            string path="Assets/Art/Galley/"+name+".mat";
            var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!mat){
                mat=new Material(Resources.Load<Shader>("Galley"));
                AssetDatabase.CreateAsset(mat,path);
            }
            mat.SetFloat("_Surface",surface);
            return mat;
        }
        internal static void Bake()
        {
            var room=new GameObject("Galley");
            try{
                Mesh Save(string name,KitchenMesh m,int kind){
                    var node=new GameObject(name).transform;
                    node.SetParent(room.transform,false);
                    return m.Save(node,name,Paint(name,kind));
                }
                Save("Hall",Hall(),0);
                Save("Passage",Passage(),7);
                foreach(int s in new[]{-1,1}){
                    string name=s<0?"Door L":"Door R";
                    Save(name,Door(s),8);
                    room.transform.Find(name).localPosition=ChefEntrance.Door(s,0);
                }
                Save("Board",Board(),1);
                var cuts=Paint("Split wood",9);
                for(int i=0;i<3;i++){
                    var node=new GameObject("Cut "+i).transform;
                    node.SetParent(room.transform.Find("Board"),false);
                    Split(i).Save(node,node.name,cuts);
                    node.GetComponent<Renderer>().enabled=false;
                }
                Save("Wok",Wok(),2);
                Save("Range",Range(),5);
                room.transform.Find("Range").SetParent(room.transform.Find("Wok"),false);
                room.transform.Find("Wok").localPosition=left*ChefMotion.RailLength+down*3.9f;
                Save("Cleaver",Knife(),3);
                Save("Splinters",Splinters(),6);
                var chef=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ChefBuilder.Path),room.transform);
                chef.transform.SetLocalPositionAndRotation(ChefMotion.Station,Quaternion.Euler(0,180,0));
                chef.transform.localScale=ChefMotion.Scale*one;
                if(!PrefabUtility.SaveAsPrefabAsset(room,"Assets/Resources/Galley.prefab"))
                    throw new System.Exception("Kitchen prefab");
            }finally{Object.DestroyImmediate(room);}
        }

        // In blade coordinates the heel and tip sit at x=4 and x=20.
        // Taper each break into the grain and catch light on its torn lip.
        static KitchenMesh Split(int variant)
        {
            var m=new KitchenMesh();
            var rng=new System.Random(137+variant);
            float R()=>(float)rng.NextDouble();
            void Tear(Vector3 p,Vector3 dir,float width,int count,bool fork){
                var n=Cross(up,dir.normalized);
                float w=width;
                for(int j=1;j<=count;j++){
                    var q=p+dir*(.58f+.8f*R())+n*((R()-.5f)*(fork?1.15f:.24f));
                    float next=width*(1-j/(float)count)*(.8f+.47f*R());
                    m.Face(0x321c18,p-n*w,p+n*w,q+n*next,q-n*next);
                    m.Face(0xcf945e,p+n*w,p+n*(w*1.46f),q+n*(next*1.46f),q+n*next);
                    if(fork&&j==2)Tear(q,dir*.47f+n*(R()>.5f?.47f:-.47f),w*.61f,3,false);
                    p=q;w=next;
                }
            }
            Tear(right*12,right,.24f,10,false);
            Tear(right*12,left,.24f,10,false);
            for(int j=0;j<9;j++){
                var p=right*(4+j*1.96f+R())+down*.002f;
                Tear(p,V(R()*1.6f-.8f,0,(j%2==0?1:-1)*(.48f+R()*.4f)),.085f+.08f*R(),4+rng.Next(4),true);
            }
            return m;
        }

        static KitchenMesh Board()
        {
            var m=new KitchenMesh();
            m.Box(0x6a4838,V(0,-1.4f,0),V(36,1.9f,24),1.45f);
            int[] shades={0xb79169,0xb18b65,0xb58d69,0xaf8763,0xb9906b};
            var rng=new System.Random(42);
            float Rand()=> (float)rng.NextDouble();
            for(int i=0;i<12;i++){
                float z=i*2-11;
                m.Box(shades[i%5],V(0,-.24f,z),V(i==0||i==11?35.2f:36,.48f,1.982f),.22f);
                for(int j=0;j<12;j++){
                    float x=Rand()*30-15;
                    var p=V(x,.004f,z+Rand()*1.74f-.87f);
                    var tip=right*Min(17-x,Rand()*6+.8f);
                    m.Face(0x9e7757,p,p+tip*.36f+forward*.015f,p+tip,p+tip*.32f-back*.004f);
                }
            }
            // The old gouges converge on the chopping station.
            for(int i=0;i<62;i++){
                var p=V(Rand()*16-12,.009f+i*.0001f,Rand()*11-4);
                var q=Quaternion.Euler(0,22+Rand()*60,0);
                var a=q*right*(1+Rand()*5);
                var b=q*forward*(.013f+Rand()*.042f);
                m.Face(0x775444,p-a,p+b,p+a,p-b*.28f);
                m.Face(0xd0a981,p-a,p-b*.28f,p+a,p-b);
            }
            for(int s=-1;s<=1;s+=2){
                m.Box(0x493333,V(s*17.45f,-1.47f,0),V(1.3f,1.28f,21),.38f);
                m.Box(Oak,V(s*19,-1.14f,4),V(5,1.45f,4),.51f);
                for(int z=-9;z<=9;z+=3)m.Rod(Rim,V(s*17.9f,-1.5f,z),V(s*18.24f,-1.5f,z),.2f);
            }
            SideBar(m,ChefMotion.BoardGrip,11.8f,-1.72f);
            // Sparse grains of salt at the edge of the block.
            for(int i=0;i<98;i++){
                float x=Rand()*32-16,z=Rand()*21-10.5f;
                if(Abs(x)<12&&Abs(z)<8)continue;
                float r=.04f+.23f*Rand();
                m.Box(0xddd4bb,V(x,r*.35f,z),one*r,.06f,360*Rand());
            }
            // A butcher block carriage, separate from the iron range.
            m.Box(0x453631,V(0,-3,0),V(37.4f,1.34f,25),.75f);
            for(int s=-1;s<=1;s+=2){
                m.Box(Oak,V(0,-5.32f,s*10),V(36,3.5f,2.1f),.36f);
                m.Box(Iron,V(0,-7.31f,s*10),V(37,.45f,1.5f),.13f);
                for(int x=-15;x<=15;x+=5)
                    m.Rod(Copper,V(x,-5.35f,s*11),V(x,-5.35f,s*11.19f),.24f,-1,8);
            }
            return m;
        }

        // Shared tint keeps all vertices of each chip on the same trajectory.
        static KitchenMesh Splinters()
        {
            var m=new KitchenMesh();
            var rng=new System.Random(614);
            float R()=>(float)rng.NextDouble();
            for(int i=0;i<38;i++){
                int tint=0x95633b+rng.Next(64)*0x010101;
                m.Box(tint,V(4.3f+15.4f*R(),.04f,(i%2==0?1:-1)*(.23f+.18f*R())),
                    V(.11f+.45f*R(),.04f+.1f*R(),.05f+.12f*R()),0,R()*160);
            }
            return m;
        }
        static KitchenMesh Knife()
        {
            var m=new KitchenMesh();
            m.Rod(0x432e29,V(-3.94f,0,0),V(4,0,0),.96f,.77f,12);
            foreach(float x in new[]{-3.97f,-3.48f,2.83f,3.62f})
                m.Rod(Rim,V(x,0,0),V(x+.34f,0,0),1);
            // Thick spine, curved toe and a separate ground edge.
            for(int s=-1;s<=1;s+=2){
                float z=.43f*s;
                var a=V(4,1,z);var b=V(22,1,z);var c=V(21,-4.95f,z);var d=V(4,-5.85f,z);
                m.Face(0x777f85,a,b,c,d);
                m.Face(0x565965,a,b,b+up*.27f+back*z*.24f,a+up*.27f+back*z*.24f);
                m.Face(0xadb4ad,d,c,V(20,-6.65f,0),V(4,-7,0));
                m.Face(0xdee0ce,V(4,-6.85f,z*.24f),V(20,-6.5f,z*.24f),V(20,-6.65f,0),V(4,-7,0));
                m.Rod(Iron,V(19.8f,-.37f,z),V(19.8f,-.37f,z*1.05f),.62f);
                m.Rod(0x373d45,V(6,-.25f,z),V(6,-.25f,z*1.04f),.57f,.57f,4);
                m.Rod(Rim,V(6,-.25f,z),V(6,-.25f,z*1.1f),.3f,.3f,4);
            }
            m.Box(0x9ea4a3,V(13,1.319f,0),V(18,.1f,.655f));
            m.Face(Iron,V(22,1,.43f),V(22,1,-.43f),V(21,-4.95f,-.43f),V(21,-4.95f,.43f));
            m.Face(Iron,V(4,1,.43f),V(4,1,-.43f),V(4,-5.85f,-.43f),V(4,-5.85f,.43f));
            return m;
        }
        static KitchenMesh Wok()
        {
            var m=new KitchenMesh();
            m.Turn(0x515764,zero,Q,64,false,(3,17,17,0),(1.1f,13,13,0),(.22f,10,10,0),(0,7,7,0));
            // Only close the floor. A cap at the lip would conceal the player in the bowl.
            m.Rod(0x515764,down*.86f,zero,7,7,64);
            m.Turn(Iron,zero,Q,64,false,(-1,7,7,0),(-.54f,11,11,0),(1,14.6f,14.6f,0),(3,17.5f,17.5f,0));
            m.Turn(0x998068,zero,Q,64,false,(2.7f,17.48f,17.48f,0),(3.1f,17.61f,17.61f,0),(3.34f,17.25f,17.25f,0),(3,16.98f,16.98f,0));
            SideBar(m,ChefMotion.PanGrip,16.1f,2.6f);
            return m;
        }
        static void SideBar(KitchenMesh m,Vector3 handle,float z,float y)
        {
            var d=right*5.5f;
            m.Rod(Oak,handle-d,handle+d,1,1,16);
            foreach(int s in new[]{-1,1}){
                var grip=handle+d*s;
                var corner=V(grip.x,y,grip.z);
                m.Rod(Iron,V(grip.x,y,z),corner,.62f);
                m.Rod(Iron,corner-down*.32f,grip,.62f);
                m.Rod(Rim,grip-right*.55f,grip+right*.55f,1.13f);
            }
        }

        // The door leaves retract behind the masonry. Keep a real passage
        // through the back wall for the cook, including his toque and elbows.
        static KitchenMesh Passage()
        {
            var m=new KitchenMesh();
            for(int s=-1;s<=1;s+=2){
                m.Box(Stone,V(75*s,9,75),V(54,134,6),.4f);
                m.Box(Oak,V(49.4f*s,14,70),V(4,125,5),.65f);
                m.Box(Copper,V(47.6f*s,14,67.3f),V(.75f,125,.75f),.15f);
                for(int y=-24;y<74;y+=12){
                    m.Box(Rim,V(49.4f*s,y,70),V(4.8f,1.3f,6),.3f);
                }
                // Tall pools of furnace light behind the entrance.
                m.Box(0x503e36,V(53*s,4,117),V(5,120,55));
                for(int j=0;j<4;j++){
                    float x=s*(6+j*12);
                    m.Box(0xebb77a,V(x,19,141),V(8,68,1),.75f);
                    m.Box(Oak,V(x,22,140),V(.7f,69,1));
                    for(int k=0;k<5;k++)m.Box(Iron,V(x,k*12-5,140),V(8,.68f,1));
                }
            }
            m.Box(0x433436,V(0,7,144),V(107,133,3));
            m.Box(Stone,V(0,85,75),V(96,18,6));
            m.Box(Oak,V(0,76.4f,70),V(104,4,6),.45f);
            m.Box(Copper,V(0,74.6f,66.9f),V(103,.8f,.6f));
            return m;
        }

        static KitchenMesh Door(int s)
        {
            var m=new KitchenMesh();
            m.Box(0x49362e,V(24*s,12,0),V(47.8f,127,3),.25f);
            int[] planks={0x754d38,0x694432,0x724a35,0x664633};
            for(int j=0;j<8;j++){
                float x=s*(3.1f+5.98f*j);
                m.Box(planks[j%4],V(x,12,-1.6f),V(5.88f,127,1),.25f);
                m.Box(0x452f27,V(x+1.3f*s,12,-2.11f),V(.12f,22+j*2,.08f));
            }
            foreach(int h in new[]{-26,1,33,49,69}){
                m.Box(Iron,V(s*24,h,-2.3f),V(47.7f,2.6f,.8f),.18f);
                for(int i=2;i<47;i+=6)m.Rod(Copper,V(s*i,h,-2.6f),V(s*i,h,-3),.48f,.42f,8);
            }
            m.Box(0x473732,V(s*1.2f,12,-2.7f),V(2,127,1.2f),.18f);
            m.Box(Rim,V(s*.46f,12,-3.32f),V(.19f,126,.12f));
            m.Box(Iron,V(s*9,15,-2.4f),V(6,10,1.4f),.8f);
            m.Rod(Copper,V(s*9,16,-3),V(s*9,16,-4),2.3f,2.1f,8);
            for(int i=0;i<16;i++){
                Vector3 At(int k)=>V(s*9+3*Sin(k*PI/8),13.6f+3*Cos(k*PI/8),-4.35f);
                m.Rod(Rim,At(i),At(i+1),.43f);
            }
            // The two horizontal pulls on the corridor side fit the gloves.
            var grip=ChefEntrance.Handle(s);
            m.Rod(Oak,grip-left*5.6f,grip+left*5.6f,1);
            foreach(int d in new[]{-1,1}){
                var at=grip+right*d*5.35f;
                m.Rod(Iron,at,at+back*5.6f,.65f);
            }
            return m;
        }

        static KitchenMesh Hall()
        {
            var m=new KitchenMesh();
            m.Box(Iron,V(0,17,36),V(205,158,226));
            m.Box(0x463e3c,V(0,-11.61f,-14),V(143,8,79),2);
            // Slots behind the two carriages, outside their entire rail travel.
            foreach(int s in new[]{-1,1}){
                var block=ChefMotion.Rack(s)+right*(s*13);
                block.y=-7.55f;
                m.Box(Oak,block,V(21,4,4.4f),.38f);
                foreach(int lip in new[]{-1,1}){
                    m.Box(0x94704c,block+up*2.4f+forward*(1.46f*lip),V(21,.94f,1.5f),.18f);
                    m.Box(Copper,block+right*(lip*9.15f),V(.66f,3.95f,4.52f),.08f);
                }
            }
            // Dressed stone courses, timber ribs and narrow leaded lights.
            for(int s=-1;s<=1;s+=2){
                for(int i=-4;i<=4;i++){
                    float x=17*i;
                    if(s>0)continue;
                    m.Box(Stone,V(x,12,s*74),V(16.88f,130,4),.35f);
                    m.Box(0x404555,V(x-8,12,s*70),V(2.6f,119,6),.5f);
                    m.Box(Oak,V(s*78,10,x),V(8,121,4),.6f);
                    if(Abs(i)!=2)continue;
                    m.Box(0xbfc5b8,V(x,32,s*71),V(11,39,1));
                    foreach(float dx in new[]{-5.55f,-1.8f,1.8f,5.55f})
                        m.Box(Iron,V(x+dx,32,s*70),V(.58f,40,1.6f));
                    for(int j=0;j<6;j++)m.Box(Iron,V(x,13+7.6f*j,s*70),V(11,.64f,1.8f));
                }
                for(int i=-2;i<=2;i++){
                    m.Box(Oak,V(0,81,30*i),V(163,6,5),.7f);
                    m.Rod(Oak,V(s*78,24,30*i),V(s*42,61,30*i),2.8f,-1,8);
                }
                const float shelfHeight=12;
                m.Box(Oak,V(s*66,shelfHeight,0),V(22,2.3f,134),.52f);
                m.Box(Rim,V(s*54.9f,shelfHeight,0),V(.4f,.35f,131));
                for(int i=-4;i<=4;i++){
                    float x=s*(61+i%2*4);
                    var p=V(x,shelfHeight+1.15f,14*i);
                    float h=8+2*Sin(i);
                    m.Turn(i%2==0?0x687675:0xb1a48c,p,Q,14,true,(0,3,3,0),(1,4,4,0),
                        (h*.61f,4.5f,4.5f,0),(h*.83f,2,2,0),(h,2.42f,2.42f,0));
                    m.Rod(Oak,p+up*h,p+up*(h+.68f),2.25f);
                }
                m.Rod(Rim,V(s*56,37,46),V(s*68,37,46),.46f);
                for(int i=0;i<2;i++){
                    var p=V(s*(58+i*10),15+Cos(i*3)*5,46);
                    m.Rod(Iron,p,p+up*(37-p.y),.58f);
                    m.Rod(Rim,p+up*7,p+up*8,.8f);
                    m.Rod(Iron,p-forward,p+forward,5,5.3f,24);
                    m.Rod(Copper,p-forward*2,p-forward*.9f,4.3f,5,24);
                    m.Rod(0xb47f59,p-forward*2.2f,p-forward*2,3.7f,-1,24);
                }
                // Chimneys, elbows and the big copper stock pots on the back counter.
                for(int i=0;i<3;i++){
                    var p=V(s*(56+i*6),-7,64);
                    var bend=p+up*(42+i*6);
                    m.Rod(Copper,p,bend,1.4f);
                    m.Rod(Copper,bend,bend+right*(s*50),1.4f);
                    m.Oval(Copper,bend,1.6f,1.6f,1.6f);
                    for(int j=0;j<4;j++)m.Rod(Rim,p+up*(10*j),p+up*(10*j+1),1.7f);
                }
                var pot=V(s*39,-4,-32);
                m.Turn(Copper,pot,Q,28,true,(0,6,6,0),(1,8,8,0),(11,8.7f,8.7f,0),(12,9,9,0));
                m.Rod(Iron,pot+up*12,pot+up*14,9.3f,3,28);
                m.Rod(Rim,pot+up*14,pot+up*15.5f,1.8f);
            }
            for(int s=-1;s<=1;s+=2){
                m.Box(Iron,V(0,-7.57f,s*10),V(129,.36f,2),.22f);
                m.Box(0x93877b,V(0,-7.39f,s*10),V(129,.12f,.55f),.08f);
            }
            return m;
        }
        static KitchenMesh Range()
        {
            var m=new KitchenMesh();

            m.Form(Iron,48,(-3.9f,18,18,0),(-3.25f,18,18,0),(-3,17.3f,17.3f,0));
            m.Turn(Copper,zero,Q,48,false,(-3.2f,18,18,0),(-2.8f,18,18,0),(-2.6f,17.5f,17.5f,0));
            for(int i=0;i<36;i++){
                float a=i*10;
                var d=Quaternion.Euler(0,a,0)*forward;
                m.Box(0x242432,d*15-up*1.8f,V(2.5f,2.4f,4),.25f,a);
                m.Box(0xdf8841,d*12-up*1.83f,V(1.9f,2.42f,3),.25f,a);
                m.Box(0x9b4826,d*8-up*1.97f,V(1.2f,2.1f,3),.25f,a);
            }
            return m;
        }
    }
}
