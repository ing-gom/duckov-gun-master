using System;
using System.Collections.Generic;
using Duckov.Modding;
using Ducky.Sdk.Localizations;
using GunMaster.Settings;
using GunMaster.Systems;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GunMaster.UI {
    public class KeyBindingUI : MonoBehaviour {
        [SerializeField]private TextMeshProUGUI label;
        [SerializeField]private Button rebindButton;
        [SerializeField]private Button clearButton;
        [SerializeField]private TextMeshProUGUI text;
        private bool isWaitingForInput = false;
        private KeyCode defaultKeyCode;
        private KeyCode newKeyCode;
        private KeyBindingManager keyBindingManager;
        private HashSet<KeyCode> validKeyCodes;
        public event Action<KeyCode> onValueChange;
        public KeyCode CurrentKey => newKeyCode;
        private ModInfo modInfo;
        private string key;
        private void Awake() {
            if (rebindButton != null) rebindButton.onClick.AddListener(OnClickBindingButton);
            if (clearButton != null) clearButton.onClick.AddListener(OnClickClearButton);
        }

        private void OnEnable() {
            // UI가 활성화될 때 텍스트를 강제로 업데이트 (다른 컴포넌트가 덮어쓸 수 있으므로)
            if (text != null && newKeyCode != KeyCode.None)
            {
                UpdateDisplay();
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] KeyBindingUI.OnEnable: 텍스트 강제 업데이트 - newKeyCode = {newKeyCode}, text.text = '{text.text}'");
#endif
            }
        }

        private void Update() {
            if(!isWaitingForInput) return;
            HandleKeyInput();
        }


        public void Init(TextMeshProUGUI label, Button rebindButton, Button clearButton,TextMeshProUGUI text,string defaultDescription,KeyCode defaultKeyCode) {
            this.label = label;
            this.rebindButton = rebindButton;
            this.text = text;
            if (label != null)
                label.text = defaultDescription;
            this.defaultKeyCode = defaultKeyCode;
            this.clearButton = clearButton;
            // Init에서는 newKeyCode를 초기화하지 않음 (Setup에서 설정됨)
            // 텍스트도 초기화하지 않음 (Setup에서 UpdateDisplay로 설정됨)
        }

        public void Setup(KeyBindingConfig keyBindingConfig,KeyBindingManager keyBindingManager,List<KeyCode> validKeyCodes) {
            if (keyBindingConfig == null || keyBindingManager == null || validKeyCodes == null)
                return;
            
            // ModSetting 방식: 간단하고 명확한 순서
            if (label != null)
                label.text = keyBindingConfig.Description;
            defaultKeyCode = keyBindingConfig.DefaultKeyCode;
            modInfo = keyBindingConfig.ModInfo;
            key = keyBindingConfig.Key;
            this.keyBindingManager = keyBindingManager;
            onValueChange += keyBindingConfig.SetValue;
            keyBindingConfig.OnValueChange += SetNewKey;
            
            // ModSetting 방식: newKeyCode를 먼저 AddKeyCode에 등록 (이때는 None일 수 있음)
            keyBindingManager.AddKeyCode(newKeyCode, this);
            
            // 그 다음 실제 키 코드 설정 (SetNewKey 내부에서 RemoveKeyCode와 AddKeyCode 처리)
            SetNewKey(keyBindingConfig.KeyCode);
            
            // validKeyCodes 설정
            this.validKeyCodes = new HashSet<KeyCode>(validKeyCodes);
            this.validKeyCodes.ExceptWith(new [] { KeyCode.None ,KeyCode.Escape});
            
            // ModSetting 방식: Setup 후 UpdateDisplay를 명시적으로 호출
            UpdateDisplay();
            
#if DEBUG
            UnityEngine.Debug.Log($"[GunMaster] KeyBindingUI.Setup 완료: keyBindingConfig.KeyCode = {keyBindingConfig.KeyCode}, newKeyCode = {newKeyCode}, text.text = '{(text != null ? text.text : "null")}'");
#endif
        }

        private void HandleKeyInput() {
            if (!Input.anyKeyDown || validKeyCodes == null) return;
            foreach (KeyCode keyCode in validKeyCodes) {
                if (Input.GetKeyDown(keyCode)) {
                    CompleteRebinding(keyCode);
                    return;
                }
            }
        }

        private void StartRebinding() {
            if (isWaitingForInput || keyBindingManager == null || keyBindingManager.IsRebinding) return;
            rebindButton.interactable = false;
            isWaitingForInput = true;
            keyBindingManager.StartBinding();
            rebindButton.image.color=Color.green;
            if (text != null)
                text.text = "Press any key...";
        }

        private void CompleteRebinding(KeyCode newKey) {
            rebindButton.interactable = true;
            isWaitingForInput = false;
            keyBindingManager?.StopBinding();
            SetNewKey(newKey);
            onValueChange?.Invoke(newKey);
            UpdateDisplay();
        }

        private void OnDisable() {
            if(isWaitingForInput)CancelRebinding();
        }

        private void OnDestroy() {
            if (keyBindingManager != null && !string.IsNullOrEmpty(key) && !string.IsNullOrEmpty(GetModId(modInfo)))
            {
                keyBindingManager.RemoveModKeyBinding(modInfo, key);
            }
            onValueChange = null;
        }
        
        private string GetModId(ModInfo modInfo) {
            try {
                var nameProp = modInfo.GetType().GetProperty("name");
                if (nameProp != null) {
                    return nameProp.GetValue(modInfo) as string ?? string.Empty;
                }
            } catch {
            }
            return string.Empty;
        }
        public void CancelRebinding() {
            rebindButton.interactable = true;
            isWaitingForInput = false;
            keyBindingManager?.StopBinding();
            UpdateDisplay();
        }

        private void SetNewKey(KeyCode keyCode) {
            // ModSetting 방식: 간단한 체크
            if(newKeyCode == keyCode || keyBindingManager == null)
                return;
            
            // ModSetting 방식: RemoveKeyCode -> newKeyCode 업데이트 -> AddKeyCode
            // UpdateDisplay는 호출하지 않음 (Setup에서 명시적으로 호출)
            keyBindingManager.RemoveKeyCode(newKeyCode, this);
            newKeyCode = keyCode;
            keyBindingManager.AddKeyCode(newKeyCode, this);
            
#if DEBUG
            UnityEngine.Debug.Log($"[GunMaster] KeyBindingUI.SetNewKey: {newKeyCode} -> {keyCode}");
#endif
        }

        public void UpdateDisplay() {
            // ModSetting 방식: 간단하고 명확
            if (text != null)
            {
                string displayName = GetKeyCodeDisplayName(newKeyCode);
                text.text = displayName;
#if DEBUG
                UnityEngine.Debug.Log($"[GunMaster] KeyBindingUI.UpdateDisplay: newKeyCode = {newKeyCode} ({(int)newKeyCode}), displayName = '{displayName}', text.text = '{text.text}'");
#endif
            }
            if (rebindButton != null && rebindButton.image != null && keyBindingManager != null)
                rebindButton.image.color = keyBindingManager.GetButtonColor(newKeyCode);
        }

        private void OnClickClearButton() {
            SetNewKey(defaultKeyCode);
            onValueChange?.Invoke(defaultKeyCode);
            UpdateDisplay();
        }

        private void OnClickBindingButton() {
            StartRebinding();
        }
        
        string GetKeyCodeDisplayName(KeyCode key) {
            switch (key) {
                case KeyCode.LeftControl: return L.UI.Key_LeftCtrl;
                case KeyCode.RightControl: return L.UI.Key_RightCtrl;
                case KeyCode.LeftShift: return L.UI.Key_LeftShift;
                case KeyCode.RightShift: return L.UI.Key_RightShift;
                case KeyCode.LeftAlt: return L.UI.Key_LeftAlt;
                case KeyCode.RightAlt: return L.UI.Key_RightAlt;
                case KeyCode.Return: return L.UI.Key_Return;
                case KeyCode.Backspace: return L.UI.Key_Backspace;
                case KeyCode.Space: return L.UI.Key_Space;
                case KeyCode.UpArrow: return "↑";
                case KeyCode.DownArrow: return "↓";
                case KeyCode.LeftArrow: return "←";
                case KeyCode.RightArrow: return "→";
                case KeyCode.Mouse0: return L.UI.Key_MouseLeft;
                case KeyCode.Mouse1: return L.UI.Key_MouseRight;
                case KeyCode.Mouse2: return L.UI.Key_MouseMiddle;
                default: return key.ToString();
            }
        }
    }
}