using System;
using UnityEngine;
using UnityEngine.UI;

namespace WallGame
{
    public partial class WallGameUI
    {
        int policyGroup, policyTier;
        Kind policyKind=Kind.Workshop;
        static readonly string[] GroupNames={"전체","생산","방벽","인력"};
        static readonly Kind[][] Groups={new[]{Kind.Provision,Kind.Workshop,Kind.Repair,Kind.Training,Kind.Rescue},new[]{Kind.Provision,Kind.Workshop},new[]{Kind.Repair},new[]{Kind.Training,Kind.Rescue}};
        Sprite roundSprite;

        void OpenPolicies()
        {
            policyGroup=0;policyKind=game.PendingPolicyKind??Kind.Workshop;
            policyTier=game.PendingPolicyKind.HasValue?game.PendingPolicyTier:game.HasPolicy(policyKind,0)?1:0;
            DrawPolicies();
        }
        void DrawPolicies()
        {
            Sheet("정책 체계도",1340,650);
            Label(dialog,"지도력  "+Amount(game.Leadership, forecast.Leadership),790,12,380,43,20,gold,TextAnchor.MiddleRight);
            for(int n=0;n<GroupNames.Length;n++)
            {
                int group=n;
                var tab=Btn(dialog,"PolicyGroup"+n,GroupNames[n],425+n*124,74,115,39,group==policyGroup?C("DEBA79"):dark,()=>
                {
                    policyGroup=group;
                    if(Array.IndexOf(Groups[group],policyKind)<0){policyKind=Groups[group][0];policyTier=0;}
                    DrawPolicies();
                },17);
                if(group==policyGroup)tab.GetComponentInChildren<Text>().color=ink;
            }
            var map=Box(dialog,"PolicyMap",20,132,933,442,C("1A443B"));
            var rail=Box(map,"Tiers",0,0,77,442,C("193B34"));
            Label(rail,"I\n사업 인가",4,94,69,65,16,muted,TextAnchor.MiddleCenter);
            Label(rail,"II\n시설 개선",4,279,69,65,16,muted,TextAnchor.MiddleCenter);
            for(int dash=78;dash<927;dash+=10) Box(map,"TierLine",dash,219,5,1,C("628674"));
            var kinds=Groups[policyGroup];float branch=850f/kinds.Length;
            for(int n=0;n<kinds.Length;n++)
            {
                Kind k=kinds[n];float cx=78+branch*(n+.5f), spread=branch*.25f;
                var wire=game.HasPolicy(k,0)?C("86AD96"):C("596E65");
                Box(map,"RootLink",cx-1,169,3,52,wire);Box(map,"BranchLink",cx-spread,219,spread*2,3,wire);
                Box(map,"YieldLink",cx-spread-1,219,3,58,wire);Box(map,"DurabilityLink",cx+spread-1,219,3,58,wire);
                DrawPolicyNode(map,k,0,cx,87,Math.Min(136,branch-6));
                DrawPolicyNode(map,k,1,cx-spread,265,Math.Min(130,branch*.5f-2));
                DrawPolicyNode(map,k,2,cx+spread,265,Math.Min(130,branch*.5f-2));
            }
            var detail=Box(dialog,"PolicyDetail",966,132,342,442,C("223432"));
            var portrait=Box(detail,"Portrait",15,14,312,103,C("E6D3A8"));
            Art(portrait,Key(policyKind),83,0,146,103);
            string category=policyTier==0?"해금":policyTier==1?"강화":"내구도";
            Label(detail,Run.CardName(policyKind)+"  ·  "+category,17,122,301,26,15,muted);
            Label(detail,Run.PolicyName(policyKind,policyTier),17,151,303,40,25,cream).font=bold;
            string description;
            if(policyTier==0)description=Run.CardName(policyKind)+" 카드를 구매할 수 있습니다.";
            else if(policyTier==2)description="현재 카드와 이후 구매할 카드의 내구도를 늘립니다.";
            else description=new[]{"조달의 통조림 생산량이 6에서 8로 늘어납니다.","공방이 생산하는 무기가 2개에서 3개로 늘어납니다.","수리 한 번으로 복구하는 벽이 늘어납니다.","새로 시작하는 훈련이 한 턴 만에 끝납니다.","새 구조대가 두 턴 만에 귀환합니다."}[(int)policyKind];
            Label(detail,description,17,196,305,62,18,cream);
            if(policyKind==Kind.Workshop && policyTier==1)Label(detail,"공방은 이제 쉬지 않습니다.\n직원 여러분도 그렇습니다.",17,259,304,50,15,muted);
            if(policyTier==2)for(int n=0;n<Run.BaseDur(policyKind)+2;n++)Box(detail,"UpgradeCell",17+n*17,270,14,11,n>=Run.BaseDur(policyKind)?C("80DDB0"):C("839488"));
            int cost=Run.PolicyCost(policyKind,policyTier);
            Label(detail,policyTier==0?"선행 정책  없음":"선행 정책  "+Run.PolicyName(policyKind,0),17,308,300,28,16,muted);
            Label(detail,"개방 비용   지도력 "+cost,17,337,300,29,18,gold);
            string status=game.PolicyStatus(policyKind,policyTier);
            string action=status=="reserved"?"예약 취소":status=="available"?(game.PendingPolicyKind.HasValue?"예약 변경":"개방 예약"):StatusLabel(status);
            var commit=Btn(detail,"PolicyCommit",action,17,382,307,44,status=="reserved"?C("705A87"):C("916739"),
                ()=>ApplyChange(()=>game.ChoosePolicy(policyKind,policyTier),DrawPolicies));
            commit.interactable=status=="reserved"||status=="available";
            Label(dialog,"개방됨     ·     개방 가능     ·     예약     ·     지도력 부족     ·     선행 정책 필요",30,590,1270,34,15,muted,TextAnchor.MiddleCenter);
        }
        static string StatusLabel(string status)
        {
            switch(status){case "owned":return "개방됨";case "reserved":return "예약";case "locked":return "인가 필요";case "unaffordable":return "지도력 부족";default:return "개방 가능";}
        }
        Image Disc(Transform parent,string name,float x,float y,float size,Color color)
        {
            if(!roundSprite)
            {
                const int dim=64;var tex=new Texture2D(dim,dim,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
                var pixels=new Color32[dim*dim];
                for(int j=0;j<dim;j++)for(int i=0;i<dim;i++)
                    pixels[j*dim+i]=new Color32(255,255,255,(byte)((i-31.5f)*(i-31.5f)+(j-31.5f)*(j-31.5f)<=1009?255:0));
                tex.SetPixels32(pixels);tex.Apply();roundSprite=Sprite.Create(tex,new Rect(0,0,dim,dim),new Vector2(.5f,.5f));
            }
            var image=Box(parent,name,x,y,size,size,color).GetComponent<Image>();image.sprite=roundSprite;
            return image;
        }
        void DrawPolicyNode(RectTransform map,Kind kind,int tier,float cx,float y,float width)
        {
            string status=game.PolicyStatus(kind,tier);
            bool selected=kind==policyKind && tier==policyTier;
            var ring=status=="owned"?C("75C9AA"):status=="available"?C("B8C698"):status=="reserved"?C("C8AAE6"):C("8A8A7C");
            var node=Btn(map,"Policy"+kind+tier,"",cx-width*.5f,y-12,width,130,Color.clear,()=>{policyKind=kind;policyTier=tier;DrawPolicies();}).GetComponent<RectTransform>();
            Disc(node,"Ring",(width-68)/2,0,68,selected?gold:ring);
            var face=Disc(node,"Medallion",(width-58)/2,5,58,C("E9D7AC"));
            string key=Key(kind);if(tier>0)key="policy/"+key+(tier==2?"Durability":"");
            var art=Rect(face.transform,"Emblem",0,0,58,58).gameObject.AddComponent<PolicyEmblem>();
            art.texture=Resources.Load<Texture2D>("WallGame/"+key);
            art.raycastTarget=false;
            if(status=="locked"||status=="unaffordable")art.color=C("B0B3A6");
            var plate=Box(node,"Nameplate",1,68,width-2,27,selected?gold:dark);
            Label(plate,Run.PolicyName(kind,tier),0,0,width-2,27,width<90?12:15,selected?ink:cream,TextAnchor.MiddleCenter);
            Label(node,status=="owned"?"개방됨":status=="reserved"?"예약":"지도력 "+Run.PolicyCost(kind,tier),0,96,width,22,12,ring,TextAnchor.MiddleCenter);
        }
    }
}
