namespace CoOpHorror.Networking
{
    public static class RoomLimits
    {
        public const int RecommendedPlayers = 2;
        public const int MaxPlayers = 6;
        public const uint TickRate = 30;
        public const ushort ProtocolVersion = 20; // 20: v0.36 (four new creatures, creatures that rest, arrive with the voltage and leave, blows by grade); 19: v0.35 (appliance watts by size, stage goals, exchange rate); 18: v0.32 (supply station and terminal removed, ship horn and fast delivery with them); 17: v0.31 (drawn country maps with annexes, power gates, openable furniture, doors that start open); 16: v0.30 (attack items: slot uses, harpoon, lightning, wet creatures, new gadgets and goods); 15: v0.29 (broken walls, player size, melted corpse, creature grades, appliance watts); 14: TV walker acts (replicated attack state); 13: v0.27 (stage tiers, map features, new creatures, voice, bills, jobs, special stages); 12: shop v0.26 (the visit's random goods on one counter, shop scene objects); 11: shop v0.25 (perks, gadgets, door lock, lamp dark, ship upgrades, sale/stock, roulette, slot machine, coin pusher); 10: shop items (consumable slots, decoys, discharge nose, tank and fur upgrades); 9: clock spider webs, thread attack, ringing latch; 8: clock spider climbing (drop RPCs, full rotation sync); 7: creature modes/latch/drain (monster RPCs and variables); 6: synchronized monster recognition; 5: item destruction
    }
}
