using System.Collections.Generic;
using UnityEngine;

namespace DeliveryService.Mok
{
    // 조리/배식의 감옥 전용 규칙. 도시의 PizzaMaker와 재료 조작은 그대로 사용한다.
    public sealed class PrisonPizzaService : MonoBehaviour
    {
        public PrisonKeysMission mission;
        public PizzaToppingData medicine;
        public GameObject platePrefab;
        public GameObject Meal { get; private set; }
        public bool Carrying => Meal && Inventory.HeldPizza == Meal;

        /// <summary>현재 피자 조리 단계에서 3D 위치 안내 UI(마름모)가 가리켜야 할 대상.</summary>
        public Transform CookTarget { get; private set; }
        /// <summary>현재 피자 조리 단계에서 3D 위치 안내 UI에 표시할 문구.</summary>
        public string CookMarkerLabel { get; private set; }
        /// <summary>현재 피자 조리 단계에서 좌상단 목표 카드에 표시할 문구.</summary>
        public string CookObjective { get; private set; }

        ToppingInventory Inventory => mission && mission.previous && mission.previous.prison && mission.previous.prison.player
            ? mission.previous.prison.player.GetComponent<ToppingInventory>()
            : null;

        // 주방 스테이션 캐시 (도우 -> 소스 -> 치즈 -> 페퍼로니 -> 수면제 -> 오븐 + 쓰레기통)
        readonly Transform[] supplyTransforms = new Transform[5];
        Transform trashCanTransform;
        bool kitchenCached;

        // 잘못 든 재료 / 순서 실수 / 폐기 감지 상태
        PizzaToppingData lastHeldItem;
        bool wasHoldingWrongItem;
        Pizza trackedMakerPizza;
        int trackedToppingCount;
        bool introSpokenForCook;

        static readonly string[] StepDisplayNames = { "도우", "소스", "치즈", "페퍼로니", "수면제" };

        void EnsureKitchenRefs()
        {
            if (kitchenCached || !mission) return;
            kitchenCached = true;

            var supplies = mission.cookingSupplies
                ? mission.cookingSupplies.GetComponentsInChildren<PrisonPizzaSupply>(true)
                : FindObjectsByType<PrisonPizzaSupply>(FindObjectsInactive.Include, FindObjectsSortMode.None);

            for (int i = 0; i < supplies.Length; i++)
            {
                var sup = supplies[i];
                if (!sup || !sup.ingredient) continue;
                int idx = ResolveStepIndex(sup.ingredient);
                if (idx >= 0 && idx < supplyTransforms.Length && !supplyTransforms[idx])
                {
                    supplyTransforms[idx] = sup.transform;
                }
            }

            Transform bin = mission.transform.Find("피자 재료 폐기통");
            if (!bin)
            {
                var tc = FindFirstObjectByType<TrashCan>(FindObjectsInactive.Include);
                if (tc) bin = tc.transform;
            }
            trashCanTransform = bin;
        }

        int ResolveStepIndex(PizzaToppingData item)
        {
            if (!item) return -1;
            if (medicine && (item == medicine || item.toppingName == medicine.toppingName)) return 4;
            if (mission && mission.ingredients != null)
            {
                for (int i = 0; i < mission.ingredients.Length && i < 4; i++)
                {
                    var req = mission.ingredients[i];
                    if (req && (item == req || item.toppingName == req.toppingName)) return i;
                }
            }
            if (item.toppingType == ToppingType.Dough || item.toppingName == "도우") return 0;
            if (item.toppingType == ToppingType.Sauce || item.toppingName == "소스") return 1;
            if (item.toppingType == ToppingType.Cheese || item.toppingName == "치즈") return 2;
            if (item.toppingName != null && (item.toppingName.Contains("페퍼로니") || item.toppingName.Contains("페페로니"))) return 3;
            if (item.toppingName != null && item.toppingName.Contains("수면제")) return 4;
            return -1;
        }

        string ExpectedToppingName(int stepIndex)
        {
            if (stepIndex == 4 && medicine && !string.IsNullOrEmpty(medicine.toppingName)) return medicine.toppingName;
            if (stepIndex >= 0 && stepIndex < 4 && mission && mission.ingredients != null && stepIndex < mission.ingredients.Length && mission.ingredients[stepIndex])
                return mission.ingredients[stepIndex].toppingName;
            return stepIndex >= 0 && stepIndex < StepDisplayNames.Length ? StepDisplayNames[stepIndex] : "";
        }

