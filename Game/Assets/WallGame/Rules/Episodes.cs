using System;
using System.Collections.Generic;
using UnityEngine;

namespace WallGame
{
    public enum EpisodeLocation { Slot, Threat, Wall, People }
    public enum EpisodeTrigger { Expired, PurchaseFailed, Trained, Rescued, EnemyKilled, EnemyAtWall, WallDeath, Starved }

    internal enum EpisodeAction { Pass, Ammo, WorkshopParts, Restore, Discount, LocalDiscount, Patch, Shorten, Output, Interrupt }

    [Serializable]
    internal sealed class EpisodeBook
    {
        public EpisodeEntry[] Episodes = Array.Empty<EpisodeEntry>();
    }

    [Serializable]
    internal sealed class EpisodeEntry
    {
        public string Title, Description, Trigger;
        public bool WorkshopOnly;
        public EpisodeOptionData[] Choices;
    }

    [Serializable]
    internal sealed class EpisodeOptionData
    {
        public string Label, Effect, Action, TargetKind;
        public int Cost, FoodCost, Amount;
    }

    public sealed class EpisodeChoice
    {
        public string Label { get; }
        public string Effect { get; }
        public int Cost { get; }
        public int FoodCost { get; }
        public int DurabilityGain => Action == EpisodeAction.WorkshopParts || Action == EpisodeAction.Patch ? Amount : 0;
        public int RestoredDurability => Action == EpisodeAction.Restore ? Amount : 0;

        internal EpisodeAction Action { get; }
        internal int Amount { get; }
        internal Kind? TargetKind { get; }
        internal bool MatchSourceKind { get; }

        internal EpisodeChoice(EpisodeOptionData data)
        {
            Label = data.Label;
            Effect = data.Effect;
            Cost = data.Cost;
            FoodCost = data.FoodCost;
            Amount = data.Amount;
            Action = (EpisodeAction)Enum.Parse(typeof(EpisodeAction), data.Action);
            MatchSourceKind = data.TargetKind == "Source";
            if (!string.IsNullOrEmpty(data.TargetKind) && !MatchSourceKind)
                TargetKind = (Kind)Enum.Parse(typeof(Kind), data.TargetKind);
        }
    }

    public sealed class Episode
    {
        public int Id { get; }
        public EpisodeTrigger Trigger { get; }
        public EpisodeLocation Location { get; }
        public int SourceId { get; }
        public int SourceDistance { get; }
        public Kind? SourceKind { get; }
        public string SourceName { get; }
        public string Title { get; }
        public string Description { get; }
        public EpisodeChoice[] Choices { get; }
        internal bool WorkshopOnly { get; }

        internal Episode(int id, EpisodeTrigger trigger, EpisodeLocation location, int sourceId,
            Kind? kind, string sourceName, int distance, EpisodeEntry definition)
        {
            Id = id;
            Trigger = trigger;
            Location = location;
            SourceId = sourceId;
            SourceKind = kind;
            SourceName = sourceName;
            SourceDistance = distance;
            Title = definition.Title;
            Description = definition.Description;
            WorkshopOnly = definition.WorkshopOnly;
            Choices = Array.ConvertAll(definition.Choices, option => new EpisodeChoice(option));
        }

        internal Episode(Episode original)
        {
            Id = original.Id;
            Trigger = original.Trigger;
            Location = original.Location;
            SourceId = original.SourceId;
            SourceKind = original.SourceKind;
            SourceName = original.SourceName;
            SourceDistance = original.SourceDistance;
            Title = original.Title;
            Description = original.Description;
            WorkshopOnly = original.WorkshopOnly;
            Choices = (EpisodeChoice[])original.Choices.Clone();
        }
    }

    public partial class Run
    {
        public List<Episode> Episodes { get; private set; } = new List<Episode>();
        private int episodeSerial;
        private int[] episodeCursors = new int[Enum.GetValues(typeof(EpisodeTrigger)).Length];
        private Dictionary<(int slot, Kind kind, EpisodeAction action), int> episodeBonuses =
            new Dictionary<(int, Kind, EpisodeAction), int>();

        private static readonly Lazy<EpisodeBook> episodeBook = new Lazy<EpisodeBook>(() =>
        {
            var asset = Resources.Load<TextAsset>("WallGame/Rules/episodes");
            if (asset == null) throw new InvalidOperationException("에피소드 목록을 찾을 수 없습니다.");
            return JsonUtility.FromJson<EpisodeBook>(asset.text);
        });

        internal void CopyEpisodeStateTo(Run copy)
        {
            copy.episodeSerial = episodeSerial;
            copy.episodeCursors = (int[])episodeCursors.Clone();
            copy.Episodes = Episodes.ConvertAll(ep => new Episode(ep));
            copy.episodeBonuses = new Dictionary<(int, Kind, EpisodeAction), int>(episodeBonuses);
        }

