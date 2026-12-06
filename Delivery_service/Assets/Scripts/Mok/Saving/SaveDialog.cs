using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace DeliveryService.Mok.Saving
{
    public sealed class SaveDialog : MonoBehaviour
    {
        public Text heading, body, yesText, noText;
        public Button yes, no, cancel;
        static SaveDialog active;
        Action accepted, declined; float speed; CursorLockMode cursor; bool visible;
        public static bool Open => active;
        public static void Show(string title, string text, string accept, string decline, Action onYes, Action onNo)
        {
            if (active) return;
            var prefab = Resources.Load<GameObject>("MokSaving/SaveDialog");
            if (!prefab) { Debug.LogError("저장 확인 UI 프리팹이 없습니다."); return; }
            active = Instantiate(prefab).GetComponent<SaveDialog>(); DontDestroyOnLoad(active.gameObject);
            active.speed = Time.timeScale; active.cursor = Cursor.lockState; active.visible = Cursor.visible;
            active.heading.text = title; active.body.text = text; active.yesText.text = accept; active.noText.text = decline;
            active.accepted = onYes; active.declined = onNo;
            active.yes.onClick.AddListener(() => active.Finish(active.accepted)); active.no.onClick.AddListener(() => active.Finish(active.declined)); active.cancel.onClick.AddListener(() => active.Finish(null));
            active.no.gameObject.SetActive(!string.IsNullOrEmpty(decline));
            Time.timeScale = 0; Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(active.yes.gameObject);
        }
        public static void Message(string title, string text) => Show(title, text, "확인", "", null, null);
        void LateUpdate() { Time.timeScale = 0; Cursor.lockState = CursorLockMode.None; Cursor.visible = true; if (Input.GetKeyDown(KeyCode.Escape)) Finish(null); }
        void Finish(Action action)
        {
            Time.timeScale = speed; Cursor.lockState = cursor; Cursor.visible = visible;
            active = null; gameObject.SetActive(false); Destroy(gameObject); action?.Invoke();
        }
    }
}
