using System;
using UnityEngine;

namespace WallGame
{
    public enum Kind { Provision, Workshop, Repair, Training, Rescue }

    [Serializable] internal class BusinessDef
    {
        public string name;
        public int price, dur, duration, yieldBase, yieldUp;
    }

    [Serializable] internal class PolicyDef
    {
        public string name;
        public int cost;
    }

    [Serializable] internal class WaveDef
    {
        public string name;
        public int arrive, need, hp, preview, range;
        public bool boss;
    }

    internal static class RuleBook
    {
        [Serializable] private class Table<T> { public T[] rows; }
        internal static readonly BusinessDef[] Cards = Load<BusinessDef>("business");
        internal static readonly PolicyDef[] Policies = Load<PolicyDef>("policies");
        internal static readonly WaveDef[] Deck = Load<WaveDef>("deck");

        private static T[] Load<T>(string name)
        {
            var asset = Resources.Load<TextAsset>("WallGame/Rules/" + name);
            if (asset == null) throw new InvalidOperationException("게임 규칙 표를 찾지 못했습니다: " + name);
            return JsonUtility.FromJson<Table<T>>(asset.text).rows;
        }
    }

    public sealed class Slot
    {
        public Kind? Kind, Order;
        public int Dur, MaxDur, Assigned, Remaining, Generation;
        public bool Locked, Auto, PurchaseFailed;
        public bool Ghost => Kind.HasValue && Dur <= 0;
        internal Slot Copy() => (Slot)MemberwiseClone();
    }

    public sealed class Threat
    {
        public int Id, Need, Hp, MaxHp, Assigned, Engaged, Ammo, Distance, EntryTurn, EntryRange;
        public bool Horizon, Boss;
        public string Name;
        internal Threat Copy() => (Threat)MemberwiseClone();
    }
}
