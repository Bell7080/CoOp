using System.Collections.Generic;
using UnityEngine;

namespace CoOpHorror.Localization
{
    // Base language is Korean. English, Simplified Chinese and Japanese are planned.
    // Every player-facing string goes through a key here so call sites do not change
    // when the table later moves to com.unity.localization String Tables.
    public enum GameLanguage
    {
        Korean,             // ko-KR, base language
        English,            // en, planned
        ChineseSimplified,  // zh-Hans, planned
        Japanese            // ja, planned
    }

    public static partial class GameText
    {
        public static GameLanguage Current { get; set; } = GameLanguage.Korean;

        private static readonly Dictionary<string, string> Korean = new()
        {
            // Room panel
            ["room.title"] = "COOP / 네트워크 샌드박스",
            ["room.hint"] = "Esc: 커서 해제 후 이 패널 사용 · 게임 화면 클릭: 조작 복귀 · G: 동기화 신호",
            ["room.host"] = "인터넷 방 만들기",
            ["room.join"] = "참가",
            ["room.copy"] = "코드 복사",
            ["room.leave"] = "방 나가기",
            ["room.signal"] = "동기화 신호 보내기",
            ["room.codePlaceholder"] = "방 코드",
            ["room.codeLabel"] = "방 코드  {0}",
            ["room.codeEmpty"] = "방 코드  ---",
            ["room.roleHost"] = "방장 PC",
            ["room.roleClient"] = "참가자",
            ["room.summary"] = "v{0} | {1} | 인원 {2}/{3}",
            ["room.playerLine"] = "플레이어 {0}   체력 {1}   신호 {2}",
            ["room.ready"] = "준비",

            // Room status
            ["status.idle"] = "방을 만들거나 친구의 방 코드를 입력하세요.",
            ["status.creating"] = "인터넷 방을 만드는 중...",
            ["status.hosting"] = "이 PC가 방장입니다. 방 코드를 친구에게 알려주세요.",
            ["status.joining"] = "인터넷 방에 참가하는 중...",
            ["status.joined"] = "Relay를 통해 친구 PC에 연결되었습니다.",
            ["status.left"] = "연결을 끊었습니다. 다른 방을 만들거나 참가하세요.",
            ["status.closed"] = "연결이 종료되었습니다. 방장이 나갔을 수 있습니다. 다시 만들거나 참가하세요.",
            ["status.disconnectError"] = "연결 해제 오류: {0}",
            ["status.error"] = "오류: {0}",

            // Errors
            ["error.busy"] = "방 작업이 이미 진행 중입니다.",
            ["error.leaveFirst"] = "먼저 현재 방에서 나가세요.",
            ["error.enterCode"] = "방 코드를 입력하세요.",
            ["error.differentBuild"] = "게임 빌드가 다릅니다. 두 개발자가 같은 Git 커밋/빌드를 사용해야 합니다.",
            ["error.roomFull"] = "방이 가득 찼습니다(최대 {0}명).",

            // HUD
            ["hud.health"] = "체력 {0} / {1}",
            ["hud.healthLabel"] = "HP",
            ["hud.controls"] = "WASD 이동, Shift 달리기 · Space 점프, Ctrl 웅크리기(숨기) · Z / C 고개 기울이기 · 좌클릭 코 뻗기(꾹: 전력 흡수) · 흡수 중 Shift: 두 배로 빠르고 시끄럽게 · 우클릭 꾹: 전력 주입 · 우클릭: 괴물 방전(방전 코) · 우클릭 꾹: 번개(번개 수신기) · E 가구 작동, 동료 끌어올리기 · 휠 꾹: 코로 가리키기 · 숨어서 Shift: 숨 참기 · 1~4 소모품 고르기, R 쓰기 · V 무전, F 손전등 · Tab 꾹: 지도(클릭: 표시) · F1 개발 도구",
            ["hud.discharged"] = "방전되었습니다 — 유령이 되어 동료를 관전합니다",
            ["hud.cursorFree"] = "커서 해제됨 — 게임 화면을 클릭하면 조작으로 돌아갑니다",
            ["hud.scoreLine"] = "플레이어 {0}{1}   체력 {2}",
            ["hud.you"] = " (나)",

            // ElecMole core-loop prototype
            ["proto.flashlightOn"] = "손전등 켜짐 [F]",
            ["proto.flashlightOff"] = "손전등 꺼짐 [F]",
            ["proto.hint"] = "가전 전력을 코로 흡수 → 우주선 송신기에 주입 → 필요 전력을 채우면 송신 → 남는 전력은 돈으로 환전 → 암전 → 우주선 탈출",
            ["proto.objectiveDoor"] = "우주선 문 옆 버튼을 눌러 문을 여세요",
            ["proto.objectiveTransmitter"] = "가전제품의 전력을 코로 빨아 우주선 송신기에 넣으세요",
            ["proto.objective"] = "가전의 전력을 코로 빨아 우주선 송신기에 주입하세요  {0} / {1}W",
            ["proto.settling"] = "송신 중…",
            ["proto.settlingBanner"] = "송신기가 전력을 쏘아 올린다!",
            ["proto.blackout"] = "암전! 우주선으로 돌아가세요",
            ["proto.objectiveReturn"] = "어둠 속에서 괴물을 피해 우주선으로 돌아가세요",
            ["proto.objectiveLaunch"] = "출발 버튼을 누르세요",
            ["proto.launching"] = "출발까지 {0}초 — 모두 우주선 안으로!",
            ["proto.escaped"] = "탈출 성공! 정산 {0}W",
            ["proto.leftBehind"] = "우주선이 떠났습니다… 전류가 바닥나고 있다",
            ["proto.toShop"] = "{0}초 뒤 상점 도착",
            ["proto.inShop"] = "상점 · 팀 돈 ${0} · 출발 버튼을 누르면 다음 판",

            // Shop between stages (store), its gambling corner (gacha, pachinko)
            ["store.moneyBoard"] = "팀 돈  ${0}",
            ["store.healthBooster"] = "체력 증진제",
            ["store.staminaBooster"] = "스태미나 증진제",
            ["store.healthEffect"] = "최대 체력 +{0} (계속 유지)",
            ["store.staminaEffect"] = "최대 스태미나 +{0} (계속 유지)",
            ["store.bigTank"] = "대용량 에너지 통",
            ["store.bigTankEffect"] = "에너지 통 용량 +{0}W (계속 유지)",
            ["store.fur"] = "절연 고무 털",
            ["store.furEffect"] = "맞았을 때 새는 전력 {0}% → {1}% (계속 유지)",
            ["store.furMax"] = "맞았을 때 새는 전력 {0}% (최대)",
            ["store.shocker"] = "방전 코",
            ["store.shockerEffect"] = "괴물에게 우클릭: 내 전력 {0}W로 {1}초 기절 (계속 유지)",
            ["store.meter"] = "멀티미터",
            ["store.meterEffect"] = "{0}m 안 가전의 남은 전력이 벽 너머로 보임 (계속 유지)",
            ["store.slot"] = "소모품 칸 확장",
            ["store.slotEffect"] = "소모품 칸 {0} → {1} (계속 유지)",
            ["store.slotMax"] = "소모품 칸 {0} (최대)",
            ["store.decoyBulb"] = "미끼 전구",
            ["store.decoyBulbEffect"] = "소모품 · 던지면 {0}초 동안 밝게 빛나 TV 괴물을 부름",
            ["store.decoyCassette"] = "미끼 카세트",
            ["store.decoyCassetteEffect"] = "소모품 · 던지면 {0}초 동안 음악이 나와 선풍기 괴물을 부름",
            ["store.defib"] = "제세동 패드",
            ["store.defibEffect"] = "소모품 · 동료 시체에 쓰면 그 자리에서 체력 {0}으로 부활",
            ["store.slotsFull"] = "소모품 칸이 가득 찼습니다",
            ["store.owned"] = "이미 가지고 있습니다",
            ["store.maxed"] = "더 강화할 수 없습니다",
            ["items.needBody"] = "동료의 시체를 보고 쓰세요",
            ["items.shockWait"] = "방전 코 충전 중",
            ["items.shockWeak"] = "전력 부족 — {0}W 필요",
            ["meter.watts"] = "{0}W",
            ["meter.unknown"] = "???",
            ["store.buy"] = "${0} 구매",
            ["store.tag"] = "{0}\n${1}",
            ["store.noMoney"] = "돈이 부족합니다",
            ["store.restocking"] = "재입고 중...",
            ["store.depart"] = "출발 — 다음 판으로",
            ["store.departHover"] = "누르면 바로 다음 판이 시작됩니다\n팀 돈과 강화는 그대로 유지",
            ["gacha.name"] = "전기 뽑기",
            ["gacha.hover"] = "한 번 ${0} · 꽝부터 ${1} 잭팟까지",
            ["gacha.pull"] = "${0} 뽑기",
            ["gacha.busy"] = "뽑는 중...",
            ["gacha.nothing"] = "꽝...",
            ["gacha.coins"] = "${0} 당첨",
            ["gacha.stamina"] = "스태미나 +{0}!",
            ["gacha.health"] = "체력 +{0}!",
            ["gacha.jackpot"] = "잭팟! ${0}",
            ["gacha.mega"] = "대박!! 체력 +{0} 스태미나 +{1}",
            ["gacha.forOther"] = "{0} (뽑은 사람)",
            ["pachinko.name"] = "전기 파칭코",
            ["pachinko.hover"] = "구슬 하나 ${0} · 가운데는 $1, 양 끝은 ${1}",
            ["pachinko.shoot"] = "${0} 구슬 발사",
            ["pachinko.busy"] = "구슬 굴러가는 중...",
            ["pachinko.win"] = "${0} 당첨",
            ["pachinko.jackpot"] = "잭팟! ${0}",
            ["pachinko.slot"] = "${0}",
            ["store.moneyScreen"] = "${0}",
            ["store.poster1"] = "이번 주\n잭팟 3번!",
            ["store.poster2"] = "외상 사절",
            ["store.poster3"] = "전기 1W도\n돈이다",
            ["proto.defeat"] = "전원 방전 — 패배",
            ["proto.reviveProgress"] = "재세동 {0}% — 동료가 시체를 때리거나 우주선으로 옮겨야 합니다",
            ["proto.spectating"] = "유령 관전 중: 플레이어 {0} · 좌/우클릭: 전환",
            ["proto.spectatingNobody"] = "유령 관전 중: 살아 있는 동료가 없습니다",
            ["proto.radioWalkie"] = "무전 송신 중 → 우주선 스피커",
            ["proto.radioMic"] = "우주선 방송 중 → 모든 플레이어",
            ["proto.radioHearWalkie"] = "무전 수신: 플레이어 {0}",
            ["proto.radioHearMic"] = "우주선 방송: 플레이어 {0}",
            ["proto.skillPress"] = "Space!",
            ["proto.skillGreat"] = "완벽!",
            ["proto.skillGood"] = "좋음",
            ["proto.skillMiss"] = "실패! 펑!",
            ["proto.monsterNear"] = "무언가 쫓아오고 있다!",

            // Interaction prompts
            ["interact.handsFull"] = "이미 다른 물건을 들고 있습니다",
            ["interact.carrying"] = "{0} 염력으로 드는 중 ({1}/{2}명) · 우클릭 꾹+마우스: 돌리기 · 좌클릭 떼면 놓기",
            ["interact.grab"] = "[좌클릭 꾹] {0} 염력으로 들기",
            ["interact.grabHeavy"] = "[좌클릭 꾹] {0} 같이 들기 ({1}/{2}명 — 모자라면 끌기만 됨)",
            ["cctv.radarTitle"] = "전파 탐지 · 실시간 지도",
            ["cctv.radarLegend"] = "연결된 구역 · 녹색: 동료 / 붉은색: 위험",
            ["item.value"] = "{0}W",
            ["item.loss"] = "-{0}W",
            ["interact.doorOpen"] = "[좌클릭] 문 열기",
            ["interact.dragOpen"] = "[좌클릭 꾹] 코로 {0} 잡기 · 화면을 끌어서 열기",
            ["interact.dragClose"] = "[좌클릭 꾹] 코로 {0} 잡기 · 화면을 끌어서 닫기",
            ["interact.tapOpen"] = "[좌클릭] {0} 열기 · 꾹 누르면 코로 잡고 끌기",
            ["interact.tapClose"] = "[좌클릭] {0} 닫기 · 꾹 누르면 코로 잡고 끌기",
            ["interact.dragHolding"] = "{0} 잡는 중 · 시선을 돌려 당기거나 밀기 · 떼면 관성으로 계속 움직임",
            ["openable.door"] = "문",
            ["openable.wardrobe"] = "옷장 문",
            ["openable.cupboard"] = "찬장 문",
            ["openable.locker"] = "사물함 문",
            ["openable.drawer"] = "서랍",
            ["openable.fridge"] = "냉장고 문",
            ["openable.lid"] = "뚜껑",
            ["openable.cabinet"] = "캐비닛 문",
            ["openable.safe"] = "금고 문",
            ["cctv.pageMinimap"] = "미니맵 >",
            ["cctv.pageFeed"] = "< 카메라",
            ["cctv.minimapTitle"] = "미니맵 — 켜진 카메라가 있는 방만 보입니다 (초록: 아군, 빨강: 괴물)",
            ["interact.doorClose"] = "[좌클릭] 문 닫기",
            ["interact.doorBlocked"] = "문 사이에 누가 있어 닫을 수 없습니다",
            ["interact.launch"] = "[좌클릭] 출발! (송신기가 전력을 쏘아 올리고 암전됩니다)",
            ["interact.launching"] = "출발까지 {0}초",
            ["interact.launchLocked"] = "출발 버튼 — 송신기를 채워야 합니다 ({0} / {1}W)",
            ["interact.suck"] = "[좌클릭 꾹] {0} 전력 흡수 ({1}W)",
            ["interact.drained"] = "{0} — 방전됨",
            ["interact.tankEmpty"] = "에너지 통이 비었습니다 — 가전의 전력을 흡수해 오세요",
            ["interact.tankFull"] = "에너지 통이 가득 찼습니다 ({0}W) — 송신기에 넣고 오세요",
            ["interact.inject"] = "[우클릭 꾹] 송신기에 전력 주입 (통 {0}W)",
            ["hover.watts"] = "{0}W 남음 / {1}W",
            ["hover.applianceWatts"] = "{0}W",
            ["hover.applianceNameWatts"] = "{0}\n{1}W",
            ["hover.applianceDrained"] = "{0}\n방전됨",
            ["hover.drained"] = "방전됨",
            ["hud.tankLabel"] = "에너지 통 (W)",
            ["hud.tankLabelFull"] = "에너지 통 가득 (W)",
            ["transmitter.name"] = "최종 전력 송신기",
            ["transmitter.progress"] = "충전 {0} / {1}W",
            ["transmitter.firing"] = "송신 중!",
            ["transmitter.done"] = "송신 완료 · 남는 전력 환전",
            ["settle.stored"] = "충전됨  {0}W",
            ["settle.charging"] = "우클릭으로 코를 대고 전력을 주입하세요",
            ["interact.exchange"] = "[우클릭 꾹] 남는 전력 환전 (통 {0}W)",
            ["interact.giveBack"] = "[우클릭 꾹] {0}에 전력 되돌리기 ({1} / {2}W)",
            ["transmitter.exchangeRate"] = "목표 달성 — 출발 가능 · 더 넣는 전력은 {0}W당 $1로 환전",
            ["settle.exchange"] = "목표 달성 · 출발 가능 · 남는 전력 환전 (팀 돈 ${0})",
            ["hud.money"] = "팀 돈 ${0}",
            ["dev.restart"] = "빠른 재시작",
            ["interact.drainTransmitter"] = "[좌클릭 꾹] 송신기 전력 빼내기 ({0}W)",
            ["settle.ready"] = "가득 참 · 출발 버튼으로 출발",
            ["proto.blackoutRun"] = "암전! {0}초 뒤 출발 — 우주선으로!",
            ["settle.target"] = "필요 전력  {0}W",
            ["interact.corpse"] = "[좌클릭 연타] 플레이어 {0} 재세동 ({1}%) · [좌클릭 꾹] 시체 옮기기",
            ["interact.reviveOnly"] = "[좌클릭 연타] 플레이어 {0} 재세동 ({1}%)",
            ["interact.reviveHold"] = "[E 길게] 체력 {1}을 넣어 플레이어 {0} 부활 ({2}%)",
            ["interact.reviveWeak"] = "체력이 {0}보다 많아야 부활시킬 수 있습니다",
            ["interact.corpseCarry"] = "[좌클릭 꾹] 시체 옮기기",
            ["interact.shipMic"] = "우주선 방송 마이크 — [V 꾹] 모든 플레이어에게 방송",
            ["interact.cctvPanel"] = "[좌클릭] CCTV 보기 (연결 {0} / {1})",

            // CCTV view
            ["cctv.controls"] = "화면 끌기: 카메라 돌리기 · 휠: 확대 · 지도 클릭/A·D/숫자: 카메라 전환 · Q·Tab·Esc·우클릭: 나가기",
            ["cctv.noSignal"] = "신호 없음 — 밖에서 이 카메라에 전력을 넣어야 합니다",
            ["cctv.rec"] = "● REC",
            ["cctv.zoom"] = "확대 ×{0}",
            ["cctv.mapTitle"] = "CCTV 지도",
            ["cctv.mapShip"] = "우주선 (나)",
            ["corpse.name"] = "플레이어 {0}의 시체",
            ["lamp.ceiling"] = "천장 전등",
            ["appliance.kettle"] = "커피포트",
            ["appliance.ricecooker"] = "전기밥솥",
            ["cctv.cam1"] = "CAM 01 · 남쪽 창고",
            ["cctv.cam2"] = "CAM 02 · 숙소",
            ["cctv.cam3"] = "CAM 03 · 사무실",
            ["cctv.cam4"] = "CAM 04 · 휴게실",
            ["cctv.cam5"] = "CAM 05 · 동쪽 창고",
            ["cctv.cam6"] = "CAM 06 · 서버실",
            ["cctv.cam7"] = "CAM 07 · 송신구실",
            ["cctv.cam8"] = "CAM 08 · 보일러실",
            ["dev.title"] = "개발 도구 (F1)",
            ["dev.status"] = "역할 {0} · 인원 {1} · 괴물 정지 {2}",
            ["dev.offline"] = "오프라인",
            ["dev.host"] = "방장",
            ["dev.client"] = "참가자",
            ["dev.on"] = "켜짐",
            ["dev.off"] = "꺼짐",
            ["dev.editorOnly"] = "에디터에서만 됩니다",
            ["dev.player2"] = "Player 2 같이 켜기 (재시작)",
            ["dev.freeze"] = "괴물 정지/재개",
            ["dev.charge"] = "내 에너지 통 가득",
            ["dev.stageUp"] = "다음 레벨 맵 (스테이지 +1)",
            ["dev.nextCountry"] = "다른 나라 맵 (같은 레벨)",
            ["dev.reroll"] = "같은 나라·레벨 새 맵",
            ["dev.outline"] = "캐릭터 외곽선 켜기/끄기 (F2)",
            ["dev.outlineState"] = "캐릭터 외곽선 {0}",
            ["dev.pickMap"] = "맵 골라서 이동 (나라 · 레벨)",
            ["dev.random"] = "랜덤",
            ["dev.goPicked"] = "고른 맵으로 이동",
            ["dev.map"] = "맵 {0} · 시드 {1}",
            ["dev.toTransmitter"] = "송신기로 이동",
            ["dev.toShip"] = "우주선으로 이동",
            ["dev.toShop"] = "상점으로 이동 (+$200)",
            ["dev.close"] = "닫기",

            // Appliances (placeholder set)
            ["appliance.tv"] = "TV",
            ["appliance.microwave"] = "전자레인지",
            ["appliance.radio"] = "라디오",
            ["appliance.fan"] = "선풍기",
            ["appliance.toaster"] = "토스터",

            // Creatures (drained while stunned, torn off a back)
            ["creature.tv"] = "TV 괴물",
            ["creature.fan"] = "선풍기 괴물",
            ["creature.clock"] = "자명종 거미",
            ["creature.generic"] = "괴물",
            ["item.battery"] = "배터리",
            ["interact.pullOff"] = "[좌클릭 꾹] {0} 떼어내기",

            // Stage maps (Docs/MAP_GENERATION.md)
            ["map.banner"] = "{0} · 레벨 {1}",
            ["map.unknown"] = "?",
            ["map.north"] = "N",
            ["map.country.Korea"] = "한국",
            ["map.country.Japan"] = "일본",
            ["map.country.China"] = "중국",
            ["map.country.Usa"] = "미국",
            ["cctv.camNamed"] = "CAM {0:00} · {1}",
            ["map.area.Living"] = "거실",
            ["map.area.Bedroom"] = "안방",
            ["map.area.Kitchen"] = "부엌",
            ["map.area.Dining"] = "식당",
            ["map.area.Bath"] = "화장실",
            ["map.area.Office"] = "사무실",
            ["map.area.Shop"] = "구멍가게",
            ["map.area.Storage"] = "창고",
            ["map.area.Utility"] = "보일러실",
            ["map.area.Workshop"] = "작업실",
            ["map.area.Hall"] = "복도",
            ["map.room.Korea.Living"] = "거실",
            ["map.room.Korea.Bedroom"] = "안방",
            ["map.room.Korea.Kitchen"] = "부엌",
            ["map.room.Korea.Dining"] = "식당",
            ["map.room.Korea.Bath"] = "화장실",
            ["map.room.Korea.Office"] = "사무실",
            ["map.room.Korea.Shop"] = "구멍가게",
            ["map.room.Korea.Storage"] = "창고",
            ["map.room.Korea.Utility"] = "보일러실",
            ["map.room.Korea.Workshop"] = "작업실",
            ["map.room.Korea.Hall"] = "복도",
            ["map.room.Korea.Lobby"] = "로비",
            ["map.room.Korea.Stock"] = "가게 창고",
            ["map.room.Korea.Diner"] = "분식집",
            ["map.room.Korea.Laundry"] = "세탁실",
            ["map.room.Korea.Gallery"] = "2층 난간",
            ["map.room.Korea.Master"] = "안방",
            ["map.room.Korea.Kids"] = "작은방",
            ["map.room.Korea.Boiler"] = "보일러실",
            ["map.room.Korea.Repair"] = "전파사",
            ["map.room.Korea.Warehouse"] = "지하 창고",
            ["map.room.Korea.Karaoke"] = "노래방",
            ["map.room.Korea.Lounge"] = "지하 사무실",
            ["map.room.Korea.PcRoom"] = "PC방",
            ["map.room.Korea.Smoke"] = "흡연실",
            ["map.room.Korea.Server"] = "서버실",
            ["map.room.Korea.Snack"] = "매점 창고",
            ["map.room.Korea.Yard"] = "옥상",
            ["map.room.Korea.RoofRoom"] = "옥탑방",
            ["map.room.Japan.Living"] = "다다미방",
            ["map.room.Japan.Bedroom"] = "침실",
            ["map.room.Japan.Kitchen"] = "부엌",
            ["map.room.Japan.Dining"] = "식당",
            ["map.room.Japan.Bath"] = "욕실",
            ["map.room.Japan.Office"] = "사무소",
            ["map.room.Japan.Shop"] = "편의점",
            ["map.room.Japan.Storage"] = "창고",
            ["map.room.Japan.Utility"] = "세탁실",
            ["map.room.Japan.Workshop"] = "공방",
            ["map.room.Japan.Hall"] = "복도",
            ["map.room.Japan.Lobby"] = "입구",
            ["map.room.Japan.Main"] = "상점가",
            ["map.room.Japan.Stock"] = "편의점 창고",
            ["map.room.Japan.Diner"] = "다방",
            ["map.room.Japan.Garden"] = "안뜰",
            ["map.room.Japan.Laundry"] = "세탁실",
            ["map.room.Japan.Banquet"] = "연회장",
            ["map.room.Japan.Guest1"] = "매화방",
            ["map.room.Japan.Guest2"] = "소나무방",
            ["map.room.Japan.Guest3"] = "대나무방",
            ["map.room.Japan.Upper"] = "객실 복도",
            ["map.room.Japan.Linen"] = "이불 창고",
            ["map.room.Japan.Changing"] = "탈의실",
            ["map.room.Japan.Bathhall"] = "대욕탕",
            ["map.room.Japan.Boiler"] = "보일러실",
            ["map.room.Japan.Arcade"] = "파친코",
            ["map.room.Japan.Warehouse"] = "지하 창고",
            ["map.room.Japan.Lounge"] = "여관 사무실",
            ["map.room.Japan.Repair"] = "수리실",
            ["map.room.Japan.Prize"] = "경품 교환소",
            ["map.room.Japan.Parlor"] = "파친코 가게",
            ["map.room.Japan.Count"] = "정산실",
            ["map.room.Japan.Tuning"] = "기계 수리실",
            ["map.room.Japan.Yard"] = "신사 마당",
            ["map.room.Japan.Honden"] = "신사 본당",
            ["map.room.Japan.Break"] = "직원 휴게실",
            ["map.room.China.Living"] = "응접실",
            ["map.room.China.Bedroom"] = "침실",
            ["map.room.China.Kitchen"] = "주방",
            ["map.room.China.Dining"] = "식당 홀",
            ["map.room.China.Bath"] = "화장실",
            ["map.room.China.Office"] = "사무실",
            ["map.room.China.Shop"] = "잡화점",
            ["map.room.China.Storage"] = "창고",
            ["map.room.China.Utility"] = "기관실",
            ["map.room.China.Workshop"] = "전자 공장",
            ["map.room.China.Hall"] = "복도",
            ["map.room.China.Lane"] = "골목",
            ["map.room.China.Pit"] = "극장 객석",
            ["map.room.China.Stage"] = "무대",
            ["map.room.China.Laundry"] = "세탁실",
            ["map.room.China.Lobby"] = "입구",
            ["map.room.China.Main"] = "앞마당",
            ["map.room.China.Stock"] = "약재 창고",
            ["map.room.China.Diner"] = "찻집",
            ["map.room.China.Upper"] = "극장 위층",
            ["map.room.China.Master"] = "안방",
            ["map.room.China.Kids"] = "작은방",
            ["map.room.China.Shrine"] = "사당",
            ["map.room.China.Attic"] = "다락",
            ["map.room.China.Dressing"] = "분장실",
            ["map.room.China.Sewing"] = "봉제 공장",
            ["map.room.China.Mahjong"] = "마작방",
            ["map.room.China.Dorm"] = "합숙소",
            ["map.room.China.Boiler"] = "보일러실",
            ["map.room.China.Warehouse"] = "지하 창고",
            ["map.room.China.Lounge"] = "사장실",
            ["map.room.China.Paper"] = "종이 창고",
            ["map.room.China.Press"] = "인쇄소",
            ["map.room.China.Plate"] = "활판 보관실",
            ["map.room.China.Yard"] = "안마당",
            ["map.room.China.Home"] = "골목집 거실",
            ["map.room.China.Loft"] = "골목집 침실",
            ["map.room.China.Bindery"] = "제본실",
            ["map.room.Usa.Living"] = "거실",
            ["map.room.Usa.Bedroom"] = "침실",
            ["map.room.Usa.Kitchen"] = "주방",
            ["map.room.Usa.Dining"] = "다이너",
            ["map.room.Usa.Bath"] = "욕실",
            ["map.room.Usa.Office"] = "사무실",
            ["map.room.Usa.Shop"] = "편의점",
            ["map.room.Usa.Storage"] = "창고",
            ["map.room.Usa.Utility"] = "차고",
            ["map.room.Usa.Workshop"] = "작업장",
            ["map.room.Usa.Hall"] = "복도",
            ["map.room.Usa.Garage"] = "정비소",
            ["map.room.Usa.Catwalk"] = "정비소 위 다리",
            ["map.room.Usa.Laundry"] = "세탁실",
            ["map.room.Usa.Lobby"] = "주유소",
            ["map.room.Usa.Main"] = "통로",
            ["map.room.Usa.Stock"] = "상품 창고",
            ["map.room.Usa.Diner"] = "다이너",
            ["map.room.Usa.Upper"] = "모텔 복도",
            ["map.room.Usa.Suite"] = "모텔 특실",
            ["map.room.Usa.Room1"] = "모텔 101호",
            ["map.room.Usa.Room2"] = "모텔 102호",
            ["map.room.Usa.Room3"] = "모텔 103호",
            ["map.room.Usa.Room"] = "모텔 방",
            ["map.room.Usa.Linen"] = "객실 비품실",
            ["map.room.Usa.Bowling"] = "볼링장",
            ["map.room.Usa.Bar"] = "술집",
            ["map.room.Usa.Rec"] = "오락실",
            ["map.room.Usa.Shelter"] = "지하 대피소",
            ["map.room.Usa.Boiler"] = "난방실",
            ["map.room.Usa.Warehouse"] = "지하 창고",
            ["map.room.Usa.Lounge"] = "사장실",
            ["map.room.Usa.Forecourt"] = "세차장 마당",
            ["map.room.Usa.Wash"] = "세차장",
            ["map.room.Usa.Machine"] = "기계실",
            ["map.room.Usa.CarPort"] = "차고",
            ["map.room.Usa.Nook"] = "가정집 부엌",
            ["map.room.Usa.Family"] = "가정집 거실",
            ["map.room.Usa.Nursery"] = "아기방",
            ["map.room.Usa.Till"] = "세차장 사무실",
        };

