using UnityEngine;
using UnityEngine.UIElements;
using Boxsand.Magic;

namespace Boxsand
{
    public sealed partial class SpellWorkshop
    {
        static string RuneSummary(SpellRecipe spell)=>spell.key switch{
            "starter-comet"=>"적중한 곳이 폭발하고 빛의 파편 일곱 개가 사방으로 흩어집니다.",
            "starter-mirror"=>"거울을 통과한 탄이 원래 궤도를 유지하며 좌우로 두 발을 더 만듭니다.",
            "starter-vault"=>"지나가는 탄을 가둡니다. F를 누르거나 영역이 사라지면 저장한 탄이 풀려납니다.",
            "starter-time"=>"영역에 들어온 투사체를 3초간 멈춘 뒤 다시 움직이게 합니다.",
            "starter-orbit"=>"네 발이 주위를 돌며 가까운 표적에 전격 광선을 쏩니다.",
            "starter-inject"=>"영역을 통과한 탄이 소멸할 때 유도 서리탄 다섯 발이 퍼집니다.",
            "starter-turret"=>"별의 영역이 주기적으로 가까운 적을 조준해 연결된 마법을 시전합니다.",
            "starter-echo"=>"잠시 뒤 직전에 사용한 마법을 한 번 더 시전합니다.",
            "starter-branch"=>"비행 중 두 방향으로 갈라지며 확률에 따라 다시 가지를 칩니다.",
            "starter-bounce"=>"벽에서 튕길 때마다 빛의 폭발이 일어납니다.",
            "starter-blink"=>"조준점으로 순간이동합니다. 몸이 들어갈 공간이 있어야 합니다.",
            "lab-water"=>"조준한 곳에 물을 만들어 주변 지형을 따라 흘려보냅니다.",
            "lab-storm"=>"전격 광선을 쏩니다. 물이나 전도체를 맞히면 전류가 번집니다.",
            "lab-ice"=>"냉기 광선이 닿은 물을 얼리고 지면에 서리를 남깁니다.",
            "lab-wall"=>"지지할 땅이 있는 빈 공간에 돌벽을 세웁니다.",
            "lab-rain"=>"비를 내리고 잠시 뒤 빗물이 고인 곳에 전류를 흘립니다.",
            "lab-shatter"=>"물을 감지하면 얼립니다. 결빙을 감지하면 잠시 후 충격으로 깨뜨립니다.",
            "lab-eater"=>"지면에 충격을 주고 산성 액체를 만들어 남은 지형을 녹입니다.",
            "lab-spring"=>"물을 한 방향으로 뿜어내 물길을 만듭니다.",
            "lab-oil"=>"기름을 깔고 잠시 뒤 불을 붙입니다.",
            "lab-glass"=>"모래를 만든 뒤 열을 가해 유리로 바꿉니다.",
            "lab-cinders"=>"화염 폭발 직후 움직임을 멈추고 다시 가속합니다.",
            "lab-hanging-water"=>"공중에 물을 만들고 움직임과 중력을 조절합니다.",
            _=>spell.nodes.Count>1?Name(spell.nodes[1].rune)+"에서 시작하는 저장 주문입니다.":"시전 동작이 없습니다."
        };
        static string RuneDetails(SpellRecipe r)
        {
            var s=new System.Text.StringBuilder(Hint(r));
            foreach(var n in r.nodes){
                if(n.rune==Rune.Cast)continue;
                s.Append('\n').Append(Name(n.rune));
                if(n.rune is Rune.Field or Rune.Blast)s.Append($"   반경 {n.Radius:0.#}m");
                if(n.rune is Rune.Field or Rune.Bolt)s.Append($"   {n.Lifetime:0.##}초");
                if(n.rune is Rune.Freeze or Rune.Pulse or Rune.Delay or Rune.After)s.Append($"   {n.time:0.##}초");
                if(n.rune==Rune.Copy)s.Append($"   {n.angle:0}°");
                if(n.rune==Rune.Fan)s.Append($"   {n.count}발");
            }
            return s.ToString();
        }

