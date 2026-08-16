using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Duckov;
using ItemStatsSystem;
using GunMaster.Systems;
using GunMaster.Helpers;
using GunMaster.Settings;

namespace GunMaster.UI
{
    /// <summary>
    /// 캐릭터를 따라다니는 총기 숙련도 경험치 바 (HealthBar 스타일)
    /// 무기 위나 캐릭터 근처에 경험치 바를 표시합니다.
    /// </summary>
    public class WeaponProficiencyBar : MonoBehaviour
    {
        private RectTransform rectTransform;
        
        [SerializeField]
        private Image iconBackgroundImage; // 아이콘 배경 이미지 (검은색 배경)
        
        [SerializeField]
        private Image fill; // 경험치 게이지 (금색)
        
        [SerializeField]
        private Image followFill; // 부드러운 애니메이션용 게이지
        
        [SerializeField]
        private float followFillDuration = 0.3f; // 부드러운 애니메이션 시간
        
        [SerializeField]
        private TextMeshProUGUI levelText; // 레벨 텍스트
        
        private Vector3 displayOffset = Vector3.right * 0.3f; // 체력 게이지 오른쪽 오프셋
        
        [SerializeField]
        private float releaseAfterOutOfFrame = 1f; // 프레임 밖에 있을 때 해제 시간
        
        private Item? targetWeapon = null;
        
        /// <summary>
        /// 대상 무기 (HealthBar.target과 동일한 패턴)
        /// </summary>
        public Item? target => targetWeapon;
        private WeaponProficiencyFullData? currentData = null;
        private Action? releaseAction = null;
        private float lastTimeInFrame = float.MinValue;
        private float screenXOffset = 0.03f; // 화면 X 오프셋 (오른쪽으로, 체력 게이지 오른쪽)
        private float screenYOffset = 0.02f; // 화면 Y 오프셋 (HealthBar와 동일)
        
        // 캐시된 값들 (성능 최적화)
        private int cachedItemId = -1;
        private int cachedLevel = -1;
        private float cachedProgress = -1f;
        private float _lastRefreshTime = -1f;
        private const float REFRESH_INTERVAL = 0.15f; // 재장전 등 시 프레임 드롭 완화를 위해 Refresh 주기 제한
        
        private void Awake()
        {
            rectTransform = transform as RectTransform;
        }
        
        private void LateUpdate()
        {
            if (targetWeapon == null || !targetWeapon.gameObject.activeInHierarchy)
            {
                Release();
                return;
            }
            
            // 아이콘 표시 모드 확인
            if (ProficiencySettings.IconDisplayMode == ProficiencyIconDisplayMode.Disabled)
            {
                Release();
                return;
            }
            
            UpdatePosition();
            bool isInFrame = CheckInFrame();
            
            if (isInFrame)
            {
                lastTimeInFrame = Time.unscaledTime;
                float now = Time.unscaledTime;
                if (now - _lastRefreshTime >= REFRESH_INTERVAL)
                {
                    _lastRefreshTime = now;
                    Refresh(); // 주기 제한으로 GetRuntimeProficiencyData 호출 빈도 감소 (霰弹枪换弹掉帧 완화)
                }
            }
            else
            {
                // 프레임 밖에 있으면 일정 시간 후 해제
                if (Time.unscaledTime - lastTimeInFrame > releaseAfterOutOfFrame)
                {
                    Release();
                }
            }
        }
        
        /// <summary>
        /// 카메라 프레임 안에 있는지 확인
        /// </summary>
        private bool CheckInFrame()
        {
            if (targetWeapon == null)
                return false;
            
            Camera main = Camera.main;
            if (main == null)
                return false;
            
            // 플레이어의 헬멧 소켓 위치 사용
            var player = CharacterMainControl.Main;
            if (player != null && player.characterModel != null)
            {
                var helmatSocket = player.characterModel.HelmatSocket;
                if (helmatSocket != null)
                {
                    Vector3 worldPosition = helmatSocket.position;
                    Vector3 direction = worldPosition - main.transform.position;
                    
                    // 카메라 앞에 있는지 확인
                    if (Vector3.Dot(direction, main.transform.forward) <= 0f)
                    {
                        return false;
                    }
                    
                    return true;
                }
            }
            
            // 플레이어 위치 사용 (폴백)
            if (player != null && player.transform != null)
            {
                Vector3 worldPosition = player.transform.position;
                Vector3 direction = worldPosition - main.transform.position;
                
                // 카메라 앞에 있는지 확인
                if (Vector3.Dot(direction, main.transform.forward) <= 0f)
                {
                    return false;
                }
                
                return true;
            }
            
            return false;
        }
        