        // Planned languages fall back to Korean until their tables are filled in.
        private static readonly Dictionary<GameLanguage, Dictionary<string, string>> Tables = new()
        {
            [GameLanguage.Korean] = Korean,
        };

        public static string Get(string key)
        {
            if (Tables.TryGetValue(Current, out var table) && table.TryGetValue(key, out var value)) return value;
            if (Korean.TryGetValue(key, out var fallback)) return fallback;
            if (ApplianceKorean.TryGetValue(key, out var appliance)) return appliance;
            if (ShopKorean.TryGetValue(key, out var shop)) return shop;
            if (StageKorean.TryGetValue(key, out var stage)) return stage;
            Debug.LogWarning($"Missing text key: {key}");
            return key;
        }

        public static string Format(string key, params object[] args) => string.Format(Get(key), args);

        // Fonts (Resources/Fonts/ElecMole): our own faces, drawn by tools/font/make_font.py. ElecMole Panel for Korean
        // and Latin text, ElecMole Meter (heavy seven-segment) for plain numbers like 47% or 03:12.
        // Chinese and Japanese have no face of their own yet and keep Fusion Pixel 12px (SIL OFL 1.1), one file per
        // script so the glyph shapes are right; it also fills any symbol ElecMole Panel lacks.
        private static Font uiFont;
        private static GameLanguage uiFontLanguage;
        private static Font numberFont;