        // Diagram of a representative activation. Field spells get an incoming test shot.
        // No gameplay components, live timers or random state are touched here.
        void PlotRunes(Painter2D p,Rect rect,float scale,SpellRecipe skill)
        {
            Vector2 At(float x,float z)=>new(rect.center.x+x*scale,rect.center.y+(4-z)*scale);
            Color ink=Color.Lerp(SpellVisual.Tint(SpellVisual.First(skill)),new Color(.9f,.83f,.62f),.18f);
            Color gold=new(.84f,.7f,.39f),ice=new(.5f,.78f,.88f),fire=new(.86f,.45f,.27f);
            void Line(Vector2 a,Vector2 b,Color c,float width=2){
                p.strokeColor=c;p.lineWidth=width;p.BeginPath();p.MoveTo(a);p.LineTo(b);p.Stroke();
            }
            void Ring(Vector2 center,float r,Color c,float width=2){
                p.strokeColor=c;p.lineWidth=width;p.BeginPath();p.Arc(center,Mathf.Max(1,r),Angle.Degrees(0),Angle.Degrees(360));p.Stroke();
            }
            void Shot(Vector2 a,Vector2 b,float t,Color c){
                if(t<0||t>1.15f)return;
                var end=Vector2.Lerp(a,b,t);
                var dim=c;dim.a=.32f;
                Line(a,end,dim,1.5f);
                Line(Vector2.Lerp(a,b,t-.16f),end,c,3);
                Ring(end,3,c,4);
            }
            void Burst(Vector2 center,float phase,Color color){
                if(phase<0||phase>=1)return;
                color.a=1-phase;
                Ring(center,(.2f+phase)*scale*2,color,3);
            }
            float u=Mathf.Repeat((Time.unscaledTime-chartStart)/3.2f,1);
            Vector2 start=At(0,0),goal=At(0,8),middle=At(0,4);
            Inscription field=null,first=null,fan=null,delay=null;
            foreach(var n in skill.nodes){
                if(n.rune==Rune.Field)field=n;
                if(n.rune==Rune.Fan)fan=n;
                if(n.rune==Rune.Delay)delay=n;
                if(n.rune!=Rune.Cast)first??=n;
            }
            if(first==null)return;
            if(field!=null){
                var radius=scale*Mathf.Clamp(field.Radius,.9f,2.6f);
                Ring(middle,radius,ink);
                var a=Vector2.right*Mathf.Cos(u*6.283f)+Vector2.up*Mathf.Sin(u*6.283f);
                Ring(middle+a*radius,3,ink);
                if(skill.key=="starter-turret"){
                    Shot(middle,goal,u*3%1,gold);
                    Burst(goal,(u*3%1-.72f)*3,gold);return;
                }
                if(skill.key=="lab-shatter"){
                    Ring(middle,scale*(u<.45f?.85f:1.14f),u<.45f?ink:ice,5);Burst(middle,(u-.63f)*3,gold);return;
                }
                Shot(start,middle,u/.38f,gold);
                if(u<.38f)return;
                float release=skill.key is "starter-vault" or "starter-time"?.72f:.38f;
                if(u<release){Ring(middle,5,gold,4);Ring(middle,scale*.7f,ink,1);return;}
                float t=(u-release)/(1-release);
                Shot(middle,goal,t,gold);
                foreach(var n in skill.nodes)if(n.rune==Rune.Copy){
                    float x=Mathf.Tan(n.angle*Mathf.Deg2Rad)*4;
                    Shot(middle,At(x,8),t,ink);
                }
                if(skill.key=="starter-inject"&&fan!=null)
                    for(int i=0;i<fan.count;i++)Shot(At(0,6),At(i-2,8),(t-.5f)*2,ice);
                return;
            }
            if(first.motion==PathMode.Orbit){
                int count=fan?.count??1;
                for(int i=0;i<count;i++){
                    float ang=(u+(float)i/count)*6.283f;
                    var pos=At(1.75f*Mathf.Cos(ang),1.75f*Mathf.Sin(ang));
                    Ring(pos,4,ink,3);if((u*4)%1<.31f)Line(pos,goal,ink);
                }
                return;
            }
            if(first.rune==Rune.Warp){Burst(start,u*2,ink);Burst(goal,(u-.35f)*2,ink);Ring(u<.35f?start:goal,9,ink);return;}
            if(first.rune==Rune.Beam){Line(start,goal,ink,3);Burst(goal,u*2%1,ink);return;}
            if(first.motion==PathMode.Ricochet){
                var left=At(-3,3);var right=At(3,6);
                Line(At(-3,1),At(-3,6),gold);Line(At(3,4),At(3,8),gold);
                Shot(start,left,u*3,ink);Shot(left,right,u*3-1,ink);Shot(right,goal,u*3-2,ink);
                Burst(left,u*3-1,ink);Burst(right,u*3-2,ink);return;
            }
            if(first.rune==Rune.Build){
                for(int i=-3;i<=3;i++)if(u>.07f*(i+3))Line(At(i,5),At(i,5.8f),ink,scale*.88f);
                return;
            }
            if(first.rune is Rune.Matter or Rune.Flood or Rune.Alter or Rune.Blast){
                float phase=delay==null?.5f:Mathf.Clamp(delay.time/3.2f,.2f,.75f);
                for(int i=0;i<14;i++){
                    float t=(u*2+i*.23f)%1;
                    float x=Mathf.Sin(i*7.1f)*2.3f;
                    Vector2 from=skill.key=="lab-rain"?At(x,10):skill.key=="lab-spring"?start:middle;
                    Vector2 to=At(x,5+Mathf.Cos(i*4.3f)*1.3f);
                    Shot(from,to,skill.key=="lab-hanging-water"?.55f:t,u<phase?ink:skill.key switch{
                        "lab-oil" or "lab-cinders"=>fire,"lab-glass" or "lab-rain"=>ice,_=>ink});
                }
                Burst(middle,(u-phase)*2,ink);return;
            }
            if(skill.key=="starter-echo"){Shot(start,goal,u*2,gold);Shot(start,goal,u*2-.65f,ink);return;}
            bool branch=skill.key=="starter-branch";
            var impact=branch?middle:goal;
            Shot(start,impact,u*2,ink);
            if(u>.5f){
                Burst(impact,u*2-1,ink);
                if(fan!=null)for(int i=0;i<fan.count;i++){
                    float a=(fan.angle>=359?i*360f/fan.count:(i-(fan.count-1)*.5f)*fan.angle/Mathf.Max(1,fan.count-1))*Mathf.Deg2Rad;
                    Shot(impact,impact+new Vector2(Mathf.Sin(a),-Mathf.Cos(a))*scale*(branch?4:2),u*2-1,gold);
                }
            }
        }
    }
}
