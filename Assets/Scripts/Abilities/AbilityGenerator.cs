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
        internal static readonly (string id,string title,string name)[] Models={
            ("gpt-6-luna","GPT-6 Luna","Luna"),
            ("gpt-6.1-terra","GPT-6.1 Terra","Terra"),
            ("gpt-6.1-sol","GPT-6.1 Sol","Sol")
        };
        internal static int ModelIndex(string id){
            for(int i=0;i<Models.Length;i++)if(Models[i].id==id)return i;
            return 0;
        }
        const string IconGuide=@"After header match the actual silhouette. If a good fit use -- emblem: SHAPE [DETAIL]. Shapes: potion tank comet vortex leap beam hammer hook gauntlet shield mirror tower wave eye time crystal bolt orbit paw heal. Optional detail: frost ember echo wind.
For new objects design a unique filled vector emblem, never substitute a vaguely related preset. One line -- glyph: paint x,y x,y Qcx,cy x,y ... / paint ... . 1..39 integer coordinates, top left origin, closed layers back to front. Q control before curved endpoint. Paint body light dark edge gold stone metal glow. Suffix * duplicates a layer across x=20. 12 layers max, 96 pairs, 480 chars. Use broad shapes, small highlights. Example syntax: -- glyph: dark 4,12 20,3 36,12 Q34,30 20,38 Q6,30 4,12 / light 10,14 19,9 19,30
";
        const string Instructions=@"Return ONLY runnable MoonSharp Lua. First line -- Korean title | short Korean description with controls | active | Neutral
Keep the requested target, controls, mechanics and restrictions. Default to Neutral and natural materials. No unrequested element, status, ornamental name or lore. For an explicit theme or free invention choose an appropriate aspect. Never infer behavior from a category. Design the silhouette, target selection, approach, recovery and timing independently. Check reach and loss of target. Compose input, linking, movement and actions separately. Respect requested controls. Do not give an object jump, fire or steering just because of its name or a player link. A moving creation needs visible articulation. Use loops and symmetry. Search for mandatory targets first and use finish() return if missing. Place a required spawn or build before other gameplay actions. Separate placement direction from shooting direction. For autonomous attacks locate a live target each shot and aim from the actual firing point. Independently triggered, stationary and mobile designs are all valid when they meet the request.
Choose mode active, charge, toggle or passive and the requested Aspect. Mana cost and cooldown are automatic. Keep the full Lua body under 5000 characters.
Review the motion catalog and choreograph the caster and any generated characters using supported actions. Use cast_motion for the player, animate for figures. For a healing potion, for example, use cast_motion('Drink',2.6) with a small bottle figure following player 0 and heal at 0.45s. Preserve requested effects and timing. Use Eat for food, Block for guarding, GroundCast for placement, Burst for radial effects, Gather then Fire for charged releases. Match contact to effect timing. Never restart a pose per tick. For a single continuous held player ray use channel_beam once, never a volley.
For hand-fired bolt or beam read muzzle() at release and aim from that point. Use channel_beam for a held player ray. Keep deliberate remote origins. A projectile already leaves its chosen wake in world space. Avoid moving a second luminous body, repeated pops or a trail-shaped mesh in lockstep with it.
Before returning code, check every spatial variable: handle vs position vs direction vs velocity, world vs local, foot vs hit centre vs release point. Trace one real use from acquisition to contact and expiry. Check lost targets, moving actors and unequal terrain. Do not print this review. Honor intended misses and deliberate offsets.
Plan the visual beats along with the behavior. For new visible magic choose vfx tokens fitting the requested material, geometry and motion before release. Give the dominant action one silhouette and a quieter secondary accent. For buildup use a short oriented aura or inward emit. For support, movement or terrain use aura, ribbon or emit at the correct position. For a moving mark pass its handle as aura's last argument. For a tether set a ray token before line. Vary shapes with intent: a converging effect can combine fold with curl:inward, a shock front ripple with scale:wave, a rising effect crown with quill:curtain. Choose your own combination from the catalog. Omit repeated accents already supplied by automatic contact. Use a distinct release or impact only when it occurs. Place impact accents in on_hit using actual contact xyz. For repeated actions prefer the built-in wake, never emit every tick. Match colors across stages. Skip extra decoration when requested or for plain physical objects. Keep visuals separate from gameplay and preserve the rest on edits.
Implement behavior by reading state, computing in Lua and writing changes. Lifecycles, movement laws, input conditions, firing and cooldowns belong in Lua. Combine the independent primitives below. Do not invent a special API per skill. Show only effects that really occur. No markdown. If impossible reply ERROR plus a precise Korean explanation. Design a distinct silhouette in design() for requested objects. Always emit complete functions.
"+LuaCast.Manual;
        internal const string ControlExample=@"local h
