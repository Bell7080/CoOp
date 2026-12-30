# Changelog

## [0.36.0] - 2026-12-31

전기두더지: 새 괴물 4종, 단계별 등장 규칙과 데미지

### 변경

- 새 괴물 4종: 찰칵이(1단계, 플래시로 눈을 부시게 하고 위치를 알림), 돌림판(2단계, 도는 불빛에 오래 있으면 전력통이 터짐), 흡입왕(2단계, 가전과 전력통의 전력을 마심), 괘종시계 인간(3단계, 안 볼 때만 움직이고 사람을 시계 안에 가둠)
- 스테이지마다 단계별 마릿수를 정하고(1스테이지 1마리, 7스테이지부터 8마리) 종류는 매판 랜덤으로 뽑음
- 처음부터 있는 괴물은 자기 방에서 쉬다가 움직이고, 나머지는 전압 15~60 사이에 하나씩 들어옴. 들어올 자리에서 6초 동안 긁는 소리가 커짐. 오래 아무도 못 만난 괴물은 떠났다가 다른 곳으로 돌아옴
- 데미지를 단계별로 맞춤: TV 돌진과 점프 90, 박치기와 발차기 60, 괘종시계 초당 20, 선풍기 35, 돌림판 30, 흡입왕 25, 꽂아줘 15. 1단계 기존 괴물과 TV 체력 5000W는 그대로
- 새 효과음 4개(CameraCharge, CameraFlash, ClockChime, ClockManTick)는 직접 합성함(tools/audio/synth_v36.py)
- 접속 버전(ProtocolVersion) 20. 이전 버전과는 접속할 수 없음

### 검증

- Unity 컴파일 오류 없음, 히트박스 검사 문제 없음(버전 번호를 올리기 전)
- 방장 한 명으로 자동 확인: 1~8스테이지에서 맵을 4개씩 만들어 모두 표의 마릿수와 같음. 나중에 들어오기, 떠났다가 남은 전력 그대로 돌아오기 확인
- 가만히 서 있는 사람은 TV 첫 타 뒤 4.7초, 괘종시계에 갇힌 뒤 5초에 죽음. 갇힌 동료는 2.6초에 꺼낼 수 있음

### 남은 항목

- 두 명 이상 접속과 실제 CCTV 시청자가 있는 상황은 확인하지 못함
- Windows 빌드는 만들지 않음
- 새 소리와 난이도는 사람이 직접 플레이해 평가하지 않음

[개발 로그](Docs/Devlog/2026-12-31-v0.36.0.md)

## [0.35.0] - 2026-12-31

전기두더지: 가전 전력량을 크기에 맞추고 스테이지 목표와 돈 여유 조정

### 변경

- 가전 82종의 전력량을 게임에서 보이는 크기와 모양으로 다시 정함: 클수록 많고, 속이 빈 모양은 적음. 예: TV 180→390W, 커피포트 100→190W, 라디오 70→190W, 선풍기 170→100W, 전동 마작 테이블 860→420W, 음료 자판기 870→1000W
- 스테이지 최소 필요 전력을 1500/2100/2700/3200/3700W로 바꿈(전에는 1500/1800/2100/2500/2900W). 3스테이지가 2스테이지보다 쉽던 문제를 고침. 6스테이지부터는 직전의 12%씩 오름(전에는 15%). 목표가 맵 전체의 60%인 것은 그대로
- 모자란 전력을 채울 때 150W 이상 가전부터 놓고, 같은 가전은 8개까지만 놓음(그래도 모자라면 예외)
- 남는 전력 환전을 6W당 $1에서 5W당 $1로, 고효율 환전기는 4W당 $1로 바꿈. 전기 요금은 그대로
- 우주선에서 문 두 개 안에는 200W 이하, 전력 문 안에는 150W 이상 가전이 놓임
- 접속 버전(ProtocolVersion) 19. 이전 버전과는 접속할 수 없음

### 검증

- PC에서 맵 800개(1~7, 9스테이지, 네 나라)를 만들어 확인: 목표가 맵 전력을 넘는 맵 없음, 최소 전력에 못 미친 맵 없음, 전력 문 안은 모두 150W 이상(전력 문은 채우는 순서를 바꾸기 전 측정)
- 측정한 평균 필요 전력: 1스테이지 1690W, 2스테이지 2525W, 3스테이지 2855W, 4스테이지 3371W, 5스테이지 3836W, 9스테이지 6011W
- Unity 스크립트 컴파일 오류와 경고 없음(버전 번호를 올리기 전 커밋 478442d5 기준)

### 남은 항목

- 게임을 직접 플레이하지 않음. 난이도와 돈 여유는 계산으로만 맞춤
- Windows 빌드와 두 명 이상 접속은 확인하지 못함
- 9스테이지는 가전이 평균 100개쯤이고 대부분 작음. 같은 가전이 8개를 넘는 맵이 많음

[개발 로그](Docs/Devlog/2026-12-31-v0.35.0.md)

## [0.34.0] - 2026-12-30

전기두더지: 효과음 전체 점검과 교체

### 변경

- v0.26까지의 옛 효과음 34종을 CC0 실제 녹음으로 교체: 버튼, 문, 점프, 착지, 다침, 감전, 깨짐, 우주선 경보, 괴물, 어둠 속 소리 등. 거의 순수한 전자음이거나 늦게 시작하던 소리들임
- 도박 기계, 상점 구매, 현상금, 기절, 전구, 거미줄, 자명종, 선풍기 강풍처럼 다른 소리를 높낮이만 바꿔 쓰던 곳에 전용 소리 25종을 새로 넣음
- 발소리 등 v0.27 소리는 같은 녹음을 덜 먹먹하게 다시 만듦
- 점프, 착지, 전기 충전은 후보를 들어 보고 고른 소리를 넣음
- 음정이 없는 소리는 낼 때마다 높낮이가 조금씩 달라짐
- 도박 기계의 대박 소리는 이제 기계 근처에서만 들림(전에는 맵 전체에 들림). 파칭코와 푸셔에 꽝 소리 추가
- 미끼 카세트의 합성 음악을 녹음 음악으로 바꿈
- 옛 효과음 파일은 _Unused로 옮김

### 검증

- 편집기에서 실제 이벤트를 재생해 확인: 도박 기계 5종의 꽝, 당첨, 대박, 구매, 문, 전등, 도구, 거미, 선풍기, 점프와 착지. 빠진 소리와 오류 없음, 음량 깨짐 없음
- 모든 소리 종류에 파일이 있음(쓰지 않는 GeneratorLoop 제외)
- 비교 페이지의 44가지를 직접 들어 보고 별로인 3가지를 다시 만들어 고름
- Windows 개발 빌드(ElecMole-v0.34.0) 성공. 빌드한 게임이 오류 없이 켜지는 것까지 확인했고, 빌드 안에서 플레이하며 듣지는 않음

### 남은 항목

- 두 명 이상 접속한 상태의 소리는 확인하지 못함
- 우주선 출발 버튼과 상점 출발 버튼 소리는 방장에게만 들림(전부터 있던 문제)

[개발 로그](Docs/Devlog/2026-12-30-v0.34.0.md)

## [0.33.0] - 2026-12-30

전기두더지: 상점과 도박장 새 단장

### 변경

- 가게를 천장 4.2m의 낡은 전기 작업장으로 다시 지음: 철골 지붕과 기둥, 높은 창, 덕트와 배관, 두 줄로 매단 형광등, 군데군데 깨진 타일 바닥, 우주선 문과 철판 바닥
- 쇠창살 계산대와 벽 선반, 지직거리는 TV 벽, 배전반, 수리 작업대, 도박장 문 위 번개 네온을 놓음. 안내 글자는 없음
- 진열대를 손님 쪽으로 열린 부채꼴로 바꿈. 상품은 가운데를 바라보고, 두더지 눈높이에서 내려다보임. 진열 개수와 가격은 그대로
- 도박장 기계 자리를 다시 잡고 카드 테이블, 부스 자리, 핀볼, 인형 뽑기, 팝콘 수레, 전구 줄을 장식으로 놓음. 확률과 배당은 그대로
- 상점 천장 등도 집 전등처럼 어둠을 걷음
- 고침: 도박 기계가 도는 중에 출발하면 상금이 사라지던 문제. 이제 출발 전에 정산함
- 고침: 멈춘 돌림판이 시간이 지나면 다른 칸으로 돌아가던 문제, 뽑기에서 저주가 나와도 당첨 연출이 나오던 문제, 푸셔 동전 소리가 겹치거나 빠지던 문제
- 안 쓰게 된 긴 진열대와 머티리얼은 _Unused로 옮김

### 검증

- 히트박스 검사에서 걸린 것 없음
- 편집기에서 방을 열어 상점을 두 번 들름: 도박 기계 11대 조준, 지불, 정산과 상품 구매 정상, 기계가 도는 중 출발해도 정산됨, 돌림판은 5분 뒤에도 같은 칸
- 서 있는 플레이어가 출발 버튼, 진열대, 돌림판, 푸셔, 뽑기, 777 앞 1m까지 걸어갈 수 있음. 파칭코는 바로 앞 의자 때문에 약 1.4m까지 가며 그 거리에서 조작됨
- 플레이어 카메라 화면으로 밝기와 배치를 확인
- Windows 개발 빌드 성공(오류 0). 기본 빌드 메뉴는 NetworkSandbox 씬만 담으므로 스크립트가 빌드되는지만 확인한 것

### 남은 항목

- 상점 조명이 7개 늘었는데 프레임은 재지 않음
- 두 명 이상 접속한 상태의 상점은 확인하지 못함
- 상점이 들어간 Windows 빌드는 만들어 보지 않음

[개발 로그](Docs/Devlog/2026-12-30-v0.33.0.md)

## [0.32.0] - 2026-12-30

전기두더지: 지원스테이션과 우주선 주문 단말기 제거

### 변경

- 맵의 지원스테이션(수령함)과 우주선의 주문 단말기, 스테이지 중에 물건을 주문하는 기능을 없앰
- 거기서만 팔던 구급키트와 아드레날린이 함께 빠짐
- 단말기가 있어야 쓸모가 있던 상점 상품 2종(우주선 경적, 빠른 배송)을 상점에서 뺌. 상점 상품은 42종에서 40종
- 나라별 손그림 맵 1, 2스테이지에서 수령함 자리를 비움. 다른 가구 자리는 그대로
- 빠진 프리팹, 모델, 머티리얼, 스크립트는 _Unused로 옮김
- ProtocolVersion 18. 이전 버전과는 접속되지 않음

### 검증

- 네 나라 1~3스테이지 맵 144판을 만들어 봄: 가구가 겹치거나 방 밖으로 나간 자리 0, 프리팹이 빈 물건 0
- 방을 열어 네 나라 1, 2스테이지를 차례로 불러옴: 게임 코드 오류 0, 남은 수령함과 단말기 없음 (Unity 편집기 검색 색인 오류 1건은 게임과 무관)
- 상점 진열을 400번 다시 뽑음: 매번 5~8개, 빠진 상품은 나오지 않음
- 우주선 안 단말기가 있던 벽을 화면으로 확인. 히트박스 검사에서 걸린 것 없음
- Windows 개발 빌드 성공(오류 0). 빌드한 게임을 화면 없이 켜서 25초 동안 돌려 봄

### 남은 항목

- 두 명 이상 접속한 상태의 플레이는 확인하지 못함
- 스테이지 도중에 체력을 회복하는 물건이 없어짐. 난이도는 플레이하며 확인해야 함

[개발 로그](Docs/Devlog/2026-12-30-v0.32.0.md)

## [0.31.0] - 2026-12-30

전기두더지: 네 나라 맵 전면 개편과 2스테이지 별관, 문 여닫기, 가구와 우주선 내부 새 모델

### 변경

- 나라별 1스테이지 건물을 손으로 새로 그림: 한국 상가와 가정집, 일본 여관과 목욕탕, 중국 극장과 찻집, 미국 주유소와 모텔. 나라마다 날개 조합과 좌우 반전으로 뼈대 54가지
- 2스테이지 별관: 한국 PC방과 옥탑방, 일본 파친코 가게와 신사, 중국 인쇄소와 골목집, 미국 세차장과 차고 딸린 집. 나라마다 모양 두 가지
- 전력 문(100W를 넣어야 열리는 방), 바닥 구멍, 뜨거운 증기 배관, 하늘이 보이는 마당과 옥상, 한쪽에서만 열리는 뒷문
- 나라는 네 나라가 한 번씩 다 나온 뒤에 다시 섞임. 3스테이지부터는 아직 전과 같은 맵 방식
- 문: 한 번 누르면 열리고 닫힘. 몸을 밀어내지 않고 사람에 닿으면 멈추거나 비켜 감. 나라별 문 모델, 처음부터 열려 있는 문 추가
- 가구 대부분을 실제 크기의 새 모델로 교체하고 여닫는 서랍과 문을 넣음. 방마다 배치를 손으로 정함. 무료 에셋 출처는 ThirdPartyCredits.txt와 PatchGG License.txt에 기록
- 우주선 내부 모델 28개를 회색 금속 한 벌로 새로 만듦. 벽과 바닥이 빛을 반사하고 조명은 흰빛
- 저장된 접속 번호가 서로 같던 장치 프리팹 3개(GadgetCoil, GadgetMine, GadgetOverload)를 Unity가 계산하는 값으로 맞춤
- 정리: 안 쓰는 에셋 241개를 _Unused로 옮기고, 옛 세션 정리 문서와 Unity 기본 안내 파일을 지움. README의 옛 설명을 고침
- ProtocolVersion 17. 이전 버전과는 접속되지 않음

### 검증

- 네 나라의 1, 2스테이지를 60판씩 자동으로 만들어 검사: 손이 안 닿는 물건, 사람이나 괴물이 못 지나가는 문, 끊긴 방 모두 0
- 2스테이지 네 나라에서 플레이어로 문을 지나 걸어 봄. 전력 문을 실제 전기 100W로 열고 드나듦. 괴물이 문을 지나 끝까지 감(일본 81번, 중국 96번, 미국 114번)
- 우주선: 화면, 마이크, 주문 단말기, 발사 버튼, 문 버튼, 송신기 주입, 출발에서 상점까지 확인. 60프레임 유지
- 히트박스 검사에서 걸린 것 없음
- 네트워크 프리팹 150개의 저장된 접속 번호에 0이거나 겹친 것 없음
- Windows 빌드 성공(오류 0). 빌드한 게임이 켜져서 40초 동안 예외 없이 돌아감

### 남은 항목

- 두 명 이상 접속한 상태의 플레이는 확인하지 못함
- 폭 2m 복도에서 한 짝 문을 열어 두면 지나갈 틈이 몸 폭과 비슷함. 문을 닫으면 지나감
- 별관 마당과 차고 바닥이 비어 보이고, 일본 별관에는 숨을 곳이 거의 없음
- 미국 2스테이지는 문을 닫아도 가장 긴 시야가 26m
- 재미와 난이도는 사람이 플레이하며 맞춰야 함

[개발 로그](Docs/Devlog/2026-12-30-v0.31.0.md)

## [0.30.0] - 2026-12-28

전기두더지: 상점 공격 아이템 9종, 스테이지별 난이도와 리스폰, 두더지 새 동작, 도박 확률 낮춤

### 변경

- 공격 아이템 9종: 전기 파리채($40, 12번), 합선 물총($20, 6발), 콘센트 작살($45, 3발), 과부하 수류탄($40), 고압 지뢰($35), 테슬라 코일($50), 고압 방전 코($130), 번개 수신기($160), 과출력 코 노즐($30). 남은 횟수가 소모품 칸에 보임
- 괴물이 피해를 받음: 피해 숫자, 불꽃과 소리, 전력 게이지 반영. 0이 되면 기존 처치 흐름 그대로 배터리와 현상금이 나옴. 젖은 괴물은 10초 동안 전기 피해를 50% 더 받고 걸은 자리에 물웅덩이를 남김
- 공격 밸런스: 통 전력 1W당 피해 1.5W까지, 흡입 강화는 작살과 노즐에만 적용, 진열에 공격 아이템은 2개까지, 수류탄과 지뢰는 재고 1~2, 동료도 다침, TV 괴물은 화면 쪽에서만 피해 100%
- 난이도: 전압이 올라 들어오는 괴물 수, 전압이 오르는 속도, 폭주 때 괴물 속도가 스테이지마다 다름. 1스테이지는 전압이 올라도 괴물이 늘거나 빨라지지 않고, 5스테이지부터 두 마리까지 들어옴
- 리스폰: 잡은 괴물이 같은 종류로 다시 나옴(작은 괴물 120초, 중간 210초, TV 300초, ±15%). 전체 마릿수는 늘지 않고, 다시 나온 괴물의 현상금은 절반
- 두더지 동작: 걷기, 달리기, 점프, 착지, 매달리기, 기어오르기, 부활 동작을 새로 만들고 발이 닿는 순간과 발소리를 맞춤. 맞으면 움찔하고, 쫓아오는 괴물이 가까이 보이면 겁먹음
- 1인칭과 코: 시점이 몸 움직임을 조금 따라가고, 코가 튀어 나갔다가 붙는 순간 끝이 퍼짐. 앉거나 매달려도 코가 시야를 가리지 않음. 경사진 철제 통로에서도 발소리가 남
- 도박 코너: 당첨 확률을 전체적으로 낮춤(배당과 가격은 그대로). 회수율은 돌림판 약 61%, 777 약 61%, 푸셔 약 59%, 파칭코 약 52%, 뽑기 현금만 약 44%
- ProtocolVersion 16. 이전 버전과는 접속되지 않음

