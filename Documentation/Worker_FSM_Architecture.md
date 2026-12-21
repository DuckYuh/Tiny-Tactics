# Tài Liệu Kỹ Thuật: Hệ Thống FSM Nông Dân Khai Thác & Xây Dựng (Tiny Tactics)

Tài liệu này chuẩn hóa mô hình vòng lặp kinh tế (Eco-Loop), cơ chế tiếp cận bề mặt vật thể, quy tắc ngắt lệnh điều khiển (Command Override) và hướng dẫn cấu hình máy trạng thái hữu hạn (FSM) cho đơn vị **Nông dân (Pawn)** trong dự án **Tiny Tactics**.

---

## 1. Lý Thuyết Kiến Trúc: Vòng Lặp FSM Nông Dân (Worker State Machine)

Trong các tựa game RTS như *Age of Empires* hay *Warcraft*, đơn vị nông dân vận hành theo chu trình kinh tế khép kín tự động, đồng thời luôn ưu tiên tuân theo lệnh điều khiển trực tiếp mới nhất của người chơi:

```text
[Idle] <═════ (Command Override: CancelCurrentTask khi nhận lệnh Move / Attack-Move mới)
  │           (Giữ nguyên heldAmount & heldType trong túi đồ)
  │
  ├──(Chuột phải Tài nguyên)──> [MovingToResource] ──(Chạm mép <= 0.45f)──> [Harvesting]
  │                                     ^                                       │
  │                                     │                                (Túi đầy 10/10)
  │                                     │                                       v
  │                             [Depositing] <──(Chạm mép <= 0.45f)── [ReturningToCastle]
  │                           (Nộp vào kho & giữ nguyên targetResource)
  │
  └──(Chuột phải Công trình)──> [MovingToBuild] ──(Đến nơi)──> [Building] ──> [Idle khi xong]
```

### Các trạng thái và quy tắc chuyển đổi nòng cốt:
1. **Idle:** Đứng chờ lệnh từ người chơi (hoặc AI).
2. **MovingToResource:** Gọi `UnitController.MoveTo()` hướng tới điểm tiếp cận sát mép ngoài Collider của nguồn tài nguyên (`GetApproachPoint`), ngăn tình trạng đứng dừng từ xa tâm vật thể.
3. **Harvesting:** Dừng di chuyển, tự động xoay mặt hướng về phía tài nguyên (`UnitController.FacePosition`), kích hoạt animation tương ứng (`1 = Wood`, `2 = Gold`, `3 = Meat`) và thu nạp tài nguyên vào túi theo từng chu kỳ `gatherTimePerCycle`. Phát sự kiện `OnAnyResourceHarvested` để hệ thống âm thanh (`ResourceHarvestSFX`) đồng bộ tiếng chặt cây/đào mỏ.
4. **ReturningToCastle:** Khi `heldAmount >= backpackCapacity` (hoặc mỏ đang khai thác cạn kiệt khi trong túi đã có tài nguyên), tự động tìm `CastleDepositArea` gần nhất thuộc cùng phe (`WorkerFaction`) và di chuyển về sát mép tường Lâu đài.
5. **Depositing:** Chuyển toàn bộ `heldAmount` từ túi của nông dân vào `ResourceManager` theo đúng phe (`WorkerFaction`), đặt lại `heldAmount = 0`, và tự động quay lại `targetResource` cũ (hoặc quét mỏ cùng loại gần nhất trong bán kính `scanRadius = 15f`).
6. **MovingToBuild / Building:** Di chuyển đến nền móng công trình và tăng tiến độ xây dựng (đang chờ tích hợp `ConstructionSite`).

---

## 2. Cơ Chế Tương Tác & Điều Khiển Chuyên Sâu

### 2.1. Đo Khoảng Cách Bề Mặt (`ClosestPoint`) — Khắc Phục "Khai Thác Từ Xa"
Thay vì đo khoảng cách tới tâm đối tượng (`transform.position`), `WorkerFSM` sử dụng `Collider2D.ClosestPoint(transform.position)` thông qua hàm `GetSurfaceDistance()`:
* **Ưu tiên Collider vật lý (`!col.isTrigger`):** Bỏ qua các Trigger Collider vùng rộng để đảm bảo nông dân tiến sát tới tận gốc cây ($1 \times 1$), khối đá mỏ vàng ($2 \times 2$) hoặc chân tường Lâu đài ($3 \times 3$) rồi mới dừng lại.
* **Tính điểm tiếp cận (`GetApproachPoint`):** Điểm đích truyền cho A* được lùi ra ngoài mép Collider một khoảng `standOffset = Mathf.Min(0.22f, interactionRange * 0.5f)` theo hướng nông dân đi tới, vừa khít bán kính chân nhân vật để lưỡi rìu/cuốc chạm sát mục tiêu.
* **Đồng bộ hướng nhìn:** Liên tục gọi `unitController.FacePosition()` trong trạng thái `Harvesting` để nông dân luôn quay mặt đúng hướng tài nguyên (đặc biệt hữu ích khi đàn cừu di chuyển).

### 2.2. Quy Tắc Ngắt Lệnh Cưỡng Bức (`Command Override Policy`)
Để nông dân phản hồi tức thời mọi thao tác điều khiển của người chơi ngay cả khi túi đồ chưa đầy:
1. **Hủy nhiệm vụ khi di chuyển chỗ khác (`CancelCurrentTask`):**
   * Khi người chơi chọn nông dân đang khai thác/về kho và ra lệnh chuột phải di chuyển thường (`RTSUnitManager.CommandMoveTo`) hoặc Attack-Move (`RTSUnitManager.IssueAttackMoveCommand`), hệ thống gọi `worker.CancelCurrentTask()` trước khi gọi `UnitController.MoveTo()`.
   * Hàm `CancelCurrentTask()` xóa tham chiếu `targetResource` và `targetCastle`, đặt lại `gatherTimer = 0f`, tắt animation chặt/đào (`unitAnimation.StopHarvest()`) và đưa FSM về `WorkerState.Idle` — ngăn `WorkerFSM.Update()` kéo ngược nông dân quay lại mỏ cũ.
