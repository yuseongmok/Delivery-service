using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using DeliveryService.Yun.Settings;
namespace DeliveryService.Mok {
// 로비 전용 연출과 메뉴. 게임 시간이나 주문 시스템을 실행하지 않는다.
public sealed class LobbyController : MonoBehaviour {
    public string gameScene="Assets/Scenes/JJinCity.unity";
    public Button startButton,settingsButton,quitButton,backButton;
    public GameObject settingsPanel;
    public CanvasGroup menu,fade;
    public CanvasGroup modeMenu;
    public GameObject modeBackdrop;
    public Button storyButton,modeSettingsButton,modeBackButton;
    public Text status,bgmValue,sfxValue,screenValue;
    public Slider bgm,sfx;
    public Button screenButton;
    public GameAudioSettings audioSettings;
    public Camera lobbyCamera;
    public Light[] warmLights;
    float[] brightness; bool loading; Vector3 initialCamera;
    public bool IsLoading=>loading;
    void Awake(){
        Time.timeScale=1;Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
        initialCamera=lobbyCamera.transform.position;fade.alpha=1;fade.blocksRaycasts=false;
        settingsPanel.SetActive(false);audioSettings.Load();
        bgm.SetValueWithoutNotify(audioSettings.BgmVolume);sfx.SetValueWithoutNotify(audioSettings.SfxVolume);
        bgm.onValueChanged.AddListener(v=>{audioSettings.SetBgmVolume(v);UpdateValues();});
        sfx.onValueChanged.AddListener(v=>{audioSettings.SetSfxVolume(v);UpdateValues();});
        startButton.onClick.AddListener(OpenModes);settingsButton.onClick.AddListener(OpenSettings);quitButton.onClick.AddListener(Quit);
        if(modeMenu){modeMenu.gameObject.SetActive(false);modeBackdrop.SetActive(false);storyButton.onClick.AddListener(StartGame);modeSettingsButton.onClick.AddListener(OpenSettings);modeBackButton.onClick.AddListener(CloseModes);}
        if(modeMenu){
            var challenge=modeMenu.transform.Find("Challenge mode")?.GetComponent<Button>();
            if(challenge){challenge.interactable=true;challenge.onClick.AddListener(StartChallenge);
                var feedback=challenge.GetComponent<LobbyMenuFeedback>();if(feedback)feedback.enabled=true;
                var label=challenge.transform.Find("Action")?.GetComponent<Text>();if(label){label.text="경영 시작";label.color=new Color(.62f,.29f,.08f);}}
        }
        backButton.onClick.AddListener(CloseSettings);screenButton.onClick.AddListener(ToggleScreen);
        brightness=new float[warmLights.Length];for(int i=0;i<warmLights.Length;i++)brightness[i]=warmLights[i]?warmLights[i].intensity:0;
        UpdateValues();StartCoroutine(Reveal());
    }
    IEnumerator Reveal(){for(float t=0;t<1;t+=Time.unscaledDeltaTime){fade.alpha=1-t;yield return null;}fade.alpha=0;}
    void Update(){
        for(int i=0;i<warmLights.Length;i++)if(warmLights[i])warmLights[i].intensity=brightness[i]*(1+.025f*Mathf.Sin(Time.unscaledTime*1.6f+i));
        if(!Saving.SaveDialog.Open&&!loading&&Input.GetKeyDown(KeyCode.Escape)){if(settingsPanel.activeSelf)CloseSettings();else if(modeMenu&&modeMenu.gameObject.activeSelf)CloseModes();}
        // 마우스로 쓰다가 선택이 비어 있으면 방향키·Tab으로 현재 화면의 첫 버튼부터 다시 고른다.
        if(!loading&&EventSystem.current&&EventSystem.current.currentSelectedGameObject==null&&(Input.GetKeyDown(KeyCode.UpArrow)||Input.GetKeyDown(KeyCode.DownArrow)||Input.GetKeyDown(KeyCode.LeftArrow)||Input.GetKeyDown(KeyCode.RightArrow)||Input.GetKeyDown(KeyCode.Tab)))
            EventSystem.current.SetSelectedGameObject(settingsPanel.activeSelf?bgm.gameObject:modeMenu&&modeMenu.gameObject.activeSelf?storyButton.gameObject:startButton.gameObject);
    }
    // 키보드(Enter·Esc)로 연 화면만 기본 버튼을 선택해 둔다. 마우스 클릭으로 열었으면 선택을 비워
    // 마우스가 올라간 버튼만 강조되게 한다(이전에는 클릭한 버튼이 강조된 채 남았다).
    static void SelectForKeyboard(GameObject target){var events=EventSystem.current;if(!events)return;bool mouse=Input.GetMouseButton(0)||Input.GetMouseButtonUp(0)||Input.GetMouseButtonDown(0);events.SetSelectedGameObject(mouse?null:target);}
    public void OpenModes(){if(loading)return;if(!modeMenu){StartGame();return;}menu.gameObject.SetActive(false);modeBackdrop.SetActive(true);modeMenu.gameObject.SetActive(true);SelectForKeyboard(storyButton.gameObject);}
    public void CloseModes(){if(loading||settingsPanel.activeSelf)return;modeMenu.gameObject.SetActive(false);modeBackdrop.SetActive(false);menu.gameObject.SetActive(true);SelectForKeyboard(startButton.gameObject);}
    public void OpenSettings(){if(loading)return;settingsPanel.SetActive(true);menu.interactable=false;menu.blocksRaycasts=false;if(modeMenu){modeMenu.interactable=false;modeMenu.blocksRaycasts=false;}SelectForKeyboard(bgm.gameObject);}
    public void CloseSettings(){audioSettings.Save();settingsPanel.SetActive(false);menu.interactable=true;menu.blocksRaycasts=true;if(modeMenu){modeMenu.interactable=true;modeMenu.blocksRaycasts=true;}SelectForKeyboard(modeMenu&&modeMenu.gameObject.activeSelf?modeSettingsButton.gameObject:settingsButton.gameObject);}
    void UpdateValues(){bgmValue.text=Mathf.RoundToInt(bgm.value*100)+"%";sfxValue.text=Mathf.RoundToInt(sfx.value*100)+"%";screenValue.text=Screen.fullScreen?"전체 화면":"창 모드";}
    void ToggleScreen(){Screen.fullScreen=!Screen.fullScreen;StartCoroutine(ScreenLabel());}
    IEnumerator ScreenLabel(){yield return null;yield return null;UpdateValues();}
    public void StartChallenge(){Saving.SaveSession.Instance.ChooseMode(true,()=>BeginMode(true));}
    public void StartGame(){Saving.SaveSession.Instance.ChooseMode(false,()=>BeginMode(false));}
    void BeginMode(bool challenge){if(loading)return;string destination=challenge?"Assets/Scenes/JJinCity.unity":gameScene;if(!Application.CanStreamedLevelBeLoaded(destination)){status.text="게임 씬을 불러올 수 없습니다.";return;}GameModeSession.Select(challenge);loading=true;StartCoroutine(EnterGame(destination));}
    IEnumerator EnterGame(string destination){
        audioSettings.Save();menu.interactable=false;menu.blocksRaycasts=false;if(modeMenu){modeMenu.interactable=false;modeMenu.blocksRaycasts=false;}fade.blocksRaycasts=true;status.text="배달 준비 중…";
        for(float t=0;t<1.2f;t+=Time.unscaledDeltaTime){float f=Mathf.SmoothStep(0,1,t/1.2f);lobbyCamera.transform.position=initialCamera+lobbyCamera.transform.forward*(f*.8f);menu.alpha=1-f;fade.alpha=f;yield return null;}
        fade.alpha=1;Time.timeScale=1;
        // 로비로 돌아온 뒤 다시 시작해도 첫날의 자금과 재고로 시작한다.
        if(MoneyManager.Instance!=null)Destroy(MoneyManager.Instance.gameObject);
        NewGameStockReset.ResetForNewGame();yield return null;
        var op=SceneManager.LoadSceneAsync(destination,LoadSceneMode.Single);while(!op.isDone)yield return null;
    }
    public void Quit(){audioSettings.Save();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying=false;
#else
        Application.Quit();
#endif
    }
}
}
