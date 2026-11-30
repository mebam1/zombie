using System;
using System.Linq;
using System.Collections.Generic;

namespace WallGame
{
    public partial class Run
    {
        private void Spawn()
        {
            var deck = RuleBook.Deck;
            for (int i = 0; i < deck.Length; i++)
            {
                var row = deck[i];
                int entry = row.arrive - row.range + 1;
                if (Turn == (row.preview > 0 ? row.preview : entry))
                    Threats.Add(new Threat { Id = i, Name = row.name, Hp = row.hp, MaxHp = row.hp,
                        Need = row.need, Distance = row.range, EntryRange = row.range, EntryTurn = entry,
                        Horizon = Turn < entry, Boss = row.boss });
            }
            // The first reinforcement reaches the wall on turn 31 and enters at range three on turn 29.
            if (Turn >= 29)
            {
                int n = Turn - 29;
                var template = deck[21 + n % 4];
                int hp = template.hp + n / 4;
                Threats.Add(new Threat { Id = deck.Length + n, Name = template.name,
                    Need = template.need + n / 8, Hp = hp, MaxHp = hp, Distance = 3, EntryRange = 3, EntryTurn = Turn });
            }
            foreach (var enemy in Threats)
                if (enemy.Horizon && Turn >= enemy.EntryTurn) enemy.Horizon = false;
        }

        public int PurchasePrice(int index, Kind kind) => Math.Max(1, Price(kind) - EpisodePriceDiscount(index, kind, false));
        public int PurchasedDurability(int index, Kind kind) =>
            BaseDur(kind) + (HasPolicy(kind, 2) ? 2 : 0) + EpisodeWorkshopDurBonus(index, kind, false);

        private void Produce(List<string> notes)
        {
            int food = 0, weapons = 0, repair = 0;
            for (int i = 0; i < Slots.Count; i++)
            {
                var slot = Slots[i];
                if (!slot.Kind.HasValue || slot.Ghost || slot.Assigned == 0) continue;
                var kind = slot.Kind.Value;
                bool mission = kind == Kind.Training || kind == Kind.Rescue;
                if (mission && !slot.Locked)
                    slot.Remaining = Math.Max(1, Duration(kind) - EpisodeDurationDiscount(i, true));
                slot.Dur--;
                if (mission)
                {
                    slot.Remaining--;
                    slot.Locked = slot.Remaining > 0;
                    if (!slot.Locked)
                    {
                        slot.Assigned = 0;
                        slot.Remaining = Duration(kind);
                        if (kind == Kind.Training)
                        {
                            Workers--; Soldiers++;
                            notes.Add("훈련 완료 · 군인 +1");
                            RaiseEpisode(EpisodeTrigger.Trained, i);
                        }
                        else
                        {
                            int rescued = Yield(kind) + EpisodeYieldBonus(i, true);
                            Workers += rescued;
                            notes.Add("구조 귀환 · 노동자 +" + rescued);
                            RaiseEpisode(EpisodeTrigger.Rescued, i);
                        }
                    }
                }
                else
                {
                    int amount = Yield(kind) + EpisodeYieldBonus(i, true);
                    if (kind == Kind.Provision) food += amount;
                    if (kind == Kind.Workshop) weapons += amount;
                    if (kind == Kind.Repair) repair += amount;
                }
                if (slot.Dur == 0)
                {
                    slot.PurchaseFailed = false;
                    RaiseEpisode(EpisodeTrigger.Expired, i);
                    if (kind == Kind.Workshop) Release(slot);
                }
            }
            Food += food;
            Ammo += weapons;
            Wall = Math.Min(WallCapacity, Wall + repair);
            notes.Insert(0, "생산  통조림 +" + food + "  ·  무기 +" + weapons);
            if (ExpansionRemaining > 0 && --ExpansionRemaining == 0)
            {
                for (int i = 0; i < 5; i++) Slots.Add(new Slot());
                notes.Add("증축 완료 · 사업 칸 +5");
            }
        }

        private void Release(Slot slot)
        {
            slot.Assigned = 0;
            slot.Locked = false;
            slot.Remaining = Duration(slot.Kind.Value);
        }

        private double Draw()
        {
            randomState = unchecked(1664525u * randomState + 1013904223u);
            return randomState / 4294967296.0;
        }

        private void LosePerson()
        {
            int people = Workers + Soldiers;
            if (people == 0) return;
            int position = (int)(Draw() * people);
            bool worker = position < Workers;
            if (worker) Workers--;
            else { position -= Workers; Soldiers--; }
            foreach (var slot in Slots)
            {
                if (!slot.Kind.HasValue || slot.Assigned == 0 || (slot.Kind != Kind.Rescue) != worker) continue;
                if (position < slot.Assigned) { Release(slot); return; }
                position -= slot.Assigned;
            }
            if (worker)
            {
                if (ExpansionRemaining > 0 && position < 2) ExpansionRemaining = 0;
                return;
            }
            foreach (var enemy in Threats)
            {
                if (position < enemy.Assigned)
                {
                    enemy.Assigned--;
                    enemy.Engaged = Math.Min(enemy.Engaged, enemy.Assigned);
                    return;
                }
                position -= enemy.Assigned;
            }
        }

