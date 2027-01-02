namespace Boxsand.Magic
{
    // Playback adapters for old generated idioms. The serialized book retains the
    // original source and slot keys, including when another spell is saved.
    internal static class AbilityCompatibility
    {
        internal const string StoneGlyph="-- glyph: dark 11,15 29,15 32,25 27,36 13,36 8,25 / stone* 10,12 15,16 11,28 5,30 2,26 4,16 / light* 4,16 10,12 12,14 5,19 / edge 12,13 14,5 21,2 27,6 28,15 20,22 / stone 13,11 15,6 21,3 26,7 26,10 21,13 21,18 17,16 / glow* 13,11 19,13 18,15 14,14 / metal* 12,22 20,26 20,35 14,32 / body 20,21 24,25 20,31 16,25 / light 20,21 20,30 16,25";
        internal static SpellRecipe Adapt(SpellRecipe source)
        {
            string code=source.lua.Replace("\r",""),description=source.description;
            // This saved design predates freeform filled paths. Preserve its model and spell.
            if(code.StartsWith("-- emblem: tower frost\n",System.StringComparison.Ordinal)&&
               code.Contains("hull(2.2,3.2,1.6,2.7)")&&code.Contains("role(1,'LeftShoulder')")&&code.Contains("role(2,'RightShoulder')"))
                code=code.Replace("-- emblem: tower frost",StoneGlyph);
            if(code.Contains("lift("))description=description?.Replace(" 고블린은 수평 밀림만 적용됩니다.","");
            // Legacy steering integrated a predicted heading from zero even when
            // the solid was spawned facing sideways or physically unable to turn.
            if(code.Contains("follow(0,elephant,0,2.83,-.13)")&&code.Contains("hull(2.1,2.85,3.8,2.2)")){
                const string legacy=@"local dx,dy,dz=basis(0,ix,0,iz)
        dx,dy,dz=normalize(dx,0,dz)
        local wanted=atan2(dx,dz)
        local error=atan2(sin(wanted-heading),cos(wanted-heading))
        local turnSpeed=clamp(error*180/3.141593*4,-120,120)
        angular(elephant,turnSpeed)
        heading=heading+turnSpeed*3.141593/180*dt
        local speed=4.2*max(.15,cos(error))
        velocity(elephant,sin(heading)*speed,0,cos(heading)*speed)";
                if(code.Contains(legacy)&&code.Contains("local heading=0")){
                    code=code.Replace("local heading=0","local jumpHeld=false").Replace("    heading=0","    jumpHeld=false")
                        .Replace("    if moving~=walking then",@"    local jump=input('jump')>0
    if jump and not jumpHeld and stat(elephant,'grounded')>0 then kick(elephant,0,10,0) end
    jumpHeld=jump
    if moving~=walking then");
                    description=description?.Replace("F로 내리며","점프로 턱을 넘고 F로 내리며");
                }
                code=code.Replace(legacy,@"local dx,dy,dz=basis('view',ix,0,iz)
        local fx,fy,fz=basis(elephant,0,0,1)
        local error=atan2(dx*fz-dz*fx,dx*fx+dz*fz)
        angular(elephant,clamp(error*229.183,-120,120))
        local speed=4.2/max(1,sqrt(ix*ix+iz*iz))
        velocity(elephant,dx*speed,0,dz*speed)");
            }
            // The old hammer companion used Patrol for its moving loop.
            if(code.Contains("skin('goblin',0)")&&code.Contains("animate(h,'Swing'"))
                code=code.Replace("animate(h,'Patrol',","animate(h,'Walk',");
            // Pre-v6 callbacks that tested argument four for a negative actor id
            // could never enter that branch. Preserve the projectile argument for all other scripts.
            if(code.Contains("function hook_hit(x,y,z,id)")&&code.Contains("id~=nil and id<0")&&code.Contains("put(1,id)")&&code.Contains("velocity(h,dx/d*speed,0,dz/d*speed)"))
                code=code.Replace("function hook_hit(x,y,z,id)","function hook_hit(x,y,z,projectile,id)");
            if(code.Contains("function release_hook()")&&code.Contains("local cx,cy,cz=player()")&&
                code.Contains("local d=sqrt(dx*dx+dz*dz)")&&code.Contains("velocity(h,dx/d*speed,0,dz/d*speed)")){
                code=code.Replace("local d=sqrt(dx*dx+dz*dz)","local d=distance(cx,cy+1,cz,x,y,z)")
                    .Replace("velocity(h,dx/d*speed,0,dz/d*speed)","velocity(h,dx/d*speed,(cy+1-y)/d*speed,dz/d*speed)")
                    .Replace("        y=y+.7\n","");
            }
            if(code.Contains("local d=distance(a,0,c,x,0,z)")&&code.Contains("velocity(victim,(a-x)*v/d,0,(c-z)*v/d)")){
                code=code.Replace("local d=distance(a,0,c,x,0,z)","local d=distance(a,b+1,c,x,y,z)")
                    .Replace("velocity(victim,(a-x)*v/d,0,(c-z)*v/d)","velocity(victim,(a-x)*v/d,(b+1-y)*v/d,(c-z)*v/d)");
                description=description?.Replace("지면을 따라 끌어","시전자 쪽으로 끌어");
            }
            // Migrate only known old source fragments. Neither the collider nor a skin
            // selects a movement policy for future programs.
            if(code.Contains("animate(twin,'Mirror')")&&code.Contains("local dx=x+fx*3-bx")&&
               code.Contains("velocity(body,dx/dist*speed,0,dz/dist*speed)")&&!code.Contains("local echoY")){
                code=code.Replace("    if dist>.05 then",@"    local _,echoY=motion(0)
    if stat(0,'grounded')>0 then echoY=min(0,(y-by)*20) else echoY=echoY+(y-by)*6 end
    echoY=clamp(echoY,-12,12)
    if dist>.05 then")
                    .Replace("velocity(body,dx/dist*speed,0,dz/dist*speed)","velocity(body,dx/dist*speed,echoY,dz/dist*speed)")
                    .Replace("velocity(body,0,0,0)","velocity(body,0,echoY,0)");
            }
            if(code.Contains("skin('player',1)")&&code.Contains("follow(v,h,0,0,0)")){
                const string followY=@"local _,vy=motion(0)
 if stat(0,'grounded')>0 then vy=min(0,(y-j)*20) else vy=vy+(y-j)*6 end
 velocity(h,(x+c*2-i)*6,clamp(vy,-12,12),(z-a*2-k)*6)";
                code=code.Replace("velocity(h,(x+c*2-i)*6,0,(z-a*2-k)*6)",followY)
                    .Replace("velocity(h,(x+c*2-i)*6,(y-j)*6,(z-a*2-k)*6)",followY);
            }
            // This draft treated a hit point as a foot position. Track lateral
            // motion over the expected flight time without steering in flight.
            if(code.Contains("function release_arrow()")&&code.Contains("muzzle(archer)")&&
               code.Contains("bolt(x,y,z,dx,dy,dz,38,0.07,0.66")&&code.Contains("ty+0.8-y")){
                code=code.Replace("if distance(x,y,z,tx,ty+0.8,tz)>25 then recover() return end",@"local d=distance(x,y,z,tx,ty,tz)
    if d>25 then recover() return end
    local vx,vy,vz=motion(enemy)
    if vx then tx=tx+vx*d/38 tz=tz+vz*d/38 end")
                    .Replace("normalize(tx-x,ty+0.8-y,tz-z)","normalize(tx-x,ty-y,tz-z)");
            }
            if(code.Contains("spin(")||code.Contains("possess("))return source;
            if(code.Contains("local controlled=nil")&&code.Contains("kick(controlled,ix,0,iz)")&&
                code.Contains("affect(h,'speed',0,8)")&&code.Contains("target(x,y,z,16,1)")&&
                code.Contains("function on_signal()")&&description?.Contains("조종")==true){
                code=@"function on_cast()
 local x,y,z=player()
 local h=mobile_target(x,y,z,16)
 if h then possess(h,8) end
end";
                description="8초간 적의 시점으로 전환해 이동합니다. WASD 또는 스틱으로 움직이고 F로 해제합니다.";
            }else if(code.Contains("local clone=spawn(x,y,z,'decoy'")&&code.Contains("follow(visual,clone,0,0,0)")&&
                code.Contains("local function cyclone()")&&code.Contains("every(0.5,3,pulse)")){
                code=code.Replace("local function cyclone()",
                    "local function cyclone()\n  spin(0,720,2)\n  if durability(clone)>0 then spin(clone,720,2) end")
                    .Replace("320,0.1,0.3,720,0,0","255,0.23,0.55,720,0.12,0.28")
                    .Replace("320,0.08,0.3,720,0,0","255,0.21,0.55,720,0.12,0.28");
            }else{
                code=code.Replace("local x,y,z=player()\n  local dx,dy,dz=forward()\n  x=x+dx*0.7\n  y=y+1.1\n  z=z+dz*0.7\n  bolt(",
                    "local x,y,z=muzzle()\n  local dx,dy,dz=forward()\n  bolt(");
            }
            if(code==source.lua.Replace("\r","")&&description==source.description)return source;
            var copy=source.Clone();copy.description=description;copy.lua=code;copy.version++;
            return copy;
        }
    }
}