        bool PizzaHasStep(Pizza pizza, int stepIndex)
        {
            if (!pizza) return false;
            if (stepIndex == 0) return true; // Pizza 인스턴스가 제작대에 존재하면 도우는 이미 올라감
            if (stepIndex == 4) return Seasoned(pizza) || (medicine && pizza.currentToppings.Contains(medicine.toppingName));
            string targetName = ExpectedToppingName(stepIndex);
            return !string.IsNullOrEmpty(targetName) && pizza.currentToppings.Contains(targetName);
        }

        int FindNextMissingStep(Pizza activePizza)
        {
            if (!activePizza) return 0; // 1단계: 도우
            for (int i = 1; i <= 4; i++)
            {
                if (!PizzaHasStep(activePizza, i)) return i;
            }
            return 5; // 6단계: 오븐
        }

        void Update()
        {
            if (!mission) return;
            if (mission.State != PrisonKeysMission.Stage.Cook)
            {
                introSpokenForCook = false;
                lastHeldItem = null;
                wasHoldingWrongItem = false;
                trackedMakerPizza = null;
                trackedToppingCount = 0;
                CookTarget = null;
                CookMarkerLabel = null;
                CookObjective = null;
                return;
            }

            EnsureKitchenRefs();
            var inv = Inventory;
            if (!inv) return;

            if (!introSpokenForCook)
            {
                introSpokenForCook = true;
                lastHeldItem = inv.CurrentItem;
                wasHoldingWrongItem = false;
            }

            // 1) 재료를 다 올리기 전에는 피자를 들 수 없다. 들어 올리면 바로 조리대에 되돌리고 민기가 알려 준다.
            var held = inv.HeldPizza ? inv.HeldPizza.GetComponent<Pizza>() : null;
            if (held && !held.IsBaked)
            {
                var missing = new List<string>();
                for (int i = 1; i <= 4; i++)
                {
                    if (!PizzaHasStep(held, i)) missing.Add(ExpectedToppingName(i));
                }
                if (missing.Count > 0)
                {
                    mission.maker.Interact(inv);
                    mission.ShowDiversionLine(
                        $"민기: 피자 만드는 법도 이제 까먹은 거야? 아직 {string.Join(", ", missing)} 안 올렸잖아! 마저 올리고 구워.",
                        6.5f);
                }
            }

            // 2) 제작대 위 피자의 토핑 추가 순서 감시 + 수면제 처리
            Pizza makerPizza = mission.maker ? mission.maker.GetComponentInChildren<Pizza>() : null;
            if (makerPizza != trackedMakerPizza)
            {
                trackedMakerPizza = makerPizza;
                trackedToppingCount = makerPizza ? makerPizza.currentToppings.Count : 0;
            }

            bool scoldedOutOfOrderOnPlace = false;
            if (makerPizza)
            {
                if (makerPizza.currentToppings.Count > trackedToppingCount)
                {
                    string addedName = makerPizza.currentToppings[makerPizza.currentToppings.Count - 1];
                    int addedStep = ResolveStepByName(addedName);
                    trackedToppingCount = makerPizza.currentToppings.Count;

                    // 현재 추가된 재료보다 앞선 필수 단계가 비어 있으면 순서 실수 대사 출력
                    if (addedStep >= 2 && addedStep <= 4)
                    {
                        for (int prev = 1; prev < addedStep; prev++)
                        {
                            if (!PizzaHasStep(makerPizza, prev))
                            {
                                string missingFirst = ExpectedToppingName(prev);
                                mission.ShowDiversionLine(
                                    $"민기: 피자 만드는 법도 이제 까먹은 거야? 순서가 틀렸어! 빠진 '{missingFirst}'부터 마저 올려야지.",
                                    6.5f);
                                scoldedOutOfOrderOnPlace = true;
                                break;
                            }
                        }
                    }
                }
                else if (makerPizza.currentToppings.Count < trackedToppingCount)
                {
                    trackedToppingCount = makerPizza.currentToppings.Count;
                }
            }

            foreach (var pizza in mission.maker.GetComponentsInChildren<Pizza>())
            {
                if (!medicine || !pizza.currentToppings.Contains(medicine.toppingName)) continue;
                var dose = pizza.GetComponent<PrisonPizzaDose>();
                if (pizza.IsBaked && !dose)
                {
                    pizza.currentToppings.Remove(medicine.toppingName);
                    mission.ShowDiversionLine(mission.dialogue.medicineLate, 6f);
                    continue;
                }
                if (!dose)
                {
                    pizza.gameObject.AddComponent<PrisonPizzaDose>();
                    PrisonCookingAudio.Cue("pickup");
                    if (!scoldedOutOfOrderOnPlace)
                    {
                        int afterDoseNext = FindNextMissingStep(pizza);
                        if (afterDoseNext == 5)
                            mission.ShowDiversionLine("민기: 좋아, 수면제까지 딱 맞춰 넣었어! 이제 피자를 들어서 오븐에 구워.", 5.5f);
                        else
                            mission.ShowDiversionLine(mission.dialogue.medicineAdded, 5.5f);
                    }
                }
            }

            // 3) 현재 조리 단계 판정 및 목표·위치 안내 UI 갱신
            Pizza ovenPizza = mission.oven ? mission.oven.GetComponentInChildren<Pizza>() : null;
            held = inv.HeldPizza ? inv.HeldPizza.GetComponent<Pizza>() : null;
            makerPizza = mission.maker ? mission.maker.GetComponentInChildren<Pizza>() : null;
            Pizza activePizza = ovenPizza ? ovenPizza : (held ? held : makerPizza);

            int nextStep = ovenPizza ? 5 : FindNextMissingStep(activePizza);
            PizzaToppingData heldItem = inv.CurrentItem;
            int heldStep = ResolveStepIndex(heldItem);

            bool holdingWrong = heldItem != null && (ovenPizza != null || nextStep >= 5 || heldStep != nextStep);

            // 잘못된 재료를 집은 순간 민기 대사 출력
            if (heldItem != lastHeldItem)
            {
                if (holdingWrong)
                {
                    string wrongName = !string.IsNullOrEmpty(heldItem.toppingName) ? heldItem.toppingName : "그 재료";
                    if (nextStep == 0)
                    {
                        mission.ShowDiversionLine(
                            $"민기: 피자 만드는 법도 이제 까먹은 거야? {wrongName} 말고 도우부터 올려야지! 쓰레기통에 버려.",
                            6.5f);
                    }
                    else if (nextStep >= 1 && nextStep <= 4)
                    {
                        string expectedName = ExpectedToppingName(nextStep);
                        mission.ShowDiversionLine(
                            $"민기: 피자 만드는 법도 이제 까먹은 거야? {wrongName} 말고 '{expectedName}'부터 넣어야지! 쓰레기통에 버리고 다시 챙겨.",
                            6.5f);
                    }
                    else
                    {
                        mission.ShowDiversionLine(
                            "민기: 피자 만드는 법도 이제 까먹은 거야? 재료는 다 올렸어! 손에 든 건 쓰레기통에 버리고 오븐에 구워.",
                            6.5f);
                    }
                }
                else if (wasHoldingWrongItem && heldItem == null && trashCanTransform &&
                         Vector3.Distance(inv.transform.position, trashCanTransform.position) < 3.5f)
                {
                    if (nextStep <= 4)
                    {
                        string expectedName = ExpectedToppingName(nextStep);
                        mission.ShowDiversionLine($"민기: 잘 버렸어. 이제 '{expectedName}'부터 챙겨서 올려.", 4.5f);
                    }
                    else
                    {
                        mission.ShowDiversionLine("민기: 잘 버렸어. 이제 피자를 오븐에서 구우면 돼.", 4.5f);
                    }
                }

                lastHeldItem = heldItem;
            }
            wasHoldingWrongItem = holdingWrong;

            Transform workbench = mission.maker ? mission.maker.transform : mission.kitchen;
            Transform ovenTf = mission.oven ? mission.oven.transform : mission.kitchen;

            // 4) 단계별 목표 카드 문구 & 3D 마름모 위치 안내 대상 결정
            if (holdingWrong)
            {
                string wrongName = heldItem ? heldItem.toppingName : "잘못 든 재료";
                string nextLabel = nextStep <= 4 ? ExpectedToppingName(nextStep) : "오븐에 굽기";
                CookTarget = trashCanTransform ? trashCanTransform : mission.kitchen;
                CookMarkerLabel = "쓰레기통 · 잘못 든 재료 버리기";
                CookObjective = $"잘못 든 재료 버리기 · 쓰레기통에 '{wrongName}' 버리기 (다음: {nextLabel})";
                return;
            }

            if (ovenPizza)
            {
                CookTarget = ovenTf;
                if (ovenPizza.IsBaked)
                {
                    CookMarkerLabel = "6단계 · 오븐 (구운 피자 꺼내기)";
                    CookObjective = "페페로니 피자 (6/6) · 오븐에서 구운 피자 꺼내기";
                }
                else
                {
                    CookMarkerLabel = "6단계 · 오븐 (피자 굽는 중)";
                    CookObjective = "페페로니 피자 (6/6) · 오븐에서 피자가 다 구워지길 기다리기";
                }
                return;
            }

            if (nextStep <= 4)
            {
                int displayNum = nextStep + 1;
                string expectedName = ExpectedToppingName(nextStep);
                bool holdingExpected = heldItem != null && heldStep == nextStep;
                if (holdingExpected)
                {
                    CookTarget = workbench;
                    CookMarkerLabel = $"{displayNum}단계 · 피자 제작대 ({expectedName} 올리기)";
                    CookObjective = nextStep == 0
                        ? "페페로니 피자 (1/6) · 피자 제작대에 도우 올리기"
                        : $"페페로니 피자 ({displayNum}/6) · 피자 제작대에 '{expectedName}' 올리기";
                }
                else
                {
                    Transform supply = supplyTransforms[nextStep] ? supplyTransforms[nextStep] : mission.kitchen;
                    CookTarget = supply;
                    CookMarkerLabel = $"{displayNum}단계 · {expectedName} 집기";
                    CookObjective = $"페페로니 피자 ({displayNum}/6) · '{expectedName}' 집기 (순서: 도우→소스→치즈→페퍼로니→수면제→오븐)";
                }
                return;
            }

            // 6단계: 재료 모두 완료 -> 오븐으로 이동해 굽기
            if (held != null)
            {
                CookTarget = ovenTf;
                CookMarkerLabel = "6단계 · 오븐에 피자 넣기";
                CookObjective = "페페로니 피자 (6/6) · 오븐에 피자 넣고 굽기";
            }
            else
            {
                CookTarget = workbench;
                CookMarkerLabel = "6단계 · 제작대에서 피자 들기";
                CookObjective = "페페로니 피자 (6/6) · 제작대에서 완성된 피자를 들어 오븐에 넣기";
            }
        }

