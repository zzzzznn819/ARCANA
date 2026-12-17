# ARCANA 工作區整合交接

使用 Unity **2023.2.22f1**、XR Interaction Toolkit **2.5.4**。以下資產可直接放入 `MainScene`，完整接線的示範在 [WorkshopPrefabTest.unity](Assets/_ARCANA/Scenes/TestScenes/WorkshopPrefabTest.unity)。

## Prefab 清單

| 資產 | 路徑 | 內容 |
|---|---|---|
| A1 GrindingStation | [GrindingStation.prefab](Assets/_ARCANA/Prefabs/WorkShop/Processing/GrindingStation.prefab) | 研磨碗、凹面 MeshCollider、MortarZone、GrindingZone、研磨棒、進度條、結果提示與音效。 |
| B1 CuttingStation | [CuttingStation.prefab](Assets/_ARCANA/Prefabs/WorkShop/Processing/CuttingStation.prefab) | 砧板、CuttingBoardCollider、SnapPoint、刀具、兩套切割動畫、三段進度、結果提示與音效。 |
| 抓取與放置音效 | [WorkshopGrabAudio.prefab](Assets/_ARCANA/Prefabs/WorkShop/Processing/WorkshopGrabAudio.prefab) | 一個場景使用一份，內含有機物、陶瓷、金屬、木石、陶瓷碎片的 3D 音效。 |
| 八格材料櫃 | [MaterialCabinet.prefab](Assets/_ARCANA/Prefabs/WorkShop/Processing/MaterialCabinet.prefab) | 已接好存入區、取物互動、八格標籤、數量與 MaterialInventory。起始庫存為零。 |
| 取碗 | [BowlStack.prefab](Assets/_ARCANA/Prefabs/WorkShop/Processing/BowlStack.prefab) | 展示碗堆、Select 取碗及 BowlStackGuide。 |
| 成品碗 | [Bowl.prefab](Assets/_ARCANA/Prefabs/WorkShop/Processing/Bowl.prefab) | BowlStack 自動發放。也可單獨放置空碗。內含抓取、裝料、傾倒和破裂元件。 |
| 垃圾桶 | [WasteBin.prefab](Assets/_ARCANA/Prefabs/WorkShop/Processing/WasteBin.prefab) | 桶口放手偵測、丟棄提示與音效，內建 CleanupManager。 |
| 裝飾 | [WorkshopDecorations.prefab](Assets/_ARCANA/Models/WorkShop/Processing/WorkshopDecorations/WorkshopDecorations.prefab) | 可選裝飾。依 MainScene 的牆面與家具另行調整。 |

## 在 MainScene 安裝

1. 沿用場景既有的 **XR Origin、XR Interaction Manager、左右手 Interactor、Input Action Manager** 和 XR 攝影機。攝影機應有 `MainCamera` 標籤及一個有效的 `AudioListener`。用 Simulator 測試時，場景只需一份 Simulator。
2. 把 **GrindingStation** 和 **CuttingStation** 拖到工作桌。將根物件的 **Y 對到桌面碰撞器頂面**，讓根物件保持 Scale `(1, 1, 1)`，使用 Y 軸旋轉調整朝向。研磨碗要直立、砧板要水平。工作站不含桌面，桌子必須有啟用、非 Trigger 的支撐 Collider，並涵蓋兩項工具的起始位置。
3. 放入 **MaterialCabinet、BowlStack、WasteBin**，並保留取物及放手空間。場景中放一份 **WorkshopGrabAudio**，把 `XR Grab Audio Feedback → Interaction Manager` 指到現有的場景管理器。`WasteBin` 會沿用同一個場景的 XR 互動管理器，清理計數由桶內的 `CleanupManager` 管理。
4. 若要測試或啟用碗破裂，地面需要啟用的非 Trigger Collider。可直接在現有地板 Collider 物件或其父層加上 **BowlBreakFloor**，避免再疊一層地板。也可用 `Bowl → BowlBreakage → Breakable Floor Layers` 指定專用地板層，該層應與工作桌分開。
5. 驗收可先從同個 Prefab 目錄放入 `Processing_Blueflower` 和 `Processing_Mushroom_Red_Spotted`。正式採集品需有 `ProcessingHerb` 和對應的 `B1Ingredient.ItemId` 才能使用兩站及材料櫃。花園到工作區的道具轉接由 MainScene 整合另行串接。

### Transform 與 Inspector

