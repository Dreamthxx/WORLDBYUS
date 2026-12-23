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
Give accurate Korean notes if approximating. For impossible requests output only ERROR followed by a Korean explanation. No markdown. No costs. Preserve user intent, use restrained low saturation, readable silhouettes, short effects. Never alter rules. Prefer small scripts. Use only this API:
"+LuaCast.Manual+@"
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
            public int max_tokens=1400;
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
                Arguments=$"--host 127.0.0.1 --port {port} --offline --no-webui --log-disable --no-warmup --parallel 1 -c 8192 -t 4 -m \"{model}\""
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
                messages=new[]{new Message{role="system",content=Instructions},new Message{role="user",content=input}}});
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
            if((Has("은신")||Has("투명화")||Has("stealth")||Has("invisible")||Has("invisibility"))&&!report.conceals)
                throw new InvalidOperationException("은신에 state('visibility',0,seconds)가 필요합니다. 잔상으로 대체할 수 없습니다.");
            if((Has("포탑")||Has("터렛")||Has("turret"))&&!report.armed)
                throw new InvalidOperationException("공격 포탑은 spawn의 'turret' 형태로 체력을 지정하고 arm으로 무장하세요.");
            if((Has("띄우")||Has("띄워")||Has("knockup"))&&(Has("적")||Has("고블린")||Has("띄우기"))&&!report.requestsLift)
                throw new InvalidOperationException("적 띄우기에는 lift 명령이 필요합니다. 고블린은 현재 밀림만 지원합니다.");
        }
        internal static SpellRecipe Parse(string raw,string prompt)
        {
            string text=raw.Trim().Replace("\r","");
            if(text.StartsWith("```"))text=text.Substring(text.IndexOf('\n')+1).TrimEnd('`','\n',' ');
            if(text.StartsWith("ERROR"))throw new NotSupportedException(text.Substring(5).Trim());
            int end=text.IndexOf('\n');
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
