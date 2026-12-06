using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

namespace DeliveryService.Mok.Saving
{
    public static class SaveStory
    {
        static T One<T>() where T : Object => Object.FindFirstObjectByType<T>();
        public static void Capture(SaveData d)
        {
            d.restorePosition = true;
            if (d.challenge) { d.checkpoint = "도전모드 · 현재 영업 상태"; return; }
            var bank = One<BankPrologue>();
            if (bank) { d.chapterStep = bank.Current == BankPrologue.Phase.Driving || bank.Current == BankPrologue.Phase.CityReveal ? 2 : bank.Current == BankPrologue.Phase.Opening ? 0 : 1; d.restorePosition = false; d.checkpoint = d.chapterStep == 2 ? "프롤로그 · 차량 탈출 시작" : d.chapterStep == 1 ? "프롤로그 · 금고 털기 시작" : "프롤로그 도입"; return; }
            var prison = One<PrisonMission>();
            if (prison)
            {
                string target = PrisonMissionSkip.Target; d.checkpoint = target;
                if (prison.introduction.firstWork) d.prisonGrade = (int)prison.introduction.firstWork.Grade;
                d.chapterStep = target switch { "정보거래" => 0, "갓 튀긴 치킨" => 1, "강탈" => 2, "소매치기와 배식" => 3, "간수장실 조사" => 4, "CCTV 무력화" => 5, "야간 잠입" => 6, "호송차량 탈출" => 7, _ => 8 };
                d.restorePosition = false;
                if (d.chapterStep == 0) { var intro = prison.introduction; d.substep = intro.State == PrisonIntroduction.Stage.Yard || intro.State == PrisonIntroduction.Stage.Conversation ? 2 : intro.State == PrisonIntroduction.Stage.Work ? 1 : 0; d.restorePosition = intro.State == PrisonIntroduction.Stage.Yard; }
                if (d.chapterStep == 1) { var m = One<PrisonChickenMission>(); d.substep = m.State >= PrisonChickenMission.Stage.Carry ? 1 : 0; }
                if (d.chapterStep == 2) { var m = One<PrisonMedicineMission>(); d.restorePosition = m.State == PrisonMedicineMission.Stage.Search; }
                if (d.chapterStep == 3) { var m = One<PrisonKeysMission>(); d.substep = m.Gathered >= 4 ? 1 : 0; }
                if (d.chapterStep == 4) { var evidence = One<PrisonOfficeSearch>().evidence; d.substep = evidence.Authorized ? 4 : evidence.Discovered; d.restorePosition = !evidence.Busy; }
                if (d.chapterStep == 5) { var m = One<PrisonCctvMission>(); d.substep = m.State == PrisonCctvMission.Stage.Change ? 0 : 1; }
                if (d.chapterStep == 6) d.substep = One<PrisonNightMission>().StageIndex;
                d.checkpoint += " · 체크포인트"; return;
            }
            if (StoryTutorial.Active) { d.chapterStep = -1; d.checkpoint = "첫 배달 · 현재 준비 상태"; return; }
            d.chapterStep = BrokerMission.Current && BrokerMission.Current.Completed ? 1 : 0;
            if (SpecialOrderMission.Current && SpecialOrderMission.Current.Completed) d.chapterStep = 2;
            if (BackdoorMission.Current && BackdoorMission.Current.Completed) d.chapterStep = 3;
            if (MechanicMission.Current && MechanicMission.Current.Completed) d.chapterStep = 4;
            if (VenueFinale.Current && VenueFinale.Current.State == VenueFinale.Phase.Aftermath) d.chapterStep = 5;
            bool running = BrokerMission.Active;
            d.substep = running ? 1 : 0;
            d.checkpoint = new[] { "실장 구출", "특별 주문", "도시의 뒷문", "빚진 정비사", "마지막 배달", "매장 습격" }[d.chapterStep] + (running ? " · 미션 시작 지점" : " · 자유 이동");
            d.restorePosition = !running;
        }
        public static IEnumerator Restore(SaveData d)
        {
            if (d.challenge) yield break;
            var bank = One<BankPrologue>(); if (bank) { bank.RestoreSaveCheckpoint(d.chapterStep); yield break; }
            var prison = One<PrisonMission>();
            if (prison)
            {
                if (prison.introduction.firstWork) prison.introduction.firstWork.Grade = (PrisonerGrade)d.prisonGrade;
                if (d.chapterStep == 0) { prison.introduction.RestoreSaveCheckpoint(d.substep); yield break; }
                prison.introduction.DeveloperComplete();
                var chicken = One<PrisonChickenMission>();
                if (d.chapterStep == 1) { chicken.RestoreSaveCheckpoint(d.substep); yield break; } chicken.DeveloperComplete();
                var medicine = One<PrisonMedicineMission>();
                if (d.chapterStep == 2) { medicine.BeginSearch(); Place(medicine.checkpoint); yield break; } medicine.RestoreCompletedSave();
                var keys = One<PrisonKeysMission>();
                if (d.chapterStep == 3) { keys.RestoreSaveCheckpoint(d.substep); yield break; }
                keys.DeveloperComplete();
                float deadline = Time.realtimeSinceStartup + 15;
                while (keys.State != PrisonKeysMission.Stage.Complete) { if (Time.realtimeSinceStartup > deadline) throw new System.TimeoutException("간수장실 복원 시간이 초과되었습니다."); yield return null; }
                var office = One<PrisonOfficeSearch>();
                if (d.chapterStep == 4) {
                    keys.warden.gameObject.SetActive(true);
                    if(d.substep >= 4) office.evidence.DeveloperComplete();
                    else { SaveFields.Set(office.evidence, "Discovered", Mathf.Clamp(d.substep,0,3)); keys.warden.GetComponent<PrisonPizzaEating>().RestoreSleeping(); }
                    Place(keys.officeDoor); yield break;
                }
                office.evidence.DeveloperComplete(); office.Collect(PrisonOfficePoint.Kind.Uniforms);
                var cctv = One<PrisonCctvMission>();
                if (d.chapterStep == 5) { cctv.RestoreSaveCheckpoint(d.substep); yield break; } cctv.DeveloperComplete();
                var night = One<PrisonNightMission>();
                if (d.chapterStep == 6) { night.RestoreSaveCheckpoint(d.substep); yield break; } night.DeveloperComplete();
                Place(night.vehiclePoint);
                if (d.chapterStep >= 8) One<PrisonTransportEscape>().DeveloperComplete();
                yield break;
            }
            if (d.chapterStep < 0) yield break;
            if (d.chapterStep > 0) BrokerMission.Current?.DeveloperComplete();
            if (d.chapterStep > 1) SpecialOrderMission.Current?.DeveloperComplete();
            if (d.chapterStep > 2) BackdoorMission.Current?.DeveloperComplete();
            if (d.chapterStep > 3) MechanicMission.Current?.DeveloperComplete();
            if (d.substep == 0) yield break;
            switch (d.chapterStep)
            {
                case 0: BrokerMission.Current?.Begin(); Place(BrokerMission.Current.day.spawnPoint); break;
                case 1: SpecialOrderMission.Current?.Begin(); Place(BrokerMission.Current.day.spawnPoint); break;
                case 2: BackdoorMission.Current?.Begin(); Place(BrokerMission.Current.day.spawnPoint); break;
                case 3: MechanicMission.Current?.Begin(); Place(BrokerMission.Current.day.spawnPoint); break;
                case 4: VenueFinale.Current?.Begin(); break;
                case 5: VenueFinale.Current.RestoreAftermathSave(); break;
            }
        }
        public static void Place(Transform point)
        {
            if (!point) return;
            var p = One<PlayerCombat>(); if (!p) return;
            var cc = p.GetComponent<CharacterController>(); if (cc) cc.enabled = false;
            p.transform.SetPositionAndRotation(point.position + Vector3.up * 1.1f, point.rotation); if (cc) cc.enabled = true;
        }
        public static void RestorePosition(SaveData d)
        {
            if (!d.restorePosition) return;
            var p = One<PlayerCombat>(); if (!p) return;
            var cc = p.GetComponent<CharacterController>(); if (cc) cc.enabled = false;
            p.transform.SetPositionAndRotation(d.position, d.rotation); if (cc) cc.enabled = true;
            if (p.View) p.View.transform.localRotation = d.viewRotation;
            var look = p.GetComponentInChildren<CameraMove>(true); if (look) look.SyncViewFromTransform();
        }
        public static void RestoreCompanion()
        {
            var p = One<PlayerCombat>();
            var friend = One<PrisonCompanion>();
            var intro = One<PrisonIntroduction>();
            if (!p || !friend || !friend.Following || (intro && intro.Cinematic)) return;
            if (NavMesh.SamplePosition(p.transform.position + p.transform.right * 1.5f, out var hit, 3, NavMesh.AllAreas))
            {
                friend.agent.enabled = false;
                friend.transform.position = hit.position;
                friend.agent.enabled = true;
                friend.agent.Warp(hit.position);
                friend.ResumeFollowing();
            }
        }
    }
}