        private bool Combat(List<string> notes, out bool bossKilled)
        {
            bossKilled = false;
            int spent = Threats.Sum(e => e.Ammo);
            if (spent > Ammo) return Reject("생산 예정량보다 무기 예약이 많습니다. 사격량을 줄이세요.");
            Ammo -= spent;
            int kills = 0, damage = 0;
            foreach (var enemy in Threats)
            {
                if (enemy.Horizon) continue;
                enemy.Hp -= enemy.Ammo;
                enemy.Ammo = 0;
                if (enemy.Hp <= 0)
                {
                    kills++;
                    bossKilled |= enemy.Boss;
                    RaiseEpisode(EpisodeTrigger.EnemyKilled, enemy.Id);
                    continue;
                }
                enemy.Engaged = enemy.Assigned;
                if (enemy.Distance > 0 && --enemy.Distance == 0) RaiseEpisode(EpisodeTrigger.EnemyAtWall, enemy.Id);
                if (enemy.Distance == 0) damage += enemy.Hp;
            }
            Threats.RemoveAll(e => e.Hp <= 0);
            Wall = Math.Max(0, Wall - damage);
            notes.Add("사격 " + spent + "  ·  처치 " + kills + "  ·  " + (damage > 0 ? "벽 피격" : "벽 방어"));
            if (Wall == 0) { Lost = true; return true; }
            if (damage > 0 && Workers + Soldiers > 0 && Draw() < 0.25 * (WallCapacity - Wall) / WallCapacity)
            {
                LosePerson();
                RaiseEpisode(EpisodeTrigger.WallDeath, -1);
                notes.Add("벽 피격으로 1명 사망");
            }
            return true;
        }

        private void Feed(List<string> notes)
        {
            int mouths = Workers + Soldiers;
            int starvation = Math.Max(0, mouths - Food);
            Food = Math.Max(0, Food - mouths);
            notes.Add("식사  통조림 -" + (mouths - starvation));
            for (int i = 0; i < starvation; i++) LosePerson();
            if (starvation > 0)
            {
                RaiseEpisode(EpisodeTrigger.Starved, -1);
                notes.Add("식량 부족 · " + starvation + "명 사망");
            }
        }

        private bool Buy(int index, Kind kind, bool carry)
        {
            if (!HasPolicy(kind, 0)) return false;
            var old = Slots[index];
            int price = PurchasePrice(index, kind);
            if (price > Food) return false;
            Food -= price;
            EpisodePriceDiscount(index, kind, true);
            var card = NewCard(kind, EpisodeWorkshopDurBonus(index, kind, true));
            card.Generation = old.Generation + 1;
            if (old.Kind.HasValue) card.Auto = old.Auto;
            if (carry)
            {
                card.Assigned = old.Assigned;
                card.Locked = old.Locked;
                if (old.Locked) card.Remaining = old.Remaining;
            }
            Slots[index] = card;
            return true;
        }

        private bool FillOrders(List<string> notes)
        {
            int purchased = 0;
            for (int i = 0; i < Slots.Count; i++)
            {
                var slot = Slots[i];
                if (!slot.Ghost || slot.Order.HasValue || HasWorkshopEpisode(i)) continue;
                if (slot.Auto && Buy(i, slot.Kind.Value, true)) { purchased++; continue; }
                Release(slot);
                if (slot.Auto)
                {
                    slot.PurchaseFailed = true;
                    RaiseEpisode(EpisodeTrigger.PurchaseFailed, i);
                }
            }
            for (int i = 0; i < Slots.Count; i++)
            {
                var order = Slots[i].Order;
                if (!order.HasValue) continue;
                if (!Buy(i, order.Value, false))
                    return Reject("식사와 자동 재구매 후 통조림이 부족합니다. 구매 예약을 조정하세요.");
                purchased++;
            }
            if (purchased > 0) notes.Add("사업 카드 구매 " + purchased + "장");
            return true;
        }

        private void ApplyPolicy(List<string> notes)
        {
            Leadership += 3;
            if (!PendingPolicyKind.HasValue) return;
            var kind = PendingPolicyKind.Value;
            int tier = PendingPolicyTier;
            Leadership -= PolicyCost(kind, tier);
            policies[(int)kind, tier] = true;
            foreach (var card in Slots)
            {
                if (card.Kind != kind || card.Ghost) continue;
                if (tier == 2) { card.MaxDur += 2; card.Dur += 2; }
                if (tier == 1 && !card.Locked) card.Remaining = Duration(kind);
            }
            notes.Add("정책 개방 · " + PolicyName(kind,tier));
            PendingPolicyKind = null;
            PendingPolicyTier = -1;
        }

        private bool Advance()
        {
            var notes = new List<string>();
            ResolveDefaultEpisodes();
            Produce(notes);
            if (!Combat(notes, out bool bossKilled)) return false;
            if (!Lost)
            {
                Feed(notes);
                if (!FillOrders(notes)) return false;
                ApplyPolicy(notes);
                Won = bossKilled;
            }
            Report = Turn + "턴 결산\n" + string.Join("\n", notes);
            if (!Finished) { Turn++; Spawn(); }
            return true;
        }
    }
}
