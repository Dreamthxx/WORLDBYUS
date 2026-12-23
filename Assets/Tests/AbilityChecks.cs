#if UNITY_EDITOR
using System;
using Boxsand.Magic;
using UnityEngine;

public static class AbilityChecks
{
    public static async void Local()
    {
        int result=1;
        string path=System.IO.Path.GetFullPath("Build/AbilityAI");
        if(!System.IO.Directory.Exists(path))path=System.IO.Path.GetFullPath("../../../Build/AbilityAI");
        using(var generator=new AbilityGenerator(path)){
            try{
                string input,raw;
                if(Array.IndexOf(System.Environment.GetCommandLineArgs(),"-objectOnly")<0){
                    input="시전하면 기력을 쓰고 체력을 10 회복한 다음, 1초 후에 한 번 더 5 회복해 줘.";
                    raw=await generator.Request("",input,default);
                    Debug.Log("ABILITY_CHECK generated "+raw);
                    var recipe=AbilityGenerator.Parse(raw,input);
                    var trial=AbilityTrial.Run(recipe);
                    Debug.Log("ABILITY_CHECK local "+trial.result.Details);
                    if(trial.result.healing!=15)throw new Exception("expected 15 healing");
                    input="체력 80인 서리 포탑을 설치해줘. 시간이 지나도 사라지지 않고 적을 자동으로 조준해서 서리탄을 발사해.";
                    string original=input;
                    for(int attempt=0;attempt<2;attempt++){
                        raw=await generator.Request("",input,default);
                        Debug.Log("ABILITY_CHECK turret "+raw);
                        try{
                            recipe=AbilityGenerator.Parse(raw,original);
                            var turret=AbilityTrial.Run(recipe).result;
                            AbilityGenerator.VerifyIntent(original,recipe,turret);
                            if(turret.durability!=80||turret.damage<=0)throw new Exception("local sentry");
                            break;
                        }catch(Exception e)when(attempt==0){
                            input+="\nRepair this failed program:\n"+raw+"\nValidation: "+e.Message;
                        }
                    }
                }
                input="나무 손잡이에 황동 테두리를 두른 쇠망치를 캐릭터 앞에 2초 띄우고, 사라질 때 불씨가 튀도록 만들어줘. 직접 모양을 설계해줘.";
                string request=input;
                for(int attempt=0;attempt<2;attempt++){
                    raw=await generator.Request("",request,default);
                    Debug.Log("ABILITY_CHECK local design "+raw);
                    try{
                        var custom=AbilityGenerator.Parse(raw,input);
                        var art=AbilityTrial.Run(custom).result;
                        AbilityGenerator.VerifyIntent(input,custom,art);
                        if(art.triangles<=0||art.particles==0)throw new Exception("use design, figure and emit");
                        System.IO.File.WriteAllText("Logs/GeneratedObject.lua",raw);
                        Debug.Log("ABILITY_CHECK local model triangles "+art.triangles+" particles "+art.particles);
                        break;
                    }catch(Exception e)when(attempt==0){
                        request+="\nRepair this failed program:\n"+raw+"\nValidation: "+e.Message;
                    }
                }
                Debug.Log("ABILITY_CHECK local passed");
                result=0;
            }catch(Exception e){Debug.LogException(e);}
        }
        UnityEditor.EditorApplication.Exit(result);
    }
    public static void Run()
    {
        try{
            foreach(var art in new[]{AbilityExamples.Ballista(),AbilityExamples.Wings()}){
                var run=AbilityTrial.Run(art);run.Approve(art);
                if(run.result.triangles<=0||run.result.particles==0||run.result.damage<=0)throw new Exception("design "+art.title);
                Debug.Log($"ABILITY_CHECK {art.title} {run.result.triangles} tris, {run.result.particles} particles");
            }
            var self=AbilityExamples.Make("자가 설치","test","active","function on_cast() spawn(0,0,0,'turret',50,0,'Wind',1) end",Aspect.Wind);
            if(AbilityTrial.Run(self).preview[0].at.z<2)throw new Exception("self placement");
            var landing=AbilityTrial.Run(AbilityExamples.Landing()).result;
            if(!landing.Ran(Op.Field)||!landing.Ran(Op.Affect)||!landing.Ran(Op.Flow))throw new Exception("landing branches");
            var script=AbilityExamples.Make("센서","test","active",
@"function on_cast()
 if get(1)~=0 then heal(999) end
 put(1,4)
 local x,y,z=ray(0,2,0,0,-1,0,5)
 if y~=0 or get(1)~=4 then heal(999) end
 local m,temp=sample(x,y,z)
 local k,ignition=properties(m)
 if k<=0 then heal(999) end
 if m=='Water' then flow(0,0,0,1,0,2,0) end
 local h=target(x,y,z,20)
 if h then
  local tx,ty,tz=locate(h)
  local vx,vy,vz=motion(h)
  if not tx or not vx or stat(h,'alive')~=1 then heal(999) end
  affect(h,'damage',1.5,1)
  strike(tx,ty,tz,0.3,'Wind')
 end
 local p=spawn(2,0,0,'pillar',20,0.3,'Arcane',1)
end
function on_dash() heal(2) end
function on_break(id) heal(get(1)) end",Aspect.Wind);
            var checks=AbilityTrial.Run(script).result;
            if(checks.damage!=21||checks.healing!=6||!checks.Ran(Op.Flow))throw new Exception("sensor / callbacks "+checks.Details);
            var bars=AbilityGenerator.Parse("막대 | 조립 | active | Wind\nfunction design() model(1) post('wood',1,0.05) rail('iron',0.5,0.8,0.1,0.12) caps('brass',0.5,0.8,0.1,0.12,0.05) end function on_cast() figure(0,1,0,1,1,0) end","test");
            if(AbilityTrial.Run(bars).result.triangles!=80)throw new Exception("centered assembly");
            var invalidModel=AbilityExamples.Make("모델","test","active",
                "function design() model(1) for i=1,2 do block(0,'wood',0,0,0,1,1,1) end end function on_cast() figure(1,0,1,1,2,0) end",Aspect.Wind);
            var flags=AbilityTrial.Run(invalidModel).result;
            if(!flags.buried||!flags.overlap)throw new Exception("design warnings");
            bool rejected=false;
            try{AbilityGenerator.VerifyIntent("공중에 띄워",invalidModel,flags);}
            catch(InvalidOperationException){rejected=true;}
            if(!rejected)throw new Exception("buried model accepted");
            var axes=AbilityExamples.Make("관절","test","active",
@"function design()
 model(1)
 joint(1,0,0,0,0,0,1,0,-60,60,0,0)
 plate(1,'#6498AD',0,0,0,1,0,0,0,1,0,0.1)
end
function on_cast()
 local h=figure(0,0,0,1,1,0)
 follow(h,0,0,1,0)
 pose(h,1,30)
end",Aspect.Wind);
            var pose=AbilityTrial.Run(axes).result;
            if(pose.triangles!=8||!pose.Ran(Op.Follow)||!pose.Ran(Op.Pose))throw new Exception("manual pose");
            foreach(var invalid in new[]{
                "function design() model(1) heal(1) end function on_cast() heal(1) end",
                "function design() model(1) symmetry(16,1) curve(0,'ink',0,0,0,1,0,0,0,2,0,1,1,16) end function on_cast() heal(1) end",
                "function on_cast() figure(0,0,0,4,1) end","function on_cast() put(65,1) end",
                "function on_cast() pose(1,1,15) end", "function on_cast() state('gravity',50,2) end"}){
                axes.lua=invalid;
                try{AbilityTrial.Run(axes);}catch(Exception){continue;}
                throw new Exception("design limits "+invalid);
            }
            Debug.Log("ABILITY_CHECK sensors, events, design limits passed");
            var seed=AbilityExamples.Gravity();
            var trial=AbilityTrial.Run(seed);
            trial.Approve(seed);
            Debug.Log("ABILITY_CHECK "+trial.result.Details);
            if(!seed.Approved||trial.result.damage<23||trial.result.changed==0||trial.result.destroyed==0)throw new Exception("seed");
            var clone=seed.Clone();
            if(clone.Approved||!clone.Valid()||clone.lua!=seed.lua)throw new Exception("save");
            foreach(var code in new[]{"while true do end","function on_cast() while true do end end",
                "function on_cast() os.execute('no') end","function on_cast() blast(0,0,0,0/0) end",
                "function on_cast() every(0.05,500,function() end) end","function on_cast() heal(500) end"}){
                clone.lua=code;
                try{AbilityTrial.Run(clone);}catch(Exception){continue;}
                throw new Exception("accepted invalid program");
            }
            const string reply="{\"status\":\"completed\",\"output\":[{\"type\":\"reasoning\"},{\"type\":\"message\",\"content\":[{\"type\":\"output_text\",\"text\":\"-- test | test | active | Void\\nfunction on_cast() heal(1) end\"}]}]}";
            var parsed=AbilityGenerator.Parse(AbilityGenerator.Extract(reply,true),"test");
            if(AbilityTrial.Run(parsed).result.healing<=0)throw new Exception("Responses API parse");
            foreach(string program in new[]{
                "function on_cast() local x,y,z=player() local id=bolt(x,y+1,z,0,0,1,16,0.25,3,'Arcane','Straight') physics(id,1,0,-2,0,0.1,0.5) impulse(id,0,3,0) end",
                "function on_cast() guard(30,4) end function on_hurt() heal(2) end",
                "function on_cast() local x,y,z=player() local h=shape(x,y,z,'blade',1,2,1,'Sun',4,0) rotate(h,30,50,70) shade(h,0.5,0.6,0.8,0.7) end",
                "function on_cast() after(2,function() local x,y,z=past(1) warp(x,y,z) end) end",
                "function on_cast() local x,y,z=player() every(0.25,10,function() if sense(x,y,z,2,'Water') then alter(x,y,z,2,'Cool',-30) end end) end",
                "function on_cast() local x,y,z=origin() local a,b,c=forward() blast(x,y,z,1+charge(),'Fire') end",
                "function on_cast() local d,f,r,s=material('Wood') build(0,0,2,'TimberWall',1,2) end"
            }){
                clone.lua=program;
                if(AbilityTrial.Run(clone).result.commands==0)throw new Exception("domain "+program);
            }
            var timer=System.Diagnostics.Stopwatch.StartNew();
            for(int i=0;i<20;i++)new LuaCast(seed,trial,i);
            double cold=timer.Elapsed.TotalMilliseconds/20;
            var session=new LuaCast(seed,trial,0);
            timer.Restart();
            for(int i=0;i<100;i++){session.Close();session.Restart(i);}
            Debug.Log($"ABILITY_CHECK VM cold {cold:0.00} ms, pooled {timer.Elapsed.TotalMilliseconds/100:0.00} ms");
            clone.lua="local n=0 function on_cast() n=n+1 if n>1 or touched then heal(500) end touched=true heal(1) end";
            if(AbilityTrial.Run(clone).result.healing!=1)throw new Exception("state leaked across casts");
            var turret=AbilityExamples.Sentry();var armed=AbilityTrial.Run(turret).result;
            AbilityGenerator.VerifyIntent("터렛",turret,armed);
            if(armed.durability!=80||armed.damage<14)throw new Exception("turret simulation");
            var stealth=AbilityExamples.Veil();var hidden=AbilityTrial.Run(stealth).result;
            AbilityGenerator.VerifyIntent("은신 후 적을 띄워",stealth,hidden);
            AbilityGenerator.VerifyIntent("은신 없이, 포탑은 빼고 적을 끌어당겨",seed,trial.result);
            clone.lua="function on_cast() state('visibility',0,1) state('visibility',1,2) local t=spawn(2,0,0,'turret',30,0,'Frost',1) remove(t) arm(t,24,1,32,'Frost') end";
            var undone=AbilityTrial.Run(clone).result;
            if(undone.armed||undone.conceals)throw new Exception("cancelled effect counted");
            if(!hidden.conceals||!hidden.requestsLift||Mathf.Abs(hidden.hidden-1.5f)>.01f)throw new Exception("conceal / lift");
            foreach(string intent in new[]{"은신","적을 공격하는 포탑","적 띄우기"}){
                try{AbilityGenerator.VerifyIntent(intent,seed,trial.result);}
                catch(InvalidOperationException){continue;}
                throw new Exception("missing mechanic accepted "+intent);
            }
            clone.lua="function on_cast() local id=spawn(2,0,0,'pillar',40,0,'Arcane',1) harm(id,20) repair(id,10) if durability(id)~=30 then heal(500) end state('speed',0.5,2) if read_state('speed')~=0.5 then heal(500) end end";
            AbilityTrial.Run(clone);
            Debug.Log("ABILITY_CHECK passed");
        }catch(Exception e){Debug.LogException(e);UnityEditor.EditorApplication.Exit(1);}
    }
}
#endif
