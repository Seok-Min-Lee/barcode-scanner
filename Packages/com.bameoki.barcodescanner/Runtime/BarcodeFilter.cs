using System;
using UnityEngine;
using UnityEngine.Events;

namespace Bameoki.BarcodeScanner
{
    [Serializable]
    public class BarcodeTextEvent : UnityEvent<string>
    {
    }

    /// <summary>
    /// <see cref="BarcodeScannerController"/>의 인식 결과를 포맷과 텍스트 규칙으로 걸러
    /// 통과한 것만 다시 발행한다.
    ///
    /// 기본값은 ISBN-13 설정이다 — EAN-13, 978/979 접두, 13자리, 숫자만.
    /// 접두 검사는 장식이 아니다. EAN-13 체크섬을 통과하는 오인식이 실제로 존재하기 때문에
    /// (예: 9791139729771 → 9197139729771, 짝수 자리 두 개가 교환되면 체크섬은 그대로 맞는다)
    /// 접두 검사가 마지막 방어선이 된다.
    ///
    /// 한 오브젝트에 여러 규칙이 필요하면 이 컴포넌트를 여러 개 붙이는 대신
    /// 빈 자식 오브젝트에 하나씩 붙이고 controller를 같은 값으로 지정한다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BarcodeFilter : MonoBehaviour
    {
        [SerializeField] private BarcodeScannerController controller;
        [Tooltip("로그와 화면 표시에 쓰는 이름")]
        [SerializeField] private string label = "ISBN";

        [Header("포맷 조건")]
        [Tooltip("여기서 고른 포맷만 통과. 컨트롤러가 시도하지 않는 포맷은 골라도 애초에 들어오지 않는다.")]
        [SerializeField] private BarcodeFormats formats = BarcodeFormats.Ean13;

        [Header("텍스트 조건 (비우면 그 항목은 검사하지 않음)")]
        [Tooltip("이 중 하나로 시작해야 통과")]
        [SerializeField] private string[] prefixes = { "978", "979" };
        [Tooltip("이 중 하나로 끝나야 통과")]
        [SerializeField] private string[] suffixes = new string[0];
        [Tooltip("정확히 이 길이여야 통과. 0이면 길이를 검사하지 않는다.")]
        [SerializeField] private int exactLength = 13;
        [Tooltip("숫자로만 이루어져야 통과")]
        [SerializeField] private bool digitsOnly = true;

        [Header("이벤트")]
        public BarcodeTextEvent onMatched;

        /// <summary>로그/화면 표시용 이름.</summary>
        public string Label => label;

        private void Reset()
        {
            controller = GetComponent<BarcodeScannerController>();
        }

        private void Awake()
        {
            if (controller == null)
            {
                controller = GetComponent<BarcodeScannerController>();
            }
        }

        private void OnEnable()
        {
            if (controller == null)
            {
                Debug.LogError($"[{nameof(BarcodeFilter)}] {nameof(BarcodeScannerController)}가 연결되지 않았습니다.", this);
                return;
            }

            controller.Detected += OnDetected;
        }

        private void OnDisable()
        {
            if (controller != null)
            {
                controller.Detected -= OnDetected;
            }
        }

        /// <summary>설정한 규칙을 모두 만족하는지. 화면 표시 문구를 고를 때도 쓴다.</summary>
        public bool Accepts(in BarcodeScanResult result)
        {
            if (!formats.Contains(result.Format))
            {
                return false;
            }

            string text = result.Text;

            if (string.IsNullOrEmpty(text))
            {
                return false;
            }

            if (exactLength > 0 && text.Length != exactLength)
            {
                return false;
            }

            if (digitsOnly)
            {
                foreach (char c in text)
                {
                    if (!char.IsDigit(c))
                    {
                        return false;
                    }
                }
            }

            return MatchesAny(text, prefixes, true) && MatchesAny(text, suffixes, false);
        }

        private void OnDetected(BarcodeScanResult result)
        {
            if (Accepts(result))
            {
                onMatched?.Invoke(result.Text);
            }
        }

        /// <summary>
        /// 후보가 하나도 없으면(또는 전부 빈 문자열이면) 규칙이 없는 것으로 보고 통과시킨다.
        /// 빈 문자열 하나 때문에 모든 코드가 통과해 버리는 걸 막으려고 빈 항목은 건너뛴다.
        /// </summary>
        private static bool MatchesAny(string text, string[] candidates, bool asPrefix)
        {
            if (candidates == null)
            {
                return true;
            }

            bool hasRule = false;

            foreach (string candidate in candidates)
            {
                if (string.IsNullOrEmpty(candidate))
                {
                    continue;
                }

                hasRule = true;

                bool matched = asPrefix
                    ? text.StartsWith(candidate, StringComparison.Ordinal)
                    : text.EndsWith(candidate, StringComparison.Ordinal);

                if (matched)
                {
                    return true;
                }
            }

            return !hasRule;
        }
    }
}