function on_cast()
 local x,y,z=player()
 h=mobile_target(x,y,z,16)
 if not h then finish() return end
 capture('move',1)
 focus(h,0,0.8,0)
end
function on_tick(dt,t)
 if stat(h,'alive')==0 or t>=6 then finish() return end
 velocity(h,input('x')*4,0,input('z')*4)
end
function on_signal() finish() end";
        // The cloud model always receives the full API. No keyword-based example
        // selection or local model formatting constraints enter this request.
        internal const string CloudGuide=Instructions+@"
Before output check every argument range, timer end and cumulative count including both caster and spawned objects. Use only the listed globals (no math.* or pairs). Keep lines below 512 characters. Use only the emblem or glyph comment, no requires list. The name and description are checked against actions actually run; mention only implemented actions. On a repair return the complete corrected program preserving working code.
Write a unique program for the user's requested behavior. Use a Korean name (1-32 characters) and description (up to 120 characters). Keep user-requested controls, release conditions, materials and spatial relationships. When revising, preserve unrelated behavior.
Use the available observations, transforms, timers, inputs and state changes to implement the mechanic. Separate visual motion from collision, input, aim and damage. Resolve current positions and aim at the time of each action. Describe any unsupported behavior honestly. Use skin('player',1) for the player's own appearance and current pose, and on_effect with replay for mirrored attacks. Never substitute a click for a successful cast or silently claim a full spell replay. Use the game's character skeleton for requested goblins with skin, attach distinctive equipment by socket, and time animate, bone and hit events together. For new species sculpt joined volumes and animate linked joints with readable anticipation, contact and recovery. Use form, oval and bevel for the main silhouette, material changes where parts join and fine details around the focal point. A machine should visibly articulate and its firing direction must agree with its barrel. Honor requested scale and colors.
"+IconGuide;

        const string FormExample=@"-- 깃대 | 3초 동안 떠 있다가 파편이 날립니다 | active | Neutral
function design()
 model(1)
 post('iron',1,0.05)
 rail('steel',0.46,0.85,0.18,0.18)
 caps('steel',0.46,0.85,0.18,0.18,0.05)
end
function on_cast()
 local x,y,z=player()
 local dx,dy,dz=forward()
 x=x+dx*2 z=z+dz*2 y=y+1.3
 figure(x,y,z,1,3,0)
 after(3,function()
  emit(x,y,z,0,1,0,'shard','steel','mist',16,4,0.04,0.6,60,-5,30)
 end)
