using UnityEngine;
using DeliveryService.Yun;
using DeliveryService.Mok.NewCity;
using Siege = DeliveryService.Yun.ChapterThreeSiege.Phase;
using Captivity = DeliveryService.Mok.YamajakiCaptivityMission.Phase;
using Intro = DeliveryService.Mok.MissionManager.MissionState;

namespace DeliveryService.Mok
{
    // 발표용 치트의 "미션 스킵"을 챕터 3(NewHarborCity → JJinCity 무기상 → YamajakiChapter)에 연결한다.
    // 감옥(PrisonMissionSkip)처럼 지금 미션 하나만 완료하고 다음 미션은 평소대로 이어지게 한다.
    public static class ChapterThreeMissionSkip
    {
        public const string Nothing = "스킵할 미션 없음", Busy = "진행 중인 연출";

        // 챕터 3 장면이 아니면 null.
        public static string Target
        {
            get
            {
                var siege = Object.FindFirstObjectByType<ChapterThreeSiege>();
                if (siege && siege.State != Siege.Idle)
                    switch (siege.State)
                    {
                        case Siege.Shutter: return "매장 방어 · 셔터 내리기";
                        case Siege.Weapon: return "매장 방어 · 무기 꺼내기";
                        case Siege.Defending: return "매장 방어 · 버티기";
                        case Siege.RearEscape: return "뒷문 탈출";
                        case Siege.MingiWounded: return "뒷골목 · 민기 부축";
                        case Siege.RearEscapeComplete: return Nothing;
                        default: return Busy;
                    }
                var captivity = Object.FindFirstObjectByType<YamajakiCaptivityMission>();
                if (captivity && captivity.State != Captivity.Idle)
                    return captivity.State == Captivity.Stealth ? "묶인 손 · 셔터 스위치" : captivity.State == Captivity.Chase ? "추격 · 매장 뒷문" : Busy;
                var chapter = Object.FindFirstObjectByType<ChpaterYamajaki>();
                if (chapter)
                    switch (chapter.CurrentStage)
                    {
                        case ChpaterYamajaki.Stage.Deliver: return "피자 배달";
                        case ChpaterYamajaki.Stage.WaitMessage:
                        case ChpaterYamajaki.Stage.ReadMessage:
                        case ChpaterYamajaki.Stage.GoToFinal: return "마지막 주문";
                        default: return Busy;
                    }
                foreach (var arms in Object.FindObjectsByType<ChapterThreeArmsMission>(FindObjectsSortMode.None))
                    if (!arms.handoffOnly && arms.Available)
                        return arms.State == ChapterThreeArmsMission.Stage.Complete || arms.State == ChapterThreeArmsMission.Stage.GatlingComplete ? Nothing : "무기상 의뢰";
                var intro = Object.FindFirstObjectByType<MissionManager>();
                if (intro && intro.isActiveAndEnabled && !GameModeSession.IsChallenge)
                    switch (intro.State)
                    {
                        case Intro.DeliverPizza: return "실장에게 피자 배달";
                        case Intro.ReturnToMingi: return "민기와 대화";
                        case Intro.GoToDestination: return "서안골목으로 이동";
                        case Intro.Completed: return Nothing;
                        default: return Busy;
                    }
                return null;
            }
        }

        public static bool Complete()
        {
            var target = Target;
            if (target == null || target == Nothing || target == Busy) return false;
            var siege = Object.FindFirstObjectByType<ChapterThreeSiege>();
            if (siege && siege.State != Siege.Idle) return siege.DeveloperComplete();
            var captivity = Object.FindFirstObjectByType<YamajakiCaptivityMission>();
            if (captivity && captivity.State != Captivity.Idle) return captivity.DeveloperComplete();
            var chapter = Object.FindFirstObjectByType<ChpaterYamajaki>();
            if (chapter) return chapter.DeveloperComplete();
            foreach (var arms in Object.FindObjectsByType<ChapterThreeArmsMission>(FindObjectsSortMode.None))
                if (!arms.handoffOnly && arms.Available) return arms.DeveloperComplete();
            var intro = Object.FindFirstObjectByType<MissionManager>();
            if (!intro) return false;
            bool toTunnel = intro.State == Intro.GoToDestination;
            if (!intro.DeveloperComplete()) return false;
            // 골목 이동은 터널을 지나 다음 도시로 넘어가는 것까지 처리한다.
            var tunnel = toTunnel ? Object.FindFirstObjectByType<HarborTunnelTravel>() : null;
            if (tunnel) tunnel.DeveloperTravel();
            return true;
        }
    }
}