### 검증

- 네 작업을 합친 코드에서 새로 확인함. 컴파일 오류 0, 히트박스 검사에서 걸린 것 없음
- 네트워크 프리팹 143개와 씬 물체 66개의 접속 번호에 0이거나 겹친 것 없음. 새 장치 3개와 상품 9종 등록 확인
- 공격 아이템 자동 확인 49개 모두 통과: 9종의 피해량, 사용 횟수, 통 전력, 처치 보상, 동료 피해, TV 앞뒤 피해, 상점 400번 추첨(상품 5~8개, 공격 아이템 0~2개)
- 파리채, 수류탄, 고압 방전 코로 잡은 괴물이 각각 같은 종류로 다시 나오고, 다시 잡으면 현상금이 절반($20 → $10)
- 전압 100에서 1스테이지는 괴물 1마리 그대로, 5스테이지는 6마리에서 8마리로 늘어남
- 도박 기계 5종을 두 번씩 실제로 돌려 가격과 지급액이 맞음. 100만 번 추첨 회수율: 돌림판 60.9%, 777 60.2%, 푸셔 58.9%, 파칭코 52.1%, 뽑기 현금 43.9%
- 서거나 앉은 자세에서 고압 방전 코 150W 피해, 과출력 노즐을 쓸 때 코끝이 괴물에 닿음(4~6cm)
- 게임 안 확인 동안 게임 코드의 콘솔 오류 0

### 남은 항목

- 두 명 이상 접속한 상태와 Windows 빌드 실행은 이 기록을 쓸 때 확인하지 못함. 동료 피해는 가짜 동료 캐릭터로 확인함
- 상점에서 보고 눌러 9종을 사는 것은 합치기 전 코드에서만 확인함
- 리스폰은 대기 시간을 50분의 1로 줄여 확인함. 실제 120~300초를 기다려 보지는 않음
- 방전할 때 코는 늘어진 채이고 번개가 코끝이 아니라 코 뿌리에서 나감(0.29.0에도 있던 동작)
- 벽과 천장의 거미를 떨어뜨리는 것은 천장 상태를 만들어 확인했고, 실제로 벽을 타는 거미를 때려 보지는 않음
- 1인칭에서는 무기만 보이고 쥔 앞발은 보이지 않음
- 난이도, 가격, 피해량, 새 동작의 느낌은 직접 플레이하며 맞춰야 함

[개발 로그](Docs/Devlog/2026-12-28-v0.30.0.md)

## [0.29.0] - 2026-12-26

전기두더지: 실제로 깨진 벽, 75% 크기 캐릭터와 슬라임 시체, 손에 드는 Tab 지도, 가전 전력량 재설계, 괴물 등급별 마릿수

### 변경

- 깨진 벽: 그림 대신 실제로 부서진 벽을 만듦. 금, 패임, 엿보는 구멍, 앉아서 기어가는 구멍, 걸어서 지나가는 무너진 통로. 우주선이 박힌 곳에 가까울수록, 스테이지가 오를수록 많이 부서짐
- 괴물 길찾기를 더 촘촘하게 계산해서, 가구 사이가 좁아 괴물이 못 들어가던 방을 줄임
- 캐릭터: 크기를 75%로 줄임(히트박스, 눈높이, 앉기 포함). 스태미나가 차는 연출과 숨소리를 차분하게 함
- 시체: 녹아내린 슬라임으로 바꿈. 떨어지면 퍼지고, 밀면 출렁이고, 들면 늘어짐
- Tab 지도: 두 앞발로 드는 패드로 바꿈. 지도 해상도를 두 배로 올리고 격자, 거리 원, 바라보는 방향, 북쪽 표시를 넣음
- 가전 전력량: 실제 크기로 5등급(초소형 20~40W, 소형 60~110W, 중형 130~240W, 대형 300~500W, 초대형 600~1000W). 목표치는 그 판에 나온 가전 합계의 60%
- 값을 함께 맞춤: 환전 6W당 $1, 1스테이지 전기 요금 $50, 전등 30W, 배전반 80W, 전력 문 100W. 냉장고는 한 맵에 최대 1대. 괴물 전력은 그대로
- 괴물 마릿수: TV 괴물은 한 맵에 1마리, 꽂아줘는 2마리까지. 전압이 올라 늦게 들어오는 괴물은 TV가 아니며 1스테이지에서는 거미가 들어옴
- TV 괴물: 식탁 위 사람을 두고 물러나다 놓치던 문제, 매달린 전등에 매번 막히던 자리, 낮은 가구에 돌진을 반복하던 문제를 고침
- ProtocolVersion 15. 이전 버전과는 접속되지 않음

### 검증

- 맵 300개(스테이지 1~5): 생성 오류 0, TV 최대 1마리, 꽂아줘 최대 2마리, 목표치는 맵 전력의 58~60%
- 바닥 없는 빈틈으로 뚫린 구멍이 300개 중 5개 맵에서 나와 고침. 고친 뒤 0개
- 프리팹 142개와 씬 물체 57개의 접속 번호에 틀리거나 겹친 것 없음. 히트박스 검사에서 걸린 것 없음. 배포용 스크립트 컴파일 통과
- 깨진 벽 1640개의 보이는 모양과 충돌이 모두 일치. 기어가는 구멍 14번, 무너진 통로 9번 모두 통과, 1213번 걸어서 끼임 0(마지막 수정 전 코드)
- 작아진 캐릭터 상대로 TV 괴물: 정면 돌진 12/12, 1.2m 옆으로 피하면 0/12, 박치기 12/12, 계단 12/12, 가구 밑 28/28, 숨어서 놓치면 0/12. 가구 위 132곳 중 130곳은 12초 안에, 2곳은 15~16초에 맞음
- 벽 근처에서 튕긴 320번 중 맵 밖으로 나간 것 0
- 혼자 방장으로 1스테이지, 상점, 2스테이지, 전멸 뒤 재시작까지 콘솔 오류 0

### 남은 항목

- 두 명 이상 접속한 상태와 Windows 빌드 실행은 확인하지 못함
- 벽 실험 320번 중 4번은 플레이어가 벽 너머에 있었음. 무너진 통로를 지난 것으로 보이지만 위치를 따로 확인하지 못함
- 괴물이 못 가는 방이 있는 맵이 300개 중 8개 남아 있음
- 1스테이지를 목표만큼만 채우고 떠나면 $26~36를 벌어 첫 요금 $50를 못 냄
- Tab 지도가 화면의 32%를 가리고, "위험" 글자가 흐리며, 왼팔이 왼쪽 아래 숫자를 가림. 기어가는 구멍은 지도에 나오지 않음
- 무너진 통로 근처에 구덩이가 있으면 TV 괴물에 튕겨 빠질 수 있음
- 완전히 늘어진 시체는 겉모습과 충돌이 최대 3.4cm 어긋남

[개발 로그](Docs/Devlog/2026-12-26-v0.29.0.md)

## [0.28.0] - 2026-12-25

전기두더지: TV 괴물을 새 모델과 동작으로 다시 만들고, 가구 위와 아래의 사람도 공격하게 함

### 변경

- 새 모델과 동작 15종(걷기, 추격, 뒷걸음, 박치기, 돌진, 점프, 걷어차기, 기절, 죽음 등). 화면에는 상태에 따라 바뀌는 얼굴이 나오고, 방송 소리는 가까울수록 크게 들림
- 가구 위에 있는 사람에게는 뒤로 물러났다가 점프해서 돌진하고, 쫓기다가 가구 밑에 숨은 사람은 옆에서 걷어참. 들키지 않고 숨은 사람은 걷어차지 않음
- 공격은 몸이 실제로 닿을 때만 맞음. 가까운 박치기에는 0.42초쯤 예고 동작이 있음
- 빗나간 돌진이나 점프로 벽에 부딪히면 기절함. 점프로 이미 사람을 맞혔으면 기절하지 않음
- 계단 위의 사람은 계단 옆면으로 돌진하지 않고 입구로 돌아가서 쫓음
- TV 괴물과 겹치면서 플레이어가 벽을 뚫고 맵 밖으로 밀려나던 버그를 고침
- 전력 5000W, 속도, 피해량은 그대로
- ProtocolVersion 14. 이전 버전과는 접속되지 않음

### 검증

- 벽 옆에서 공격받는 실험: 고치기 전에는 320번 중 47번 벽을 통과했고, 고친 뒤에는 돌진 320번, 박치기 320번, 추격 200번 모두 0번. 점프 착지를 마지막으로 고치기 직전 코드로 160번 다시 돌려 0번
- 돌진(60fps와 20fps): 정면은 12번 모두 맞고, 옆 1.2m 이상, 등 뒤, 벽 뒤는 모두 0번
- 박치기: 가만히 있으면 12번 모두 맞고, 바로 피하면 36번 모두 피함
- 가구 14곳 위의 사람: 점프 13번 중 12번 맞음. 책상, 탁자, 1인 침대 밑 반대편은 36번, 더블 침대는 2번 모두 맞음. 계단 위는 12번 모두 맞음
- 죽음 장면 4번 정상(마지막 수정 전 코드). 컴파일 오류 0, 히트박스 검사에서 걸린 것 없음

### 남은 항목

- 두 명 이상 접속한 상태와 Windows 빌드는 확인하지 못함
- 옆으로 돌면서 물러날 때 옆걸음 동작이 없어 발이 눈에 띄게 미끄러짐(뒷걸음은 한 걸음에 약 0.24m)
- 좁은 곳에서는 점프 중이나 착지 때 몸이 옆 가구나 벽에 겹침. 보통 0.14m, 가장 심한 곳은 0.40m
- 침대나 소파처럼 낮은 가구 위의 사람에게는 점프 대신 돌진이나 박치기를 할 때가 있음
- 상점의 초록색 대형 쓰레기통 위에 있는 사람은 맞히지 못한 적이 있음

[개발 로그](Docs/Devlog/2026-12-25-v0.28.0.md)

## [0.27.2] - 2026-12-24

전기두더지: 직접 만든 한글·숫자 글꼴을 게임 전체에 적용

### 변경

- ElecMole Panel: 투박한 판금 느낌의 본문 글꼴을 새로 그림. 한글 11,172자 전체, 낱자모, 숫자, 기본 영문과 게임에서 쓰는 기호. 숫자는 모두 같은 폭
- ElecMole Meter: 체력·스태미나·전력 숫자용 굵은 7세그먼트 글꼴. 숫자를 덧그려 굵게 하던 외곽선 효과는 획이 뭉개져서 뺌
- HUD, 방 화면, 상점, 단말기, 송신기, 지도, CCTV가 모두 새 글꼴을 씀. 상점 간판의 Do Hyeon과 숫자의 DSEG7은 더 이상 쓰지 않음
- 작은 글자(12~17)는 12로 줄이지 않고 14 이상으로 표시. 단말기와 송신기 화면의 글자를 3배 해상도로 그려 가까이에서도 선명함
- 글꼴은 tools/font/make_font.py가 그림. 다른 글꼴의 윤곽을 가져오지 않음

### 검증

- 에디터에서 방장 1명으로 실행해 1920x1080 화면으로 방 화면, HUD, 상점 상품 설명·가격표·포스터·영수증, 단말기, 송신기, 지도, CCTV를 눈으로 확인
- 화면의 글자 249개를 이전 글꼴과 비교해 새로 넘치는 글자가 없음을 확인(상점 돈 표시판만 폭이 조금 늘었고 칸 안에 들어감)
- 컴파일 오류 0

### 남은 항목

- Windows 빌드와 두 명 접속은 이번에 실행하지 않음
- 전멸 화면과 처치 장면은 실제로 띄워서 보지 않음
- 중국어·일본어 전용 글꼴은 아직 없음(Fusion Pixel 유지)
- 쓰지 않게 된 DSEG, Do Hyeon, IBM Plex 글꼴 파일이 Resources에 남아 있음

[개발 로그](Docs/Devlog/2026-12-24-v0.27.2.md)

## [0.27.1] - 2026-12-24

전기두더지: 저장된 프리팹 접속 번호 바로잡기

### 변경

- 프리팹 8개(ConnectionAvatar, PlayerCorpse, DecoyBulb, DecoyCassette, GadgetMat, GadgetEmp, GadgetBattery, GadgetKettle)에 저장된 GlobalObjectIdHash가 옛 값이던 것을 Unity가 계산하는 값으로 맞춤. 이 중 6개는 서로 같은 값이었음
- 보통은 에디터와 빌드가 다시 계산해서 맞지만, 재계산이 안 되면 방장과 참가자의 프리팹 목록이 달라져 NetworkConfig mismatch로 접속이 거절될 수 있음
- ProtocolVersion은 13 그대로. 접속 승인이 버전을 비교하므로 0.27.0과 0.27.1은 서로 접속되지 않음

### 검증

- 프리팹 140개와 씬 오브젝트 57개의 저장된 값이 v0.27.1 빌드에 모두 들어 있고, 프리팹 140개는 계산한 값과도 같음
- 이 PC에서 게임 두 개를 직접 연결(127.0.0.1)해 접속, 재접속, 상점, 전멸, 새 판까지 실행: 실패 0, 오류 0

### 남은 항목

- v0.27.0에서 친구의 접속이 NetworkConfig mismatch로 거절된 진짜 이유는 확인하지 못함. 친구 게임이 옛 버전이었을 수도 있음
- PC 두 대로 Relay를 거치는 접속은 확인하지 못함

[개발 로그](Docs/Devlog/2026-12-24-v0.27.1.md)

## [0.27.0] - 2026-12-23

전기두더지: 인게임 대규모 업데이트. 가전과 괴물의 반응, 새 괴물 3종, 건물 전압, 음성, 특수 스테이지, 의뢰와 전기 요금, 방 정리

### 변경