        public static Font UiFont
        {
            get
            {
                if (uiFont != null && uiFontLanguage == Current) return uiFont;
                var file = Current switch
                {
                    GameLanguage.Japanese => "FusionPixel/fusion-pixel-12px-proportional-ja",
                    GameLanguage.ChineseSimplified => "FusionPixel/fusion-pixel-12px-proportional-zh_hans",
                    _ => "ElecMole/ElecMole-Panel", // Korean + Latin
                };
                uiFont = Resources.Load<Font>("Fonts/" + file);
                if (uiFont == null) uiFont = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Microsoft YaHei", "Yu Gothic", "Arial" }, 16);
                uiFontLanguage = Current;
                return uiFont;
            }
        }

        // Both text faces sit on a 24 (12) px grid: snap sizes so the strokes stay crisp (24, 36, 48...). Small labels
        // in ElecMole Panel keep the size they ask for, never under 14, because Korean is hard to read below that.
        public static int PixelSize(int size)
        {
            var pixelFace = Current is GameLanguage.Japanese or GameLanguage.ChineseSimplified;
            if (!pixelFace && size < 18) return Mathf.Max(14, size);
            return Mathf.Max(12, Mathf.RoundToInt(size / 12f) * 12);
        }

        public static Font NumberFont
        {
            get
            {
                if (numberFont == null) numberFont = Resources.Load<Font>("Fonts/ElecMole/ElecMole-Meter");
                return numberFont;
            }
        }
    }
}
