using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 오토바이 연료 폐기 호환 컴포넌트.
/// - 기존 씬 참조·저장(SaveEconomy)·외부 UI/주유소 스크립트 호환성을 위해 공개 필드와 메서드는 유지하되,
///   연료 소모와 연료 게이지 표시는 완전히 제거한다.
/// </summary>
public class MotorcycleFuel : MonoBehaviour
{
    [Header("Fuel System (폐기됨 · 호환용 유지)")]
    public float maxFuel = 100f;
    public float currentFuel = 100f;
    public float fuelConsumptionRate = 5f;
    public Image fuelGaugeUI;

    private void Awake()
    {
        currentFuel = maxFuel;
        HideFuelGauge();
    }

    private void Start()
    {
        currentFuel = maxFuel;
        HideFuelGauge();
    }

    private void LateUpdate()
    {
        currentFuel = maxFuel;
    }

    public void ConsumeFuel()
    {
        // 연료 소모 제거
        currentFuel = maxFuel;
        HideFuelGauge();
    }

    public void AddFuel(float amount)
    {
        currentFuel = maxFuel;
        HideFuelGauge();
    }

    public void UpdateUI()
    {
        currentFuel = maxFuel;
        HideFuelGauge();
    }

    private void HideFuelGauge()
    {
        if (fuelGaugeUI != null)
        {
            fuelGaugeUI.fillAmount = 1f;
            fuelGaugeUI.enabled = false;
            if (fuelGaugeUI.gameObject.activeSelf)
            {
                fuelGaugeUI.gameObject.SetActive(false);
            }
        }
    }
}