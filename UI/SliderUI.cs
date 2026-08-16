using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GunMaster.UI
{
    /// <summary>
    /// 슬라이더 UI 컴포넌트
    /// </summary>
    public class SliderUI : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI label;
        [SerializeField] private Slider slider;
        [SerializeField] private TMP_InputField valueField;
        private float currentValue;
        private string description;
        private int decimalPlaces = 1;
        
        public event Action<float> onValueChange;

        /// <summary>
        /// 슬라이더 UI 초기화
        /// </summary>
        public void Init(TextMeshProUGUI label, Slider slider, TMP_InputField valueField,
            string defaultDescription, float defaultValue, float defaultMinValue, float defaultMaxValue, int decimalPlaces = 1)
        {
            this.label = label;
            this.slider = slider;
            this.valueField = valueField;
            label.text = defaultDescription;
            currentValue = defaultValue;
            slider.minValue = defaultMinValue;
            slider.maxValue = defaultMaxValue;
            this.decimalPlaces = decimalPlaces;
            
            // 초기 값 설정
            UpdateValue();
            
            // 이벤트 리스너 추가
            slider.onValueChanged.AddListener(Slider_OnValueChanged);
            if (valueField != null)
            {
                valueField.onEndEdit.AddListener(InputField_OnEndEdit);
            }
        }

        /// <summary>
        /// 슬라이더 값 변경 이벤트 핸들러
        /// </summary>
        private void Slider_OnValueChanged(float value)
        {
            currentValue = RoundToDecimalPlaces(value);
            onValueChange?.Invoke(currentValue);
            UpdateValue();
        }

        /// <summary>
        /// InputField 종료 이벤트 핸들러
        /// </summary>
        private void InputField_OnEndEdit(string value)
        {
            if (float.TryParse(value, out float result))
            {
                currentValue = Mathf.Clamp(result, slider.minValue, slider.maxValue);
                currentValue = RoundToDecimalPlaces(currentValue);
                onValueChange?.Invoke(currentValue);
            }
            UpdateValue();
        }

        /// <summary>
        /// UI 값 업데이트
        /// </summary>
        public void UpdateValue()
        {
            slider.SetValueWithoutNotify(currentValue);
            if (valueField != null)
            {
                valueField.SetTextWithoutNotify(currentValue.ToString($"F{decimalPlaces}"));
            }
        }

        /// <summary>
        /// 소수점 자리수로 반올림
        /// </summary>
        private float RoundToDecimalPlaces(float value)
        {
            float multiplier = Mathf.Pow(10, decimalPlaces);
            return Mathf.Round(value * multiplier) / multiplier;
        }

        /// <summary>
        /// 현재 값 가져오기
        /// </summary>
        public float GetValue()
        {
            return currentValue;
        }

        /// <summary>
        /// 값 설정 (이벤트 발생 없이)
        /// </summary>
        public void SetValue(float value)
        {
            currentValue = Mathf.Clamp(RoundToDecimalPlaces(value), slider.minValue, slider.maxValue);
            UpdateValue();
        }

        /// <summary>
        /// 라벨 텍스트 설정
        /// </summary>
        public void SetLabel(string text)
        {
            if (label != null)
            {
                label.text = text;
            }
        }

        /// <summary>
        /// 컴포넌트 제거 시 이벤트 리스너 정리
        /// </summary>
        private void OnDestroy()
        {
            if (slider != null)
            {
                slider.onValueChanged.RemoveListener(Slider_OnValueChanged);
            }
            if (valueField != null)
            {
                valueField.onEndEdit.RemoveListener(InputField_OnEndEdit);
            }
            onValueChange = null;
        }
    }
}

