using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace WallGame
{
    public partial class WallGameUI
    {
        static string Key(Kind kind) => kind.ToString().ToLowerInvariant();
        void DetailMeter(int current,int after,int max,float x,float y,float w)
        {
            if(max<=0) return;
            float step=w/max;
            for(int i=0;i<max;i++)
            {
                var edge=i<current ? (i<after?C("BDD8B2"):C("F6C280")) : (i<after?C("86D3AE"):C("677877"));
                var cell=Box(dialog,"MeterCell",x+i*step,y,Mathf.Max(1,step-2),10,edge);
                if(i>=current) Box(cell,"Inset",1,1,Mathf.Max(1,step-4),8,i<after?C("318578"):dark);
                else if(i>=after) Box(cell,"Spent",2,2,Mathf.Max(1,step-6),6,C("99583F"));
            }
        }
        void Stepper(string title,string value,int y,Action minus,Action plus,bool less,bool more)
        {
            Label(dialog,title,25,y,212,44,20,cream);
            Btn(dialog,title+"Minus","−",263,y,55,42,dark,minus,22).interactable=less;
            Label(dialog,value,319,y,122,42,20,gold,TextAnchor.MiddleCenter);
            Btn(dialog,title+"Plus","+",444,y,55,42,blue,plus,22).interactable=more;
        }
        void OpenSlot(int index)
        {
            var slot=game.Slots[index];
            if(!slot.Kind.HasValue || slot.Ghost){ OpenShop(index); return; }
            var kind=slot.Kind.Value;
            bool soldier=kind==Kind.Rescue;
            Sheet(Run.CardName(kind),540,482);
            Box(dialog,"ArtFrame",25,78,482,105,C("EFDFB9"));
            Art(dialog,Key(kind),190,78,151,105);
            int after=slot.Dur;
            if(forecast.Error=="" && index<forecast.Slots.Count)
            {
                var f=forecast.Slots[index];
                after=f.Generation!=slot.Generation?0:f.Dur;
            }
            DetailMeter(slot.Dur,after,Math.Max(slot.MaxDur,after),25,187,482);
            Stepper(soldier?"군인 배정":"노동자 배정",slot.Assigned+" / 1",223,
                ()=>ApplyChange(()=>game.AssignSlot(index,-1),()=>OpenSlot(index)),
                ()=>ApplyChange(()=>game.AssignSlot(index,1),()=>OpenSlot(index)),
                !slot.Locked && slot.Assigned>0,!slot.Locked && slot.Assigned==0 && (soldier?game.FreeSoldiers:game.FreeWorkers)>0);
            Label(dialog,"자동 재구매",25,277,210,40,19,cream);
            Btn(dialog,"AutoBuy",slot.Auto?"켜짐":"꺼짐",363,277,136,39,slot.Auto?C("467964"):dark,()=>ApplyChange(()=>game.ToggleAuto(index),()=>OpenSlot(index)),17);
            string effect=BusinessOutput(index,kind,slot);
            Label(dialog,effect,25,328,480,54,22,gold);
            Label(dialog,slot.Locked?"이 임무는 완료할 때까지 인원이 배정됩니다.":"배정은 턴을 넘기기 전까지 바꿀 수 있습니다.",25,378,480,35,16,muted);
            Btn(dialog,"Done","배치판으로",25,417,482,40,blue,ClosePanel);
        }
        void OpenShop(int index)
        {
            var s=game.Slots[index];
            Sheet(s.Kind.HasValue?Run.CardName(s.Kind.Value)+" 자리":"사업 카드 구매",650,626);
            Label(dialog,"결산에서 식사를 마친 뒤 통조림을 사용합니다.",24,72,595,43,17,muted);
            int row=0;
            foreach(Kind k in Enum.GetValues(typeof(Kind)))
            {
                var key=k; bool reserved=s.Order==key, permit=game.HasPolicy(key,0); int y=125+row*67;
                Art(dialog,Key(key),26,y,72,52);
                Label(dialog,Run.CardName(key),111,y,150,52,21,cream);
                Label(dialog,"통조림 −"+game.PurchasePrice(index,key),250,y,145,52,18,gold);
                var b=Btn(dialog,"Order"+key,reserved?"예약 취소":permit?"구매 예약":"인가 필요",422,y+5,186,43,reserved?C("896B42"):blue,
                    ()=>ApplyChange(()=>game.Order(index,key),()=>OpenShop(index)),17);
                b.interactable=(reserved||permit) && !game.HasWorkshopEpisode(index); row++;
            }
            if(s.Kind.HasValue)
            {
                Label(dialog,"자동 재구매",28,465,180,40,19,cream);
                Btn(dialog,"AutoBuy",s.Auto?"켜짐":"꺼짐",424,465,182,40,s.Auto?C("467964"):dark,()=>ApplyChange(()=>game.ToggleAuto(index),()=>OpenShop(index)));
            }
            Btn(dialog,"Done","배치판으로",26,550,579,43,dark,ClosePanel);
        }
        void OpenThreat(int id)
        {
            var t=game.Threats.Find(v=>v.Id==id);
            if(t==null){ClosePanel();return;}
            Sheet(t.Name,540,t.Horizon?353:506);
            Box(dialog,"ArtFrame",25,77,482,104,C("EEDFC2"));
            Art(dialog,t.Need>=2 || t.MaxHp>=6?"horde":"zombie",193,77,148,104);
            var future=forecast.Threats.Find(e=>e.Id==id);
            DetailMeter(t.Hp,t.Horizon || !string.IsNullOrEmpty(forecast.Error)?t.Hp:future==null?0:future.Hp,t.MaxHp,25,185,482);
            if(t.Horizon)
            {
                Label(dialog,"필요 군인 "+t.Need+"명",25,211,480,37,21,gold);
                Label(dialog,"거리 칸에 들어오면 군인과 무기를 배정할 수 있습니다.",25,254,480,65,17,muted); return;
            }
            Stepper("군인 배정",t.Assigned+" / "+t.Need,224,()=>ApplyChange(()=>game.AssignSoldier(id,-1),()=>OpenThreat(id)),
                ()=>ApplyChange(()=>game.AssignSoldier(id,1),()=>OpenThreat(id)),t.Assigned>t.Engaged,t.Assigned<t.Need && game.FreeSoldiers>0);
            Stepper("무기 예약",t.Ammo+" / "+t.Hp,279,()=>ApplyChange(()=>game.AssignAmmo(id,-1),()=>OpenThreat(id)),
                ()=>ApplyChange(()=>game.AssignAmmo(id,1),()=>OpenThreat(id)),t.Ammo>0,t.Assigned==t.Need && t.Ammo<t.Hp && game.AvailableAmmo>0);
            Label(dialog,t.Engaged>0?"교전 중인 군인은 처치하면 풀립니다.":"요구 인원을 채우면 무기를 예약할 수 있습니다.",25,342,482,40,17,muted);
            Label(dialog,t.Ammo>=t.Hp?"결산 시 처치":"방벽에 도달하면 남은 체력만큼 공격합니다.",25,386,482,43,19,gold);
            Btn(dialog,"Done","배치판으로",25,440,482,40,blue,ClosePanel);
        }
        void OpenExpansion()
        {
            Sheet("사업판 증축",540,326);
            Label(dialog,"사업 칸 한 줄을 추가합니다.",26,83,483,42,22,cream);
            Label(dialog,"노동자 2명 배정 · 통조림 12개 소모\n공사 기간 2턴 · 완료 시 빈칸 5개",26,132,483,81,19,gold);
            bool busy=game.ExpansionRemaining>0;
            Btn(dialog,"ConfirmExpansion",busy?game.ExpansionRemaining+"턴 뒤 완공":"증축 시작",26,239,482,49,blue,()=>
            {
                if(!game.StartExpansion()){Notice(game.Error);return;}
                Refresh();ClosePanel();
            }).interactable=!busy && game.FreeWorkers>=2 && game.Food>=12;
        }
        void OpenEpisode(int id)
        {
            var e=game.Episodes.Find(v=>v.Id==id);
            if(e==null){ClosePanel();return;}
            Sheet(e.Title,760,586);
            string artKey=e.Location==EpisodeLocation.Slot && e.SourceId>=0 && e.SourceId<game.Slots.Count && game.Slots[e.SourceId].Kind.HasValue
                ?Key(game.Slots[e.SourceId].Kind.Value):e.Location==EpisodeLocation.Threat?"horde":e.Location==EpisodeLocation.Wall?"repair":"provision";
            Art(dialog,artKey,25,79,112,85);
            Label(dialog,e.Description,153,73,575,106,18,cream);
            for(int i=0;i<e.Choices.Length;i++)
            {
                int option=i; var c=e.Choices[i]; var targets=game.EpisodeTargets(id,i);
                bool available=targets.Any(target=>game.CanChooseEpisode(id,option,target));
                var b=Btn(dialog,"EpisodeChoice"+i,"",25,188+i*83,704,71,available?C("284841"):C("3B4342"),()=>
                {
                    var legal=game.EpisodeTargets(id,option).Where(target=>game.CanChooseEpisode(id,option,target)).ToList();
                    if(legal.Count>1){OpenEpisodeTargets(id,option,legal);return;}
                    if(legal.Count==1) ResolveEpisode(id,option,legal[0]);
                });b.interactable=available;
                Label(b.transform,c.Label,12,3,465,32,19,cream).font=bold;
                string price=c.Cost==0?"기본 선택":"지도력 "+c.Cost;
                if(c.FoodCost>0)price+=" · 통조림 "+c.FoodCost;
                Label(b.transform,price,477,3,211,32,16,gold,TextAnchor.MiddleRight);
                if(c.DurabilityGain>0 || c.RestoredDurability>0)
                {
                    Label(b.transform,c.Effect,12,30,588,37,15,muted);
                    int bars=Math.Max(c.DurabilityGain,c.RestoredDurability);
                    for(int n=0;n<bars;n++){var cell=Box(b.transform,"DurabilityGain",618+n*16,42,12,14,C("A8DCB6"));Box(cell,"Gain",2,2,8,10,C("43866D"));}
                }
                else Label(b.transform,c.Effect,12,34,670,31,16,muted);
            }
            Label(dialog,"선택에 쓸 수 있는 지도력  "+game.Leadership,25,491,695,31,17,gold);
            bool slotSource=e.Location==EpisodeLocation.Slot && e.SourceId>=0 && e.SourceId<game.Slots.Count;
            bool liveThreat=e.Location==EpisodeLocation.Threat && game.Threats.Exists(t=>t.Id==e.SourceId);
            if(slotSource || liveThreat)
                Btn(dialog,"ViewSource",slotSource?"사업 자리 보기":"위협 배정",25,532,333,36,dark,()=>{if(slotSource)OpenSlot(e.SourceId);else OpenThreat(e.SourceId);},16);
            Btn(dialog,"Return","나중에 선택",slotSource||liveThreat?371:25,532,slotSource||liveThreat?358:704,36,dark,ClosePanel,16);
        }
        void OpenEpisodeTargets(int id,int choice,System.Collections.Generic.List<int> targets,int page=0)
        {
            Sheet("적용할 사업 카드",600,578);int skip=page*6;
            for(int n=0;n<6 && skip+n<targets.Count;n++){
                int i=targets[skip+n]; var s=game.Slots[i];
                Btn(dialog,"Target"+i,$"{i/5+1}행 {i%5+1}열   {Run.CardName(s.Kind.Value)}",25,83+n*60,540,47,dark,()=>ResolveEpisode(id,choice,i));
            }
            if(page>0)Btn(dialog,"Previous","이전",25,463,140,39,dark,()=>OpenEpisodeTargets(id,choice,targets,page-1));
            if(skip+6<targets.Count)Btn(dialog,"Next","다음",426,463,140,39,dark,()=>OpenEpisodeTargets(id,choice,targets,page+1));
            Btn(dialog,"Back","선택지로",25,514,540,37,blue,()=>OpenEpisode(id));
        }
        void ResolveEpisode(int id,int option,int target)
        {
            var policy=game.PendingPolicyKind;
            int tier=game.PendingPolicyTier;
            if(!game.ChooseEpisode(id,option,target)){Notice(game.Error);return;}
            Refresh();
            if(policy.HasValue && !game.PendingPolicyKind.HasValue)
            {
                Sheet("정책 예약 해제",570,280);
                Label(dialog,"에피소드에 지도력을 써서 ‘"+Run.PolicyName(policy.Value,tier)+"’ 예약이 해제되었습니다.",25,82,515,88,20,cream);
                Btn(dialog,"Policies","정책 보기",25,200,242,47,blue,OpenPolicies);
                Btn(dialog,"Continue","배치로 돌아가기",282,200,253,47,dark,ClosePanel);
            }
            else ClosePanel();
        }
    }
}
