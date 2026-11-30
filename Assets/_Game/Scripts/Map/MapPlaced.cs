using System.Collections.Generic;
using Unity.Netcode;

namespace CoOpHorror.Map
{
    // On networked fixtures the map spawns (lamps, CCTV cameras): when one arrives, the stage map sets it up
    // for the room it is in (StageMap.Configure). Works whichever arrives first, the map or the fixture.
    public sealed class MapPlaced : NetworkBehaviour
    {
        public static readonly List<MapPlaced> All = new();

        public override void OnNetworkSpawn()
        {
            All.Add(this);
            if (StageMap.Instance != null) StageMap.Instance.Configure(this);
        }

        public override void OnNetworkDespawn() => All.Remove(this);

        public override void OnDestroy()
        {
            All.Remove(this);
            base.OnDestroy();
        }
    }
}