        /// <summary>
        /// UI 위치 업데이트 (HealthBar와 동일한 방식: 보간 없이 직접 설정)
        /// </summary>
        private void UpdatePosition()
        {
            Camera main = Camera.main;
            if (main == null)
                return;
            
            // 플레이어 위치 가져오기 (HealthBar는 target.transform.position 사용)
            var player = CharacterMainControl.Main;
            if (player == null || player.transform == null)
                return;
            
            // HealthBar와 동일: target.transform.position + displayOffset
            Vector3 worldPosition = player.transform.position + displayOffset;
            
            // HealthBar와 동일: WorldToScreenPoint 후 screenYOffset 추가
            Vector3 screenPosition = main.WorldToScreenPoint(worldPosition);
            screenPosition.x += screenXOffset * Screen.width;
            screenPosition.y += screenYOffset * Screen.height;
            
            // HealthBar와 동일: 보간 없이 직접 설정
            transform.position = screenPosition;
        }
        
        /// <summary>
        /// 무기 설정 및 초기화
        /// </summary>
        public void Setup(Item weapon, Action? releaseAction = null)
        {
            this.releaseAction = releaseAction;
            
            if (weapon == null || !GunHelper.IsWeapon(weapon))
            {
                Release();
                return;
            }
            
            targetWeapon = weapon;
            cachedItemId = weapon.TypeID;
            
            // 무기 아이콘 로드 및 설정
            LoadWeaponIcon(weapon);
            
            // UI 요소 활성화
            if (iconBackgroundImage != null)
                iconBackgroundImage.gameObject.SetActive(true);
            if (fill != null)
                fill.gameObject.SetActive(true);
            if (followFill != null)
                followFill.gameObject.SetActive(true);
            if (levelText != null)
                levelText.gameObject.SetActive(true);
            
            // 오프셋 계산 (무기 위치에 맞게)
            RefreshOffset();
            
            // 초기 데이터 로드 및 표시
            Refresh();
            _lastRefreshTime = Time.unscaledTime;
            lastTimeInFrame = Time.unscaledTime;
            
            // 위치 업데이트
            UpdatePosition();
        }
        
        /// <summary>
        /// 오프셋 새로고침 (HealthBar와 동일한 방식)
        /// </summary>
        public void RefreshOffset()
        {
            var player = CharacterMainControl.Main;
            if (player == null)
            {
                // 기본 오프셋 (HealthBar와 동일)
                displayOffset = Vector3.up * 1.5f;
                screenXOffset = 0f;
                return;
            }
            
            // HealthBar와 동일: 헬멧 소켓 거리 기반으로 Y 오프셋 계산
            float yOffset = 1.5f; // 기본값
            if (player.characterModel != null)
            {
                var helmatSocket = player.characterModel.HelmatSocket;
                if (helmatSocket != null)
                {
                    // HealthBar와 동일: 거리 + 0.5f
                    float distance = Vector3.Distance(player.transform.position, helmatSocket.position);
                    yOffset = distance + 0.5f;
                }
            }
            
            // 설정에 따라 X 방향 오프셋 결정
            float xOffset = 0f;
            if (ProficiencySettings.IconDisplayMode == ProficiencyIconDisplayMode.Front)
            {
                // 체력 게이지 오른쪽 (약간 멀리)
                xOffset = 0.15f; // 월드 공간 오프셋
                screenXOffset = 0.03f; // 화면 공간 오프셋
            }
            else if (ProficiencySettings.IconDisplayMode == ProficiencyIconDisplayMode.Back)
            {
                // 체력 게이지 왼쪽 (약간 멀리)
                xOffset = -0.15f; // 월드 공간 오프셋
                screenXOffset = -0.03f; // 화면 공간 오프셋
            }
            
            // HealthBar와 동일: Vector3.up * yOffset, 여기에 X 방향 추가
            displayOffset = new Vector3(xOffset, yOffset, 0f);
        }
        
