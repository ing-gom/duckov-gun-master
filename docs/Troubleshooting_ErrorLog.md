# GunMaster 버그 신고 및 에러 로그 수집 안내

## 에러 덤프 / 로그 파일 위치

Escape from Duckov(댁오브)는 Unity 기반이라, 게임 실행 중 `Debug.Log` / 예외 메시지가 다음 로그 파일에 쌓입니다.

### Windows
```
C:\Users\[사용자이름]\AppData\LocalLow\TeamSoda\Duckov\Player.log
C:\Users\[사용자이름]\AppData\LocalLow\TeamSoda\Duckov\Player-prev.log
```

- **Player.log**: 현재 플레이 세션 로그  
- **Player-prev.log**: 게임을 한 번 실행한 뒤 생성되는 이전 세션 백업 로그  

### macOS
```
~/Library/Logs/TeamSoda/Duckov/Player.log
~/Library/Logs/TeamSoda/Duckov/Player-prev.log
```

## 버그 재현 시 로그 수집 방법

1. **재현 전**: 가능하면 `Player.log`를 백업해 두거나 다른 폴더로 복사해 둡니다.  
2. **버그 재현**: 문제가 나는 상황(예: Lab 37에서 몇 분 플레이 후 몹/설정 사라짐)을 그대로 재현합니다.  
3. **재현 직후**: 게임을 종료하기 **전에** 아래 폴더에서 `Player.log`를 복사합니다.  
   - Windows: `%USERPROFILE%\AppData\LocalLow\TeamSoda\Duckov\`  
4. **제공**: 버그 신고 시 다음을 함께 알려주시면 도움이 됩니다.  
   - `Player.log` 파일 전체(또는 마지막 200~300줄)  
   - 사용 중인 다른 모드 목록  
   - 재현한 맵 이름(예: Lab 37)  
   - 현상이 발생하기까지 대략 시간(예: 맵 입장 후 2~3분)  

## 알려진 이슈

### 1. 37번 실험 구역(Lab 37)에서 몹이 안 나오고 ESC 설정 탭이 사라지는 현상 — 원인 확인/수정됨

- **증상**: 37번 실험 구역에서 적 NPC가 나오지 않거나 플레이 도중 전부 사라지고, ESC 메뉴의 GunMaster 설정 탭이 보이지 않음.  
- **원인 (확정)**: 씬 이름 부분 문자열(Contains) 매칭 버그.

1. 37번 실험 구역의 실제 씬 이름은 **`Level_SnowMilitaryBase`** (`Korean.csv`: `Level_SnowMilitaryBase = "37번 실험 구역"`)입니다.  
   모드의 `IsBaseScene()` 이 `sceneName.Contains("Base")` 로 판별했기 때문에 **이 전투맵을 기지로 오판**했습니다.  
   (`Level_SnowMilitaryBase_ColdStorage` 도 동일)
2. 그 결과 기지 전용 기능인 **마일스톤 기록관 창(H키)이 전투맵 안에서 열립니다.**
3. 이 창은 `SceneManager.CreateScene()` 으로 UI 전용 씬을 만든 뒤 **`SetActiveScene()` 으로 활성 씬을 가져갑니다.**  
   게임의 `Duckov.Utilities.SetActiveByPlayerDistance` 는 **활성 씬의 등록 목록만** 매 FixedUpdate 처리하여
   적을 플레이어 거리 기준으로 켜고 끄기 때문에, 활성 씬을 빼앗기면 **그 맵의 적이 다시 활성화되지 않습니다** → 몹이 안 보임.
4. 창을 닫을 때 활성 씬(UI 씬)을 그대로 언로드하므로 Unity가 임의의 씬(대개 `Level_..._Main`)을 활성 씬으로 승격시킵니다.  
   `IsMainMenuScene()` 이 `Contains("_Main")` 이었기 때문에 이 상태를 **메인메뉴로 오판 → `RemoveSettingsTab()`** → ESC 설정 탭이 사라짐.

- **수정 (v1.4.8)**
  - `Helpers/SceneHelper.cs` 추가: 기지/메인메뉴 판별을 한곳으로 통일.
    - 기지 판별은 게임이 레벨에 직접 지정한 `LevelManager.Instance.IsBaseLevel` 을 우선 사용하고,
      폴백도 `Contains` 가 아니라 `"Base"` 정확 일치 / `"Base_"` 접두사로만 판정.
    - 메인메뉴 판별에서 `"_Main"` 부분 매칭 제거(모든 전투맵 메인 씬이 `Level_XXX_Main`).
  - 중복 구현되어 있던 `IsBaseScene()` 5곳(`ModBehaviour`, `ProficiencySettings`, `PlayerProficiencySystem`,
    `WeaponProficiencyDataManager`, `WeaponProficiencySystem`)을 모두 `SceneHelper` 로 통합.
  - `PlayerProficiencyWindowCanvas` / `ExperienceInheritanceWindowCanvas`:
    UI 씬 생성 전 활성 씬을 기억해 두고, **UI 생성 직후와 씬 언로드 직전에 원래 활성 씬으로 복원**.

**그래도 재현된다면**  
- 위와 같이 **Player.log**를 수집해 주시면, 예외/에러 메시지를 기준으로 원인 추적에 활용할 수 있습니다.  
- 가능하면 **GunMaster만 켠 상태**와 **다른 모드와 함께 켠 상태**를 나눠 재현해 보시고, 각각 로그를 남겨 주시면 좋습니다.  

### 2. 경험치 이전(상속) 창에 부착물이 뜨는 문제

- **증상**: Bunker 기지의 상속 창에 무기뿐 아니라 “Sniper Rifle Muzzle Brake”, “Sniper Rifle suppressor”, “Quick stock” 같은 부착물이 함께 표시됨.  
- **대응**: 게임에서 부착물 아이템에 붙는 태그(예: `WeaponMod`, `Attachment`)를 이용해, **경험치 이전 목록에서는 “장비 가능한 무기”만 나오도록** 필터를 추가했습니다.  
  - `GunHelper.IsWeaponAttachment`, `IsEquippableWeapon` 추가  
  - 상속 창 소스/대상 목록은 `IsEquippableWeapon`으로만 수집  
- 만약 다른 부착물이 여전히 목록에 보이면, 해당 아이템에 붙은 태그 이름을 알려주시면 `WeaponAttachmentTags`에 추가해 반영할 수 있습니다.  

---

이 문서는 버그 피드백과 로그 수집 방법 안내용입니다. 에러 로그 문서화 규칙은 프로젝트 루트의 `docs/1.2 이전/ErrorLoggingGuidelines.md`를 참고하세요.
