namespace Boxsand.Magic
{
    // Playback adapters for old generated idioms. The serialized book retains the
    // original source and slot keys, including when another spell is saved.
    internal static class AbilityCompatibility
    {
        internal static SpellRecipe Adapt(SpellRecipe source)
        {
            string code=source.lua.Replace("\r",""),description=source.description;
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
            if(code.Contains("skin('player',1)")&&code.Contains("'decoy'"))
                code=code.Replace("velocity(h,(x+c*2-i)*6,(y-j)*6,(z-a*2-k)*6)","velocity(h,(x+c*2-i)*6,0,(z-a*2-k)*6)");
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
            if(code==source.lua.Replace("\r",""))return source;
            var copy=source.Clone();copy.description=description;copy.lua=code;copy.version++;
            return copy;
        }
    }
}
