using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using ProcessHandle=System.Diagnostics.Process;

namespace Boxsand.Magic
{
    internal sealed class AbilityGenerator : IDisposable
    {
        internal const string Model="gpt-6.1-sol";
        const string Instructions=@"You are a Korean game ability programmer. Return plain Lua only. First line must be a comment: -- Korean title | Korean short description | active | Frost
Choose one mode: active, charge (use charge()), toggle (repeat until disabled), passive (automatic while selected). Last field is the visual Aspect. Never silently replace requested mechanics with cosmetic shapes. Invisibility requires state('visibility',0,seconds); use state('noise',0,seconds) for silence. Clones use spawn with decoy. Use lift for knockup; say that goblins are pushed until launch animation support exists. A turret must be a damageable spawn armed with arm, default duration 0. Example:
-- 서리 포탑 | 파괴될 때까지 근처 적에게 서리탄을 발사합니다 | active | Frost
function on_cast()
 local x,y,z=player()
 local dx,dy,dz=forward()
 local id=spawn(x+dx*2.5,y,z+dz*2.5,'turret',80,0,'Frost',1.4)
 arm(id,24,0.8,32,'Frost')
end
For custom silhouettes always compose a model with distinct structural features in design(). A custom turret uses custom spawn + arm. Do not use a stock tower, box or title to fake a different silhouette. Reuse geometry with symmetry or loops. Large forms first, dark structure, a contrasting edge, restrained accent, separate moving joints. Tailor visual timing to the action: gathering, directional release and short response on contact. Use emit or ribbon for requested particles and trails. Use fields, sensor data, state, math and callbacks together for unfamiliar abilities. Check optional values for nil. Optionally put -- requires: figure,emit (comma separated actual effect command names) right after header to assert promised effects in trials.
Give accurate Korean notes if approximating. For impossible requests output only ERROR followed by a Korean explanation. No markdown. No costs. Preserve user intent, use restrained low saturation, readable silhouettes, short effects. Never alter rules. Prefer small scripts. Use only this API:
"+LuaCast.Manual+@"
When combining materials build a silhouette with visibly different proportions. For straight edged parts prefer block. Example block(0,'wood',0,0,0,0.16,1.1,0.12) makes a vertical beam. block(0,'brass',0,0.2,0,0.18,0.07,0.14) wraps a band OUTSIDE it. Make the main feature extend across the shaft. Keep floating objects above the ground. Part 0, model 1. Only use curve for bent parts with THREE complete xyz points. Use no comments below the header except a requires line.
Example of a designed floating three-pronged spear:
-- 삼지창 | 세 갈래 창을 띄운 뒤 바람을 보냅니다 | active | Wind
function design()
 model(1)
 band(0,'wood',0,-0.8,0,0,0.4,0,0.04,0.05,6)
 band(0,'steel',0,0.36,0,0,1.05,0,0.095,0,5)
 symmetry(1,1)
 curve(0,'brass',0,0.25,0,0.34,0.27,0,0.29,0.73,0,0.046,0.03,5)
 band(0,'jade',0.29,0.71,0,0.29,0.91,0,0.06,0,4)
end
function on_cast()
 local x,y,z=player()
 local a,b,c=forward()
 x=x+a*2 z=z+c*2
 figure(x,y+1,z,1,1,0)
 after(1,function()
  field(x,y+1,z,3,a*8,0,c*8,0,3,0,14)
  emit(x,y+1,z,a,0,c,'streak','jade','mist',14,6,0.04,0.45,22,-1,80)
 end)
end
Example of an impact program:
-- 서리의 씨앗 | 맞은 곳의 물을 얼립니다 | active | Frost
function on_cast()
 local x,y,z=origin()
 local dx,dy,dz=forward()
 bolt(x,y,z,dx,dy,dz,21,0.2,4,'Frost','Straight')
end
function on_hit(x,y,z)
 alter(x,y,z,2,'Cool',-40)
end";
        const string CompleteProgram="\nAlways output the entire executable Lua program after the header. Include function on_cast() and its body. A title alone fails validation.";
        // A short reference for the local 4B model keeps argument lists near the task.
        // The VM and validation rules are identical for both providers.
        const string Compact=@"Write a short executable scalar Lua spell. No prose, no markdown. First line: -- Korean title | Korean explanation | active | Frost
Then output the COMPLETE function on_cast() ... end. For unsupported ideas say ERROR with Korean explanation. Do not invent APIs. No libraries, tables, [], {}, indexing, ipairs, pairs, math., require, concatenation or cost logic. Only local scalars, functions, loops, if. Always unpack x,y,z first. 15 seconds. Metres, Y up.
player(), origin(), aim(), forward(), nearest(range), past(seconds), position(id) return x,y,z. nearest returns a point or nil, NOT a list. health(), charge(), now(), normalize(x,y,z), distance(x,y,z,a,b,c), sin,cos,abs,sqrt,min,max,atan2,floor,dot,cross,turn,clamp,lerp,random(). after(seconds,function() ... end), every(interval,count,function() ... end).
heal(amount), guard(amount,seconds), buff(amount,seconds), dash(dx,dy,dz,power), warp(x,y,z).
state(name,factor,seconds) name visibility or noise 0..1, speed,gravity,grip,jump,air,turn,pace,damage,fire,dash,impact,flight 0..2. Stealth MUST state('visibility',0,seconds). Silence state('noise',0,seconds). read_state(name). Enemy h=target(x,y,z,range); if h then affect(h,'speed',0.5,2) end. affect names time,speed,sight,hearing,damage,impact,grip. stat(h,'hp'), locate(h), motion(h), kick(h,ix,iy,iz). h=0 self.
Aspects 'Arcane','Fire','Frost','Storm','Void','Sun','Wind','Water'. bolt(x,y,z,dx,dy,dz,speed,radius,life,'Frost','Straight') returns id, optional function on_hit(x,y,z,id) ... end. strike(x,y,z,radius,aspect), blast(same), pop(same), beam(x,y,z,dx,dy,dz,width,aspect). radius .1..4. lift(x,y,z,radius,power) for knockup (push only on goblins), force(same), draw(same), stop(x,y,z,radius,seconds), timescale(x,y,z,radius,rate,seconds).
sense(x,y,z,radius,'Water'), sample(x,y,z), ray(x,y,z,dx,dy,dz,range), alter(x,y,z,radius,'Cool',-40) or Heat,Push,Pull,Charge,Ignite,Halt. matter(x,y,z,'Water',count,18,'Pool',radius,duration). field(x,y,z,radius,ix,iy,iz,radial,swirl,drag,14), flow(x,y,z,radius,vx,vy,vz).
spawn(x,y,z,form,hp,seconds,aspect,threat) returns id; forms 'turret','decoy','wall','pillar','crystal'. seconds 0 until destroyed. durability(id), harm(id,amount), repair(id,amount), remove(id). arm(id,range,interval,speed,aspect) fully automatic aiming AND shooting. Do NOT add on_tick, targets, arrows or timers to automatic towers.
Example:
-- 감시탑 | 파괴될 때까지 바람 탄을 쏩니다 | active | Wind
function on_cast()
 local x,y,z=player()
 local a,b,c=forward()
 local id=spawn(x+a*2.5,y,z+c*2.5,'turret',65,0,'Wind',1.2)
 arm(id,24,0.8,32,'Wind')
end";
        const string Craft=@"For designed objects add a separate function design() ... end BEFORE on_cast, local origin (0,0,0), Y up, +Z forward. model(1) then geometry. In on_cast use figure(x,y+1,z,1,seconds,0) for decoration or spawn(x,y,z,'custom',hp,seconds,'Fire',1,1) for a physical object (bottom y=0). Make the main feature broad across its support, use visible accent strips outside the core.
Use only these colors: 'wood','brass','iron','steel','ice','jade','ember','ink','gold','mist','cloth','stone','bone','violet'.
block(0,color,cx,cy,cz,width,height,depth) centered rectangular solid. band(0,color,ax,ay,az,bx,by,bz,radius1,radius2,6) tapered cylinder. symmetry(1,1) mirror X until symmetry(1,0). plate(0,color,ax,ay,az,bx,by,bz,cx,cy,cz,thickness).
Check object scale before writing. Use centered coordinates and realistic proportions. A held item's grip should be thin (~0.09m wide) and long (~0.9m tall), held upright along local Y. Place the distinct head at its TOP and extend horizontally. Never repeat identical blocks or place trim entirely inside another part. Base color and trim should be different. Model center at rest near 0, ground level = player Y, for floating models add at least 1.3 to player Y.
Example of a floating decorated staff with an ice spike:
function design()
 model(1)
 block(0,'wood',0,0,0,0.09,1.0,0.09)
 block(0,'brass',0,-0.47,0,0.11,0.08,0.11)
 band(0,'steel',0,0.44,0,0,0.56,0,0.11,0.13,6)
 band(0,'ice',0,0.56,0,0,0.78,0,0.13,0,6)
end
function on_cast()
 local x,y,z=player()
 local dx,dy,dz=forward()
 x=x+dx*2 z=z+dz*2
 figure(x,y+1.3,z,1,3,0)
 after(3,function()
  emit(x,y+1.3,z,0,1,0,'shard','ice','mist',14,4,0.05,0.5,80,-4,60)
 end)
end";
        const string VisualProgram=@"Generate a short Lua spell. First line -- Korean title | explanation | active | Fire
Always return ALL functions as in the example. Do not output comments, costs or markdown. Do not use libraries, tables, brackets or new APIs. The object floats at y+1.3 and expires automatically.
Centered assembly commands inside design(): model(1), post('wood',height,radius) centered slim vertical grip, rail('iron',y,width,height,depth) horizontal rectangular head, caps('brass',y,width,height,depth,thickness) wraps BOTH ends of a rail with bands. Use the same y,width,height,depth as the rail and thickness .05. Use post, rail, caps for any tool with a handle and wide head. Other parts: block(0,color,x,y,z,width,height,depth), band(0,color,ax,ay,az,bx,by,bz,radius1,radius2,6). Y up, X across. Colors wood brass gold steel iron ice jade mist ember cloth stone ink. emit particle kinds flame,shard,streak,flake,ring,vortex. For sparks use 'flame','ember','gold'.
-- 얼음 깃대 | 3초 동안 떠 있다가 파편이 날립니다 | active | Frost
function design()
 model(1)
 post('iron',1,0.05)
 rail('ice',0.46,0.85,0.18,0.18)
 caps('steel',0.46,0.85,0.18,0.18,0.05)
end
function on_cast()
 local x,y,z=player()
 local dx,dy,dz=forward()
 x=x+dx*2 z=z+dz*2 y=y+1.3
 figure(x,y,z,1,3,0)
 after(3,function()
  emit(x,y,z,0,1,0,'shard','ice','mist',16,4,0.04,0.6,60,-5,30)
 end)
end
Adapt colors, dimensions, material and timing. No extra callbacks.";
        static string LocalGuide(string input){
            bool Needs(string terms)=>System.Text.RegularExpressions.Regex.IsMatch(input,terms,System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if(Needs("joint|curve|pose\\(|관절|날개|곡선|physics|중력장|전도율|나선|ribbon|on_tick|on_land|on_break|on_dash|on_signal|on_move|on_hurt|passive|toggle|회전축|발동 조건|마찰|관성|탄성|밀도|복잡|반사|나선|조립"))return Instructions+CompleteProgram;
            bool visual=Needs("물체|모형|모양|외형|디자인|설계|생김새|생성물|조형|무기|장식|구조물|figure|model|design|sculpt|shaped|appearance");
            if(!visual&&!Needs("치유|회복|포탑|터렛|heal|turret"))return Instructions+CompleteProgram;
            string guide=Compact;
            if(visual){
                // Do not prime a request for floating art with the stationary tower example.
                bool solid=Needs("설치|포탑|건물|내구|체력|터렛|spawn|turret|durability");
                if(!solid&&!Needs("공격|발사|피해|타격|회복|기력|이동|추적|궤도|회전|대시|은신|반경|폭발|소환수|흐름|상태|주변|적을|마법진|분신|Modify this program|damage|enemy|heal|projectile|fireball|attack"))return VisualProgram;
                guide=Compact.Substring(0,Compact.IndexOf(solid?"Example:":"spawn(",StringComparison.Ordinal))+"\n"+Craft;
                if(solid)guide+="\nFor physical placement call spawn(x,y,z,'custom',hp,seconds,'Wind',1,1) and keep the bottom at Y=0.";
                else guide+="\nFor a visual use figure, never spawn. First line is the header. Second line must be function design(). Build the largest defining feature first. Make every requested part visible, do not copy the example object. Close design with end. Then define function on_cast(). No nested design, no comments.";
            }
            return guide+"\n"+@"emit(x,y,z,dx,dy,dz,kind,color1,color2,count,speed,size,life,spread,gravity,spin) particles: kind 'flame','shard','streak','flake','ring','vortex'. Example emit(x,y,z,0,1,0,'flame','gold','ember',18,4,0.04,0.5,70,-8,40)."+CompleteProgram;
        }
        [Serializable] sealed class Cloud
        {
            public string model=Model,instructions=Instructions,input;
            public int max_output_tokens=3600;
            public bool store=false;
        }
        [Serializable] sealed class Message{public string role,content;}
        [Serializable] sealed class Local
        {
            public string model="ability";
            public Message[] messages;
            public int max_tokens=2400;
            public float temperature=.2f;
        }
#pragma warning disable 0649
        [Serializable] sealed class Response {public Output[] output; public Choice[] choices;public string status;}
        [Serializable] sealed class Choice {public Message message;}
        [Serializable] sealed class Output {public Part[] content;}
        [Serializable] sealed class Part {public string type,text;}
#pragma warning restore 0649
        static readonly HttpClient cloud=new(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(150)};
        static readonly HttpClient loopback=new(new HttpClientHandler{AllowAutoRedirect=false,UseProxy=false}){Timeout=TimeSpan.FromSeconds(210)};
        ProcessHandle server;
        string endpoint;
        readonly string folder;
        internal AbilityGenerator(string localPath){folder=localPath;}
        async Task LocalServer(CancellationToken token)
        {
            if(server!=null&&!server.HasExited)return;
            string exe=Path.Combine(folder,"runtime","llama-server.exe"),model=Path.Combine(folder,"ability.gguf");
            if(!File.Exists(exe)||!File.Exists(model))throw new InvalidOperationException("로컬 모델 없음 · Tools/Abilities/SetupLocal.ps1 설치 또는 API 키 입력");
            var listener=new TcpListener(IPAddress.Loopback,0);
            listener.Start();int port=((IPEndPoint)listener.LocalEndpoint).Port;listener.Stop();
            endpoint="http://127.0.0.1:"+port;
            token.ThrowIfCancellationRequested();
            server=ProcessHandle.Start(new System.Diagnostics.ProcessStartInfo{
                FileName=exe,WorkingDirectory=folder,CreateNoWindow=true,UseShellExecute=false,
                Arguments=$"--host 127.0.0.1 --port {port} --offline --no-webui --log-disable --no-warmup --parallel 1 -c 12288 -t 4 -m \"{model}\""
            });
            for(int i=0;i<120;i++){
                await Task.Delay(250,token);
                if(server==null||server.HasExited)throw new InvalidOperationException("로컬 모델 시작 실패");
                try{using var response=await loopback.GetAsync(endpoint+"/health",token);if(response.IsSuccessStatusCode)return;}
                catch(HttpRequestException){}
            }
            throw new TimeoutException("로컬 모델 준비 시간 초과");
        }
        internal static string Extract(string response,bool remote)
        {
            var data=JsonUtility.FromJson<Response>(response);
            if(!remote&&data.choices?.Length>0)return data.choices[0].message.content;
            if(remote&&data.status=="completed"&&data.output!=null)
                foreach(var item in data.output)if(item.content!=null)
                    foreach(var part in item.content)if(part.type=="output_text")return part.text;
            throw new InvalidOperationException("AI가 완성된 Lua를 반환하지 않았습니다");
        }
        internal async Task<string> Request(string key,string input,CancellationToken token)
        {
            bool remote=!string.IsNullOrWhiteSpace(key);
            if(!remote)await LocalServer(token);
            using var request=new HttpRequestMessage(HttpMethod.Post,remote?"https://api.openai.com/v1/responses":endpoint+"/v1/chat/completions");
            if(remote)request.Headers.Authorization=new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer",key.Trim());
            string json=remote?JsonUtility.ToJson(new Cloud{input=input}):JsonUtility.ToJson(new Local{
                messages=new[]{new Message{role="system",content=LocalGuide(input)},new Message{role="user",content=input}}});
            request.Content=new StringContent(json,Encoding.UTF8,"application/json");
            using var response=await (remote?cloud:loopback).SendAsync(request,token);
            if(!response.IsSuccessStatusCode){
                int status=(int)response.StatusCode;
                throw new InvalidOperationException(status switch{
                    401=>"API 키를 확인하세요",403 or 404=>"모델 접근 권한을 확인하세요",
                    429=>"API 사용량 또는 요청 한도를 확인하세요",_=>"생성 요청 실패 · HTTP "+status});
            }
            return Extract(await response.Content.ReadAsStringAsync(),remote);
        }
        internal static void VerifyIntent(string prompt,SpellRecipe skill,AbilityReport report)
        {
            // Ignore explicit removal requests before checking for promised mechanics.
            string text=System.Text.RegularExpressions.Regex.Replace(
                (prompt+" "+skill.description+" "+skill.title).ToLowerInvariant(),
                @"(?:은신|투명화|포탑|터렛|띄우기)(?:은|는|을|를|이|가)?\s*(?:없이|없는|제외|삭제|빼|제거|하지\s*마|말고)|(?:without|remove|no)\s+(?:a\s+)?(?:stealth|invisibility|turret|knockup)\b"," ");
            bool Has(string term)=>text.Contains(term);
            if(report.buried&&(Has("띄워")||Has("띄우")||Has("떠 있")||Has("공중")||Has("floating")||Has("hover")))
                throw new InvalidOperationException("공중 모형이 바닥에 묻힙니다. Increase the Y argument of figure above player Y by at least the full model height.");
            if(report.overlap)throw new InvalidOperationException("같은 위치에 같은 크기의 부품이 겹칩니다. Remove duplicate blocks. Make trim slightly wider than the core.");
            if(skill.lua.Contains("model(")&&report.modelMask==0)
                throw new InvalidOperationException("선언한 모델을 사용하세요. Use figure(x,y+1,z,1,2,0) for a floating visual or spawn with 'custom' and the model number as its ninth argument.");
            var requirements=System.Text.RegularExpressions.Regex.Match(skill.lua,@"(?m)^\s*--\s*requires:\s*([^\r\n]+)");
            if(requirements.Success)foreach(string token in requirements.Groups[1].Value.Split(',')){
                string name=token.Trim();
                if(name=="timescale")name="Time";
                if(!Enum.TryParse(name,true,out Op op)||!Enum.IsDefined(typeof(Op),op)||!report.Ran(op))
                    throw new InvalidOperationException("필수 효과가 가상 실험에서 실행되지 않았습니다 · "+name);
            }
            if((Has("은신")||Has("투명화")||Has("stealth")||Has("invisible")||Has("invisibility"))&&!report.conceals)
                throw new InvalidOperationException("은신에 state('visibility',0,seconds)가 필요합니다. 잔상으로 대체할 수 없습니다.");
            if((Has("포탑")||Has("터렛")||Has("turret"))&&!report.armed)
                throw new InvalidOperationException("공격 포탑은 spawn의 'turret' 또는 'custom' 형태로 체력을 지정하고 arm으로 무장하세요.");
            if((Has("띄우")||Has("띄워")||Has("knockup"))&&(Has("적")||Has("고블린")||Has("띄우기"))&&!report.requestsLift)
                throw new InvalidOperationException("적 띄우기에는 lift 명령이 필요합니다. 고블린은 현재 밀림만 지원합니다.");
        }
        internal static SpellRecipe Parse(string raw,string prompt)
        {
            string text=raw.Trim().Replace("\r","");
            if(text.StartsWith("```"))text=text.Substring(text.IndexOf('\n')+1).TrimEnd('`','\n',' ');
            if(text.StartsWith("ERROR"))throw new NotSupportedException(text.Substring(5).Trim());
            int end=text.IndexOf('\n');
            if(end<0&&text.StartsWith("--"))throw new InvalidOperationException("설명만 있고 코드가 없습니다. Include full Lua code after the header: function on_cast() ... end.");
            // Some local replies omit the two comment dashes on an otherwise valid metadata line.
            if(end>0&&end<=198&&!text.StartsWith("--")&&text.Substring(0,end).Split('|').Length==4){
                text="--"+text;end+=2;
            }
            if(!text.StartsWith("--")||end<0||end>200)throw new InvalidOperationException("첫 행 -- 이름 | 설명 | active | Frost 필요");
            string[] fields=text.Substring(2,end-2).Split('|');
            if(fields.Length!=4)throw new InvalidOperationException("첫 행 형식 오류");
            for(int i=0;i<fields.Length;i++)fields[i]=fields[i].Trim();
            // The header controls icon tint only. Non-elemental local responses often say None.
            if(fields[3].Equals("None",StringComparison.OrdinalIgnoreCase))fields[3]="Arcane";
            if(fields[0].Length<1||fields[0].Length>32||fields[1].Length>120||
                fields[2] is not ("active" or "charge" or "toggle" or "passive")||
                !Enum.TryParse(fields[3],true,out Aspect aspect)||!Enum.IsDefined(typeof(Aspect),aspect))
                throw new InvalidOperationException("이름·발동 방식·속성 형식 오류");
            var s=AbilityExamples.Make(fields[0],fields[1],fields[2],text.Substring(end+1).Trim(),aspect);
            s.prompt=prompt;
            return s;
        }
        public void Dispose()
        {
            if(server==null)return;
            try{if(!server.HasExited)server.Kill();}catch(InvalidOperationException){}
            finally{server.Dispose();server=null;}
        }
    }
}
