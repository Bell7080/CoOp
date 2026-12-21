using System.Collections.Generic;

namespace CoOpHorror.Localization
{
    // The v0.25 shop: character upgrades, monster counters, ship upgrades, the terminal's new tabs and the new
    // gambling machines. Korean base, kept apart from the main table like the appliance roster; Get() looks here too.
    public static partial class GameText
    {
        private static readonly Dictionary<string, string> ShopKorean = new()
        {
            // character upgrades
            ["store.turbo"] = "터보 흡입 모터",
            ["store.turboEffect"] = "빨아들이는 속도 +{0}% → +{1}% (계속 유지, 겹쳐 살 수 있음)",
            ["store.turboMax"] = "빨아들이는 속도 +{0}% (최대)",
            ["store.longNose"] = "늘어나는 코",
            ["store.longNoseEffect"] = "코가 걸리는 거리 {0:0.0}m → {1:0.0}m (계속 유지)",
            ["store.moleEyes"] = "두더지 눈",
            ["store.moleEyesEffect"] = "어둠 속 시야 +{0}% (계속 유지)",
            ["store.torch"] = "하이빔 손전등",
            ["store.torchEffect"] = "{0}단계: 더 밝고 멀리 (+{1}%) · 대신 TV 괴물이 {2}m 더 멀리서 알아챔",
            ["store.torchMax"] = "하이빔 {0}단계 (최대)",
            ["store.crouchCharge"] = "웅크림 충전",
            ["store.crouchChargeEffect"] = "웅크리고 있으면 스태미나 회복 2배 (계속 유지)",
            ["store.sprintLegs"] = "단거리 다리",
            ["store.sprintLegsEffect"] = "달리기 속도 +{0}% (계속 유지)",
            ["store.rubberSoles"] = "고무 밑창",
            ["store.rubberSolesEffect"] = "발소리가 들리는 거리 -{0}% (계속 유지)",
            ["store.antenna"] = "무전 안테나",
            ["store.antennaEffect"] = "Tab 지도에 동료 위치와 생사가 보임 (계속 유지)",
            ["store.staticFur"] = "정전기 털",
            ["store.staticFurEffect"] = "괴물에게 맞으면 그 괴물이 {0}초 기절 · {1}초마다 (계속 유지)",
            ["store.noseToNose"] = "코 맞대기",
            ["store.noseToNoseEffect"] = "동료의 에너지 통에서 전력을 빨아올 수 있음 (계속 유지)",

            // monster counters
            ["store.mat"] = "과전압 매트",
            ["store.matEffect"] = "소모품 · 바닥에 깔면 밟은 괴물이 {0}초 기절, 괴물 전력 {1}W가 매트에 담김",
            ["store.emp"] = "EMP 수류탄",
            ["store.empEffect"] = "소모품 · 던지면 {0}m 안 괴물 {1}초 기절, 근처 전등도 꺼짐",
            ["store.clamp"] = "태엽 클램프",
            ["store.clampEffect"] = "소모품 · 머리 위 자명종 거미를 혼자 즉시 떼고 알람을 멈춤",
            ["store.doorLock"] = "전자 도어락",
            ["store.doorLockEffect"] = "소모품 · 여닫이문을 보고 쓰면 {0}초 잠김 (TV 괴물이 들이받으면 기절 2배)",
            ["store.breaker"] = "차단기 리모컨",
            ["store.breakerEffect"] = "소모품 · {0}m 안 전등을 {1}초 동안 끔",
            ["store.battery"] = "휴대용 배터리",
            ["store.batteryEffect"] = "소모품 · 내 통에서 최대 {0}W를 담아 던짐, 누구나 빨아갈 수 있음",
            ["store.transformer"] = "변압 어댑터",
            ["store.transformerEffect"] = "괴물을 빨 때 통에 들어오는 몫 {0}% → {1}% (계속 유지)",
            ["store.fakeKettle"] = "가짜 가전",
            ["store.fakeKettleEffect"] = "소모품 · {0}W 전기 주전자처럼 보이는 함정. 빨면 체력 -{1}에 비명 (장난용)",
            ["store.beacon"] = "귀환 비콘",
            ["store.beaconEffect"] = "소모품 · {0}초 뒤 우주선으로 순간이동 (들고 있던 시체도 함께)",

            // ship upgrades
            ["store.shipTeleporter"] = "구조 텔레포터",
            ["store.shipTeleporterEffect"] = "우주선 업그레이드 · 우주선 CCTV로 보는 동료나 시체를 T 키로 끌어옴 (45초마다)",
            ["store.shipHorn"] = "우주선 경적",
            ["store.shipHornEffect"] = "우주선 업그레이드 · 터미널 '우주선' 탭에서 맵 전체에 경적 (동료 호출, 선풍기 괴물도 옴)",
            ["store.shipDelivery"] = "빠른 배송",
            ["store.shipDeliveryEffect"] = "우주선 업그레이드 · 지원 물품 도착 {0}초 → {1}초",
            ["store.shipExchanger"] = "고효율 환전기",
            ["store.shipExchangerEffect"] = "우주선 업그레이드 · 환전 {0}W당 $1 → {1}W당 $1",
            ["store.shipTag"] = "[우주선] {0}",
            ["store.shipShelf"] = "우주선 정비",
            ["store.perkShelf"] = "캐릭터 강화",
            ["store.counterShelf"] = "괴물 대응",

            // the shop's new rules
            ["store.sale"] = "세일 -{0}%",
            ["store.saleTag"] = "-{0}% ${1}",
            ["store.stock"] = "재고 {0}개",
            ["store.soldOut"] = "품절",

            // using things
            ["items.batteryEmpty"] = "통이 비어서 배터리에 담을 전력이 없습니다",
            ["items.clampIdle"] = "머리 위에 자명종 거미가 붙었을 때 쓰세요",
            ["items.clampDone"] = "태엽 클램프로 거미를 떼어냈습니다!",
            ["items.needDoor"] = "여닫이문을 보고 쓰세요",
            ["items.breakerDone"] = "근처 전등 {0}개가 꺼졌습니다",
            ["items.beaconCount"] = "귀환 비콘 — {0}초 뒤 우주선으로",
            ["door.locked"] = "전자 도어락으로 잠김 ({0}초)",
            ["gadget.kettle"] = "전기 주전자",
            ["gadget.matArmed"] = "대기 중 — 괴물이 밟으면 작동",
            ["gadget.batteryFill"] = "[우클릭 꾹] {0}에 전력 채우기",
            ["tap.hover"] = "동료 에너지 통 {0}W / {1}W",
            ["tap.empty"] = "동료의 통이 비었습니다",
            ["tap.suck"] = "[좌클릭 꾹] 코 맞대고 전력 흡수 ({0}W)",
            ["bounty.paid"] = "현상금 +${0}",
            ["bounty.notice"] = "{0} 처치 — 현상금 ${1}",

            // ship
            ["ship.rescued"] = "구조 텔레포트 완료!",
            ["ship.rescueWait"] = "구조 텔레포터 충전 중",
            ["ship.rescueFar"] = "카메라에서 너무 멉니다",
            ["ship.rescueNone"] = "화면 가운데에 동료나 시체가 보일 때 T",
            ["ship.rescueKey"] = "T: 구조 텔레포트",
            ["ship.hornHeard"] = "우주선 경적! 모두 우주선으로",
            ["supply.horn"] = "경적 울리기",
            ["supply.hornEffect"] = "맵 전체에 울립니다 (선풍기 괴물도 옵니다) · 30초마다",
            ["supply.hornLocked"] = "상점에서 '우주선 경적'을 사야 쓸 수 있습니다",
            ["shop.tabTools"] = "도구",
            ["shop.tabDefense"] = "방어",
            ["shop.tabShip"] = "우주선",

            // gacha prizes
            ["gacha.item"] = "{0} 당첨!",
            ["gacha.rare"] = "초희귀!! {0}",
            ["gacha.slotsFullCash"] = "칸이 꽉 차서 ${0}로",
            ["gacha.ownedCash"] = "이미 있어서 ${0}로",

            // roulette
            ["roulette.name"] = "전기 돌림판",
            ["roulette.hover"] = "아래 버튼으로 $5 · $10 · $25 걸기\n꽝 · ×2 · ×5 · 잭팟 ×10",
            ["roulette.spin"] = "${0} 걸고 돌리기",
            ["roulette.busy"] = "돌아가는 중...",
            ["roulette.win"] = "${0} 당첨 (×{1})",
            ["roulette.jackpot"] = "잭팟!! ${0}",
            ["roulette.jackpotLabel"] = "잭팟",
            ["roulette.title"] = "돌려라 돌림판",

            // slot machine
            ["slot.name"] = "777 슬롯머신",
            ["slot.hover"] = "7·7·7 잭팟 ${0} · 체리 하나면 본전",
            ["slot.pull"] = "${0} 레버 당기기",
            ["slot.busy"] = "릴 도는 중...",
            ["slot.win"] = "${0} 당첨",
            ["slot.jackpot"] = "777 잭팟!!! ${0}",
            ["slot.title"] = "777",

            // coin pusher
            ["pusher.name"] = "건전지 푸셔",
            ["pusher.hover"] = "건전지 하나 ${0} · 떨어진 건전지 하나에 $1 · 최대 ${1}",
            ["pusher.drop"] = "${0} 건전지 넣기",
            ["pusher.busy"] = "밀리는 중...",
            ["pusher.win"] = "${0} 당첨 (건전지 {1}개)",
            ["pusher.jackpot"] = "와르르!! ${0}",
            ["pusher.none"] = "안 떨어졌다...",
            ["pusher.title"] = "건전지 밀기",
        };
    }
}
