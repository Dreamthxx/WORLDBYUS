# WORLDBYUS · 이펙트 라이브러리

[움직임 비교와 Lua 복사](Preview/EffectLibrary.html) · [기술언어](기술언어.md) · [시각 기준](ART_DIRECTION.md)

`emit`은 입자 모양 12종과 이동 경로 10종으로 120개 조합을 만든다. 비교 화면은 Unity에서 같은 색과 속도로 촬영했다. 입자 모양을 선택하면 아래 10개 경로가 함께 바뀐다. 경로를 선택하면 해당 조합의 코드를 복사할 수 있다.

아래 정지 그림은 경로를 읽기 쉽도록 여러 프레임을 겹치고 크기를 조정했다. 위의 움직임 비교 화면에서 원래 프레임을 볼 수 있다.

![파편 한 종류로 비교한 이동 경로](Preview/EffectPaths.png)

## 모양과 경로

파편 `shard` · 박편 `flake` · 잔상 `streak` · 불씨 `ember` · 돌조각 `chip` · 잎 `leaf` · 물방울 `drop` · 불꽃 `spark` · 바늘 `needle` · 꽃잎 `petal` · 잿조각 `cinder` · 결정 `prism`

| 경로 | 이름 | 움직임 |
| --- | --- | --- |
| 원뿔 | `cone` | 축을 중심으로 정해진 각도 안에서 퍼져요. |
| 고리 | `ring` | 축에 수직인 원을 그리며 퍼져요. |
| 소용돌이 | `vortex` | 회전하면서 위로 갈수록 넓게 퍼져요. |
| 불길 | `flame` | 옆으로 퍼졌다가 끝에서 모여요. |
| 흡수 | `inward` | 바깥에서 중심으로 수렴해요. |
| 나선 | `helix` | 반경을 유지하며 축을 따라 돌아 올라가요. |
| 폭발 | `burst` | 사방으로 빠르게 튀어나온 뒤 느려져요. |
| 부채꼴 | `fan` | 한 평면에서 좌우로 펼쳐져요. |
| 파동 | `wave` | 퍼지는 원이 위아래로 한 번 출렁여요. |
| 분수 | `fountain` | 바깥으로 솟아 포물선을 그리며 떨어져요. |

시작점, 방향, 색 두 가지, 수량, 속도, 크기, 수명, 퍼지는 각도, 수직 가속도, 회전 속도를 바꿀 수 있다. 회전 속도가 0이면 나선도 꼬이지 않는다. 예전 저장본의 단독 이름 `flame`, `ring`, `vortex`, `shard`, `flake`, `streak`도 유지한다.

```lua
function on_cast()
 local x,y,z=player()
 emit(x,y+1,z,0,1,0,'spark:inward','violet','white',16,4,0.045,0.32,40,0,210)
 after(0.32,function()
  emit(x,y+1,z,0,1,0,'prism:burst','white','ice',24,3,0.08,0.7,60,-3,90)
 end)
end
```

## 시전과 충돌

- `ribbon`은 폭이 변하는 호를 그린다. 칼날의 궤적, 회전하는 바람, 나선형 띠에 쓸 수 있다.
- `line`은 두 지점을 잇고 `pop`은 한 지점을 강조한다. `line`에 `Storm`을 주거나 전격 단발 빔을 쏘면 가지가 뻗는 [전격](Preview/StormStudy.png)이 보인다. 지속 빔은 조준을 따라간다.
- [화염구](Preview/Flame.gif)의 `bolt`는 구형 중심과 불길을 함께 그린다. [공허 금고](Preview/VoidField.gif)는 포획 지점 주위를 입체적으로 감싼다.
- `emit`, `ribbon`, `line`, `pop`은 시각 효과다. 피해나 지형 변화는 별도의 명령으로 결정한다.

충돌 파편은 속성에 따라 아래 조합을 쓴다. 동시 입자 수가 128개 미만일 때만 잔여 입자를 추가한다.

| 속성 | 충돌 방향 | 잔여 입자 |
| --- | --- | --- |
| 불 | ember:fountain | cinder:flame |
| 서리 | prism:cone | flake:fountain |
| 공허 | cinder:inward | spark:vortex |
| 전격 | needle:burst | spark:cone |
| 바람 | leaf:helix | petal:wave |
| 물 | drop:fountain | flake:wave |
| 태양 | spark:ring | ember:helix |
| 무속성 | chip:cone | shard:fountain |
| 비전 | petal:wave | prism:inward |

`emit` 한 번에 1~48개, 시전당 누적 입자 512개와 리본 32개까지 허용한다. 같은 장면에서 동시에 표시할 수 있는 수는 입자 256개와 리본 16개다. 동시에 여러 번 터지면 일부가 생략된다.

## 게임에서 확인하기

**Tab → 시연 마법 → 벌목 번개**를 선택한다. 58m 안의 목재 표면에 빛이 모이고 0.32초 후 전격과 파편이 터진다. 시연은 가상 무대에서 실행된다. 직접 확인하려면 연습장 관문을 지나 **월드 상호작용 연습장**의 목재 벽을 조준한다. 표적 연습장의 바닥에서는 발동하지 않는다. 시험 장착 후 실제로 시전하면 `blast`가 충돌점 반경 1.35m의 주변 지형에도 영향을 준다.

![공방의 벌목 번개](Preview/TimberBolt.gif)
