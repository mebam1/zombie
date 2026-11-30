using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace WallGame
{
    public partial class WallGameUI
    {
        const int ThreatsPerPage = 5;
        int businessPage, threatPage;
        readonly HashSet<int> revealedEpisodes = new HashSet<int>();
        readonly Dictionary<int,int> encounterPositions = new Dictionary<int,int>();
        readonly Dictionary<string,int> stackPages = new Dictionary<string,int>();
        Coroutine boardFlip;
        Action restoreFlip;

        void ResetBoardNavigation()
        {
            CancelBoardFlip();
            businessPage = threatPage = 0;
            revealedEpisodes.Clear(); encounterPositions.Clear(); stackPages.Clear();
        }
        void CancelBoardFlip()
        {
            if (boardFlip != null) StopCoroutine(boardFlip);
            boardFlip = null;
            restoreFlip?.Invoke();
            restoreFlip = null;
        }

        TableInk Print(Transform parent, string name, float x, float y, float w, float h, Color colour)
        {
            var graphic = Rect(parent,name,x,y,w,h).gameObject.AddComponent<TableInk>();
            graphic.color=colour; graphic.raycastTarget=false;
            return graphic;
        }
        static void CentrePivot(RectTransform t)
        {
            t.anchoredPosition += new Vector2(t.sizeDelta.x*.5f,-t.sizeDelta.y*.5f);
            t.pivot=new Vector2(.5f,.5f);
        }
        Text BoardText(Transform parent, string value, float x, float y, float w, float h, int size,
            Color colour, bool heavy=false, TextAnchor alignment=TextAnchor.MiddleLeft)
        {
            var text=Label(parent,value,x,y,w,h,size,colour,alignment);
            text.font=heavy ? bold : pixel;
            text.resizeTextForBestFit=true; text.resizeTextMinSize=Mathf.Max(8,size-5); text.resizeTextMaxSize=size;
            text.horizontalOverflow=HorizontalWrapMode.Wrap; text.verticalOverflow=VerticalWrapMode.Truncate;
            return text;
        }

        void DrawBoard()
        {
            CancelBoardFlip();
            revealedEpisodes.RemoveWhere(id => !game.Episodes.Exists(e=>e.Id==id));
            var table=Art(board,"felt",0,0,1440,900);
            table.name="Felt";
            var next=string.IsNullOrEmpty(forecast.Error) ? forecast : game;
            Print(board,"FrontLines",300,121,1114,340,Color.white).Lanes(game.Wall,next.Wall);
            for(int d=3;d>0;d--)
            {
                var tag=Box(board,"Range"+d,312+(3-d)*20,259+(3-d)*51,54,21,C("234D40"));
                CentrePivot(tag); tag.localEulerAngles=new Vector3(0,0,9);
                BoardText(tag,"거리 "+d,2,0,50,20,13,C("D4DFCB"),false,TextAnchor.MiddleCenter);
            }
            DrawLedger(next);
            DrawEncounters(next);
            DrawBusinesses(next);
            DrawEventGroup(game.Episodes.Where(e=>e.Location==EpisodeLocation.Wall).ToList(),"Wall",345,324,111,107,-3);
            DrawEventGroup(game.Episodes.Where(e=>e.Location==EpisodeLocation.People).ToList(),"People",145,189,108,101,4);
        }

        string Amount(int value,int next)
        {
            int diff=next-value;
            if(diff==0) return value.ToString();
            return value + "<color=#" + (diff>0 ? "99E7BB>(+" : "FFAD90>(") + diff + ")</color>";
        }
        void DrawLedger(Run next)
        {
            var logo=Rect(board,"Wordmark",24,43,246,57);
            CentrePivot(logo); logo.localEulerAngles=new Vector3(0,0,2);
            Box(logo,"StampEdge",2,7,37,40,C("EAB078"));
            var stamp=Box(logo,"Stamp",4,6,34,36,C("A24B40"));
            Print(stamp,"Brickmark",2,4,31,24,C("FFE0A3")).Mark();
            BoardText(logo,"벽 지키기",51,5,194,53,40,C("772F2E"),true);
            BoardText(logo,"벽 지키기",49,0,194,53,40,cream,true);
            Box(board,"LedgerShadow",24,124,246,418,C("101F26"));
            var edge=Box(board,"LedgerEdge",24,117,246,417,C("1B282D"));
            var ledger=Box(edge,"Ledger",3,3,240,410,C("3B4853"));
            Box(ledger,"TopEdge",4,2,232,2,C("657476"));
            var turn=Box(ledger,"TurnReadout",10,12,220,59,C("222F39"));
            BoardText(turn,"턴",12,0,67,58,18,muted);
            BoardText(turn,game.Turn.ToString(),87,1,119,56,34,gold,true,TextAnchor.MiddleRight);
            PeopleReadout(ledger,10,"노동자",Amount(game.FreeWorkers,next.FreeWorkers)+"/"+Amount(game.Workers,next.Workers),C("2C70AE"));
            PeopleReadout(ledger,124,"군인",Amount(game.FreeSoldiers,next.FreeSoldiers)+"/"+Amount(game.Soldiers,next.Soldiers),C("A45A2A"));
            var resources=Box(ledger,"Stores",10,164,220,100,C("202E36"));
            LedgerRow(resources,0,"통조림",Amount(game.Food,next.Food),C("8DE4AF"),"Food");
            Box(resources,"Divider",12,49,196,1,C("4D5D60"));
            LedgerRow(resources,50,"무기",Amount(game.Ammo,next.Ammo),C("FFAB69"),"Ammo");
            LedgerRow(ledger,268,"지도력",Amount(game.Leadership,next.Leadership),gold,"Leadership",10);
            LedgerButton(ledger,"Policies","정책 보기",10,316,220,37,C("3278B6"),cream,OpenPolicies);
            LedgerButton(ledger,"Expansion",game.ExpansionRemaining>0 ? "증축 중 · "+game.ExpansionRemaining+"턴" : "사업판 증축",10,360,220,34,C("496458"),cream,OpenExpansion);
            LedgerButton(board,"EndTurn","턴 넘기기   ▶",24,768,246,64,C("F5B448"),C("352C26"),Advance,25);
            var restart=Btn(board,"Restart","새 판 시작",52,843,190,33,C("183D36"),OpenRestart,14);
            restart.targetGraphic.color=new Color(.09f,.22f,.19f,.8f);
        }
        void PeopleReadout(Transform ledger,float x,string title,string number,Color bg)
        {
            var panel=Box(ledger,title,x,81,106,72,bg);
            Box(panel,"TopEdge",2,2,102,2,new Color(1,1,1,.20f));
            BoardText(panel,title,7,3,92,24,16,cream,true);
            BoardText(panel,number,7,28,93,38,number.Contains("<") ? 20 : 27,cream,true);
        }
        void LedgerRow(Transform parent,float y,string title,string number,Color swatch,string key,float x=0)
        {
            var pip=Box(parent,key+"Pip",x+11,y+19,10,10,swatch);
            CentrePivot(pip); pip.localEulerAngles=new Vector3(0,0,45);
            BoardText(parent,title,x+28,y+1,76,47,18,cream);
            BoardText(parent,number,x+98,y+1,111,47,23,cream,true,TextAnchor.MiddleRight).name=key+"Value";
        }
        void LedgerButton(Transform parent,string key,string title,float x,float y,float w,float h,Color face,Color colour,Action action,int size=16)
        {
            Box(parent,key+"Shadow",x,y+4,w,h,C("192C2B"));
            var b=Btn(parent,key,"",x,y,w,h,face,action);
            Box(b.transform,"Highlight",2,2,w-4,2,new Color(1,1,1,.22f));
            BoardText(b.transform,title,8,0,w-16,h,size,colour,true,TextAnchor.MiddleLeft);
        }

        void DrawBusinesses(Run next)
        {
            int pages=Mathf.Max(1,Mathf.CeilToInt(game.Slots.Count/10f));
            businessPage=Mathf.Clamp(businessPage,0,pages-1);
            BoardText(board,"사업 카드",301,445,100,33,19,cream,true);
            int active=game.Slots.Count(s=>s.Kind.HasValue && !s.Ghost);
            BoardText(board,active+" / "+game.Slots.Count+"칸 가동 가능",400,447,245,30,14,muted);
            if(pages>1) PageControls("사업",businessPage,pages,1204,444,n=>{businessPage=n;Refresh();});
            float[] bend={33,10,0,10,33};
            for (int relative=0;relative<10;relative++)
            {
                int id=businessPage*10+relative;
                if(id>=game.Slots.Count) break;
                int col=relative%5;
                float x=352+col*212, y=473+relative/5*166+bend[col], angle=(2-col)*3.5f;
                var here=game.Episodes.Where(e=>e.Location==EpisodeLocation.Slot && e.SourceId==id).ToList();
                if(DrawEventGroup(here,"Slot"+id,x,y,166,159,angle))continue;
                DrawSlot(id,next,x,y,angle);
            }
        }
        void PageControls(string kind,int index,int pages,float x,float y,Action<int> go)
        {
            Btn(board,kind+"Previous","‹",x,y,35,26,C("294A40"),()=>go((index+pages-1)%pages),18);
            BoardText(board,(index+1)+" / "+pages,x+37,y,88,26,14,cream,false,TextAnchor.MiddleCenter);
            Btn(board,kind+"Next","›",x+128,y,35,26,C("294A40"),()=>go((index+1)%pages),18);
        }

        class Encounter
        {
            public int Id, Distance;
            public Threat Unit;
            public List<Episode> Events=new List<Episode>();
        }
        void DrawEncounters(Run next)
        {
            var contacts=game.Threats.Where(t=>!t.Horizon)
                .ToDictionary(t=>t.Id,t=>new Encounter{Id=t.Id,Distance=t.Distance,Unit=t});
            foreach(var e in game.Episodes.Where(e=>e.Location==EpisodeLocation.Threat))
            {
                if(!contacts.TryGetValue(e.SourceId,out var contact))
                {
                    contact=new Encounter{Id=e.SourceId,Distance=e.SourceDistance};
                    contacts.Add(contact.Id,contact);
                }
                contact.Events.Add(e);
            }
            foreach(int retired in encounterPositions.Keys.Where(id=>!contacts.ContainsKey(id)).ToList())
                encounterPositions.Remove(retired);
            var occupied=new HashSet<int>(encounterPositions.Values);
            foreach(var c in contacts.Values.OrderBy(c=>c.Id))
            {
                if(encounterPositions.ContainsKey(c.Id))continue;
                int cell=0;
                while(occupied.Contains(cell))cell++;
                encounterPositions.Add(c.Id,cell);occupied.Add(cell);
            }
            int pages=occupied.Count==0?1:occupied.Max()/ThreatsPerPage+1;
            threatPage=Mathf.Clamp(threatPage,0,pages-1);
            if(pages>1)PageControls("전선",threatPage,pages,307,22,n=>{threatPage=n;Refresh();});
            float[] columnX={838,1061,610,1286,419};
            foreach(var c in contacts.Values)
            {
                int cell=encounterPositions[c.Id];
                if(cell/ThreatsPerPage!=threatPage)continue;
                float cx=columnX[cell%ThreatsPerPage], t=(cx-855)/560;
                float cy=(c.Distance<=0 ? 339 : c.Distance==1 ? 303 : c.Distance==2 ? 257 : 216) + 65*t*t;
                float tilt=Mathf.Clamp((855-cx)/61,-8,8);
                if(DrawEventGroup(c.Events,"Threat"+c.Id,cx-78,cy-77,156,155,tilt))continue;
                DrawThreat(c.Unit,next,cx-78,cy-77,156,155,tilt);
            }
            var horizon=game.Threats.Where(t=>t.Horizon).OrderBy(t=>t.Id).ToList();
            for(int i=0;i<horizon.Count;i++)
            {
                float w=Mathf.Min(126,1000f/Mathf.Max(1,horizon.Count)-6);
                DrawThreat(horizon[i],next,1373-w-i*(w+8),23,w,105,-3);
            }
        }
        void DrawThreat(Threat t,Run next,float x,float y,float w,float h,float angle)
        {
            var rim=t.Horizon ? C("A99DA4") : t.Assigned==t.Need ? C("FFD073") : C("C393A4");
            var card=CardButton("Threat_"+t.Id,x,y,w,h,angle,rim,C("362939"),()=>OpenThreat(t.Id));
            var fill=Box(card,"Print",3,3,w-6,h-8,t.Boss?C("612E3D"):t.Distance<=1?C("74364A"):C("57405A"));
            float head=t.Horizon?25:39, inset=t.Horizon?4:6, artW=w-6-inset*2;
            float badgeW=t.Horizon?46:52, bottom=t.Horizon?16:22, meterH=t.Horizon?5:7;
            BoardText(fill,t.Name,inset,0,artW-badgeW-3,head,t.Horizon?12:17,cream,true);
            Badge(fill,"군인",t.Need,t.Assigned,true,artW+inset-badgeW,2,badgeW,(head-4)/2,false);
            Badge(fill,"무기",t.Hp,t.Ammo,false,artW+inset-badgeW,head/2+1,badgeW,(head-4)/2,false);
            float artHeight=h-8-head-meterH-bottom-10;
            Picture(fill,t.Boss || t.MaxHp>=4?"horde":"zombie",inset,head+1,artW,artHeight,Color.white);
            var nextThreat=next.Threats.Find(k=>k.Id==t.Id);
            int hpAfter=t.Horizon?t.Hp:nextThreat==null?0:nextThreat.Hp;
            Print(fill,"Health",inset,head+artHeight+4,artW,meterH,Color.white).Meter(t.Hp,hpAfter,t.MaxHp,false);
            string effect=hpAfter==0 ? "결산 시 처치" : t.Distance<=1 && !t.Horizon ? "이번 턴 벽 공격" : "도달 시 벽 공격";
            BoardText(fill,effect,inset,h-bottom-9,artW,bottom,t.Horizon?11:13,C("F3DDC7"));
            if(t.Horizon)Box(card,"AtmosphericHaze",0,0,w,h-3,new Color(.42f,.58f,.56f,.38f));
        }
        RectTransform CardButton(string key,float x,float y,float w,float h,float angle,Color rim,Color shade,Action action)
        {
            var root=Rect(board,key+"Mount",x,y,w,h);
            CentrePivot(root);root.localEulerAngles=new Vector3(0,0,angle);
            Box(root,"Shadow",0,5,w,h-1,shade);
            return (RectTransform)Btn(root,key,"",0,0,w,h,rim,action).transform;
        }

        void DrawSlot(int id,Run next,float x,float y,float angle)
        {
            const float w=166,h=159;
            var s=game.Slots[id];var n=next.Slots[id];
            bool ghost=s.Ghost || (!s.Kind.HasValue && s.Order.HasValue);
            var kind=s.Order??s.Kind;
            if(!kind.HasValue)
            {
                var empty=CardButton("Slot_"+id,x,y,w,h,angle,new Color(.15f,.34f,.29f,.64f),new Color(.07f,.20f,.17f,.32f),()=>OpenSlot(id));
                Print(empty,"Outline",0,0,w,h,C("91AC8C")).Frame();
                BoardText(empty,"+",5,34,w-10,55,46,C("BDD0A8"),true,TextAnchor.MiddleCenter);
                BoardText(empty,"빈 자리",4,96,w-8,26,15,muted,false,TextAnchor.MiddleCenter);
                return;
            }
            Kind k=kind.Value;
            Color lettering=ghost?C("D1D9C3"):ink;
            var card=CardButton("Slot_"+id,x,y,w,h,angle,ghost?C("355146"):C("FFF0D0"),ghost?C("263D32"):C("A78F69"),()=>OpenSlot(id));
            var fill=Box(card,"Print",3,3,w-6,h-6,ghost?C("3F574C"):C("F4E6C6"));
            if(ghost)Print(card,"Outline",0,0,w,h,C("D8C38F")).Frame();
            BoardText(fill,Run.CardName(k),6,0,73,25,18,lettering,true);
            if(ghost)Badge(fill,"통조림",game.PurchasePrice(id,k),s.Order.HasValue||n.Generation!=s.Generation?game.PurchasePrice(id,k):0,false,82,5,71,16,false);
            else Badge(fill,k==Kind.Rescue?"군인":"노동자",1,s.Assigned,true,83,5,70,16,true);
            Picture(fill,k.ToString().ToLowerInvariant(),6,27,148,81,ghost?C("A2AF9B"):Color.white);
            if(ghost)Box(fill,"GhostWash",6,27,148,81,new Color(.29f,.34f,.31f,.34f));
            bool replaced=s.Kind.HasValue && !s.Ghost && s.Generation!=n.Generation;
            Print(fill,"Durability",6,111,148,7,Color.white).Meter(s.Dur,replaced?0:n.Dur,Mathf.Max(s.MaxDur,n.MaxDur),!ghost);
            Box(fill,"Divider",6,121,148,1,ghost?C("66816D"):C("C5B99A"));
            string effect=ghost ? s.Order.HasValue?"구매 예약":s.PurchaseFailed?"구매 실패":s.Auto?"자동 구매 대기":"재구매 대기" : BusinessOutput(id,k,s);
            BoardText(fill,effect,6,124,s.Auto&&!ghost?126:148,25,14,lettering,true);
            if(s.Auto&&!ghost)BoardText(fill,"↻",134,125,20,23,14,C("637766"),false,TextAnchor.MiddleCenter);
        }
        string BusinessOutput(int index,Kind kind,Slot slot)
        {
            int turns=slot.Locked ? slot.Remaining : Mathf.Max(1,game.Duration(kind)-game.EpisodeDurationDiscount(index,false));
            int output=game.Yield(kind)+game.EpisodeYieldBonus(index,false);
            switch(kind)
            {
                case Kind.Provision:return "통조림 +"+output;
                case Kind.Workshop:return "무기 +"+output;
                case Kind.Repair:return "벽 수리 +"+output;
                case Kind.Training:return turns+"턴 뒤 군인으로 전환";
                default:return turns+"턴 뒤 노동자 +"+output;
            }
        }

        void Badge(Transform parent,string resource,int amount,int pledged,bool locked,float x,float y,float w,float h,bool lightCard)
        {
            bool active=pledged>=amount;
            Color text=active?(lightCard?cream:C("3A2B2E")):(lightCard?C("514D39"):C("FAE6C8"));
            Color rim=active?(lightCard?C("375B48"):C("EBBA74")):(lightCard?C("AB997C"):C("AD8D92"));
            if(pledged>0&&!active)rim=C("ECC477");
            var outer=Box(parent,resource+"Requirement",x,y,w,h,rim);
            if(!active)Box(outer,"Inset",1,1,w-2,h-2,lightCard?C("F0E1C4"):C("4A323F"));
            int valueWidth=amount>9?16:10;
            int glyph=locked?8:0;
            float left=w-valueWidth-glyph-3;
            BoardText(outer,resource+":",1,-1,left-2,h+2,h<14?9:11,text,active,TextAnchor.MiddleRight);
            if(locked)
            {
                var pad=Print(outer,"Lock",left,(h-9)/2,8,10,text);
                pad.Padlock();
            }
            BoardText(outer,(locked?"":"-")+amount,left+glyph-(locked?0:3),-1,valueWidth+(locked?2:5),h+2,h<14?9:11,text,true,TextAnchor.MiddleCenter);
        }
        void Picture(Transform parent,string key,float x,float y,float w,float h,Color tint)
        {
            var art=Art(parent,key,x,y,w,h);
            art.color=tint;
            if(!art.texture)return;
            // Centre crop the card illustration to its printed window without stretching the pixels.
            float textureRatio=(float)art.texture.width/art.texture.height,windowRatio=w/h;
            if(windowRatio>textureRatio)
            {
                float height=textureRatio/windowRatio;
                art.uvRect=new Rect(0,(1-height)*.5f,1,height);
            }
            else
            {
                float width=windowRatio/textureRatio;
                art.uvRect=new Rect((1-width)*.5f,0,width,1);
            }
        }

        bool DrawEventGroup(List<Episode> entries,string site,float x,float y,float w,float h,float angle)
        {
            if(entries.Count==0)return false;
            stackPages.TryGetValue(site,out int page);
            page=Mathf.Clamp(page,0,entries.Count-1);
            var episode=entries[page];
            RectTransform back=null,front=null,turner=null;
            bool revealed=revealedEpisodes.Contains(episode.Id);
            var card=CardButton("Episode_"+episode.Id,x,y,w,h,angle,Color.clear,C("523B30"),()=>
            {
                if(boardFlip!=null)return;
                if(revealedEpisodes.Contains(episode.Id)){OpenEpisode(episode.Id);return;}
                boardFlip=StartCoroutine(FlipEvent(turner,back,front,episode.Id));
            });
            turner=Rect(card,"EpisodeTurner",0,0,w,h);
            CentrePivot(turner);
            back=Box(turner,"CardBack",0,0,w,h,C("EAD3A4"));
            var cloth=Box(back,"Pattern",3,3,w-6,h-6,C("713D43"));
            Print(cloth,"DiamondPrint",0,0,w-6,h-6,Color.white).Back();
            BoardText(cloth,"!",0,h*.4f-29,w-6,53,h<115?29:38,C("563238"),true,TextAnchor.MiddleCenter);
            var title=Box(cloth,"Plate",w*.19f,h*.66f,w*.62f-6,24,C("63343A"));
            BoardText(title,"에피소드",0,0,w*.62f-6,24,h<115?12:15,cream,true,TextAnchor.MiddleCenter);
            front=Box(turner,"CardFront",0,0,w,h,C("F1DFB9"));
            string artKey=episode.SourceKind.HasValue?episode.SourceKind.Value.ToString().ToLowerInvariant():
                episode.Location==EpisodeLocation.Threat?"horde":episode.Location==EpisodeLocation.People?"rescue":"repair";
            Picture(front,artKey,7,6,w-14,h-40,Color.white);
            BoardText(front,episode.Title,5,h-33,w-10,28,h<115?13:16,C("593A37"),true,TextAnchor.MiddleCenter);
            back.gameObject.SetActive(!revealed); front.gameObject.SetActive(revealed);
            if(entries.Count>1)
                Btn(card,"CycleEpisode_"+site,(page+1)+"/"+entries.Count+" ›",w-56,4,52,18,C("3B3934"),()=>{stackPages[site]=(page+1)%entries.Count;Refresh();},11);
            return true;
        }
        IEnumerator FlipEvent(RectTransform turner,RectTransform back,RectTransform front,int id)
        {
            restoreFlip=()=>
            {
                if(!turner)return;
                turner.localScale=Vector3.one; back.gameObject.SetActive(true);front.gameObject.SetActive(false);
            };
            const float duration=.58f;
            float elapsed=0;
            while(elapsed<duration)
            {
                elapsed+=Time.unscaledDeltaTime;
                float t=Mathf.Clamp01(elapsed/duration);
                turner.localScale=new Vector3(Mathf.Max(.025f,Mathf.Abs(Mathf.Cos(Mathf.SmoothStep(0,1,t)*Mathf.PI))),1,1);
                if(t>=.5f && !front.gameObject.activeSelf){back.gameObject.SetActive(false);front.gameObject.SetActive(true);}
                yield return null;
            }
            turner.localScale=Vector3.one; revealedEpisodes.Add(id);
            restoreFlip=null;boardFlip=null;
            OpenEpisode(id);
        }
    }
}
