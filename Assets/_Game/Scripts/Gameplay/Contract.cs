using System;
using CoOpHorror.Localization;
using CoOpHorror.Map;
using Unity.Netcode;

namespace CoOpHorror.Gameplay
{
    // Serialized and sent over the network: only append.
    public enum ContractKind : byte { None, Drain, Alive, Kill, Early, Breakers }
    public enum ContractState : byte { Open, Done, Failed }

    // A job for one stage (v0.27): picked from the board in the shop, done (or not) on the next map, paid when the
    // ship takes off.
    public struct Contract : INetworkSerializable, IEquatable<Contract>
    {
        public const byte DrainGoal = 3;

        public ContractKind Kind;
        public byte Item;        // Drain: which appliance (its place in MapLibrary.Items)
        public byte Count, Goal;
        public byte Reward;
        public ContractState State;

        public bool On => Kind != ContractKind.None;

        public static Contract Make(ContractKind kind, byte item = 0) => new()
        {
            Kind = kind, Item = item, Goal = kind switch { ContractKind.Drain => DrainGoal, ContractKind.Kill => 1, _ => 0 },
            Reward = kind switch { ContractKind.Drain => 30, ContractKind.Alive => 25, ContractKind.Kill => 50, ContractKind.Early => 40, ContractKind.Breakers => 20, _ => 0 },
        };

        public string ItemKey
        {
            get
            {
                var items = StageMap.Instance != null && StageMap.Instance.Library != null ? StageMap.Instance.Library.Items : null;
                if (Kind != ContractKind.Drain || items == null || Item >= items.Length || items[Item]?.Prefab == null) return string.Empty;
                return items[Item].Prefab.TryGetComponent<Appliance>(out var a) ? a.NameKey : string.Empty;
            }
        }

        public string Text => GameText.Format("contract." + Kind, Kind == ContractKind.Drain ? GameText.Get(ItemKey) : string.Empty, Goal > 0 ? Goal : DrainGoal);

        // ... and how far it has come.
        public string Status => State switch
        {
            ContractState.Done => GameText.Format("contract.done", Text, Reward),
            ContractState.Failed => GameText.Format("contract.failed", Text),
            _ => Text + (Goal > 1 ? "  " + Count + "/" + Goal : string.Empty),
        };

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Kind);
            serializer.SerializeValue(ref Item);
            serializer.SerializeValue(ref Count);
            serializer.SerializeValue(ref Goal);
            serializer.SerializeValue(ref Reward);
            serializer.SerializeValue(ref State);
        }

        public bool Equals(Contract o) => Kind == o.Kind && Item == o.Item && Count == o.Count && Goal == o.Goal && Reward == o.Reward && State == o.State;
        public override bool Equals(object obj) => obj is Contract o && Equals(o);
        public override int GetHashCode() => HashCode.Combine(Kind, Item, Count, Goal, Reward, State);
    }

    // One product put by until the next shop, at the price it had.
    public struct ShopKeep : INetworkSerializable, IEquatable<ShopKeep>
    {
        public bool On;
        public ShopGood Good;
        public byte Percent, Sale;
        public sbyte Stock;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref On);
            serializer.SerializeValue(ref Good);
            serializer.SerializeValue(ref Percent);
            serializer.SerializeValue(ref Sale);
            serializer.SerializeValue(ref Stock);
        }

        public bool Equals(ShopKeep o) => On == o.On && Good == o.Good && Percent == o.Percent && Sale == o.Sale && Stock == o.Stock;
        public override bool Equals(object obj) => obj is ShopKeep o && Equals(o);
        public override int GetHashCode() => HashCode.Combine(On, Good, Percent, Sale, Stock);
    }
}