        int ResolveStepByName(string toppingName)
        {
            if (string.IsNullOrEmpty(toppingName)) return -1;
            if (medicine && toppingName == medicine.toppingName) return 4;
            if (mission && mission.ingredients != null)
            {
                for (int i = 0; i < mission.ingredients.Length && i < 4; i++)
                {
                    if (mission.ingredients[i] && mission.ingredients[i].toppingName == toppingName) return i;
                }
            }
            if (toppingName == "도우") return 0;
            if (toppingName == "소스") return 1;
            if (toppingName == "치즈") return 2;
            if (toppingName.Contains("페퍼로니") || toppingName.Contains("페페로니")) return 3;
            if (toppingName.Contains("수면제")) return 4;
            return -1;
        }

        public bool Seasoned(Pizza pizza) => pizza && pizza.GetComponent<PrisonPizzaDose>();

        public void Plate()
        {
            Meal = Inventory.HeldPizza;
            if (!Meal) return;
            if (!Meal.transform.Find("배식용 접시"))
            {
                var plate = Instantiate(platePrefab, Meal.transform);
                plate.name = "배식용 접시";
                plate.transform.localPosition = Vector3.zero;
                plate.transform.localRotation = Quaternion.identity;
                foreach (var c in plate.GetComponentsInChildren<Collider>()) Destroy(c);
                var renderers = plate.GetComponentsInChildren<Renderer>();
                var bounds = renderers[0].bounds;
                foreach (var r in renderers) bounds.Encapsulate(r.bounds);
                float diameter = Mathf.Max(bounds.size.x, bounds.size.z);
                plate.transform.localScale *= 1.05f / Mathf.Max(.001f, diameter);
                bounds = renderers[0].bounds;
                foreach (var r in renderers) bounds.Encapsulate(r.bounds);
                plate.transform.position += Meal.transform.position - new Vector3(bounds.center.x, bounds.max.y + .025f, bounds.center.z);
            }
            Inventory.GetComponent<CarriedItemVisual>().Refresh();
        }

        public Transform Tray => Inventory.HoldPoint;

        public void Finish()
        {
            if (Carrying) Inventory.RemovePizza();
            if (Meal) Destroy(Meal);
            Meal = null;
        }
    }

    public sealed class PrisonPizzaDose : MonoBehaviour { }
}
