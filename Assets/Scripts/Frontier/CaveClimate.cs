using static System.Math;

namespace Boxsand.Frontier
{
    internal sealed partial class Geology
    {
        internal struct CaveField
        {
            internal float moisture,heat,hardness,sky,waterTemp;
            internal bool lava;
            internal float Temperature(float y)
            {
                float rock=12+Clamp(-y*.041f,0,23)+heat*(12+Clamp((-y-310)*.16f,0,30));
                return rock-moisture*(4+6*heat);
            }
            internal string Name=>lava?"용암못":waterTemp>=40?"온천":sky>.22f?"빛 드는 굴":
                heat>.73f?"지열 지대":moisture>.72f?"습한 굴":hardness>.72f?"단단한 암반":
                moisture<.29f?"마른 굴":"돌굴";
        }

        // A shared deep fault crosses several beds. Individual beds have
        // different permeability and a slightly different fault trace.
        void Fault(double x,double z,int level,out float fault,out float recharge)
        {
            double u=x+.43*z+level*3.7,v=z-.43*x-level*2.5;
            float line=Noise(u/126,v/178,Seed+730)+.16f*Noise(u/39,v/52,Seed+731);
            fault=Smooth(1-Abs(line)*4.3f);
            recharge=Clamp(.49f+.49f*Noise(u/108,v/82,Seed+732)+
                .28f*Noise(x/43,z/54,Seed+level*87+61),0,1);
        }
        CaveField Erode(in Column c,int level,float above,in MeadowBasin.Section surface,
            double cx,double cz,float basin,float rock,float bend,
            ref float floor,ref float roof,ref float wall,ref float spire,ref float radius)
        {
            Fault(c.x+c.warp,c.z-c.warp,level,out var fault,out var wet);
            float hardness=Clamp(.51f+.42f*Noise(c.x/64,c.z/58,Seed+level*87+62)+.13f*rock-.15f*fault,0,1);
            float sky=0;
            if(level==1){
                wet=Mix(wet,surface.moisture,.48f);
                hardness=Mix(hardness,surface.rock,.23f);
                sky=Smooth((9-above)/11)*Clamp(1.25f-.019f*surface.bed,.32f,1);
            }
            float depth=Smooth((level-1)/11f);
            float heat=Clamp(.04f+.38f*depth+.77f*fault-.21f*wet,0,1);
            float moisture=Clamp(wet+.19f*(.6f-hardness)-.38f*heat+.13f*bend,0,1);
            float wash=moisture*(1-hardness);
            float h=DepthBands.Centre(level);
            floor=Clamp(floor+2.7f*(hardness-.46f)-4*wash,h-20,h+3);
            roof=Min(h+19,roof+3*wash);
            wall+=12*wash-6*(hardness-.45f);
            spire+=3.6f*wash-2.5f*(hardness-.45f);

            // Sample the reservoir once at its centre so a pool cannot be
            // half water and half lava. Only its immediate banks inherit the heat.
            var field=new CaveField{sky=sky,hardness=hardness,heat=heat,moisture=moisture};
            if(basin>30){radius=-6;return field;}
            Fault(cx,cz,level,out var vent,out var supply);
            bool volcanic=DepthBands.OfLevel(level)==DepthZone.Volcanic;
            bool magma=volcanic&&(vent>.32f||supply<.67f);
            bool spring=!volcanic&&vent>.79f&&supply>.31f;
            if(magma)radius*=.79f+.53f*vent;
            else if(supply<.24f)radius=-6;
            else radius=Min(14,radius*(.48f+.81f*supply));
            if(radius<0)return field;
            float shore=Smooth((radius+10-basin)/10);
            field.moisture=Mix(moisture,magma?0:1,shore);
            field.heat=Mix(heat,magma?1:spring?.92f:.03f,shore);
            field.lava=magma&&basin<radius;
            if(basin<radius)field.waterTemp=magma?1180:spring?43+19*vent:12+7*depth+6*(1-supply);
            return field;
        }
    }
}
