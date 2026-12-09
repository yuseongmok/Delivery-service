using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 오토바이 내구도 폐기 호환 컴포넌트.
/// - 기존 씬 참조·저장(SaveEconomy)·외부 UI/테스트 스크립트 호환성을 위해 공개 필드와 메서드는 유지하되,
///   실제 내구도 감소 및 저내구도 연기 이펙트 발동은 완전히 제거한다.
/// </summary>
public class MotorcycleDurability : MonoBehaviour
{
    [Header("Durability System (폐기됨 · 호환용 유지)")]
    public float maxDurability = 100f;
    public float currentDurability = 100f;
    public Image durabilityGaugeUI;

    [Header("Effects (폐기됨 · 호환용 유지)")]
    public GameObject collisionEffectPrefab;
    public GameObject smokeEffectObject;
    public float smokeWarningThreshold = 30f;

    private void Awake()
    {
        currentDurability = maxDurability;
        DisableSmokeAndGauge();
    }

    private void Start()
    {
        currentDurability = maxDurability;
        DisableSmokeAndGauge();
    }

    private void LateUpdate()
    {
        // 외부 저장 복원(SaveEconomy 등)이 연기 오브젝트나 내구도를 건드려도 항상 완충·연기 꺼짐 상태 유지
        currentDurability = maxDurability;
        if (smokeEffectObject != null && smokeEffectObject.activeSelf)
        {
            smokeEffectObject.SetActive(false);
        }
    }

    public void TakeDamage(float damage, Vector3 hitPoint)
    {
        // 내구도 감소 및 연기 이펙트 발동 제거
        currentDurability = maxDurability;
        DisableSmokeAndGauge();
    }

    public void RepairFull()
    {
        currentDurability = maxDurability;
        DisableSmokeAndGauge();
    }

    private void UpdateUI()
    {
        DisableSmokeAndGauge();
    }

    private void DisableSmokeAndGauge()
    {
        if (smokeEffectObject != null && smokeEffectObject.activeSelf)
        {
            smokeEffectObject.SetActive(false);
        }
        if (durabilityGaugeUI != null)
        {
            durabilityGaugeUI.fillAmount = 1f;
            durabilityGaugeUI.enabled = false;
            if (durabilityGaugeUI.gameObject.activeSelf)
            {
                durabilityGaugeUI.gameObject.SetActive(false);
            }
        }
    }
}