- 가전: 코드가 달린 가전, 빨거나 넣을 때 10종이 다르게 반응, 과흡입(Shift, 2배 빠르고 시끄러움), 배가 불러 오는 통, 감전과 떨어진 전력 웅덩이, 맵마다 과충전 가전 하나
- 이동: 바닥마다 다른 발소리, 지친 숨, 높은 데서 떨어지면 납작, 구덩이 끝에 3초 매달리기와 끌어올리기, Z/C로 기울이기, 다치면 절뚝이며 핏방울
- 괴물: 새 3종(기어다니는 멀티탭, 이불 귀신, 걷는 주전자), 숨은 곳 뒤지기와 숨 참기, 돌아다니는 순찰, 위장한 가전 구별 단서, 우주선 창밖을 지나는 괴물
- 스테이지: 건물 전압 4단계(1~2스테이지는 천천히), 특수 스테이지 4종(전등 없음, 안개, 주전자, 거미), 스테이지 끝 칭호, 전멸 장면과 강화 하나 가져가기, 구조비
- 협동: 거리에 따라 들리는 음성과 무전(Vivox), 코로 가리키기(휠을 누르고 있는 동안), 유령의 장난, CCTV와 지도 표시, 동료 통에서 빨기, 부은 만큼 되살리기
- 맵: 서랍 뒤지기와 동전과 쪽지, 전력을 넣어 여는 문, 배전반, 시끄러운 가구, 물웅덩이, Tab 지도 표시, 나라별 장치
- 소리와 연출: 전압과 추격에 따라 바뀌는 배경음 층, 방 크기별 울림, 괴물이 다가올 때 전등과 라디오 반응, 괴물별 처치 장면, 송신기 완충 연출
- 효과음: v0.27 소리와 바닥 발소리를 CC0 실제 녹음을 다듬은 것으로 모두 교체. 바닥마다 발소리 6가지를 번갈아 냄. 출처는 Docs/Audio/SFX_SOURCES.tsv
- 코에서 나는 "뽁" 소리와 고개가 튕기는 동작은 가전에서 코를 뗄 때만 남
- 송신기를 다 채우면 바로 출발할 수 있음(v0.26.2와 같음)
- 상점: 전기 요금($70에서 시작, 5스테이지 $160), 상품 맡아 두기, 단점이 있는 강화, 저주 캡슐, 의뢰 게시판
- 방 정리: 바닥과 벽 소품을 줄이고 벽 쪽으로 모음. 여는 가구와 옷장은 늘림
- 구덩이 둘레 길을 넓혀 괴물이 못 가던 방을 1189개 중 151개에서 7개로 줄임
- 만든 게임에서 여닫이문을 그냥 통과하던 오류, 늦게 들어온 사람에게 문이 상자로 보이던 오류를 고침
- 괴물이 바닥 소품을 뚫고 다니던 것을 고침. 소품은 길, 문, 서랍, 옷장, 배전반 앞을 막지 않고 가전에 박히지 않는 자리에만 놓임. 경사로 옆 보에도 충돌이 생김
- 난간 가로대 사이의 보이지 않는 벽을 없앰. 서거나 웅크리면 막히고, 납작 엎드리면 아래 가로대 밑으로 빠져나감(구덩이면 매달림). 괴물은 난간을 넘지 못함
- 갑판에 오르는 계단이 격자 철판 경사로로 바뀜. 보이는 모양과 밟는 모양이 같고, 오르는 자리에는 가구를 두지 않음
- 우주선이 뚫고 들어온 자리의 부서진 벽과 철판에 충돌이 생김. 옆문을 가리던 조각은 벽 쪽으로 옮김
- 전기 요금을 출발 전에 우주선 화면과 상점 영수증에서 볼 수 있음
- 시작할 때 CCTV가 한 대도 안 켜지던 오류, 좁은 맵에서 CCTV가 모자라던 문제를 고침
- 닫힌 옷장 틈으로 괴물이 보던 것, 코가 옷장 문 밖으로 나오던 것, 가만히 있어도 옷장 문이 열리던 것을 고침
- 구덩이로 떨어진 시체가 끝없이 떨어져 되살릴 수 없던 것을 고침(우주선으로 돌아옴)
- 참가자에게 과충전 가전의 전기선이 안 보이던 것, 늦게 들어온 사람에게 바닥 장식이 다르게 깔리던 것을 고침
- 꼬여 있던 캐릭터 히트박스를 다시 굽고, 시체를 들 때 느려지던 것을 줄임
- 상점 도중이나 출발 뒤에 들어온 사람, 나간 사람의 지도 표시, 새 방에 남던 스테이지 번호를 바로잡음
- 우주선 화면 도움말, 멈춤 화면 조작 목록, 상점 화면 겹침 정리. 프로토콜 버전 13(이전 버전과 함께 할 수 없음)

### 검증

- 배치 컴파일 오류 0, CoOp/Audit/Hitboxes 표시된 문제 없음
- 항목별 자동 검사: 실제 게임 장면에서 방장 한 명으로 실행. 2번째 사람이 필요한 항목은 방장이 만든 몸으로 대신함
- 1~5스테이지 연속, 상점 왕복, 전멸 뒤 새 게임 통과
- 한 PC에서 빌드 두 개로 접속: 전력 빨기, 죽기와 되살리기, 구조, 상점 도중 참가, 나가기, 새 게임. 화면 없이 돌림
- 맵 40개로 길과 CCTV, 24개로 걸리는 시간, 36개로 방 정리 전후를 잼
- 같은 스크립트로 v0.26.2와 프레임 시간 비교: 1스테이지 3.3~3.9 → 3.4~4.1 ms, 5스테이지 5.6~6.2 → 5.2~5.6 ms
- 확인하지 않음: 진짜 마이크와 Vivox 연결, 두 사람이 실제로 하는 플레이, 다른 PC끼리의 접속, 새 소리를 귀로 듣기
- 가끔 실패하는 검사 둘(3번 중 1번쯤, 원인 못 찾음): 옷장에서 괴물에게 끌려 나오기(c1), 괴물 순찰 위치 비율(c2)

### 남은 항목

- 음성은 Unity 대시보드에서 Vivox를 켜야 됨(Docs/VOICE.md)
- 새 맵을 만들 때 멈추는 시간이 에디터에서 5스테이지 0.46~0.63초에서 0.75~1.16초로 늘어남
- 전력 문에 두 번째로 넣은 전력이 0 W였던 일이 한 번 있었음. 원인으로 보이는 코드를 고쳤고 다시 나오지 않았지만 재현으로 확인하지는 못함
- 괴물이 못 가는 방이 아직 드물게 있음(1189개 중 7개). 플레이어는 모두 갈 수 있음
- 문턱 높이가 25 cm 안쪽인 소품(깡통, 휠, 책, 뼈)은 걸어서 넘어감. 넘어간 뒤 점프해야 나오는 틈이 생기지 않게, 이런 소품 옆에는 다른 물건을 놓지 않음

[개발 로그](Docs/Devlog/2026-12-23-v0.27.0.md)

## [0.26.2] - 2026-12-22

ElecMole: capsule machines, pachinkos, 777 machines and the cell pusher rebuilt to match the prize wheel

### 변경

- New models (tools/blender/make_machines.py): mahogany, brass, velvet and lacquer cabinets with rounded tops and seated bulbs, clear glass, metal pins and windmills, raised pocket numbers, two-coloured capsules, reel pictures in relief. No names or explanations on the machines
- Capsule machine: the crank turns in four heavy clicks and churns the capsules, the capsule rolls out, trembles and its lid flies open, a gem in the prize's colour rises out
- Pachinko: the ball hops from pin to pin and bounces in its pocket, the windmills whirl, the pocket it lands in lights up
- 777: sprung lever, reels land with a bounce, the bulbs flicker when the first two reels match, a win blinks the pay line's arrows and the reels
- Cell pusher: the plate nudges the pile, the dropped cell bounces, the spilled ones tip over the edge and tumble
- Shared light and sound show for wins and jackpots (CasinoShow.cs), also used by the prize wheel. Odds, payouts, prices and play times are unchanged
- The old one-piece capsule model moved to Assets/_Game/_Unused

### 검증

- Batch-mode compile without errors; CoOp/Audit/Hitboxes: nothing flagged
- Scripted play as a single host through the look-and-click path: 3 capsule, 4 pachinko, 3 slot and 3 pusher plays in the final run; the money changed by the payout minus the price each time and every pachinko ball ended in the pocket that paid. Some results were chosen for the film
- Before/after stills and sample frames of each film looked at

### 남은 항목

- No run with two real players: the machines on a client's screen are untested
- The new sounds reuse existing clips at other pitches and were not listened to

[개발 로그](Docs/Devlog/2026-12-22-v0.26.2.md)

## [0.26.1] - 2026-12-22

ElecMole: the prize wheel rebuilt as a lacquered wood and brass casino machine, JACKPOT on its jackpot slice

### 변경

- The jackpot slice reads JACKPOT in raised letters instead of x10 (it still pays x10); x2 and x5 are larger raised marks. No other writing on the machine
- New models (tools/blender/make_roulette.py): round mahogany case with a velvet ring of 26 seated bulbs between brass rings, brass rim, dividers and ball-headed pins, a turned hub with a turret, a sunburst over a gem pointer, a cabinet with fluted columns and buttoned velvet, a sloped console with three gem buttons and one, two or three inlaid chips under them
- Each of the 24 slices is its own glossy lacquered mesh built from RouletteWheel.Multiplier, so picture and payout always agree
- Spin: 6.6 s (was 5.5); the pins bend the pointer, at the end a pin leans on it and the wheel rocks back into its slice. Bulbs run round with the wheel, the slice it stops on lights up, a jackpot gives 6 s of rainbow lights with chimes and coins. Odds and payouts are unchanged
- The result text rises in front of the hub instead of over the top of the machine
- The first wheel face mesh and wedge materials moved to Assets/_Game/_Unused

### 검증

- Batch-mode compile without errors; CoOp/Audit/Hitboxes: nothing flagged (roulette 62 mesh colliders)
- Scripted play as a single host: four spins by looking at a button and clicking; every time the slice under the pointer was the drawn one and the money matched. One draw was the game's own, the x2, jackpot and losing results of the other three were chosen for the film
- Before/after stills and the pointer's bend at the stop looked at frame by frame

### 남은 항목

- No run with two real players: the wheel on a client's screen is untested
- The jackpot sounds reuse existing clips at other pitches and were not listened to

[개발 로그](Docs/Devlog/2026-12-22-v0.26.1.md)

## [0.26.0] - 2026-12-22

ElecMole: 5-8 random goods per shop visit on one counter, no writing on the counter or the gambling machines

### 변경

- Shop stock: every visit the host draws 5-8 of all 33 goods (permanent upgrades, consumables, ship upgrades, slot pouch) and everyone sees them spread evenly along one 3.4 m display counter in the middle of the store; the rest are hidden and the host refuses to sell them. Prices 90-115%, small stocks and rebuy markup are unchanged; the one 30-50% sale is always on a good on show
- The six old display counters are gone; the short counter model moved to Assets/_Game/_Unused/Art/Props/Shop, the long one is ShopLongCase (tools/blender/make_shop.py, which can now export chosen models only). Each good carries its own price tag
- No writing on the gambling machines: titles, price stickers and bet labels removed from the gacha, pachinko, roulette, slots and pusher; the wheel's jackpot slice says x10 instead of a word. Kept: pachinko pocket numbers and wheel multipliers (payouts), and the HUD text when looking at a machine
- No category signs over the goods; the price tags stay, and a sale's two lines now fit on the tag
- The shop was rebuilt whole, which also applied the v0.25 builder's moves of the lounge chair, side table, dartboard and picture that the saved scene had missed (the chair no longer stands in front of the slots)
- RoomLimits.ProtocolVersion 11 -> 12: every player needs this version

### 검증

- Batch-mode compile without errors; CoOp/Audit/Hitboxes: nothing flagged
- Scripted play as a single host, three shop visits with real departures between them: 5, 7 and 8 different goods on the one counter, one sale each; one good per visit bought by looking and clicking (money and restocking checked); a hidden good asked for directly is refused
- 600 draws in play: counts 5/6/7/8 about equally often, all 33 goods come up, always exactly one sale and always on a good on show
- Before/after stills of all five machines and the store looked at

### 남은 항목

- No run with two real players: the drawn goods on a client's screen are untested
- A ship upgrade the team already owns can still be drawn (it then says it is owned)

[개발 로그](Docs/Devlog/2026-12-22-v0.26.0.md)

## [0.25.0] - 2026-12-22

ElecMole: shop part two - character upgrades, monster counters, ship upgrades, roulette, 777 slots and a coin pusher

### 변경

- Character upgrades (buyer only, kept): turbo suction motor $45 (+15% suck speed, stacks to 4), stretchy nose $35 (latch 2.3 -> 2.8 m, free reach 1.7 -> 2.2 m), mole eyes $40 (+30% dark vision), high-beam flashlight $25/$60/$120 (brighter and longer, the TV notices it 6 m further per tier), crouch charge $30 (stamina regen x2 crouched), sprint legs $40 (+10% run), rubber soles $40 (footstep radius -40%), radio antenna $50 (teammates and bodies on the Tab map), static fur $120 (a monster that hits you is stunned 1 s, 10 s cooldown), nose-to-nose $20 (suck from a teammate tank)
- Monster counters: overvoltage mat $25 (stun 4 s, stores the monster 200 W), EMP grenade $30 (6 m, 3 s stun, lamps off 20 s), wind-up clamp $20 (spider off your own head), electronic door lock $20 (60 s, a TV charging into it is stunned twice as long), breaker remote $25 (lamps within 10 m off 30 s), portable battery $35 (200 W thrown), transformer adapter $100 (permanent, monster share 10% -> 25%), fake appliance $10 (a 1500 W kettle look-alike, -5 HP and a scream), return beacon $80 (back to the ship after 5 s with a carried body)
- Ship upgrades for the team: rescue teleporter $300 (T on a ship CCTV feed pulls a teammate or body home, 45 s), horn $150 (terminal Ship tab, map-wide, 30 s), fast delivery $150 (5 s -> 2 s), efficient exchanger $400 (10 W -> 8 W per $1)
- Shop rules: prices 90-115% per visit with one 30-50% sale, rebuying an upgrade +25% each time, EMP and beacon stock 1-2, bounty $20-50 for draining a monster to death, gacha prizes add decoy bulb, fake kettle and a very rare transformer, the ship terminal gets Tools/Defense/Ship tabs at +20%
- Gambling corner: electric roulette wheel ($5/$10/$25 buttons, 24 slices, x2/x5/x10, return 0.96), three 777 slot machines ($3, three reels, 777 x100, return 0.93), battery-cell pusher ($1, 0-15 cells at $1, return 0.93); host decides, team money pays
- Models and HUD icons made in Blender (tools/blender/make_casino.py); four more display counters; builder ElecMoleCasino.cs (CoOp/Setup/Build ElecMole shop v0.25), gadget prefabs, PlayerTankTap on the player, consumables on the supply station tray
- RoomLimits.ProtocolVersion 10 -> 11: every player needs this version

### 검증

- Batch-mode compile without errors; CoOp/Audit/Hitboxes: nothing flagged
- Scripted play run as a single host: all ten upgrades and the ship upgrades bought by looking and clicking (rebuy price and sale checked, slots-full refusal checked), roulette, slots and pusher played with the money settled, and on a real map EMP and mat stunned a TV walker, the mat and the battery held 200 W, the fake kettle hurt 5 HP, the door lock held 60 s, the breaker turned 2 lamps off and the beacon brought the player 39 m home

### 남은 항목

- No run with two real players: client-side requests and displays (roulette button choice, tank tap, rescue teleporter, antenna dots) are untested
- Not play-tested: clamp on a real spider latch, static fur on a real hit, rescue teleporter, horn, locked-door TV charge stun, bounty payout
- Monsters do not path around a locked door; prices and odds are first guesses

[개발 로그](Docs/Devlog/2026-12-22-v0.25.0.md)

## [0.24.0] - 2026-12-20

ElecMole: eight new shop items and consumable slots

### 변경

- Shop shelves: big tank $50 (+100 W, stackable), insulating fur $45 (leak on hit 25 -> 15 -> 5 %), discharge nose $90 (right click, 50 W, 2 s stun, 3 s cooldown), multimeter $40 (watts left within 8 m, through walls; a disguised fan reads ???), slot pouch $80 then $100 (+1 slot, 4 at most)
- Consumables: decoy bulb $15 (30 s of light, lures the TV walker), decoy cassette $15 (20 s of music, lures the fan crawler), defib pads $60 (a dead teammate stands up on the spot with 30 health)
- Consumable slots (PlayerItems, ItemHud): 2 to start with, keys 1-4 pick, R uses; a full set refuses the purchase, dying empties them
- Permanent upgrades belong to the buyer only and stay across stages; looking at a shelf item shows its name, price and effect (ItemHud product card)
- Models made in Blender (tools/blender/make_shop_items.py), two more shop counters, menu CoOp/Setup/Build ElecMole shop items
- RoomLimits.ProtocolVersion 9 -> 10: every player needs this version

### 검증

- Batch-mode compile without errors; CoOp/Audit/Hitboxes: nothing flagged
- Scripted play run as a single host: every item bought by looking and clicking, then used; refusals (slots full, maxed, no money, under 50 W) and the carry-over to the next stage checked

### 남은 항목

- No run with two real players: the defib test used a stand-in teammate on the host, and client-side display and requests are untested
- Multimeter tags can overlap each other and the tank gauge when many appliances are close
- Prices and durations are first guesses, not balanced by play

[개발 로그](Docs/Devlog/2026-12-20-v0.24.0.md)

## [0.23.0] - 2026-12-20

ElecMole: shop between stages with a gambling corner

### 변경

- Shop between stages (StagePhase.Shop, ShopFlow): 8 s after an escape everyone, the dead and the left-behind included, is brought to the shop; the depart button starts the next stage with the team money and upgrades kept
- Shelf boosters: max health +20 for $40, max stamina +10 for $30, kept across stages (PlayerHealth.HealthBonus, FirstPersonController.StaminaBonus); HUD shows the raised caps
- Gambling corner: gacha machines ($5 a pull) and pachinko machines ($2 a ball)
- Shop models made in Blender (tools/blender/make_shop.py), shop materials, the ceiling tile surface back from _Unused, shop room built by CoOp/Setup/Build ElecMole shop
- Shop signs and popups use Do Hyeon with IBM Plex Sans KR as fallback (GameText.ShopFont); the rest of the game keeps its font
- Dev tools: go to the shop with +$200; the hitbox audit also covers the shop

