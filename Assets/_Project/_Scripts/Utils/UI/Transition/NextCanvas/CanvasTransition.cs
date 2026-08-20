using System;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
public class CanvasTransition : MonoBehaviour
{
    [Header("Color")]
    [Tooltip("Màu của màn che chuyển cảnh (áp dụng cho cả Square và Circle)")]
    [SerializeField] private Color transitionColor = new Color(0.44705886f, 0.28627452f, 0.32941177f, 1f);

    [Header("Optional Overrides")]
    [Tooltip("Nếu để trống, script sẽ tự tìm shader 'UI/Circle Cutout' để tạo Material.")]
    [SerializeField] private Material circleCutoutMaterial;

    [Header("Square Slide In")]
    [SerializeField] private float squareDuration = 0.5f;
    [SerializeField] private Vector2 squareStartPos = new Vector2(2500f, -700f);
    [SerializeField] private Vector2 squareEndPos = Vector2.zero;
    [SerializeField] private Vector2 squareSize = new Vector2(3000f, 3000f);
    [SerializeField] private float squareRotation = -20f;
    [SerializeField] private AnimationCurve squareCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("Circle Reveal")]
    [SerializeField] private float circleDuration = 1.2f;
    [SerializeField] private AnimationCurve radiusCurve = new AnimationCurve(
        new Keyframe(0f, -0.031982422f, 0f, 0f),
        new Keyframe(0.25f, -0.03681028f, 0f, 0f),
        new Keyframe(0.5690436f, 0.19142762f, 0f, 0f),
        new Keyframe(0.73122644f, 0.20750433f, 4.163247f, 4.163247f),
        new Keyframe(0.9989037f, 0.70436954f, 0f, 0f)
    );

    // Private runtime references
    private RectTransform rootRect;
    private RectTransform squareCover;
    private Image squareImage;
    private Image circleOverlay;
    private Material circleMaterial;
    private bool isPlaying;

    private static readonly int RadiusId = Shader.PropertyToID("_Radius");
    private const string ShaderName = "UI/Circle Cutout";

    public float TotalDuration => Mathf.Max(0.01f, squareDuration + circleDuration);

    private void Awake()
    {
        Initialize();
    }

    private void OnDestroy()
    {
        if (circleMaterial != null)
        {
            if (Application.isPlaying)
                Destroy(circleMaterial);
            else
                DestroyImmediate(circleMaterial);
        }
    }

    /// <summary>
    /// Tự động khởi tạo và căn chỉnh toàn bộ UI Hierarchy và Material
    /// </summary>
    public void Initialize()
    {
        if (rootRect == null)
            rootRect = GetComponent<RectTransform>();

        // Thiết lập Root full màn hình
        StretchFull(rootRect);

        // Đảm bảo Canvas chuyển cảnh luôn hiển thị đè lên trên cùng
        Canvas canvas = GetComponent<Canvas>();
        if (canvas != null)
        {
            canvas.overrideSorting = true;
            canvas.sortingOrder = 999;
        }

        EnsureObjectsCreated();
        EnsureCircleMaterial();
        UpdateVisuals();

        // Ẩn 2 lớp phủ ban đầu
        if (squareCover != null) squareCover.gameObject.SetActive(false);
        if (circleOverlay != null) circleOverlay.gameObject.SetActive(false);
    }

    private void EnsureObjectsCreated()
    {
        if (rootRect == null)
            rootRect = GetComponent<RectTransform>();

        // 1. Tự tạo Square Cover nếu chưa có
        if (squareCover == null)
        {
            Transform existing = transform.Find("SquareCover");
            GameObject squareObj = existing != null ? existing.gameObject : new GameObject("SquareCover", typeof(RectTransform), typeof(Image));
            squareObj.transform.SetParent(transform, false);

            squareCover = squareObj.GetComponent<RectTransform>();
            squareImage = squareObj.GetComponent<Image>();

            squareCover.anchorMin = new Vector2(0.5f, 0.5f);
            squareCover.anchorMax = new Vector2(0.5f, 0.5f);
            squareCover.pivot = new Vector2(0.5f, 0.5f);
            squareCover.sizeDelta = squareSize;
            squareCover.localEulerAngles = new Vector3(0f, 0f, squareRotation);
            squareImage.raycastTarget = true;
        }

        // 2. Tự tạo Circle Overlay nếu chưa có
        if (circleOverlay == null)
        {
            Transform existing = transform.Find("CircleCutOverlay");
            if (existing == null) existing = transform.Find("CircleOverlay");
            GameObject circleObj = existing != null ? existing.gameObject : new GameObject("CircleCutOverlay", typeof(RectTransform), typeof(Image));
            circleObj.transform.SetParent(transform, false);

            RectTransform circleRect = circleObj.GetComponent<RectTransform>();
            circleOverlay = circleObj.GetComponent<Image>();
            StretchFull(circleRect);
            circleOverlay.raycastTarget = true;
        }
    }

    private void EnsureCircleMaterial()
    {
        if (circleMaterial != null) return;

        if (circleCutoutMaterial != null)
        {
            circleMaterial = Instantiate(circleCutoutMaterial);
        }
        else
        {
            Shader shader = Shader.Find(ShaderName);
            if (shader == null)
            {
                Debug.LogError($"[CanvasTransition] Không tìm thấy Shader '{ShaderName}'. Hãy đảm bảo file 'UI_CircleCutout.shader' đã được đưa vào project.", this);
                return;
            }
            circleMaterial = new Material(shader);
        }

        circleMaterial.name = "CanvasTransition_CircleMaterial (Runtime Instance)";
        circleMaterial.hideFlags = HideFlags.DontSave;

        if (circleOverlay != null)
            circleOverlay.material = circleMaterial;
    }

    private void UpdateVisuals()
    {
        if (squareImage != null)
            squareImage.color = transitionColor;

        if (circleOverlay != null)
            circleOverlay.color = transitionColor;
    }

    private void StretchFull(RectTransform rect)
    {
        if (rect == null) return;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    public async Awaitable PlayAsync(Action onCovered)
    {
        if (isPlaying)
            return;

        Initialize();
        isPlaying = true;

        circleOverlay.gameObject.SetActive(false);
        squareCover.gameObject.SetActive(true);

        squareCover.anchoredPosition = squareStartPos;
        SetCircleRadius(0f);

        // 1. Vuốt hình vuông góc nghiêng vào che màn hình
        await PlaySquareInAsync();

        // 2. Bắn sự kiện chuyển scene/reset level
        onCovered?.Invoke();

        // 3. Đợi 1 frame để scene/level mới sẵn sàng
        await Awaitable.NextFrameAsync();

        // 4. Chuyển sang Circle Cutout để lộ màn hình mới theo đường cong curve
        squareCover.gameObject.SetActive(false);
        circleOverlay.gameObject.SetActive(true);

        await PlayCircleRevealAsync();

        // 5. Kết thúc chuyển cảnh
        circleOverlay.gameObject.SetActive(false);
        isPlaying = false;
    }

    private async Awaitable PlaySquareInAsync()
    {
        float time = 0f;

        while (time < squareDuration)
        {
            float t = time / squareDuration;
            float curvedT = squareCurve.Evaluate(t);

            squareCover.anchoredPosition = Vector2.LerpUnclamped(squareStartPos, squareEndPos, curvedT);

            time += Time.unscaledDeltaTime;
            await Awaitable.NextFrameAsync();
        }

        squareCover.anchoredPosition = squareEndPos;
    }

    private async Awaitable PlayCircleRevealAsync()
    {
        float time = 0f;

        while (time < circleDuration)
        {
            float t = time / circleDuration;
            float radius = radiusCurve.Evaluate(t);

            SetCircleRadius(radius);

            time += Time.unscaledDeltaTime;
            await Awaitable.NextFrameAsync();
        }

        SetCircleRadius(radiusCurve.Evaluate(1f));
    }

    private bool SetCircleRadius(float radius)
    {
        if (circleMaterial == null)
            EnsureCircleMaterial();

        if (circleMaterial == null || !circleMaterial.HasProperty(RadiusId))
            return false;

        circleMaterial.SetFloat(RadiusId, radius);
        return true;
    }
}