2. **Bảo toàn tài nguyên mang dở trong balo:**
   * Lệnh `CancelCurrentTask()` **giữ nguyên** `heldAmount` và `heldType` trong túi. Nếu sau đó người chơi chỉ định nông dân khai thác tiếp cùng loại tài nguyên, số lượng sẽ tiếp tục cộng dồn tới mức tối đa `backpackCapacity`.
   * Chỉ khi nông dân đang cầm dở một loại tài nguyên (`heldAmount > 0`) mà được gán sang khai thác **loại tài nguyên khác** (`heldType != resource.resourceType`), hàm `AssignToResource()` mới làm trống `heldAmount = 0` để tránh quy đổi sai loại tài nguyên.

### 2.3. Tương Thích Object Pooling (`IPoolable`)
`WorkerFSM` triển khai giao diện `IPoolable` (`OnSpawnFromPool` và `OnReturnToPool`) để đồng bộ với `ObjectPoolManager`, đảm bảo khi nông dân được tái sử dụng từ Pool sẽ luôn có trạng thái sạch (`Idle`, túi đồ trống `0`, không lưu vết mục tiêu cũ).

---

## 3. Hướng Dẫn Thiết Lập Component Trên Unity Editor

### Bước 1: Thiết lập Lâu đài làm Điểm nộp (Castle Drop-off)
1. Mở Prefab **Castle** (`BlueCastle`, `RedCastle`) trong `Assets/_Project/Prefabs/Buildings/`.
2. Gắn component `CastleDepositArea.cs`.
3. Kiểm tra phần chân móng Lâu đài có `BoxCollider2D` (`Is Trigger = false`, Layer `Obstacle`) ôm sát tường thành để `WorkerFSM` đo chính xác khoảng cách tới mép tường.

### Bước 2: Chuẩn hóa Prefab Tài nguyên (Cây gỗ, Mỏ vàng, Đàn cừu)
1. Cấu hình các Prefab tài nguyên:
   * `Tree_Resource`: Gắn `ResourceDeposit.cs`, chọn `ResourceType = Wood`, `CurrentAmount = 100`.
   * `Gold_Resource`: Gắn `ResourceDeposit.cs`, chọn `ResourceType = Gold`, `CurrentAmount = 300`.
   * `Sheep_Resource`: Gắn `ResourceDeposit.cs`, chọn `ResourceType = Meat`, `CurrentAmount = 150`.
2. **Thiết lập Collider & Layer:**
   * Gán Layer `Obstacle` và `Collider2D` tĩnh (`Is Trigger = false`) ôm gọn phần gốc cây / chân mỏ đá để A* khóa ô chính xác và nông dân áp sát được gốc.
   * Khi tài nguyên cạn kiệt (`currentAmount <= 0`), `ResourceDeposit.Deplete()` sẽ tự động tắt Collider và gọi `PathfindingGrid.Instance.RefreshObstacleNodes()` để mở lại đường đi trên đất liền.

### Bước 3: Cấu hình Prefab Nông dân (Pawn)
1. Mở Prefab Nông dân (`Pawn_Blue.prefab` và `Pawn_Red.prefab`) trong `Assets/_Project/Prefabs/Units/`.
2. **Chỉ số sinh tồn cơ bản (`SO_Pawn` / `HealthSystem`):**
   * Máu (`Max HP`): `60` (máu thấp, không có sát thương tấn công).
   * Tốc độ di chuyển (`UnitController.Move Speed`): `3.5`.
   * Không gắn `UnitCombatController`.
3. Cấu hình component `WorkerFSM.cs`:
   * `Backpack Capacity`: `10`
   * `Interaction Range`: `0.45` *(lưu ý chỉnh trực tiếp trên Inspector của Prefab nếu trước đó đang lưu giá trị cũ)*.
   * `Scan Radius`: `15`
4. Kiểm tra các component đi kèm: `UnitController`, `UnitAnimationController`, `FactionVisual`, `UnitFaction` (hoặc `HealthSystem` để xác định `WorkerFaction`).

### Bước 4: Khởi tạo Bộ Quản lý Tài nguyên (ResourceManager)
1. Trong Hierarchy của scene `PvE.unity`, kiểm tra GameObject `ResourceManager` (nằm trong `Managers`).
2. Tài nguyên khởi điểm mặc định cho cả phe Blue và AI Red: `Meat = 100`, `Wood = 150`, `Gold = 50`.

---

## 4. Hạn Chế Hiện Tại & Kế Hoạch Mở Rộng (TODO)

Hiện tại, hệ thống thi công công trình được tạm gác lại trong phạm vi DACN (công trình được đặt hoàn chỉnh trực tiếp qua `BuildingPlacementService`). Để hoàn thiện vòng lặp xây dựng trong giai đoạn tiếp theo:
1. **Tạo script `ConstructionSite.cs`:** Đại diện cho nền móng công trình đang thi công, lưu trữ thanh tiến độ `buildProgress` và lượng gỗ đã tiêu thụ.
2. **Mở rộng `WorkerFSM.cs`:** Bổ sung hàm `AssignToBuild(ConstructionSite site)` và hoàn thiện logic cho 2 trạng thái `MovingToBuild` và `Building` (kết hợp animation gõ búa).
3. **Hoàn tất công trình:** Khi tiến độ đạt 100%, chuyển nền móng thành công trình hoàn chỉnh và đưa nông dân về trạng thái `Idle`.