### 검증

- Git review only in this commit step: no compile, play check or Unity batch run (the Editor was open)

### 남은 항목

- Play check, hitbox audit and two-player (MPPM) run not done for this update
- RoomLimits.ProtocolVersion left at 9 although the shop adds replicated values; players must be on the same version

[개발 로그](Docs/Devlog/2026-12-20-v0.23.0.md)

## [0.22.0] - 2026-12-11

ElecMole: smaller map (5 m cells, 2 m corridors), stamina points, nose clear of the eye, Tab map

### 변경

- Map scale: 8 m -> 5 m cells, corridors and doorways 3 m -> 2 m, inner doorways 1.1 m, tall halls 3x3 cells = 15 m, baths 2.4 x 1.3 m, smaller pit island and decks; swing door prefabs rebuilt from MapPlan.DoorWidth; the ship is unchanged
- Stamina in points: starts at a max of 30 (FirstPersonController.StartMaxStamina, MaxStamina can grow later), about 2 s of running from full, about 10 s back; HUD shows /30
- First person: the stretched nose no longer cuts through the camera (MoleRig.KeepClearOfEye keeps it out of a cone around the view axis)
- Tab map (hold Tab, PlayerMapView): R.E.P.O.-style analog camcorder/CRT look (Resources/MapCamcorder.shader) in a plastic monitor case; only visited rooms outlined, the current room filled, unvisited rooms behind a doorway as ?, player-centred and rotated with the view; a deck page in halls with decks, switched by height; only appliances the player has aimed at (yellow outline) appear as dots

### 검증

- Batch-mode captures of the Tab map pages and of the first-person nose (local capture tools)
- Compile and play check left to 우성's play test (not run in this commit step)

### 남은 항목

- Hitbox audit and two-player (MPPM) run not done for this update
- The Tab map was only seen locally; it sends nothing over the network

[개발 로그](Docs/Devlog/2026-12-11-v0.22.0.md)

## [0.21.0] - 2026-12-09

ElecMole: clock spider webs, thread drop, ringing latch, four-joint legs

### 변경

- Webs: every 5-9 s the clock spider spins a procedural web (SpiderWeb shader, SpiderWebs) on the floor or ceiling, on walls while climbing and across ceiling corners; stepping on one slows the player and tears it, and the spider comes to look
- Thread attack (R.E.P.O. Pony as reference): from the ceiling it lowers itself on a thread to head height, hangs, then leaps at the head; a miss lands with a shove; too far and it climbs back up
- Latched: the alarm keeps ringing (muffled loop); after 3 s it gets loud and every other monster within 9 m growing to 26 m (6 m inside a wardrobe) hunts the victim; periodic bites; lets go by itself after 20 s
- Seen by others it sits on the victim's real crown: their skinned mesh is baked once into a head map (TempMonster.HeadSurface) and the claws grip the scalp, one leg re-gripping at a time, faster when loud
- Legs re-rigged from the Tripo source with four joints each (Upper, Lower, Meta, Foot); a four-joint IK with a bowed shin and slanted tarsus; procedural walking on the floor too, rest spots sized to each leg's reach so the shorter back legs no longer drag
- Clock spider hulls re-baked for the new bones (CoOp/Hitboxes/Bake character hulls); ProtocolVersion 9

### 검증

- Batch-mode play capture (host alone, generated map): web spun and torn with slowdown, wall climb with wall and corner webs, thread drop and latch, head cling from another view, victim view, a TV walker came for the ringing victim
- Per-leg step log while walking: every claw stayed within its leg's reach; back legs step about 1.4x as often as the front ones
- Hitbox audit after the re-bake: clean (Creature_ClockSpider 8% empty, 0% missing); compile clean after merging main v0.20.2

### 남은 항목

- Two-player (MPPM) run not done: the head cling, alarm loop and webs on a remote peer were only seen from the host
- Low-poly mesh creases a little at the back legs' hips when seen up close

[개발 로그](Docs/Devlog/2026-12-09-v0.21.0.md)

## [0.20.2] - 2026-12-09

Walking no longer snaps back every 1.2 s

### 변경

- Cause: the wedged check (v0.20.0) read a full 32-slot overlap buffer as "blocked". The player's own ~270 body hulls (dozens on the nose) filled it, so walking in the open counted as wedged, the capsule shrank and Unwedge teleported the player about 15 cm (usually backwards) every 1.2 s
- FirstPersonController: the stand-up, flat and wedged capsule checks share one query whose buffer grows until it holds every overlap; only colliders that are not this player count
- SkinnedHitboxes.Cast grows its buffer the same way, so a ray out of a body never loses a wall behind its own hulls (camera face offset)
- Not a network problem: player movement is owner-authoritative (no server correction); the other player only mirrored the jumps
- The automatic slip-out (Unwedge) is removed (응태: it caused glitches). A wedged player still gets the thinner, squishy body and can jump without a floor, but the game never moves them by itself

### 검증

- Unity Editor Play Mode, host alone: before the fix, walking forward jumped back 102-150 mm every ~72 frames (1.2 s) with wedged=true and squeeze=1 in open space
- After the fix: 240 frames walking forward, no backward step, wedged=false and squeeze=0 the whole time, also pressed against a wall
- Crouch then release in the open: stands back up (height 1.5); no new console errors, compile clean
- After removing Unwedge: walk 240 frames with no backward step and no wedged state, jump peaks at 1.03 m and lands, crouch and stand up work, compile clean

### 남은 항목

- Two-player (MPPM) run not repeated for this fix; the cause is owner-local, so the remote view follows from the host test
- A genuinely wedged player (between furniture) was not re-tested by hand: they now get out only by jumping or walking with the squeezed body

[개발 로그](Docs/Devlog/2026-12-09-v0.20.2.md)

## [0.20.1] - 2026-12-09

2-player auto test follows the generated map; sewing machine and VCR hitboxes tightened

### 변경

- tools/e2e-elecmole.ps1 reads the run's transmitter target, picks appliances by power near the ship door, and finds the nearest desk or table to hide under, instead of fixed names and numbers
- The test stops drinking when the nose tank (500 W) is full, and waits for a clone editor that is still recompiling
- Sewing machine (11% to 6% empty) and VCR (13% to 0%) are cut on a finer grid with more pieces
- CoOp/Audit/Hitboxes measures prefabs in a scratch scene, so it no longer leaves the open scene modified

### 검증

- tools/e2e-elecmole.ps1: 47/47 passed twice
- CoOp/Audit/Hitboxes: clean (0 flagged)

### 남은 항목

- Carrying a body into the ship failed once in three test runs (dropped near where it died); passed the other two

[개발 로그](Docs/Devlog/2026-12-09-v0.20.1.md)

## [0.20.0] - 2026-12-09

Hitboxes match every model exactly; a wedged player can squeeze or jump back out

### 변경

- Top rule in CLAUDE.md/AGENTS.md: every prop, facility, player (nose included) and monster has colliders that match its visible model; no invisible solid space
- Static props use their own meshes; moving props use convex pieces cut at their waists (ElecMoleHitboxes, CoOp/Hitboxes menus)
- Players, monsters and corpses use per-bone convex pieces that follow the animated pose, eyes and eye sockets included (SkinnedHitboxes)
- CoOp/Audit/Hitboxes measures empty and missing volume per object and writes Logs/HitboxAudit.tsv
- A wedged player gets a smaller, softer body, can jump without ground and is nudged to the nearest free spot
- Collider meshes are readable so the runtime NavMesh builds from them in a player

### 검증

- CoOp/Audit/Hitboxes: 2 of all props flagged (sewing machine 11%, VCR 13% empty); player 2% empty, 0% missing
- 2-player play mode: host, join, setup, ship door, CCTV power and view pass; no console errors

### 남은 항목

- Sewing machine and VCR hulls still hold 11-13% empty space
- Some convex pieces exceed PhysX's 256-face limit and use its partial hull (warning only)
- tools/e2e-elecmole.ps1 expects an older map (kettle lure, 2500 W transmitter) and stops at the lure step
- The wedged-player escape was not exercised in play mode

[개발 로그](Docs/Devlog/2026-12-09-v0.20.0.md)

## [0.19.14] - 2026-12-09

Performance: CCTV feeds no longer re-render the map every frame

### 변경

- The ship's CCTV wall redraws one camera tile 12 times a second instead of every frame
- The desk monitor feed redraws 15 times a second while nobody sits at it (live every frame while viewing)
- The CCTV renderer no longer runs SSAO and its depth-normals pass

### 검증

- Profiled a hosted play session in the ship (batch mode, PC quality): main thread 15.3 ms -> 4.7 ms per frame; CctvWall.Update 5.2 ms -> 0.3 ms, desk monitor camera 3.7 ms -> 0.1 ms

### 남은 항목

- The main game camera is not in the batch-mode measurement; its own render was measured separately at 2-9 ms on this PC

[개발 로그](Docs/Devlog/2026-12-09-v0.19.14.md)

## [0.19.13] - 2026-12-09

Two-player testing on one PC: frame cap, smoother remote players

### 변경

- In the editor the main player is capped at 60 fps and a Multiplayer Play Mode virtual player at 30, so two editors no longer starve each other (builds unchanged)
- Remote players are interpolated with NGO's Lerp mode, which keeps a steady delay when frames or packets arrive unevenly
- Walk/run and idle/walk clip switches have a little hysteresis, so a remote mole no longer flickers between clips
- The mole's arm cheer reads a smoothed ground speed, so remote arms no longer jerk up and down

### 검증

- Project compiles in batch mode
- Not yet run with two players: needs a Multiplayer Play Mode session on the test PC

### 남은 항목

- Two editors on a 16 GB PC with a GTX 1060 stay heavy; testing on two PCs or a build plus the editor is lighter

[개발 로그](Docs/Devlog/2026-12-09-v0.19.13.md)

## [0.19.12] - 2026-12-09

ElecMole: nose gulps back to the original look

### 변경

- Removed the yellow liquid lumps from the nose
- Drinking uses the original nose tint and gulping bulges again; the face still keeps the player's own colour

### 검증

- Rebuilt the player prefab in batch mode; no compile errors and no juice objects left in it

### 남은 항목

- None

[개발 로그](Docs/Devlog/2026-12-09-v0.19.12.md)

## [0.19.11] - 2026-12-09

ElecMole: mole's back no longer dents in when running

### 변경

- The round bottom and back no longer follow the leg bones, so running strides stop denting the back as if kicked
- Legs and feet still move with their bones

### 검증

- Rebuilt the player prefab in batch mode; no compile errors
- Rendered the run cycle at four points from the side and two from behind, plus walk and idle

### 남은 항목

- Character hulls follow the new weights only after CoOp/Hitboxes/Bake character hulls runs on main

[개발 로그](Docs/Devlog/2026-12-09-v0.19.11.md)

## [0.19.10] - 2026-12-09

ElecMole: power gulps go up the nose as yellow lumps; face keeps its colour

### 변경

- Drinking power no longer turns the face bulb yellow: every player keeps their own colour
- Each gulp bulge travelling up the nose now shows as a yellow lump of liquid going into the head
- Eyes still glow and droop happily and the arms still cheer while drinking

### 검증

- Rebuilt the player prefab in batch mode; no compile errors
- Rendered the nose at rest (no yellow) and mid-gulp, resting and stretched to a target

### 남은 항목

- None

[개발 로그](Docs/Devlog/2026-12-09-v0.19.10.md)

## [0.19.9] - 2026-12-09

ElecMole: mole arms down when calm, raised and waving when excited

### 변경

- Arms hang down along the body while idle or walking, swinging a little with the steps
- Running or drinking power raises them bit by bit into a waving woo-hoo, and they drop back when the mole calms down
- Shoulder skin stays round as the arms drop (the skin above the joint follows the arm only further out)

### 검증

- Rebuilt the player prefab in batch mode; no compile errors
- Rendered arms down (front, side while walking), half raised and fully raised (front, side, mid-wave)

### 남은 항목

- Character hulls follow the new arm poses only after CoOp/Hitboxes/Bake character hulls runs on main

[개발 로그](Docs/Devlog/2026-12-09-v0.19.9.md)

## [0.19.8] - 2026-12-09

ElecMole: mole eyes back to white with a black pupil

### 변경

- Eyeballs white with a round black pupil again (the reversed black eyes are rolled back); lids, skin blush and the yellow bliss stay
- With the torch on or in bliss the whites glow and the pupil stays dark, like a lit bulb with a dot

### 검증

- Eye texture restored from v0.19.5; the material and its emission map are unchanged

### 남은 항목

- None

[개발 로그](Docs/Devlog/2026-12-09-v0.19.8.md)

## [0.19.7] - 2026-12-09

ElecMole: drinking power is bliss, not a frenzy: the mole flushes bulb yellow

### 변경

- While the nose drinks power in, the eyes roll up blissfully, lids droop and flutter, the eyes sway slowly and swell with each gulp, glowing bulb yellow instead of red
- The whole face and nose flush bulb yellow while drinking (PlayerAvatarVisual.Bliss), pulsing with the gulps
- Power flowing in through the nose now shows yellow, like the liquid it is

### 검증

- Compiled in batch mode; no errors
- Rendered the mole calm and in bliss from the front and side

### 남은 항목

- None

[개발 로그](Docs/Devlog/2026-12-09-v0.19.7.md)

## [0.19.6] - 2026-12-09

ElecMole: mole eyelids that blink, reversed eyes, blush on the skin

### 변경

- Upper and lower eyelids: skin half shells over each eyeball, folded into the head while open, blinking every few seconds (sometimes twice); no blinking in the power frenzy
- Eyes reversed: black eyeballs with a round white pupil
- Cheek blush is laid on the face's own triangles with the face's bone weights, lit like the skin, instead of a flat card in front of it; on the corpse too

### 검증

- Rebuilt the player prefabs in batch mode; no compile errors
- Rendered open, half and shut lids from the front, side, above and in crouch, a swollen eye half shut, and the cheek close up

### 남은 항목

- Blinks are not synced between players (each client blinks on its own timing)

[개발 로그](Docs/Devlog/2026-12-09-v0.19.6.md)

## [0.19.5] - 2026-12-09

ElecMole: mole head no longer cinched at the eyes

### 변경

- The body follows the arm bones only inside the arms themselves; the model's automatic weights had hung the whole side of the body, hips to above the eyes, on the arms, so arm poses pulled the head's sides in and out
- First-person arms are now cut at the shoulder, without the body side that came with them

### 검증

- Rebuilt the player prefab in batch mode; no compile errors
- Rendered the body at rest and in idle, crouch and run: the head keeps its rest shape, with eyes, sockets and nose in place

### 남은 항목

- Character hulls follow the new weights only after CoOp/Hitboxes/Bake character hulls runs on main

[개발 로그](Docs/Devlog/2026-12-09-v0.19.5.md)

## [0.19.4] - 2026-12-09

ElecMole: mole eyes set into the face, skin wraps them like eyelids

### 변경

- Eyeballs fill the body's eye holes (smallest ball holding each hole's rim, radius 0.094 m), so the face's edge meets the ball all round
- Sockets slope from the hole's rim onto the ball like eyelids and close behind it; rim vertices take the face's own normals
- Eye size never goes under 1, so the hole always stays filled

### 검증

- Rebuilt the player prefab in batch mode; no compile errors
- Rendered front, rolled, high, low, side, crouch, frenzy and enlarged eyes; no socket vertex lies outside the ball in any of them

### 남은 항목

- Eye hitboxes are left to the hitbox pass after merge

[개발 로그](Docs/Devlog/2026-12-09-v0.19.4.md)

## [0.19.3] - 2026-12-09

ElecMole: 두더지 눈알이 전구 역할, 전력 흡수 때 빨갛게 광분

### 변경

- 손전등을 켜면 눈알이 따뜻한 흰빛으로 빛나고 얼굴 앞에 작은 빛을 냄. 다른 플레이어에게는 손전등 빛줄기가 눈에서 나옴(내 화면은 그림자 때문에 기존 위치 유지)
- 코로 전력을 빨아들이는 동안 눈이 위로 뒤집히고 떨리며 부풀고, 빨갛게 깜빡이며 빛남. 들어갈 때와 나올 때 0.25초에 걸쳐 바뀜
- 모두 손전등 켜짐과 코 흐름 같은 동기화된 값으로 움직여 모든 플레이어에게 같게 보임

### 검증

- Unity 6000.3.29f1 배치 모드에서 컴파일 오류 없이 플레이어 프리팹 재생성
- 눈 재질의 발광 키워드가 저장되는 것을 확인하고, 꺼짐·손전등·광분 상태를 프리팹 렌더로 확인

