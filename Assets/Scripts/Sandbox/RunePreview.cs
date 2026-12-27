using Boxsand.Magic;

namespace Boxsand
{
    public sealed partial class SpellWorkshop
    {
        static readonly string[] Names = {
            "시전", "투사체", "마법 영역", "폭발", "광선", "순간이동",
            "적중할 때", "소멸할 때", "시간 경과", "주기마다", "마법 진입", "수동 발동", "다른 마법 시전", "반사될 때", "표적 접근", "이동할 때",
            "부채꼴", "확률", "횟수 조건", "지연", "반복", "마법 호출", "메아리", "복제", "흡수", "방출", "시간 정지",
            "역반사", "소거", "효과 주입", "인력", "증폭", "자기 호출", "표적 조준", "물 생성", "구조물", "물질 생성", "물리 조작", "환경 감지"
        };
        static string Name(Rune r) => Names[(int)r];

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

    }
}
