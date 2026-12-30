using System.Collections.Generic;
using CoOpHorror.Localization;
using CoOpHorror.Map;
using CoOpHorror.UI;
using Unity.Netcode;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // What a run owes and is owed between stages (v0.27): the electricity bill, the product put by, the cursed
    // capsule and the job from the shop's board. Host writes; Carry hands it over the restart between two stages.
    public sealed partial class StageDirector
    {
        public struct Ledger
        {
            public int Owed;
            public Contract Contract;
            public bool Cursed;
            public ShopKeep Keep;
        }
        public static Ledger Carry;

        // ---------- the electricity bill (H1) ----------

        // Set against what the maps really leave over (100 maps per stage, exchanged at $1 for 5 W): a fifth of the
        // spare power or less, which is always 40 % of the map (StageCurve). A team that only fills the transmitter
        // owes, one that brings home a quarter of the spare power has paid, and from there on every watt is for the
        // shop: half of it buys two or three things (2026-12-30 우성: a reason to stay past the goal).
        private static readonly int[] Bills = { 50, 55, 65, 75, 90, 100, 110, 130, 150 };
        public const float BillGrowth = 1.15f;          // every stage past the table, to the nearest BillStep
        public const int BillStep = 5;
        public const int UnpaidShelf = 3;               // goods on the counter for a team in debt

        public static int BillFor(int stage)
        {
            stage = Mathf.Max(1, stage);
            var bill = Bills[Mathf.Min(stage, Bills.Length) - 1];
            for (var s = Bills.Length + 1; s <= stage; s++) bill = Mathf.RoundToInt(bill * BillGrowth / BillStep) * BillStep;
            return bill;
        }

        public readonly NetworkVariable<int> Owed = new(0);          // unpaid so far, added to the next bill
        public readonly NetworkVariable<int> Bill = new(0);          // this visit's, the old debt included
        public int BillDue => BillFor(Level.Value) + Owed.Value;     // what this stage will be charged (the ship's screen says so)
        public bool BillPaid => Owed.Value == 0;

        // Host, on arrival in the shop, after the rescue fees. All or nothing: a team that cannot pay keeps its
        // money, finds three goods on the counter and owes the lot next time.
        public void ServerPayBill()
        {
            if (!IsServer) return;
            Bill.Value = BillDue;
            Owed.Value = ServerSpend(Bill.Value) ? 0 : Bill.Value;
            Debug.Log($"[ElecMole] Electricity bill ${Bill.Value}: {(BillPaid ? "paid" : "unpaid")}, ${Money.Value} left");
        }

        // ---------- put by (H2) ----------

        public const int KeepPrice = 5;
        public readonly NetworkVariable<ShopKeep> Kept = new();

        // ---------- the cursed capsule (H4) ----------

        public readonly NetworkVariable<bool> CurseNext = new(false);   // drawn in this shop: the next stage is cursed
        public readonly NetworkVariable<bool> Cursed = new(false);      // this stage: one more creature, spare power worth double

        public void ServerCurse()
        {
            if (IsServer) CurseNext.Value = true;
        }

        // ---------- the job (D10) ----------

        public readonly NetworkVariable<Contract> Job = new();       // this stage's
        public readonly NetworkVariable<Contract> NextJob = new();   // picked in this shop
        private readonly HashSet<ulong> counted = new();
        private bool goalSet;

        private void OnJobChanged(Contract before, Contract now)
        {
            if (!now.On || before.Kind != now.Kind || (before.Count == now.Count && before.State == now.State) || now.Count < before.Count) return;
            ItemHud.Notice(now.Status, now.State == ContractState.Failed, 3f);
        }

        private bool Working(ContractKind kind) => IsServer && IsSpawned && Job.Value.Kind == kind && Job.Value.State == ContractState.Open && Phase.Value is StagePhase.Exploring or StagePhase.Launching;

        private void ServerJobCount(int count)
        {
            var job = Job.Value;
            job.Count = (byte)Mathf.Min(count, job.Goal);
            if (job.Goal > 0 && job.Count >= job.Goal) job.State = ContractState.Done;
            Job.Value = job;
        }

        private void ServerJobEnd(ContractState state)
        {
            var job = Job.Value;
            job.State = state;
            Job.Value = job;
        }

        // Host: a nose emptied this appliance (each one counts once, however often it is filled again).
        public void ServerEmptied(Appliance a)
        {
            if (Working(ContractKind.Drain) && a.NameKey == Job.Value.ItemKey && counted.Add(a.NetworkObjectId)) ServerJobCount(Job.Value.Count + 1);
        }

        // Host: the job at hand counts this one, so no creature may drink it dry.
        public bool JobNeeds(Appliance a) => Working(ContractKind.Drain) && a.NameKey == Job.Value.ItemKey;

        public void ServerCreatureDown()
        {
            if (Working(ContractKind.Kill)) ServerJobCount(Job.Value.Count + 1);
        }

        public void ServerPlayerDown()
        {
            if (Working(ContractKind.Alive)) ServerJobEnd(ContractState.Failed);
        }

        public void ServerBreakerOn()
        {
            if (Working(ContractKind.Breakers)) ServerJobCount(BreakerPanel.LitCount);
        }

        private void ServerTickJob()
        {
            var job = Job.Value;
            if (!job.On || job.State != ContractState.Open) return;
            if (!goalSet && StageMap.Instance != null && StageMap.Instance.IsSpawned && StageMap.Instance.Built != null)
            {
                // what the map really holds (three of the appliance as a rule, every breaker there is)
                goalSet = true;
                if (job.Kind == ContractKind.Breakers)
                {
                    var panels = 0;   // (the last map's are still in the list for a frame)
                    foreach (var b in BreakerPanel.All) if (b != null && b.IsSpawned) panels++;
                    job.Goal = (byte)Mathf.Clamp(panels, 1, 99);
                }
                else if (job.Kind == ContractKind.Drain)
                {
                    var there = 0;
                    var key = job.ItemKey;
                    foreach (var a in Appliance.All) if (a != null && a.IsSpawned && a.NameKey == key) there++;
                    job.Goal = (byte)Mathf.Clamp(there, 1, Contract.DrainGoal);
                }
                Job.Value = job;
            }
            if (Working(ContractKind.Early) && Tier >= 3) ServerJobEnd(ContractState.Failed);
        }

        // Host, as the ship leaves: what was only a question of getting out is settled now, and it pays.
        private void ServerSettleJob()
        {
            var job = Job.Value;
            if (!job.On) return;
            if (job.State == ContractState.Open)
            {
                var done = job.Kind switch { ContractKind.Early => true, ContractKind.Alive => leftBehind.Count == 0, _ => false };
                ServerJobEnd(done ? ContractState.Done : ContractState.Failed);
            }
            if (Job.Value.State == ContractState.Done) ServerAddMoney(job.Reward);
            Debug.Log($"[ElecMole] Job {job.Kind}: {Job.Value.State}");
        }

        // ---------- the restart between two stages ----------

        private void ServerReadCarry()
        {
            Owed.Value = Mathf.Max(0, Carry.Owed);
            Bill.Value = 0;
            Kept.Value = Carry.Keep;
            Cursed.Value = Carry.Cursed;
            CurseNext.Value = false;
            Job.Value = Carry.Contract;
            NextJob.Value = default;
            counted.Clear();
            goalSet = false;
            Carry = default;
        }

        // Host, the depart button: for the next StageDirector and the next StageMap.
        public void ServerHandOver()
        {
            Carry = new Ledger { Owed = Owed.Value, Contract = NextJob.Value, Cursed = CurseNext.Value, Keep = Kept.Value };
            StageMap.NextWanted = NextJob.Value.Kind == ContractKind.Drain ? NextJob.Value.Item + 1 : 0;
            StageMap.NextNeedsLamps = NextJob.Value.Kind == ContractKind.Breakers;
            StageMap.NextExtra = CurseNext.Value;
        }
    }
}
