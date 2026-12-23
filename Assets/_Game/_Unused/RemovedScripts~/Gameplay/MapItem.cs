using CoOpHorror.Localization;
using CoOpHorror.Map;
using CoOpHorror.Player;
using UnityEngine;

namespace CoOpHorror.Gameplay
{
    // The ship's lost generator crank handle, lying in a far room: carried in the current like a body (left
    // button) to the CrankSocket in the ship, which takes it. It cannot be lost: down a hole or outside the
    // walls it turns up again where it lay (host).
    public sealed class MapItem : Grabbable
    {
        public const float LostBelow = -2f;        // metres under the floor
        public const float LostSeconds = 1.5f;     // ... or this long outside every room

        public string NameKey = "item.crank";
        public string InfoKey = "item.crankInfo";

        public static MapItem Instance { get; private set; }
        public Vector3 Home { get; private set; }

        private float lost;

        public override string DisplayName => GameText.Get(NameKey);
        public override string HoverInfo(PlayerInteractor who) => GameText.Get(NameKey) + "\n" + GameText.Get(InfoKey);
        protected override Vector3 BeamTargetLocal => Vector3.zero;

        protected override void Awake()
        {
            base.Awake();
            Home = transform.position;
            Instance = this;
        }

        public override void OnDestroy()
        {
            if (Instance == this) Instance = null;
            base.OnDestroy();
        }

        public override InteractKind Describe(PlayerInteractor who, out string prompt)
        {
            prompt = string.Empty;
            if (HeldBy(who)) return InteractKind.None;
            prompt = GrabPrompt(who);
            return who.HandsFull ? InteractKind.None : InteractKind.Hold;
        }

        public override bool ServerHold(PlayerInteractor who, float dt) => ServerGrabTick(who);

        protected override void FixedUpdate()
        {
            base.FixedUpdate();
            if (!IsServer || !IsSpawned) return;
            var at = transform.position;
            var stage = StageDirector.Instance;
            var plan = StageMap.Instance != null ? StageMap.Instance.Plan : null;
            var outside = !IsHeld && plan != null && stage != null && !stage.InShip(at) && plan.RoomAt(at) == null;
            lost = outside ? lost + Time.fixedDeltaTime : 0f;
            if (at.y > LostBelow && lost < LostSeconds) return;
            lost = 0f;
            ServerTeleport(Home + Vector3.up * 0.05f);
            Debug.Log("[ElecMole] The crank handle is back where it lay");
        }
    }
}
