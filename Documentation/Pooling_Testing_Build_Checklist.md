# Hướng dẫn Object Pooling, Unity Test Runner & Checklist Build DACN

Tài liệu hướng dẫn kiểm tra **Bước 6**: tái sử dụng bộ nhớ qua `ObjectPoolManager`, chạy bộ kiểm thử tự động trong `Assets/_Project/Tests/`, dọn dẹp thành phần test tạm và đóng gói bản dựng `.exe` nghiệm thu Giai đoạn 1 (DACN).

---

## 1. Kiến trúc Object Pooling (`ObjectPoolManager` & `IPoolable`)

- **`ObjectPoolManager.cs`** (`Assets/_Project/Scripts/Core/ObjectPoolManager.cs`):
  - Tự động khởi tạo singleton `[ObjectPoolManager]` nếu chưa đặt sẵn trong Scene (có thể đặt sẵn trong `Managers` của `PvE.unity` và gọi `Prewarm(...)` nếu muốn tạo trước).
  - Quản lý các `Queue<GameObject>` theo `Prefab.GetInstanceID()`.
  - Khi gọi `Despawn(instance)`, tắt object (`SetActive(false)`) và gom vào child `Pool_<PrefabName>` để giữ Hierarchy sạch sẽ.
- **Tích hợp vào Gameplay:**
  - `BarracksBuilding.SpawnUnit` & `CastleBuilding` (`SpawnStartingPawns` / `CompletePawnSpawn`): dùng `ObjectPoolManager.Instance.Spawn(...)` thay cho `Instantiate(...)`.
  - `UnitCombatController.FireProjectile`: dùng `ObjectPoolManager.Instance.Spawn(_projectilePrefab, ...)` để tái sử dụng `ArrowProjectile`.
  - `HealthSystem` & `ArrowProjectile`: khi chết/tới đích, tự gọi `ObjectPoolManager.Instance.TryDespawn(gameObject)` (nếu object được sinh qua Pool) hoặc `Destroy(gameObject)` (nếu là object đặt tĩnh trong Scene).
  - Các component triển khai `IPoolable`: `UnitController`, `HealthSystem`, `UnitCombatController`, `WorkerFSM`, `ArrowProjectile`.

---

## 2. Chạy Kiểm thử Tự động (Unity Test Runner)

### 2.1. Cấu trúc Assembly & Test Suites
- **`Assets/_Project/Scripts/TinyTactics.Runtime.asmdef`**: Đóng gói mã nguồn chính (`Unity.InputSystem`, `Unity.TextMeshPro`).
- **`Assets/_Project/Tests/TinyTactics.Tests.asmdef`**: Tham chiếu `TinyTactics.Runtime`, `UnityEngine.TestRunner`, `UnityEditor.TestRunner`, `nunit.framework.dll` với `defineConstraints: ["UNITY_INCLUDE_TESTS"]` (tự động loại khỏi bản Release Build).
- **3 Test Suites trong `Assets/_Project/Tests/`:**
  1. `PathfindingTests.cs`: Kiểm tra A* tìm đường trên lưới trống, né tường vật cản, trả về `null` khi bị cô lập hoàn toàn và chọn ô `isWalkable` gần nhất khi đích nằm trong vật cản.
  2. `CombatAndHealthTests.cs`: Kiểm tra công thức giáp `Mathf.Max(1, rawDamage - armor)`, bắn `OnDied` và tắt collider/`UnitController` khi `HP <= 0`, kẹp `Heal <= MaxHP` và `[UnityTest]` hồi máu diện rộng của `MonkHealerController`.
  3. `EconomyAndPopulationTests.cs`: Kiểm tra cộng/trừ/chặn tiêu vượt tài nguyên của `ResourceManager`, tách biệt kho Blue/Red, và `PopulationManager.CanSpawnUnit` chặn khi đạt giới hạn sức chứa.

