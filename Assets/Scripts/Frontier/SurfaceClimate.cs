using System.Collections.Generic;
using UnityEngine;
using static System.Math;
using static Boxsand.Frontier.Grid;
using static Boxsand.Frontier.MeadowBasin;

namespace Boxsand.Frontier
{
    internal sealed partial class Geology
    {
        // Heights are compressed for traversal. Thermal stores the equivalent
        // temperature at lake level. Wetter ground moderates the regional range.
        internal static float Air(in Section s,float y)=>s.thermal-.36f*(y-Lake);
        internal string StartingArea()
        {
            var feet=Cell(Region(0,0).Landing(this,out _));
            return LandscapeName(SurfaceField(Landscape(feet.x,feet.z)));
        }
        internal static string LandscapeName(in Section s)
        {
            if(s.bed<Lake)return "물길";
            if(s.rock>.57f)return "바위산";
            if(s.moisture>.74f&&s.bed<Lake+2.6f)return "갈대 습지";
            if(s.woodland>.42f)return Air(s,s.bed)<12?"침엽수림":"혼합림";
            if(s.bed>33)return "고지 초원";
            return s.moisture<.29f?"마른 들판":"초원";
        }
        // No tile coordinates enter the watershed, slope or vegetation equations.
        // The long wavelength contour is the river centreline; wetter hollows
        // widen it, and the second contour cuts smaller tributaries through it.
        internal Section SurfaceField(in Column c)
        {
            double x=c.x,z=c.z;
            float N(double a,double b,int salt)=>Noise(a,b,unchecked(Seed+salt));
            float turn=N(x/103,z/103,401)*29+c.warp*1.15f;
            double u=x+turn+N(x/39,z/39,402)*5;
            double v=z+N(x/138,z/138,403)*32-c.warp*1.15f;
            float land=N(u/410,v/410,404);
            float hills=N(u/74,v/74,405);
            float fold=N(u/210,v/210,406);
            float ridge=1-Abs(fold+.12f*hills);
            float belt=Smooth((land+.21f)*1.48f);
            float mountain=belt*Smooth((ridge-.32f)*1.57f);
            float windward=N((u-67)/210,v/210,406);
            float shadow=belt*Max(0,Abs(fold)-Abs(windward));
            float rain=Clamp(.49f+.46f*N(u/308,v/308,407)+.18f*hills-.74f*shadow,0,1);
            float erosion=Smooth((rain-.24f)*1.55f);
            float stone=Smooth((mountain-.34f)*1.60f);
            float crag=N(u/19,v/19,408);
            float relief=5+5.4f*land+hills*4.5f+1.7f*crag+c.warp*.68f;
            float baseTemp=18+N(u/369,v/369,413)*8.2f;
            float frost=Smooth((12-baseTemp+mountain*5)/10);
            relief+=mountain*(26+crag*(1.65f+1.34f*frost)+.86f*c.warp-4*erosion);
            // Worn terraces on exposed slopes, rolling shoulders elsewhere.
            float shelf=relief/3.8f;
            float tier=(float)Floor(shelf);
            relief=Mix(relief,3.8f*(tier+Smooth((shelf-tier-.19f)*1.61f)),stone*.65f);
            // Rotate independent drainage fields so the valleys do not share the grid axes.
            double channelX=.8660254*u+.5*v,channelZ=.8660254*v-.5*u;
            float channel=Abs(N(channelX/159,channelZ/159,410)+.055f*crag)*109-2.25f-3.6f*rain;
            float feeder=Abs(N((u-.71*v)/110,(v+.71*u)/110,411))*68-1.68f+Max(0,.61f-rain)*32+mountain*14;
            float lake=(N(u/93,v/93,412)+.73f-.31f*rain)*63+mountain*43;
            float bank=Min(channel,Min(feeder,lake))+c.rough*.59f;
            float plain=Max(.69f,relief)+c.rough*(.52f+stone*.48f);
            float shore=Clamp(bank*.52f,-3.15f,1.24f);
            float rise=Smooth(bank/(19+mountain*28+rain*13));
            float bed=Lake+Mix(shore,plain,rise);
            float near=1-Smooth(Max(0,bank)/19);
            float exposure=Clamp(stone*rise+.18f*Max(0,crag)+.14f*(1-rain),0,1);
            float wet=Clamp(rain+near*.45f-.29f*exposure-.11f*Max(0,land),0,1);
            float temp=Mix(baseTemp,16,near*.45f);
            float age=N(u/47,v/47,414);
            float chill=Smooth((10-temp+.36f*(bed-Lake))/12);
            float soil=Clamp(.23f+.87f*wet+.21f*age-.46f*exposure-.2f*chill-1.48f*Max(0,wet-.85f),0,1);
            float stand=.53f*N(u/176,v/176,415)+.36f*age+.28f*N(u/16,v/16,416);
            float forest=Smooth((stand+soil*.78f-.12f)*1.45f)*(1-.51f*exposure);
            // Independent, irregular sinkholes. Keep a dry collar to retain water.
            int ix=(int)Floor((x+64)/128),iz=(int)Floor((z+64)/128);
            float gap=12;
            if(Hash(ix,iz,Seed+417)<.14f){
                double dx=x-ix*128-Hash(ix,iz,Seed+418)*46;
                double dz=z-iz*128-Hash(ix,iz,Seed+419)*46;
                gap=Max(Dist(dx+c.warp,dz*.78)-4.2f+c.rough,6-bank);
            }
            return new Section{climate=true,weight=1,bed=bed,cliff=10,arch=12,trail=12,
                rift=gap,thermal=temp,moisture=wet,soil=soil,woodland=forest,rock=exposure,bank=bank};
        }
    }

