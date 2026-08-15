using Bameoki.BarcodeScanner;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Android 기기 테스트를 위해 바코드 스캐너 컴포넌트들을 현재 씬에 배치하고 참조를 자동 연결하는 에디터 도구.
/// 메뉴: Tools > Barcode Scanner > Scene에 스캐너 UI 배치
///
/// 스캐너가 여러 컴포넌트로 나뉘어 있어(WebCamSource / BarcodeScannerController / WebCamPreview /
/// BarcodeScannerStatusText / Isbn13Filter) 손으로 배선하면 빠뜨리기 쉽다. 여러 번 실행해도 안전하다.
/// </summary>
public static class BarcodeScannerSceneSetup
{
    [MenuItem("Tools/Barcode Scanner/Scene에 스캐너 UI 배치")]
    public static void SetupScene()
    {
        Canvas canvas = Object.FindFirstObjectByType<Canvas>();
        if (canvas == null)
        {
            GameObject canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
        }

        if (Object.FindFirstObjectByType<EventSystem>() == null)
        {
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        }

        RawImage rawImage = FindOrCreateChild<RawImage>(canvas.transform, "CameraPreview", go => { });
        RectTransform previewRect = rawImage.rectTransform;
        previewRect.anchorMin = Vector2.zero;
        previewRect.anchorMax = Vector2.one;
        previewRect.offsetMin = Vector2.zero;
        previewRect.offsetMax = Vector2.zero;

        // AspectRatioFitter는 회전을 모른 채 로컬 공간에서만 크기를 잡아 90/270도에서 프리뷰가 왜곡된다.
        // 프리뷰 크기는 WebCamPreview가 직접 계산하므로, 남아 있으면 꺼둔다(런타임에도 한 번 더 끈다).
        AspectRatioFitter staleFitter = rawImage.GetComponent<AspectRatioFitter>();
        if (staleFitter != null)
        {
            staleFitter.enabled = false;
        }

        // 실제 위치/크기는 BarcodeScannerController.ApplyScanRegionGuide()가 scanRegionWidth/Height 비율로 계산해서 채운다.
        // 여기서는 오브젝트만 만들고, 화면 중앙에 있다는 걸 알 수 있게 카메라 미리보기 바로 위에 순서만 잡아둔다.
        Image scanGuideImage = FindOrCreateChild<Image>(canvas.transform, "ScanRegionGuide", go => { });
        scanGuideImage.color = new Color(0.2f, 1f, 0.4f, 0.18f);
        scanGuideImage.raycastTarget = false;
        scanGuideImage.transform.SetSiblingIndex(rawImage.transform.GetSiblingIndex() + 1);

        TextMeshProUGUI resultText = FindOrCreateChild<TextMeshProUGUI>(canvas.transform, "ResultText", go => { });
        resultText.alignment = TextAlignmentOptions.Center;
        resultText.fontSize = 48;
        resultText.text = "카메라 준비 중...";
        RectTransform textRect = resultText.rectTransform;
        textRect.anchorMin = new Vector2(0f, 0f);
        textRect.anchorMax = new Vector2(1f, 0.15f);
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;
        resultText.transform.SetAsLastSibling(); // 텍스트가 카메라 미리보기 위에 그려지도록

        GameObject scannerGo = GameObject.Find("BarcodeScanner");
        if (scannerGo == null)
        {
            scannerGo = new GameObject("BarcodeScanner");
        }

        // WebCamSource를 먼저 붙인다. BarcodeScannerController의 RequireComponent가 자동으로 추가하긴 하지만
        // 순서를 명시해 두는 편이 인스펙터에서 읽기 좋다.
        // 컴포넌트 이름이 바뀐 적이 있어 예전 씬에는 Missing 스크립트가 남아 있을 수 있다.
        GameObjectUtility.RemoveMonoBehavioursWithMissingScript(scannerGo);

        WebCamSource source = GetOrAdd<WebCamSource>(scannerGo);
        BarcodeScannerController controller = GetOrAdd<BarcodeScannerController>(scannerGo);
        WebCamPreview preview = GetOrAdd<WebCamPreview>(scannerGo);
        BarcodeFilter filter = GetOrAdd<BarcodeFilter>(scannerGo);
        BarcodeScannerStatusText statusText = GetOrAdd<BarcodeScannerStatusText>(scannerGo);

        Wire(controller, ("scanRegionGuide", scanGuideImage.rectTransform));
        Wire(preview,
            ("source", source),
            ("cameraPreview", rawImage));
        Wire(filter, ("controller", controller));
        Wire(statusText,
            ("source", source),
            ("controller", controller),
            ("filter", filter),
            ("resultText", resultText));

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Selection.activeGameObject = scannerGo;
        Debug.Log("[BarcodeScannerSceneSetup] Canvas/CameraPreview/ResultText/BarcodeScanner 배치 및 참조 연결 완료. " +
                  "인식 시 호출할 대상은 BarcodeFilter의 On Matched에 직접 연결하세요. Ctrl+S로 씬을 저장하세요.");
    }

    private static void Wire(Object target, params (string Property, Object Value)[] bindings)
    {
        SerializedObject so = new SerializedObject(target);
        foreach ((string property, Object value) in bindings)
        {
            SerializedProperty found = so.FindProperty(property);
            if (found == null)
            {
                Debug.LogWarning($"[BarcodeScannerSceneSetup] {target.GetType().Name}에 '{property}' 필드가 없습니다.", target);
                continue;
            }
            found.objectReferenceValue = value;
        }
        so.ApplyModifiedProperties();
    }

    private static T GetOrAdd<T>(GameObject go) where T : Component
    {
        T existing = go.GetComponent<T>();
        return existing != null ? existing : go.AddComponent<T>();
    }

    private static T FindOrCreateChild<T>(Transform parent, string name, System.Action<GameObject> onCreate) where T : Component
    {
        Transform existing = parent.Find(name);
        if (existing != null)
        {
            T existingComponent = existing.GetComponent<T>();
            if (existingComponent != null)
            {
                return existingComponent;
            }
        }

        GameObject go = new GameObject(name, typeof(RectTransform), typeof(T));
        go.transform.SetParent(parent, false);
        onCreate(go);
        return go.GetComponent<T>();
    }
}
