# Gun Master

[English](README.md) · **한국어** · [简体中文](README.zh.md)

**Escape from Duckov(덕코프)** 용 총기 숙련도 시스템 모드입니다. 총기를 사용해 경험치를 얻고 레벨을 올려 무기를 강화하세요.

[![Steam Workshop](https://img.shields.io/badge/Steam%20Workshop-Gun%20Master-1b2838)](https://steamcommunity.com/sharedfiles/filedetails/?id=3633198448)
[![License](https://img.shields.io/badge/license-MIT-blue)](LICENSE)

> ⚠️ **이 모드는 하모니(Harmony) 모드를 필요로 합니다.**

![thumbnail](docs/thumb.png)

---

## 주요 기능

**총기 숙련도** — 권총, 기관단총, 돌격소총, 전투소총, 저격총, 샷건, 매그넘, 에너지 총, 활, 로켓이 헤드샷 적중·적 처치·헤드샷 킬 보너스로 경험치를 얻습니다. 레벨업할 때마다 15가지 스탯 중 하나가 무작위로 상승하며, 100레벨 이상도 지원합니다.

**근접무기 숙련도** — 일반 공격과 적 처치로 경험치를 얻고, 레벨업 시 근접무기 전용 7가지 스탯 중 하나가 상승합니다.

**스탯 포인트 모드** — 레벨업으로 얻은 포인트를 원하는 스탯에 직접 투자합니다. 레벨당 1포인트, 10레벨마다 추가 2포인트를 얻으며, 같은 스탯에 반복 투자하면 비용이 1씩 올라갑니다. 게임 내 돈을 소모해 초기화할 수 있습니다. 인벤토리 우클릭 → "숙련도" 또는 단축키(기본값 `K`)로 엽니다.

**마일스톤 기록관** — 목표 달성 현황과 마일스톤 통계를 보는 창입니다. 탭 필터링, 검색, 무기 그리드, 통계 사이드바를 제공합니다. 목표를 달성할 때마다 자유 포인트 1개를 얻습니다(최대 20개, 근접무기 19개). 기지에서 `H` 키로 열거나 Jeff(NPC)와 상호작용해 열 수 있습니다.

**숙련도 전승** — 30레벨 이상 무기에서 숙련도를 추출해 다른 무기로 전승합니다. 추출 과정에서 일부 숙련도가 손실되며, 낮은 확률로 온전히 전해지기도 합니다. 추출한 무기의 레벨·숙련도·스탯은 모두 초기화됩니다. 기지의 Jeff(NPC)와 상호작용해 엽니다.

**설정** — 자동/수동 분배 전환, 강화 배율(0.1배~10배), 경험치 획득량 배율(0.1배~10배), 경험치 아이콘 표시, 단축키 설정, 수동 백업(최대 10개), 무기 레벨 제한, 1포인트 고정 모드, 단축키 활성화 옵션을 제공합니다.

## 동작 방식

숙련도는 게임 자체의 데미지 이벤트로 동작하고, UI는 Harmony로 기존 패널에 얹습니다.

| 영역 | 후킹 지점 |
|---|---|
| 적중·헤드샷·처치 경험치 | `Health.OnHurt` / `Health.OnDead` 이벤트 |
| 아이템 아이콘의 레벨 뱃지 | `ItemDisplay.Setup` / `ItemDisplay.Refresh` |
| 우클릭 메뉴의 "숙련도" 항목 | `ItemOperationMenu.Initialize` / `Setup` |
| ESC 패널의 설정 탭 | `OptionsPanel.Setup` / `OptionsPanel.OnOpen` |
| Jeff(NPC) 상호작용 옵션 | `InteractableBase.Awake` / `Start` / `OnEnable` / `OnInteractStart` |
| 아이템 툴팁의 숙련도 정보 | `ItemHoveringUI.onSetupItem` / `onSetupMeta` |
| 맵 전환 시 저장·로드 | `SceneLoader.onStartedLoadingScene` / `onAfterSceneInitialize` |

숙련도 데이터는 각 아이템의 변수에 저장되므로 무기를 따라다니며 세이브/로드에도 유지됩니다.
목표와 마일스톤은 세이브 슬롯 단위로 저장됩니다.

기지/전투맵 판별은 씬 이름 매칭이 아니라 `LevelConfig.isBaseLevel` 로만 하고, 활성 씬은 절대 바꾸지
않습니다. 두 규칙 모두 이를 어겨서 특정 맵의 적 스폰이 멈춘 적이 있어 생긴 것입니다 —
[`docs/게임_씬_구조와_판별_규칙.md`](docs/게임_씬_구조와_판별_규칙.md) 참고.

## 설치

**스팀 창작마당 (권장)** — [창작마당 페이지](https://steamcommunity.com/sharedfiles/filedetails/?id=3633198448)에서 구독하세요. 하모니 모드도 함께 설치·활성화되어 있어야 합니다.

**수동 설치** — 빌드된 모드 폴더를 아래 경로에 복사합니다.

```
<Escape from Duckov>/Duckov_Data/Mods/GunMaster/
```

## 소스에서 빌드하기

준비물:

- [.NET SDK](https://dotnet.microsoft.com/download) — 10.0.x 에서 빌드·검증했습니다
- Escape from Duckov 설치 (Ducky SDK가 게임 어셈블리를 참조합니다)

```bash
git clone https://github.com/ing-gom/duckov-gun-master.git
cd GunMaster
dotnet build -c Release
```

빌드 결과물은 `<Escape from Duckov>/Duckov_Data/Mods/GunMaster/` 에 바로 배포되므로, 빌드 후 게임을 실행하면 됩니다.

게임이 스팀 기본 경로에 없다면 `Local.props.example` 을 `Local.props` 로 복사해 경로를 지정하세요.

```xml
<Project>
  <PropertyGroup>
    <DuckovFolder>D:\Games\Escape from Duckov\</DuckovFolder>
  </PropertyGroup>
</Project>
```

`Local.props` 는 git에서 제외되므로 개인 경로가 커밋되지 않습니다.

## 프로젝트 구조

| 경로 | 내용 |
|---|---|
| `ModBehaviour.cs` | 모드 진입점, 생명주기, 씬 이벤트, 단축키 |
| `Systems/` | 숙련도 로직, 경험치, 스탯 강화, 데이터 저장 |
| `Systems/PlayerProficiency/` | 플레이어 귀속 숙련도, 목표, 마일스톤 |
| `UI/` | 마일스톤 기록관, 숙련도 전승, 스탯 창, 숙련도 바 |
| `Patches/` | Harmony 패치 (아이템 표시, 옵션 패널, 상호작용) |
| `Helpers/` | 공용 헬퍼 (씬 판별, 타입 캐시, 로컬라이제이션, 세이브 슬롯) |
| `Settings/` | ESC 옵션 패널의 설정 탭 |
| `assets/` | `info.ini`, 로케일, 창작마당 설명, 아이콘 |
| `docs/` | 설계 문서 및 기술 노트 |

코드를 건드리기 전에 읽어두면 좋은 문서 두 개:

- [`docs/게임_씬_구조와_판별_규칙.md`](docs/게임_씬_구조와_판별_규칙.md) — 기지와 전투맵을 구분하는 방법, 그리고 이 게임에서 Unity 활성 씬을 절대 바꾸면 안 되는 이유. 이걸 잘못해서 특정 맵에서 적이 스폰되지 않는 버그가 있었습니다.
- [`docs/Troubleshooting_ErrorLog.md`](docs/Troubleshooting_ErrorLog.md) — 알려진 이슈와 로그 수집 방법.

## 버그 제보

[이슈](https://github.com/ing-gom/duckov-gun-master/issues)에 아래 내용을 함께 남겨주세요.

- `Player.log` (또는 마지막 200~300줄)
- 함께 켜둔 다른 모드 목록
- 재현한 맵 이름과 대략적인 플레이 시간
- 재현 방법

로그 파일 위치:

```
Windows   %USERPROFILE%\AppData\LocalLow\TeamSoda\Duckov\Player.log
macOS     ~/Library/Logs/TeamSoda/Duckov/Player.log
```

같은 폴더의 `Player-prev.log` 는 이전 세션 로그입니다. 이미 게임을 껐다면 다시 실행하기 전에 복사해 두세요.

## 주의사항

- **모드 비활성화** — 모드를 비활성화한 뒤 다시 활성화하면 무기에 부여된 숙련도 수치가 초기화될 수 있습니다.
- **비정상 종료** — 예기치 않게 종료되면 숙련도 수치가 초기화되거나 롤백될 수 있습니다.
- **백업 복원** — 모드 데이터는 최신 버전 기준으로 저장되므로, 이전 백업을 복원하면 현재 레벨링이 초기화될 수 있습니다.

## 크레딧

- 일부 아이콘은 [Icons8](https://icons8.com) 에서 가져왔으며 Icons8 라이선스를 따릅니다.
- 코드와 이미지는 AI의 도움을 받아 작성되었습니다.

## 라이선스

이 리포지토리의 소스 코드는 [MIT](LICENSE) 라이선스를 따릅니다. 서드파티 에셋은 각자의 라이선스를 유지하며, 자세한 내용은 [NOTICE.md](NOTICE.md) 를 참고하세요.

## 면책 조항

이 프로젝트는 비공식 팬 모드입니다. *Escape from Duckov* 와 관련된 모든 자산은 **TeamSoda** 의 소유입니다. 본 프로젝트는 TeamSoda와 제휴·보증·후원 관계가 없으며, 게임 에셋이나 디컴파일된 게임 코드를 포함하지 않습니다.

## 제작

inggom — Escape from Duckov 모드입니다. Slay the Spire 2 모드 [sts2-*](https://github.com/ing-gom?tab=repositories) 시리즈와 같은 제작자입니다.
