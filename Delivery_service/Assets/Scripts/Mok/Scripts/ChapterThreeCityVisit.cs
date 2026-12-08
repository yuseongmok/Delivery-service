using UnityEngine;
using UnityEngine.SceneManagement;
using DeliveryService.Yun;

namespace DeliveryService.Mok
{
    // 3챕터에서 터널을 지나 JJinCity(무기상)에 오면 1챕터 미션 문자·목록 대신 무기상 의뢰를 미션 앱에 보여 준다.
    static class ChapterThreeCityVisit
    {
        public static bool Active { get; private set; }
        static System.Func<string> goal;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        static void Boot() { SceneManager.sceneLoaded -= Loaded; SceneManager.sceneLoaded += Loaded; }

        static void Loaded(Scene scene, LoadSceneMode mode)
        {
            if (Active && StoryChapterBrief.Goal == goal) StoryChapterBrief.Clear();
            Active = false; goal = null;
            foreach (var arms in Object.FindObjectsByType<ChapterThreeArmsMission>(FindObjectsSortMode.None))
            {
                if (arms.handoffOnly || !arms.Available || arms.gameObject.scene != scene) continue;
                var mission = arms;
                goal = () => mission && mission.objective ? mission.objective.text : "";
                StoryChapterBrief.Title = "무기상 의뢰";
                StoryChapterBrief.Reason = "야마자키파와 박진웅 일당이 우리를 찾고 있다. 실장이 소개한 무기상에게서 몸을 지킬 무기를 구하자.";
                StoryChapterBrief.Goal = goal;
                Active = true;
                return;
            }
        }
    }
}
