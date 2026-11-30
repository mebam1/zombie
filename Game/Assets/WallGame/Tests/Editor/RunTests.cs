using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace WallGame.Tests
{
    public class RunTests
    {
        [Test]
        public void FirstTurnForecastKeepsTheBoardIntactAndMatchesSettlement()
        {
            var run = new Run();
            Assert.That(run.Turn, Is.EqualTo(1));
            Assert.That(run.Slots.Count, Is.EqualTo(10));
            Assert.That(run.FreeWorkers, Is.EqualTo(5));
            Assert.That(run.FreeSoldiers, Is.EqualTo(2));
            var enemy = run.Threats.Single(t => !t.Horizon);
            var horizon = run.Threats.Single(t => t.Horizon);
            Assert.That(enemy.Distance, Is.EqualTo(3));
            Assert.That(horizon.Hp, Is.EqualTo(6));
            Assert.That(run.AssignSoldier(horizon.Id, 1), Is.False);
            Assert.That(run.AssignSoldier(enemy.Id, 1), Is.True);
            Assert.That(run.AssignAmmo(enemy.Id, 1), Is.True);
            Assert.That(run.AssignAmmo(enemy.Id, 1), Is.True);

            var next = run.Forecast();
            Assert.That(run.Turn, Is.EqualTo(1));
            Assert.That(run.Episodes, Is.Empty);
            Assert.That(enemy.Hp, Is.EqualTo(2));
            Assert.That(next.Food, Is.EqualTo(9));
            Assert.That(next.Ammo, Is.Zero);
            Assert.That(next.Leadership, Is.EqualTo(3));
            Assert.That(next.FreeSoldiers, Is.EqualTo(2));
            Assert.That(next.Episodes.Single().Trigger, Is.EqualTo(EpisodeTrigger.EnemyKilled));
            Assert.That(run.EndTurn(), Is.True, run.Error);
            Assert.That(Snapshot(run), Is.EqualTo(Snapshot(next)));
        }

        [Test]
        public void ShortfallLeavesTheTurnUncommittedAndCanBeCorrected()
        {
            var run = new Run { Ammo = 0 };
            var enemy = run.Threats.First(t => !t.Horizon);
            Assert.That(run.AssignSoldier(enemy.Id, 1), Is.True);
            Assert.That(run.AssignAmmo(enemy.Id, 1), Is.False);
            Assert.That(run.AssignSlot(2, 1), Is.True);
            Assert.That(run.AssignAmmo(enemy.Id, 1), Is.True);
            Assert.That(run.AssignAmmo(enemy.Id, 1), Is.True);
            Assert.That(run.AssignSlot(2, -1), Is.True);
            var before = Snapshot(run);
            Assert.That(run.Forecast().Error, Is.Not.Empty);
            Assert.That(run.EndTurn(), Is.False);
            Assert.That(Snapshot(run), Is.EqualTo(before));
            Assert.That(run.AssignSlot(2, 1), Is.True);
            Assert.That(run.EndTurn(), Is.True, run.Error);
        }

        [Test]
        public void PartsChoiceDisplacesExpensivePolicyAndStacksWithMaintenanceOnce()
        {
            var run = new Run { Food = 32, Leadership = 3 };
            run.Slots[2].Dur = 1;
            Assert.That(run.ChoosePolicy(Kind.Workshop, 0), Is.True);
            Assert.That(run.AssignSlot(2, 1), Is.True);
            Assert.That(run.EndTurn(), Is.True);
            Assert.That(run.Slots[2].Ghost, Is.True);
            Assert.That(run.Slots[2].PurchaseFailed, Is.False);
            Assert.That(run.Slots[2].Assigned, Is.Zero);
            Assert.That(run.HasPolicy(Kind.Workshop, 0), Is.True);

            var stopped = run.Episodes.Single(e => e.Title == "멈춘 공방");
            run.Leadership = 7;
            Assert.That(run.ChoosePolicy(Kind.Workshop, 1), Is.True);
            Assert.That(run.ChooseEpisode(stopped.Id, 1), Is.True);
            Assert.That(run.PolicyStatus(Kind.Workshop, 1), Is.EqualTo("unaffordable"));
            Assert.That(run.PendingPolicyKind, Is.Null);
            Assert.That(run.ChoosePolicy(Kind.Workshop, 2), Is.True);
            Assert.That(run.EndTurn(), Is.True, run.Error);
            Assert.That(run.Leadership, Is.Zero);
            Assert.That(run.Slots[2].Dur, Is.EqualTo(10));
            Assert.That(run.Slots[2].MaxDur, Is.EqualTo(10));
            Assert.That(run.Slots[2].Generation, Is.EqualTo(2));
            Assert.That(run.PurchasedDurability(2, Kind.Workshop), Is.EqualTo(8));
        }

        [Test]
        public void ExpiryIsMarkedAsFailedOnlyWhenAnAutomaticPurchaseWasAttempted()
        {
            // Production gives twelve cans. Feeding nine people leaves three for a four-can card.
            var run = new Run { Food = 0, Soldiers = 4 };
            run.Slots[0].Dur = 1;
            run.Slots[1].Dur = 1;
            Assert.That(run.ToggleAuto(1), Is.True);
            Assert.That(run.AssignSlot(0, 1), Is.True);
            Assert.That(run.AssignSlot(1, 1), Is.True);
            Assert.That(run.EndTurn(), Is.True, run.Error);
            Assert.That(run.Slots[0].Ghost, Is.True);
            Assert.That(run.Slots[0].PurchaseFailed, Is.True);
            Assert.That(run.Slots[1].Ghost, Is.True);
            Assert.That(run.Slots[1].PurchaseFailed, Is.False);
        }

        [Test]
        public void UnopenedWorkshopProvidesAmmoBeforeTheShot()
        {
            var run = new Run { Ammo = 0 };
            run.Slots[2].Dur = 1;
            Assert.That(run.AssignSlot(2, 1), Is.True);
            Assert.That(run.EndTurn(), Is.True);
            Assert.That(run.Ammo, Is.EqualTo(2));
            Assert.That(run.AvailableAmmo, Is.EqualTo(4));
            Assert.That(run.Episodes.Count, Is.EqualTo(1));
            var target = run.Threats.Single(t => !t.Horizon && t.Hp == 6);
            Assert.That(run.AssignSoldier(target.Id, 1), Is.True);
            for (int i = 0; i < 4; i++) Assert.That(run.AssignAmmo(target.Id, 1), Is.True);
            Assert.That(run.EndTurn(), Is.True, run.Error);
            Assert.That(run.Threats.Single(t => t.Id == target.Id).Hp, Is.EqualTo(2));
            Assert.That(run.Ammo, Is.Zero);
        }

        [Test]
        public void ConstructionCommitsTwoWorkersAndAddsOneRowAfterTwoDays()
        {
            var run = new Run();
            Assert.That(run.StartExpansion(), Is.True);
            Assert.That(run.StartExpansion(), Is.False);
            Assert.That(run.FreeWorkers, Is.EqualTo(3));
            Assert.That(run.Food, Is.EqualTo(4));
            Assert.That(run.AssignSlot(0, 1), Is.True);
            Assert.That(run.AssignSlot(1, 1), Is.True);
            Assert.That(run.EndTurn(), Is.True);
            Assert.That(run.Slots.Count, Is.EqualTo(10));
            Assert.That(run.EndTurn(), Is.True);
            Assert.That(run.Slots.Count, Is.EqualTo(15));
            Assert.That(run.FreeWorkers, Is.EqualTo(3));
        }

        [Test]
        public void UnstaffedBaseLosesAndRepeatedForecastsDoNotAdvanceRandomness()
        {
            var run = new Run();
            var twin = new Run();
            for (int day = 0; day < 40 && !run.Lost; day++)
            {
                var first = run.Forecast();
                var second = run.Forecast();
                Assert.That(Snapshot(first), Is.EqualTo(Snapshot(second)));
                Assert.That(run.EndTurn(), Is.True);
                Assert.That(twin.EndTurn(), Is.True);
                Assert.That(Snapshot(run), Is.EqualTo(Snapshot(twin)));
                Assert.That(Snapshot(run), Is.EqualTo(Snapshot(first)));
            }
            Assert.That(run.Lost, Is.True);
            Assert.That(run.Wall, Is.Zero);
            Assert.That(run.EndTurn(), Is.False);
            Assert.That(new Run().Turn, Is.EqualTo(1));
        }

        private static string Snapshot(Run run)
        {
            var stocks = new[] { run.Turn, run.Workers, run.Soldiers, run.FreeWorkers, run.FreeSoldiers,
                run.Food, run.Ammo, run.Wall, run.Leadership, run.ExpansionRemaining };
            var slots = run.Slots.Select(s => $"{s.Kind},{s.Dur},{s.MaxDur},{s.Assigned},{s.Remaining},{s.Order},{s.Generation}");
            var enemies = run.Threats.Select(t => $"{t.Id},{t.Hp},{t.Assigned},{t.Engaged},{t.Ammo},{t.Distance},{t.Horizon}");
            var events = run.Episodes.Select(e => $"{e.Id},{e.Trigger},{e.SourceId},{e.Title}");
            return string.Join(",", stocks) + "|" + string.Join(";", slots) + "|" +
                string.Join(";", enemies) + "|" + string.Join(";", events);
        }

        [TestCase(28)]
        [TestCase(31)]
        public void FirstActCanBeWonThroughPlayerCommands(int finalShotTurn)
        {
            var run = new Run();
            var seen = new Dictionary<int,int>();
            for (int day = 1; day <= 40 && !run.Won && !run.Lost; day++)
            {
                foreach (var threat in run.Threats) seen[threat.Id] = threat.MaxHp;
                if (day == 22) Assert.That(run.Threats.Single(t => t.Boss).Horizon, Is.True);
                if (day == 28) Assert.That(run.Threats.Single(t => t.Boss).Distance, Is.EqualTo(3));
                if (day == 29) Assert.That(run.Threats.Any(t => t.Id >= 26 && t.Distance == 3), Is.True);

                ResolveEventsAndPlanPolicy(run);
                StaffAndBuy(run, day, finalShotTurn);
                Assert.That(run.EndTurn(), Is.True, run.Error);
                Assert.That(run.FreeSoldiers, Is.GreaterThanOrEqualTo(0));
                Assert.That(run.FreeWorkers, Is.GreaterThanOrEqualTo(0));
            }
            Assert.That(run.Won, Is.True, run.Report);
            Assert.That(run.Turn, Is.EqualTo(finalShotTurn));
            Assert.That(run.Wall, Is.GreaterThan(0));
            Assert.That(seen.Where(x => x.Key < 26).Sum(x => x.Value), Is.EqualTo(168));
        }

        private static void ResolveEventsAndPlanPolicy(Run run)
        {
            foreach (var ep in run.Episodes.ToArray())
            {
                bool restore = ep.Title == "멈춘 공방" && run.Leadership >= 3 && run.Food < 19;
                Assert.That(run.ChooseEpisode(ep.Id, restore ? 2 : 0), Is.True);
            }
            if (run.PolicyStatus(Kind.Workshop, 1) == "available")
            {
                run.ChoosePolicy(Kind.Workshop, 1);
                return;
            }
            var priorities = new[] { (Kind.Workshop, 0), (Kind.Rescue, 0), (Kind.Provision, 1),
                (Kind.Repair, 0), (Kind.Training, 1) };
            foreach (var (kind, tier) in priorities)
            {
                if (run.PolicyStatus(kind, tier) != "available") continue;
                run.ChoosePolicy(kind, tier);
                break;
            }
        }

        private static void StaffAndBuy(Run run, int day, int finalShotTurn)
        {
            for (int i = 0; i < run.Slots.Count; i++)
            {
                var card = run.Slots[i];
                if (!card.Locked && card.Assigned > 0) run.AssignSlot(i, -1);
            }

            bool defenseNeedsSoldier = run.Threats.Any(t => !t.Horizon && t.Distance <= 1 &&
                t.Need > run.FreeSoldiers - 1 && !t.Boss);
            if (day <= 17 && run.FreeSoldiers > 0 && !defenseNeedsSoldier) StaffFirst(run, Kind.Rescue);
            if (day >= 6 && day % 6 == 0 && run.Soldiers < 7 && run.Workers >= 5) StaffFirst(run, Kind.Training);
            if (run.Slots.Count == 10 && run.Slots.All(s => s.Kind.HasValue) && run.Food >= 20 && run.FreeWorkers >= 5)
                run.StartExpansion();

            int pantry = run.Food - run.Workers - run.Soldiers;
            for (int i = 0; i < run.Slots.Count && pantry < 19; i++)
                if (run.Slots[i].Kind == Kind.Provision && run.AssignSlot(i, 1)) pantry += run.Yield(Kind.Provision);
            if (run.Wall < 21) StaffFirst(run, Kind.Repair);
            for (int i = 0; i < run.Slots.Count; i++)
                if (run.Slots[i].Kind == Kind.Workshop) run.AssignSlot(i, 1);
            for (int i = 0; i < run.Slots.Count; i++)
                if (run.Slots[i].Kind == Kind.Provision && run.Slots[i].Assigned == 0) run.AssignSlot(i, 1);

            var approaching = run.Threats.Where(t => !t.Horizon).OrderBy(t => t.Distance)
                .ThenByDescending(t => t.Boss).ThenBy(t => t.Hp);
            foreach (var threat in approaching)
            {
                if (threat.Need - threat.Assigned > run.FreeSoldiers || run.AvailableAmmo < 1) continue;
                while (threat.Assigned < threat.Need && run.AssignSoldier(threat.Id, 1)) { }
                int shots = threat.Hp - (threat.Boss && day < finalShotTurn ? 1 : 0);
                while (threat.Ammo < shots && run.AssignAmmo(threat.Id, 1)) { }
            }

            int open = run.Slots.FindIndex(s => !s.Kind.HasValue);
            if (open >= 0 && day % 2 == 0 && pantry > 6)
            {
                Kind shop = run.Slots.Count(s => s.Kind == Kind.Provision) < 3 ? Kind.Provision :
                    run.Slots.Count(s => s.Kind == Kind.Workshop) < 4 ? Kind.Workshop : Kind.Provision;
                run.Order(open, shop);
            }
        }

        private static void StaffFirst(Run run, Kind kind)
        {
            int index = run.Slots.FindIndex(s => s.Kind == kind && !s.Ghost && !s.Locked && s.Assigned == 0);
            if (index >= 0) run.AssignSlot(index, 1);
        }
    }
}
