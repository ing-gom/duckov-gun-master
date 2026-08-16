# 로컬라이제이션 패턴 가이드

## 개요

GunMaster 모드에서 로컬라이제이션을 사용하는 표준 패턴을 설명합니다.

## 기본 원칙

1. **`LK.cs` 파일에 상수 선언**
   - 모든 로컬라이제이션 키는 `LK.cs` 파일의 `LK.UI` 클래스에 상수로 선언됩니다.
   - 예: `public const string ExperienceInheritanceTitle = "experience_inheritance_title";`

2. **`using Ducky.Sdk.Localizations;`만 사용**
   - `using static GunMaster.LK;`는 **사용하지 않습니다**.
   - `Ducky.Sdk.Localizations` 네임스페이스만 import하면 `L` 클래스를 자동으로 사용할 수 있습니다.

3. **`L.UI.키이름` 직접 사용**
   - `L.UI.ExperienceInheritanceTitle`을 직접 사용하면 자동으로 로컬라이즈된 텍스트를 반환합니다.
   - `StatLocalizationHelper.GetGameLocalizedText()` 같은 래퍼 함수는 **필요 없습니다**.

## 사용 방법

### 1. LK.cs에 키 선언

```csharp
// LK.cs
namespace GunMaster;

[LanguageSupport("zh", "en", "ko", "zh-hant")]
public static class LK
{
    public static class UI
    {
        public const string ExperienceInheritanceTitle = "experience_inheritance_title";
        public const string ExperienceInheritanceSource = "experience_inheritance_source";
        // ... 기타 키들
    }
}
```

### 2. 코드에서 사용

```csharp
using Ducky.Sdk.Localizations;  // 이것만 사용

namespace GunMaster.UI
{
    public class MyWindow
    {
        private void CreateUI()
        {
            // L.UI.키이름을 직접 사용 (자동으로 로컬라이즈된 텍스트 반환)
            TextMeshProUGUI titleText = ...;
            titleText.text = L.UI.ExperienceInheritanceTitle;
            
            // 또는 변수에 할당
            string title = L.UI.ExperienceInheritanceTitle;
        }
    }
}
```

## 중요 사항

### ❌ 잘못된 사용

```csharp
// 잘못된 예시 1: using static 사용
using static GunMaster.LK;  // 사용하지 않음!

// 잘못된 예시 2: LK.UI 직접 사용
string text = LK.UI.ExperienceInheritanceTitle;  // 사용하지 않음!

// 잘못된 예시 3: StatLocalizationHelper 래퍼 사용
string text = StatLocalizationHelper.GetGameLocalizedText(L.UI.ExperienceInheritanceTitle) ?? "기본값";  // 불필요!
```

### ✅ 올바른 사용

```csharp
// 올바른 예시
using Ducky.Sdk.Localizations;  // 이것만 사용

// L.UI.키이름을 직접 사용 (자동으로 로컬라이즈된 텍스트 반환)
titleText.text = L.UI.ExperienceInheritanceTitle;
```

## 로컬라이제이션 키 추가 절차

1. **LK.cs에 상수 추가**
   ```csharp
   public static class UI
   {
       public const string MyNewKey = "my_new_key";
   }
   ```

2. **CSV 파일에 키 추가**
   - `assets/Locales/ko.csv`
   - `assets/Locales/en.csv`
   - `assets/Locales/zh.csv`
   - `assets/Locales/zh-hant.csv`
   
   각 파일에 다음 형식으로 추가:
   ```
   my_new_key,번역된 텍스트
   ```

3. **코드에서 사용**
   ```csharp
   using Ducky.Sdk.Localizations;
   
   // 직접 사용 (자동으로 로컬라이즈된 텍스트 반환)
   textComponent.text = L.UI.MyNewKey;
   ```

## 예시: ExperienceInheritanceWindowCanvas

```csharp
using Ducky.Sdk.Localizations;  // 이것만 사용

namespace GunMaster.UI
{
    public class ExperienceInheritanceWindowCanvas : UIPanel
    {
        private void CreateTitle()
        {
            TextMeshProUGUI titleText = ...;
            // L.UI.ExperienceInheritanceTitle 직접 사용
            titleText.text = L.UI.ExperienceInheritanceTitle;
        }
    }
}
```

## 실제 사용 예시

### ProficiencyStatWindow.cs
```csharp
using Ducky.Sdk.Localizations;

string titleText = L.UI.ProficiencyStatWindowTitle;
GUI.Label(..., titleText, ...);
```

### PlayerProficiencyWindowCanvas.cs
```csharp
using Ducky.Sdk.Localizations;

titleText.text = L.UI.MilestoneRecordTitle;
searchLabel.text = L.UI.SearchLabel;
```

## 디버그 로그 사용 규칙

### 기본 원칙

**모든 디버그 로그는 `#if DEBUG` 전처리 지시문으로 감싸야 합니다.**

디버그 모드가 아닐 때는 디버그 로그가 컴파일되지 않아 성능에 영향을 주지 않습니다.

### 사용 방법

```csharp
#if DEBUG
    UnityEngine.Debug.Log("[GunMaster] 메시지");
    UnityEngine.Debug.LogWarning("[GunMaster] 경고 메시지");
    UnityEngine.Debug.LogError("[GunMaster] 오류 메시지");
#endif
```

### 예시

#### ✅ 올바른 사용

```csharp
try
{
    // 코드 실행
    DoSomething();
    
#if DEBUG
    UnityEngine.Debug.Log("[GunMaster] 작업 완료");
#endif
}
catch (Exception ex)
{
#if DEBUG
    UnityEngine.Debug.LogError($"[GunMaster] 오류 발생: {ex.Message}\n{ex.StackTrace}");
#endif
}
```

#### ❌ 잘못된 사용

```csharp
// 잘못된 예시: #if DEBUG 없이 사용
Debug.Log("[GunMaster] 메시지");  // 릴리즈 빌드에서도 컴파일됨!
Debug.LogWarning("[GunMaster] 경고");  // 릴리즈 빌드에서도 컴파일됨!
Debug.LogError("[GunMaster] 오류");  // 릴리즈 빌드에서도 컴파일됨!
```

### 주의사항

1. **UnityEngine.Debug 사용**
   - `Debug.Log` 대신 `UnityEngine.Debug.Log`를 사용하는 것을 권장합니다.
   - 네임스페이스 충돌을 방지할 수 있습니다.

2. **예외 처리와 함께 사용**
   - 예외 처리 블록 내의 디버그 로그도 반드시 `#if DEBUG`로 감싸야 합니다.

3. **성능 고려**
   - 릴리즈 빌드에서는 디버그 로그가 완전히 제거되므로 성능에 영향을 주지 않습니다.

## 요약

### 로컬라이제이션
- ✅ `using Ducky.Sdk.Localizations;`만 사용
- ✅ `L.UI.키이름`을 직접 사용 (자동으로 로컬라이즈된 텍스트 반환)
- ❌ `using static GunMaster.LK;` 사용하지 않음
- ❌ `LK.UI.키이름` 직접 사용하지 않음
- ❌ `StatLocalizationHelper.GetGameLocalizedText()` 같은 래퍼 함수 사용하지 않음

### 디버그 로그
- ✅ 모든 디버그 로그는 `#if DEBUG`로 감싸기
- ✅ `UnityEngine.Debug.Log/Warning/Error` 사용
- ❌ `#if DEBUG` 없이 디버그 로그 사용하지 않음

이 패턴을 모든 새로운 UI 파일에서 일관되게 사용하세요.
