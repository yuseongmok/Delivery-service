#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DeliveryService.Mok.Saving.Editor
{
    [InitializeOnLoad] public static class SavePlayCheck
    {
        const string Key="Mok.SavePlayCheck";
        static int step;static double next,deadline;static SaveData challenge;static string report="";
        [Serializable] sealed class Backup {public string[] names;public int[] stock,pending;public string list,economy;public bool economyExists;}
        static SavePlayCheck(){EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Key,false)){step=0;report="";next=EditorApplication.timeSinceStartup+1;deadline=next+180;EditorApplication.update+=Tick;}};}
        public static void Run()
        {
            var lib=Resources.Load<PizzaIngredientLibrary>("MokPizzaArt/Ingredients");var names=lib.ingredients.Where(x=>x).Select(x=>x.toppingName).Distinct().ToArray();
            string economy=Path.Combine(Application.persistentDataPath,"economySave.json");
            var backup=new Backup{names=names,stock=names.Select(n=>PlayerPrefs.GetInt("Stock_"+n)).ToArray(),pending=names.Select(n=>PlayerPrefs.GetInt("Pending_"+n)).ToArray(),list=PlayerPrefs.GetString("PendingToppingList",""),economyExists=File.Exists(economy),economy=File.Exists(economy)?File.ReadAllText(economy):""};
            File.WriteAllText("Temp/SaveCheck-backup.json",JsonUtility.ToJson(backup));
            EditorSceneManager.OpenScene("Assets/Scenes/Lobby.unity");SessionState.SetBool(Key,true);EditorApplication.EnterPlaymode();
        }
        static T One<T>() where T:Object=>Object.FindFirstObjectByType<T>();
        static void Check(bool condition,string text){if(!condition)throw new Exception(text);report+="PASS "+text+"\n";File.WriteAllText("Logs/Save-play-check.txt",report);}
        static void LoadStory(string scene,int checkpoint,int substep=0)
        {
            var data=new SaveData{scene="Assets/Scenes/"+scene+".unity",chapterStep=checkpoint,substep=substep,checkpoint="test",savedUtc=DateTime.UtcNow.ToString("O")};
            SaveStore.Write(SaveStore.PathFor(false),data);SaveSession.Instance.Load(false);next=EditorApplication.timeSinceStartup+3;
        }
        static void Tick()
        {
            if(EditorApplication.timeSinceStartup<next)return;
            try{
                if(EditorApplication.timeSinceStartup>deadline)throw new TimeoutException("save test timeout "+step);
                if(SaveSession.Loading)return;
                switch(step){
                    case 0:SaveStore.TestFolder=Path.GetFullPath("Temp/SaveTestSlots");GameModeSession.Select(true);SceneManager.LoadScene("JJinCity");next=EditorApplication.timeSinceStartup+3;step++;break;
                    case 1:
                        var cycle=One<DayNightCycle>();Check(One<ChallengeRun>()!=null,"challenge initialized");cycle.currentDay=4;cycle.currentTime=12.5f;cycle.isShopOpen=true;
                        MoneyManager.Instance.currentMoney=78901;LoanAccount.Current.Borrow(10000,4,out _);DailyRent.Current.SettleDay(3);
                        One<OrderManager>().OnShopOpened();var order=One<OrderManager>().PendingOrders.First();One<OrderManager>().TryAcceptOrder(order);
                        One<ToppingInventory>().AddPackagedDataStack(new System.Collections.Generic.List<PizzaData>{new PizzaData(order.toppings,true)});
                        var menu=Object.FindFirstObjectByType<DeliveryService.Yun.Settings.GameSettingsPanel>(FindObjectsInactive.Include);menu.gameObject.SetActive(true);
                        Check(menu.GetComponentInChildren<SaveMenuActions>()!=null,"ESC save controls attached");
                        Check(SaveSession.Instance.SaveNow(),"challenge save: "+SaveSession.Instance.Status);
                        Check(SaveStore.TryRead(true,out challenge,out _),"challenge file reads");
                        MoneyManager.Instance.currentMoney=1;SaveSession.Instance.Load(true);step++;next=EditorApplication.timeSinceStartup+3;break;
                    case 2:
                        Check(SceneManager.GetActiveScene().name=="JJinCity"&&GameModeSession.IsChallenge,"challenge scene resumed");
                        Check(One<DayNightCycle>().currentDay==4,"day restored");Check(LoanAccount.Current.Principal==10000,"loan restored");Check(DailyRent.Current.LastSettledDay==3,"no duplicate rent");
                        Check(MoneyManager.Instance.currentMoney>70000,"balance restored");Check(One<OrderManager>().HasActiveOrder,"active delivery restored");Check(One<ToppingInventory>().HasPackagedPizzas(),"held pizza restored");
                        LoadStory("JJinCity",2,1);step++;break;
                    case 3:Check(!GameModeSession.IsChallenge&&BrokerMission.Current.Completed&&SpecialOrderMission.Current.Completed&&BackdoorMission.Active,"story prerequisites and active mission restored");LoadStory("PrisonChapter",3,1);step++;break;
                    case 4:Check(One<PrisonKeysMission>().State==PrisonKeysMission.Stage.Cook,"prison ingredients checkpoint restored");Check(One<PlayerMove>().isControllable,"prison movement restored");LoadStory("PrisonChapter",5,1);step++;break;
                    case 5:Check(One<PrisonCctvMission>().State==PrisonCctvMission.Stage.Infiltrate,"disguise/CCTV restored");LoadStory("PrisonChapter",6,1);step++;break;
                    case 6:Check(One<PrisonNightMission>().State==PrisonNightMission.Stage.Sneak&&One<PrisonNightMission>().StageIndex==1,"night checkpoint restored");LoadStory("PrisonChapter",7);step++;break;
                    case 7:Check(One<PrisonTransportEscape>().State==PrisonTransportEscape.Stage.Ready,"transport checkpoint restored");LoadStory("BankPrologue",1);step++;break;
                    case 8:Check(One<BankPrologue>().Current==BankPrologue.Phase.Robbery,"prologue combat checkpoint restored");LoadStory("BankPrologue",2);step++;break;
                    case 9:Check(One<BankPrologue>().Current==BankPrologue.Phase.Driving,"prologue driving checkpoint restored");
                        Check(One<BankPrologue>().filmCamera.enabled,"driving camera enabled");
                        LoadStory("PrisonChapter",4,2);step++;break;
                    case 10:
                        Check(One<PrisonOfficeSearch>().evidence.Discovered==2,"office evidence restored");
                        Check(One<PrisonKeysMission>().warden.gameObject.activeInHierarchy,"warden visible");
                        Check(One<PrisonKeysMission>().warden.GetComponent<PrisonPizzaEating>().Finished,"warden sleeping restored");
                        Time.timeScale=1;
                        SaveDialog.Show("종료 확인 검사","저장 후 종료하시겠습니까?","예","아니오",()=>report+="PASS yes callback\n",()=>report+="PASS no callback\n");
                        Check(SaveDialog.Open&&Time.timeScale==0,"exit confirmation pauses game");
                        One<SaveDialog>().cancel.onClick.Invoke();Check(!SaveDialog.Open&&Time.timeScale==1,"cancel resumes game");
                        SaveDialog.Show("확인","검사","예","아니오",()=>report+="PASS yes callback\n",null);One<SaveDialog>().yes.onClick.Invoke();
                        SaveDialog.Show("확인","검사","예","아니오",null,()=>report+="PASS no callback\n");One<SaveDialog>().no.onClick.Invoke();
                        var path=Path.Combine(SaveStore.Folder,"atomic-test.json");SaveStore.Write(path,challenge);SaveStore.Write(path,challenge);Check(File.Exists(path+".bak"),"atomic backup exists");File.WriteAllText(path,"broken");bool rejected=false;try{SaveStore.ReadFile(path);}catch{rejected=true;}Check(rejected,"corruption rejected");
                        challenge.ownedBikes[1]=true;challenge.equippedBike=1;foreach(var bike in challenge.bikes){bike.fuel=37;bike.durability=61;}
                        SaveStore.Write(SaveStore.PathFor(true),challenge);SaveSession.Instance.Load(true);step++;next=EditorApplication.timeSinceStartup+3;break;
                    case 11:
                        Check(SaveFields.Get<int>(One<BikeShopManager>(),"equippedBikeIndex")==1,"purchased bike restored");
                        Check(Mathf.Abs(One<MotorcycleFuel>().currentFuel-37)<1,"purchased bike fuel restored");
                        Check(Mathf.Abs(One<MotorcycleDurability>().currentDurability-61)<1,"purchased bike durability restored");
                        var panel=Object.FindFirstObjectByType<DeliveryService.Yun.Settings.GameSettingsPanel>(FindObjectsInactive.Include);panel.gameObject.SetActive(true);
                        next=EditorApplication.timeSinceStartup+1;step++;break;
                    case 12:
                        ScreenCapture.CaptureScreenshot(Path.GetFullPath("Logs/save-menu.png"));next=EditorApplication.timeSinceStartup+2;step++;break;
                    case 13:
                        SaveSession.Instance.RequestExit(false);next=EditorApplication.timeSinceStartup+1;step++;break;
                    case 14:
                        ScreenCapture.CaptureScreenshot(Path.GetFullPath("Logs/save-confirm.png"));next=EditorApplication.timeSinceStartup+2;step++;break;
                    case 15:
                        One<SaveDialog>().cancel.onClick.Invoke();
                        foreach(var panel2 in Object.FindObjectsByType<DeliveryService.Yun.Settings.GameSettingsPanel>(FindObjectsSortMode.None))panel2.gameObject.SetActive(false);
                        One<OrderManager>().ResetOrdersForNewDay();One<ChallengeRun>().RequestClose();One<ChallengeRun>().Confirm();
                        Check(One<ChallengeRun>().Settled,"day settled before save");Check(SaveSession.Instance.SaveNow(),"settled day saved");SaveSession.Instance.Load(true);step++;next=EditorApplication.timeSinceStartup+3;break;
                    case 16:
                        Check(One<ChallengeRun>().Settled&&Time.timeScale==0&&Cursor.visible,"settled summary restored with cursor");Finish(true);break;
                }
            }catch(Exception e){report+="FAIL "+e+"\n";Finish(false);}
        }
        static void Finish(bool success)
        {
            EditorApplication.update-=Tick;SessionState.SetBool(Key,false);File.WriteAllText("Logs/Save-play-check.txt",report);
            var b=JsonUtility.FromJson<Backup>(File.ReadAllText("Temp/SaveCheck-backup.json"));for(int i=0;i<b.names.Length;i++){PlayerPrefs.SetInt("Stock_"+b.names[i],b.stock[i]);PlayerPrefs.SetInt("Pending_"+b.names[i],b.pending[i]);}PlayerPrefs.SetString("PendingToppingList",b.list);PlayerPrefs.Save();
            string economy=Path.Combine(Application.persistentDataPath,"economySave.json");if(b.economyExists)File.WriteAllText(economy,b.economy);
            Debug.Log(report);EditorApplication.Exit(success?0:1);
        }
    }
}
#endif