### 남은 항목

- 실제 플레이 중 손전등과 전력 흡수 상태로는 아직 직접 확인하지 않음
- 전구 빛 세기는 어두운 맵에서 보고 조정이 필요할 수 있음

[개발 로그](Docs/Devlog/2026-12-09-v0.19.3.md)

## [0.19.2] - 2026-12-09

ElecMole: 플레이어 두더지를 원본 모델 그대로, 고릴라 태그식 흰 눈알로

### 변경

- 플레이어 두더지의 코·팔 스프링 흔들림과 처짐, 몸 기울기를 뺌. 앉기 눌림과 걷기·달리기 동작만 남김
- 눈: 몸의 눈 구멍을 정확히 메우는 피부색 소켓(MoleSocketL/R, 플레이어 색으로 칠해짐)과 흰 공 눈알에 검은 동공(MoleEyeWhite.png). tools/blender/make_eyeballs.py로 생성
- 눈알은 소켓 테두리와 같은 뼈 계산으로 따라가고, 바라보는 방향으로 굴러가며 MoleEyeballs.Size로 커질 수 있음
- 눈 주변 얼굴 정점은 팔 뼈에 끌려가지 않게 해 앉을 때 소켓이 늘어나지 않음

### 검증

- Unity 6000.3.29f1 배치 모드에서 컴파일 오류 없이 플레이어 프리팹 재생성
- 프리팹 렌더로 정면·측면·옆얼굴·위·아래·걷기·달리기·앉기·눈 굴리기·눈 키우기에서 눈과 피부 사이 틈이 없음을 확인

### 남은 항목

- 실제 멀티플레이 접속 상태(다른 플레이어 화면)에서는 아직 직접 확인하지 않음
- Size를 바꾸는 게임플레이 연결은 아직 없음

[개발 로그](Docs/Devlog/2026-12-09-v0.19.2.md)

## [0.19.1] - 2026-12-09

ElecMole: 플레이어 두더지 눈 분리, 시선 따라 눈동자가 굴러감

### 변경

- tools/blender/make_eyeballs.py: MoleAlien.fbx의 눈 패치를 좌우 별도 메시(MoleEyeballs.fbx)로 분리하고 눈 전용 UV와 텍스처(MoleEye.png: 홍채, 동공, 하이라이트)를 만든다
- ElecMoleEyeballs.cs: 분리한 눈을 원래 눈 정점의 본 가중치로 스키닝해 플레이어 프리팹에 붙인다(눈 외곽과 얼굴 경계는 원본과 같다)
- MoleEyeballs.cs: 동기화되는 조준 피치(위아래)와 몸 회전 방향(좌우), 가만히 있을 때의 짧은 시선 이동에 따라 눈 텍스처를 밀어 눈동자가 굴러가게 한다

### 검증

- v0.19.0 main 위에서 Unity 배치 모드로 플레이어 프리팹 재생성, 컴파일 오류 없음
- 정면·측면·위·아래 시점과 Idle/Walk/Run 자세에서 눈 렌더 확인: 눈 경계 틈이나 깨짐 없음, 원래 눈과 같은 정점 위치

### 남은 항목

- 실제 2인 멀티 프로세스 플레이 테스트는 하지 않음
- 시체 프리팹은 기존 그려진 눈을 유지
- 눈 가장자리의 움푹한 단차는 원래 모델(Tripo) 형상 그대로

[개발 로그](Docs/Devlog/2026-12-09-v0.19.1.md)

## [0.19.0] - 2026-12-09

HUD를 수치와 색만 남기고 정리, 피격 연출, 이동 밸런스, 조준 시 노란 외곽선

### 변경

- 화면 설명 텍스트 제거: 조준한 물건의 이름·예상 가치, 전력 대상의 키 안내, 충전 % 게이지(화면·물건 위), 팀 돈, 플레이어 목록, 하단 조작 설명을 게임 화면에서 뺌. 조작 설명·팀 돈·플레이어 목록은 Esc(커서 해제) 화면 오른쪽에만 표시
- 화면 모서리에 약한 비네트
- 좌상단 체력(빨강)·스테미나(초록): 꺼진 8 세그먼트가 비치는 굵은 7세그먼트 롤링 숫자만 (막대 없음)
- 화면에 눈의 굴곡 같은 약한 배럴 왜곡, 좌우가 더 진한 비네트
- 벽·천장·문·콘솔(콘크리트, 금속)과 경고 줄무늬 텍스처를 32px 픽셀 노이즈에서 128px 부드러운 페인트 질감으로 교체해 가구와 톤을 맞춤. 바닥 줄무늬는 길이에 맞춰 반복
- 우주선 내부를 상자 느낌 없게 꾸밈: 천장 모서리 경사, 코너 기둥과 배관(블렌더 모델), 막힌 둥근 창문 5개(블렌더 모델), 걸레받이·몰딩, 문 둘레 철판 마감
- 메인 에너지통을 우주선 맨 뒤 벽으로 옮겨 거대한 철창형 탱크로 새로 디자인(블렌더 모델): 안쪽 빛나는 코어가 저장 전력만큼 차오르고, 가운데 붉은 코 소켓, 양옆 변압기, 천장으로 이어지는 굵은 전선. 보급 단말기는 북쪽 벽으로 이동
- 우주선 벽·천장·바닥·문의 평평한 바둑판 무늬를 바깥 맵과 같은 사진 질감 재질(노멀·AO 포함)로 교체: 벽은 낡은 청색 강판, 바닥은 무늬 강판, 문은 붉은 셔터. 큰 면마다 실제 크기에 맞춰 무늬 간격 유지
- 왼쪽 노란 배터리 게이지: 50W마다 칸, 온도계식 눈금, 현재 수치 표시가 채워진 높이를 따라 올라감. 통 상한 500W 유지(가득 차면 더 빨리지 않음)
- 좌하단에 이번 스테이지 송신기 전력 / 필요 전력. 누가 송신기에 넣으면 틱 소리와 함께 작게 튀며 숫자가 자릿수별로 롤링하며 올라감
- 송신기 시작 전력 300W -> 0W. 손전등은 원래 전력을 쓰지 않음(변경 없음)
- 피격 연출: 화면 가장자리가 붉어지고 카메라가 흔들리며, 체력 숫자가 크게 맥동·흔들림·깜빡임 후 새 값으로 롤링. 체력 30 이하에서는 심장박동처럼 맥동
- 이동: 걷기 4 -> 2.8, 달리기 7 -> 4.1, 웅크리기 1.8 -> 1.0, 납작 1.2 -> 0.7 m/s. 스테미나 소모 0.2 -> 0.3/s, 회복 0.16 -> 0.07/s, 회복 대기 0.8 -> 1.6s. 발소리 크기·소음 반경과 달리기 애니메이션 기준을 새 속도에 맞춤
- 물건 위에 떠 있던 청록 충전 칸(어둠에서 빛나 냉장고 문·선반 밖으로 비침)과 모든 가전에 상시 보이던 흐린 흰 테두리 제거. 대신 전력을 빨 수 있는 대상을 조준할 때만 얇은 노란 외곽선이 짧게 번쩍이며 나타남

### 검증

- Unity 6000.3.29f1 에디터 재컴파일 오류 없음
- ElecMolePrototype 플레이 모드, 인터넷 방 만들기(Relay)로 방장 1인 접속 후 화면 캡처: 기본 HUD, 탱크 180W, 송신기 +400W 틱·롤링, 35 피해(슬로모션) 붉은 화면·흔들림·체력 맥동, 가전 조준 노란 외곽선, Esc 화면 배치

### 남은 항목

- 참가자 포함 2인 별도 프로세스 테스트와 자동 E2E(tools/e2e-elecmole.ps1)는 돌리지 않음. 이동 속도 하향으로 E2E 걷기 시간 제한이 빠듯할 수 있음
- 괴물 이동 속도는 그대로라 상대적으로 더 쉽게 따라잡힘. 실제 플레이 후 재조정 필요
- 괴물 배터리(CreatureBattery)의 청록 조명은 배터리 자체 발광으로 보고 남김
- NetworkSandbox 씬 화면은 확인하지 않음

[개발 로그](Docs/Devlog/2026-12-09-v0.19.0.md)

## [0.18.0] - 2026-12-06

ElecMole: 두더지 몸·1인칭 손질, 피 흐름, 복도 전등 교체, 열리는 가구와 가전 숨기, 가전 이름 표시, 시계거미 벽타기, 아날로그 셰이더 샘플

### 변경

- 두더지 몸의 말랑한 흔들림을 1/10로 줄이고 코와 몸의 이음새를 붙임(ElecMoleNoseWeld, MoleBodyWelded/MoleNoseWelded 메시)
- 1인칭에서 두더지 몸이 잘려 보이던 단면을 가리고, 앉을 때 시야 높이가 함께 내려감. 달릴 때 머리 흔들림(헤드밥) 추가
- 죽으면 시체에서 피가 흘러 웅덩이가 퍼지고 방울이 떨어짐(CorpseBleed, BloodPool, BloodDrips, BloodPool.shader)
- 복도 샹들리에를 맨전구·철망 형광등·공장등 3종으로 교체(Poly Haven pull_chain_light_socket). 쓰지 않는 Chandelier_03과 LampChandelierHall은 _Unused로 옮김
- 화장실 크기 축소
- 열리는 가구 21종과 가전 4종을 열고 안에 숨을 수 있음. 열린 모양 모델(*_open.fbx)은 tools/blender/split_openables.py와 openables.json으로 만듦. 사물함 문 열리는 방향 수정
- 가전을 바라볼 때 와트와 함께 이름을 표시하고 테두리를 손봄. 에너지통에 담을 수 있는 한계 적용
- 시계거미가 벽을 비스듬히 타고 모서리를 돌아 천장으로 올라감. 다리가 실제 벽·바닥·천장에 붙어 걸음(SpiderLegs, TempMonster.Climb)
- 아날로그 화면 느낌 셰이더 샘플과 F5 디버그 패널(AnalogLookSamples.shader, AnalogLookSampler.cs). 개발 확인용

### 검증

- Unity 6000.3.29f1 배치 모드로 프로젝트 열기: 컴파일 에러 없음
- 실제 플레이 확인과 E2E는 아직 안 함. 태그는 플레이 확인 후 붙임

### 남은 항목

- 두더지 몸·피·전등·숨기·거미 벽타기는 플레이로 확인 필요
- 아날로그 셰이더 샘플은 고르기 위한 시험용으로, 정식 화면 효과로 정하면 정리 필요
- 벽타기 이전 작업 백업(stash backup-before-main-update)은 그대로 남겨 둠

[개발 로그](Docs/Devlog/2026-12-06-v0.18.0.md)

## [0.17.0] - 2026-12-05

ElecMole: patch.gg·Poly Haven·itch.io 무료 에셋으로 나라별 방, 가구, 벽·바닥 장식, 전등 다양화

### 변경

- patch.gg 모델 86개 추가(CC BY 4.0 75개, CC0 11개. 그중 12개는 AI 생성 모델). 모델별 출처와 라이선스는 Assets/_Game/ThirdParty/PatchGG/License.txt
- 모든 나라에 타이어 정비소·진료실·병실, 미국에 흡연실·당구실 추가. 일본(술통·북·석등·안돈·수레), 중국(사자상), 한국(펌프·저울) 전용 소품 추가
- itch.io CC0 모델 22개와 Poly Haven 모델 추가, 벽·바닥 장식 58종과 얼룩·균열·찢어진 벽지 데칼 75종, 전등 모양 8종(MapDecor, MapDecal.shader, LampGlow). 장식은 충돌과 네트워크 오브젝트가 없고 맵 시드로 똑같이 배치됨
- CC BY 출처 표기 파일 Assets/StreamingAssets/ThirdPartyCredits.txt가 빌드에 함께 들어감
- 무료 모델 변환 도구 tools/blender/cc0_to_prop.py
- 장롱 교체: 방문을 늘려 붙인 상자(1.6 x 1.4 x 2.3 m) 대신 나라별 모델(1.4 x 1.05 x 2.1 m). 한국 자개장, 일본 격자 옷장, 중국 둥근 자물쇠 장, 미국 고딕 조각장. 두 문짝이지만 한쪽만 끌면 같이 움직여 여닫는 조작은 전과 같음(SwingDoor.LeavesTogether). 제작 스크립트 tools/blender/make_wardrobes.py, wardrobe_textures.py(중국·미국 문짝과 나무결은 Poly Haven CC0)
- 빨아먹는 가전제품 모델 68종 교체: 상자·원통이던 것과 장난감 같던 것을 실제 제품 모양으로. patch.gg 19종(CC BY 4.0 14, CC0 5. 오락기 1종은 AI 생성 모델), Poly Pizza 19종(CC BY 3.0 16, CC0 3), 직접 만든 모델 30종(tools/blender/make_appliances.py). 냉장고는 냉장실·냉동실 문이 따로 열리고 안에 음식이 있음. 와트와 나오는 나라·장소는 그대로, 충돌 상자와 차지하는 자리는 모델 비율에 맞춤
- 단색 모델에 그림자·때·닳은 모서리를 구워 넣는 도구 tools/blender/grime_bake.py
- 빨 수 있는 가전을 바라볼 때 남은 와트(예: 1500W, 다 빨면 방전됨)와 바깥 테두리만 표시. 가전마다 달려 있던 청록 조명과 표시등을 없애고 테두리는 청록에서 흰색으로, 안쪽 선 없이 바깥 윤곽만 그림(ChargeOutline.shader, ChargeOutlineMask.shader). 이름과 마우스 조작 안내도 뺌. 빨아먹는 동안 켜지는 빛은 남기되 파란색에서 따뜻한 색으로. 선풍기로 위장한 괴물도 진짜 선풍기와 똑같이 보이게 함께 바꿈

### 검증

- Unity 6000.3.29f1 배치 모드로 맵 키트 재빌드: 컴파일 에러와 예외 없음
- 나라 4곳 x 시드 3개(레벨 3) 맵 생성과 방별 스크린샷 확인. 장식 배치 15~31 ms(마지막 작은 수정 전 빌드에서 측정)
- 장롱: 나라 4곳 맵에서 닫힌/열린 모습과 안쪽 화면, 문을 닫은 상태에서 서 있는 플레이어가 들어가는 크기인지 확인. 끌어서 여닫는 동작은 플레이로 확인 필요
- 가전제품: 배치 모드로 다시 빌드해 프리팹 82종의 모양·크기·바닥 위치와 나라 4곳 맵에 놓인 모습을 스크린샷으로 확인. 냉장고 문 여닫기와 빨아먹기는 플레이로 확인 필요
- 바라볼 때 표시: 가전 82종의 테두리를 스크린샷으로 확인하고 가전 프리팹에 조명이 없는지 확인. 어두운 맵에서 가전이 잘 보이는지와 와트 글자는 플레이로 확인 필요
- 실제 플레이 테스트, 어두운 상태 확인, E2E는 아직 안 함

### 남은 항목

- CC BY 모델을 쓰는 동안 ThirdPartyCredits.txt를 빌드에서 빼면 안 됨. 출시 전 게임 안 크레딧 화면 권장
- 거미 작업과 버전 번호가 겹치면 합칠 때 정리

[개발 로그](Docs/Devlog/2026-12-05-v0.17.0.md)

## [0.16.0] - 2026-11-30

ElecMole: 더 고퀄리티인 플레이어 두더지 모델(Tripo v3.1 detailed)과 켜고 끌 수 있는 1픽셀 검은 외곽선(기본 켜짐)

### 변경

- 플레이어 전기두더지 모델 교체: Tripo v3.1 detailed(약 11,600면, 기존 3,000면). 같은 디자인에 손가락 있는 손. Blender 리깅·걷기/달리기/웅크리기 클립·코 16마디·볼터치 다시 잡음(tools/blender/cfg_mole_hq.py, cfg_paint_mole_hq.py, paint_mole.py·rig_mole_firm.py에 cfg 인자 추가). 텍스처 512로 가져옴
- Tripo가 칠한 텍스처를 살려 회색으로 바꾸고 플레이어 색으로 물들임. 눈은 하이라이트까지 눈 메시로 분리해 몸 색과 상관없이 흰 하이라이트, 눈동자는 더 검게
- 캐릭터 1픽셀 검은 외곽선(CharacterOutline.cs, Resources/CharacterOutline.shader): 화면 픽셀 기준 인버티드 헐, 몸의 작은 굴곡에 점이 생기지 않게 3 cm 뒤로 밀어 그림. 기본 켜짐, F2 또는 F1 개발 패널 버튼으로 켜고 끔(PC별로 기억). 1인칭 팔은 제외
- 옛 두더지 모델은 지우지 않고 Assets/_Game/_Unused/Art/Characters/MoleAlien_v1로 옮김(새 모델이 원래 GUID를 이어받음)

