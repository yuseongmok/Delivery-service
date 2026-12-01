using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DeliveryService.Mok;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DeliveryService.Yun
{
    // First finale beat only: captivity handoff, shutters, stored weapon, call, opening defense.
    [DefaultExecutionOrder(20000)]
    public sealed class ChapterThreeSiege : MonoBehaviour
    {
        public enum Phase { Idle, Intro, Shutter, Weapon, Call, Defending, OpeningSecured }
        public Phase State { get; private set; }
        public YamajakiCaptivityMission previous;
        public PlayerCombat player;
        public Transform shutterSwitch, weaponPoint;
        public Transform[] shutterPanels;
        [Header("Saved front entrance rolling shutter")]
        public Transform entranceShutter, entranceBottom;
        public Transform[] entranceSlats;
        public BoxCollider entranceBlocker;
        public UnityEngine.AI.NavMeshObstacle entranceObstacle;
        public float entranceHeight = 3f, entranceWidth = 2.8f, shutterCloseSeconds = 2.5f;
        float[] slatClosedY;
        public float shutterRise = 2.8f, interactionReach = 2.5f, lineSeconds = 4f;
        public GameObject pistolDisplay, gatlingDisplay;
        public GameObject mingiPhone, mingiPistol;
        public Transform phoneContact;
        public Camera conversationCamera;
        public CitizenCombat[] openingEnemies;
        public GameObject dialogueRoot;
        public Text subtitle, objective, prompt;
        public GameObject objectiveCard;
        public Text objectiveTitle, objectiveBody, dialogueHint;
        CanvasGroup fallbackCard;
        float fallbackAlpha;
        bool hintCaptured, originalHintEnabled;
        public UnityEvent onDefenseStarted, onOpeningSecured;
        [TextArea] public string[] openingLines = {
            "플레이어: 앞도 뒤도 막혔어.. 지금 나가면 바로 보여.",
            "민기: 셔터 내려. 준비한 것부터 꺼내자." };
        [TextArea] public string[] callLines = {
            "민기: 좋은생각이 있어! 적은 적으로 막아야지..",
            "민기: 우린 아직 살아있다.",
            "민기: 네가 시킨 금고 일이 어떤 목적이였는지도 알고있지",
            "민기: 돈도 여기있다. 직접 가져가.",
            "민기: 늦으면 야마자키파한테 네 얘기부터 하게 될거야.",
            "플레이어: 뭐야! 둘 다 오면 우리는!!",
            "민기: 서로 쏘게 만들고 우리는 그틈에 도망치는거지",
            "플레이어: 좋아 그때까지만 버티자는거지?",
            "민기: 그래 준비해!" };
        readonly Dictionary<Behaviour, bool> suspended = new Dictionary<Behaviour, bool>();
        PlayerMove move; bool control, locked, busy; CursorLockMode cursor; bool cursorVisible;
        Vector3[] closedPositions;
        WeaponKind selected;
        readonly StoryCutscene.LineSkip skip = new StoryCutscene.LineSkip();
        void Awake()
        {
            if (entranceSlats != null) slatClosedY = entranceSlats.Select(t => t.localPosition.y).ToArray();
            SetEntranceClosed(0);
        }
        void SetEntranceClosed(float amount)
        {
            if (!entranceShutter || slatClosedY == null) return;
            float height = entranceHeight * Mathf.Clamp01(amount);
            for (int i = 0; i < entranceSlats.Length; i++)
            {
                var p = entranceSlats[i].localPosition;
                p.y = Mathf.Min(0, slatClosedY[i] + entranceHeight - height);
                entranceSlats[i].localPosition = p;
            }
            if (entranceBottom) entranceBottom.localPosition = new Vector3(0, -height, 0);
            var center = new Vector3(0, -height * .5f, 0);
            var size = new Vector3(entranceWidth, Mathf.Max(.01f, height), .16f);
            if (entranceBlocker) { entranceBlocker.center = center; entranceBlocker.size = size; entranceBlocker.enabled = height > .05f; }
            if (entranceObstacle) { entranceObstacle.center = center; entranceObstacle.size = size; entranceObstacle.enabled = amount >= .99f; }
        }
        public void BeginSiege()
        {
            if (State != Phase.Idle || busy) return;
            StartCoroutine(Begin());
        }
        IEnumerator Begin()
        {
            busy = true;
            // The previous sequence invokes its event before its final fade/unlock.
            // Wait for that handoff so it cannot overwrite this sequence's input lock.
            while (previous.State != YamajakiCaptivityMission.Phase.Complete ||
                previous.chapter.blackout && previous.chapter.blackout.color.a > .01f) yield return null;
            yield return null;
            selected = ChapterThreeArmsMission.PurchasedWeapon ?? previous.chapter.fallbackWeapon;
            if (selected != WeaponKind.Gatling) selected = WeaponKind.Pistol;
            if (closedPositions == null) closedPositions = shutterPanels.Select(t => t.localPosition).ToArray();
            for (int i = 0; i < shutterPanels.Length; i++) shutterPanels[i].localPosition = closedPositions[i] + Vector3.up * shutterRise;
            SetEntranceClosed(0);
            pistolDisplay.SetActive(selected == WeaponKind.Pistol); gatlingDisplay.SetActive(selected == WeaponKind.Gatling);
            foreach (Transform t in previous.chapter.transform)
                if (t.name.StartsWith("컷신 무기 · ")) t.gameObject.SetActive(false);
            player.GetComponent<PlayerWeapon>().Equip(WeaponKind.None);
            State = Phase.Intro; yield return Dialogue(openingLines);
            State = Phase.Shutter; busy = false; SetObjective("매장 방어 · 셔터 스위치 작동");
        }
        void Update()
        {
            if (State == Phase.Idle || Time.timeScale <= 0) return;
            prompt.text = "";
            if (busy) return;
            var target = State == Phase.Shutter ? shutterSwitch : State == Phase.Weapon ? weaponPoint : null;
            if (target && Near(target))
            {
                prompt.text = State == Phase.Shutter ? "F [셔터 내리기]" : "F [보관한 무기 꺼내기]";
                if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame) InteractCurrent();
            }
            if (State == Phase.Defending && openingEnemies.All(e => e.Health <= 0 || e.Npc.IsDead))
            {
                State = Phase.OpeningSecured;
                SetObjective("매장 방어 · 첫 진입 저지 완료");
                onOpeningSecured?.Invoke();
            }
        }
        bool Near(Transform target)
        {
            if (!player.CanAct || Vector3.Distance(player.transform.position, target.position) > interactionReach) return false;
            var direction = target.position - player.View.transform.position;
            if (Vector3.Dot(player.View.transform.forward, direction.normalized) < .5f) return false;
            return !Physics.Raycast(player.View.transform.position, direction.normalized, out var hit,
                Mathf.Max(0, direction.magnitude - .15f), ~0, QueryTriggerInteraction.Ignore) || hit.transform.IsChildOf(target);
        }
        public void InteractCurrent()
        {
            if (busy || Time.timeScale <= 0) return;
            if (State == Phase.Shutter && Near(shutterSwitch)) StartCoroutine(CloseShutters());
            else if (State == Phase.Weapon && Near(weaponPoint)) StartCoroutine(PrepareDefense());
        }
        IEnumerator CloseShutters()
        {
            busy = true; Lock();
            for (float t = 0; t < Mathf.Max(.1f, shutterCloseSeconds); t += Time.deltaTime)
            {
                float amount = Mathf.SmoothStep(0, 1, t / Mathf.Max(.1f, shutterCloseSeconds));
                for (int i = 0; i < shutterPanels.Length; i++) shutterPanels[i].localPosition = closedPositions[i] + Vector3.up * shutterRise * (1 - amount);
                SetEntranceClosed(amount); yield return null;
            }
            for (int i = 0; i < shutterPanels.Length; i++) shutterPanels[i].localPosition = closedPositions[i];
            SetEntranceClosed(1);
            State = Phase.Weapon; SetObjective("매장 방어 · 보관함에서 " + WeaponCatalog.Names[(int)selected] + " 꺼내기");
            yield return Release(); busy = false;
        }
        IEnumerator PrepareDefense()
        {
            busy = true; Lock();
            var visual = selected == WeaponKind.Gatling ? gatlingDisplay : pistolDisplay;
            var start = visual.transform.position;
            for (float t = 0; t < .6f; t += Time.deltaTime)
            { visual.transform.position = Vector3.Lerp(start, player.View.transform.position + player.View.transform.forward * .45f - Vector3.up * .3f, t / .6f); yield return null; }
            visual.SetActive(false); visual.transform.position = start;
            var weapon = player.GetComponent<PlayerWeapon>(); weapon.Equip(selected); weapon.GrantMissionAmmo(90);
            var mingi = previous.chapter.mingiActor;
            if (mingiPistol) mingiPistol.SetActive(false);
            if (mingiPhone) mingiPhone.transform.localRotation = Quaternion.Euler(90, 0, 0);
            if (mingiPhone) mingiPhone.SetActive(true);
            if (mingi) { mingi.rightContact = phoneContact; mingi.leftContact = null; mingi.reach = 1; }
            State = Phase.Call; yield return Dialogue(callLines);
            if (mingiPhone) mingiPhone.SetActive(false);
            if (mingi) mingi.reach = 0;
            if (mingiPistol) mingiPistol.SetActive(true);
            State = Phase.Defending; busy = false; SetObjective("매장 방어 · 정문으로 들어오는 야마자키파 저지");
            foreach (var enemy in openingEnemies) { enemy.gameObject.SetActive(true); enemy.Provoke(player); }
            onDefenseStarted?.Invoke();
        }
        IEnumerator Dialogue(string[] lines)
        {
            Lock(); skip.Skipping = false; dialogueRoot.SetActive(true); objective.gameObject.SetActive(false); prompt.text = "";
            if (conversationCamera && previous.chapter.mingiActor)
            {
                var actor = previous.chapter.mingiActor.transform;
                conversationCamera.transform.position = actor.position + actor.forward * 2.3f + actor.right * .6f + Vector3.up * 1.55f;
                conversationCamera.transform.LookAt(actor.position + Vector3.up * 1.4f);
                conversationCamera.enabled = true;
            }
            foreach (var line in lines)
            {
                if (skip.Skipping) break;
                subtitle.text = line;
                // Saved UI owns the bars/hint here; invoking the global overlay as well
                // would draw a second hint over it. Preserve the same input semantics.
                for (float t = 0; t < lineSeconds; t += Time.deltaTime)
                {
                    if (skip.Skipping) break;
                    if (Time.timeScale > 0 && t > .15f && Keyboard.current != null)
                    {
                        if (Keyboard.current.spaceKey.wasPressedThisFrame) { skip.Skipping = true; break; }
                        if (Keyboard.current.fKey.wasPressedThisFrame) break;
                    }
                    yield return null;
                }
            }
            if (conversationCamera) conversationCamera.enabled = false;
            subtitle.text = ""; dialogueRoot.SetActive(false); objective.gameObject.SetActive(true); yield return Release();
        }
        void SetObjective(string text) { objective.gameObject.SetActive(true); objective.text = text; }
        void LateUpdate()
        {
            // The shared white overlay already owns the hint during captivity.
            // Chapter-local hints must not be drawn over it.
            var legacyHint = previous ? previous.chapter.skipHint : null;
            if (legacyHint)
            {
                if (!hintCaptured) { originalHintEnabled = legacyHint.enabled; hintCaptured = true; }
                legacyHint.enabled = originalHintEnabled && !StoryCutscene.Active;
                legacyHint.color = Color.white;
            }
            if (dialogueHint) { dialogueHint.enabled = !StoryCutscene.Active; dialogueHint.color = Color.white; }
            if (objectiveCard)
            {
                objective.enabled = false;
                bool show = State != Phase.Idle && !busy && !dialogueRoot.activeSelf;
                objectiveCard.SetActive(show);
                if (show)
                {
                    var plain = System.Text.RegularExpressions.Regex.Replace(objective.text, "<[^>]+>", "");
                    StoryObjectiveCard.Split(plain, "매장 방어", out var title, out var body);
                    objectiveTitle.text = title; objectiveBody.text = body;
                }
            }
            if (State == Phase.Idle) return;
            foreach (var bar in previous.chapter.letterbox)
                if (bar) bar.gameObject.SetActive(false);
            if (!fallbackCard)
            {
                var hud = FindFirstObjectByType<CompactHUD>();
                var order = hud ? hud.transform.Find("Order") : null;
                if (order)
                {
                    fallbackCard = order.GetComponent<CanvasGroup>();
                    if (!fallbackCard) fallbackCard = order.gameObject.AddComponent<CanvasGroup>();
                    fallbackAlpha = fallbackCard.alpha;
                }
            }
            if (fallbackCard) fallbackCard.alpha = 0;
        }
        void Lock()
        {
            if (locked) return; locked = true; move = player.GetComponent<PlayerMove>(); control = move.isControllable; move.isControllable = false;
            cursor = Cursor.lockState; cursorVisible = Cursor.visible;
            foreach (var b in player.GetComponentsInChildren<MonoBehaviour>(true))
                if (b is CameraMove || b is PlayerInteraction || b is PlayerInteract || b is PlayerWeapon || b is PlayerMovement)
                { suspended[b] = b.enabled; b.enabled = false; }
        }
        IEnumerator Release()
        {
            yield return null;
            while (Keyboard.current != null && (Keyboard.current.fKey.isPressed || Keyboard.current.spaceKey.isPressed)) yield return null;
            Unlock();
        }
        void Unlock()
        {
            if (!locked) return;
            if (move) move.isControllable = control;
            foreach (var b in suspended) if (b.Key) b.Key.enabled = b.Value;
            suspended.Clear(); Cursor.lockState = cursor; Cursor.visible = cursorVisible; locked = false;
        }
        void OnDisable()
        {
            StopAllCoroutines(); StoryCutscene.Exit(this); Unlock();
            if (conversationCamera) conversationCamera.enabled = false;
            if (dialogueRoot) dialogueRoot.SetActive(false);
            if (prompt) prompt.text = "";
            if (objectiveCard) objectiveCard.SetActive(false);
            if (fallbackCard) fallbackCard.alpha = fallbackAlpha;
            if (hintCaptured && previous && previous.chapter.skipHint) previous.chapter.skipHint.enabled = originalHintEnabled;
            foreach (var enemy in openingEnemies ?? new CitizenCombat[0]) if (enemy && enemy.isActiveAndEnabled) enemy.EndFight();
        }
    }
}
