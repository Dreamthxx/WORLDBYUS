using UnityEngine;

namespace Boxsand.Frontier
{
    internal sealed partial class MeadowCover
    {
        // The same crown builder runs on standing and fallen trees. All foliage
        // randomness starts at the individual tree's key, never the chunk's.
        void WildCrown(Vector3 p,float s,Species species)
        {
            float angle=R()*6.28f;
            if(species==Species.Pine){
                var top=p+Up*s*4.7f;
                Limb(p-Up*s*.35f,top,s*.31f,.041f*s);
                for(int i=0;i<9;i++){
                    float width=s*(2.25f-.216f*i);
                    var start=p+Up*s*(i*.641f-.91f);
                    var tip=start+Up*s*(1.51f-.049f*i);
                    var tone=new Vector3(.069f,.195f,.132f)*(.76f+.064f*i);
                    Vector3 Skirt(int j){
                        var d=Dir(angle+(j%12)*.5235988f);
                        return start+d*(width*(j%2==0?.83f:1))+Up*s*(j%2==0?.06f:-.22f);
                    }
                    for(int j=0;j<12;j++){
                        var a=Skirt(j);var b=Skirt(j+1);
                        var shade=tone*(.74f+.46f*R());
                        Face(a,tip,b,shade,.082f);
                        Face(b,start+Up*s*.12f,a,shade*.59f,.048f);
                        if(i<6&&j%3==1){
                            var end=Mix(start,a,.91f);
                            Limb(start+Up*s*.31f,end,s*.091f,.026f*s);
                            Mass(end,width*.25f,s*.29f,width*.24f,shade,.132f);
                        }
                    }
                    angle+=.83f;
                }
                return;
            }
            bool snag=species==Species.Snag,elder=species==Species.Elder;
            bool willow=species==Species.Willow,birch=species==Species.Birch;
            var hue=willow?new Vector3(.211f,.355f,.114f):
                birch?new Vector3(.387f,.456f,.127f):new Vector3(.122f,.263f,.091f);
            var bend=Dir(angle)*s*(elder?.92f:.38f);
            var fork=p+bend+Up*s*(snag?.59f:1.29f);
            Limb(p-Up*s*.71f,fork,s*.38f,s*.156f);
            Limb(fork,fork-bend*.65f+Up*s*(birch?2.91f:1.61f),s*.16f,.035f*s);
            int count=snag?6:willow?12:elder?9:7;
            for(int i=0;i<count;i++){
                var dir=Dir(angle+i*2.4f);
                float width=(elder?2.94f:birch?1.38f:willow?2.37f:1.45f)*(1-.53f*i/count);
                var basePoint=Mix(p-Up*s,fork,i/(float)count);
                var elbow=basePoint+dir*s*width*.52f+Up*s*(.37f+.49f*R());
                var end=p+(dir*width+bend*.32f+Up*(.34f+R()*.66f+(birch?3.04f:1.47f)*i/count))*s;
                Limb(basePoint,elbow,s*(elder?.27f:.17f),s*.099f);
                Limb(elbow,end,s*.12f,s*.045f);
                if(snag){
                    Limb(elbow,elbow+(dir*.26f+Up*(.41f+R()))*s,.066f*s,.016f*s);
                    continue;
                }
                var color=hue*(.72f+.41f*R()+.24f*i/count);
                float radius=s*(elder?1.66f:birch?.95f:1.26f);
                Mass(end,radius,willow?.65f*s:1.12f*s,radius,color,.13f);
                for(int j=0;j<4;j++){
                    var point=end+Dir(j*2.4f+i)*radius*.82f+Up*s*(R()-.35f);
                    Mass(point,radius*.62f,s*.64f,radius*.64f,color*(.77f+.43f*R()),.25f);
                    if(willow&&j%2==0){
                        var head=point+dir*s*.14f;
                        float length=(2.26f+R()*1.72f)*s;
                        Drape(head,length);
                        for(int k=1;k<=5;k++)
                            Mass(head-Up*(k*length*.157f),s*(.42f-k*.045f),length*.156f,
                                s*(.38f-k*.04f),color*(.98f-k*.056f),.45f);
                    }
                }
            }
        }
    }
}
