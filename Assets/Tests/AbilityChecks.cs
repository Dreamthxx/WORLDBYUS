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
                async System.Threading.Tasks.Task Verify(string prompt,Action<SpellRecipe,AbilityReport> check,string output=null){
                    string input=prompt;
                    for(int attempt=0;attempt<2;attempt++){
                        string raw=await generator.Request("",input,default);
                        Debug.Log("ABILITY_CHECK generated "+raw);
                        try{
                            var recipe=AbilityGenerator.Parse(raw,prompt,local:true);
                            var r=AbilityTrial.Run(recipe).result;
                            AbilityGenerator.VerifyIntent(prompt,recipe,r);
                            check(recipe,r);
                            if(output!=null)System.IO.File.WriteAllText(output,raw);
                            Debug.Log("ABILITY_CHECK local "+r.Details);
                            return;
                        }catch(Exception e)when(attempt==0){
                            Debug.Log("ABILITY_CHECK repair "+e.Message);
                            input+="\nRepair this failed program:\n"+raw+"\nValidation: "+e.Message;
                        }
                    }
                }
                if(Array.IndexOf(Environment.GetCommandLineArgs(),"-controlsOnly")>=0){
                    await Verify("탑승하여 직접 운전하고 좌클릭으로 공격 가능한 탱크를 만들어 줘.",(s,r)=>{
                        if(!r.linked||!r.driven||!r.manualFire)throw new Exception("local controls");
                        Debug.Log($"ABILITY_CHECK local controls {r.linked} {r.driven} {r.manualFire} {r.triangles} tris");
                    });
                }else{
                    if(Array.IndexOf(Environment.GetCommandLineArgs(),"-objectOnly")<0){
                        await Verify("시전하면 기력을 쓰고 체력을 10 회복한 다음, 1초 후에 한 번 더 5 회복해 줘.",(s,r)=>{
                            if(Boxsand.SpellGlyph.Design(s)==null)throw new Exception("missing local icon");
                            if(r.healing!=15)throw new Exception("expected 15 healing");
                        });
                        await Verify("체력 80인 서리 포탑을 설치해줘. 시간이 지나도 사라지지 않고 적을 자동으로 조준해서 서리탄을 발사해.",(s,r)=>{
                            if(r.durability!=80||r.damage<=0)throw new Exception("local sentry");
                        });
                    }
                    await Verify("나무 손잡이에 황동 테두리를 두른 쇠망치를 캐릭터 앞에 2초 띄우고, 사라질 때 불씨가 튀도록 만들어줘. 직접 모양을 설계해줘.",(s,r)=>{
                        if(r.triangles<=0||r.particles==0)throw new Exception("use design, figure and emit");
                        Debug.Log("ABILITY_CHECK local model triangles "+r.triangles+" particles "+r.particles);
                    },"Logs/GeneratedObject.lua");
                }
                Debug.Log("ABILITY_CHECK local passed");
                result=0;
            }catch(Exception e){Debug.LogException(e);}
        }
        UnityEditor.EditorApplication.Exit(result);
    }
    static void CheckCloud()
    {
        var ids=new[]{"gpt-6-luna","gpt-6.1-terra","gpt-6.1-sol"};
        for(int i=0;i<ids.Length;i++){
            using var client=new AbilityGenerator("",i);
            string json=client.CloudRequest("test");
            if(!json.Contains("\"model\":\""+ids[i]+"\"")||!json.Contains("\"effort\":\"low\"")||
                !json.Contains("\"max_output_tokens\":6144")||!json.Contains("\"store\":false")||
                AbilityGenerator.ModelIndex(ids[i])!=i)throw new Exception("cloud settings "+ids[i]);
        }
        if(AbilityGenerator.ModelIndex("retired")!=0)throw new Exception("unknown model preference");
        void Reject(string json,string hint){
            try{AbilityGenerator.Extract(json,true);}
            catch(InvalidOperationException e)when(e.Message.Contains(hint)){return;}
            throw new Exception("expected cloud diagnostic "+hint);
        }
        Reject("{\"status\":\"incomplete\",\"incomplete_details\":{\"reason\":\"max_output_tokens\"},\"output\":[{\"content\":[{\"type\":\"output_text\",\"text\":\"function on_cast(\"}]}]}","출력 한도");
        Reject("{\"status\":\"incomplete\",\"incomplete_details\":{\"reason\":\"content_filter\"}}","콘텐츠 필터");
        Reject("{\"status\":\"failed\",\"error\":{\"code\":\"model_not_found\"}}","접근 권한");
        Reject("{\"status\":\"completed\",\"output\":[{\"content\":[{\"type\":\"refusal\"}]}]}","거절");
        Reject("{\"status\":\"completed\",\"output\":[{\"type\":\"reasoning\"}]}","코드가 없습니다");
        string parts="{\"status\":\"completed\",\"output\":[{\"content\":[{\"type\":\"output_text\",\"text\":\"fun\"},{\"type\":\"output_text\",\"text\":\"ction\"}]}]}";
        if(AbilityGenerator.Extract(parts,true)!="function"||
           AbilityGenerator.Extract("{\"choices\":[{\"message\":{\"content\":\"ok\"}}]}",false)!="ok")
            throw new Exception("response text assembly");
        Debug.Log("ABILITY_CHECK three cloud models and response diagnostics passed");
    }
    static void CheckLanguage()
    {
        const string manual="docs/기술-언어.md";
        var file=System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath,"..",manual));
        // The batch probe runs from Temp/AbilityBuild/UnityProbe.
        if(!System.IO.File.Exists(file))file=System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath,"../../../..",manual));
        var doc=System.IO.File.ReadAllText(file).Replace("\r","");
        if(!doc.Contains(AbilityGenerator.ControlExample.Replace("\r",""))||!doc.Contains(LuaCast.Manual.Replace("\r",""))||!doc.Contains(AbilityExamples.CrawlerCode.Replace("\r","")))
            throw new Exception(manual+"의 명령 명세 또는 전차 예제를 갱신하세요.");
        if(!AbilityGenerator.CloudGuide.Contains(LuaCast.Manual)||AbilityGenerator.CloudGuide.Contains(AbilityExamples.CrawlerCode))
            throw new Exception("GPT must receive the full language without a preset program");
        string Listed(string prefix){
            int start=LuaCast.Manual.IndexOf(prefix,StringComparison.Ordinal);
            if(start<0)throw new Exception("Missing motion guidance "+prefix);
            start+=prefix.Length;
            return LuaCast.Manual.Substring(start,LuaCast.Manual.IndexOf('.',start)-start);
        }
        string[] Bindings(string list,Boxsand.BodyProfile profile){
            var pairs=list.Split(' ');
            for(int i=0;i<pairs.Length;i++){
                string[] parts=pairs[i].Split('=');
                if(parts.Length!=2||!profile.TryMotion(parts[0],out int id)||
                    profile.Clip(id).number!=parts[0]||profile.Clip(id).key!=parts[1])
                    throw new Exception("AI motion number mismatch "+profile.key+"/"+pairs[i]);
                pairs[i]=parts[1];
            }
            return pairs;
        }
        var bySkin=new System.Collections.Generic.Dictionary<string,string>();
        foreach(var group in Listed("Role clips by skin: ").Split(", ")){
            int split=group.IndexOf(' ');
            string key=group.Substring(0,split);
            bySkin.Add(key=="goblin"?key:"goblin_"+key,group.Substring(split+1));
        }
        foreach(var profile in Boxsand.BodyProfile.Models){
            bool wolf=profile==Boxsand.BodyProfile.Wolf;
            var commonList=Listed("Shared clips: ");
            if(profile.HasHands)commonList+=" "+Listed("Hand clips: ");
            var names=Bindings(commonList,profile);
            var expected=new System.Collections.Generic.HashSet<string>();
            for(int i=0;i<profile.commonCount;i++)expected.Add(profile.Clip(i).key);
            if(names.Length!=(profile.HasHands?44:38)||names.Length!=profile.commonCount||!expected.SetEquals(names))
                throw new Exception("AI motion list mismatch "+profile.key);
            string unique=wolf?Listed("Wolf adds "):profile.Quadruped?"":profile==Boxsand.BodyProfile.Human?Listed("Human adds "):
                Listed("Goblins add ")+" "+bySkin[profile.key];
            expected.Clear();
            for(int i=profile.commonCount;i<profile.clips.Count;i++)expected.Add(profile.Clip(i).key);
            var extra=unique.Length==0?Array.Empty<string>():Bindings(unique,profile);
            if(extra.Length!=expected.Count||!expected.SetEquals(extra))throw new Exception("AI unique motion mismatch "+profile.key);
            for(int n=0;n<1000;n++)
                if(profile.TryMotion($"M{n:000}",out _))throw new Exception("Old three-digit motion "+n);
            foreach(string retired in new[]{"M3003","M3004","Fall","Land","Grab","Knockdown","SkyCast","Target","Absorb","Stagger","Cast"})
                if(profile.TryMotion(retired,out _))throw new Exception("Retired motion "+profile.key+"/"+retired);
        }
        var runtime=new LuaCast(AbilityExamples.Gravity(),new AbilityTrial(),1);
        var missing=new System.Collections.Generic.HashSet<string>(runtime.RegisteredNames);
        int count=missing.Count;
        var list=System.Text.RegularExpressions.Regex.Match(doc,@"(?s)<!-- lua-api-start -->(.*?)<!-- lua-api-end -->");
        foreach(System.Text.RegularExpressions.Match row in System.Text.RegularExpressions.Regex.Matches(list.Groups[1].Value,@"(?m)^\| `([a-z_][a-z0-9_]*)\(")){
            var name=row.Groups[1].Value;
            if(!missing.Remove(name))throw new Exception("중복 또는 미등록 명령 "+name);
        }
        foreach(var name in new[]{"design","on_cast","on_tick","on_move","on_dash","on_land","on_hurt","on_signal","on_hit","on_expire","on_break","on_spell","on_effect"})
            if(!doc.Contains("| `"+name+"("))throw new Exception("콜백 문서 누락 "+name);
        if(!doc.Contains($"Lua가 호출하는 명령 {count}개"))throw new Exception("문서의 명령 개수를 갱신하세요.");
        if(missing.Count!=0)throw new Exception(manual+" 누락 "+string.Join(", ",missing));
        if(!doc.Contains(AbilityExamples.HookCode.Replace("\r",""))||!doc.Contains(AbilityExamples.MirrorCode.Replace("\r","")))
            throw new Exception("갈고리 또는 분신 문서 예제 불일치");
        Debug.Log($"ABILITY_CHECK all {count} registered commands documented");
        CheckCloud();
        CheckMotionBindings();
        var samples=System.Text.RegularExpressions.Regex.Matches(doc,@"(?s)```lua\n(.*?)\n```");
        if(samples.Count<8)throw new Exception(manual+" 예제 누락");
        foreach(System.Text.RegularExpressions.Match sample in samples){
            var recipe=AbilityExamples.Make("문서","실행 예제","active",sample.Groups[1].Value,Aspect.Arcane);
            var report=AbilityTrial.Run(recipe).result;
            if(recipe.lua.Contains("delta(b,'charge'")&&(report.changed==0||report.distance<1))
                throw new Exception("documented charge transfer did not reach world matter");
        }
        Debug.Log($"ABILITY_CHECK language manual and {samples.Count} programs passed");
    }
    static void CheckMotionBindings()
    {
        // Exercise the real Lua dispatcher, including its model-local index in the preview.
        foreach(var profile in Boxsand.BodyProfile.Models){
            var calls=new System.Collections.Generic.List<(string name,int index,bool strong)>();
            for(int i=0;i<profile.clips.Count;i++){
                var clip=profile.Clip(i);
                calls.Add((clip.key,i,false));
                calls.Add((clip.number,i,clip.action==Boxsand.MotionId.Hit));
            }
            // Keep each generated cast within the per-tick work budget.
            for(int start=0;start<calls.Count;start+=20){
                int stop=Math.Min(start+20,calls.Count);
                var lua=new System.Text.StringBuilder();
                lua.AppendLine($"function design() model(1) skin('{profile.key}') end");
                lua.AppendLine("function on_cast() local h=figure(0,0,0,1,1)");
                for(int i=start;i<stop;i++){
                    var call=calls[i];
                    lua.AppendLine($"if has_motion(h,'{call.name}') then animate(h,'{call.name}'{(call.strong?",1,0,0,1":"")}) end");
                }
                lua.AppendLine("end");
                var trial=AbilityTrial.Run(AbilityExamples.Make("모션","검사","active",lua.ToString(),Aspect.Wind));
                int next=start;
                foreach(var mark in trial.preview){
                    if(mark.op!=Op.Motion)continue;
                    var call=calls[next++];
                    if(mark.cmd.count!=call.index||(mark.cmd.preset==Boxsand.MotionPreset.Strong)!=call.strong)
                        throw new Exception("Wrong motion command "+profile.key+"/"+call.name);
                }
                if(next!=stop)throw new Exception("Missing motion command "+profile.key+"/"+calls[next].name);
            }
        }
        Debug.Log("ABILITY_CHECK all Lua motion names, numbers and hit presets passed");
    }
    static void CheckChannel()
    {
        SpellRecipe Skill(string body,string mode="active")=>AbilityExamples.Make("검사","",mode,
            "function on_cast() "+body+" end",Aspect.Sun);
        foreach(var request in new[]{"얼음 모형을 띄워 줘","꾹 누르면 빔을 발사","고블린이 방어하게 해 줘"})
            if(!AbilityGenerator.LocalGuide(request).Contains(LuaCast.Manual))
                throw new Exception("local generator missing catalog "+request);
        var human=Boxsand.BodyProfile.Human;
        for(int i=0;i<human.clips.Count;i++){
            var clip=human.Clip(i);
            var trial=AbilityTrial.Run(Skill($"if has_motion(0,'{clip.key}') and has_motion(0,'{clip.number}') then "+
                $"cast_motion('{clip.key}') cast_motion('{clip.number}',2) end"));
            var frames=trial.preview;
            if(frames.Count!=2||frames[0].op!=Op.CastMotion||frames[0].cmd.count!=i||frames[1].cmd.count!=i||
                frames[1].cmd.speed!=2||Mathf.Abs(frames[1].cmd.duration-clip.frames/60f)>.001f)
                throw new Exception("caster motion lookup "+clip.key);
        }
        void Reject(string body,string mode="active"){
            try{AbilityTrial.Run(Skill(body,mode));}
            catch(InvalidOperationException){return;}
            catch(MoonSharp.Interpreter.ScriptRuntimeException){return;}
            throw new Exception("invalid ability accepted "+body);
        }
        foreach(var name in new[]{"Mirror","Hold","M9999","Swing","M001"})
            Reject($"cast_motion('{name}')");
        Reject("cast_motion('Aim',4)");
        Reject("muzzle(1)");
        foreach(var invalid in new[]{"vfx('moonlight')","vfx('1')","vfx('coil dial')","vfx('')",
            "vfx('lance','missing','jade')","vfx('halo','jade')","aura(0,0,0,0,0,0,1,1,'Sun')",
            "aura(0,0,0,0,1,0,6,1,'Sun')","aura(0,0,0,0,1,0,1,1,'Sun',1)",
            "ribbon(0,0,0,0,1,0,1,0,90,.1,.5,100,0,0,'jade','white','invalid')"})
            Reject(invalid+" heal(1)");
        foreach(var family in new[]{typeof(Heart),typeof(Wake),typeof(Bloom),typeof(RaySkin),typeof(AreaSkin)}){
            foreach(string name in Enum.GetNames(family)){
                if(name=="Auto")continue;
                string token=name.ToLowerInvariant();
                EffectStyle.Read(token);
                if(!LuaCast.Manual.Contains(token))throw new Exception("missing visual "+name);
            }
        }
        foreach(Aspect a in Enum.GetValues(typeof(Aspect))){
            var v=default(EffectStyle).Resolve(a);
            if(v.heart==0||v.ray==0||v.wake==0||v.bloom==0||v.area==0||!v.Painted)throw new Exception("missing palette "+a);
        }
        var parsedFx=AbilityGenerator.Parse("-- 파동 | 닿으면 폭발 | active | Neutral\n"+AbilityExamples.CrescentCode,"파동");
        var replay=AbilityTrial.Run(parsedFx.Clone());
        if(!replay.preview.Exists(m=>m.op==Op.Bolt&&m.cmd.look.heart==Heart.Crescent&&m.cmd.look.wake==Wake.Spiral&&m.cmd.look.bloom==Bloom.Gust)
            ||!replay.preview.Exists(m=>m.op==Op.Aura&&m.cmd.look.area==AreaSkin.Tide&&m.cmd.look.bloom==Bloom.Ripple))
            throw new Exception("missing generated visual stages");
        const string release="local x,y,z=muzzle() local a,b,c=aim_from(x,y,z) ";
        const string shot="bolt(x,y,z,a,b,c,24,.2,1,'Sun') ";
        var styled=AbilityTrial.Run(Skill(release+"vfx('thorn sparks break') "+shot+"vfx() "+shot));
        var plain=AbilityTrial.Run(Skill(release+shot+shot)).result;
        if(styled.result.damage!=plain.damage||styled.result.cooldown!=plain.cooldown||styled.result.stamina!=plain.stamina||
           styled.result.shots!=plain.shots||!styled.preview.Exists(m=>m.op==Op.Remove&&m.cmd.power>0&&m.cmd.look.bloom==Bloom.Break)||
           !styled.preview.Exists(m=>m.op==Op.Bolt&&m.cmd.id==2&&m.cmd.look.heart==0))
            throw new Exception("style changes gameplay or leaks across shots");
        var beamFx=AbilityTrial.Run(Skill(release+"vfx('cable corona') beam(x,y,z,a,b,c,.2,'Sun')"));
        if(!beamFx.result.throwsOnCast||!beamFx.preview.Exists(m=>m.op==Op.Beam&&m.cmd.shape=="contact"&&m.cmd.look.ray==RaySkin.Cable)||
           !beamFx.preview.Exists(m=>m.op==Op.Pop&&m.cmd.shape=="contact"&&m.cmd.look.bloom==Bloom.Corona))
            throw new Exception("missing beam contact");
        var guardFx=AbilityTrial.Run(AbilityExamples.GuardStudy());
        if(guardFx.auras.Count!=1||guardFx.auras[0].points.Count<2)throw new Exception("missing anchored volume");
        Reject("local h=spawn(0,0,2,'decoy',30,1,'Sun',1) muzzle(h)");
        var retired=AbilityExamples.Make("발사점","","active",@"
function design() model(1) skin('rabbit') end
function on_cast()
 local v=figure(1,0,2,1,0.25,0)
 after(.5,function() if muzzle(v) then heal(999) end end)
end",Aspect.Wind);
        AbilityTrial.Run(retired);
        const string hold="channel_beam(.2,'Sun')";
        Reject(hold,"charge");
        Reject(hold+" "+hold);
        Reject(hold+" finish()");
        Reject("after(.25,function() "+hold+" end)");
        Reject("channel_beam(1.1,'Sun')");
        Reject("channel_beam(.2,'Sun',16)");
        var held=AbilityExamples.SustainedBeam();
        var report=AbilityTrial.Run(held).result;
        if(!report.Ran(Op.ChannelBeam)||report.damage!=14*32||report.shots!=0||
           AbilityTrial.Run(Skill(hold)).result.damage!=14*60)throw new Exception("held ray energy budget "+report.damage);
        const string prompt="좌클릭을 누르는 동안 직접 조준해서 빔을 발사";
        AbilityGenerator.VerifyIntent(prompt,held,report);
        var single=Skill("beam(0,1,0,0,0,1,.2,'Sun')");
        var instant=AbilityTrial.Run(single).result;
        AbilityGenerator.VerifyIntent("단발 광선 발사",single,instant);
        bool rejected=false;
        try{AbilityGenerator.VerifyIntent(prompt,single,instant);}
        catch(InvalidOperationException){rejected=true;}
        if(!rejected)throw new Exception("a single ray cannot fulfill sustained input");
        Debug.Log($"ABILITY_CHECK {human.clips.Count} caster motions by name and number, held ray and rejection cases passed");
    }
    static void CheckContracts()
    {
        AbilityReport Run(string lua)=>AbilityTrial.Run(AbilityExamples.Make("계약","검사","active",lua,Aspect.Wind)).result;
        var hook=AbilityExamples.Hook();
        var pulled=AbilityTrial.Run(hook).result;
        if(pulled.pullDistance<1)throw new Exception("missing actual actor displacement");
        AbilityGenerator.VerifyIntent("적을 끌어오는 그랩",hook,pulled);
        var contact=Run(@"
local shot
function on_cast()
 local x,y,z,nx,ny,nz,h,k=ray(0,1,0,0,0,1,20)
 if contact() or event_info() then heal(999) end
 if k=='actor' then
  if not h or h>=0 or object_type(h)~='actor' or not can_lift(h) then heal(999) end
  put(1,h)
  shot=bolt(0,1,0,0,0,1,20,0.2,1,'Wind')
 end
end
function on_hit(x,y,z,id,other)
 local k,h,nx,ny,nz=contact()
 if id~=shot or id<=0 or h~=other or not nz then heal(999) end
 if k=='world' and not h then return end
 if k~='actor' or not h then heal(999) end
 if h==get(1) then heal(4) end
end");
        if(contact.healing!=4)throw new Exception("ray or hit handle");
        var events=Run(@"
local serial
function on_cast()
 local slot,key,name,mode,cd,running=skill(1)
 if slot~=1 or running~=1 or event_origin() or effect_info() then heal(999) end
end
function on_spell(slot,id,power)
 local key,name,kind=event_info()
 local n,k=skill(slot)
 if slot~=2 or k~=key or kind~='cast' or power~=1 or effect_info() then heal(999) end
 serial=id
end
function on_effect(slot,id)
 local key,name,kind,color=event_info()
 local a,b,c=event_origin()
 local dx,dy,dz=event_direction()
 local speed,r,life,path=effect_info()
 if serial~=id or not a or not dz or not path then heal(999) end
 if kind=='bolt' then
  local x,y,z,u,v,w,radius,aspect,number,owner=projectile(0,1,0,10)
  if owner~=key or w~=speed or color~=aspect then heal(999) end
 end
 replay(a,b,c,dx,dy,dz)
end");
        foreach(var op in new[]{Op.Bolt,Op.Beam,Op.Strike,Op.Blast})
            if(!events.Ran(op))throw new Exception("missing replay "+op);
        var rig=Run(@"
function design()
 model(1)
 skin('player',0)
 model(2)
 for i=1,24 do joint(i,i-1,0,0,0,1,0,0,-12,47,0,0) end
 role(24,'LeftElbow')
 block(24,'iron',0,0.5,0,0.2,0.25,0.2)
end
function on_cast()
 local v=figure(2,0,0,1,0.5)
 if not has_bone(v,'LeftKnee') or has_bone(v,'Club') or has_motion(v,'Airborne') or not has_motion(v,'Mirror') then heal(999) end
 if joint_info(v,'LeftKnee') then heal(999) end
 local h=figure(2,0,2,2,0.5)
 local j,lo,hi,hz,x,y,z=joint_info(h,'LeftElbow')
 if not has_bone(h,'LeftElbow') or has_motion(h,'Swing') or j~=24 or lo~=-12 or hi~=47 or hz~=0 or x~=1 then heal(999) end
end");
        if(rig.healing>0||rig.skins!=1)throw new Exception("player rig");
        var actors=Run(@"
function design()
 model(1) skin('human')
 model(2) skin('goblin_chief')
end
function on_cast()
 local h=figure(0,0,0,1,1)
 local g=figure(2,0,0,2,1)
 if not has_motion(h,'Aim') or has_motion(h,'Maul') or not has_motion(g,'Maul') or has_motion(g,'Mend') then heal(999) end
 if not has_motion(h,'M2005') or not has_motion(g,'Roll') or has_motion(g,'M4010') then heal(999) end
 if has_motion(g,'M9999') or has_motion(g,'Run') or not has_motion(h,'Eat') or has_motion(h,'M3004') or has_motion(h,'Ward') then heal(999) end
 animate(h,'M2001') animate(g,'Maul') animate(h,'Roll') animate(g,'M2005')
 cast_motion('Lift',1,0.4,0.85,0.5)
 animate(g,'Push',1,0,0,0,0.5,0.9,0.64)
 animate(h,'Jump') animate(g,'M7001',1,0,0,1) animate(g,'Death') animate(g,'StandUp') animate(h,'Channel')
end");
        if(actors.healing>0||actors.skins!=2||!actors.Ran(Op.Motion))throw new Exception("independent body profiles");
        Debug.Log("ABILITY_CHECK contacts, spell snapshots, attacks and 24-joint rig capabilities passed");
    }
    static void CheckActions()
    {
        void Expect(string prompt,string lua,bool valid){
            var recipe=AbilityExamples.Make("test",prompt,"active",lua,Aspect.Wind);
            var report=AbilityTrial.Run(recipe).result;
            try{AbilityGenerator.VerifyIntent(prompt,recipe,report);}
            catch(InvalidOperationException)when(!valid){return;}
            if(!valid)throw new Exception("false promise accepted "+prompt);
        }
        Expect("적을 끌어오는 그랩","function on_cast() line(0,1,0,0,1,8,0.1,'Sun') end",false);
        Expect("적 조종","function on_cast() kick(-1,1,0,0) end",false);
        Expect("적 조종","function on_cast() local h=mobile_target(0,0,0,12) if h then possess(h,8) end end",true);
        Expect("본체와 분신 회전","function on_cast() spawn(0,0,0,'decoy',10,2) spin(0,360,1) end",false);
        Expect("본체와 분신 회전",AbilityExamples.Veil().lua,true);
        foreach(string command in new[]{"lift(","spin(","dash(","durability(","state('visibility'","'decoy'"})
            if(!AbilityGenerator.CloudGuide.Contains(command))throw new Exception("model missing "+command);
        var combo=AbilityGenerator.Parse("\uFEFF-- 바람의 장막 | 분신과 함께 회전하며 적을 띄웁니다 | Active | Wind\n"+AbilityExamples.Veil().lua,"분신과 함께 회전");
        var combined=AbilityTrial.Run(combo).result;
        AbilityGenerator.VerifyIntent(combo.prompt,combo,combined);
        if(!combined.conceals||!combined.spinSelf||!combined.spinObject||!combined.requestsLift)
            throw new Exception("combo actions");
        Debug.Log("ABILITY_CHECK clone, spin, conceal and lift contract passed");
        // Same link and movement controls, two different programs for the jump key.
        var linked=AbilityExamples.Make("연결","입력 검사","active",@"local h
function on_cast()
 h=spawn(3,0,0,'crystal',30,4,'Neutral',0)
 follow(0,h,0,0,0)
 capture('move',1)
end
function on_tick(dt,t)
 velocity(h,input('x'),0,input('z'))
 if t>2 then finish() end
end",Aspect.Neutral);
        var flat=AbilityTrial.Run(linked);
        if(!flat.result.driven||flat.path.Exists(p=>p.y>.05f))throw new Exception("link alone supplied a jump");
        linked.lua=linked.lua.Replace(" if t>2", " if input('jump')>0 and stat(h,'grounded')>0 then kick(h,0,10,0) end\n if t>2");
        var launched=AbilityTrial.Run(linked);
        if(!launched.path.Exists(p=>p.y>1)||launched.path[^1].y>.05f)throw new Exception("explicit impulse and landing");
        Debug.Log("ABILITY_CHECK body link independent of jump behavior passed");
        var gate=AbilityExamples.SurfaceGate();
        var exit=AbilityTrial.Run(gate);
        AbilityGenerator.VerifyIntent("지상으로 올라갈 수 있는 포탈",gate,exit.result);
        if(!exit.preview.Exists(m=>m.op==Op.Warp&&m.at.y>10)||exit.result.distance<9)
            throw new Exception("underground walk through portal");
        Expect("지상으로 올라갈 수 있는 포탈","function on_cast() shape(0,1,2,'ring',1,.1,2,'Neutral',1,0) end",false);
        Expect("지상으로 올라갈 수 있는 포탈","function on_cast() warp(0,3,0) end",false);
        Expect("지상으로 올라갈 수 있는 포탈","function on_cast() warp(0,200,0) end",false);
        var brush=AbilityExamples.Make("test","test","active",@"function on_cast()
 sculpt(2,1,0,0,'Wood')
 local h,m=column(2,0,3,0)
 if h~=1.5 or m~='Wood' or space_free(2,1,0,.5,1,.5) then heal(500) end
 sculpt(2,1,0,0,'Air')
 if sample(2,1,0) or not space_free(2,1,0,.5,1,.5) then heal(500) end
end",Aspect.Neutral);
        var edit=AbilityTrial.Run(brush);
        if(edit.result.changed!=1||edit.result.destroyed!=1)throw new Exception("edit readback");
        Debug.Log("ABILITY_CHECK ground queries, editing and portal passed");
        var archer=AbilityExamples.Make("궁수 소환","전방에 궁수를 12초간 소환하여 25m 안의 적을 활로 자동 공격합니다.","active",
            @"function on_cast()
 local h=spawn(0,0,3,'crystal',40,12,'Neutral',1)
 every(0.5,4,function()
  local x,y,z=locate(h)
  local a,b,c=nearest(25)
  if x and a then bolt(x,y+1,z,a-x,b-y-1,c-z,22,0.1,2,'Neutral') end
 end)
end",Aspect.Neutral);
        const string direct=@"function on_cast()
 local h=mobile_target(0,0,0,25)
 if not h then return end
 local x,y,z=locate(h)
 bolt(0,1,0,x,y-1,z,38,.07,.66,'Neutral')
end";
        const string example=LuaCast.DirectShot+@"
function on_cast()
 local x,y,z=player()
 local h=mobile_target(x,y,z,25)
 if not h then finish() return end
 release(0,h)
end";
        Expect("적을 향해 화살 쏘기",example,true);
        if(!AbilityGenerator.CloudGuide.Contains(LuaCast.DirectShot)||!AbilityGenerator.LocalGuide("궁수").Contains(LuaCast.DirectShot))
            throw new Exception("direct shot missing from model instructions");
        var high=direct.Replace("y-1","y+.8-1");
        Expect("적을 향해 화살 쏘기",direct,true);
        Expect("적을 향해 화살 쏘기",high,false);
        var miss=AbilityTrial.Run(AbilityExamples.Make("test","test","active",high,Aspect.Neutral));
        if(miss.result.passHeight<.7f||miss.result.passHeight>.81f)throw new Exception("missing aim error evidence");
        Expect("적을 향해 화살 쏘기",high.Replace(" bolt("," strike(x,y,z,1,'Neutral') bolt("),false);
        Expect("적을 향해 머리 위로 경고 사격",high,true);
        Expect("화염구 발사",high,true);
        Expect("분신 생성","function on_cast() spawn(0,0,3,'crystal',40,2,'Neutral',1) end",true);
        var take=AbilityTrial.Run(AbilityExamples.Make("test","test","active",
            archer.lua.Replace("0.5,4","1.5,5")+"\nfunction on_signal() finish() end",Aspect.Neutral));
        if(take.previewSeconds<7||!take.preview.Exists(m=>m.op==Op.Bolt&&m.cmd.speed>0&&m.time>=7))
            throw new Exception("interruption selected over complete take");
        var volley=AbilityTrial.Run(archer).result;
        if(!volley.offAxis||volley.shots<2)throw new Exception("independent targeting not exercised");
        AbilityGenerator.VerifyIntent("적을 활로 공격하는 궁수 생성",archer,volley);
        AbilityGenerator.VerifyIntent("전방에 궁수를 소환해 적에게 화살 발사",archer,volley);
        AbilityGenerator.VerifyIntent("전방의 적에게 활을 쏘는 궁수 생성",archer,volley);
        Debug.Log("ABILITY_CHECK independent targeting and forward placement passed");
        foreach(bool live in new[]{true,false}){
            string api=live?"forward":"initial_forward";
            Expect("전방 연속 발사","function on_cast() every(0.5,4,function() local x,y,z=muzzle() local a,b,c="+api+"() bolt(x,y,z,a,b,c,22,0.2,2,'Fire') end) end",live);
        }
        Expect("직접 발사","function on_cast() capture('primary',1) local q=input('primary') bolt(0,1,0,0,0,1,20,0.1,1,'Fire') end",false);
        Expect("직접 발사","function on_cast() capture('primary',1) end function on_tick(dt,t) if input('primary')>0 then beam(0,1,0,0,0,1,0.1,'Fire') finish() end end",true);
        Expect("적 조종","function on_cast() capture('move',1) end function on_tick() local h=mobile_target(0,0,0,12) if h then velocity(h,input('x'),0,input('z')) end end",true);
        Expect("적 조종","function on_cast() capture('move',1) local x=input('x') velocity(-1,1,0,0) end",false);
        Debug.Log("ABILITY_CHECK possession, spin, retargeting and false promises passed");
    }
    public static void Run()
    {
        try{
            CheckLanguage();
            CheckChannel();
            CheckContracts();
            var scout=AbilityTrial.Run(AbilityExamples.Scout()).result;
            if(scout.skins!=1||!scout.Ran(Op.Motion)||!scout.Ran(Op.Bone)||scout.damage<=0)throw new Exception("scout simulation");
            var gun=AbilityTrial.Run(AbilityExamples.Artillery()).result;
            if(!gun.manualFire||!gun.Ran(Op.Offset))throw new Exception("artillery simulation");
            var material=AbilityExamples.Make("물질 표본","검사","active",@"
function on_cast()
 matter(0,0,0,'Water',1,24,'Pool',1,5)
 alter(0,0,0,1,'Charge',1)
 local m,t,x,y,z,q=sample(0,0,0)
 if m~='Water' or t~=24 or q~=1 then heal(500) end
 after(3.1,function()
  local a,b,c,d,e,f=sample(0,0,0)
  if f~=0 then heal(500) end
  alter(0,0,0,1,'Cool',-40)
  local ice,temperature=sample(0,0,0)
  if ice~='Ice' or temperature~=-40 then heal(500) end
 end)
end",Aspect.Storm);
            AbilityTrial.Run(material);
            Debug.Log("ABILITY_CHECK charge expiry and freezing passed");
            var crawler=AbilityExamples.Crawler();
            var rig=AbilityTrial.Run(crawler);
            Debug.Log($"ABILITY_CHECK composed inputs {rig.result.linked} {rig.result.driven} {rig.result.manualFire} {rig.result.Details}");
            if(!rig.result.linked||!rig.result.driven||!rig.result.manualFire||rig.result.damage<=0)throw new Exception("composed controls");
            AbilityGenerator.VerifyIntent("탑승하여 공격가능한 탱크",crawler,rig.result);
            const string longTitle="체력 80인 서리 포탑을 설치해줘. 시간이 지나도 사라지지 않고 적을 자동으로 조준해서 서리탄을 발사해.";
            var echoed=AbilityGenerator.Parse(longTitle+" | 서리 포탑 | active | Frost\n"+AbilityExamples.Sentry().lua,longTitle,local:true);
            if(echoed.title.Length>32||echoed.prompt!=longTitle)throw new Exception("echoed title");
            AbilityGenerator.VerifyIntent(longTitle,echoed,AbilityTrial.Run(echoed).result);
            var marked=AbilityGenerator.Parse("-- 별 | 회복 | active | Wind\n-- requires: heal\n-- icon: 27 81 d7 8d 27 / 86 89\nfunction on_cast() heal(2) end","회복");
            var copy=JsonUtility.FromJson<SpellRecipe>(JsonUtility.ToJson(marked.Clone()));
            var mark=Boxsand.SpellGlyph.ReadMark(copy.lua);
            if(mark==null||mark.Length!=2||mark[0][2]!=new Vector2(13,7)||
                AbilityTrial.Run(copy).result.healing!=2)throw new Exception("icon round trip");
            foreach(var bad in new[]{"00 ff","07 08 09 0a","xy ff aa bb","00 ff / 55 aa / 11 ee / 11 ee / 66 77"}){
                copy.lua="-- icon: "+bad+"\nfunction on_cast() heal(1) end";
                if(Boxsand.SpellGlyph.ReadMark(copy.lua)!=null||Boxsand.SpellGlyph.Design(copy)==null)
                    throw new Exception("icon fallback "+bad);
            }
            var vector=AbilityGenerator.Parse("-- 조각 | 예시 | active | Neutral\n" + AbilityCompatibility.StoneGlyph + "\nfunction on_cast() heal(1) end","예시");
            if(Boxsand.VectorMark.Read(vector.Clone().lua)?.layers.Count!=9||
                Boxsand.VectorMark.Read("-- glyph: light 1,1 20,25 42,2")!=null||
                Boxsand.VectorMark.Read("-- glyph: body 1,2 Q2,2")!=null)
                throw new Exception("vector shape or bounds");
            var lightning=AbilityExamples.TimberBolt();
            lightning.prompt="나무를 파괴하는 번개";
            var wood=AbilityTrial.Run(lightning);
            if(!wood.result.Ran(Op.Line)||wood.result.destroyed==0||!wood.preview.Exists(m=>m.op==Op.Blast))
                throw new Exception("standing timber did not trigger storm");
            AbilityGenerator.VerifyIntent(lightning.prompt,lightning,wood.result);
            Debug.Log("ABILITY_CHECK standing timber material, lightning and destruction passed");
            foreach(var pair in new[]{("Glass","world"),("Water","water"),("Ice","world"),("Metal","world")}){
                var conditional=lightning.Clone();
                conditional.lua=conditional.lua.Replace("'Wood'","'"+pair.Item1+"'").Replace("'world'","'"+pair.Item2+"'");
                var proof=AbilityTrial.Run(conditional);
                if(!proof.result.Ran(Op.Blast)||proof.result.scenarios<=9)throw new Exception("missing fixture "+pair.Item1);
            }
            var charged=AbilityExamples.Make("감지","대전","active",
                "function on_cast() if sense(0,0,0,1,'Metal','Shock',0) then heal(1) end end",Aspect.Neutral);
            if(!AbilityTrial.Run(charged).result.Ran(Op.Heal))throw new Exception("charged fixture");
            foreach(var trigger in new[]{"'Wood','Fire',0","'Rock','Cold',-45","'Metal','Hot',950"}){
                var probe=charged.Clone();
                probe.lua=probe.lua.Replace("'Metal','Shock',0",trigger);
                if(!AbilityTrial.Run(probe).result.Ran(Op.Heal))throw new Exception("missing trigger "+trigger);
            }
            var prelude=lightning.Clone();
            prelude.lua=prelude.lua.Replace("function on_cast()","function on_cast() cast_motion('Fire')").Replace("'Wood'","'Glass'");
            var replay=AbilityTrial.Run(prelude);
            if(!replay.preview.Exists(m=>m.op==Op.Blast)||replay.result.scenarios<=9)throw new Exception("rejected prelude masked trigger");
            var impossible=prelude.Clone();impossible.lua=impossible.lua.Replace("'Glass'","'NotAMedium'");
            bool badSurfaceRejected=false;
            try{AbilityTrial.Run(impossible);}catch(InvalidOperationException ex){badSurfaceRejected=ex.Message.Contains("지형은 ID");}
            if(!badSurfaceRejected)throw new Exception("unreachable effect must fail");
            Debug.Log("ABILITY_CHECK additional material and charged fixtures, unreachable rejected");
            var mechanics=AbilityExamples.Make("검사","기본 동작","active",
                @"function design()
 model(1)
 joint(1,0,0,0.3,0,1,0,0,-45,45,0,0)
 block(0,'stone',0,0.2,0,0.3,0.3,0.3)
 block(1,'steel',0,0.6,0,0.1,0.4,0.1)
end
function on_cast()
 local h=figure(0,1,2,1,2,0)
 pose(h,1,40,1,3,0)
 emit(0,1,2,0,1,0,'chip:fountain','steel','mist',8,3,0.04,0.5,45,-4,25)
 local x,y,z=approach(0,0,0,0,0,8,2)
 if z~=2 then heal(999) end
 local a,b,c=ray(0,2,0,0,-1,0,5,0.3)
 if not b or abs(b)>0.01 then heal(999) end
end",Aspect.Neutral);
            var composed=AbilityTrial.Run(mechanics).result;
            if(!composed.Ran(Op.Pose)||composed.particles!=8)throw new Exception("missing pose or particles");
            Debug.Log("ABILITY_CHECK vector, approach, sweep and joint cycles passed");
            var patrol=AbilityExamples.Scout();
            patrol.lua=patrol.lua.Replace("'Walk'","'Patrol'");
            var compatible=AbilityCompatibility.Adapt(patrol);
            if(compatible.key!=patrol.key||!patrol.lua.Contains("'Patrol'")||compatible.lua.Contains("'Patrol'")||
               !AbilityTrial.Run(compatible).result.Ran(Op.Motion))throw new Exception("legacy patrol to walk");
            var flask=AbilityGenerator.Parse("-- 서리 물약 | 마셔서 회복 | active | Frost\n-- emblem: potion frost\nfunction on_cast() after(0.45,function() heal(35) end) end","물약");
            var legacy=AbilityTrial.Run(flask).result;
            if(Boxsand.SpellGlyph.Illustration(flask.Clone(),out var ornament)!="potion"||ornament!="frost"||
               legacy.presentation.Clip.action!=Boxsand.MotionId.Drink||legacy.healing!=35)throw new Exception("potion presentation");
            AbilityGenerator.VerifyIntent("물약",flask,legacy);
            flask.lua="function on_cast() cast_motion('Block') heal(35) end";
            var specified=AbilityTrial.Run(flask).result;
            if(specified.presentation.speed!=0)throw new Exception("explicit motion overridden");
            bool rejectedPose=false;
            try{AbilityGenerator.VerifyIntent("물약",flask,specified);}catch(InvalidOperationException){rejectedPose=true;}
            if(!rejectedPose)throw new Exception("unrelated motion for potion");
            var food=AbilityGenerator.Parse("-- 빵 | 먹어서 체력을 회복합니다 | active | Sun\nfunction on_cast() after(0.35,function() delta(0,'hp',12) end) end","음식");
            var bite=AbilityTrial.Run(food).result;
            if(bite.presentation.Clip.action!=Boxsand.MotionId.Eat||Mathf.Abs(.65f/bite.presentation.speed-.35f)>.04f)
                throw new Exception("food gesture and hp timing");
            var thrown=AbilityExamples.Hook();
            thrown.title="물약";thrown.description="물약을 던진다";
            if(CastPresentation.Consumable(thrown,out _))throw new Exception("thrown flask mistaken for a drink");
            thrown.lua="-- arm(1)\nfunction on_cast() harm(1,5) heal (1) end";
            thrown.title="혼합";
            if(Boxsand.SpellGlyph.Illustration(thrown,out _)!="heal")throw new Exception("icon command boundaries");
            Debug.Log("ABILITY_CHECK spell icon round trip, fallback and motion matching");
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
            axes.lua=@"function on_cast()
 local x,y,z,a,b,c=solve(0,0.6,0,0,1,0,0.5,0.5)
 if abs(distance(x,y,z,0,0,0)-0.5)>0.001 or abs(distance(x,y,z,a,b,c)-0.5)>0.001 or abs(b-0.6)>0.001 then heal(500) end
 heal(1)
end";
            AbilityTrial.Run(axes);
            foreach(var invalid in new[]{
                "function design() model(1) skin('goblin',0) joint(1,0,0,0,0,0,1,0,-90,90,0,0) socket(1,'unknown',0,0,0) end function on_cast() heal(1) end",
                "function design() model(1) bevel(0,'iron',0,0,0,1,0.1,1,0.09) end function on_cast() heal(1) end",
                "function design() model(1) skin('goblin',0) end function on_cast() for i=1,3 do figure(i,0,0,1,2,0) end end",
                "function design() model(1) oval(0,'jade',0,0,0,1,1,1,8) end function on_cast() local h=figure(0,0,0,1,2,0) animate(h,'Idle',1,0) end",
                "function design() model(1) block(1,'iron',0,0,0,1,1,1) end function on_cast() heal(1) end",
                "function design() model(1) skin('player',1) joint(1,0,0,0,0,1,0,0,0,0) socket(1,'Club',0,0,0) end function on_cast() heal(1) end",
                "function design() model(1) skin('player',0) end function on_cast() local v=figure(1,0,0,1,1) animate(v,'Airborne') end",
                "function design() model(1) joint(1,0,0,0,0,1,0,0,0,0) role(1,'Head') role(1,'Hips') end function on_cast() heal(1) end",
                "function design() model(1) heal(1) end function on_cast() heal(1) end",
                "function design() model(1) symmetry(16,1) curve(0,'ink',0,0,0,1,0,0,0,2,0,1,1,16) end function on_cast() heal(1) end",
                "function on_cast() figure(0,0,0,4,1) end","function on_cast() put(65,1) end",
                "function on_cast() pose(1,1,15) end", "function on_cast() state('gravity',50,2) end"}){
                axes.lua=invalid;
                try{AbilityTrial.Run(axes);}catch(Exception){continue;}
                throw new Exception("design limits "+invalid);
            }
            Debug.Log("ABILITY_CHECK sensors, events, design limits passed");
            CheckActions();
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
