using UnityEngine;
using UnityEngine.UI;

public class TestTransitionButton : MonoBehaviour
{
    [SerializeField] private CanvasTransition transition;
    [SerializeField] private Image sampleImage; // (Không bắt buộc) để thấy hình nền đổi khi bị che

    public async void OnClickTest()
    {
        await transition.PlayAsync(onCovered: () =>
        {
            // Điểm này là lúc màn che đã phủ kín hoàn toàn màn hình
            Debug.Log("Màn hình đã bị che kín! Đang đổi màn/dữ liệu...");

            if (sampleImage != null)
            {
                sampleImage.color = (sampleImage.color == Color.red) ? Color.green : Color.red;
            }
        });

        Debug.Log("Hiệu ứng mở vòng tròn kết thúc!");
    }
}