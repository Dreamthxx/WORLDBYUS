namespace Boxsand.Magic
{
    // Playback adapters for old generated idioms. The serialized book retains the
    // original source and slot keys, including when another spell is saved.
    internal static class AbilityCompatibility
    {
        internal static SpellRecipe Adapt(SpellRecipe source)
        {
            string code=source.lua.Replace("\r",""),description=source.description;
            // Pre-v6 callbacks that tested argument four for a negative actor id
            // could never enter that branch. Preserve the projectile argument for all other scripts.
            if(code.Contains("function hook_hit(x,y,z,id)")&&code.Contains("id~=nil and id<0")&&code.Contains("put(1,id)")&&code.Contains("velocity(h,dx/d*speed,0,dz/d*speed)"))
                code=code.Replace("function hook_hit(x,y,z,id)","function hook_hit(x,y,z,projectile,id)");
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
