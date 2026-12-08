using UnityEngine;
using UnityEngine.SceneManagement;
namespace DeliveryService.Mok
{
    // 찐시티의 경찰·수배·숨기·도둑 시스템은 도전모드에서만 쓰고 스토리에서는 씬 로드 직후 제거한다.
    static class StoryPoliceRemoval
    {
        const string CityScene = "JJinCity";
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        static void Boot() { SceneManager.sceneLoaded -= Loaded; SceneManager.sceneLoaded += Loaded; }
        static void Loaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != CityScene) return;
            // 민기의 수배 안내 대사·문자는 스토리 전용이라 도전모드에서도 띄우지 않는다.
            foreach (var root in scene.GetRootGameObjects())
                foreach (var c in root.GetComponentsInChildren<FirstWantedLesson>(true)) Object.DestroyImmediate(c);
            if (GameModeSession.IsChallenge) return;
            foreach (var root in scene.GetRootGameObjects())
            {
                // Start 전에 즉시 지워 경찰 생성·수배 UI가 한 프레임도 동작하지 않게 한다.
                foreach (var m in root.GetComponentsInChildren<PoliceManager>(true)) if (m) Object.DestroyImmediate(m.gameObject);
                foreach (var m in root.GetComponentsInChildren<RobberyManager>(true)) if (m) Object.DestroyImmediate(m.gameObject); // 도둑도 도전모드 전용
                foreach (var c in root.GetComponentsInChildren<WantedHUD>(true)) Object.DestroyImmediate(c);
                foreach (var c in root.GetComponentsInChildren<PlayerHiding>(true)) Object.DestroyImmediate(c);
                foreach (var c in root.GetComponentsInChildren<HidingDumpster>(true)) Object.DestroyImmediate(c);
            }
        }
    }
}