### 검증

- Unity 6000.3.29f1 에디터에서 재컴파일과 씬 재빌드(ElecMolePrototypeSetup.Build): 에러 0, 경고 0
- 프리뷰 씬 렌더로 플레이어 색 3가지, 외곽선 켬/끔, 눈 하이라이트 확인. 플레이 모드 진입(로비) 에러 없음
- 실제 접속 후 플레이 테스트와 E2E는 아직 안 함(우성이 직접 확인 예정)

### 남은 항목

- 외곽선이 눈 아래 작은 흰 테두리를 남길 수 있음(눈 메시 범위). 플레이로 보고 조정

[개발 로그](Docs/Devlog/2026-11-30-v0.16.0.md)

## [0.15.0] - 2026-11-30

ElecMole: 나라·레벨별 랜덤 맵, 코로 끌어 여는 문·수납장, 나라별 Tripo 문, 꺼진 채 시작하는 전등 (v0.13~0.14 통합)

### 변경

- 랜덤 스테이지 맵(Scripts/Map, Editor/ElecMoleMapKit.cs, Docs/MAP_GENERATION.md): 한국·일본·중국·미국 4개 나라 테마와 레벨 1~5 난이도(낙사 구멍, 대형 구조물, 크리처 수). 호스트가 시드·나라·난이도를 정하고 모든 플레이어가 같은 맵을 로컬로 지어 NavMesh를 런타임에 굽는다
- 가구 127종(Kenney·Quaternius·Poly Haven)을 방 용도·나라별 레시피로 배치, 가구 모델에서 레이캐스트로 찾은 아이템 스폰 구역(윗면·선반·수납장 안)에 방에 맞는 가전을 뿌림(주방엔 주방 가전). 가전 표 86종(ElecMoleAppliances.cs)
- 코로 끌어서 여닫기(DragOpenable, OpenableRig): 문·장롱·사물함·찬장·서랍을 클릭 한 번이 아니라 코로 잡고 화면을 당겨 연다. 가구·가전 모델의 문·서랍 노드를 경첩/레일로 리깅, 닫힌 수납장 안에도 아이템이 나옴
- 나라별 Tripo 문짝(Art/Props/Doors, Door_KR/JP/CN/US). 미국 문은 앞면만 있는 모델이라 뒤에서 뚫려 보이던 것을 Blender에서 뒷면을 채워 수정. 문 소리 작게(DoorLatch/DoorThud)
- 3 m 주택 천장과 천장 밀착 전등, 벽 틈 수정, 가구 크기 조정, 나라별 PBR 바닥·벽·천장 재질(Resources/SurfaceLibrary.asset)
- 전등 일부가 꺼진 채 시작: 레벨 1은 25%, 레벨 5는 45%. 입구 방은 항상 켜짐, 전등이 여러 개인 방은 최소 1개 켜짐. 코로 전기를 넣으면(우클릭) 켜진다. 배치 위치는 그대로
- 통합 맵에서 쓰지 않는 v0.14 고정 맵 데칼·표면 에셋과 에디터 스크립트 5개(ElecMoleDecals/DoorCheck/Furniture/Surfaces/Trim), _MapPreview는 지우지 않고 Assets/_Game/_Unused로 옮김

### 검증

- Unity 6000.3.29f1 배치 모드로 컴파일과 씬 재빌드(ElecMolePrototypeSetup.Build): 컴파일 에러 0, 경고 2개(DevTools IsSceneObject obsolete, PrototypeHud 미사용 변수, 기존 것). 맵 키트 가구 127·가전 86·크리처 3·테마 4
- 문 메시 검사: 4개 나라 문 모두 앞뒤에서 레이 100% 앞면에 맞음(중국 문살 틈은 디자인)
- 플레이 테스트는 우성이 CoOp-map 작업 폴더에서 직접 함. 꺼진 전등과 미국 문 수정은 재컴파일까지만 확인했고 플레이로는 아직 확인 안 함

### 남은 항목

- E2E 테스트는 돌리지 않음
- v0.14 고정 맵용 데칼·트림은 랜덤 맵에 아직 안 붙어 있음(_Unused에 보관)

[개발 로그](Docs/Devlog/2026-11-30-v0.15.0.md)

## [0.14.2] - 2026-11-29

ElecMole: 랜덤 맵 나라별 재질 고화질 버전

### 변경

- 런타임 재질 라이브러리에 랜덤 맵 재질 19종 추가(같은 이름 그대로): FloorTatami, WallShoji, WallLacquer, WallStripe, WallWoodPanel, FloorWoodDark/Jp/Us, FloorRedTile, FloorTerrazzo, FloorBeigeCarpet, FloorChecker, FloorLinoleum, FloorSmallTile, WallPlasterCream/Green/White, WallTile, CeilingWood
- Poly Haven CC0 텍스처 11종 추가(1024px 컬러·노멀·거칠기·AO), 쇼지와 줄무늬 벽지는 tools/textures/make_wall_patterns.py로 생성

### 검증

- Unity 6000.3.29f1 배치 모드 컴파일 에러 0, SurfaceLibrary.asset 45개 항목 저장

### 남은 항목

- 랜덤 맵 화면 확인은 랜덤 맵 스레드 쪽에서 할 일

[개발 로그](Docs/Devlog/2026-11-29-v0.14.2.md)

## [0.14.1] - 2026-11-29

ElecMole: 런타임 맵에서도 쓰는 벽·바닥·천장 재질 라이브러리

### 변경

- SurfaceLibrary(런타임, Scripts/Gameplay): Resources/SurfaceLibrary.asset의 PBR 재질로 옛 블록아웃 재질(WallPlaster·WallConcrete·Ceiling·Floor*·가구 재질)을 바꾸고 상자에 미터 단위 UV를 줌. StageMap/MapBuilder가 빌드 뒤 SurfaceLibrary.ApplyTo(root)로 호출
- 에디터: CoOp/Setup/Save runtime surface library 메뉴, 씬 빌드 때 자동 저장

### 검증

- Unity 6000.3.29f1 배치 모드 씬 재빌드: 컴파일 에러 0, SurfaceLibrary.asset 26개 항목 저장

### 남은 항목

- 런타임 랜덤 맵에서의 호출과 화면 확인은 랜덤 맵 스레드 쪽에서 아직 안 함

[개발 로그](Docs/Devlog/2026-11-29-v0.14.1.md)

## [0.14.0] - 2026-11-29

ElecMole: 고화질 벽·바닥·천장 재질, 건축 디테일, 벽·바닥 데칼, 가구 퀄리티

### 변경

- 벽·바닥·천장을 Poly Haven CC0 PBR 재질로(ElecMoleSurfaces.cs): 1024px 컬러·노멀·거칠기·AO, 벽 길이와 상관없는 미터 단위 UV. 랜덤 맵에서도 ApplyTo(root)로 재사용 가능
- 건축 디테일(ElecMoleTrim.cs): 걸레받이, 천장 몰딩, 문틀, 숙소 하단 나무 판벽과 몰딩, 사무실·탕비실·서버실·사무 복도 텍스 천장. 방 평면도 칸막이 벽 1 m → 0.3 m
- 벽·바닥·천장 데칼(ElecMoleDecals.cs, tools/textures/make_decals.py): 찢긴 벽지·크랙·누수·얼룩·곰팡이·종이·그을음·할퀸 자국·튄 자국·발자국 58종. 붙는 재질 색에 맞춰 물들이고 약 30%만 진하게
- 가구 퀄리티(ElecMoleFurniture.cs): 소파·안락의자·의자·책장·장식장·협탁·TV장을 Poly Haven 모델로, 책상·침대·랙·나무상자·옷장·드럼통·배관에 나무·금속·천 PBR 재질
- 문·통로 자동 검사(ElecMoleDoorCheck.cs): 빌드 때 출입구 앞뒤 가구·NavMesh 길·복도 바닥 물건을 경고. 방 안쪽 문 근처에는 벽 장식이 안 놓이게

### 검증

- Unity 6000.3.29f1 배치 모드 씬 재빌드: 컴파일 에러 0, 문·통로 검사 문제 0
- 임시 캡처 스크립트로 방별 스크린샷 확인(보조광 사용)

### 남은 항목

- 직접 플레이 테스트와 E2E는 하지 않음
- 텍스처가 1024px라 저장소 약 70MB 증가
- 옷장 문 무늬 텍스처는 문·수납장 작업 쪽 저해상도 그대로

[개발 로그](Docs/Devlog/2026-11-29-v0.14.0.md)

## [0.13.0] - 2026-11-28

ElecMole: 문·장롱·사물함·찬장·서랍을 코로 잡고 끌어서 여닫기 (R.E.P.O. 방식)

### 변경

- 문·장롱을 좌클릭 한 번이 아니라 R.E.P.O.처럼 끌어서 여닫음: 좌클릭을 꾹 누르면 코가 본 자리를 물고, 시선을 돌리거나 걸어서 당기고 민다. 무게·관성·마찰이 있어 휙 당기고 놓으면 계속 돌고, 끝에 세게 부딪히면 쾅(괴물이 듣는 소리). 여럿이 같이 잡을 수 있고, 몸으로 밀고 지나가도 열리는 기존 동작과 선풍기 괴물 돌풍도 그대로(우주선 전자 도어는 버튼 그대로)
- 재사용 컴포넌트 `DragOpenable`(Scripts/Gameplay): 아무 NetworkObject에 붙이고 움직이는 부품(경첩: 각도, 서랍: 미닫이 거리)만 지정하면 됨. 호스트가 시뮬레이션하고 각도를 한 곳에서만 씀, 모든 피어는 애니메이션만. 코 끝이 실제로 문 손잡이 자리에 붙음. `SwingDoor`는 이 위에 몸 밀기·돌풍·장롱 판정만 더함
- 수납가구 빌더 `ElecMoleOpenables.cs`: 사물함(문 1짝·선반 2), 벽 찬장·바닥 찬장(문 2짝, 걸쇠를 벗어나면 제 무게로 스르르 열림), 서랍장(서랍 3칸). 속이 비어 있고 선반·서랍 바닥마다 물건 스폰 자리 `StashSpot`(서랍 안 자리는 서랍과 같이 움직임). 맵 생성 쪽에서 `BuildOpenable`로 바로 쓸 수 있음
- 맵 적용: 숙소·사무실·북쪽 복도 사물함 19개를 여는 사물함으로, 탕비실 조리대 위 장식 벽 찬장 5개를 여는 벽 찬장으로 교체. 쓰지 않게 된 Kenney 벽 찬장 모델은 _Unused로
- 장롱 숨기 판정 버그 수정: 이름 접두사(Proto_) 때문에 닫힌 장롱 안이 한 번도 인정되지 않던 문제(자명종 거미 소리 막힘이 이제 작동)

### 검증

- 이 컨테이너에는 Unity가 없어 컴파일·씬 재빌드·플레이를 하지 못함. 코드 검토만 함

### 남은 항목

- Unity 컴파일, 씬 재빌드(ElecMolePrototypeSetup), 직접 플레이 테스트 전부 필요
- 끌기 감도(Spring 70, Damping 11, 문 질량 1.6)는 숫자만 정함. 플레이해 보고 조정 필요
- 벽 찬장 위치는 조리대 뒤 벽(z 9.6) 기준 추정. 씬에서 벽에 붙었는지 확인 필요
- 서랍·찬장 안에 실제로 물건을 뿌리는 건 맵 생성 작업에서 `StashSpot`을 써서 할 예정
- 멀티플레이(별도 프로세스) 검증 안 함

[개발 로그](Docs/Devlog/2026-11-28-v0.13.0.md)

## [0.12.0] - 2026-11-28

ElecMole: 리썰 컴퍼니·R.E.P.O. 분위기를 참고한 방 구조와 가구·가전 배치

### 변경

- 숙소·사무실 B·탕비실을 손으로 그린 평면도로 나눔(ElecMoleRoomPlans.cs): 2층침대 방·TV 거실·뒷방, 오픈 사무실·서류실·관리자실, 주방·식당. 벽 1 m, 문 2 m와 인방
- 가전을 실제 쓰는 자리로: TV는 TV장 위(소파·러그), 라디오는 낮은 책장 위, 선풍기는 사무실 책상 위, 밥솥은 탕비실 조리대 끝. 조리대 위 벽 찬장
- 흡수 가능한 가전 7종을 1.5배로(ApplianceScale), 선풍기로 위장한 괴물도 같은 크기. 선풍기 괴물 협탁 (-28.5, -9.3)
- 벽 소품(ElecMoleDressing.cs): 액자·벽시계·소화기·배전함·유틸리티 박스·화재경보기·벽등, 복도 천장 꺼진 형광등, 사무실 책상 위 클립보드·필기구
- 방별 바닥 소품 추가(보일러실 공구 카트, 송신기실 철제 선반, 사무실 서류 캐비닛 등), 서버실 랙 가운데 줄, 방별 조명색(생활 공간 따뜻한 빛, 복도·설비실 차가운 빛)
- Kenney 가구가 벽을 보고 서 있던 문제 수정(Kenney 앞면은 -Z), 조리대 위 흡수 안 되는 가짜 브라운관 TV를 _Unused로
- 새 CC0 에셋: Kenney Furniture 4종(TV장·낮은 책장·벽 찬장·러그), Poly Haven 30종(ThirdParty/PolyHaven), 변환 도구 tools/blender/polyhaven_to_prop.py

### 검증

- Unity 6000.3.29f1 배치 모드로 씬 재빌드: 컴파일 에러 0, 평면도 경고 0(괴물 순찰 지점·CCTV·옷장·가전 자리 막힘 없음)
- 임시 캡처 스크립트로 방별 스크린샷과 위에서 본 평면도를 찍어 배치·방향 확인(보조광 사용)

### 남은 항목

- 직접 플레이 테스트와 E2E는 하지 않음
- 스크린샷은 보조광으로 찍어서 실제 게임 밝기와 다름
- 참고 이미지(Docs/MapReference)는 저작권 때문에 커밋하지 않음

[개발 로그](Docs/Devlog/2026-11-28-v0.12.0.md)

## [0.11.0] - 2026-11-27

자명종 거미 벽·천장 이동, 천장 낙하 공격, 머리에 매달리기

### 변경

- 자명종 거미가 바닥부터 천장까지 이어진 벽(문·장애물 없음)을 찾아 올라가고 내려옴: 둥근 안쪽 모서리를 돌며 몸이 표면 법선을 따라 회전 (TempMonster.Climb.cs)
- 천장 경로탐색: 바닥 NavMeshAgent를 그림자로 두고 그 위 천장에 매달려 이동, 린텔·파이프 높이에 맞춰 내려오고 기울어짐. 천장 20~40초, 바닥 6~16초 체류
- 천장 낙하 공격: 3m 안 아래 타깃에게 0.45초 정지(틱 멈춤·삐걱) 뒤 공중에서 뒤집히며 낙하, 닿으면 매달림, 빗나가면 1초 기절. 스턴·사망 시 천장에서 떨어지고 배터리는 바닥에 드랍
- 거미가 등 대신 머리에 매달림(0.6배): 피해자 1인칭 화면 위·옆으로 다리가 보이도록 카메라 렌더 직전에 배치
- 거미만 NetworkTransform X/Z 회전·쿼터니언 동기화(런타임 적용, 씬 재빌드 불필요), RigAnimator 몬스터 속도에 수직 이동 포함
- RoomLimits.ProtocolVersion 7 -> 8 (거미 낙하 RPC·회전 동기화)

### 검증

- Unity 6000.3.29f1 batchmode 재컴파일 오류 0
- 실제 플레이 확인은 우성이 직접 진행 예정, 2인 별도 프로세스 E2E는 미실행

### 남은 항목

- 벽을 따라 옆으로 기는 이동은 미구현(벽은 위아래로만)
- 머리 매달림 화면 위치(높이·기울기·크기)는 플레이 피드백으로 조정 필요
- 천장 아래 1.2m 가량 내려오는 몸 콜라이더에 키 큰 플레이어가 부딪힐 수 있음

[개발 로그](Docs/Devlog/2026-11-27-v0.11.0.md)

## [0.10.0] - 2026-11-27

크리처 3종 행동·공격 기믹, 몬스터 체력(전력)과 배터리, 시계 거미 Tripo 모델

### 변경

