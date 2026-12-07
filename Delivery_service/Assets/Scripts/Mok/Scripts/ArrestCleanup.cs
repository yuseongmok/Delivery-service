using UnityEngine;
namespace DeliveryService.Mok
{
    // 경찰에 잡히면 경찰 안내 문자와 플레이어에게 시비가 붙은 시민 상태를 정리한다.
    public static class ArrestCleanup
    {
        public const string PoliceLessonTitle = "경찰을 따돌리는 방법";
        public static void Run()
        {
            StoryPhoneInbox.Current?.Drop(PoliceLessonTitle);
            foreach (var lesson in Object.FindObjectsByType<FirstWantedLesson>(FindObjectsSortMode.None)) if (lesson.panel) lesson.panel.SetActive(false);
            foreach (var citizen in Object.FindObjectsByType<CitizenCombat>(FindObjectsSortMode.None)) citizen.ResetAfterArrest();
        }
    }
}
