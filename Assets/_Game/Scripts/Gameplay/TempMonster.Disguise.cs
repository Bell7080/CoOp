using System.Collections.Generic;
using CoOpHorror.Map;
using CoOpHorror.Player;
using Unity.Netcode;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // What the fan crawler hides as. Besides the plain desk fan (DisguiseVisual of its prefab) it can pose as one of
    // the map's big appliances (BigWatts and up): the item's own prefab, model and colliders, name and watts, with
    // every network part taken out - so what it is solid as is exactly what it looks like. What gives it away: its
    // cord lies there with the plug out (WallCord), it breathes every 20 to 40 seconds, and the multimeter reads ???.
    public sealed partial class TempMonster
    {
        public const int BigWatts = 180;     // the stronger medium appliances and everything larger (AppliancePower)

        public readonly NetworkVariable<int> PoseItem = new(-1);   // index in MapLibrary.Items, or -1: the desk fan (set by the host before it spawns)
        private int builtPose = -1;
        private GameObject plainDisguise;
        private string poseName;
        private int poseWatts;

        private string DisguiseNameKey => poseName ?? "appliance.fan";
        private int DisguiseShownWatts => poseName != null ? poseWatts : DisguiseWatts;
        // Its share of the clip: how far through a breath it is (0: still).
        public float Breath { get; private set; }

        // Every peer, on spawning.
        private void BuildPose()
        {
            var library = StageMap.Instance != null ? StageMap.Instance.Library : null;
            var index = PoseItem.Value;
            if (!StartsDisguised || index < 0 || index == builtPose || library == null || index >= library.Items.Length) return;
            var entry = library.Items[index];
            if (entry?.Prefab == null || !entry.Prefab.TryGetComponent<Appliance>(out var real)) return;
            builtPose = index;
            if (plainDisguise == null) plainDisguise = DisguiseVisual;
            plainDisguise.SetActive(false);
            // copied asleep: none of the appliance's own scripts ever wakes up
            var holder = new GameObject("Pose");
            holder.SetActive(false);
            holder.transform.SetParent(transform, false);
            var copy = Instantiate(entry.Prefab, holder.transform, false);
            copy.name = "Looks";
            copy.transform.localPosition = Vector3.zero;
            copy.transform.localRotation = Quaternion.identity;
            foreach (var part in copy.GetComponentsInChildren<Unity.Netcode.Components.NetworkRigidbodyBase>(true)) DestroyImmediate(part); // (these need the next ones)
            foreach (var part in copy.GetComponentsInChildren<NetworkBehaviour>(true)) DestroyImmediate(part);
            foreach (var part in copy.GetComponentsInChildren<MonoBehaviour>(true)) if (part != null && part is not Unity.Netcode.NetworkObject) DestroyImmediate(part);
            foreach (var part in copy.GetComponentsInChildren<NetworkObject>(true)) DestroyImmediate(part);
            foreach (var part in copy.GetComponentsInChildren<Rigidbody>(true)) DestroyImmediate(part);
            foreach (var c in copy.GetComponentsInChildren<Collider>(true)) if (c.isTrigger) DestroyImmediate(c);
            poseName = real.NameKey;
            poseWatts = entry.Watts;
            DisguiseVisual = holder;
            WallCord.LayLoose(holder.transform, transform);
            RefreshColliders();
        }

        // Every peer, disguised: a slow swell and back, every 20-40 s (the same moment for everyone).
        private void UpdateDisguiseBreath()
        {
            if (Kind != CreatureKind.FanCrawler || DisguiseVisual == null) return;
            var was = Breath;
            Breath = 0f;
            if (IsSpawned && Mode.Value == CreatureMode.Disguised)
            {
                var beat = 20f + NetworkObjectId * 7 % 21;
                var t = (float)(NetTime % beat);
                if (t < 2.4f) Breath = Mathf.Sin(t / 2.4f * Mathf.PI);
            }
            if (Breath <= 0f && was <= 0f) return;
            if (!breathRestKnown) { breathRest = DisguiseVisual.transform.localScale; breathRestKnown = true; }
            DisguiseVisual.transform.localScale = Vector3.Scale(breathRest, new Vector3(1f + 0.012f * Breath, 1f + 0.022f * Breath, 1f + 0.012f * Breath));
        }

        private Vector3 breathRest;
        private bool breathRestKnown;
    }
}
