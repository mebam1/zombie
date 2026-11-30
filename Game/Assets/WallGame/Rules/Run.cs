using System;
using System.Collections.Generic;
using System.Linq;

namespace WallGame
{
    public partial class Run
    {
        public const int WallCapacity = 32;
        public int Turn = 1, Workers = 5, Soldiers = 2, Food = 16, Ammo = 2, Wall = WallCapacity, Leadership;
        public int ExpansionRemaining;
        public bool Won, Lost;
        public string Error = "", Report = "";
        public List<Slot> Slots = new List<Slot>();
        public List<Threat> Threats = new List<Threat>();
        public Kind? PendingPolicyKind;
        public int PendingPolicyTier = -1;

        private bool[,] policies = new bool[5,3];
        private uint randomState = 42;
        private bool Finished => Won || Lost;

        public Run() : this(true) {}
        private Run(bool initialize)
        {
            if (!initialize) return;
            policies[(int)Kind.Provision, 0] = policies[(int)Kind.Training, 0] = true;
            foreach (var type in new[] {Kind.Provision, Kind.Provision, Kind.Workshop, Kind.Workshop,
                         Kind.Repair, Kind.Training, Kind.Rescue})
                Slots.Add(NewCard(type, 0));
            while (Slots.Count < 10) Slots.Add(new Slot());
            Spawn();
        }

        public static string CardName(Kind kind) => RuleBook.Cards[(int)kind].name;
        public static int Price(Kind kind) => RuleBook.Cards[(int)kind].price;
        public static int BaseDur(Kind kind) => RuleBook.Cards[(int)kind].dur;
        public static int PolicyCost(Kind kind, int tier) => RuleBook.Policies[(int)kind * 3 + tier].cost;
        public static string PolicyName(Kind kind, int tier) => RuleBook.Policies[(int)kind * 3 + tier].name;
        public bool HasPolicy(Kind kind, int tier) => policies[(int)kind, tier];
        public int Duration(Kind kind) => Math.Max(1, RuleBook.Cards[(int)kind].duration - (HasPolicy(kind, 1) ? 1 : 0));
        public int Yield(Kind kind) => HasPolicy(kind, 1) ? RuleBook.Cards[(int)kind].yieldUp : RuleBook.Cards[(int)kind].yieldBase;

        public int FreeWorkers => Workers - Slots.Where(s => s.Kind != Kind.Rescue).Sum(s => s.Assigned) - (ExpansionRemaining > 0 ? 2 : 0);
        public int FreeSoldiers => Soldiers - Slots.Where(s => s.Kind == Kind.Rescue).Sum(s => s.Assigned) - Threats.Sum(t => t.Assigned);

        private Slot NewCard(Kind kind, int bonus)
        {
            int maximum = BaseDur(kind) + (HasPolicy(kind, 2) ? 2 : 0) + bonus;
            return new Slot {Kind = kind, Dur = maximum, MaxDur = maximum, Remaining = Duration(kind), Auto = true, Generation = 1};
        }

        private void CopyInto(Run dst)
        {
            dst.Turn = Turn; dst.Workers = Workers; dst.Soldiers = Soldiers; dst.Food = Food; dst.Ammo = Ammo;
            dst.Wall = Wall; dst.Leadership = Leadership; dst.ExpansionRemaining = ExpansionRemaining;
            dst.Won = Won; dst.Lost = Lost; dst.Error = Error; dst.Report = Report;
            dst.PendingPolicyKind = PendingPolicyKind; dst.PendingPolicyTier = PendingPolicyTier;
            dst.randomState = randomState;
            dst.policies = (bool[,])policies.Clone();
            dst.Slots = Slots.ConvertAll(s => s.Copy());
            dst.Threats = Threats.ConvertAll(t => t.Copy());
            CopyEpisodeStateTo(dst);
        }

        private Run Copy()
        {
            var next = new Run(false);
            CopyInto(next);
            return next;
        }

        private bool Reject(string reason) { Error = reason; return false; }
        private bool Success() { Error = ""; return true; }
        private bool ValidSlot(int index) => index >= 0 && index < Slots.Count;
        private Threat Enemy(int id) => Threats.Find(e => e.Id == id && !e.Horizon);
        private static bool Step(int delta) => delta == 1 || delta == -1;

        public bool AssignSlot(int index, int delta)
        {
            if (Finished || !ValidSlot(index) || !Step(delta)) return Reject("배치할 수 없습니다.");
            var slot = Slots[index];
            if (!slot.Kind.HasValue || slot.Ghost || slot.Locked) return Reject("현재 배치를 바꿀 수 없습니다.");
            if (slot.Assigned + delta < 0 || slot.Assigned + delta > 1) return Reject("사업 한 장에는 한 명을 배정합니다.");
            if (delta > 0 && (slot.Kind == Kind.Rescue ? FreeSoldiers : FreeWorkers) < 1) return Reject("가용 인원이 부족합니다.");
            slot.Assigned += delta;
            slot.Remaining = Duration(slot.Kind.Value);
            return Success();
        }