- A1 的材料固定點會從研磨碗 MeshCollider 的內底算出。保留 `MortarZone`、`GrindingZone`、`GrindingTip` 和 `PestleGrabPoint` 的相對位置。研磨音效可在 `GrindingDetector` 調整。
- B1 用 `CuttingBoardCollider` 的範圍接收材料，放置、動畫、成品和回位以 `SnapPoint` 為基準。保留 `KnifeGrabPoint`、Blade 採樣點及砧板表面的相對位置。切割音效可在 `B1KnifeCutting` 調整。
- 兩站工具在編輯模式隨站擺放，進入 Play Mode 後成為獨立物理物件。整合同學應在 **進入 Play Mode 前** 移動站體，工具起始姿勢便會跟著改。遊戲進行中移動站體時，已在桌上或手上的工具會留在目前物理位置。
- `ProcessingProgressBar → UI Position Offset` 相對於放置位置，偏移方向隨工作站旋轉。Canvas 使用世界尺寸，會朝向主攝影機。加工音源、成品、回位及黃色指引都使用現場位置。工作站適用於水平桌面，傾倒中的碗則以實際旋轉判定。
- 成功／失敗的顯示由原有的 `ProcessingPlacementFeedback`、`BowlStackGuide` 和 `WasteBin` 處理。切割站用 `B1Ingredient` 辨識材料，`Scene Blueflower` 欄位留空即可。

## 操作與加工結果

| 控制 | 操作 |
|---|---|
| Grip／G | 抓取、維持握持、鬆手；對材料櫃格子或 BowlStack 使用 Select 取物。 |
| Trigger／滑鼠左鍵 | 播種等主動觸發操作；兩個加工站靠工具移動觸發。 |

- **A1**：把材料移到研磨碗內鬆手，看到放置勾勾後，握住研磨棒讓棒尖在碗內來回移動。進度滿後出現可抓取的加工成果。
- **B1**：把材料移到砧板上鬆手。握住刀具，抬起後向下切過材料，完成三次有效切割後等第三段動畫播完，再拿取成品。
- **加工規則**：藥草研磨、香菇切割會產生可用成品。藥草切割、香菇研磨會產生 `SpoiledMaterial`，保留原始 ID。蜥蜴尾巴可加工，結果為 `Unclassified`，配方用途尚未定義。蜘蛛網只用於材料櫃。
- **成品碗與垃圾桶**：在碗口內放手裝料，碗可裝多份，傾斜可倒出。加工品在無效位置放手會回加工站。可抓取物品在垃圾桶口內放手才會被丟棄。碗高速撞擊有效地板會破裂，碎片整組抓取；灑出的各份污染材料可逐份丟入垃圾桶。

## Play Mode 驗收

1. 開啟 `WorkshopPrefabTest`。兩組工作站位於不同桌面，分別為 Y 軸 **0°** 和 **83°**。兩邊都測試抓取、放置、加工、進度條、音效和成品回位。
2. 用一份藥草研磨、一份香菇切割，確認綠勾與可用成品。反過來加工，確認原有紅叉、錯誤文字、廢料及垃圾桶引導。
3. 存入一份原材料，確認標籤加一，Grip 取出後減一。Grip 從 BowlStack 取碗，裝入加工品，測試堆疊與傾倒。
4. 在桶外放手應保留物品；移入桶口並鬆手後應消失並播放一聲。再測輕放碗在桌上、高速撞地破裂、碎片整組拾取與清理完成提示。
5. 檢查 VR 雙眼的材質、文字遮擋、音源方向、箭頭及 UI 位置。若工作站移到另一張桌，先在 Scene 視窗確認 Collider 頂面，再進 Play Mode 測工具落點。

| 現象 | 優先檢查 |
|---|---|
| 抓得到但無法加工 | 材料是否有有效的 `B1Ingredient`；在碗口或砧板放置區內鬆手；等上一份成品取出。 |
| 工具落到地上 | 根物件 Y、桌面 Collider 頂面及工具起始位置的 X／Z 覆蓋範圍。 |
| 進度條沒出現 | 材料是否已固定、站內 `Grinding`／`Cutting` 引用和 `MainCamera`。 |
| 可加工但沒有拿取音效 | `WorkshopGrabAudio` 的 Interaction Manager、XR 攝影機的 AudioListener。 |
| 碗落地沒有破裂 | 有效地板標記或 Layer、碰撞速度是否達門檻，以及碗是否已鬆手。 |
