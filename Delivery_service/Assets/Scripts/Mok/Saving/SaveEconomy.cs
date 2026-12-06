using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using DeliveryService.Mok.Stocks;
using DeliveryService.Mok.ShopUI;
using Object = UnityEngine.Object;

namespace DeliveryService.Mok.Saving
{
    public static class SaveEconomy
    {
        static T One<T>() where T : Object => Object.FindFirstObjectByType<T>();
        static T[] All<T>() where T : Object => Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        static PizzaToppingData[] Ingredients => Resources.Load<PizzaIngredientLibrary>("MokPizzaArt/Ingredients").ingredients;
        public static void Capture(SaveData data)
        {
            SaveFields.Capture(data, MoneyManager.Instance, "currentMoney", "dailyIncome", "dailyTotalExpense", "expensePizza", "expenseFuel");
            SaveFields.Capture(data, DailyRent.Current, "LastSettledDay");
            SaveFields.Capture(data, LoanAccount.Current, "Principal", "LastSettledDay");
            SaveFields.Capture(data, One<ShopDayLedger>(), "Day", "Income", "Expense", "Ingredients", "Fuel", "Loss", "Interest", "Rent");
            SaveFields.Capture(data, One<DayNightCycle>(), "currentDay", "currentTime", "isShopOpen");
            SaveFields.Capture(data, One<ChallengeRun>(), "settled", "closing", "wasOpen", "Bankrupt");
            SaveFields.Capture(data, ShopReputation.Instance, "Rating", "LastNotice", "Revision", "Reviews");
            SaveFields.Capture(data, One<StockMarket>(), "Companies", "Articles", "stories", "trends", "day", "newsRound", "tick", "marketTrend", "newsTimer", "RealizedProfit", "LastClue", "Revision");
            SaveFields.Capture(data, One<OrderManager>(), "pendingOrders", "activeOrder", "currentTargetDeliveryID", "generatedToday", "nextOrderNumber", "orderNumberDay", "prevShopOpenState", "deliveryDeadlineMinutes", "deliveryClockMinutes", "refillAt", "RecommendedDeliveryMinutes", "DeliveryRouteMeters", "lessonIssued");
            data.pendingStock = PlayerPrefs.GetString("PendingToppingList", "");
            foreach (string name in Ingredients.Where(x => x).Select(x => x.toppingName).Concat(data.pendingStock.Split(',')).Where(x => !string.IsNullOrEmpty(x)).Distinct())
                data.stock.Add(new SavedStock { name = name, count = PlayerPrefs.GetInt("Stock_" + name), pending = PlayerPrefs.GetInt("Pending_" + name) });
            var inventory = One<ToppingInventory>();
            if (inventory) { data.heldBoxes = new List<PizzaData>(inventory.GetHeldPackagedPizzas()); data.heldIngredient = inventory.CurrentItem ? inventory.CurrentItem.toppingName : ""; }
            var shop = One<BikeShopManager>();
            if (shop) { data.ownedBikes = shop.bikeList.Select(b => b.isUnlocked).ToArray(); data.equippedBike = SaveFields.Get<int>(shop, "equippedBikeIndex"); }
            foreach (var bike in All<MotorcycleController>().Where(x => x.gameObject.activeInHierarchy))
            {
                var cargo = bike.GetComponent<BikePizzaStorage>();
                data.bikes.Add(new SavedBike { path = SaveFields.Path(bike.transform), position = bike.transform.position, rotation = bike.transform.rotation,
                    fuel = bike.GetComponent<MotorcycleFuel>()?.currentFuel ?? 100, durability = bike.durabilitySystem ? bike.durabilitySystem.currentDurability : 100,
                    boxes = cargo ? new List<PizzaData>(SaveFields.Get<List<PizzaData>>(cargo, "storedPizzas")) : new List<PizzaData>() });
            }
            foreach (var zone in All<PizzaPickUpZone>()) data.pizzas.Add(new SavedPizza { kind = "boxes", owner = SaveFields.Path(zone.transform), boxes = new List<PizzaData>(SaveFields.Get<List<PizzaData>>(zone, "packagedDataList")) });
            foreach (var maker in All<PizzaMaker>()) RecordPizza(data, maker, "maker", SaveFields.Get<Pizza>(maker, "currentPizza"));
            foreach (var oven in All<Oven>()) RecordPizza(data, oven, "oven", SaveFields.Get<Pizza>(oven, "currentPizza"));
            foreach (var box in All<PizzaBoxStation>()) RecordPizza(data, box, "box", box.ContainedPizza);
            if (inventory && inventory.HeldPizza) RecordPizza(data, inventory, "hand", inventory.HeldPizza.GetComponent<Pizza>());
        }
        static void RecordPizza(SaveData data, Component owner, string kind, Pizza pizza)
        {
            if (!pizza) return;
            var saved = new SavedPizza { owner = SaveFields.Path(owner.transform), kind = kind, data = pizza.ToData(), position = pizza.transform.localPosition, rotation = pizza.transform.localRotation, scale = pizza.transform.localScale };
            if (owner is Oven oven) { saved.bakingTimer = SaveFields.Get<float>(oven, "bakingTimer"); saved.baking = SaveFields.Get<bool>(oven, "isBaking"); saved.finished = SaveFields.Get<bool>(oven, "isFinished"); }
            data.pizzas.Add(saved);
        }
        public static void RestoreStock(SaveData data)
        {
            NewGameStockReset.ResetForNewGame();
            foreach (var stock in data.stock) { PlayerPrefs.SetInt("Stock_" + stock.name, stock.count); PlayerPrefs.SetInt("Pending_" + stock.name, stock.pending); }
            PlayerPrefs.SetString("PendingToppingList", data.pendingStock ?? ""); PlayerPrefs.Save();
        }
        public static System.Collections.IEnumerator Restore(SaveData data)
        {
            // 새 씬의 Awake/Start 초기화가 끝난 후 복원한다.
            _ = DailyRent.Current; _ = LoanAccount.Current; _ = ShopReputation.Instance;
            SaveFields.Restore(data); RestoreStock(data);
            var shop = One<BikeShopManager>();
            if (shop && data.ownedBikes != null)
            {
                for (int i = 0; i < Mathf.Min(shop.bikeList.Length, data.ownedBikes.Length); i++) shop.bikeList[i].isUnlocked = data.ownedBikes[i];
                shop.RestoreSavedBike(data.equippedBike);
            }
            // 교체된 차량의 Start가 연료를 초기화한 뒤 저장값을 적용한다.
            yield return null;
            foreach (var saved in data.bikes)
            {
                var bike = SaveFields.Find<MotorcycleController>(saved.path) ?? One<MotorcycleController>(); if (!bike) continue;
                var marker = new GameObject("Saved bike position"); marker.transform.SetPositionAndRotation(saved.position, saved.rotation); bike.RespawnBike(marker.transform); Object.Destroy(marker);
                var fuel = bike.GetComponent<MotorcycleFuel>(); if (fuel) { fuel.currentFuel = saved.fuel; fuel.UpdateUI(); }
                var durability = bike.durabilitySystem;
                if (durability) { durability.currentDurability = saved.durability; SaveFields.Call(durability,"UpdateUI"); if(durability.smokeEffectObject)durability.smokeEffectObject.SetActive(saved.durability<=durability.smokeWarningThreshold); }
                var cargo = bike.GetComponent<BikePizzaStorage>(); if (cargo) SaveFields.Set(cargo, "storedPizzas", new List<PizzaData>(saved.boxes));
            }
            var inventory = One<ToppingInventory>();
            if (inventory) { inventory.ClearPackagedPizzas(); inventory.RemoveItem(); inventory.AddPackagedDataStack(new List<PizzaData>(data.heldBoxes)); var ingredient = Ingredients.FirstOrDefault(x => x && x.toppingName == data.heldIngredient); if (ingredient) inventory.AddItem(ingredient); }
            foreach (var saved in data.pizzas)
            {
                if (saved.kind == "boxes") { var zone = SaveFields.Find<PizzaPickUpZone>(saved.owner); if (zone) foreach (var box in saved.boxes) zone.AddPackagedPizzaData(new PizzaData(box)); continue; }
                var dough = Ingredients.First(x => x && x.toppingType == ToppingType.Dough);
                var pizza = Object.Instantiate(dough.toppingPrefab).GetComponent<Pizza>();
                pizza.currentToppings = new List<string>(saved.data.toppings); pizza.SetBaked(saved.data.isBaked); pizza.SetPlaced(saved.kind == "maker"); pizza.SetHeld(saved.kind != "maker");
                var visuals = pizza.GetComponent<PizzaStageVisual>();
                if (visuals) foreach (var ingredient in Ingredients.Where(x => x && saved.data.toppings.Contains(x.toppingName) && x.toppingType != ToppingType.Dough)) visuals.AddLayer(ingredient.toppingType, saved.data.isBaked);
                Transform parent = null;
                if (saved.kind == "hand" && inventory) { inventory.AddPizza(pizza.gameObject); parent = inventory.HoldPoint; }
                if (saved.kind == "maker") { var maker = SaveFields.Find<PizzaMaker>(saved.owner); SaveFields.Set(maker, "currentPizza", pizza); parent = SaveFields.Get<Transform>(maker, "doughPlacePoint"); }
                if (saved.kind == "oven") { var oven = SaveFields.Find<Oven>(saved.owner); SaveFields.Set(oven, "currentPizza", pizza); SaveFields.Set(oven, "bakingTimer", saved.bakingTimer); SaveFields.Set(oven, "isBaking", saved.baking); SaveFields.Set(oven, "isFinished", saved.finished); parent = SaveFields.Get<Transform>(oven, "ovenPlacePoint"); }
                if (saved.kind == "box") { var box = SaveFields.Find<PizzaBoxStation>(saved.owner); box.RestorePizza(pizza); parent = pizza.transform.parent; }
                pizza.transform.SetParent(parent, false); pizza.transform.localPosition = saved.position; pizza.transform.localRotation = saved.rotation; pizza.transform.localScale = saved.scale;
            }
            var orders = One<OrderManager>(); if (orders) SaveFields.Call(orders, "Changed");
            var money = MoneyManager.Instance;
            if (money)
            {
                SaveFields.Call(money, "SaveMoney");
                SaveFields.Get<Action<int>>(money, "OnMoneyChanged")?.Invoke(money.currentMoney);
            }
            var challenge = One<ChallengeRun>(); if (challenge && challenge.Settled) SaveFields.Call(challenge, "ShowSummary");
        }
    }
}