end
Adapt colors, dimensions, material and timing. No extra callbacks.";
        internal static string LocalGuide(string request){
            bool Need(string pattern)=>System.Text.RegularExpressions.Regex.IsMatch(request,pattern,
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            string example="";
            if(Need("빔|광선|레이저|beam|laser")&&Need("누르|누른|꾹|지속|유지|hold|held|continuous"))
                example="\nHeld ray example, active mode. Adapt width, aspect and limit.\n"+AbilityExamples.SustainedBeam().lua;
            else if(Need("조종|빙의|possess|remote control"))
                example="\nIndependent input and camera example, world X and Z axes. Adapt the controls.\n-- 시야 이동 | WASD 이동, F 해제 | active | Neutral\n"+ControlExample;
            else if(Need("자동.*(사격|공격|발사)|auto.*(attack|fire)"))
                example="\nChoose the target rule and firing cadence independently of the shape. For simple autonomous fire arm is optional.";
            else if(Need("물체|모형|모양|외형|손잡이|디자인|설계|figure|model|design")){
                example="\nWorked example for decorative art only. Preserve all requested interactions.\n"+FormExample;
            }
            else if(Need("치유|회복|heal"))example="\nHealth is 체력, stamina is movement 기력, mana is 마나. Casting already costs mana. Example of a delayed health change, adapt amounts and times.\n-- 활력 | 체력을 두 번 회복합니다 | active | Neutral\nfunction on_cast()\n delta(0,'hp',4)\n after(2,function() delta(0,'hp',3) end)\nend";
            return Instructions+IconGuide+example+"\nStart with -- Korean title | Korean description | active | Aspect then the emblem or glyph comment and function on_cast() ... end. Output a single complete Lua program. Never assign to a function call.";
        }
        [Serializable] sealed class Reasoning {public string effort="low";}
        [Serializable] sealed class Cloud
        {
            public string model,instructions,input;
            // Responses counts reasoning and visible Lua against the same ceiling.
            public Reasoning reasoning=new();
            public int max_output_tokens=6144;
            public bool store=false;
        }
        [Serializable] sealed class Message{public string role,content;}
        [Serializable] sealed class Local
        {
            public string model="ability";
            public Message[] messages;
            public int max_tokens=2400;
            public float temperature=0;
        }
#pragma warning disable 0649
        [Serializable] sealed class Response {public Output[] output; public Choice[] choices;public string status;public Incomplete incomplete_details;public ApiError error;}
        [Serializable] sealed class Incomplete {public string reason;}
        [Serializable] sealed class ApiError {public string code;}
        [Serializable] sealed class Choice {public Message message;}
        [Serializable] sealed class Output {public Part[] content;}
        [Serializable] sealed class Part {public string type,text;}
#pragma warning restore 0649
        static readonly HttpClient cloud=new(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(150)};
        static readonly HttpClient loopback=new(new HttpClientHandler{AllowAutoRedirect=false,UseProxy=false}){Timeout=TimeSpan.FromSeconds(210)};
        ProcessHandle server;
        string endpoint;
        readonly string folder;
        readonly int modelIndex;
        internal AbilityGenerator(string localPath,int modelIndex=0){
            folder=localPath;this.modelIndex=modelIndex;
        }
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
            Response data;
            try{data=JsonUtility.FromJson<Response>(response);}
            catch(ArgumentException){throw new InvalidOperationException("모델 응답 형식을 읽을 수 없습니다.");}
            if(!remote){
                var local=data?.choices?.Length>0?data.choices[0]?.message?.content:null;
                if(!string.IsNullOrWhiteSpace(local))return local;
                throw new InvalidOperationException("로컬 모델이 코드를 반환하지 않았습니다.");
            }
            if(data?.status=="incomplete"){
                string message=data.incomplete_details?.reason switch{
                    "max_output_tokens"=>"출력 한도에 도달했습니다. 요청을 나누거나 다른 모델을 선택하세요.",
                    "content_filter"=>"콘텐츠 필터로 생성이 중단됐습니다. 요청 내용을 확인하세요.",
                    _=>"응답이 도중에 끊겼습니다. 잠시 후 다시 시도하세요."
                };
                throw new InvalidOperationException(message);
            }
            if(data?.status=="failed"||!string.IsNullOrEmpty(data?.error?.code))
                throw new InvalidOperationException(data?.error?.code switch{
                    "rate_limit_exceeded"=>"API 요청 한도에 도달했습니다. 잠시 후 다시 시도하세요.",
                    "model_not_found"=>"선택한 모델의 API 접근 권한을 확인하세요.",
                    _=>"OpenAI가 생성에 실패했습니다. 잠시 후 다시 시도하세요."
                });
            if(data?.status!="completed")throw new InvalidOperationException("OpenAI 응답이 완료되지 않았습니다.");
            var code=new StringBuilder();
            if(data.output!=null)foreach(var item in data.output){
                if(item?.content==null)continue;
                foreach(var part in item.content){
                    if(part?.type=="refusal")throw new InvalidOperationException("모델이 요청을 거절했습니다. 요청 내용을 확인하세요.");
                    if(part?.type=="output_text")code.Append(part.text);
                }
            }
            string text=code.ToString();
            if(string.IsNullOrWhiteSpace(text))throw new InvalidOperationException("응답에 코드가 없습니다. 요청을 구체화하거나 모델을 바꿔 보세요.");
            return text;
        }
        internal string CloudRequest(string input)=>JsonUtility.ToJson(new Cloud{model=Models[modelIndex].id,input=input,instructions=CloudGuide});
        internal async Task<string> Request(string key,string input,CancellationToken token)
        {
            bool remote=!string.IsNullOrWhiteSpace(key);
            if(!remote)await LocalServer(token);
            using var request=new HttpRequestMessage(HttpMethod.Post,remote?"https://api.openai.com/v1/responses":endpoint+"/v1/chat/completions");
            if(remote)request.Headers.Authorization=new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer",key.Trim());
            string json=remote?CloudRequest(input):JsonUtility.ToJson(new Local{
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
            if(skill.mode!="passive"&&CastPresentation.Consumable(skill,out bool drink)&&
               (drink?!report.drinks:!report.eats)&&
               (report.presentation.speed<=0||report.presentation.Clip.action!=(drink?MotionId.Drink:MotionId.Eat)))
                throw new InvalidOperationException(drink?"마시는 동작에 cast_motion('Drink')를 사용하세요.":"먹는 동작에 cast_motion('Eat')를 사용하세요.");
            if(skill.lua.Contains("-- glyph:")&&VectorMark.Read(skill.lua)==null)
                throw new InvalidOperationException("glyph 도형 좌표와 면적, 레이어 한도를 확인하세요.");
            // Ignore explicit removal requests before checking for promised mechanics.
            string text=System.Text.RegularExpressions.Regex.Replace(
                (prompt+" "+skill.description+" "+skill.title).ToLowerInvariant(),
                @"(?:은신|투명화|포탑|터렛|띄우기|조종|빙의|분신|회전|회복|순간이동|발사)(?:은|는|을|를|이|가)?\s*(?:없이|없는|제외|삭제|빼|제거|하지\s*마|말고)|(?:without|remove|no)\s+(?:a\s+)?(?:stealth|invisibility|turret|knockup|clone|possession|spin|teleport)\b"," ");
            bool Has(string term)=>text.Contains(term);
            bool Match(string pattern)=>System.Text.RegularExpressions.Regex.IsMatch(text,pattern);
            if(Match(@"빙의|(?:적|상대|고블린|몬스터).{0,18}조종|possess|control (?:an? |the )?(?:enemy|goblin)")&&!report.steered)
                throw new InvalidOperationException("직접 조종은 mobile_target으로 찾은 적에게 input 기반 velocity를 실행하고 이동 입력을 연결하세요.");
            if(Match(@"(?:적|상대|고블린|몬스터).{0,20}그랩|그랩.{0,20}(?:적을|상대|고블린|몬스터)|맞[은춘] 적.{0,10}끌어|hook.{0,12}pull.{0,10}enem")&&!Match("그랩 없이|그랩 제외|장식만|이펙트만")&&report.pullDistance<.1f)
                throw new InvalidOperationException("적이 가까워지지 않았습니다. 충돌 함수의 5번째 인수로 피격 대상을 읽고 velocity 또는 kick으로 당기세요.");
            bool attached=Match("탑승|올라타|타고|rideable|ride a |drive a |board a ");
            if(report.worldLocked&&Match("wasd|전후진|전진|운전|주행|drive|forward")&&!Match("월드 좌표|절대 방향|동서남북|world axes|cardinal"))
                throw new InvalidOperationException("시점과 생성 방향을 90도 돌린 뒤 W 진행 방향이 어긋납니다. basis('view',x,0,z)나 basis(h,0,0,1)로 실제 축을 매 틱 읽으세요.");
            if(attached&&!report.linked)
                throw new InvalidOperationException("연결된 신체가 없습니다. 실제 spawn 객체에 follow(0,id,0,0,0)를 사용하세요.");
            if(attached&&Match("운전|직접 주행|직접 이동|wasd|drive|steer")&&!report.driven)
                throw new InvalidOperationException("이동 입력에 따른 변위가 없습니다. capture('move',1), input('z'), velocity를 조합하세요.");
            if((attached||Match("직접 조준|직접 발사|수동 사격|manual fire"))&&Match("공격|사격|발사|shoot|fire|attack")&&!Match("자동|automatic")&&!report.manualFire&&!report.Ran(Op.ChannelBeam))
                throw new InvalidOperationException("입력에 따른 사격이 없습니다. capture('primary',1) 후 on_tick에서 input('primary')로 발사하세요.");
            bool clone=Match("분신|복제체|decoy|clone");
            if(clone&&!report.Ran(Op.Spawn)&&!report.Ran(Op.Figure))
                throw new InvalidOperationException("요청한 개체가 나타나지 않았습니다. 외형과 필요한 물리 동작을 확인하세요.");
            if(Match("회전|돌려치|빙글|spin")&&!Match("회전축|궤적만|이펙트만|회전하지|주변을|주위를|궤도|orbit")){
                if(clone&&!report.spinObject)throw new InvalidOperationException("회전할 물체의 실제 ID를 spin에 전달하세요.");
                if(Match("본체|시전자|내 몸|자신이|caster")&&!report.spinSelf)throw new InvalidOperationException("본체 회전은 spin(0,720,1.5)이 필요합니다.");
            }
            // Only the user's directional firing request binds shots to the reticle.
            // "전방에 궁수를 소환" describes placement, even if the archer fires later.
            string request=(prompt??"").ToLowerInvariant();
            // Require evidence of a hit only for attacks promising direct target contact.
            bool Requested(string pattern)=>System.Text.RegularExpressions.Regex.IsMatch(request,pattern);
            bool targetedShot=Requested(@"적을|적에게|적에\s*명중|적군|적의|적한테|적\s*(?:향해|조준|추적)|몬스터|고블린|상대(?:를|에게)|\b(?:enemy|enemies|target)\b")&&
                Requested(@"화살|활로|사격|쏘|쏴|맞히|명중|발사|shoot|arrow|\bhit\b|\bfire\b");
            bool contact=report.singleTargetShots?report.singleTargetContact:report.projectileHits>0;
            if(targetedShot&&report.shots>0&&!contact&&
               !Requested(@"경고|견제|빗나|머리\s*위|폭발|지면|회피|범위|막아|차단|반사|warning|miss deliberately|ground|area")){
                string detail=float.IsInfinity(report.closestPass)?"":Mathf.Abs(report.passHeight)>.05f?
                    $" 가장 가까이 지나갈 때 피격 중심보다 {Mathf.Abs(report.passHeight):0.00}m {(report.passHeight>0?"위":"아래")}였습니다.":
                    $" 가장 가까이 지나갈 때 피격 중심과 {report.closestPass:0.00}m 떨어졌습니다.";
                throw new InvalidOperationException("표적 실험에서 발사체의 직접 명중이 확인되지 않았습니다."+detail+
                    " locate(enemy)는 이미 피격 중심입니다. 발사 순간 muzzle에서 피격 중심까지의 차이, 표적 이동과 사거리를 확인하세요.");
            }
            bool aimShots=System.Text.RegularExpressions.Regex.IsMatch(request,
                @"(?:전방|정면|조준\s*방향)(?:(?!소환|배치|설치|생성|이동|돌진|적을|적에게|[.\n]).){0,22}(?:발사|사격|연사|쏘|날려|날리)|(?:shoot|fire|launch)(?:(?!summon|place|spawn|[.\n]).){0,28}(?:forward|straight ahead|where i aim)|(?:forward|straight ahead)\s+(?:shots?|fire|volley)");
            if(aimShots&&report.offAxis&&!Match("유도|부채꼴|산탄|방사|나선|고정|spread|fan|homing"))
                throw new InvalidOperationException("조준을 바꾸면 발사 방향이 어긋납니다. 매 발마다 muzzle()과 forward()를 다시 읽으세요.");
            bool heldBeam=Match("빔|광선|레이저|beam|laser")&&Match("누르는 동안|누르고 있|누른 채|꾹|지속형|지속[ ]?(빔|광선|레이저)|(빔|광선|레이저).{0,8}유지|continuous|while held|hold to")&&
                !Match("빔 없이|빔 제외|beam off|충전 후|놓으면 발사|release to fire|연사로 발사");
            if(heldBeam&&!report.Ran(Op.ChannelBeam))
                throw new InvalidOperationException("지속 빔은 active의 on_cast에서 channel_beam(0.19,'Sun',8)을 한 번 호출하세요.");
            if(!report.Ran(Op.ChannelBeam)&&Match("연속 발사|연사|연속으로 발사|volley")&&report.shots<2&&!report.armed&&!report.Ran(Op.Beam))
                throw new InvalidOperationException("반복 발사가 확인되지 않았습니다. every 안에서 bolt를 호출하세요.");
            if(Requested(@"(?:지상|지표).{0,16}(?:포탈|포털)|(?:포탈|포털).{0,16}(?:지상|지표)|portal.{0,18}surface")&&!report.surfaceReached)
                throw new InvalidOperationException("지하 실험에서 지표 도착이 확인되지 않았습니다. datum() 기준 위쪽에서 column으로 지면을 찾고 space_free로 확인하세요. 입구는 전방 1~3m를 걸어 통과하는 조건도 시험합니다.");
            if(Match("순간.?이동|텔레포트|teleport")&&!report.Ran(Op.Warp))
                throw new InvalidOperationException("순간 이동에는 warp가 필요합니다.");
            if(Match("체력.{0,6}회복|치유|heal hp")&&report.healing<=0&&!report.Ran(Op.Heal)&&!report.Ran(Op.Repair))
                throw new InvalidOperationException("체력 회복에는 양의 hp 변화가 필요합니다.");
            if(Match("발사|발사체|투사체를 쏘")&&!Match("막아|막는|반사|차단|정지|삭제|하지 않")&&
                !report.Ran(Op.Bolt)&&!report.Ran(Op.Beam)&&!report.Ran(Op.ChannelBeam)&&!report.Ran(Op.Matter)&&!report.armed)
                throw new InvalidOperationException("실제 발사가 없습니다. bolt 또는 beam을 사용하세요.");
            if(report.buried&&(Has("띄워")||Has("띄우")||Has("떠 있")||Has("공중")||Has("floating")||Has("hover")))
                throw new InvalidOperationException("공중 모형이 바닥에 묻힙니다. Increase the Y argument of figure above player Y by at least the full model height.");
            if(report.overlap)throw new InvalidOperationException("같은 위치에 같은 크기의 부품이 겹칩니다. Remove duplicate blocks. Make trim slightly wider than the core.");
            if(skill.lua.Contains("model(")&&report.modelMask==0)
                throw new InvalidOperationException("선언한 모델을 사용하세요. Use figure(x,y+1,z,1,2,0) for a floating visual or spawn with 'custom' and the model number as its ninth argument.");
            var requirements=System.Text.RegularExpressions.Regex.Match(skill.lua,@"(?m)^\s*--\s*requires:\s*([^\r\n]+)");
            if(requirements.Success)foreach(string token in requirements.Groups[1].Value.Split(',')){
                string name=token.Trim();
                if(name=="timescale")name="Time";
                if(name=="tint")name="Shade";
                if(name=="animate")name="Motion";
                if(name=="cast_motion")name="CastMotion";
                if(name=="channel_beam")name="ChannelBeam";
                if(!Enum.TryParse(name,true,out Op op)||!Enum.IsDefined(typeof(Op),op)||!report.Ran(op))
                    throw new InvalidOperationException("필수 효과가 가상 실험에서 실행되지 않았습니다 · "+name);
            }
            if((Has("은신")||Has("투명화")||Has("stealth")||Has("invisible")||Has("invisibility"))&&!report.conceals)
                throw new InvalidOperationException("은신에 state('visibility',0,seconds)가 필요합니다. 잔상으로 대체할 수 없습니다.");
            if(Match(@"(?:포탑|터렛|turret).{0,18}(?:공격하는|사격|발사|shoot|attack)|(?:공격하는|사격하는|발사하는|attacking|shooting)\s*(?:포탑|터렛|turret)")&&
               !report.armed&&!report.manualFire&&!(report.deploys&&(report.shots>0||report.Ran(Op.Strike)||report.Ran(Op.Blast))))
                throw new InvalidOperationException("요청한 설치물의 공격이 관측되지 않았습니다. 공격 위치와 대상, 실행 시점을 확인하세요.");
            if((Has("띄우")||Has("띄워")||Has("knockup"))&&(Has("적")||Has("고블린")||Has("띄우기"))&&report.liftHeight<.05f)
                throw new InvalidOperationException("가상 실험에서 적이 뜨지 않았습니다. 실제 적 위치와 범위, 위쪽 충격과 이동량을 확인하세요.");
        }
        internal static SpellRecipe Parse(string raw,string prompt,bool local=false)
        {
            string text=raw.Trim().TrimStart('\uFEFF').TrimStart().Replace("\r","");
            if(text.StartsWith("```"))text=text.Substring(text.IndexOf('\n')+1).TrimEnd('`','\n',' ');
            if(text.StartsWith("ERROR"))throw new NotSupportedException(text.Substring(5).Trim());
            int end=text.IndexOf('\n');
            if(end<0&&text.StartsWith("--"))throw new InvalidOperationException("설명만 있고 코드가 없습니다. Include full Lua code after the header: function on_cast() ... end.");
            // Some local replies omit the two comment dashes on an otherwise valid metadata line.
            if(end>0&&end<=198&&!text.StartsWith("--")&&text.Substring(0,end).Split('|').Length==4){
                text="--"+text;end+=2;
            }
            if(!text.StartsWith("--")||end<0||end>200)throw new InvalidOperationException("첫 행 -- 이름 | 설명 | active | Neutral 필요");
            string[] fields=text.Substring(2,end-2).Split('|');
            if(fields.Length!=4)throw new InvalidOperationException("첫 행 형식 오류");
            for(int i=0;i<fields.Length;i++)fields[i]=fields[i].Trim();
            fields[2]=fields[2].ToLowerInvariant();
            // The header controls icon tint only. Non-elemental local responses often say None.
            if(local&&fields[3].Equals("None",StringComparison.OrdinalIgnoreCase))fields[3]="Neutral";
            // Small models sometimes repeat the entire request in the title field.
            // Shorten that display label only. Always validate the original Lua and intent.
            if(local&&fields[0].Length>32){
                int stop=fields[0].IndexOfAny(new[]{'.','!','?','。'},0,32);
                if(stop<1)stop=char.IsHighSurrogate(fields[0][31])?31:32;
                fields[0]=fields[0].Substring(0,stop).TrimEnd();
            }
            if(fields[0].Length<1||fields[0].Length>32)throw new InvalidOperationException("이름은 1~32자로 작성하세요.");
            if(fields[1].Length>120)throw new InvalidOperationException("설명은 120자 이내로 작성하세요.");
            if(fields[2] is not ("active" or "charge" or "toggle" or "passive"))
                throw new InvalidOperationException("발동 방식은 active, charge, toggle, passive 중 하나입니다.");
            if(!Enum.TryParse(fields[3],true,out Aspect aspect)||!Enum.IsDefined(typeof(Aspect),aspect))
                throw new InvalidOperationException("속성은 Neutral, Arcane, Fire, Frost, Storm, Void, Sun, Wind, Water 중 하나입니다.");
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