- 소음 종류 분리(흡수·발소리·문·무전·알람·충격): 크리처마다 듣는 범위가 다름 (CreatureSenses)
- TV 워커: 빛이 있는 곳만 멀리 봄(어두우면 5m), 손전등 빔에 반응, 1초 예비동작 뒤 방향 고정 돌진, 벽 2.5초·닫힌 문 4초 경직, 주변 CCTV 노이즈
- 선풍기 크롤러: 사이드 테이블 위 진짜 선풍기 모양으로 시작해 코로 빨면 변신, 시야 12m·추적 30m·발소리로 계속 추격, 엄폐·탁자 밑·웅크림 2초여야 어그로 해제, 돌진 뒤 강풍(밀치기·문 열기·통 누출)과 3초 과열
- 자명종 거미: 90초(암전 20초)마다 알람, 어둠·가구 밑도 봄, 등에 매달려 감속·코 봉인 후 5초 뒤 알람(장롱 안은 작게), 동료가 좌클릭 꾹으로 떼기 또는 A/D 흔들기
- 몬스터 체력 = 전력(거미 1000W, 선풍기 3000W, TV 5000W): 언제든 코로 빨 수 있고 플레이어 통에는 1/10만 들어옴, 0이 되면 쓰러져 사라지고 체력 1/5 배터리 드랍(빨기만 가능)
- 발소리·문 버튼·여닫이문·무전/우주선 방송이 소음으로 발생, 피격·강풍 밀치기용 ServerPush, 매달림 감속 SlowRpc
- 시계 거미를 Tripo 모델 + Blender 리깅으로 교체(손으로 만든 버전은 _Unused로 보관), rig_animate.py에 FLOOR 옵션
- 흡수 충전음(Charge) 추가, 가전 흡수 소음 어그로, E2E 스크립트 기대값 갱신
- RoomLimits.ProtocolVersion 6 -> 7 (몬스터 네트워크 상태·RPC 변경)

### 검증

- Unity 6000.3.29f1 재컴파일 오류 0 (기존 경고 2개만), 씬 빌더로 씬 재생성 후 크리처 3종 종류·배터리·선풍기 위장 배치 스크립트로 확인
- 선풍기 테이블 자리에 다른 콜라이더 겹침 없음, 바닥 NavMesh 확인
- 실제 플레이 확인은 우성이 직접 진행 중, 2인 별도 프로세스 E2E는 미실행

### 남은 항목

- 몬스터 체력 수치와 처치 시간(혼자 1단계 기준 거미 25초, 선풍기 75초, TV 125초) 조정 필요
- 미구현: TV 화면 플레이어 색·CCTV 탈취 연출, 강풍으로 흘린 에너지 줍기, 매달린 거미가 피해자 화면에 보이기, 거미 전용 작은 NavMesh, 미니맵 알람 표시
- 새 규칙으로 2인 E2E 재실행 필요

[개발 로그](Docs/Devlog/2026-11-27-v0.10.0.md)

## [0.9.0] - 2026-11-27

트롤 허용 에너지, 두더지 코 리깅, 랜덤 CCTV와 안 쓰는 에셋 정리

### 변경

- 에너지 통 상한과 송신기에서 빼내는 양 제한 제거 (트롤 플레이 허용)
- 두더지 코 리깅(MoleRig)과 코로 흡수·주입, 공용 발전기·코드선·인벤토리 제거
- 시작 시 맵의 CCTV 카메라 중 랜덤 2개만 켜짐
- 참조되지 않는 에셋 53개를 Assets/_Game/_Unused로 이동(삭제 없음), 지운 스크립트 원본 보관
- CCTV 벽 모니터도 책상 모니터와 같은 CRT 셰이더로 표시해, 캠 전력을 빨면 같은 노이즈가 낌
- 물건 위에 뜨던 가치(W) 표시 제거
- 점프 소리를 직접 합성한 슬라임 느낌으로 교체 (tools/audio/synth_sfx.py)
- 밥솥 모델의 빈 옆면·뒷면을 메움 (tools/blender/fill_prop_holes.py)
- 손전등(세기 9→6.5, 사거리 18→15m)과 전등(65%) 밝기 낮춤
- 송신기 완충 소리는 스테이지에서 처음 채웠을 때만, 모두에게 들리는 축하 차임으로 교체

### 검증

- Unity 6000.3.29f1 에디터 재컴파일 오류 0, 콘솔 오류 0
- 호스트 플레이 모드: CCTV 8대 중 랜덤 2대만 켜짐, 전력 30% 캠의 벽 모니터 타일에 노이즈 확인
- 밥솥 모델 앞·옆·뒤 렌더로 구멍 없음 확인
- 2인 별도 프로세스 E2E는 미실행 (스크립트 기대값만 갱신), 새 소리는 길이·음량만 확인

### 남은 항목

- 새 규칙으로 2인 E2E 재실행 필요
- 새 점프음과 완충 차임의 실제 청취 확인 필요

[개발 로그](Docs/Devlog/2026-11-27-v0.9.0.md)

## [0.8.0] - 2026-11-26

자연스러운 안개 시야와 공포 음향, 몬스터 인지 동작 및 가구 충돌 개선

### 변경

- 물건 파편과 반투명 염력까지 같은 안개 시야와 손전등에 반응
- ElevenLabs 원본 음원 35종 및 공간 배경음과 오디오 풀 연결
- 몬스터 발견 후 0.6초 인지 대기와 엄폐 시 인지 취소
- 문 버튼을 산업용 원형 버튼으로 다듬고 책상 테이블의 충돌체를 실제 모델 형상에 맞춤

### 검증

- C# 재컴파일 및 셰이더 4종 오류 없음
- 생성 음원 35개 로드 및 무음과 피크 검사 완료
- 실행 및 별도 프로세스 검증 결과는 이 개발 로그에 추가 기록

### 남은 항목

- 전체 효과음의 주관적 청취 믹싱과 실제 두 PC 장시간 플레이 검증 필요

[개발 로그](Docs/Devlog/2026-11-26-v0.8.0.md)

## [0.7.0] - 2026-11-26

시야·CCTV 레이더·물건 가치와 파손 피드백 개선

### 변경

- 우주선 접합부 잔해가 실내 벽면을 넘지 않도록 바운드로 제한
- CCTV 1280x960, 미리보기 320x240 및 부드러운 샘플링; 맵을 실제 투시 캡처한 레이더와 스캔/형광 필터
- 근처 물건에 큰 가치 표시와 붉은 감소 숫자, 가치 0에서 서버 권한 파손 상태 및 재사용 파편/파열음
- 바라보는 충전 대상에 가려짐을 지키는 얇은 외곽선
- 중앙 필터 강도 완화와 주변 비네트; 기본 18m, 손전등 중앙 38m 암흑 시야; 원거리 안개 완화
- 아이템 파손 동기화 추가로 프로토콜 5 적용

### 검증

- 컴파일·셰이더·런타임 화면·별도 프로세스 파손 동기화 집중 검증 통과

### 남은 항목

- 전체 E2E, 실제 두 PC와 저사양 성능 측정은 미실시
- 기존 전체 E2E의 선풍기 복도 운반 실패는 별도 미해결

[개발 로그](Docs/Devlog/2026-11-26-v0.7.0.md)

## [0.6.2] - 2026-11-26

플레이어 몸통과 얼굴을 얼린 젤리처럼 형태가 유지되는 탄성으로 조정

### 변경

- 서 있을 때 몸통의 점프 늘어남과 가감속 찌그러짐을 약 70~76% 축소
- 몸통 기울기 상한을 9도에서 2.5도로 축소
- 허리·척추·머리 애니메이션 변형만 각각 35%·22%·15%로 제한
- 손과 코의 기존 애니메이션·스프링은 유지하고 앉으면 0.125초에 걸쳐 몸통 보정을 풀어 기존 말랑한 변형 유지

### 검증

- Unity CLI 컴파일 통과
- 달리기 애니메이션 60프레임에서 허리 회전 최대 5.98도→2.09도, 척추 6.06도→1.33도, 머리 4.38도→0.66도 확인
- 몸통 보정 전후 손·코 본 10개의 로컬 애니메이션 회전이 동일함을 검증
- 실제 캐릭터 메시 프리뷰 캡처에서 눈과 얼굴 실루엣 유지 확인

### 남은 항목

- 새 멀티플레이 전체 E2E는 수행하지 않음; 시각 표현만 변경
- 앉기 목표와 코·손 스프링 설정은 유지했으며 실제 조작 체감의 최종 미세 조정은 필요할 수 있음

[개발 로그](Docs/Devlog/2026-11-26-v0.6.2.md)

## [0.6.1] - 2026-11-26

CCTV 실물 모니터 연출, 전류 염력과 이동 관용 판정, 우주선 충돌 접합부 개선

### 변경

- CCTV 피드를 실제 3D 화면에 가득 표시하고 플레이어 카메라 접근 및 렌즈 왜곡 적용
- 염력의 단단한 외곽을 재사용 반투명 연무와 약한 전류로 대체
- 0.12초 코요테 타임, 0.14초 점프 버퍼, 낮은 웅크림 캡슐과 안전한 일어서기 판정
- 미리보기 패널을 낮추고 테두리 축소; 외부 문 버튼의 복도 벽 겹침 제거
- 우주선 접합부에 깨진 벽, 찢긴 외판, 철근과 바닥 잔해 배치

### 검증

- Unity 6000.3.29f1 CLI 컴파일 통과
- 별도 호스트/클라이언트 Relay 연결 및 CCTV 열기/닫기 통과
- 실제 CharacterController로 코요테 점프, 중복 공중점프 방지, 착지 버퍼, 0.62m 틈 통과와 안전한 일어서기 7개 검증 통과
- 양쪽 문 버튼의 물리 겹침 없음 확인
- 플레이 화면 캡처로 CCTV 모니터와 낮춘 미리보기 패널 확인

### 남은 항목

- 전체 E2E는 선풍기 운반 중 복도에서 막혀 중단; 정산/탈출까지 통과한 것으로 주장하지 않음
- 실제 두 PC 테스트와 최종 아트 체감 조정은 미실시
- 시작 시 기존 Unity Multiplayer Play Mode persistent-object 오류가 발생했으나 게임 컴파일 실패는 없음

[개발 로그](Docs/Devlog/2026-11-26-v0.6.1.md)

## [0.6.0] - 2026-11-26

ElecMole: 우주선 상점 터미널·멀티탭·정산 목표·송신기 리프트/모니터, 가전 모델 적용, 방 꾸미기

### 변경

- 우주선 키오스크를 터치 화면 상점(SupplyTerminal)으로 교체: 카테고리 탭(의료품/멀티탭), 휠 스크롤, 보유 금액, 구매 확인/취소, 지원 스테이션으로 배송
- 멀티탭 2/3/5/8구(Blender 제작 모델) 판매: 가전 코드를 꽂고 멀티탭 코드를 송신기에 꽂으면 합산 가치가 정산됨, 전력 불필요
- 송신기: 전력을 넣기 전엔 바닥 아래 대기, 전력 시 상승; 정산 목표 금액·연결 금액 모니터(함께 오르내림); 목표 미달이면 정산 불가
- E 키로 가전 코드 뽑기/꽂기/반납, 무전 키는 V로 이동, 새 플러그·튜브형 코드 모델
- 출발 버튼 캡이 눌려 들어가는 연출, 모델 밖으로 튀어나오던 프리미티브 박스·표시등 숨김
- Tripo 가전(TV·전자레인지·밥솥 등)·외부 CCTV·정산 리프트 모델 적용, 마우스 오버 시 아이템 이름·가치 표시
- 빈 방마다 겹치지 않는 CC0 소품 배치(ElecMoleDecor), 잔소품 흩뿌림 축소, 서버실 정리, 칸막이 방 양쪽 조명, 천장 충돌체, CCTV 책상 화면 맞춤

### 검증

- 에디터에서 씬 재빌드 후 도달성·터미널 레이캐스트·조명·천장 충돌체·멀티탭 풀/콘센트·출발 버튼 캡 스크립트 검사 통과
- CCTV 화면·가전 모델·상점 화면·송신기 모니터·멀티탭·출발 버튼 눌림·지하 대기 리프트 렌더 확인
- 상점 카테고리 탭·휠 스크롤 변경은 Unity를 끈 상태에서 작성해 컴파일·화면 미확인

### 남은 항목

- 호스트 실플레이 미검증: 구매·배송, E 코드 동작, 멀티탭 정산, 튜브 코드, 모니터 수치, 리프트 상승
- 상점 탭/스크롤 컴파일 및 화면 확인 필요
- 두 프로세스 멀티플레이 테스트 미실시, E2E 미실행

[개발 로그](Docs/Devlog/2026-11-26-v0.6.0.md)

## [0.5.0] - 2026-11-25

ElecMole 3단계: 새 맵과 CC0 소품, Tripo 캐릭터·괴물과 Blender 애니메이션, 어둠·손전등·숨기, 전력 연동 우주선 조명과 문

### 변경

- 맵 재구성: 72x56m 12개 방(우주선·창고·보일러실·숙소·사무실·휴게실·서버실·송신실 등), 32px 점 필터 텍스처, 숨을 수 있는 책상·침대 밑 공간.
- CC0 로우폴리 에셋(Kenney Furniture/Factory/Space Station/City Industrial, Quaternius Zombie/House/Sci-Fi)으로 소품 178개 교체. 충돌·NavMesh는 기존 블록아웃 그대로. 쓰는 모델만 Assets/_Game/ThirdParty에 라이선스와 함께 포함.
- Tripo(유료 크레딧, 상업 이용 가능) 모델 3종: 두더지 외계인 플레이어, TV 괴물, 선풍기 괴물. Blender 자동 리깅·애니메이션(tools/blender). RigAnimator가 이동 속도·웅크림·추격 상태로 클립 재생, 코·팔 출렁임.
- 두더지 외형: 몸은 플레이어 색(콘셉트 8색 팔레트), 코는 몸 색의 채도 낮춘 색+가로 줄무늬, 하이라이트 눈, 피부에 붙은 볼터치. 출렁임·찌그러짐 완화.
- 설치 장치 뜯어 팔기: CCTV 카메라·충전식 조명을 길게 눌러 떼면 판매용 부품이 나온다(소음 발생).
- 운반 개선: 떨어뜨림·충돌 가치 하락, 무거운 물건 처짐, 플레이어와 물건 사이 전류 빔, 놓은 전선이 줄자처럼 감겨 돌아감.
- Ctrl 웅크리기와 가구 밑 숨기. 괴물 시야 120도, 추격 중 시야 밖에서 웅크리거나 엄폐물 뒤에 숨으면 약 1.2초 뒤 추격 해제.
- 어두운 PS1 화면(낮은 렌더 스케일, 디더링), 강한 손전등(밝기 24, 45m). 평소 주변광 소폭 상향.
- CCTV: PS1 효과 없는 전용 렌더러, 감마 보정, 야간 보조광, 방 중앙을 보도록 기본 방향 보정. 모니터를 가리던 우주선 기둥 제거.
- 우주선 조명: 공용 전력 30/50/70/100%에 따라 단계적으로 밝아지고 어두워짐. 처음엔 발전기 불빛만.
- 우주선 문: 한 번 전력을 채운 뒤 좌클릭으로 여닫기, 열림·닫힘 모두 공용 전기를 조금씩 소모, 전기가 없으면 조작 불가.
- Player 2는 F1 개발 도구 버튼으로만 실행(일반 Play는 메인 에디터만).

### 검증

- 메인 에디터 재컴파일 오류 0, 씬 재빌드 후 NetworkObject 82개(해시 중복 없음), NavMesh 우주선→각 방 경로 7개 모두 완료.
- 에디터 렌더로 소품 방향·색, 캐릭터 3종 배치·크기·클립, 두더지 색·볼터치 위치, CCTV 8대 화면, 우주선 전력 단계별 밝기 확인.
- 자동 E2E는 새 맵에서 49단계 통과(v0.5 초기, 외형·조명·괴물 시야·문 변경 이전). 이후 변경분은 E2E를 돌리지 않았다.
- 사용자 직접 플레이로 맵 밝기·CCTV·두더지 외형 피드백 반영. 괴물 시야 규칙·문 여닫기·문 전기 소모는 아직 사람이 해 보지 않았다.

### 남은 항목

- 죽었을 때 남는 시체와 시계 거미 괴물은 아직 도형 모델이다.
- 시체 부활 연타 때 NetworkBehaviour 미스폰 RpcException이 콘솔에 남은 적이 있다(기존 문제).
- 두더지 달리기 일부 프레임에 약한 주름이 남는다.
- 두 실제 PC 간 테스트는 아직이다.

[개발 로그](Docs/Devlog/2026-11-25-v0.5.0.md)

## [0.4.0] - 2026-11-25