        private Slot EpisodeSlot(int index)
        {
            return index >= 0 && index < Slots.Count ? Slots[index] : null;
        }

        internal void RaiseEpisode(EpisodeTrigger trigger, int sourceId)
        {
            EpisodeLocation location;
            int distance = 0;
            Kind? kind = null;
            string name;
            switch (trigger)
            {
                case EpisodeTrigger.EnemyKilled:
                case EpisodeTrigger.EnemyAtWall:
                    location = EpisodeLocation.Threat;
                    var threat = Threats.Find(t => t.Id == sourceId);
                    if (threat == null) throw new InvalidOperationException("사라진 위협의 사건 위치를 찾을 수 없습니다.");
                    name = threat.Name;
                    distance = threat.Distance;
                    break;
                case EpisodeTrigger.WallDeath: location = EpisodeLocation.Wall; name = "방벽"; break;
                case EpisodeTrigger.Starved: location = EpisodeLocation.People; name = "배급소"; break;
                default:
                    location = EpisodeLocation.Slot;
                    kind = EpisodeSlot(sourceId)?.Kind;
                    if (!kind.HasValue) throw new InvalidOperationException("빈 사업 자리에는 사건을 만들 수 없습니다.");
                    name = CardName(kind.Value);
                    break;
            }

            bool workshop = trigger == EpisodeTrigger.Expired && kind == Kind.Workshop;
            var definitions = Array.FindAll(episodeBook.Value.Episodes,
                entry => entry.Trigger == trigger.ToString() && entry.WorkshopOnly == workshop);
            if (definitions.Length == 0) throw new InvalidOperationException("사건 계기에 해당하는 이야기가 없습니다: " + trigger);
            int variant = workshop ? 0 : episodeCursors[(int)trigger]++ % definitions.Length;
            Episodes.Add(new Episode(++episodeSerial, trigger, location, sourceId, kind, name, distance, definitions[variant]));
        }

        public bool HasWorkshopEpisode(int slot)
        {
            return Episodes.Exists(ep => ep.WorkshopOnly && ep.SourceId == slot);
        }

        // Explicit selection and an unopened report use exactly the same free outcome.
        internal void ResolveDefaultEpisodes()
        {
            foreach (var episode in Episodes)
                ApplyEpisodeChoice(episode, episode.Choices[0], -1);
            Episodes.Clear();
        }

        public List<int> EpisodeTargets(int episodeId, int choiceIndex)
        {
            var episode = Episodes.Find(ep => ep.Id == episodeId);
            if (episode == null || choiceIndex < 0 || choiceIndex >= episode.Choices.Length) return new List<int>();
            return FindEpisodeTargets(episode, episode.Choices[choiceIndex]);
        }

        private List<int> FindEpisodeTargets(Episode ep, EpisodeChoice choice)
        {
            var targets = new List<int>();
            var source = ep.Location == EpisodeLocation.Slot ? EpisodeSlot(ep.SourceId) : null;
            switch (choice.Action)
            {
                case EpisodeAction.Pass:
                case EpisodeAction.Ammo:
                    targets.Add(-1);
                    return targets;
                case EpisodeAction.WorkshopParts:
                    if (source != null && ReadBonus(ep.SourceId, Kind.Workshop, choice.Action, false) == 0)
                        targets.Add(-1);
                    return targets;
                case EpisodeAction.Restore:
                    if (source != null && source.Ghost && source.Kind == ep.SourceKind && source.MaxDur > 0)
                        targets.Add(-1);
                    return targets;
                case EpisodeAction.LocalDiscount:
                    if (source != null && source.Ghost && source.Kind == ep.SourceKind &&
                        EpisodePriceDiscount(ep.SourceId, source.Kind.Value, false) == 0 && Price(source.Kind.Value) > 1)
                        targets.Add(-1);
                    return targets;
            }

            Kind? targetKind = choice.MatchSourceKind ? ep.SourceKind : choice.TargetKind;
            for (int i = 0; i < Slots.Count; i++)
            {
                var slot = Slots[i];
                if (!targetKind.HasValue || slot == null || slot.Kind != targetKind) continue;
                Kind kind = targetKind.Value;
                switch (choice.Action)
                {
                    case EpisodeAction.Discount:
                        if (Price(kind) > 1 && EpisodePriceDiscount(i, kind, false) == 0) targets.Add(i);
                        break;
                    case EpisodeAction.Patch:
                        if (!slot.Ghost && slot.Dur < slot.MaxDur) targets.Add(i);
                        break;
                    case EpisodeAction.Shorten:
                        if (!slot.Ghost && Duration(kind) > 1 && ReadBonus(i, kind, choice.Action, false) == 0) targets.Add(i);
                        break;
                    case EpisodeAction.Output:
                        if (!slot.Ghost && ReadBonus(i, kind, choice.Action, false) == 0) targets.Add(i);
                        break;
                    case EpisodeAction.Interrupt:
                        if (!slot.Ghost && slot.Assigned > 0 && slot.Locked) targets.Add(i);
                        break;
                }
            }
            return targets;
        }

