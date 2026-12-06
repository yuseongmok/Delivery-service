using UnityEngine;
using UnityEngine.UI;

namespace DeliveryService.Mok.Saving
{
    public sealed class SaveMenuActions : MonoBehaviour
    {
        public Button save, load; public Text status;
        public static void Attach(Transform window)
        {
            if (!window || window.GetComponentInChildren<SaveMenuActions>(true)) return;
            var prefab = Resources.Load<GameObject>("MokSaving/SaveMenuActions"); if (!prefab) return;
            var rect = (RectTransform)window; rect.sizeDelta += new Vector2(0, 110);
            foreach (RectTransform child in window) if (child.anchorMin == child.anchorMax) child.anchoredPosition += Vector2.up * 55;
            var row = Instantiate(prefab, window, false).transform;
            row.localScale = Vector3.one * Mathf.Min(1f, (rect.rect.width - 32f) / 756f);
        }
        void Awake()
        {
            save.onClick.AddListener(() => { SaveSession.Instance.SaveNow(); status.text = SaveSession.Instance.Status; });
            load.onClick.AddListener(() => SaveDialog.Show("저장한 게임을 불러올까요?", "저장하지 않은 현재 진행은 사라집니다.", "불러오기", "돌아가기", () => SaveSession.Instance.Load(GameModeSession.IsChallenge), null));
        }
        void OnEnable() { status.text = "스토리·도전모드는 각각 저장됩니다."; }
        void Update() { save.interactable = load.interactable = SaveSession.InGame && !SaveSession.Loading && !SaveDialog.Open; }
    }
}
