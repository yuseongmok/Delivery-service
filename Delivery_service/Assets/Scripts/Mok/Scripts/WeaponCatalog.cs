using UnityEngine;
namespace DeliveryService.Mok {
// Gatling은 상점에서 팔지 않는 챕터3 무기상 보상이다(PlayerWeapon.Purchase는 0~3번만 판매).
public enum WeaponKind { None=-1, Bat, Tuna, Brick, Pistol, Gatling, M107, M249, M2_50cal }
public static class WeaponCatalog {
 public static readonly string[] Names={"야구방망이","냉동참치","벽돌","권총","게틀링건","M107 저격총","M249","M2_50cal"};
 public static readonly int[] Prices={8000,12000,2000,25000,0,0,0,0};
 public static readonly int[] Damage={45,40,35,55,30,160,32,65};
 public static readonly float[] Reach={3.3f,3.3f,1.8f,45f,45f,160f,85f,110f};
 public static readonly float[] Cooldown={.85f,1.5f,.85f,.35f,.09f,1.15f,.10f,.13f};
 public static readonly string[] Description={"좌클릭 가로 휘두르기 · 우클릭 강공격","긴 사거리 · 넓은 휘두르기 · 느린 속도","짧은 내리치기 · 우클릭 투척 · 다시 회수 가능","원거리 사격 · 우클릭 조준 · 탄약 별도 구매","원거리 연사 · 좌클릭 유지","장거리 정밀 사격 · 우클릭 조준","지원 사격 · 좌클릭 유지","매장 고정 중기관총"};
 public static bool UsesHeavySecondary(WeaponKind kind)=>kind==WeaponKind.Bat;
 public static bool IsFirearm(WeaponKind kind)=>kind==WeaponKind.Pistol||kind==WeaponKind.Gatling||kind==WeaponKind.M107||kind==WeaponKind.M249||kind==WeaponKind.M2_50cal;
 public static bool IsAutomatic(WeaponKind kind)=>kind==WeaponKind.Gatling||kind==WeaponKind.M249||kind==WeaponKind.M2_50cal;
 // 게틀링건은 Yun의 YunGatlingModel 프리팹을 그대로 쓴다(Resources 폴더에 있어야 다른 씬에서도 불러올 수 있다).
 public static GameObject Model(WeaponKind kind) => kind==WeaponKind.Gatling
  ? (Resources.Load<GameObject>("YunGatlingModel")??Resources.Load<GameObject>("MokWeapons/"+kind))
  : Resources.Load<GameObject>("MokWeapons/"+kind);
}
}