    internal enum Species { Oak, Pine, Birch, Willow, Snag, Elder, Sapling }

    internal sealed partial class Valley
    {
        // One jittered candidate per 8 m square. The valley now only owns
        // lookup data. Positions, probabilities and species use world keys.
        readonly ushort[] trees;
        CrownSite[] GrowWild(Geology map)
        {
            var list=new List<CrownSite>();
            for(int j=0;j<16;j++)for(int i=0;i<16;i++){
                int ix=x*16+i-8,iz=z*16+j-6;
                float PickTree(int salt)=>Geology.Hash(ix,iz,unchecked(seed+salt));
                int a=ix*16+8+(int)Round(PickTree(430)*5.32f);
                int b=iz*16+8+(int)Round(PickTree(431)*5.32f);
                var s=map.SurfaceField(map.Landscape(a,b));
                float chance=.012f+.73f*s.woodland+.043f*s.soil;
                if(s.bank<4&&s.moisture>.57f)chance+=.19f;
                if(s.bed<Lake+.36f||s.rift<2.4f||PickTree(432)+1>2*chance)continue;
                float slope=0;
                foreach(var d in Faces){
                    if(d.y!=0)continue;
                    var q=map.SurfaceField(map.Landscape(a+d.x*2,b+d.z*2));
                    slope=Max(slope,Abs(q.bed-s.bed));
                }
                if(slope>.78f)continue;
                float m=PickTree(433);
                float warmth=Geology.Air(s,s.bed)+3*PickTree(434);
                var type=m<-.947f||s.soil<.16f?Species.Snag:
                    m<-.65f?Species.Sapling:
                    s.bank<4.8f&&s.moisture>.52f&&warmth>10&&m<.47f?Species.Willow:
                    warmth<13.6f||s.rock>.51f?Species.Pine:
                    m>.84f&&s.soil>.58f?Species.Elder:
                    m<-.12f||warmth<14?Species.Birch:Species.Oak;
                float size=type switch{
                    Species.Sapling=>.62f,Species.Elder=>1.36f,
                    Species.Birch=>.91f,Species.Pine=>1.08f,Species.Snag=>.88f,_=>1
                };
                size*=1+.19f*PickTree(435);
                var tree=new MeadowBasin.Tree((a+.5f)*Step,(b+.5f)*Step,size);
                var site=new CrownSite(tree,18+(int)((1+PickTree(436))*1304),s.bed,type);
                trees[i+16*j]=(ushort)(list.Count+1);
                list.Add(site);
            }
            return list.ToArray();
        }
        Section WildShape(in Geology.Column c)
        {
            var s=weather.SurfaceField(c);
            int i=((int)Floor(c.x/8)+8)&15,j=((int)Floor(c.z/8)+6)&15;
            int index=trees[i+16*j]-1;
            if(index<0)return s;
            var t=grove[index].tree;
            float dx=(float)(t.x-c.x),dz=(float)(t.z-c.z);
            float radius=.56f*t.size-Len(dx,dz);
            if(radius>0){s.trunkRadius=radius;s.treeHeight=4.6f*t.size;s.birch=grove[index].species==Species.Birch;}
            return s;
        }
        static Vector3 WildLanding(Geology map,out float yaw)
        {
            float best=float.MaxValue;
            var selected=Vector3Int.zero;
            var facing=Vector2.up;
            // Score dry shoulders near the origin. Expand only if the origin
            // lies inside a wide lake or a steep mountain.
            for(int ring=0;ring<=96;ring++){
                if(ring>=10&&best<float.MaxValue)break;
                for(int i=-ring;i<=ring;i++)for(int j=-ring;j<=ring;j++){
                    if(Max(Abs(i),Abs(j))!=ring)continue;
                    // Jitter within each search square so unrelated seeds do not
                    // keep selecting the same grid intersections.
                    int x=i*8+(int)Round(3*Geology.Hash(i,j,map.Seed+461));
                    int z=j*8+(int)Round(3*Geology.Hash(i,j,map.Seed+462));
                    var m=map.Layer(map.Landscape(x,z),0).meadow;
                    if(m.rift<5||m.bed<Lake+1.1f||m.trunkRadius>0)continue;
                    float rating=.11f*ring+Min(28,Abs(m.bank-7))*.09f+.04f*Abs(m.bed-18);
                    if(rating>=best)continue;
                    var p=new Vector3Int(x,(int)Ceiling(m.bed*Units-.5f)-1,z);
                    var plan=map.sites.At(p,0);
                    if(plan.blocks.Count!=0&&(plan.origin-p).sqrMagnitude<22*22)continue;
                    bool clear=true;
                    var owner=map.At(p);
                    foreach(var tree in owner.grove)
                        if(Sq(tree.tree.x-(x+.5f)*Step)+Sq(tree.tree.z-(z+.5f)*Step)<4){clear=false;break;}
                    if(!clear)continue;
                    float slope=0,low=float.MaxValue;
                    Vector2 heading=Vector2.up;
                    for(int a=-1;a<=1;a++)for(int b=-1;b<=1;b++){
                        var c=map.Layer(map.Landscape(x+a*2,z+b*2),0).meadow;
                        if(c.trunkRadius>0||c.rift<2)clear=false;
                        slope=Max(slope,Abs(c.bed-m.bed));
                        if(a==0&&b==0)continue;
                        var view=map.SurfaceField(map.Landscape(x+a*22,z+b*22));
                        float target=view.bed+Min(view.bank,10)*.3f;
                        if(target<low){low=target;heading=new Vector2(a,b);}
                    }
                    rating+=slope*4;
                    if(!clear||slope>.8f||rating>=best)continue;
                    best=rating;selected=p;facing=heading;
                }
            }
            if(best==float.MaxValue)throw new System.InvalidOperationException("No reachable dry spawn");
            yaw=Mathf.Atan2(facing.x,facing.y)*Mathf.Rad2Deg;
            return Center(selected)+Vector3.up*1.35f;
        }
    }
}
