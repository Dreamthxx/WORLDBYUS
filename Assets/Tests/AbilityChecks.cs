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
                string input="시전하면 기력을 쓰고 체력을 10 회복한 다음, 1초 후에 한 번 더 5 회복해 줘.";
                var raw=await generator.Request("",input,default);
                Debug.Log("ABILITY_CHECK generated "+raw);
                var recipe=AbilityGenerator.Parse(raw,input);
                var trial=AbilityTrial.Run(recipe);
                Debug.Log("ABILITY_CHECK local "+trial.result.Details);
                if(trial.result.healing!=15)throw new Exception("expected 15 healing");
                input="체력 80인 서리 포탑을 설치해줘. 시간이 지나도 사라지지 않고 적을 자동으로 조준해서 서리탄을 발사해.";
                raw=await generator.Request("",input,default);
                Debug.Log("ABILITY_CHECK turret "+raw);
                recipe=AbilityGenerator.Parse(raw,input);
                var turret=AbilityTrial.Run(recipe).result;
                AbilityGenerator.VerifyIntent(input,recipe,turret);
                if(turret.durability!=80||turret.damage<=0)throw new Exception("local sentry");
                Debug.Log("ABILITY_CHECK local passed");
                result=0;
            }catch(Exception e){Debug.LogException(e);}
        }
        UnityEditor.EditorApplication.Exit(result);
    }
    public static void Run()
    {
        try{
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
