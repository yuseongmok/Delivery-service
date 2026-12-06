#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace DeliveryService.Mok.Saving.Editor
{
    public static class SaveSetup
    {
        static Font font;
        static Sprite rounded;
        static readonly Color Ink = new Color32(25,43,66,255), Paper = new Color32(242,246,249,255), Teal = new Color32(21,143,164,255);
        public static void Build()
        {
            try
            {
                CreatePrefabs();
                EditorApplication.Exit(0);
            }catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
        }
        public static void CreatePrefabs()
        {
                font=AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/BMJUA_ttf.ttf");
                rounded=AssetDatabase.LoadAllAssetsAtPath("Assets/Scripts/Yun/ShopUI/Prefabs/ShopPcRounded.asset").OfType<Sprite>().First();
                Directory.CreateDirectory("Assets/Resources/MokSaving");
                var root=new GameObject("Save confirmation",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster),typeof(SaveDialog));
                root.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;root.GetComponent<Canvas>().sortingOrder=32000;
                var scaler=root.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1920,1080);scaler.matchWidthOrHeight=.5f;
                var shade=Rect(root.transform,"Shade",Vector2.zero,Vector2.zero);shade.anchorMin=Vector2.zero;shade.anchorMax=Vector2.one;shade.gameObject.AddComponent<Image>().color=new Color(.025f,.055f,.08f,.72f);
                var card=Rect(root.transform,"Save card",Vector2.zero,new Vector2(800,440));Panel(card,Paper);
                var shadow=card.gameObject.AddComponent<Shadow>();shadow.effectColor=new Color(0,0,0,.35f);shadow.effectDistance=new Vector2(0,-6);
                var header=Rect(card,"Header",new Vector2(0,163),new Vector2(800,114));Panel(header,Ink);
                var view=root.GetComponent<SaveDialog>();
                view.heading=Label(card,"Title",new Vector2(0,163),new Vector2(740,66),32);view.heading.color=Color.white;
                view.body=Label(card,"Details",new Vector2(0,25),new Vector2(710,145),26);
                view.yes=Button(card,"Yes",new Vector2(-170,-105),new Vector2(300,66),out view.yesText);
                view.no=Button(card,"No",new Vector2(170,-105),new Vector2(300,66),out view.noText);
                Secondary(view.no,view.noText);
                view.cancel=Button(card,"Cancel",new Vector2(0,-180),new Vector2(300,45),out var cancel);cancel.text="돌아가기 · ESC";
                view.cancel.image.color=Paper;cancel.color=Ink;cancel.fontSize=22;
                PrefabUtility.SaveAsPrefabAsset(root,"Assets/Resources/MokSaving/SaveDialog.prefab");UnityEngine.Object.DestroyImmediate(root);
                var dock=Rect(null,"Save and continue",Vector2.zero,new Vector2(756,100));dock.anchorMin=dock.anchorMax=new Vector2(.5f,0);dock.anchoredPosition=new Vector2(0,55);
                var actions=dock.gameObject.AddComponent<SaveMenuActions>();
                actions.save=Button(dock,"Save",new Vector2(-195,20),new Vector2(366,50),out var saveText);saveText.text="게임 저장";
                actions.load=Button(dock,"Load",new Vector2(195,20),new Vector2(366,50),out var loadText);loadText.text="저장한 게임 불러오기";
                Secondary(actions.load,loadText);
                actions.status=Label(dock,"Status",new Vector2(0,-27),new Vector2(740,35),22);
                actions.status.color=Ink;
                PrefabUtility.SaveAsPrefabAsset(dock.gameObject,"Assets/Resources/MokSaving/SaveMenuActions.prefab");UnityEngine.Object.DestroyImmediate(dock.gameObject);
                AssetDatabase.SaveAssets();Debug.Log("SAVE_SETUP_PASSED");
        }
        static RectTransform Rect(Transform parent,string name,Vector2 position,Vector2 size)
        {
            var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();if(parent)r.SetParent(parent,false);r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);r.anchoredPosition=position;r.sizeDelta=size;return r;
        }
        static Text Label(Transform parent,string name,Vector2 position,Vector2 size,int fontSize)
        {
            var text=Rect(parent,name,position,size).gameObject.AddComponent<Text>();text.font=font;text.fontSize=fontSize;text.color=Ink;text.alignment=TextAnchor.MiddleCenter;text.raycastTarget=false;return text;
        }
        static Button Button(Transform parent,string name,Vector2 position,Vector2 size,out Text text)
        {
            var r=Rect(parent,name,position,size);Panel(r,Teal);var button=r.gameObject.AddComponent<Button>();
            var colors=button.colors;colors.highlightedColor=new Color(.88f,1,1);colors.pressedColor=new Color(.68f,.85f,.9f);colors.selectedColor=colors.highlightedColor;button.colors=colors;
            text=Label(r,"Label",Vector2.zero,size-Vector2.right*16,26);text.color=Color.white;return button;
        }
        static void Panel(RectTransform rect,Color color){var image=rect.gameObject.AddComponent<Image>();image.sprite=rounded;image.type=Image.Type.Sliced;image.color=color;}
        static void Secondary(Button button,Text text){button.image.color=Color.white;text.color=Ink;var border=button.gameObject.AddComponent<UnityEngine.UI.Outline>();border.effectColor=new Color32(200,212,222,255);border.effectDistance=new Vector2(1,-1);}
    }
}
#endif
