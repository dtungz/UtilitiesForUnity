using System;
using UnityEngine;
using UnityEngine.UI;

public enum TransitionSlideDirection
{
    RightToLeft,
    LeftToRight
}

[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
public sealed class NextLevelTransition : MonoBehaviour
{
    [Header("Manual References (Optional)")]
    [Tooltip("Nếu để trống, script sẽ tự lấy RectTransform của chính GameObject này.")]
    [SerializeField] private RectTransform transitionRoot;

    [Header("Bar Colors & Configuration")]
    [Tooltip("Danh sách màu cho từng bar (xếp từ trên xuống dưới). Bạn có thể thêm/bớt số lượng màu tuỳ thích.")]
    [SerializeField] private Color[] barColors = new Color[]
    {
        new Color(0.95f, 0.26f, 0.21f), // Đỏ
        new Color(1.00f, 0.60f, 0.00f), // Cam
        new Color(1.00f, 0.92f, 0.23f), // Vàng
        new Color(0.30f, 0.69f, 0.31f), // Xanh lá
        new Color(0.13f, 0.59f, 0.95f), // Xanh dương
        new Color(0.25f, 0.32f, 0.71f), // Indigo
        new Color(0.61f, 0.15f, 0.69f)  // Tím
    };

    [Header("Motion")]
    [SerializeField] private TransitionSlideDirection direction = TransitionSlideDirection.RightToLeft;
    [SerializeField, Min(0.05f)] private float moveDuration = 0.42f;
    [SerializeField, Min(0f)] private float barStagger = 0.055f;
    [SerializeField, Min(1f)] private float travelDistanceMultiplier = 1.1f;
    [SerializeField] private AnimationCurve moveCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    private RectTransform[] bars;
    private Image[] barImages;
    private bool isPlaying;

    public bool IsPlaying => isPlaying;

    private void Awake()
    {
        Initialize();
    }

    private void Initialize()
    {
        if (transitionRoot == null)
            transitionRoot = GetComponent<RectTransform>();

        EnsureBarsCreated();
        HideImmediate();
    }

    /// <summary>
    /// Tự động sinh ra các GameObject RectTransform + Image tương ứng với số lượng màu
    /// </summary>
    private void EnsureBarsCreated()
    {
        int count = (barColors != null && barColors.Length > 0) ? barColors.Length : 7;

        if (bars != null && bars.Length == count && AllBarsValid())
        {
            UpdateBarColors();
            return;
        }

        // Dọn dẹp các bar cũ nếu có
        if (bars != null)
        {
            foreach (var b in bars)
            {
                if (b != null)
                    Destroy(b.gameObject);
            }
        }

        bars = new RectTransform[count];
        barImages = new Image[count];

        for (int i = 0; i < count; i++)
        {
            GameObject barObj = new GameObject($"TransitionBar_{i}", typeof(RectTransform), typeof(Image));
            barObj.transform.SetParent(transitionRoot, false);

            RectTransform rect = barObj.GetComponent<RectTransform>();
            Image img = barObj.GetComponent<Image>();

            // Anchor chia đều dọc theo màn hình từ trên xuống dưới
            float topY = (float)(count - i) / count;
            float bottomY = (float)(count - 1 - i) / count;

            rect.anchorMin = new Vector2(0f, bottomY);
            rect.anchorMax = new Vector2(1f, topY);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            img.color = (barColors != null && i < barColors.Length) ? barColors[i] : Color.white;
            img.raycastTarget = true; // Chặn click trong lúc đang transition

            bars[i] = rect;
            barImages[i] = img;
        }
    }

    private bool AllBarsValid()
    {
        for (int i = 0; i < bars.Length; i++)
        {
            if (bars[i] == null) return false;
        }
        return true;
    }

    private void UpdateBarColors()
    {
        if (barImages == null || barColors == null) return;
        for (int i = 0; i < barImages.Length; i++)
        {
            if (barImages[i] != null && i < barColors.Length)
                barImages[i].color = barColors[i];
        }
    }

    public void HideImmediate()
    {
        if (transitionRoot != null)
        {
            transitionRoot.gameObject.SetActive(false);
            return;
        }

        gameObject.SetActive(false);
    }

    public async Awaitable PlayAsync(Action onCovered)
    {
        if (isPlaying)
            return;

        if (transitionRoot == null)
            transitionRoot = GetComponent<RectTransform>();

        EnsureBarsCreated();

        isPlaying = true;
        transitionRoot.gameObject.SetActive(true);
        Canvas.ForceUpdateCanvases();
        SetBarsAtEntrySide();

        try
        {
            // Trượt vào che kín màn hình
            await AnimateBarsAsync(isEntering: true);

            // Bắn callback tải level / thay đổi dữ liệu
            onCovered?.Invoke();

            // Chờ 1 frame để nội dung mới render xong
            await Awaitable.NextFrameAsync();

            // Trượt ra khỏi màn hình
            await AnimateBarsAsync(isEntering: false);
        }
        finally
        {
            isPlaying = false;
            transitionRoot.gameObject.SetActive(false);
        }
    }

    private async Awaitable AnimateBarsAsync(bool isEntering)
    {
        float duration = Mathf.Max(0.05f, moveDuration);
        float stagger = Mathf.Max(0f, barStagger);
        int maximumOrder = GetStaggerOrder(0);
        float totalDuration = duration + stagger * maximumOrder;
        float travelDistance = GetTravelDistance();
        float entrySide = direction == TransitionSlideDirection.RightToLeft ? 1f : -1f;
        float exitSide = -entrySide;
        float elapsed = 0f;

        while (elapsed < totalDuration)
        {
            for (int index = 0; index < bars.Length; index++)
            {
                float delay = GetStaggerOrder(index) * stagger;
                float normalizedTime = Mathf.Clamp01((elapsed - delay) / duration);
                float curvedTime = moveCurve != null
                    ? moveCurve.Evaluate(normalizedTime)
                    : normalizedTime;

                float fromX = isEntering ? entrySide * travelDistance : 0f;
                float toX = isEntering ? 0f : exitSide * travelDistance;

                bars[index].anchoredPosition = new Vector2(
                    Mathf.LerpUnclamped(fromX, toX, curvedTime),
                    0f
                );
            }

            elapsed += Time.unscaledDeltaTime;
            await Awaitable.NextFrameAsync();
        }

        for (int index = 0; index < bars.Length; index++)
        {
            float finalX = isEntering ? 0f : exitSide * travelDistance;
            bars[index].anchoredPosition = new Vector2(finalX, 0f);
        }
    }

    private void SetBarsAtEntrySide()
    {
        float travelDistance = GetTravelDistance();
        float entrySide = direction == TransitionSlideDirection.RightToLeft ? 1f : -1f;

        for (int index = 0; index < bars.Length; index++)
        {
            bars[index].anchoredPosition = new Vector2(entrySide * travelDistance, 0f);
        }
    }

    private int GetStaggerOrder(int index)
    {
        int centerIndex = bars.Length / 2;
        return Mathf.Abs(index - centerIndex);
    }

    private float GetTravelDistance()
    {
        float rootWidth = transitionRoot.rect.width;
        if (rootWidth <= 0f)
            rootWidth = Screen.width;

        return rootWidth * Mathf.Max(1f, travelDistanceMultiplier);
    }
}