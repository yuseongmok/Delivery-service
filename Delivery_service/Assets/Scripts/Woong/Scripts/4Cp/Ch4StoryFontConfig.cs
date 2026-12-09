using UnityEngine;

namespace DeliveryService.Woong.Ch4
{
    /// <summary>
    /// 챕터 4 및 헬리콥터 씬 공용 폰트·ESC 설정 UI 프리팹 설정 에셋 (Resources/Ch4StoryFontConfig.asset).
    /// - juaFont: 카드 제목·배너용 BMJUA 주아체 (JJinCity StoryObjectiveCard / MissionMilestoneHUD 기준)
    /// - nanumGothicFont: 자막·본문·3D 마커용 NanumGothic-Regular (JJinCity 스토리 자막 기준)
    /// - settingsCanvasPrefab: Ch_4 및 Helicopter 씬에서 ESC 시 사용할 Woong/Scripts/UI/SettingsCanvas.prefab
    /// </summary>
    public sealed class Ch4StoryFontConfig : ScriptableObject
    {
        public Font juaFont;
        public Font nanumGothicFont;
        public GameObject settingsCanvasPrefab;
    }
}

