#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DeliveryService.Mok.Saving
{
    // --save-validation 인수가 있는 격리된 개발 빌드에서만 검사 장면 준비/관찰을 한다.
    // 저장, 종료, 이어하기는 실제 게임 메뉴를 그대로 사용한다.
    public sealed class SaveStandaloneProbe : MonoBehaviour
    {
        string folder,last="";float poll;bool busy;int movementFrames,lookFrames;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            var arg=Environment.GetCommandLineArgs().FirstOrDefault(x=>x.StartsWith("--save-validation="));
            if(arg==null)return;
            var go=new GameObject("Save validation observer");DontDestroyOnLoad(go);
            go.AddComponent<SaveStandaloneProbe>().folder=arg.Substring("--save-validation=".Length);
            Application.runInBackground=true;Screen.SetResolution(1280,720,FullScreenMode.Windowed);
        }
        [Serializable] sealed class Snapshot
        {
            public string scene,mission,saveFolder,status;public bool loading,challenge,move,look,interaction,camera,dialog,hasOrder;
            public int heldPizzas;public string introStage;
            public bool canAct,mingiAgent,mingiOnMesh,mingiFollowing;public Vector3 mingiPosition;public int fPresses;
            public Vector3 position,cameraPosition,angles;public float scale,money,hour;public int day,movementFrames,lookFrames;
        }
        int fPresses;
        void Update()
        {
            if(UnityEngine.InputSystem.Keyboard.current!=null&&UnityEngine.InputSystem.Keyboard.current.fKey.wasPressedThisFrame)fPresses++;
            if(Input.GetAxisRaw("Vertical")!=0||Input.GetAxisRaw("Horizontal")!=0)movementFrames++;
            if(Input.GetAxisRaw("Mouse X")!=0||Input.GetAxisRaw("Mouse Y")!=0)lookFrames++;
            if(Time.unscaledTime<poll)return;poll=Time.unscaledTime+.25f;
            Directory.CreateDirectory(folder);
            var p=FindFirstObjectByType<PlayerCombat>();var clock=FindFirstObjectByType<DayNightCycle>();
            var s=new Snapshot{scene=SceneManager.GetActiveScene().name,mission=PrisonMissionSkip.Target,saveFolder=SaveStore.Folder,status=SaveSession.Instance?SaveSession.Instance.Status:"",loading=SaveSession.Loading,challenge=GameModeSession.IsChallenge,dialog=SaveDialog.Open,scale=Time.timeScale,money=MoneyManager.Instance?MoneyManager.Instance.currentMoney:0,day=clock?clock.currentDay:0,hour=clock?clock.currentTime:0,movementFrames=movementFrames,lookFrames=lookFrames};
            var orders=FindFirstObjectByType<OrderManager>();s.hasOrder=orders&&orders.HasActiveOrder;
            var inventory=FindFirstObjectByType<ToppingInventory>();s.heldPizzas=inventory?inventory.GetHeldPackagedPizzas().Count:0;
            var intro=FindFirstObjectByType<PrisonIntroduction>();s.introStage=intro?intro.State.ToString():"";
            s.canAct=p&&p.CanAct;s.fPresses=fPresses;
            if(intro){s.mingiPosition=intro.mingi.transform.position;s.mingiAgent=intro.mingi.agent.enabled;s.mingiOnMesh=intro.mingi.agent.isOnNavMesh;s.mingiFollowing=intro.mingi.Following;}
            if(p){s.position=p.transform.position;s.camera=p.View&&p.View.enabled;if(p.View){s.cameraPosition=p.View.transform.position;s.angles=p.View.transform.eulerAngles;}s.move=p.GetComponent<PlayerMove>().isControllable;s.look=p.GetComponentInChildren<CameraMove>(true).isControllable;s.interaction=p.GetComponent<PlayerInteraction>().enabled;}
            File.WriteAllText(Path.Combine(folder,"state.json"),JsonUtility.ToJson(s,true));
            var path=Path.Combine(folder,"command.txt");if(busy||!File.Exists(path))return;var command=File.ReadAllText(path).Trim();if(command==last||command.IndexOf('|')<1||command.EndsWith("|"))return;last=command;
            StartCoroutine(Command(command));
        }
        IEnumerator Command(string command)
        {
            busy=true;
            var action=command.Split('|')[1];
            if(action=="load-story")SaveSession.Instance.Load(false);
            if(action=="load-challenge")SaveSession.Instance.Load(true);
            if(action=="quit-yes"||action=="quit-no")
            {
                SaveSession.Instance.RequestExit(false);
                yield return null;
                var dialog=FindFirstObjectByType<SaveDialog>();
                if(action=="quit-yes")dialog.yes.onClick.Invoke();else dialog.no.onClick.Invoke();
            }
            if(action=="prepare-story")
            {
                GameModeSession.Select(false);yield return SceneManager.LoadSceneAsync("PrisonChapter");yield return null;yield return null;
                FindFirstObjectByType<PrisonIntroduction>().RestoreSaveCheckpoint(2);
            }
            if(action=="prepare-challenge")
            {
                GameModeSession.Select(true);yield return SceneManager.LoadSceneAsync("JJinCity");yield return null;yield return null;
                var day=FindFirstObjectByType<DayNightCycle>();day.currentDay=4;day.currentTime=11;day.isShopOpen=true;
                MoneyManager.Instance.currentMoney=88888;
                var orders=FindFirstObjectByType<OrderManager>();orders.OnShopOpened();var order=orders.PendingOrders.First();orders.TryAcceptOrder(order);
                FindFirstObjectByType<ToppingInventory>().AddPackagedDataStack(new System.Collections.Generic.List<PizzaData>{new PizzaData(order.toppings,true)});
            }
            if(action=="mutate-story") { FindFirstObjectByType<PrisonIntroduction>().DeveloperComplete();FindFirstObjectByType<PrisonChickenMission>().DeveloperComplete(); }
            if(action=="mutate-challenge") { MoneyManager.Instance.currentMoney=1234;FindFirstObjectByType<DayNightCycle>().currentDay=9; }
            if(action=="approach-story")
            {
                var intro=FindFirstObjectByType<PrisonIntroduction>();var p=intro.mission.player;
                var marker=new GameObject("Validation approach");marker.transform.position=intro.informant.position+intro.informant.forward*2;
                SaveStory.Place(marker.transform);Destroy(marker);
                var agent=intro.mingi.agent;if(agent.enabled&&agent.isOnNavMesh)agent.Warp(p.transform.position+p.transform.right);
                p.View.transform.LookAt(intro.informant.position+Vector3.up*1.4f);p.GetComponentInChildren<CameraMove>().SyncViewFromTransform();
            }
            if(action=="deliver")
            {
                var orders=FindFirstObjectByType<OrderManager>();orders.CurrentTargetDeliveryPoint.Interact(FindFirstObjectByType<ToppingInventory>());
            }
            if(action=="begin-meeting")Debug.Log("Validation BeginMeeting="+FindFirstObjectByType<PrisonIntroduction>().BeginMeeting());
            if(action.StartsWith("photo:")) { ScreenCapture.CaptureScreenshot(Path.Combine(folder,action.Substring(6)+".png"));yield return new WaitForEndOfFrame(); }
            busy=false;
        }
    }
}
#endif
