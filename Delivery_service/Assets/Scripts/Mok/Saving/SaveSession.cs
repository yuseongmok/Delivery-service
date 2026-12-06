using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DeliveryService.Mok.Saving
{
    public sealed class SaveSession : MonoBehaviour
    {
        public static SaveSession Instance { get; private set; }
        public static bool Loading { get; private set; }
        static bool allowQuit;
        public static bool Exiting { get; private set; }
        public string Status { get; private set; } = "";
        public static bool InGame => SceneManager.GetActiveScene().name != "Lobby";
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            allowQuit = false; Loading = false; Exiting = false;
            if (Instance) return;
            var go = new GameObject("Game save session"); DontDestroyOnLoad(go); Instance = go.AddComponent<SaveSession>();
            Application.wantsToQuit -= WantsQuit; Application.wantsToQuit += WantsQuit;
        }
        static bool WantsQuit() { if (allowQuit) return true; if (!Exiting) Instance.RequestExit(false); return false; }
        public bool SaveNow()
        {
            if (Loading || Exiting || !InGame) { Status = "게임을 진행 중일 때 저장할 수 있습니다."; return false; }
            try
            {
                var data = new SaveData { challenge = GameModeSession.IsChallenge, scene = SceneManager.GetActiveScene().path, savedUtc = DateTime.UtcNow.ToString("O") };
                var player = FindFirstObjectByType<PlayerCombat>();
                if (player)
                {
                    data.position = player.transform.position; data.rotation = player.transform.rotation;
                    if (player.View) data.viewRotation = player.View.transform.localRotation;
                    var weapon = player.GetComponent<PlayerWeapon>(); if (weapon) { data.weapon = (int)weapon.Equipped; data.ammo = weapon.Ammo; }
                }
                SaveStory.Capture(data);
                if (player && player.RiddenBike) { data.position = player.RiddenBike.transform.position + player.RiddenBike.transform.right * 1.5f + Vector3.up; data.viewRotation = Quaternion.identity; }
                if (!FindFirstObjectByType<PrisonMission>() && !FindFirstObjectByType<BankPrologue>()) SaveEconomy.Capture(data);
                if (StoryTutorial.Active) SaveFields.Capture(data, StoryTutorial.Current, "delivered", "loaded", "rode", "CurrentStep");
                SaveStore.Write(SaveStore.PathFor(data.challenge), data);
                Status = "저장 완료 · " + data.checkpoint; return true;
            }
            catch (Exception e) { Debug.LogException(e); Status = "저장하지 못했습니다. 게임은 종료되지 않았습니다.\n" + e.Message; return false; }
        }
        public void RequestExit(bool lobby)
        {
            if (Loading || Exiting) return;
            if (!InGame) { Exit(lobby); return; }
            SaveDialog.Show("저장 후 " + (lobby ? "로비로 돌아가시겠습니까?" : "종료하시겠습니까?"), "현재 진행을 저장할까요?\n저장하지 않으면 마지막 저장 기록이 유지됩니다.", "예 · 저장 후 종료", "아니오 · 저장 안 함",
                () => { if (SaveNow()) Exit(lobby); else SaveDialog.Message("저장 실패", Status); }, () => Exit(lobby));
        }
        static void Exit(bool lobby)
        {
            if (Exiting) return;
            Exiting = true;
            Instance.StartCoroutine(Instance.ExitSafely(lobby));
        }
        IEnumerator ExitSafely(bool lobby)
        {
            // Finish the UI click before releasing pause/input scopes and destroying the window.
            yield return null;
            foreach (var menu in FindObjectsByType<DeliveryService.Yun.Settings.GameSettingsPanel>(FindObjectsSortMode.None)) menu.gameObject.SetActive(false);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Time.timeScale = 0;
            Status = lobby ? "로비로 돌아가는 중…" : "게임을 종료하는 중…";
            // Give queued cursor/focus messages time to settle before Application.Quit.
            yield return new WaitForSecondsRealtime(.2f);
            if (lobby)
            {
                Time.timeScale = 1;
                yield return SceneManager.LoadSceneAsync("Lobby");
                Exiting = false;
                yield break;
            }
            Debug.Log("SAVE_EXIT_READY: cursor released, UI callback completed");
            allowQuit = true;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
        void LateUpdate()
        {
            if (!Exiting) return;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        public void ChooseMode(bool challenge, Action newGame)
        {
            if (Loading) return;
            if (!SaveStore.TryRead(challenge, out var data, out string error))
            {
                if (System.IO.File.Exists(SaveStore.PathFor(challenge))) SaveDialog.Show("저장 파일 확인 필요", error + "\n새 게임을 시작해도 저장 버튼을 누르기 전에는 기존 파일이 유지됩니다.", "새 게임", "돌아가기", newGame, null);
                else newGame();
                return;
            }
            string mode = challenge ? "도전모드" : "스토리모드";
            SaveDialog.Show(mode + " · 저장된 게임", data.checkpoint + "\n" + DateTime.Parse(data.savedUtc).ToLocalTime().ToString("yyyy-MM-dd HH:mm") + "\n새 게임은 다음 저장 시 기존 기록을 덮어씁니다.", "이어하기", "새 게임", () => Load(challenge), newGame);
        }
        public void Load(bool challenge)
        {
            if (Loading) return;
            if (!SaveStore.TryRead(challenge, out var data, out string error)) { SaveDialog.Message("불러오기 실패", error); return; }
            if (!Application.CanStreamedLevelBeLoaded(data.scene)) { SaveDialog.Message("불러오기 실패", "저장된 씬이 빌드에 없습니다."); return; }
            StartCoroutine(LoadSafe(data));
        }
        IEnumerator LoadSafe(SaveData data)
        {
            Loading = true; Status = "저장한 게임을 불러오는 중…";
            var work = new Stack<IEnumerator>(); work.Push(Restore(data)); Exception failure = null;
            while (work.Count > 0)
            {
                object current = null; bool moved = false;
                try { moved = work.Peek().MoveNext(); if (moved) current = work.Peek().Current; }
                catch (Exception e) { failure = e; break; }
                if (!moved) { work.Pop(); continue; }
                if (current is IEnumerator nested) work.Push(nested); else yield return current;
            }
            Loading = false;
            if (failure != null) { Debug.LogException(failure); Time.timeScale = 1; yield return SceneManager.LoadSceneAsync("Lobby"); SaveDialog.Message("불러오기 실패", "원본 저장은 유지되어 있습니다.\n" + failure.Message); }
            else Status = "불러오기 완료 · " + data.checkpoint;
        }
        IEnumerator Restore(SaveData data)
        {
            foreach (var panel in FindObjectsByType<DeliveryService.Yun.Settings.GameSettingsPanel>(FindObjectsSortMode.None)) panel.gameObject.SetActive(false);
            Time.timeScale = 1; Time.fixedDeltaTime = .02f;
            GameModeSession.Select(data.challenge); StoryTutorial.Requested = !data.challenge && data.chapterStep == -1;
            if (MoneyManager.Instance) Destroy(MoneyManager.Instance.gameObject);
            yield return null;
            yield return SceneManager.LoadSceneAsync(data.scene);
            yield return null; yield return null;
            yield return SaveStory.Restore(data);
            if (data.systems.Count > 0) yield return SaveEconomy.Restore(data);
            yield return null;
            SaveStory.RestorePosition(data);
            SaveStory.RestoreCompanion();
            var player = FindFirstObjectByType<PlayerCombat>();
            if (player)
            {
                var weapon = player.GetComponent<PlayerWeapon>(); if (weapon) { weapon.Equip((WeaponKind)data.weapon); weapon.GrantMissionAmmo(data.ammo); }
                player.ResetAfterWaterRescue();
            }
            var challenge = FindFirstObjectByType<ChallengeRun>();
            bool summary = challenge && challenge.Settled;
            Cursor.visible = summary; Cursor.lockState = summary ? CursorLockMode.None : CursorLockMode.Locked;
            Physics.SyncTransforms();
        }
        void OnGUI()
        {
            if (!Loading && !Exiting) return;
            GUI.depth = -32760; var previous = GUI.color; GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture); GUI.color = Color.white;
            GUI.Label(new Rect(0, Screen.height * .45f, Screen.width, 70), Status, new GUIStyle(GUI.skin.label) { font = MokUIFont.Font, fontSize = 26, alignment = TextAnchor.MiddleCenter }); GUI.color = previous;
        }
        void OnDestroy() { if (Instance == this) { Application.wantsToQuit -= WantsQuit; Instance = null; } }
    }
}