        public bool AssignSoldier(int id, int delta)
        {
            var enemy = Enemy(id);
            if (Finished || enemy == null || !Step(delta)) return Reject("전선의 적을 선택하세요.");
            if (enemy.Assigned + delta < enemy.Engaged) return Reject("교전 중인 군인은 처치 후 복귀합니다.");
            if (enemy.Assigned + delta > enemy.Need || enemy.Assigned + delta < 0) return Reject("요구 인원을 확인하세요.");
            if (delta > 0 && FreeSoldiers == 0) return Reject("가용 군인이 부족합니다.");
            enemy.Assigned += delta;
            if (enemy.Assigned < enemy.Need) enemy.Ammo = 0;
            return Success();
        }

        public int AvailableAmmo
        {
            get
            {
                var copy = Copy();
                copy.ResolveDefaultEpisodes();
                int total = copy.Ammo;
                for (int i = 0; i < copy.Slots.Count; i++)
                {
                    var slot = copy.Slots[i];
                    if (slot.Kind == Kind.Workshop && !slot.Ghost && slot.Assigned > 0)
                        total += copy.Yield(Kind.Workshop) + copy.EpisodeYieldBonus(i, true);
                }
                return total - copy.Threats.Sum(t => t.Ammo);
            }
        }

        public bool AssignAmmo(int id, int delta)
        {
            var enemy = Enemy(id);
            if (Finished || enemy == null || !Step(delta) || enemy.Assigned != enemy.Need)
                return Reject("요구 군인을 먼저 배정하세요.");
            if (enemy.Ammo + delta < 0 || enemy.Ammo + delta > enemy.Hp) return Reject("남은 체력 범위에서 예약하세요.");
            if (delta > 0 && AvailableAmmo <= 0) return Reject("예약할 무기가 부족합니다.");
            enemy.Ammo += delta;
            return Success();
        }

        public bool ToggleAuto(int index)
        {
            if (Finished || !ValidSlot(index) || !Slots[index].Kind.HasValue) return Reject("사업을 선택하세요.");
            Slots[index].Auto = !Slots[index].Auto;
            if (Slots[index].Auto && Slots[index].Ghost) Slots[index].Order = null;
            return Success();
        }

        public bool CancelOrder(int index)
        {
            if (Finished || !ValidSlot(index)) return Reject("구매 자리를 확인하세요.");
            Slots[index].Order = null;
            return Success();
        }

        public bool Order(int index, Kind kind)
        {
            if (Finished || !ValidSlot(index)) return Reject("구매 자리를 확인하세요.");
            var slot = Slots[index];
            if (slot.Order == kind) return CancelOrder(index);
            if (slot.Kind.HasValue && !slot.Ghost) return Reject("이미 가동 중인 자리입니다.");
            if (HasWorkshopEpisode(index)) return Reject("먼저 이 자리의 에피소드를 처리하세요.");
            if (!HasPolicy(kind, 0)) return Reject("해당 사업의 구매권이 필요합니다.");
            var previous = slot.Order;
            slot.Order = kind;
            var next = Forecast();
            if (next.Error.Length == 0) return Success();
            slot.Order = previous;
            return Reject(next.Error);
        }

        public bool StartExpansion()
        {
            if (Finished || ExpansionRemaining > 0) return Reject("동시에 한 번만 증축할 수 있습니다.");
            if (FreeWorkers < 2 || Food < 12) return Reject("가용 노동자 2명과 통조림 12개가 필요합니다.");
            Food -= 12;
            ExpansionRemaining = 2;
            return Success();
        }

        public string PolicyStatus(Kind kind, int tier)
        {
            if (tier < 0 || tier > 2) return "locked";
            if (HasPolicy(kind, tier)) return "owned";
            if (tier > 0 && !HasPolicy(kind, 0)) return "locked";
            if (PendingPolicyKind == kind && PendingPolicyTier == tier) return "reserved";
            return Leadership + 3 >= PolicyCost(kind, tier) ? "available" : "unaffordable";
        }

        public bool ChoosePolicy(Kind kind, int tier)
        {
            if (Finished) return Reject("종료된 게임입니다.");
            string status = PolicyStatus(kind,tier);
            if (status == "reserved") { PendingPolicyKind = null; PendingPolicyTier = -1; return Success(); }
            if (status != "available") return Reject("선행 정책과 지도력을 확인하세요.");
            PendingPolicyKind = kind;
            PendingPolicyTier = tier;
            return Success();
        }

        public void RecheckPolicyBudget()
        {
            if (PendingPolicyKind.HasValue && PolicyCost(PendingPolicyKind.Value, PendingPolicyTier) > Leadership + 3)
            { PendingPolicyKind = null; PendingPolicyTier = -1; }
        }

        public Run Forecast()
        {
            var next = Copy();
            next.Error = "";
            if (Finished || next.Advance()) return next;
            string reason = next.Error;
            CopyInto(next);
            next.Error = reason;
            return next;
        }

        public bool EndTurn()
        {
            if (Finished) return Reject("종료된 게임입니다.");
            var next = Forecast();
            if (next.Error.Length > 0) return Reject(next.Error);
            next.CopyInto(this);
            return true;
        }
    }
}
