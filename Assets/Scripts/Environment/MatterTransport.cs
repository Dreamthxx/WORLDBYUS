using Boxsand.Magic;
using UnityEngine;
using static Boxsand.Environment.TerrainVolume;

namespace Boxsand.Environment
{
    public sealed partial class ElementSurface
    {
        internal float GravityAt(Vector3 p)=>Time.time<reverseUntil &&
            (p-reverseAt).sqrMagnitude<reverseSquare ? gravityScale : 1;

        // Use the actual impact position. Back up along the incoming ray only
        // far enough to clear the voxelised wall. Pool spells still fill a bed.
        public bool SplashAt(Vector3 at,Vector3 forward,float radius)
        {
            Vector3 dir=forward.normalized;
            int units=Mathf.RoundToInt(118*Mathf.PI*radius*radius/(Size*Size));
            for(int k=0;k<6;k++)
            {
                Vector3 p=at-dir*(.055f+k*Size);
                var c=Grid(p);
                if(!Valid(c) || !Open(Id(c)))continue;
                var a=Create(Medium.Water,18);
                a.Velocity=dir*3.1f+Vector3.up*1.5f;
                if(Deposit(p,radius,a,units,true)==0)continue;
                fire.Douse(p,radius);
                terrain.Sound.HitAt(Reaction.Splash,p,.88f);
                fx.Spray(p,19,3.5f);
                return true;
            }
            return false;
        }

        // Integrate subcell displacement and sweep one face at a time.
        // Empty-cell hops preserve state. Mixing and pressure use Move below.
        int Advect(int i,Vector3 v,float bounce)
        {
            var a=sites[i];
            var offset=a.Remainder+v*(Tick/Size);
            int j=i;
            for(int pass=0;pass<5;pass++)
            {
                bool any=false;
                for(int axis=0;axis<3;axis++)
                {
                    float distance=offset[axis];
                    if(Mathf.Abs(distance)<.5f)continue;
                    int sign=distance>0?1:-1;
                    int next=j+Steps[axis]*sign;
                    if(!Open(next) || sites[next].fill!=0 || a.Solid && OccupiedByPlayer(next))
                    {
                        if(a.Liquid && Mathf.Abs(v[axis])>3 && (i+tick)%7==0)
                            fx.Spray(At(j),4,Mathf.Min(4,Mathf.Abs(v[axis])*.46f));
                        if(Mathf.Abs(v[axis])>2 && a.Solid && a.kind!=Medium.Sand)
                            terrain.Sound.HitAt(Reaction.Rubble,At(j),.21f);
                        v[axis]=Mathf.Abs(v[axis])>2?-bounce*v[axis]:0;
                        offset[axis]=0;
                        continue;
                    }
                    offset[axis]-=sign;
                    j=next;
                    any=true;
                }
                if(!any)break;
            }
            a.Velocity=v;
            a.Remainder=offset;
            if(i!=j)
            {
                a.moved=(ushort)tick;
                Set(i,default);
                Set(j,a);
                if(a.kind==Medium.Water && !a.drop && a.fill>32 && (j+tick)%6==0)
                    terrain.Sound.Feed(Bed.Flow,At(j),a.fill*.0014f);
            }
            else sites[i]=a;
            return j;
        }

        // Vertical free fall is integrated once for a contiguous stack. Without
        // this, each cell would wait for its neighbour and split a falling blob
        // into horizontal slices. Move front to back to preserve every unit.
        bool FallingColumn(int i,int down,float gravity)
        {
            ref var origin=ref sites[i];
            if(origin.kind!=Medium.Water || origin.dx!=0 || origin.dz!=0 || origin.drop ||
               origin.drag!=0 || origin.burn!=0 || origin.degrees>40)return false;
            int lead=i,back=i;
            while(PartOfColumn(lead+down))lead+=down;
            if(sites[lead+down].fill!=0 || !Open(lead+down))return false;
            while(PartOfColumn(back-down))back-=down;
            if(lead==back)return false;
            var first=sites[lead];
            float speed=Mathf.Clamp(first.dy*.125f-9.81f*gravity*Tick,-14,14);
            float shift=first.ry*.01f+speed*Tick/Size;
            int cells=Mathf.RoundToInt(shift);
            if(cells*down<0)return false;
            int steps=0;
            while(steps<Mathf.Abs(cells))
            {
                int j=lead+(steps+1)*down;
                if(!Open(j) || sites[j].fill!=0)break;
                steps++;
            }
            int move=steps*down;
            for(int j=lead;;j-=down)
            {
                var a=sites[j];
                a.Velocity=Vector3.up*speed;
                a.Remainder=Vector3.up*(steps==Mathf.Abs(cells)?shift-cells:0);
                a.moved=(ushort)tick;
                if(move==0){sites[j]=a;Wake(j);}
                else {Set(j,default);Set(j+move,a);}
                if(j==back)break;
            }
            if(move!=0 && (lead+tick)%6==0)terrain.Sound.Feed(Bed.Flow,At(lead+move),.21f);
            return true;
        }

        bool PartOfColumn(int i)
        {
            ref var a=ref sites[i];
            return a.fill!=0 && a.kind==Medium.Water && a.dx==0 && a.dz==0 && a.moved!=(ushort)tick &&
                !a.drop && a.held<=now && a.drag==0 && a.burn==0 && a.degrees<=40 && a.degrees>freezingPoint;
        }

