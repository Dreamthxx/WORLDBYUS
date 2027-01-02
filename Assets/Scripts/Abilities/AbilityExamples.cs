namespace Boxsand.Magic
{
    internal static partial class AbilityExamples
    {
        internal static SpellRecipe SurfaceGate()=>Make("지상 포탈","지하에서 10초간 열린 문으로 걸어 들어가면 지상으로 이동합니다. 앞이 좁으면 발밑에서 발동합니다. F로 취소.","active",SurfaceCode,Aspect.Neutral);
        internal const string SurfaceCode=@"-- emblem: orbit
local gx,gy,gz,tx,ty,tz
function exit_at(x,y,z)
 local base=datum()
 local h,m=column(x,z,base+64,base+3)
 if h and h>y+1 and m~='Wood' and space_free(x,h,z,1,2.4,1) then
  tx=x ty=h tz=z
 end
end
function on_cast()
 local x,y,z=player()
 local a,b,c=initial_forward()
 if abs(a)+abs(c)<0.01 then a,b,c=basis(0,0,0,1) end
 a,b,c=normalize(a,0,c)
 gx=x+2*a gy=y gz=z+2*c
 if not space_free(gx,gy+.25,gz,.9,1.7,.9) then
  gx=x gy=y gz=z
 end
 exit_at(x,y,z)
 if not ty then exit_at(x+3,y,z) end
 if not ty then exit_at(x-3,y,z) end
 if not ty then finish() return end
 cast_motion('GroundCast')
 local gate=shape(gx,gy+1.1,gz,'ring',1.7,.12,2.4,'Neutral',10,0)
 rotate(gate,90,atan2(a,c)*57.29578,0)
end
function on_tick(dt,t)
 if not ty or t>=10 then finish() return end
 local x,y,z=player()
 if t<.4 or distance(x,y,z,gx,gy,gz)>.85 then return end
 local h=column(tx,tz,ty+3,ty-1)
 if h and abs(h-ty)<.1 and space_free(tx,ty,tz,1,2.4,1) then
  warp(tx,ty+.2,tz)
 end
 finish()
end
function on_signal() finish() end";
        internal static SpellRecipe TimberBolt()=>Make("벌목 번개","58m 안의 나무나 목재를 조준합니다. 번개가 떨어지면 충돌점 주변도 함께 파괴됩니다.","active",
@"-- emblem: bolt
function on_cast()
 local x,y,z=muzzle()
 local a,b,c=aim_from(x,y,z)
 local i,j,k,nx,ny,nz,h,kind,material=ray(x,y,z,a,b,c,58)
 if kind~='world' or material~='Wood' then finish() return end
 cast_motion('Fire')
 local u,v,w=player()
 local top=min(8, max(0,59-distance(u,v,w,i,j,k)))
 emit(i,j,k,0,1,0,'spark:inward','violet','white',24,6,0.09,0.32,40,0,210)
 after(0.32,function()
  line(i,j+top,k,i,j,k,0.15,'Storm')
  blast(i,j,k,1.35,'Storm')
  emit(i,j,k,0,1,0,'chip:fountain','wood','ink',26,6,0.115,0.72,45,-5,80)
  emit(i,j,k,nx,ny,nz,'needle:burst','white','violet',18,6,0.09,0.38,65,-3,100)
 end)
end",Aspect.Storm);
        internal static SpellRecipe SustainedBeam()=>Make("빛줄기","좌클릭을 누르는 동안 조준점을 따라 빛줄기를 유지합니다. 최대 8초.","active",
            "function on_cast() channel_beam(0.19,'Sun',8) end",Aspect.Sun);
        internal const string Seed=@"function on_cast()
  local x,y,z=origin()
  local dx,dy,dz=forward()
  bolt(x,y,z,dx,dy,dz,18,0.23,5,'Void','Straight')
end
function on_hit(x,y,z)
  local ring=shape(x,y,z,'ring',3,0.08,3,'Void',3,85)
  every(0.25,11,function(t,left)
    draw(x,y,z,3,3)
    local r=0.5+left*0.21
    resize(ring,r,0.08,r)
    line(x+cos(t*8)*r,y+0.4,z+sin(t*8)*r,x,y,z,0.06,'Void')
  end)
  after(2.9,function() alter(x,y,z,2.3,'Cool',-42) end)
  after(3,function() blast(x,y,z,2.5,'Void') end)
end";
        internal static SpellRecipe Make(string title,string description,string mode,string lua,Aspect color)
        {
            var s=new SpellRecipe(title){description=description,mode=mode,lua=lua,version=1};
            // Icon metadata only. Lua bodies never execute this as a rune graph.
            s.Add(Rune.Bolt).aspect=color;
            return s;
        }
        internal static SpellRecipe Sentry()=>Make("서리 포탑 · 수호대","체력 80의 포탑을 세웁니다. 파괴되거나 60m 밖으로 벗어날 때까지 적을 추적합니다.","active",
@"-- icon: 4e 59 b9 ce 4e / 79 66 83 b5 99 / 95 d2 e4 b7
function on_cast()
 local x,y,z=player()
 local dx,dy,dz=forward()
 dx,dy,dz=normalize(dx,0,dz)
 local tower=spawn(x+dx*2.5,y,z+dz*2.5,'turret',80,0,'Frost',1.4)
 arm(tower,24,0.8,32,'Frost')
end",Aspect.Frost);

        internal static SpellRecipe Veil()=>Make("서리 분신 연계","분신을 남기고 1.5초간 은신합니다. 두 차례 회전 공격을 합니다. 고블린은 현재 밀려납니다.","active",
@"-- icon: 78 43 18 4d 78 / 98 c3 f8 cd 98 / 15 52 a2 / 6e be eb
local cx,cy,cz,decoy
local function sweep(x,y,z)
 local ring=shape(x,y+0.55,z,'ring',3.8,0.13,3.8,'Frost',0.48,170)
 shade(ring,0.48,0.69,0.78,0.48)
 strike(x,y+0.6,z,2.3,'Frost')
 lift(x,y,z,2.5,4)
end
local function turn()
 spin(0,540,1.33)
 if durability(decoy)>0 then spin(decoy,540,1.33) end
 local x,y,z=player()
 sweep(x,y,z)
 if durability(decoy)>0 then sweep(cx,cy,cz) end
end
function on_cast()
 cx,cy,cz=player()
 state('visibility',0,1.5)
 state('noise',0,1.5)
 decoy=spawn(cx,cy,cz,'decoy',36,3.5,'Frost',3)
 local dx,dy,dz=forward()
 dash(dx,0,dz,6)
 after(0.2,turn)
 after(1.9,turn)
end",Aspect.Frost);

        internal static SpellRecipe Gravity()=>Make("중력의 씨앗","돌과 물을 끌어당기고 얼린 뒤 폭발합니다.","active","-- icon: 8e 2b 26 62 c3 e8 bb 7b 58 85 a8 / 8e de\n"+Seed,Aspect.Void);
    }
}
