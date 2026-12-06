using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
namespace DeliveryService.Mok
{
    // 불량수 판정이면 달릴 때마다 가장 가까운 간수를 클로즈업해 꾸짖고 잠시 조작을 멈춘다.
    public sealed class PrisonRunScolding : MonoBehaviour
    {
        public PrisonIntroduction introduction;
        [TextArea] public string line = "간수: 누가 뛰래!!";
        [Min(.2f)] public float seconds = 2;
        public static string Line { get; private set; }
        bool busy;
        void Update()
        {
            var work = introduction ? introduction.firstWork : null;
            if (busy || !work || work.Grade != PrisonerGrade.Bad || Time.timeScale <= 0 || StoryCutscene.Active || Keyboard.current == null || !Keyboard.current.shiftKey.isPressed) return;
            var player = introduction.mission.player;
            if (!player || !player.CanAct) return;
            var v = player.GetComponent<CharacterController>().velocity; v.y = 0;
            if (v.magnitude < 1) return;
            PrisonGuard nearest = null; float best = float.MaxValue;
            foreach (var g in FindObjectsByType<PrisonGuard>(FindObjectsSortMode.None))
            {
                float d = (g.transform.position - player.transform.position).sqrMagnitude;
                if (d < best) { best = d; nearest = g; }
            }
            if (nearest) StartCoroutine(Scold(player, nearest));
        }
        IEnumerator Scold(PlayerCombat player, PrisonGuard guard)
        {
            busy = true;
            var move = player.GetComponent<PlayerMove>(); var look = player.GetComponentInChildren<CameraMove>(); var interaction = player.GetComponent<PlayerInteraction>(); var phone = player.GetComponentInChildren<PhoneController>(true);
            bool wasMove = move.isControllable, wasLook = look && look.isControllable, wasInteract = interaction && interaction.enabled, wasPhone = phone && phone.enabled;
            move.isControllable = false; if (look) look.isControllable = false; if (interaction) interaction.enabled = false; if (phone) phone.enabled = false;
            var film = introduction.filmCamera; var view = player.View;
            var anim = guard.GetComponentInChildren<Animator>(); var head = anim && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
            var face = head ? head.position : guard.transform.position + Vector3.up * 1.6f;
            var toPlayer = player.transform.position - guard.transform.position; toPlayer.y = 0;
            var front = toPlayer.sqrMagnitude > .01f ? toPlayer.normalized : guard.transform.forward;
            film.transform.position = face + front * 1.1f + Vector3.up * .05f; film.transform.LookAt(face);
            film.fieldOfView = 45; view.enabled = false; film.enabled = true;
            var ears = view.GetComponent<AudioListener>(); var filmEars = film.GetComponent<AudioListener>(); if (ears) ears.enabled = false; if (filmEars) filmEars.enabled = true;
            StoryCutscene.Enter(this); Line = line;
            var agent = guard.GetComponent<UnityEngine.AI.NavMeshAgent>(); bool wasStopped = agent && agent.enabled && agent.isOnNavMesh && agent.isStopped;
            if (agent && agent.enabled && agent.isOnNavMesh) agent.isStopped = true;
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                if (StoryCutscene.NextPressed() || StoryCutscene.SkipPressed()) break;
                // 간수가 카메라(플레이어 쪽)를 바라보며 꾸짖게 한다.
                var toCam = film.transform.position - guard.transform.position; toCam.y = 0;
                if (toCam.sqrMagnitude > .01f) guard.transform.rotation = Quaternion.Slerp(guard.transform.rotation, Quaternion.LookRotation(toCam), Time.deltaTime * 12);
                yield return null;
            }
            if (agent && agent.enabled && agent.isOnNavMesh) agent.isStopped = wasStopped;
            Line = null; StoryCutscene.Exit(this);
            film.enabled = false; view.enabled = true; if (filmEars) filmEars.enabled = false; if (ears) ears.enabled = true;
            move.isControllable = wasMove; if (look) look.isControllable = wasLook; if (interaction) interaction.enabled = wasInteract; if (phone) phone.enabled = wasPhone;
            busy = false;
        }
        void OnDisable() { if (busy) { StopAllCoroutines(); Line = null; StoryCutscene.Exit(this); busy = false; } }
    }
}
