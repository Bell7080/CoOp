# _Unused

게임 코드·씬·에디터 셋업 스크립트 어디에서도 참조하지 않는 에셋을 지우지 않고 모아 둔 곳입니다.
원래 경로를 그대로 따라 하위 폴더를 만들었고, `.meta`를 함께 옮겨 GUID가 유지됩니다.
다시 쓰려면 원래 경로로 되돌리고 코드에서 참조하면 됩니다.

- `Art/`, `Materials/`, `ThirdParty/`: 더 이상 쓰지 않는 모델·텍스처·머티리얼 (코드선 플러그, 멀티탭, 공용 발전기, 정산 리프트, 우주선 콘솔/코어 엔진 등)
- `FormerResources/Audio/ElevenLabs/`: 플러그 꽂기/뽑기, 발전기 크랭크 효과음 (`ProtoSound`에서 제거, Resources 밖이라 빌드에 포함되지 않음)
- `RemovedScripts~/`: 앞선 작업에서 지운 스크립트(CordPlug, Generator, PowerGrid, PlayerInventory) 원본. 폴더 이름이 `~`로 끝나 Unity가 가져오거나 컴파일하지 않습니다.
- `Art/Characters/ClockSpider_Handmade~/`: Tripo 모델로 바꾸기 전에 Blender로 직접 만든 다리 8개짜리 시계 거미(FBX, 텍스처, .blend). 만든 스크립트는 `RemovedScripts~/tools/blender/`(make_clockspider.py, paint_clockspider.py, cfg_clockspider_handmade.py). 폴더 이름이 `~`로 끝나 Unity가 가져오지 않습니다.
- `ThirdParty/KenneyFurniture/televisionVintage.fbx`: 탕비실 조리대 위에 장식으로 두던 브라운관 TV(가전이 아닌 가짜 전자제품). TV는 숙소 TV 코너의 진짜 가전만 남겨서 빠졌습니다 (2026-11-28).
- `KrRiceCooker_beforeHoleFill.fbx~`: 옆·뒷면이 뚫려 있던 밥솥 원본 모델. `tools/blender/fill_prop_holes.py`로 구멍을 메운 버전이 원래 자리에 있습니다. 이름이 `~`로 끝나 Unity가 가져오지 않습니다.
- v0.15.0 랜덤 맵 통합(2026-11-30)에서 빠진 것: v0.14의 고정 맵용 데칼(`Art/Decals`, `Materials/Decals`), 통합 맵이 쓰지 않는 PBR 표면 텍스처·머티리얼(`Art/Surfaces`, `Materials/Surfaces` 일부), 그때 만든 가구 머티리얼과 Poly Haven `vintage_cabinet_01`. 지금 맵은 `Resources/SurfaceLibrary.asset`이 가리키는 표면만 씁니다.
- `RemovedScripts~/Editor/`: v0.14 에디터 스크립트 `ElecMoleDecals`, `ElecMoleDoorCheck`, `ElecMoleFurniture`, `ElecMoleSurfaces`, `ElecMoleTrim`(고정 맵 빌더용, 랜덤 맵으로 바뀌며 빠짐)과 맵 미리보기 도구 `_MapPreview`.
- `Art/Characters/MoleAlien_v1/`: 플레이어 전기두더지 첫 모델(Tripo 3,000면, 다시 칠한 텍스처). 2026-11-30 고품질 v2 모델(Tripo v3.1 detailed, 약 11,600면)로 바꾸며 옮겼습니다. 새 모델이 원래 자리(`Art/Characters/MoleAlien/MoleAlien.fbx`)와 GUID를 이어받았으니, 되돌리려면 이 파일을 `MoleAlien.fbx`/`MoleAlien_Albedo.png` 이름으로 원래 자리에 덮어쓰고 씬을 다시 빌드하면 됩니다. Blender 원본은 `GameAssets/Tripo/rigged/MoleAlien/`, v2는 `GameAssets/Tripo/rigged/MoleAlienHQ/`.
- 2026-12-04에 다시 꺼내 쓰는 것: 데칼 텍스처 58장(`Art/Decals` → `Assets/_Game/Art/Decals`)과 Poly Haven `vintage_cabinet_01`(→ `ThirdParty/PolyHaven`). 옛 데칼 머티리얼(`Materials/Decals`)은 그대로 여기 있고, 새 것은 `CoOp/MapDecal` 셰이더로 다시 만듭니다(`ElecMoleDecorKit.cs`).
- 2026-12-06 복도 전등 교체에서 빠진 것: 미국 복도의 샹들리에(Poly Haven `Chandelier_03` → `ThirdParty/PolyHaven/Chandelier_03`, 그 머티리얼 `Materials/Prototype/Props/PolyHaven_Chandelier_03_*`, 전등 모양 프리팹 `Map/Decor/LampChandelierHall.prefab`). 복도·로비는 이제 나라와 상관없이 철망 형광등·맨전구·공장 전등 중 하나를 씁니다(`ElecMoleDecorKit.LampLooks`). 종이 등롱과 중국 등롱 전등은 방(가게·거실 등)에 그대로 씁니다.
- v0.26.1 룰렛 교체(2026-12-22)에서 빠진 것: 첫 돌림판의 한 장짜리 판 메시 `Art/Props/Shop/CasinoWheelFace.asset`과 칸 머티리얼 `Materials/Prototype/CasinoWedge*.mat`. 지금은 칸마다 따로인 메시(`CasinoWheelSlice*.asset`)와 `CasinoLacquer*.mat`을 씁니다.
- v0.26.2 도박 기계 교체(2026-12-22)에서 빠진 것: 한 덩어리 캡슐 모델 `Art/Props/Shop/ShopGachaCapsule.fbx`. 지금은 뚜껑이 열리는 `ShopGachaCapsuleBottom/Top.fbx`를 씁니다.
- v0.27.0에서 발전기 손잡이 단계를 뺀 것(2026-12-23): 손잡이와 우주선 발전기 모델 `Art/Props/ShipCrank`, `Art/Props/ShipGenerator`, 프리팹 `Map/Net/Crank.prefab`, `Map/Net/CrankSocket.prefab`, 충돌 모양 `Art/Hitboxes/ShipCrank_ShipCrank.asset`, 스크립트 `RemovedScripts~/Gameplay/CrankSocket.cs`, `MapItem.cs`. 지금은 송신기를 다 채우면 바로 출발 버튼이 켜집니다.
- v0.27.0 효과음 교체(2026-12-23)에서 빠진 것: 합성음 61개(`tools/audio/synth_v27.py`)와 옛 발소리 `FootstepConcrete`, `FootstepMetal`(ElevenLabs), `FormerResources/Audio/ElevenLabs/`. 지금 소리는 `Resources/Audio/Sfx/`에 있고 `tools/audio/make_sfx.py`로 만듭니다. 되돌리려면 `Sfx/`의 같은 이름 파일을 빼고 원래 자리로 옮기면 됩니다.
- v0.32.0에서 지원스테이션을 뺀 것(2026-12-30): 맵의 수령함 프리팹 `Map/Net/SupplyStation.prefab`, 우주선 주문 단말기 모델 `Art/Props/Ship/fn_ship_kiosk`, 같이 빠진 상품 모델 `Art/Props/Shop/ItemShipHorn.fbx`, `ItemShipDelivery.fbx`, 이들의 머티리얼, 스크립트 `RemovedScripts~/Gameplay/SupplyStation.cs`, `SupplyTerminal.cs`, `RemovedScripts~/Editor/ElecMoleSupply.cs`.
- v0.31.0 맵 전면 개편(2026-12-30)에서 빠진 것: 새 가구로 바뀐 Kenney·Quaternius·Poly Haven 가구, 새 모델로 바뀐 소형 가전의 옛 모델(`ThirdParty/PolyPizza/pp_*`, `Art/Props/Appliances/ap_handwarmer`, `ap_powerbank`)과 그 충돌 모양, 옛 우주선 기둥·창·배관(`Art/Props/ShipPillar`, `ShipPorthole`, `ShipRiser`), 이 모델들의 머티리얼. 우주선 내부는 이제 `Art/Props/Ship`(`tools/blender/furniture_ship.py`)을 씁니다.
- 상점 새 단장(2026-12-30)에서 빠진 것: 긴 직선 진열대 `Art/Props/Shop/ShopLongCase.fbx`. 지금은 부채꼴 `ShopArcCase.fbx`(`tools/blender/make_store.py`)를 씁니다. 옛 해치·벽지·계산대·형광등 틀 머티리얼 7개(`Materials/Prototype/ShopSurfaces`)도 여기 있습니다.
- v0.34.0 효과음 교체에서 빠진 것: 남아 있던 옛 ElevenLabs 음과 합성음 36개(`Beep`, `Charge`, `Jump`, `TransmitterFull`, `StingerMetal` 등), `FormerResources/Audio/ElevenLabs/`. 이제 모든 소리는 `Resources/Audio/Sfx/`에 있습니다.
