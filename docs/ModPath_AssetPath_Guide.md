# 모드 경로 / 에셋 경로 인식 가이드

에셋(아이콘, Locales 등)을 로드할 때 **어떤 경로를 써야 하는지**, **왜 경로를 못 찾는지**, **환경별 차이**를 정리한 문서입니다.

---

## 1. 사용해야 하는 경로 (환경별)

| 환경 | 모드 루트 경로 예시 | 비고 |
|------|---------------------|------|
| **Steam Workshop** | `C:\Program Files (x86)\Steam\steamapps\workshop\content\3167020\<워크샵ID>\` | DLL이 이 폴더 또는 하위에 있음. 루트에 `assets/icon`, `assets/Locales` 있어야 함. |
| **수동 설치 (게임 Mods)** | `...\Escape from Duckov\Duckov_Data\Mods\GunMaster\` | 게임이 로드하는 Mods 폴더. |
| **개발(IDE/빌드)** | `...\test_modes\src\GunMaster\` 또는 `...\GunMaster\bin\` 상위 | Assembly.Location이 빌드 출력 폴더를 가리킴. |

**에셋 기준 경로 (모드 루트 기준):**

- 아이콘: `{모드루트}/assets/icon/` 또는 `{모드루트}/icon/`
- 로컬라이즈: `{모드루트}/assets/Locales/`

---

## 2. 왜 에셋 경로를 못 읽어오는가?

### 2.1 로더가 경로를 주지 않는 경우

- **ModInfo**에 `path`/`rootPath`/`directory` 같은 속성이 없거나, 로더가 채우지 않으면 `GetModRootPath()`가 항상 null입니다.
- 이때만 Assembly/CurrentDirectory 등 **추정 경로**에 의존하게 되고, 환경에 따라 추정이 틀리면 실패합니다.

### 2.2 Assembly.Location 차이

- **개발/로컬 빌드**: `Assembly.Location` = 빌드 출력 폴더 (예: `...\GunMaster\bin\Debug\GunMaster.dll`).  
  → 부모를 타고 올라가 **GunMaster** 폴더를 찾으면 보통 `src\GunMaster` 또는 프로젝트 루트의 `GunMaster`가 됨.
- **Steam Workshop**: DLL이 워크샵 폴더에 있으면 (예: `...\workshop\content\3167020\123456\GunMaster.dll`), 그 **부모 폴더**가 모드 루트입니다.  
  → 우리 코드는 경로에 `workshop` + `content`가 있으면 부모를 모드 루트로 사용합니다.
- **문제 상황**:  
  - 로더가 DLL을 **다른 위치에서 로드**하거나,  
  - **메모리/다른 드라이브**에서 로드하면 `Location`이 빈 문자열이거나, 실제 모드 폴더와 다를 수 있어서 **에셋 경로 추론이 실패**합니다.

### 2.3 Application.dataPath / CurrentDirectory 차이

- **실행 환경**:  
  - `Application.dataPath` = `...\Duckov_Data` (Unity 기본).  
  - `Directory.GetCurrentDirectory()` = 게임 실행 파일이 실행된 **작업 디렉터리** (런처/Steam에 따라 다를 수 있음).
- **대안 경로**로 다음을 시도합니다:  
  `Duckov_Data/Mods/GunMaster`, `CurrentDirectory/Mods/GunMaster`, `CurrentDirectory/GunMaster`, `CurrentDirectory`.  
  여기서 **실제 모드가 설치된 위치**와 일치하지 않으면 (예: Workshop은 `workshop/content/...`에 있음) **에셋을 찾지 못합니다**.

### 2.4 폴더 구조 불일치

- 코드는 **모드 루트** 아래에 `assets/icon` 또는 `icon`이 있다고 가정합니다.
- Workshop/배포 구조가 `assets/icon` 없이 다른 이름이거나, 루트가 한 단계 더 안/밖이면 **경로는 잡혀도** 해당 폴더가 없어서 “경로는 있는데 에셋 없음”이 됩니다.

---

## 3. 환경별 차이 요약

| 구분 | 개발(로컬) | Steam Workshop | 수동 설치(Mods) |
|------|------------|----------------|------------------|
| **DLL 위치** | 빌드 출력 (bin/Debug 등) | workshop/content/.../ | Duckov_Data/Mods/GunMaster/ |
| **ModInfo.path** | 있을 수도 없음 | 로더가 채우면 가장 확실 | 로더가 채우면 가장 확실 |
| **Assembly 기반 추론** | GunMaster 부모 찾기로 가능 | workshop+content면 부모 사용 | GunMaster 부모 찾기로 가능 |
| **dataPath/CurrentDirectory** | 게임 실행 경로에 따라 다름 | 보통 모드 폴더와 무관 | Mods/GunMaster 있을 수 있음 |

**정리:**  
- **로더가 ModInfo에 모드 루트 경로를 넣어 주는 경우** → 그 경로를 쓰는 것이 가장 안정적입니다.  
- **그렇지 않으면** Assembly(Workshop 여부 포함)와 dataPath/CurrentDirectory 대안에 의존하는데, 실행 환경에 따라 이 중 하나만 맞을 수 있어서 “어떤 환경에서는 되고 어떤 환경에서는 안 된다”가 발생합니다.

---

## 4. 코드에서의 탐색 순서 (GetModPath)

1. **ProficiencySettings.GetModRootPath()**  
   - 저장된 ModInfo에서 리플렉션으로 `path`, `Path`, `rootPath`, `directory` 등 문자열 속성 탐색.  
   - 값이 있고 해당 경로가 디렉터리로 존재하면 그 경로 사용.

2. **Assembly.Location**  
   - 경로에 `workshop` + `content` 포함 → DLL 부모 = 모드 루트.  
   - 아니면 부모를 타고 올라가며 **이름이 "GunMaster"인 폴더**를 모드 루트로 사용.

3. **대안 경로**  
   - `Application.dataPath` + `Mods/GunMaster`  
   - `Directory.GetCurrentDirectory()` + `Mods/GunMaster`, `GunMaster`, 현재 디렉터리.  
   - 각 후보에 대해 `assets/icon` 또는 `icon` 폴더가 있는지 확인 후, 있으면 해당 경로를 모드 루트로 사용.

4. **모두 실패** → null 반환 → “모드 경로를 찾을 수 없어 아이콘을 로드할 수 없습니다” 등으로 이어짐.

---

## 5. 디버그 시 확인할 것

Player.log에서 다음 로그로 **어디까지 시도했는지** 확인할 수 있습니다.

- `[PlayerProficiency] GetModPath: 탐색 시작`
- `GetModPath: ModRootPath 사용 = ...` → 로더 경로 사용 중.
- `GetModPath: ProficiencySettings.GetModRootPath() 비어있음` → ModInfo 경로 미제공.
- `GetModPath: Assembly.Location = ...` → DLL 경로.
- `GetModPath: Workshop 경로 사용` / `GunMaster 부모 폴더 사용` → Assembly 기반 성공.
- `GetModPath: possiblePaths[i] = ..., 디렉터리존재=..., assets/icon=..., icon=...` → 대안 경로 각각 존재 여부.
- `GetModPath: 모든 경로 탐색 실패` → 위 단계 모두 실패.

**경로를 인식하지 못하는 경우:**

1. **GetModRootPath가 비어 있는지**  
   - 비어 있으면 로더/게임이 ModInfo에 경로를 넣지 않는 것입니다.  
   - 가능하면 해당 로더/API 문서에서 “모드 루트 경로” 속성 이름을 확인하고, `ProficiencySettings.GetModRootPath()`의 리플렉션 후보에 추가하세요.

2. **Assembly.Location 값**  
   - 비어 있거나, 실제 모드 폴더와 다른가요?  
   - 워크샵인데 `workshop`/`content`가 안 나오면, 로더가 DLL을 복사해서 다른 경로에서 로드했을 수 있습니다.

3. **possiblePaths 로그**  
   - `디렉터리존재=true`인데 `assets/icon=false`, `icon=false`이면 **폴더 구조**가 예상과 다릅니다.  
   - 실제 배포/워크샵 구조에 `assets/icon` 또는 `icon`이 있는지 확인하세요.

4. **실제로 사용해야 할 경로**  
   - 게임을 실행한 뒤, **실제 모드가 설치된 폴더**(워크샵 ID 폴더 또는 Mods\GunMaster)를 열어서  
     `assets\icon`, `assets\Locales` 존재 여부를 확인하고,  
     그 **부모 폴더 경로**가 위 로그에 나온 후보 중 하나와 일치하는지 비교하면 됩니다.

---

## 6. 요약

- **사용해야 하는 경로**: 환경별로 **모드 루트** = Workshop 폴더 또는 `Duckov_Data\Mods\GunMaster` 또는 개발 시 `GunMaster` 프로젝트 루트. 에셋은 `{모드루트}/assets/icon`, `{모드루트}/assets/Locales` 등.
- **못 읽어오는 이유**: (1) 로더가 ModInfo에 경로를 안 넣음, (2) Assembly.Location이 모드 폴더와 다름, (3) dataPath/CurrentDirectory가 실제 설치 위치와 다름, (4) 폴더 구조가 `assets/icon` 또는 `icon`이 아님.
- **차이**: 개발은 DLL/프로젝트 기준, Workshop은 워크샵 폴더 기준, 수동 설치는 Mods 폴더 기준이라, **한 가지 방법만으로는 모든 환경을 커버하기 어렵기 때문에** 위와 같이 여러 fallback을 두고, 로그로 어떤 경로가 시도되었는지 확인하는 것이 좋습니다.