        /// <summary>
        /// 무기 아이콘 로드 및 설정
        /// </summary>
        private void LoadWeaponIcon(Item weapon)
        {
            if (weapon == null)
                return;
            
            Sprite? iconSprite = null;
            
            try
            {
                // 방법 1: Item 클래스에서 직접 Icon 속성 가져오기
                try
                {
                    var itemIconProperty = weapon.GetType().GetProperty("Icon");
                    if (itemIconProperty != null)
                    {
                        iconSprite = itemIconProperty.GetValue(weapon) as Sprite;

                    }
                }
                catch (Exception ex)
                {
                    UnityEngine.Debug.LogWarning($"[GunMaster] Item.Icon 접근 오류: {ex.Message}");
                }
                
                // 방법 2: ItemMetaData.icon 필드에서 직접 가져오기 (public 필드)
                if (iconSprite == null)
                {
                    var metaData = ItemAssetsCollection.GetMetaData(weapon.TypeID);
                    // ItemMetaData.icon은 public 필드이므로 직접 접근 가능
                    iconSprite = metaData.icon;

                }
     
                // 아이콘 설정
                if (iconSprite != null)
                {
                    // 배경 이미지에 아이콘 설정 (검은색 배경 - 전체 아이콘 모양)
                    if (iconBackgroundImage != null)
                    {
                        iconBackgroundImage.sprite = iconSprite;
                        iconBackgroundImage.color = Color.black; // 검은색 배경
                        iconBackgroundImage.type = UnityEngine.UI.Image.Type.Simple;
                        iconBackgroundImage.preserveAspect = true;
                        iconBackgroundImage.gameObject.SetActive(true);
                    }
                    
                    // Fill 이미지에 아이콘 설정 (금색 버전 - 경험치가 채워지는 부분)
                    if (fill != null)
                    {
                        fill.sprite = iconSprite;
                        fill.color = new Color(1f, 0.88f, 0.3f, 1f); // 금색
                        fill.type = UnityEngine.UI.Image.Type.Filled;
                        fill.fillMethod = UnityEngine.UI.Image.FillMethod.Vertical;
                        fill.fillOrigin = 0; // 아래에서 시작
                        fill.preserveAspect = true;
                        fill.fillAmount = 0f; // 초기값 0으로 설정
                        fill.gameObject.SetActive(true);
                    }
                    
                    // Follow Fill 이미지에 아이콘 설정 (부드러운 애니메이션용)
                    if (followFill != null)
                    {
                        followFill.sprite = iconSprite;
                        followFill.color = new Color(0.7f, 0.55f, 0f, 0.6f); // 어두운 금색
                        followFill.type = UnityEngine.UI.Image.Type.Filled;
                        followFill.fillMethod = UnityEngine.UI.Image.FillMethod.Vertical;
                        followFill.fillOrigin = 0; // 아래에서 시작
                        followFill.preserveAspect = true;
                        followFill.fillAmount = 0f; // 초기값 0으로 설정
                        followFill.gameObject.SetActive(true);
                    }
                }
                else
                {
                    // 아이콘을 찾을 수 없으면 기본 색상만 표시
                    if (fill != null)
                    {
                        fill.sprite = null;
                        fill.color = new Color(1f, 0.88f, 0.3f, 1f); // 금색
                        fill.fillAmount = 0f; // 초기값 0으로 설정
                    }
                    if (followFill != null)
                    {
                        followFill.sprite = null;
                        followFill.color = new Color(0.7f, 0.55f, 0f, 0.6f);
                        followFill.fillAmount = 0f; // 초기값 0으로 설정
                    }
                }
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning($"[GunMaster] 무기 아이콘 로드 오류: {ex.Message}\n{ex.StackTrace}");
            }
        }
        
