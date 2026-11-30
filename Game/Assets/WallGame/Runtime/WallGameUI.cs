using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace WallGame
{
    public partial class WallGameUI : MonoBehaviour
    {
        RectTransform board, modal, surface, dialog;
        Run game, forecast;
        Font pixel, bold;
        readonly Color cream = C("FFF0CC"), muted = C("C4D2BD"), gold = C("F8C66F"), ink = C("233933");
        readonly Color panelColor = C("2E3C40"), dark = C("1C302F"), blue = C("326CA3");

        void Awake()
        {
            pixel = Resources.Load<Font>("WallGame/Galmuri11");
            bold = Resources.Load<Font>("WallGame/Galmuri11-Bold");
            if (!pixel) pixel = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (!bold) bold = pixel;
            var canvasObject = new GameObject("BoardCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1440, 900);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            if (!EventSystem.current)
            {
                var events = new GameObject("BoardInput", typeof(EventSystem), typeof(InputSystemUIInputModule));
                events.transform.SetParent(transform, false);
            }
            surface = Rect(canvas.transform, "Table", 0, 0, 1440, 900);
            surface.anchorMin = surface.anchorMax = surface.pivot = new Vector2(.5f,.5f);
            surface.anchoredPosition = Vector2.zero;
            board = Rect(surface, "Board", 0, 0, 1440, 900);
            modal = Rect(surface, "Modal", 0, 0, 1440, 900);
            game = new Run();
            Refresh();
        }

        void Update()
        {
            if (modal.gameObject.activeSelf && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame && !game.Won && !game.Lost)
                ClosePanel();
        }
        static Color C(string hex) => ColorUtility.TryParseHtmlString(hex.StartsWith("#") ? hex : "#" + hex, out var color) ? color : Color.white;
        static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        {
            var r = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0,1);
            r.anchoredPosition = new Vector2(x,-y);
            r.sizeDelta = new Vector2(w,h);
            return r;
        }
        RectTransform Box(Transform parent,string name,float x,float y,float w,float h,Color color)
        {
            var r=Rect(parent,name,x,y,w,h);
            var bg=r.gameObject.AddComponent<Image>(); bg.color=color; bg.raycastTarget=false;
            return r;
        }
        Text Label(Transform parent,string text,float x,float y,float w,float h,int size,Color color,TextAnchor align=TextAnchor.MiddleLeft)
        {
            var r=Rect(parent,"Label",x,y,w,h);
            var t=r.gameObject.AddComponent<Text>(); t.font=pixel; t.text=text; t.fontSize=size; t.color=color;
            t.alignment=align; t.raycastTarget=false; t.horizontalOverflow=HorizontalWrapMode.Wrap; t.verticalOverflow=VerticalWrapMode.Truncate;
            return t;
        }
        Button Btn(Transform parent,string name,string text,float x,float y,float w,float h,Color background,Action click,int size=18)
        {
            var r=Box(parent,name,x,y,w,h,background);
            var img=r.GetComponent<Image>(); img.raycastTarget=true;
            var b=r.gameObject.AddComponent<Button>(); b.targetGraphic=img;
            var colors=b.colors; colors.highlightedColor=new Color(1.12f,1.12f,1.12f,1); colors.pressedColor=new Color(.78f,.84f,.84f,1); colors.disabledColor=new Color(.54f,.54f,.54f,.8f); b.colors=colors;
            if (!string.IsNullOrEmpty(text)) Label(r,text,2,0,w-4,h,size,cream,TextAnchor.MiddleCenter).font=bold;
            b.onClick.AddListener(()=>click()); return b;
        }
        RawImage Art(Transform parent,string key,float x,float y,float w,float h)
        {
            var r=Rect(parent,"Art_"+key.Replace('/','_'),x,y,w,h);
            var img=r.gameObject.AddComponent<RawImage>(); var texture=Resources.Load<Texture2D>("WallGame/"+key);
            img.texture=texture; img.raycastTarget=false;
            if (texture != null) texture.filterMode=FilterMode.Point;
            return img;
        }
        static void Clear(Transform parent)
        {
            for(int i=parent.childCount-1;i>=0;i--) {var child=parent.GetChild(i).gameObject; child.SetActive(false); Destroy(child);}
        }
        void Refresh()
        {
            forecast=game.Forecast();
            Clear(board); DrawBoard();
            if (!modal.gameObject.activeSelf || modal.childCount==0) ClosePanel();
        }
        void ClosePanel()
        {
            Clear(modal); modal.gameObject.SetActive(false); dialog=null;
        }
        void Sheet(string title,int width,int height,bool close=true)
        {
            CancelBoardFlip();
            Clear(modal); modal.gameObject.SetActive(true);
            var veil=Box(modal,"Backdrop",0,0,1440,900,new Color(.025f,.095f,.09f,.84f));
            veil.GetComponent<Image>().raycastTarget=true;
            int x=(1440-width)/2, y=(900-height)/2;
            Box(modal,"Shadow",x+3,y+9,width,height,C("102326"));
            var frame=Box(modal,"Frame",x,y,width,height,C("D8C6A1"));
            dialog=Box(frame,"Panel",3,3,width-6,height-6,panelColor);
            Label(dialog,title,24,10,width-120,47,29,cream).font=bold;
            Box(dialog,"Rule",24,61,width-54,2,C("718076"));
            if(close) Btn(dialog,"Close","닫기",width-93,15,62,32,dark,ClosePanel,15);
        }
        void ApplyChange(Func<bool> action,Action reopen)
        {
            bool ok=action(); string reason=ok ? "" : game.Error; Refresh(); reopen();
            if(!ok && !string.IsNullOrEmpty(reason)) Notice(reason);
        }
        void Notice(string message)
        {
            var r=Box(modal,"Notice",260,837,920,43,C("623A3B"));
            Label(r,message,10,0,900,43,17,cream,TextAnchor.MiddleCenter);
        }
        void Advance()
        {
            var turn=game.Turn;
            if(!game.EndTurn()){Sheet("배치 확인",550,240); Label(dialog,game.Error,24,76,490,85,20,gold); Btn(dialog,"Return","배치로 돌아가기",24,167,490,43,blue,ClosePanel); return;}
            Refresh();
            bool over=game.Won || game.Lost;
            Sheet(game.Won?"첫 막 승리":game.Lost?"방벽 붕괴":turn+"턴 결산",660,430,!over);
            string heading=game.Won?"초대형 좀비를 처치하고 방벽을 지켰습니다.":game.Lost?"방벽이 무너졌습니다.":game.Turn+"턴 배치 준비";
            Label(dialog,heading,26,75,602,45,23,gold).font=bold;
            Label(dialog,game.Report,26,126,602,148,18,cream);
            Label(dialog,$"노동자 {game.Workers}명   군인 {game.Soldiers}명\n통조림 {game.Food}   무기 {game.Ammo}   지도력 {game.Leadership}",26,273,600,68,18,muted);
            if(over) Btn(dialog,"NewRun","새 판 시작",26,355,600,46,blue,Restart);
            else Btn(dialog,"Continue","다음 턴 배치",26,355,600,46,blue,ClosePanel);
        }
        void Restart(){game=new Run(); ResetBoardNavigation(); ClosePanel(); Refresh();}
        void OpenRestart()
        {
            Sheet("새 판",490,230);
            Label(dialog,"현재 판을 끝내고 1턴부터 다시 시작할까요?",24,77,430,62,20,cream);
            Btn(dialog,"KeepPlaying","계속 플레이",24,151,202,46,dark,ClosePanel);
            Btn(dialog,"ConfirmRestart","새 판 시작",240,151,215,46,blue,Restart);
        }
    }
}
