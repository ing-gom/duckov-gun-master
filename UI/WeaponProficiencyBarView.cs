using System;
using System.Reflection;
using UnityEngine;
using Duckov;
using Duckov.UI;
using ItemStatsSystem;
using GunMaster.Helpers;

namespace GunMaster.UI
{
    /// <summary>
    /// 무기 숙련도 경험치 바를 관리하는 View 클래스
    /// GameplayUIManager의 View 시스템을 통해 관리됩니다.
    /// </summary>
    public class WeaponProficiencyBarView : View
    {
        private static WeaponProficiencyBarView? _instance;
        
        /// <summary>
        /// 싱글톤 인스턴스 (View 시스템과 호환)
        /// </summary>
        public static WeaponProficiencyBarView? Instance => _instance;
        
        private WeaponProficiencyBarManager? _barManager;
        private bool _isInitialized = false;
        
        /// <summary>
        /// 경험치 바 Manager 참조
        /// </summary>
        public WeaponProficiencyBarManager? BarManager => _barManager;
        
        private new void Awake()
        {
            _instance = this;
            
            // WeaponProficiencyBarManager 초기화
            EnsureManager();
            
            // View가 활성화되어 있으면 경험치 바도 활성화
            if (gameObject.activeSelf)
            {
                OnViewShown();
            }
        }
        
        /// <summary>
        /// Manager가 없으면 생성
        /// </summary>
        private void EnsureManager()
        {
            if (_barManager == null)
            {
                _barManager = WeaponProficiencyBarManager.Instance;
                
                if (_barManager == null)
                {
                    // Manager GameObject 생성
                    GameObject managerObj = new GameObject("WeaponProficiencyBarManager");
                    _barManager = managerObj.AddComponent<WeaponProficiencyBarManager>();
                    
#if DEBUG
                    UnityEngine.Debug.Log("[GunMaster] WeaponProficiencyBarManager 생성 완료");
#endif
                }
                
                _isInitialized = true;
                
#if DEBUG
                UnityEngine.Debug.Log("[GunMaster] WeaponProficiencyBarView 초기화 완료");
#endif
            }
        }
        
        private void OnEnable()
        {
            OnViewShown();
        }
        
        private void OnDisable()
        {
            OnViewHidden();
        }
        
        private new void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
            }
        }
        
        /// <summary>
        /// View가 표시될 때 호출
        /// </summary>
        private void OnViewShown()
        {
            EnsureManager();
            
            // 현재 장착된 무기에 대한 경험치 바 요청
            UpdateBarForCurrentWeapon();
            
#if DEBUG
            UnityEngine.Debug.Log("[GunMaster] WeaponProficiencyBarView 표시");
#endif
        }
        
        /// <summary>
        /// View가 숨겨질 때 호출
        /// </summary>
        private void OnViewHidden()
        {
            // View가 숨겨지면 경험치 바는 Manager가 관리하므로 특별한 작업 불필요
            // 필요시 Manager에서 바를 숨길 수 있음
            
#if DEBUG
            UnityEngine.Debug.Log("[GunMaster] WeaponProficiencyBarView 숨김");
#endif
        }
        
        /// <summary>
        /// 현재 장착된 무기에 대한 경험치 바 업데이트
        /// </summary>
        public void UpdateBar()
        {
            UpdateBarForCurrentWeapon();
        }
        
        /// <summary>
        /// 현재 장착된 무기에 대한 경험치 바 업데이트
        /// </summary>
        private void UpdateBarForCurrentWeapon()
        {
            EnsureManager();
            
            if (_barManager == null)
                return;
            
            try
            {
                var player = CharacterMainControl.Main;
                if (player?.CharacterItem == null)
                    return;
                
                // 슬롯의 무기 찾기
                Item? currentWeapon = null;
                if (player.CharacterItem.Slots != null)
                {
                    foreach (var slot in player.CharacterItem.Slots)
                    {
                        if (slot?.Content != null && GunMaster.Helpers.GunHelper.IsWeapon(slot.Content))
                        {
                            currentWeapon = slot.Content;
                            break;
                        }
                    }
                }
                
                if (currentWeapon != null)
                {
                    WeaponProficiencyBarManager.RequestProficiencyBar(currentWeapon);
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogWarning($"[GunMaster] UpdateBarForCurrentWeapon 오류: {ex.Message}");
#endif
            }
        }
        
        /// <summary>
        /// GameplayUIManager를 통해 View 인스턴스 가져오기
        /// </summary>
        public static WeaponProficiencyBarView? GetInstance()
        {
            if (GameplayUIManager.Instance == null)
            {
                return null;
            }
            
            return GameplayUIManager.GetViewInstance<WeaponProficiencyBarView>();
        }
        
        /// <summary>
        /// View를 GameplayUIManager에 동적으로 등록
        /// </summary>
        public static void RegisterWithGameplayUIManager()
        {
            try
            {
                var uiManager = GameplayUIManager.Instance;
                if (uiManager == null)
                {
#if DEBUG
                    UnityEngine.Debug.LogWarning("[GunMaster] GameplayUIManager.Instance가 null입니다. 나중에 다시 시도하세요.");
#endif
                    return;
                }
                
                // 이미 등록되어 있는지 확인
                var existingView = GetInstance();
                if (existingView != null)
                {
#if DEBUG
                    UnityEngine.Debug.Log("[GunMaster] WeaponProficiencyBarView가 이미 등록되어 있습니다.");
#endif
                    return;
                }
                
                // View GameObject 생성
                GameObject viewObject = new GameObject("WeaponProficiencyBarView");
                viewObject.transform.SetParent(uiManager.transform, false);
                
                // WeaponProficiencyBarView 컴포넌트 추가
                var view = viewObject.AddComponent<WeaponProficiencyBarView>();
                
                // GameplayUIManager의 views 리스트에 추가 (리플렉션 사용)
                var viewsField = typeof(GameplayUIManager).GetField("views", 
                    BindingFlags.NonPublic | BindingFlags.Instance);
                if (viewsField != null)
                {
                    var viewsList = viewsField.GetValue(uiManager) as System.Collections.IList;
                    if (viewsList != null)
                    {
                        viewsList.Add(view);
                        
                        // viewDic에도 추가
                        var viewDicField = typeof(GameplayUIManager).GetField("viewDic", 
                            BindingFlags.NonPublic | BindingFlags.Instance);
                        if (viewDicField != null)
                        {
                            var viewDic = viewDicField.GetValue(uiManager) as System.Collections.IDictionary;
                            if (viewDic != null)
                            {
                                viewDic[typeof(WeaponProficiencyBarView)] = view;
                            }
                        }
                        
#if DEBUG
                        UnityEngine.Debug.Log("[GunMaster] WeaponProficiencyBarView가 GameplayUIManager에 등록되었습니다.");
#endif
                    }
                }
            }
            catch (Exception ex)
            {
#if DEBUG
                UnityEngine.Debug.LogError($"[GunMaster] WeaponProficiencyBarView 등록 오류: {ex.Message}\n{ex.StackTrace}");
#endif
            }
        }
    }
}