ElecMole 2단계: 염력·전선 운반과 가치, 인벤토리, 시체 오브젝트와 유령 관전, 우주선 탈출 부활, 감시실식 CCTV(지도·카메라 조명·곡면 화면), 무전 게임 상태, 2프로세스 자동 E2E 테스트.

### 변경

- 염력 운반(Grabbable): 충전된 가전을 좌클릭 꾹으로 띄워 옮긴다. 무게(TV·전자레인지 2명)가 모자라면 바닥으로 끌기만 된다. 우클릭 꾹+마우스로 회전. 방장 물리 + NetworkTransform/NetworkRigidbody 동기화.
- 전선 플러그(CordPlug): 플러그를 뽑아 들고 송신구 소켓에 꽂는다. 전선 길이(4.5~6m)를 넘기면 가전이 끌려오며 긁혀 가치가 깎이고, 너무 당기면 손에서 빠진다. 정산 때 꽂힌 가전이 전선을 따라 빨려 들어간다.
- 가치: 부딪힘·끌림·괴물 공격으로 깎인다. 송신구 예상 정산 금액과 탈출 화면의 정산 금액 표시.
- 인벤토리 1칸(숫자 키): 초소형 가전(라디오·토스터)을 보관했다가 꺼내 든다. 슬롯 수는 이후 상점 모듈로 늘린다.
- 사망: 별도 시체 오브젝트(PlayerCorpse 프리팹, 방장 스폰). 죽은 플레이어는 보이지 않는 유령으로 산 동료를 관전(좌/우클릭 전환). 시체 연타로 부활, 시체를 염력으로 옮길 수 있고 우주선 안 시체는 출발 직전 체력 50으로 부활. 개발 샌드박스 씬도 같은 규칙이고 전원이 죽으면 3초 뒤 전원 부활.
- 출발: 버튼 뒤 10초 카운트다운, 살아 있는 전원이 타면 3초.
- CCTV 재작업: 우주선 기점 경로가 이어지는 지도와 켠 카메라 버튼, 카메라마다 조명(CCTV 렌더에서만 켜짐), 둥근 브라운관 곡면 화면과 베젤, 약한 노이즈와 전환 시 지직임, 커서 모드(화면 끌기 회전, 휠 확대, 지도 클릭, Q·Tab·Esc·우클릭 종료).
- 무전(E, 게임 상태만): 밖에서는 무전기를 들어 우주선 스피커로, 우주선 방송 마이크를 보고 누르면 전원에게. 청취 규칙은 VoiceRouting, 송수신 HUD와 딸깍 소리. 실제 음성 전송은 아직 없다.
- 자동 E2E 테스트: Assets/_Game/Scripts/Testing/ElecMoleE2E.cs(에디터·개발 빌드 전용 자동 조작) + tools/e2e-elecmole.ps1(MPPM 시나리오 실행, 단계별 검증, 화면 캡처, Logs/E2E 보고서).
- RoomLimits.ProtocolVersion 3→4. 기획 문서에 인벤토리·무전·탈출·CCTV 답변 반영, Docs/VOICE.md에 무전 규칙 추가.

### 검증

- 메인 에디터 재컴파일 오류 0. 씬 빌드 후 NetworkObject 25개 해시 중복 없음, 플레이어 프리팹 누락 스크립트 0, 두 씬 NetworkManager에 네트워크 프리팹 목록 등록 확인.
- tools/e2e-elecmole.ps1: 메인 에디터(방장) + MPPM Player 2(별도 프로세스), Relay 방 생성·참가 후 42단계 전부 통과 3회 연속(마지막은 0.4.0 버전 반영 후). 발전기와 스킬체크, 실패 시 정지와 괴물 소음 조사, 우주선 문, CCTV 전력과 관람(지도 버튼), 송신구 활성화, 염력 운반·전선 끌기(가치 150→141)·인벤토리 운반, 정산·암전(CCTV 방전), 무전 송신, 사망·유령 관전·연타 부활(8대, 체력 1), 시체 운반·출발·출발 직전 부활(체력 50)·탈출.
- E2E 화면 캡처로 스킬체크 UI, CCTV 곡면 화면·조명·지도, 유령 관전 화면 확인.

### 남은 항목

- 사람이 직접 마우스·키보드로 해 본 확인은 아직이다. 자동 테스트는 같은 상호작용 코드 경로를 쓰지만 우클릭 회전, 지도 버튼 클릭, 화면 끌기는 자동 테스트에 없다.
- 무거운 가전 2인 들기, 플러그가 끌리다 빠지는 경우, 운반 중 괴물에게 맞는 경우는 E2E에 없다. E2E에서는 괴물을 얼려 두고 소음 반응만 확인한다.
- 들고 가는 물건이 문틀에 걸려 놓칠 수 있다(E2E는 다시 집어서 진행).
- 실제 음성(마이크 캡처·전송·재생)은 없다. 두 실제 PC 테스트와 Windows 빌드는 하지 않았다.
- 정산 금액은 마지막 소켓을 채운 순간 꽂힌 가전의 가치 합이다. 수치는 모두 임시값.

[개발 로그](Docs/Devlog/2026-11-25-v0.4.0.md)

## [0.3.0] - 2026-11-25

ElecMole 코어 루프 프로토타입: 발전기와 공용 전기, 스킬체크, 가전 충전과 송신구 정산, 암전과 우주선 탈출, 시체 부활, CCTV 관람 모드, NavMesh 임시 괴물. 펀치 전투를 없앴다.

### 변경

- 기획 요약 Docs/GAME_DESIGN.md 추가(1.hwp 기획 메모와 답변 정리, 열린 질문 Q11·Q14~Q16).
- 새 씬 Assets/_Game/Scenes/ElecMolePrototype.unity(빌드 첫 씬): 3x3 임시 맵, 남서 구역 우주선, NavMesh. 에디터 메뉴 CoOp/Setup/Build ElecMole prototype scene (v0.3)로 다시 만든다.
- 조작 개편: 펀치 전투 제거(PlayerCombat 삭제), 좌클릭 상호작용(누르기·길게), Q 내려놓기, Space 스킬체크, F 손전등, Shift 달리기 스태미나(약 5초), 개발용 동기화 신호 키 E→G.
- 공용 전기(PowerGrid, 저절로 줄지 않음). 발전기: 좌클릭 길게 돌리기, 스킬체크 실패 시 3초 정지와 반경 14m 소음.
- 가전 5종: 좌클릭 길게 충전(여럿이 함께 가능, 한 명 실패 시 모두 2초 정지와 소음), 예상 금액 표시, 충전 후 들어서 송신구에 꽂기(임시 운반 방식).
- 송신구: 전력을 넣어 활성화 → 소켓 3개 채우면 정산. 꽂힌 가전이 빨려 들어가고(날아오는 가전에 맞으면 15 피해) 송신구가 가라앉은 뒤 암전(방 조명 꺼짐, 붉은 비상등, 남은 가전과 CCTV 방전).
- 우주선: 공용 전기로 여는 전동문(닫혀 있으면 괴물 길도 막음), 출발 버튼(암전 후 사용, 30초 카운트다운, 살아 있는 전원 탑승 시 5초), 남겨진 플레이어는 체력이 서서히 줄어 사망.
- 사망과 부활: 방전된 시체로 남고 동료가 좌클릭 연타로 전류 100을 채우면 체력 1로 부활, 전원 사망 시 패배. 개발 샌드박스 씬은 기존 3초 부활 유지.
- CCTV: 벽 카메라 6대(외부에서 전력 필요), 우주선 패널 모니터, 패널 클릭 시 전체 화면 관람 모드(마우스 팬·틸트, 휠 확대, A/D·숫자 전환, 우클릭·Q·Tab 종료), 5점 투시(어안) 셰이더 CoOp/CctvFisheye.
- 임시 괴물: NavMeshAgent 순찰, 시야 추적, 소음 조사, 몸통 박치기 20 피해.
- HUD: 왼쪽 위 체력·스태미나, 왼쪽 공용 전기 전지 게이지·손전등 상태, 단계별 목표와 배너, 스킬체크 원형 UI. 임시 효과음은 코드로 생성.
- SpawnArea로 씬별 스폰 위치 지정(ElecMole은 우주선 안). RoomLimits.ProtocolVersion 2→3.

### 검증

- 메인 에디터 재컴파일 오류 0개. 씬 빌드 후 NetworkObject 19개 해시 중복 없음, 플레이어 프리팹 누락 스크립트 0.
- NavMesh 경로: 괴물 굴→송신구·우주선 문 앞 완성 경로. 닫힌 우주선 문이 내부 경로를 막는 것 확인.
- 플레이 모드 방장 단독: 우주선 안 스폰(문 방향), 괴물 NavMesh 순찰 1.8m/s, 콘솔 경고·오류 0, HUD 배치 화면 캡처로 확인.

### 남은 항목

- 충전→꽂기→정산→암전→탈출 전체 흐름, 스킬체크 실제 입력, 시체 부활, CCTV 어안 화면은 사람이 직접 플레이해 확인하지 않았다.
- 방장+참가자 2개 프로세스 네트워크 테스트와 두 실제 PC 테스트를 하지 않았다.
- 가전 운반은 임시로 통째 들기다. 전선·염력 운반, 가치 손상, 인벤토리, 시체 운반, 우클릭 회전은 다음 단계.
- 충전식 조명, 곳곳의 전동문, 벤트, 가전 기능 패널, 상점·지원 스테이션, 무전, PS1 화면 효과는 아직 없다.
- 열린 질문 Q14~Q16(인벤토리 칸 수, 무전 방식, 탈출 대기)은 답을 기다린다. 수치는 모두 임시값.
- Windows 개발 빌드는 이번 버전에서 다시 만들지 않았다.

[개발 로그](Docs/Devlog/2026-11-25-v0.3.0.md)

## [0.2.0] - 2026-11-24

1인칭 시점과 간단한 캐릭터로 멀티 테스트에서 서로 펀치로 싸울 수 있게 했다. 게임 기본 언어를 한국어로 정하고 문구 키 표를 도입했다.

### 변경

- 게임 기본 언어 한국어(ko-KR) 명시. 영어·중국어 간체·일본어 추가 예정. Docs/LOCALIZATION.md, README 언어 섹션, AGENTS.md 규칙 추가.
- GameText 키 기반 문구 표(언어 열거형, 한국어 기본값, OS 한글 글꼴). 방 패널·방 상태·오류·HUD 문구를 모두 한국어로 전환.
- SandboxAvatarMotor를 FirstPersonController로 교체: CharacterController, 마우스 시점(상하 ±85°), WASD 4m/s, Shift 7m/s, Space 점프·중력. Owner 권한 NetworkTransform 유지, 소유자 쓰기 Pitch NetworkVariable.
- 로컬 플레이어에게 메인 카메라를 머리 높이에 부착, 자기 몸/머리는 그림자만 표시. 커서 잠금, Esc로 해제 후 방 패널 사용, 게임 화면 클릭으로 복귀, 방 코드 입력 중 조작 무시. E 신호 유지.
- 간단한 캐릭터: 캡슐 몸·머리·양 주먹, 모든 화면에 보이는 펀치 잽 애니메이션과 피격 붉은 깜빡임.
- 호스트 권한 전투: PlayerHealth(서버 기록 체력 100), PlayerCombat(좌클릭 왼주먹/우클릭 오른주먹, 0.4초 쿨다운, 서버에서 쿨다운·조준 제한·2.2m SphereCast 검증, 10~15 피해, 피해자 소유자에게 넉백), 체력 0이면 3초 뒤 가장 먼 스폰 위치에서 부활, 낙하 시 사망 처리.
- HUD: 십자선, 적중 표시, 내 체력, 피격 화면 효과, 한국어 조작 안내, 전체 플레이어 체력 목록. 접속 중 커서가 잠기면 방 패널 숨김.
- RoomLimits.ProtocolVersion 1 → 2(실행 시 NetworkConfig에 적용). 플레이어 프리팹과 씬은 에디터 메뉴 CoOp/Setup/Upgrade to first-person fighting (v0.2)로 갱신.
- 도구 수정: update-version.ps1이 Windows PowerShell 5.1에서도 UTF-8로 읽도록 수정, MPPM 복제 플레이어에서 VERSION 파일이 없을 때 ProjectVersionSync 예외가 나지 않도록 수정.

### 검증

- 메인 에디터 재컴파일 오류 0개.
- 동일 PC 메인 에디터(방장) + MPPM 가상 플레이어(별도 프로세스)로 Relay 방 생성·코드 참가 성공, 양쪽 ProtocolVersion 2.
- 방장·참가자 양쪽 Application.version 0.2.0, PlayerSettings.bundleVersion 0.2.0. 이동·점프·시점 동기화, 양방향 펀치 피해, 사망→3초 뒤 부활, 퇴장/재참가/방장 종료 확인(상세 수치는 개발 로그).

### 남은 항목

- 두 대의 실제 PC(서로 다른 네트워크)에서는 아직 테스트하지 않았다.
- 실제 마우스 클릭으로 펀치하는 경로는 첫 테스트 중 방장 에디터에서 누군가 직접 조작한 입력으로만 관찰됐다(좌/우 구분은 확인 못 함). 나머지 펀치·이동·점프는 같은 코드 경로를 부르는 자동화 호출(PlayerCombat.TryPunch, FirstPersonController.AutomationMove/RequestJump)로 검증했다. 사람이 두 화면에서 직접 좌/우클릭·WASD·Esc/재클릭을 해 보는 확인이 필요하다.
- 지연 보상 없음: 지연이 크면 화면상 맞은 것 같아도 방장 판정에서 빗나갈 수 있다. 이동은 Owner 권한이라 치트 방지가 아니다.
- 영어·중국어·일본어 표, 언어 선택 UI, 출시용 CJK 글꼴 에셋은 아직 없다.
- Windows 개발 빌드는 이번 버전에서 다시 만들지 않았다.

[개발 로그](Docs/Devlog/2026-11-24-v0.2.0.md)

## [0.1.0] - 2026-11-24

2~6인 협동 공포 게임의 Unity·AI·협업·리슨 서버 개발 환경을 처음 구성했다.

### 변경

- Unity 6.3 LTS `6000.3.29f1`, Universal 3D(URP) 프로젝트 생성.
- GitHub `Bell7080/CoOp` 기존 이력에 연결. Unity 무시 규칙, Git LFS, Smart Merge 설정.
- Codex·Claude 공통 지침과 개발 PC 초기 설정·Unity CLI 실행 스크립트 추가.
- ET0707 조직의 CoOpHorror Cloud 프로젝트와 개발용 Multiplayer Services + Relay 연결.
- 방 코드 생성·참가·복사·퇴장 UI, 최대 6인 접속 승인, 빌드 버전 불일치 거절.
- 등록된 네트워크 플레이어 프리팹과 서버가 기록하는 신호 동기화 테스트 씬.
- WASD 이동 샌드박스와 Windows 개발 빌드 메뉴.
- Steam 리슨 서버 교체 지점과 근접·무전 음성 설계 문서.
- 0.x 버전 정책, VERSION 동기화, 변경 이력·개발 로그 자동 작성 명령.

### 검증

- Unity 에디터와 CLI 연결, 컴파일 오류 0개.
- 별도 MPPM 프로세스에서 Relay 방 생성·참가 성공: 방장 ID 0, 참가자 ID 1, 생성 객체 2개.
- 참가자 신호 값 1이 방장과 참가자 양쪽에서 일치.
- 참가자 퇴장 시 방장에게 플레이어/객체 1개만 남음.
- 재참가 ID 2가 방장의 기존 신호 값 1을 수신.
- 방장 퇴장 후 참가자 연결 종료 및 안내 표시.
- 접속 승인 프로브: 6명 승인, 7번째 거절, 잘못된 빌드 버전 거절.
- 최종 0.1.0에서 양방향 이동 동기화 및 신호 값 일치 확인.
- 100ms 지연·20ms 지터·2% 패킷 손실에서 연결과 동기화 유지.
- Windows x64 개발 빌드 성공. VERSION/Unity 게임 버전 모두 0.1.0.
- 업데이트 명령의 patch/minor 계산, README·CHANGELOG·개발 로그 동시 생성, 1.0.0 거절 검증.

### 남은 항목

- 친구 PC를 포함한 서로 다른 실제 네트워크 테스트.
- Steam AppID, 로비·초대·Steam 전송 계층 및 근접/무전 음성 구현.
- 실제 공포 게임 콘텐츠, 첫인칭 컨트롤러, 상호작용·적 AI·저장 시스템.
- 방장 이탈 시 자동 호스트 이전은 구현하지 않음.

[개발 로그](Docs/Devlog/2026-11-24-v0.1.0.md)
