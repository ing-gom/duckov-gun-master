using System;
using System.Collections.Generic;
using UnityEngine;
using GunMaster.Settings;
using Ducky.Sdk.Localizations;

namespace GunMaster.UI
{
    /// <summary>
    /// GunMaster 모드 설정 UI (ModSetting 모드가 없을 때 사용)
    /// </summary>
    public class GunMasterSettingsUI
    {
        private static GunMasterSettingsUI? _instance;
        public static GunMasterSettingsUI Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new GunMasterSettingsUI();
                }
                return _instance;
            }
        }

        private bool _isWindowOpen = false;
        private Vector2 _windowPosition;
        private const float WINDOW_WIDTH = 400f;
        private const float WINDOW_HEIGHT = 200f;
        private const float PADDING = 10f;

        // 설정 항목 관리
        private Dictionary<string, SettingItem> _settings = new Dictionary<string, SettingItem>();

        /// <summary>
        /// 설정 항목 정보
        /// </summary>
        private class SettingItem
        {
            public string Key { get; set; }
            public string Description { get; set; }
            public bool Value { get; set; }
            public Action<bool>? OnValueChanged { get; set; }
        }

        /// <summary>
        /// 토글 설정 추가
        /// </summary>
        public void AddToggle(string key, string description, bool defaultValue, Action<bool>? onValueChange = null)
        {
            // PlayerPrefs에서 값 로드
            string prefsKey = $"GunMaster_{key}";
            bool value = PlayerPrefs.HasKey(prefsKey) 
                ? PlayerPrefs.GetInt(prefsKey, defaultValue ? 1 : 0) == 1 
                : defaultValue;

            _settings[key] = new SettingItem
            {
                Key = key,
                Description = description,
                Value = value,
                OnValueChanged = onValueChange
            };

            // 초기값 콜백 호출
            onValueChange?.Invoke(value);
        }

        /// <summary>
        /// 설정 값 가져오기
        /// </summary>
        public bool GetValue<T>(string key, out T value)
        {
            value = default(T)!;
            
            if (typeof(T) == typeof(bool) && _settings.ContainsKey(key))
            {
                value = (T)(object)_settings[key].Value;
                return true;
            }

            // PlayerPrefs에서 직접 로드 시도
            string prefsKey = $"GunMaster_{key}";
            if (typeof(T) == typeof(bool) && PlayerPrefs.HasKey(prefsKey))
            {
                value = (T)(object)(PlayerPrefs.GetInt(prefsKey, 0) == 1);
                return true;
            }

            return false;
        }

        /// <summary>
        /// 설정 값 설정
        /// </summary>
        public void SetValue<T>(string key, T value, Action<bool>? callback = null)
        {
            if (typeof(T) == typeof(bool) && _settings.ContainsKey(key))
            {
                bool boolValue = (bool)(object)value!;
                _settings[key].Value = boolValue;
                
                // PlayerPrefs에 저장
                string prefsKey = $"GunMaster_{key}";
                PlayerPrefs.SetInt(prefsKey, boolValue ? 1 : 0);
                PlayerPrefs.Save();

                // 콜백 호출
                _settings[key].OnValueChanged?.Invoke(boolValue);
                callback?.Invoke(true);
            }
        }

        /// <summary>
        /// 설정 창 열기/닫기 토글
        /// </summary>
        public void ToggleWindow()
        {
            _isWindowOpen = !_isWindowOpen;
            if (_isWindowOpen)
            {
                // 화면 중앙에 창 배치
                _windowPosition = new Vector2(
                    (Screen.width - WINDOW_WIDTH) / 2f,
                    (Screen.height - WINDOW_HEIGHT) / 2f
                );
            }
        }

        /// <summary>
        /// OnGUI에서 호출하여 UI 렌더링
        /// </summary>
        public void OnGUI()
        {
            if (!_isWindowOpen)
                return;

            try
            {
                // ESC 키로 창 닫기
                if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)
                {
                    _isWindowOpen = false;
                    Event.current.Use();
                    return;
                }

                // 창 배경 스타일
                GUIStyle windowStyle = new GUIStyle(GUI.skin.window);
                Texture2D bgTexture = CreateSolidColorTexture(new Color(0.2f, 0.2f, 0.2f, 1f));
                windowStyle.normal.background = bgTexture;
                windowStyle.onNormal.background = bgTexture;
                windowStyle.hover.background = bgTexture;
                windowStyle.active.background = bgTexture;
                windowStyle.focused.background = bgTexture;

                // 창 그리기
                Rect windowRect = new Rect(_windowPosition.x, _windowPosition.y, WINDOW_WIDTH, WINDOW_HEIGHT);
                windowRect = GUI.Window(12345, windowRect, DrawWindow, L.UI.SettingsWindowTitle, windowStyle);
                _windowPosition = new Vector2(windowRect.x, windowRect.y);
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] GunMasterSettingsUI.OnGUI 오류: {ex.Message}\n{ex.StackTrace}");
            }
        }

        /// <summary>
        /// 창 내용 그리기
        /// </summary>
        private void DrawWindow(int windowID)
        {
            try
            {
                // 창 드래그 가능하게
                GUI.DragWindow(new Rect(0, 0, WINDOW_WIDTH, 30));

                float currentY = PADDING + 25;

                // 설정 항목들 그리기
                foreach (var setting in _settings.Values)
                {
                    GUIStyle labelStyle = new GUIStyle(GUI.skin.label);
                    labelStyle.fontSize = 14;
                    labelStyle.normal.textColor = Color.white;

                    // 설명 텍스트
                    GUI.Label(new Rect(PADDING, currentY, WINDOW_WIDTH - PADDING * 2 - 100, 25), setting.Description, labelStyle);

                    // 토글
                    bool newValue = GUI.Toggle(
                        new Rect(WINDOW_WIDTH - PADDING - 100, currentY, 100, 25),
                        setting.Value,
                        setting.Value ? L.UI.SettingsToggleEnabled : L.UI.SettingsToggleDisabled
                    );

                    if (newValue != setting.Value)
                    {
                        SetValue(setting.Key, newValue, null);
                    }

                    currentY += 30;
                }

                // 닫기 버튼
                if (GUI.Button(new Rect(PADDING, WINDOW_HEIGHT - 35, WINDOW_WIDTH - PADDING * 2, 30), L.UI.CloseButton1))
                {
                    _isWindowOpen = false;
                }
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError($"[GunMaster] GunMasterSettingsUI.DrawWindow 오류: {ex.Message}\n{ex.StackTrace}");
            }
        }

        /// <summary>
        /// 단색 텍스처 생성
        /// </summary>
        private Texture2D CreateSolidColorTexture(Color color)
        {
            Texture2D texture = new Texture2D(1, 1);
            texture.SetPixel(0, 0, color);
            texture.Apply();
            return texture;
        }
    }
}

