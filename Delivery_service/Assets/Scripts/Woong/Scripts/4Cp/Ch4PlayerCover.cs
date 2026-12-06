using UnityEngine;

namespace DeliveryService.Woong.Ch4
{
    /// <summary>
    /// [사용 안 함 / 삭제됨] 구버전 플레이어 은엄폐 컴포넌트 호환용 빈 스텁.
    /// 플레이어 은엄폐 기능은 제거되었으며, Z 키는 Ch4PlayerMotor의 달리기 슬라이드로 대체되었다.
    /// (씬/프리팹에 직렬화 참조가 남아 있더라도 Missing Script 오류가 나지 않도록 클래스만 유지한다.)
    /// </summary>
    public sealed class Ch4PlayerCover : MonoBehaviour
    {
        public bool IsInCover => false;
        public bool IsPeeking => false;
        public bool IsSidePeeking => false;
        public bool AtLeftCorner => false;
        public bool AtRightCorner => false;
        public bool HasNearbyCover => false;
        public float CoverBlend => 0f;
        public float PeekBlend => 0f;
        public Vector3 CoverNormal => Vector3.forward;

        public void SetEnabledForGameplay(bool enabledState) { }
        public void ForceExitCover() { }
        public Vector3 GetCameraLocalOffset() => Vector3.zero;
        public float GetHeightDrop() => 0f;
    }
}