        /// <summary>
        /// 경험치 바 새로고침
        /// </summary>
        public void Refresh()
        {
            if (targetWeapon == null)
                return;
            
            // 경험치 데이터 가져오기
            var dataManager = WeaponProficiencyDataManager.Instance;
            if (dataManager == null)
                return;
            
            currentData = dataManager.GetRuntimeProficiencyData(targetWeapon);
            
            if (currentData == null)
            {
                // 데이터가 없으면 숨김
                if (iconBackgroundImage != null)
                    iconBackgroundImage.gameObject.SetActive(false);
                if (fill != null)
                    fill.gameObject.SetActive(false);
                if (followFill != null)
                    followFill.gameObject.SetActive(false);
                if (levelText != null)
                    levelText.gameObject.SetActive(false);
                return;
            }
            
            // 로켓 타입인지 확인
            bool isRocket = GunHelper.IsRocketWeapon(targetWeapon);
            
            // 레벨 계산
            int level = WeaponProficiencySystem.GetLevelFromXP(currentData.currentXP, isRocket);
            
            // 레벨 0일 때는 레벨 1까지 필요한 경험치를 사용
            int currentLevelRequiredXP;
            int nextLevelRequiredXP;
            int xpForNextLevel;
            
            if (level == 0)
            {
                // 레벨 0일 때: 레벨 1까지 필요한 경험치 사용
                currentLevelRequiredXP = 0;
                nextLevelRequiredXP = WeaponProficiencySystem.GetXPRequiredForLevel(1, isRocket);
                xpForNextLevel = nextLevelRequiredXP;
            }
            else
            {
                // 레벨 1 이상일 때: 정상 계산
                currentLevelRequiredXP = WeaponProficiencySystem.GetXPRequiredForLevel(level, isRocket);
                nextLevelRequiredXP = WeaponProficiencySystem.GetXPRequiredForLevel(level + 1, isRocket);
                xpForNextLevel = nextLevelRequiredXP - currentLevelRequiredXP;
            }
            
            // 현재 레벨에서의 경험치
            int currentLevelXP = currentData.currentXP - currentLevelRequiredXP;
            
            // 진행도 계산 (0~1)
            float progress = xpForNextLevel > 0 ? Mathf.Clamp01(currentLevelXP / (float)xpForNextLevel) : 0f;
            
            // 캐시된 값과 비교하여 변경사항이 있을 때만 업데이트 (성능 최적화)
            bool needsUpdate = false;
            if (cachedItemId != targetWeapon.TypeID || cachedLevel != level || Mathf.Abs(cachedProgress - progress) > 0.01f)
            {
                needsUpdate = true;
                cachedItemId = targetWeapon.TypeID;
                cachedLevel = level;
                cachedProgress = progress;
            }
            
            if (!needsUpdate && fill != null && Mathf.Approximately(fill.fillAmount, progress))
            {
                return; // 변경사항이 없으면 스킵
            }

            // 게이지 업데이트 (아이콘 모양으로 아래에서 위로 차오름)
            if (fill != null)
            {
                fill.fillAmount = progress;
                // 더 부드럽고 자연스러운 금색
                fill.color = new Color(1f, 0.88f, 0.3f, 1f); // 밝은 금색
            }            
            // 부드러운 애니메이션 게이지 (DOTween 사용)
            if (followFill != null)
            {
                // DOTween이 있으면 사용, 없으면 직접 설정
                try
                {
                    var doKillMethod = followFill.GetType().GetMethod("DOKill");
                    if (doKillMethod != null)
                    {
                        doKillMethod.Invoke(followFill, null);
                    }
                    
                    var doFillAmountMethod = followFill.GetType().GetMethod("DOFillAmount", 
                        new Type[] { typeof(float), typeof(float) });
                    if (doFillAmountMethod != null)
                    {
                        doFillAmountMethod.Invoke(followFill, new object[] { progress, followFillDuration });
                    }
                    else
                    {
                        followFill.fillAmount = progress;
                    }
                }
                catch
                {
                    // DOTween이 없으면 직접 설정
                    if (followFill != null)
                        followFill.fillAmount = progress;
                }
            }
            
            // 레벨 텍스트 업데이트 (아이콘 위에 표시)
            if (levelText != null)
            {
                levelText.text = $"LV.{level}";
                // 레벨에 따른 색상 설정
                string colorHex = GetLevelColor(level);
                if (colorHex.StartsWith("#"))
                {
                    if (ColorUtility.TryParseHtmlString(colorHex, out Color color))
                    {
                        levelText.color = color;
                    }
                }
                else if (colorHex == "white")
                {
                    levelText.color = Color.white;
                }
                levelText.gameObject.SetActive(true);
            }
        }
        
        /// <summary>
        /// 레벨에 따른 색상 반환
        /// </summary>
        private string GetLevelColor(int level)
        {
            if (level <= 25)
                return "white";
            else if (level <= 50)
                return "#00FF00";
            else if (level <= 75)
                return "#0080FF";
            else if (level <= 100)
                return "#8000FF";
            else
                return "#FFD700";
        }
        
        /// <summary>
        /// 해제 (풀링 시스템에서 사용)
        /// </summary>
        public void Release()
        {
            if (targetWeapon != null)
            {
                targetWeapon = null;
                currentData = null;
                cachedItemId = -1;
                cachedLevel = -1;
                cachedProgress = -1f;
                
                // UI 요소 숨김
                if (fill != null)
                    fill.gameObject.SetActive(false);
                if (followFill != null)
                    followFill.gameObject.SetActive(false);
                if (levelText != null)
                    levelText.gameObject.SetActive(false);
                
                releaseAction?.Invoke();
            }
        }
        
        private void OnDestroy()
        {
            // DOTween 정리 (있는 경우)
            if (followFill != null)
            {
                try
                {
                    var doKillMethod = followFill.GetType().GetMethod("DOKill");
                    if (doKillMethod != null)
                    {
                        doKillMethod.Invoke(followFill, null);
                    }
                }
                catch
                {
                    // 무시
                }
            }
        }
    }
}
