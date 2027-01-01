namespace Boxsand.Magic
{
    internal static partial class AbilityExamples
    {
        internal static SpellRecipe Hook()=>Make("황동 갈고리","전방에 갈고리를 쏴 맞은 적을 시전자 쪽으로 끌어옵니다. F로 놓습니다.","active",HookCode,Aspect.Wind);
        internal const string HookCode=@"-- icon: 29 73 c3 e7 c9 b7 98 7c 3d 29 / 29 53 / 9a dc
local victim
function on_cast()
 local x,y,z=muzzle()
 local a,b,c=forward()
 bolt(x,y,z,a,b,c,30,0.24,1,'Wind')
end
function on_hit(x,y,z,shot,other)
 local kind,h=contact()
 if kind=='actor' and h==other then victim=h else finish() end
end
function on_tick(dt,t)
 if t>3 then finish() return end
 if not victim then return end
 local x,y,z=locate(victim)
 if not x then finish() return end
 local a,b,c=player()
 local d=distance(a,b+1,c,x,y,z)
 if d<1.6 then velocity(victim,0,0,0) finish() return end
 local v=min(7,(d-1.4)/dt)
 velocity(victim,(a-x)*v/d,(b+1-y)*v/d,(c-z)*v/d)
 line(a,b+1,c,x,y,z,0.045,'Sun')
end
function on_signal() finish() end";

        internal static SpellRecipe Mirror()=>Make("거울 파수꾼","8초간 곁에서 자세를 따라하는 분신을 만듭니다. 다른 마법의 투사체·광선·타격·폭발을 총 12회까지 재현합니다. F로 해제합니다.","active",MirrorCode,Aspect.Wind);
        internal const string MirrorCode=@"-- icon: 27 54 83 b4 d7 cd 88 3d 27 / 83 88 / 65 a5
local h,v
local count=0
function design()
 model(1)
 skin('player',1)
end
function on_cast()
 local x,y,z=player()
 local a,b,c=basis(0,1,0,0)
 h=spawn(x+a*2,y,z+c*2,'decoy',60,8,'Wind',2)
 v=figure(x+a*2,y,z+c*2,1,8,0)
 follow(v,h,0,0,0)
 after(7.95,function() finish() end)
end
function on_tick()
 if stat(h,'alive')==0 then finish() return end
 local a,b,c=basis(0,0,0,1)
 rotate(v,0,atan2(a,c)*57.29578,0)
 local x,y,z=player()
 local i,j,k=locate(h)
 if not i then finish() return end
 local vx,vy,vz=motion(0)
 if stat(0,'grounded')>0 then vy=min(0,(y-j)*20) else vy=vy+(y-j)*6 end
 velocity(h,(x+c*2-i)*6,clamp(vy,-12,12),(z-a*2-k)*6)
end
function on_effect(slot,serial)
 if count>=12 then return end
 count=count+1
 local x,y,z=locate(h)
 if not x then return end
 local key,name,kind=event_info()
 if kind=='strike' or kind=='blast' then
  replay(x,y+0.7,z)
 else
  local u,w,q=muzzle(v)
  if not u then return end
  local a,b,c=aim_from(u,w,q)
  replay(u,w,q,a,b,c)
 end
end
function on_signal() remove(h) finish() end";

        internal static SpellRecipe Scout()=>Make("망치 척후병","7초간 척후병을 부릅니다. 주변의 움직이는 적에게 접근해 망치를 휘두릅니다.","active",@"
-- icon: 18 65 a5 f8 b9 9c 6c 49 18 / 58 79 / b8 99 / 74 82 94
local h
function design()
 model(1)
 skin('goblin',0)
 joint(1,0,0,0,0,0,1,0,-180,180,0,0)
 socket(1,'RightHand',0,0,0)
 band(1,'wood',0,-0.15,0,0,0.62,0,0.024,0.032,8)
 band(1,'brass',0,0.39,0,0,0.47,0,0.048,0.048,8)
 bevel(1,'iron',0,0.56,0,0.32,0.15,0.15,0.026)
 for s=-1,1,2 do
  bevel(1,'brass',s*0.13,0.56,0,0.057,0.175,0.175,0.012)
 end
 joint(2,0,0,0,0,0,1,0,-60,60,0,0)
 socket(2,'Head',0,0.19,0)
 form(2,'iron',12,0,0.152,0.16,0,-0.03,0.065,0.14,0.16,0,-0.04,0.13,0.07,0.08,0,-0.07)
 band(2,'brass',0,0,-0.03,0,0.028,-0.03,0.164,0.158,12)
 oval(2,'jade',0,0.035,0.127,0.056,0.074,0.036,8)
end
function on_cast()
 local x,y,z=player()
 local a,b,c=forward()
 a,b,c=normalize(a,0,c)
 h=spawn(x+a*2.5,y,z+c*2.5,'custom',80,7,'Wind',2,1)
 animate(h,'Walk',1,0)
end
local ready=0
function on_tick(dt,t)
 if stat(h,'alive')==0 then finish() return end
 if t<ready then return end
 local x,y,z=locate(h)
 local e=mobile_target(x,y,z,12)
 if not e then
  velocity(h,0,0,0)
  angular(h,0)
  bone(h,'Head',0,sin(t*3)*18,0)
  return
 end
 bone(h,'Head',0,0,0)
 local X,Y,Z=locate(e)
 local dx,dy,dz=normalize(X-x,0,Z-z)
 local a,b,c=basis(h,0,0,1)
 local angle=atan2(dx*c-dz*a,dx*a+dz*c)*57.29578
 angular(h,clamp(angle*7,-230,230))
 local d=distance(x,0,z,X,0,Z)
 if d>1.18 then
  velocity(h,dx*2.8,0,dz*2.8)
 else
  velocity(h,0,0,0)
  if abs(angle)<16 and t<5.9 then
   angular(h,0)
   ready=t+1.05
   animate(h,'Swing',1,0)
   after(0.58,function()
    if stat(h,'alive')>0 then
     local i,j,k=locate(h)
     local u,v,w=basis(h,0,0,1)
     strike(i+u*0.95,j+0.72,k+w*0.95,0.79,'Wind')
    end
   end)
   after(1,function() animate(h,'Walk',1,0) end)
  end
 end
end",Aspect.Wind);

        internal static SpellRecipe Artillery()=>Make("황동 야포","9초간 야포를 설치합니다. 마우스로 조준하고 좌클릭으로 발사합니다. F로 철거합니다.","active",@"
-- icon: 17 31 97 e3 f6 99 68 / 59 8c 6e 3b 59 / 68 cf
local h
function design()
 model(1)
 hull(1.26,1.05,1.46,0.91)
 bevel(0,'wood',0,0.35,-0.34,0.52,0.24,1.55,0.042,-17,0,0)
 bevel(0,'iron',0,0.16,-1,0.66,0.18,0.32,0.031)
 band(0,'iron',-0.71,0.46,0,0.71,0.46,0,0.075,0.075,8)
 for s=-1,1,2 do
  bevel(0,'wood',s*0.32,0.61,0,0.16,0.61,0.84,0.052)
  bevel(0,'iron',s*0.33,0.88,0,0.19,0.22,0.58,0.028)
  band(0,'brass',s*0.31,0.91,0,s*0.45,0.91,0,0.14,0.14,10)
  band(0,'ink',s*0.45,0.91,0,s*0.47,0.91,0,0.09,0.09,8)
  for j=0,11 do
   local a=j*0.523599
   local y,z=cos(a)*0.412,sin(a)*0.412
   bevel(0,'iron',s*0.56,y+0.46,z,0.166,0.092,0.23,0.013,j*30,0,0)
   block(0,'wood',s*0.56,y*0.866+0.46,z*0.866,0.14,0.06,0.2,j*30,0,0)
   if j%2==0 then
    band(0,'wood',s*0.56,0.46,0,s*0.56,0.46+y*0.9,z*0.9,0.041,0.032,6)
   end
  end
  band(0,'brass',s*0.47,0.46,0,s*0.67,0.46,0,0.137,0.115,10)
  band(0,'ink',s*0.67,0.46,0,s*0.72,0.46,0,0.084,0.084,8)
 end
 joint(1,0,0,0.91,0,0,1,0,-180,180,0,0)
 joint(2,1,0,0.91,0,1,0,0,-50,45,0,0)
 joint(3,2,0,0.91,0,0,1,0,0,0,0,0)
 oval(3,'iron',0,0.91,-0.38,0.55,0.55,0.52,10)
 band(3,'brass',0,0.91,-0.71,0,0.91,-0.57,0.06,0.12,8)
 band(3,'iron',0,0.91,-0.4,0,0.91,0.94,0.28,0.18,12)
 band(3,'brass',0,0.91,-0.43,0,0.91,-0.36,0.296,0.296,12)
 band(3,'brass',0,0.91,0.18,0,0.91,0.25,0.264,0.258,12)
 band(3,'brass',0,0.91,0.81,0,0.91,0.96,0.224,0.242,12)
 band(3,'gold',0,0.91,0.96,0,0.91,1,0.242,0.219,12)
 band(3,'ink',0,0.91,1,0,0.91,1.008,0.154,0.154,12)
 bevel(3,'brass',0,1.18,-0.26,0.14,0.106,0.17,0.015)
end
function on_cast()
 local x,y,z=player()
 local a,b,c=forward()
 a,b,c=normalize(a,0,c)
 h=spawn(x+a*3,y,z+c*3,'custom',120,9,'Fire',2,1)
 capture('primary',1)
end
local ready=0
function on_tick(dt,t)
 if stat(h,'alive')==0 or t>=9 then finish() return end
 local x,y,z=locate(h)
 y=y+0.91
 local a,b,c=aim_from(x,y,z)
 local fx,fy,fz=basis(h,0,0,1)
 local p=clamp(-atan2(b,sqrt(a*a+c*c))*57.29578,-50,45)
 local yaw=atan2(a*fz-c*fx,a*fx+c*fz)*57.29578
 pose(h,1,yaw)
 pose(h,2,p)
 a,b,c=turn(fx,0,fz,0,1,0,yaw)
 a,b,c=turn(a,b,c,c,0,-a,p)
 if input('primary')>0 and t>=ready and t<8 then
  ready=t+1.15
  offset(h,3,0,0,-0.24,0.055)
  after(0.1,function() offset(h,3,0,0,0,0.44) end)
  bolt(x+a*1.05,y+b*1.05,z+c*1.05,a,b,c,33,0.15,1.2,'Fire','Straight')
  emit(x+a,y+b,z+c,a,b,c,'flame','gold','ember',16,6,0.065,0.24,29,-2,70)
 end
end
function on_hit(x,y,z) blast(x,y,z,1.4,'Fire') end
function on_signal() remove(h) finish() end",Aspect.Fire);

        internal static SpellRecipe Crawler()=>Make("황동 전차","W/S 전후진 · A/D 회전 · 좌클릭 조준 사격 · F 하차. 15초 동안 유지됩니다.","active",CrawlerCode,Aspect.Fire);
        internal const string CrawlerCode=@"-- requires: spawn, follow, capture, focus, velocity, angular, pose, bolt
-- icon: 19 2c cc e9 c7 37 19 / 46 52 92 a6 46 / 94 e2 / 49 b9
local h,ready
function design()
 model(1)
 hull(1.94,1.42,2.42,1.21)
 bevel(0,'iron',0,0.49,0,1.53,0.56,2.25,0.115)
 bevel(0,'#64776b',0,0.77,-0.07,1.62,0.23,2.18,0.065)
 bevel(0,'#63766a',0,0.64,1.04,1.55,0.24,0.38,0.044,26,0,0)
 for s=-1,1,2 do
  bevel(0,'ink',s*0.81,0.32,0,0.37,0.62,2.4,0.14)
  bevel(0,'iron',s*0.81,0.66,0,0.41,0.09,2.4,0.034)
  bevel(0,'brass',s*0.64,0.78,1.05,0.21,0.12,0.08,0.025)
  for i=-2,2 do
   band(0,'iron',s*0.96,0.31,i*0.45,s*1.02,0.31,i*0.45,0.21,0.21,10)
   band(0,'#95866c',s*1.02,0.31,i*0.45,s*1.04,0.31,i*0.45,0.12,0.11,8)
   band(0,'ink',s*1.04,0.31,i*0.45,s*1.05,0.31,i*0.45,0.05,0.05,6)
  end
  for i=-4,4 do
   block(0,'#3e4446',s*0.81,0.045,i*0.24,0.393,0.08,0.2)
  end
  for i=-1,1,2 do
   for j=-1,1 do
    block(0,'#42494d',s*0.81,0.32+j*0.18,i*(1.19-0.06*j*j),0.39,0.144,0.08,-i*j*31,0,0)
   end
  end
  bevel(0,'leather',s*0.56,0.75,-1.04,0.33,0.31,0.33,0.04)
  for j=-1,1,2 do
   block(0,'ink',s*0.56+j*0.092,0.75,-1.04,0.042,0.327,0.344)
  end
 end
 for k=0,3 do block(0,'ink',0,0.9,-0.66-k*0.12,0.72,0.04,0.07) end
 joint(1,0,0,1.21,0,0,1,0,-180,180,0,0)
 band(1,'brass',0,0.88,0,0,0.98,0,0.62,0.62,12)
 form(1,'#52695f',12,0.95,0.62,0.66,0,-0.05,1.08,0.72,0.74,0,-0.05,1.3,0.64,0.69,0,-0.07,1.46,0.47,0.5,0,-0.09)
 band(1,'iron',0,1.44,-0.1,0,1.53,-0.1,0.35,0.32,12)
 band(1,'brass',0,1.51,-0.1,0,1.56,-0.1,0.32,0.31,12)
 bevel(1,'ink',0,1.56,-0.1,0.28,0.082,0.12,0.027)
 for s=-1,1,2 do
  bevel(1,'iron',s*0.5,1.18,-0.46,0.23,0.21,0.38,0.043)
  band(1,'brass',s*0.5,1.18,-0.64,s*0.5,1.18,-0.69,0.072,0.064,8)
 end
 joint(2,1,0,1.21,0,1,0,0,-90,90,0,0)
 joint(3,2,0,1.21,0,0,1,0,0,0,0,0)
 band(3,'iron',0,1.21,0.5,0,1.21,0.91,0.22,0.15,10)
 band(3,'brass',0,1.21,0.79,0,1.21,0.91,0.19,0.17,10)
 band(3,'iron',0,1.21,0.87,0,1.21,1.87,0.122,0.09,10)
 band(3,'brass',0,1.21,1.67,0,1.21,1.89,0.14,0.15,10)
 band(3,'ink',0,1.21,1.89,0,1.21,1.91,0.104,0.104,10)
end
function on_cast()
 local x,y,z=player()
 local dx,dy,dz=forward()
 dx,dy,dz=normalize(dx,0,dz)
 h=spawn(x+dx*3,y,z+dz*3,'custom',160,15,'Fire',3,1)
 capture('move',1)
 capture('primary',1)
 follow(0,h,0,0,0)
 focus(h,0,1.95,0)
 state('render',0,15)
 ready=0
end
function on_tick(dt,t)
 if stat(h,'alive')==0 then finish() return end
 local fx,fy,fz=basis(h,0,0,1)
 local v=input('z')*5
 angular(h,input('x')*95)
 velocity(h,fx*v,0,fz*v)
 local x,y,z=locate(h)
 y=y+1.21
 local dx,dy,dz=aim_from(x,y,z)
 pose(h,1,atan2(dx*fz-dz*fx,dx*fx+dz*fz)*57.29577)
 pose(h,2,-atan2(dy,sqrt(dx*dx+dz*dz))*57.29577)
 if input('primary')>0 and t>=ready and t<14 then
  ready=t+1.15
  offset(h,3,0,0,-0.23,0.05)
  after(0.1,function() offset(h,3,0,0,0,0.33) end)
  bolt(x,y,z,dx,dy,dz,36,0.16,1.25,'Fire','Straight')
  emit(x+dx*1.9,y+dy*1.9,z+dz*1.9,dx,dy,dz,'flame','gold','ember',10,5,0.07,0.2,28,-2,60)
 end
end
function on_hit(x,y,z)
 blast(x,y,z,1.55,'Fire')
end
function on_signal()
 remove(h)
 finish()
end
function on_break(id) finish() end";

        internal static SpellRecipe Landing()=>Make("돌개 착지","가볍게 뛰어오른 뒤 착지한 곳에 소용돌이를 일으킵니다. 가까운 적의 시야와 움직임이 둔해집니다.","active",
@"-- icon: 15 65 62 92 95 e5 89 15 / 2a 5c bc ea / 5e be
local landed=0
function on_cast()
 state('gravity',0.56,1.2)
 kick(0,0,9,0)
 local x,y,z=player()
 emit(x,y+0.08,z,0,1,0,'flake','gold','mist',12,2,0.05,0.55,70,-4,100)
end
function on_land()
 if landed==1 or now()>13.5 then return end
 landed=1
 local x,y,z=player()
 local m=sample(x,y-0.06,z)
 if m=='Water' then flow(x,y,z,2,0,6,0) end
 local enemy=target(x,y,z,5)
 if enemy then
  affect(enemy,'speed',0.4,1.4)
  affect(enemy,'sight',0.25,1.4)
 end
 for j=0,2 do
  ribbon(x,y+0.1,z,0,1,0,1.3+j*0.27,j*120,192,0.12,1.1,300,0.5,0.6,'jade','mist')
 end
 emit(x,y+0.12,z,0,1,0,'vortex','jade','gold',34,3.4,0.055,1.25,70,-1,360)
 every(0.15,6,function()
  field(x,y+0.4,z,5,0,0,0,-2.8,4,0.18,14)
 end)
end",Aspect.Wind);

        internal static SpellRecipe Ballista()=>Make("비취 노포","황동 활대와 청록 촉을 조립해 체력 85의 자동 석궁을 세웁니다.","active",
@"-- icon: 1a 44 86 c4 ea / 1a 8c ea / 82 8e / 54 81 b4
function design()
 model(1)
 hull(0.94,1.48,0.98,1.42)
 band(0,'ink',0,0,0,0,0.12,0,0.46,0.45,8)
 band(0,'brass',0,0.12,0,0,0.18,0,0.46,0.4,8)
 band(0,'wood',0,0.18,0,0,0.95,0,0.31,0.21,8)
 symmetry(4,0)
 band(0,'iron',0.47,0.07,0,0.2,0.71,0,0.115,0.08,4)
 band(0,'gold',0.45,0.1,0,0.424,0.17,0,0.126,0.12,4)
 symmetry(1,0)
 band(0,'brass',0,0.74,0,0,0.81,0,0.29,0.29,8)
 band(0,'ink',0,0.91,0,0,1,0,0.32,0.32,10)
 band(0,'brass',0,1,0,0,1.08,0,0.32,0.24,10)
 band(0,'wood',0,1.17,-0.93,0,1.17,0.74,0.21,0.15,6,0.82)
 band(0,'iron',0,1.17,-0.94,0,1.17,-0.74,0.23,0.225,6)
 band(0,'brass',0,1.17,-0.93,0,1.17,-0.895,0.24,0.24,6)
 band(0,'iron',0,1.17,0.23,0,1.17,0.48,0.28,0.28,6,0.8)
 symmetry(1,1)
 curve(0,'ink',0.12,1.18,0.41,1.02,1.17,0.43,1.36,1.27,-0.38,0.155,0.075,6,1.2)
 curve(0,'wood',0.19,1.19,0.5,1.08,1.2,0.49,1.41,1.28,-0.35,0.102,0.058,6,1.24)
 curve(0,'brass',0.16,1.335,0.41,1.04,1.32,0.43,1.36,1.36,-0.37,0.046,0.026,5)
 band(0,'gold',1.32,1.26,-0.29,1.39,1.28,-0.45,0.102,0.082,6)
 band(0,'jade',1.39,1.28,-0.45,1.5,1.33,-0.61,0.078,0,5)
 band(0,'bone',1.38,1.29,-0.44,0.03,1.41,-0.79,0.016,0.016,5)
 band(0,'brass',0.125,1.32,-0.79,0.125,1.32,0.62,0.035,0.035,4)
 band(0,'gold',0.28,1.15,0.4,0.28,1.37,0.4,0.12,0.109,8)
 band(0,'jade',0.28,1.37,0.4,0.28,1.46,0.4,0.086,0.022,6)
 plate(0,'jade',0.02,1.43,-0.81,0.16,1.55,-0.91,0.02,1.43,-0.45,0.035)
 symmetry(1,0)
 band(0,'steel',0,1.42,-0.79,0,1.42,0.77,0.047,0.047,6)
 band(0,'gold',0,1.42,0.68,0,1.42,0.78,0.078,0.09,6)
 band(0,'jade',0,1.42,0.78,0,1.42,1.14,0.135,0,4,0.6)
end
function on_cast()
 local x,y,z=player()
 local dx,dy,dz=forward()
 dx,dy,dz=normalize(dx,0,dz)
 x=x+dx*3
 z=z+dz*3
 local id=spawn(x,y,z,'custom',85,0,'Wind',1.5,1)
 arm(id,24,1.1,36,'Wind')
 ribbon(x,y+0.06,z,0,1,0,1.48,0,330,0.047,0.96,-180,0.17,0.18,'brass','jade')
 emit(x,y+0.1,z,0,1,0,'ring','gold','jade',24,2.4,0.05,0.55,0,0,90)
 emit(x,y+0.45,z,0,1,0,'flake','jade','mist',14,2,0.047,1,66,-2,80)
end",Aspect.Wind);

        internal static SpellRecipe Wings()=>Make("겨울 날개","서리 검의 양 날개가 펼쳐집니다. 2초 뒤 빙탄을 발사해 닿은 물을 얼립니다.","active",
@"-- icon: 6a 37 14 65 / aa d7 f4 a5 / 6a 65 81 a5 aa / 4a ca 8a 8e
function design()
 model(1)
 band(0,'ink',0,-0.75,0,0,-0.19,0,0.057,0.057,8)
 for i=0,4 do
  local y=-0.71+i*0.1
  band(0,'brass',0,y,0,0,y+0.035,0,0.063,0.063,8)
 end
 band(0,'gold',0,-0.76,0,0,-0.89,0,0.097,0.046,6)
 band(0,'brass',-0.38,-0.19,0,0.38,-0.19,0,0.064,0.064,6)
 symmetry(1,1)
 plate(0,'steel',0,-0.21,0,0.19,0.13,0,0,1.53,0,0.094)
 plate(0,'bone',0.19,0.13,0,0.13,0.13,0,0,1.53,0,0.108)
 plate(0,'gold',0,-0.32,0,0.4,-0.09,0,0,0.023,0,0.132)
 symmetry(1,0)
 band(0,'ink',0,0.03,0,0,1.28,0,0.073,0,4,1.45)
 band(0,'ice',0,0.02,0,0,1.09,0,0.054,0,4,2.12)
 band(0,'brass',0,-0.14,-0.13,0,-0.14,0.13,0.162,0.162,6)
 band(0,'ice',0,-0.14,-0.21,0,-0.14,-0.13,0.03,0.126,6)
 band(0,'ice',0,-0.14,0.13,0,-0.14,0.21,0.126,0.03,6)
 for j=1,2 do
  local s=j*2-3
  joint(j,0,s*0.24,-0.16,0,0,0,s,-14,15,0.65,0)
  curve(j,'brass',s*0.22,-0.17,0,s*0.77,0.04,0,s*1.11,0.63,0,0.072,0.016,5)
  for k=0,4 do
   local x=s*(0.29+0.115*k)
   local y=-0.16+k*0.084
   local l=s*(0.43+0.026*k)
   plate(j,'steel',x,y,0,x+l,y+0.06*k-0.21,0,x+s*0.17,y+0.14,0,0.074)
   plate(j,'ice',x,y,0,x+l,y+0.06*k-0.21,0,x+s*0.12,y+0.045,0,0.085)
  end
 end
end
function on_cast()
 local x,y,z=player()
 local a,b,c=forward()
 a,b,c=normalize(a,0,c)
 local px,pz=x+a*2.5,z+c*2.5
 local h=figure(px,y+1.38,pz,1,2.05,atan2(a,c)*57.2958)
 for i=0,2 do
  ribbon(px,y+0.08,pz,0,1,0,1.01,i*120,136,0.068,1.94,195,0.66,0.48,'jade','ice')
 end
 emit(px,y+0.1,pz,0,1,0,'vortex','ice','mist',24,2.34,0.042,1.7,15,0,234)
 every(0.05,40,function(t)
  move(h,px,y+1.38+sin(t*4)*0.11,pz)
 end)
 after(2,function()
  ribbon(px,y+1.3,pz,a,0,c,0.95,14,310,0.12,0.47,260,3,0.15,'ice','gold')
  emit(px,y+1.3,pz,a,0,c,'streak','gold','ice',26,8,0.052,0.53,22,-2,140)
  bolt(px,y+1.3,pz,a,0,c,28,0.17,2,'Frost','Straight')
 end)
end
function on_hit(x,y,z)
 emit(x,y,z,0,1,0,'shard','ice','mist',24,5,0.066,0.62,84,-12,24)
 alter(x,y,z,2,'Cool',-40)
end",Aspect.Frost);
    }
}