### 2.2. Các bước chạy trên Unity Editor
1. Mở **Window → General → Test Runner**.
2. Chọn tab **PlayMode** (vì `TinyTactics.Tests.asmdef` có cả `[Test]` và `[UnityTest]` cần vòng đời `Awake`/`Update`/`Physics2D`).
3. Nhấn **Run All** để thực thi toàn bộ các test case và xác nhận mọi test đều báo xanh (`Passed`).

---

## 3. Dọn dẹp & Checklist Trước khi Build DACN (`.exe`)

### 3.1. Gỡ bỏ thành phần test tạm
1. Mở `Assets/_Project/Scenes/Gameplay/PvE.unity` (và các scene trong Build Settings):
   - Kiểm tra trong Hierarchy xem có GameObject nào gắn **`GameOverUITest`** hoặc **`FactionSpawnTest`** không → **Xóa GameObject test** hoặc **Remove Component** khỏi scene `PvE.unity`, `MainMenu.unity`, `BoostrapScene.unity`.
   - Lưu ý: `GameOverUITest.cs` (`F8` Victory / `F9` Defeat) đã nằm trong `#if UNITY_EDITOR`, tuy nhiên vẫn nên giữ sạch Scene và có thể xóa hoặc di chuyển thư mục `Assets/_Project/Scripts/Test/` ra khỏi thư mục Build nếu không còn dùng.
2. **Kiểm tra không còn Cheat / Debug Hotkey trong bản Release:**
   - Rà soát `BuildingMenuUI.cs` (`B` mở menu xây dựng — phím gameplay), `InputController.cs` (`A`, `1..3`, `Ctrl+1..3`, `Esc`), `BuildingDemolitionController.cs` (`Delete` phá nhà — tính năng gameplay).
   - Xác nhận không có phím tắt cộng tiền nhanh, bất tử hoặc tự thắng/thua lọt ra ngoài `#if UNITY_EDITOR`.

### 3.2. Kiểm tra thứ tự Scene trong Build Settings (`ProjectSettings/EditorBuildSettings.asset`)
Đã cập nhật sẵn `ProjectSettings/EditorBuildSettings.asset`, kiểm tra lại tại **File → Build Settings**:
- **Index `0`:** `Assets/_Project/Scenes/Bootstrap/BoostrapScene.unity`
- **Index `1`:** `Assets/_Project/Scenes/UI/MainMenu.unity`
- **Index `2`:** `Assets/_Project/Scenes/Gameplay/PvE.unity`
- *(Các scene test trong `Assets/_Project/Scenes/Testing/` và `PvP.unity` / `Lobby.unity` chưa hoàn thiện không được bật trong bản build DACN).*

### 3.3. Xuất file Build `.exe` (Windows)
1. Mở **File → Build Settings**:
   - **Platform:** `Windows, Mac, Linux` → `Target Platform = Windows`, `Architecture = x86_64`.
   - Tắt **Development Build** và **Script Debugging** khi xuất bản nghiệm thu chính thức.
2. Mở **Player Settings...**:
   - Kiểm tra **Product Name** (`Tiny Tactics`), **Company Name**, **Default Icon** (`Assets/_Project/Art/Icon/icon.png`), và độ phân giải / Fullscreen mode (`Fullscreen Window` hoặc `Windowed 1920x1080`).
   - Kiểm tra **Color Space** và **Graphics APIs** ổn định.
3. Nhấn **Build**, chọn thư mục riêng (ví dụ `Builds/TinyTactics_DACN_v1/` — không lưu đè vào `Assets/`).
4. Chạy thử file `Tiny Tactics.exe` vừa xuất: kiểm tra luồng `BoostrapScene` → `MainMenu` (Play, Settings lưu âm lượng, Quit) → `PvE` (Fog of War, Economy, Xây nhà, Huấn luyện quân, Combat/Projectile/Monk, AI Red tấn công, Victory/Defeat, Play Again).