        void Transport(int i)
        {
            var a=sites[i];
            if(a.film)
            {
                if(!grid.cells[i-Row].Solid)Set(i,default);
                return;
            }
            bool grain=a.kind is Medium.Sand or Medium.Powder;
            ref readonly var rule=ref MatterRules.Get(a.kind);
            float gravity=GravityAt(At(i));
            int down=gravity<0?Row:-Row;
            if(FallingColumn(i,down,gravity))return;
            int below=i+down;
            bool free=Open(below) && sites[below].fill==0;
            var v=a.Velocity;
            // A frozen bridge can stay attached to its bank. Detached ice
            // remains buoyant when the cell below contains water.
            if(a.kind==Medium.Ice && v==Vector3.zero && gravity==1)
            {
                foreach(int axis in Horizontal)
                    if(grid.cells[i+axis].Solid || sites[i+axis].kind==Medium.Ice && sites[i+axis].fill>0 && grid.cells[i+axis-Row].Solid)return;
            }
            if(free || v.y*gravity>0)v.y-=9.81f*gravity*Tick;
            else if(Mathf.Abs(v.y)>.01f)
            {
                if(a.Liquid && Mathf.Abs(v.y)>2.8f && (i+tick)%5==0)
                    fx.Spray(At(i),5,2.3f);
                v.y=Mathf.Abs(v.y)>2?-v.y*rule.rebound:0;
            }
            float drag=a.drag!=0?.46f:free?.99f:1-rule.friction;
            v.x=Mathf.MoveTowards(v.x*drag,0,.08f);
            v.z=Mathf.MoveTowards(v.z*drag,0,.08f);
            v.y=Mathf.Clamp(v.y,-14,14);
            if(a.drag!=0 || a.kind==Medium.Lava)v.y=Mathf.Clamp(v.y,-1.3f,1.3f);
            if(Advect(i,v,rule.rebound)!=i)return;
            a=sites[i];
            if(free || a.dx!=0 || a.dy!=0 || a.dz!=0)Wake(i);
            if(free || Mathf.Abs(a.Velocity.y)>1)return;
            if(a.drop){sites[i].drop=false;water.Dirty(Coords(i));}
            int start=(i*17+tick+(i>>6))&3;
            if(a.Solid)
            {
                if(sites[below].fill!=0 && sites[below].Liquid && rule.density>MatterRules.Get(sites[below].kind).density &&
                    !OccupiedByPlayer(below) && Move(i,below,Capacity))return;
                if(!grain)return;
                for(int k=0;k<4;k++)
                {
                    int j=i+Horizontal[(start+k)&3];
                    if(Open(j) && sites[j].fill==0 && !OccupiedByPlayer(j+down) && Move(i,j+down,Capacity))return;
                }
                return;
            }
            int cap=a.drag>0?10:a.kind==Medium.Lava?18:a.kind==Medium.Oil?78:255;
            if(Move(i,below,cap) && (sites[i].fill==0 || sites[i].kind!=a.kind || cap<255))return;
            float head=-1;
            for(int k=0;k<4;k++)
            {
                int axis=Horizontal[(start+k)&3],j=i+axis;
                if(!Open(j))continue;
                var b=sites[j];
                if(b.fill>0 && b.kind!=a.kind && !b.Gas)continue;
                int left=sites[i].fill;
                if(left==0)return;
                if(b.fill==Capacity)continue;
                if(head<0)head=Head(i,down,a.kind);
                float dh=head-(b.fill==0?0:Head(j,down,a.kind));
                bool exit=b.fill==0 && Open(j+down) && sites[j+down].fill<245;
                if(dh<=(b.fill==0?.205f:.025f) && !exit)continue;
                int amount=exit?Mathf.Max(40,left*3/4):Mathf.CeilToInt(dh*Capacity*.31f);
                if(!Move(i,j,Mathf.Min(cap,Mathf.Min(left,amount))))continue;
                if(b.fill==0 && sites[j].Liquid && (dh>1 || exit))
                {
                    // Shallow hydrostatic head approximation, capped at 12 cells.
                    float speed=Mathf.Sqrt(2*9.81f*Size*Mathf.Max(.35f,dh))*(1-rule.friction);
                    sites[j].Velocity=sites[j].Velocity+(At(j)-At(i))*(speed/Size);
                }
                head=-1;
            }
        }

        float Head(int i,int down,Medium m)
        {
            float h=0;
            for(int k=0;k<12;k++,i-=down)
            {
                var s=sites[i];
                if(s.fill==0 || s.kind!=m)break;
                h+=s.fill/255f;
                if(s.fill<245)break;
            }
            return h;
        }

        // Local pressure is proportional to gas concentration and temperature.
        // Diffusion redistributes the same units; expansion never creates gas.
        void Diffuse(int i)
        {
            var a=sites[i];
            var v=a.Velocity*.87f;
            v.y+=Mathf.Clamp(.18f+(a.degrees-20)*.003f,.04f,.65f)*GravityAt(At(i));
            if(Advect(i,v,0)!=i)return;
            if(a.fill<10 || (tick+i)%2!=0)return;
            float temp=Mathf.Clamp((a.degrees+273)/293f,.45f,4);
            int start=(i+tick/2)%6;
            for(int k=0;k<6;k++)
            {
                int d=Faces[(k+start)%6],j=i+d;
                var b=sites[j];
                if(!Open(j) || b.fill!=0 && b.kind!=a.kind)continue;
                float gap=a.fill*temp-b.fill*Mathf.Clamp((b.degrees+273)/293f,.45f,4);
                if(gap<12)continue;
                int send=Mathf.Min(a.fill/2,Mathf.CeilToInt(gap*.22f));
                if(!Move(i,j,send))continue;
                sites[j].Velocity+=(At(j)-At(i))*(Mathf.Min(2,gap*.006f)/Size);
                break;
            }
        }
    }
}