        private bool CheckEpisodeChoice(int id, int choiceIndex, ref int target, out Episode ep, out EpisodeChoice choice)
        {
            ep = Episodes.Find(pending => pending.Id == id);
            choice = null;
            if (Won || Lost || ep == null || choiceIndex < 0 || choiceIndex >= ep.Choices.Length) return false;
            choice = ep.Choices[choiceIndex];
            if (Leadership < choice.Cost || Food < choice.FoodCost) return false;
            var targets = FindEpisodeTargets(ep, choice);
            if (target == -1 && targets.Count == 1) target = targets[0];
            return targets.Contains(target);
        }

        public bool CanChooseEpisode(int id, int choiceIndex, int target = -1)
        {
            return CheckEpisodeChoice(id, choiceIndex, ref target, out _, out _);
        }

        public bool ChooseEpisode(int id, int choiceIndex, int target = -1)
        {
            if (!CheckEpisodeChoice(id, choiceIndex, ref target, out var ep, out var choice))
            {
                Error = "선택할 수 없습니다. 지도력, 통조림과 적용할 카드를 확인하세요.";
                return false;
            }
            Leadership -= choice.Cost;
            Food -= choice.FoodCost;
            ApplyEpisodeChoice(ep, choice, target);
            Episodes.Remove(ep);
            Error = "";
            RecheckPolicyBudget();
            return true;
        }

        private void ApplyEpisodeChoice(Episode ep, EpisodeChoice choice, int target)
        {
            int index = target >= 0 ? target : ep.SourceId;
            var slot = EpisodeSlot(index);
            switch (choice.Action)
            {
                case EpisodeAction.Pass:
                    return;
                case EpisodeAction.Ammo:
                    Ammo += choice.Amount;
                    return;
                case EpisodeAction.WorkshopParts:
                    episodeBonuses[(ep.SourceId, Kind.Workshop, EpisodeAction.WorkshopParts)] = choice.Amount;
                    return;
                case EpisodeAction.Restore:
                    slot.Dur = Math.Min(slot.MaxDur, choice.Amount);
                    slot.Order = null;
                    slot.PurchaseFailed = false;
                    slot.Assigned = 0;
                    slot.Locked = false;
                    slot.Remaining = Duration(slot.Kind.Value);
                    return;
                case EpisodeAction.Discount:
                case EpisodeAction.LocalDiscount:
                    episodeBonuses[(index, slot.Kind.Value, EpisodeAction.Discount)] = choice.Amount;
                    return;
                case EpisodeAction.Patch:
                    slot.Dur = Math.Min(slot.MaxDur, slot.Dur + choice.Amount);
                    return;
                case EpisodeAction.Interrupt:
                    slot.Assigned = 0;
                    slot.Locked = false;
                    slot.Remaining = Duration(slot.Kind.Value);
                    return;
                case EpisodeAction.Shorten:
                case EpisodeAction.Output:
                    episodeBonuses[(index, slot.Kind.Value, choice.Action)] = choice.Amount;
                    return;
            }
        }

        private int ReadBonus(int index, Kind kind, EpisodeAction action, bool consume)
        {
            var key = (index, kind, action);
            if (!episodeBonuses.TryGetValue(key, out int value)) return 0;
            if (consume) episodeBonuses.Remove(key);
            return value;
        }

        public int EpisodeYieldBonus(int slot, bool consume)
        {
            var kind = EpisodeSlot(slot)?.Kind;
            return kind.HasValue ? ReadBonus(slot, kind.Value, EpisodeAction.Output, consume) : 0;
        }

        public int EpisodeDurationDiscount(int slot, bool consume)
        {
            var kind = EpisodeSlot(slot)?.Kind;
            return kind.HasValue ? ReadBonus(slot, kind.Value, EpisodeAction.Shorten, consume) : 0;
        }

        public int EpisodePriceDiscount(int slot, Kind type, bool consume)
        {
            return ReadBonus(slot, type, EpisodeAction.Discount, consume);
        }

        public int EpisodeWorkshopDurBonus(int slot, Kind type, bool consume)
        {
            return ReadBonus(slot, type, EpisodeAction.WorkshopParts, consume);
        }
    }
}
