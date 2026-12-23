# 능력 공방

Unity 6000.0.62f1에서 `Assets/Scenes/SampleScene.unity`를 실행하고 **Tab**으로 공방을 연다. [실행 화면](../../Preview/AbilityWorkshop.png)

1. 오른쪽에 OpenAI API 키를 입력하면 [GPT-6.1 Sol](https://developers.openai.com/api/docs/models/gpt-6.1-sol)을 쓴다. 키는 실행 중에만 유지된다. **키 지우기**로 즉시 비울 수 있다. 키가 있으면 API 오류 시 그대로 오류를 표시한다.
2. 키가 비어 있으면 Windows x64에서 이 PC의 Qwen3-4B-Instruct-2507 Q4_K_M을 사용한다. 이 모델은 GPT와 별개다. 생성 시에만 llama.cpp를 루프백 주소에 띄우고 생성이 끝나거나 취소하면 종료한다. 전투나 저장한 능력 재사용에는 모델이 필요 없다.
3. **새로 생성**은 입력한 문장으로 시작한다. **수정 요청**은 현재 Lua와 바꿀 내용을 함께 보낸다. GPT를 쓸 때는 요청과 API 설명, 수정할 코드가 OpenAI로 전송된다. 자동 수정을 켜면 검증 오류와 실패한 코드를 포함해 한 번 더 호출할 수 있다. API 비용은 별도다. 키를 프롬프트나 스크립트에 적지 않는다.
4. **Lua 보기 · 직접 편집**에서 코드를 수정하고 **Lua 검증**을 누를 수도 있다. 이 작업과 대표 시연은 모델을 호출하지 않는다. 상단 1~5에서 장착 위치를 정한다.
5. 가상 실험장은 실제 월드를 바꾸지 않는다. **시험 장착**은 선택한 슬롯을 임시로 바꾼다. 이 상태에서 게임으로 돌아가 사용한 마법은 월드에 실제로 작용한다. **시험 해제**로 장착만 되돌린다. **저장 · 장착**으로 확정한다. 수정본은 새 항목으로 추가된다.
6. 기존 주문과 장착 위치는 `boxsand-spells-v1.json`에 유지된다. Lua, 프롬프트, 속성, 버전, 검증 결과도 함께 기록한다. API 키와 실행 권한은 저장하지 않는다. 시작 시 장착한 능력을 다시 검증하고 그 외에는 선택할 때 검증한다.

## 마법을 살펴보는 방법

**기본 마법**에서 항목을 선택하면 이름 아래에 설명, 가운데에 작동 예시, 오른쪽에 발동 조건과 룬 수치가 표시된다. [쌍둥이 거울](../../Preview/MirrorWorkshop.png)은 거울 영역에 다른 탄이 들어갈 때 원래 탄에 좌우 23° 복제탄을 더한다. **다시 보기**로 반복할 수 있다. 이 평면 도식은 효과를 이해하기 위한 예시다. 실제 지형과 피격 결과는 시험 장착 후 확인한다.

**대표 시연**에서 [서리 포탑 · 수호대](../../Preview/FrostSentry.png)와 **서리 분신 연계**를 고를 수 있다. 옛 Lua 주문은 그대로 남는다. 예전 서리 포탑이나 은신을 잔상으로 표현한 주문을 선택하면 오른쪽에 개선 예제를 여는 버튼이 보인다. 예제를 **시험 장착**하고 원하는 슬롯에 **저장 · 장착**한다. 기본 마법 **별의 포탑**은 기존 룬 영역의 동작을 유지한다.

## 시전과 대가

좌클릭으로 시전한다. 충전형은 최대 2초간 누른 뒤 놓고, 전환형은 다시 클릭해 끈다. 자동형은 해당 슬롯을 선택한 동안 발동한다. 자동형과 전환형은 한 회차가 끝나고 재사용 시간이 지나면 기력을 다시 지불한다. 슬롯을 바꾸면 유지가 끝난다. **F**로 수동 신호를 보내고 **F3**으로 상세 실행 기록과 비용을 본다. **R**은 기존 구역의 초기화 규칙을 따른다. 물질 생성과 지형 변경은 02 실험장 및 탐사 월드에서 시험한다.

가상 실험은 9개 상황에서 0.05초 간격으로 Lua와 예약 사건을 실행한다. 표적 수와 이동, 사거리, 물·나무·금속·기름·얼음·용암, 피격과 수동 신호, 충전량을 달리한다. 물질 표본에는 기존 MatterRules를 사용한다. 단순화한 충돌과 물질 표본을 사용하므로 전체 월드의 유체, 복잡한 무너짐이나 연쇄 전투를 정확히 예측하지는 않는다. 미리보기는 첫 상황의 평면 경로다. 수치는 각 상황의 최대치이며 물질 변화에는 중복이 포함된다.

[AbilityCost.Price](../../Assets/Scripts/Abilities/AbilityModel.cs)가 기력과 재사용 시간을 산정한다. 이는 임시 공식이다. 스크립트에서는 비용을 지정할 수 없다. 공격과 환경 처리에는 기존 SpellWorld, SpellBody, RangeGate, WildMatter 경로를 사용한다.

## Lua

[명령과 인수](../../Assets/Scripts/Abilities/AbilityApi.cs)의 Manual이 모델에도 제공된다. [중력의 씨앗](../../Assets/Scripts/Abilities/AbilityExamples.cs)은 적중 후 물질과 물체를 끌어당기고 냉각한 뒤 폭발한다.

```lua
function on_cast()
  local x,y,z=origin()
  local dx,dy,dz=forward()
  bolt(x,y,z,dx,dy,dz,21,0.2,4,'Frost','Straight')
end
function on_hit(x,y,z)
  alter(x,y,z,2,'Cool',-40)
end
```

좌표 단위는 m, 시간 단위는 초다. 스칼라 변수, 조건, 반복, 함수와 클로저를 쓴다. 테이블과 문자열 연결, 가변 인수, 외부 라이브러리, 시스템 호출은 제공하지 않는다. `shape`는 장식이고 `bolt`는 충돌하는 주문이다. `build`와 `matter`는 월드 재료를 사용한다. `timescale`은 투사체와 대련 상대에, `past`는 시전 중 최근 5초간 시전자 위치에 적용된다. 지원되지 않는 세계 법칙이나 임의의 메시·셰이더는 생성할 수 없다.

한 회차의 제한은 15초, 생성 24개, 예약 24개, API 호출 2,600회, 명령 440개, 콜백 360회다. Lua 재개마다 인터프리터 명령량도 제한한다. 동시에 최대 8회 시전하고 장식은 48개까지 재사용한다. 게임의 기존 구역별 처리량 제한도 그대로 적용된다. 이 제한은 운영체제 수준의 프로세스·메모리 격리가 아니다.

### 신체 상태와 설치물

```lua
function on_cast()
  state('visibility',0,1.5)
  state('noise',0,1.5)
  local x,y,z=player()
  local dx,dy,dz=forward()
  dx,dy,dz=normalize(dx,0,dz)
  local id=spawn(x+dx*2.5,y,z+dz*2.5,'turret',80,0,'Frost',1.4)
  arm(id,24,0.8,32,'Frost')
end
```

- `state(name,factor,seconds)`는 남은 시전 시간 이내에서 시야 노출 `visibility`, 이동 소음 `noise`를 0~1, 이동 속도 `speed`를 0~2로 조절한다. `read_state(name)`으로 현재 배율을 읽는다. 완전 은신은 고블린의 시야를 끊고 플레이어에게 로브 윤곽을 남긴다. 고블린은 마지막으로 본 곳이나 소리가 난 곳을 수색할 수 있다. 이동 소음을 없애도 시전음과 폭발음, 피격 판정은 유지된다.
- `strike(x,y,z,radius,aspect)`는 지형을 파지 않고 가까운 적을 타격한다. `lift(x,y,z,radius,impulse)`는 대상의 `ILaunchReaction.Launch`를 호출한다. 고블린은 공중 모션을 연결하기 전까지 수평 밀림만 받는다.
- `spawn(x,y,z,form,hp,seconds,aspect,threat)`는 지면에 설치하고 ID를 돌려준다. 형태는 `turret`, `wall`, `pillar`, `crystal`, `decoy`다. 체력은 1~200, 수명은 0.1~120초 또는 0으로 설정한다. 수명 0은 시간 만료가 없다. 위협도 0~3은 적의 표적 선택에 영향을 준다. 분신은 통과할 수 있다.
- `arm(id,range,interval,speed,aspect)`으로 사거리 2~30m, 발사 간격 0.45~4초, 탄속 10~50m/s의 자동 무장을 설정한다. 같은 시전에서 `position(id)`, `durability(id)`, `harm(id,amount)`, `repair(id,amount)`, `remove(id)`를 쓴다. 피격 직후 체력바가 보이며 세부 수치는 F3에 연결된다.
- 일반 시전의 설치물은 Lua가 끝나도 남는다. 최대 4개까지 유지하며 체력이 소진되거나 지반이 사라지거나 60m 밖으로 멀어지면 사라진다. 사망, 구역 초기화, 월드 전환 때도 정리한다. 자동형과 전환형은 해당 회차가 끝나면 정리한다. 설치물 자체는 저장하지 않는다.
- 가상 실험은 최대 15초까지 피해와 은신, 설치물 체력 및 자동 사격을 평가한다. 그 이후의 가치는 수명에 따른 가중치로 근사한다. 모델 생성에서는 은신·공격 포탑·적 띄우기 같은 일부 표현과 실행 결과를 대조한다. 이 검사는 모든 자연어 요구를 보증하지 않는다. 직접 편집은 Lua 실행 검증을 거친다.

## 로컬 준비와 확인

이 PC에 준비한 파일은 Git에서 제외하는 `Build/AbilityAI`에 있다. 새 Windows PC에서는 프로젝트 루트에서 다음을 실행한다. [모델](https://huggingface.co/unsloth/Qwen3-4B-Instruct-2507-GGUF) 약 2.5GB와 [llama.cpp](https://github.com/ggml-org/llama.cpp/releases/tag/b13655)를 받고 파일 해시를 검사한다. 독립 실행 빌드는 실행 파일 옆의 `Build/AbilityAI`를 찾는다.

```powershell
./Tools/Abilities/SetupLocal.ps1
```

[MoonSharp 2.0.0](https://www.nuget.org/packages/MoonSharp/2.0.0) netstandard1.6 DLL과 [라이선스](../../Assets/Plugins/MoonSharp/LICENSE.txt)를 포함했다. 외부 모델과 실행기는 Git에 포함하지 않는다.

Unity 배치 테스트는 열려 있지 않은 프로젝트 복사본에서 실행한다. `-projectPath`는 해당 복사본을 가리켜야 한다.

- `-batchmode -nographics -executeMethod AbilityChecks.Run -quit`으로 허용 API, 실행 제한, 저장 데이터, GPT 응답 파싱과 Lua 재사용을 확인한다.
- `-batchmode -nographics -executeMethod AbilityChecks.Local`로 로컬 모델에 한국어로 회복 주문과 서리 포탑을 요청한다.
- `-batchmode -force-d3d11 -executeMethod MatterCheck.Run -constructCheck`로 기본 마법 23종의 설명, 포탑의 장기 발사와 피격·파괴, 은신과 해제, 근접 피해를 확인한다. `Logs/Mirror.png`와 `Logs/FrostVolley.png`에 화면을 기록한다.
- `-batchmode -force-d3d11 -executeMethod MatterCheck.Run -abilityCheck`로 공방 UI, 대가, 실제 지형 파괴, 물 생성과 결빙, 별도 탐사 월드 저장 및 재접속을 확인한다. 화면은 `Logs/AbilityWorkshop.png`에 기록한다.
