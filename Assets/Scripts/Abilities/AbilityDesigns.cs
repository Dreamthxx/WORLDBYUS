namespace Boxsand.Magic
{
    internal static partial class AbilityExamples
    {
        internal static SpellRecipe Landing()=>Make("돌개 착지","가볍게 뛰어오른 뒤 착지한 곳에 소용돌이를 일으킵니다. 가까운 적의 시야와 움직임이 둔해집니다.","active",
@"local landed=0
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
@"function design()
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
@"function design()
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
