# Thiết kế Hệ thống A* Pathfinding - Tiny Tactics

## 1. Bản chất & Nguyên lý hoạt động của Thuật toán A*
Thuật toán A* (A-Star) là thuật toán tìm đường tối ưu và phổ biến nhất trong các tựa game RTS nhờ sự kết hợp giữa thuật toán Dijkstra (đảm bảo tìm đường ngắn nhất) và Greedy Best-First Search (hướng về phía mục tiêu).

### Công thức cốt lõi
Công thức cơ bản của A* để đánh giá mỗi ô (node) trên lưới là:
$$f(n) = g(n) + h(n)$$

Trong đó:
* **g(n) (Chi phí thực tế):** Là tổng chi phí đường đi từ điểm bắt đầu (Start Node) đến node hiện tại $n$. $g(n)$ đảm bảo thuật toán luôn ưu tiên con đường có tổng khoảng cách đi lại ngắn nhất.
* **h(n) (Heuristic):** Là chi phí ước lượng (chưa chính thức) từ node $n$ đến điểm đích (Target Node). Hàm $h(n)$ đóng trò là "kim chỉ nam", giúp thuật toán tập trung duyệt các node nằm gần đích hơn, thay vì loang ra mọi hướng một cách vô ích.
* **f(n) (Tổng chi phí):** Đánh giá độ tốt của node. Thuật toán sẽ luôn chọn node có $f(n)$ thấp nhất để xét tiếp.

### Ưu thế của A* trong game RTS
* **So với BFS (Breadth-First Search):** BFS loang ra tất cả các hướng như vết dầu loang, cực kỳ tốn tài nguyên trên bản đồ lớn. A* sử dụng $h(n)$ để hướng thẳng về phía mục tiêu, tiết kiệm CPU đáng kể.
* **So với Dijkstra:** Dijkstra tính toán khoảng cách thực tế chính xác và xử lý được chi phí địa hình khác nhau (đầm lầy, đường nhựa), nhưng không có hàm heuristic hướng đích, dẫn đến duyệt qua nhiều node dư thừa ở phía ngược lại. A* khắc phục hoàn toàn điểm này nhờ $h(n)$.

---

## 2. Heuristic phù hợp cho Grid 2D hỗ trợ di chuyển 8 hướng
Trong **Tiny Tactics**, Grid 2D cho phép quân lính di chuyển 8 hướng (4 hướng thẳng và 4 hướng chéo).
* **Manhattan Distance** chỉ đo khoảng cách trên trục $x$ và $y$ (hình chữ thập), hoàn toàn bỏ qua việc đi chéo. Việc dùng Manhattan cho 8 hướng sẽ khiến $h(n)$ ước lượng bị sai lệch (cao hơn thực tế), làm chậm tốc độ hoặc tìm đường đi dích dắc.
* **Octile Distance** (hoặc Diagonal Distance) là sự lựa chọn hoàn hảo nhất cho 8 hướng.

### Công thức Octile Distance
Gọi $dx = \vert{}x_{node} - x_{target}\vert{}$ và $dy = \vert{}y_{node} - y_{target}\vert{}$. Thuật toán sẽ cho phép đi chéo nhiều nhất có thể (tương đương với $\min(dx, dy)$), sau đó đi thẳng phần khoảng cách còn lại ($\vert{}dx - dy\vert{}$).

Theo Octile Distance, chi phí đi thẳng giữa 2 ô liền kề là $10$, và đi chéo là $14$ (vì $\sqrt{10^2 + 10^2} \approx 14.14$). Công thức toán học chính xác trong code C# là:
$$h(n) = 14 \times \min(dx, dy) + 10 \times \vert{}dx - dy\vert{}$$

---

## 3. Quy trình thực thi thuật toán từng bước (Step-by-Step)
1. **Khởi tạo:**
   * `Open Set`: Danh sách các node cần được đánh giá. Khởi tạo chứa `Start Node`.
   * `Closed Set`: Tập hợp (`HashSet`) các node đã được đánh giá xong, sẽ không xét lại.
2. **Vòng lặp chính:**
   * Lấy node có $f(n)$ thấp nhất từ `Open Set` làm `Current Node` để xét.
   * Kiểm tra: Nếu `Current Node` chính là `Target Node` $\rightarrow$ Kết thúc tìm kiếm (Tìm thấy đường).
   * Loại bỏ `Current Node` khỏi `Open Set` và thêm vào `Closed Set`.
3. **Duyệt node lân cận (Neighbors):**
   * Duyệt qua 8 node xung quanh `Current Node`.
   * Nếu node lân cận là vùng không thể đi (`!isWalkable`) hoặc đã nằm trong `Closed Set` $\rightarrow$ Bỏ qua.
   * **Xử lý Corner Cutting:** Nếu node lân cận đang xét nằm ở góc chéo, kiểm tra 2 node liền kề tạo thành góc đó. Nếu 1 trong 2 hoặc cả 2 node đó bị block $\rightarrow$ Cấm đi chéo qua góc đó để tránh lỗi lính chui xuyên khe giữa 2 vật cản đối góc.
   * Tính tổng chi phí `gCost` dự kiến (bằng `gCost` của `Current` + chi phí `10` hoặc `14` để đi tới lân cận).
   * Nếu chi phí này thấp hơn `gCost` hiện tại của node lân cận, hoặc node lân cận chưa nằm trong `Open Set`:
     * Cập nhật lại thuộc tính `parent` của node lân cận trỏ về `Current Node`.
     * Cập nhật `gCost` và tính lại `hCost`.
     * Thêm node vào `Open Set` nếu chưa có.
4. **Truy vết (Retrace Path):**
   * Khi chạm tới đích, dùng vòng lặp `while` dò ngược thuộc tính `parent` từ `Target Node` về `Start Node`, sau đó đảo ngược (`Reverse`) danh sách để thu được lộ trình từ `Start` $\rightarrow$ `Target`.
5. **Trường hợp biên (Edge Cases):**
   * *Không tìm thấy đường hoặc bị giới hạn phạm vi:* Thuật toán lưu lại `closestNodeToTarget` (node đi được có `hCost` thấp nhất đã tiếp cận). Nếu không chạm được tâm đích, trả về lộ trình tới `closestNodeToTarget` để đơn vị tiến sát tới mép vật cản thay vì đứng yên tại chỗ.

---

## 4. Áp dụng vào thực tế dự án "Tiny Tactics"

### 4.1 Xử lý Địa hình Tĩnh, Vùng Nước & Điểm thắt (Choke Points)
* **Đồng bộ Tilemap mặt đất và vật cản (`EvaluateCellWalkable`):** Trong cấu trúc bản đồ `PvE.unity` ($100 \times 100$, `cellSize = 1`), lớp `Water` phủ toàn bộ nền bên dưới các lớp đất liền (`Ground_Base`, `Ground_Higher`). Khi `PathfindingGrid` khởi tạo, một ô chỉ được đánh dấu đi được (`isWalkable = true`) khi thỏa mãn đồng thời 2 điều kiện:
  1. Ô đó có tile thuộc danh sách `walkableGroundTilemaps` (`Ground_Base`, `Ground_Higher`, cầu qua sông) — loại bỏ toàn bộ vùng nước hở mà không cần tô tay Collider lên mặt biển.
  2. Không bị đè bởi collider thuộc `obstacleLayerMask` (`Physics2D.OverlapBox`).
* **Điểm thắt (Choke Points):** Kết hợp luật cấm Corner Cutting, quân lính tự động xếp hàng di chuyển qua các hẻm núi hoặc cầu hẹp 1–2 ô mà không bị kẹt góc.

### 4.2 Xử lý Vật cản Động (Dynamic Building Obstacles)
* **Xây dựng & Phá hủy công trình:** Khi đặt công trình mới, `BuildingOccupancyManager` gọi `PathfindingGrid.Instance.UpdateNodeWalkable(worldPos, false)` cho toàn bộ footprint (ví dụ Lâu đài $3 \times 3$, Nhà dân $2 \times 2$). Khi công trình sập, cập nhật lại `true` để thông đường.
* **Khai thác cạn kiệt tài nguyên (`RefreshObstacleNodes`):** Khi cây bị đốn hạ hoặc mỏ vàng cạn kiệt, `ResourceDeposit` tắt collider và gọi `RefreshObstacleNodes(bounds)`. Hàm này đánh giá lại qua `EvaluateCellWalkable()` để đảm bảo chỉ mở đường ở ô đất liền, tránh mở nhầm ô nước giáp bờ biển.

### 4.3 Tương tác Đơn vị Quân & Khai thác Tài nguyên
* **Nông dân tiếp cận mép Collider (`ClosestPoint`):** Mỏ vàng, cây cối và Lâu đài có `isWalkable = false`. Thay vì đo khoảng cách tới tâm đối tượng (`transform.position`), `WorkerFSM` sử dụng `Collider2D.ClosestPoint()` để tính khoảng cách từ chân nông dân tới **mép ngoài gần nhất của vật cản** (`interactionRange = 0.45f`), giúp nông dân áp sát tận gốc cây và tường Lâu đài trước khi thao tác.
* **Cơ chế Attack-Move (Phím A + Click):** Đơn vị quân hành quân theo danh sách Waypoint từ A*, đồng thời định kỳ quét địch bằng `Physics2D.OverlapCircleAll`. Khi gặp địch thì dừng tiến độ đường dài để giao tranh, tiêu diệt xong tự tiếp tục di chuyển tới điểm hẹn.

### 4.4 Giải pháp Tối ưu Hóa Hiệu Năng (Performance Optimization)
* **Reset Node $O(1)$ bằng `globalRunId`:** Thay vì chạy vòng lặp kép duyệt lại toàn bộ $100 \times 100 = 10.000$ ô mỗi lần gọi `FindPath()`, mỗi node lưu `lastRunId`. Chỉ những node thực sự được thuật toán A* chạm tới trong lượt tìm đường hiện tại (`currentRunId`) mới được reset `gCost` và `parent`.
* **Giới hạn tần suất Re-path:** Khi cập nhật đường đi động theo sương mù, `UnitController` giới hạn chu kỳ tính lại đường (`lastRepathTime >= 0.15s`) để tránh spike CPU khi điều khiển đạo quân lớn.

### 4.5 Phân bổ Đội hình & Cơ chế Chống đè lấn lính (Formation & Separation)
1. **Vòng tròn đồng tâm (Concentric Rings / Hexagonal Packing):** Đơn vị đầu tiên chiếm tâm điểm click ($R = 0$); vòng thứ $k$ có bán kính $R_k = k \times \text{unitSpacing}$, chứa tối đa $6k$ đơn vị cách đều nhau góc $\Delta\theta = \frac{2\pi}{6k}$, giúp đội hình gom gọn như tổ ong.
2. **Làm mượt đường đi (Path Smoothing):** Dùng tích vô hướng `Vector2.Dot(dirPrev, dirNext) < 0.999f` để lược bỏ các waypoint trung gian thẳng hàng.
3. **Lực đẩy tách nhau (Separation Steering Force):** Cộng lực đẩy tỷ lệ nghịch khoảng cách trong bán kính `separationRadius` vào vector vận tốc khi đang di chuyển, kết hợp cơ chế **trượt dọc vật cản (`ResolveWalkableStep`)** trên 2 trục X/Y để lính không bị đứng khựng khi lực tách đàn đẩy sát mép bờ nước hoặc gốc cây.

### 4.6 Xử lý Click Ngoài Map, Vùng Nước & Tìm Đường Theo Fog of War
Để khắc phục tình trạng quân đứng yên khi người chơi click ra ngoài biên bản đồ, đi vòng quanh địa hình lớn khi click xuống nước, hoặc rò rỉ thông tin địa hình trong vùng tối, hệ thống áp dụng 3 quy tắc điều hướng:

1. **Cắt tia tại ranh giới bản đồ (Ray-Boundary Clamping):**
   * Khi tọa độ click nằm ngoài phạm vi khung lưới $[minX, maxX] \times [minY, maxY]$, hàm `ClampToGridWorldPosition(startPos, targetPos)` tính giao điểm chính xác giữa đoạn thẳng từ vị trí đơn vị tới điểm click với cạnh biên của bản đồ (thay vì kẹp từng trục độc lập gây trượt dọc viền map). Nhờ vậy, quân luôn hành quân thẳng hướng click tới sát mép biên rồi dừng lại.
2. **Dò ngược mép vật cản trong vùng đã mở tầm nhìn (`FindWalkableNodeBeforeObstacle`):**
   * Khi người chơi click trực tiếp vào vùng nước, vách núi hoặc cụm rừng trong vùng sáng (`Visible`) hoặc vùng xám (`Explored`), thuật toán không dùng BFS quét vòng quanh điểm click (vốn dễ chọn nhầm ô đất ở bờ bên kia). Thay vào đó, hệ thống dò ngược dọc theo tia từ điểm click về phía đơn vị xuất phát để lấy **ô đi được đầu tiên ngay trước mép vật cản**, giúp đạo quân tiến sát tới mép bờ đối diện và dừng đứng nhìn.
3. **Tìm đường tôn trọng Sương mù chiến tranh (Fog-Aware Pathfinding & Dynamic Re-pathing):**
   * **Không làm lộ địa hình ẩn (*Zero Fog Leak*):** Với các ô chưa từng khám phá (`!FogOfWarManager.IsPositionExplored`), `IsNodeWalkableWithFog()` tạm coi là có thể đi qua để A* không tự vẽ đường vòng quanh vách núi chưa lộ diện; quân sẽ xuất phát tiến thẳng vào vùng tối để trinh sát.
   * **Phản ứng động khi mở tầm nhìn (`HandleFogUpdated`):** Mỗi khi `FogOfWarManager.OnFogUpdated` mở thêm vùng sáng mới, `UnitController` kiểm tra dọc đoạn đường phía trước. Nếu phát hiện vật cản mới lộ diện:
     * Với vật cản đơn lẻ (cây $1 \times 1$, tảng đá nhỏ): A* tự động tính lại đường lách qua trong phạm vi ngân sách đi vòng cục bộ (`MAX_LOCAL_DETOUR_COST = 25`, độ lệch ngang tối đa `MAX_LATERAL_DEVIATION_CELLS = 2.2f` so với đường thẳng tới đích).
     * Với địa hình chắn lớn (sông, vách núi, rìa bản đồ): Đường vòng vượt quá ngưỡng cục bộ nên A* dừng mở rộng và đưa quân tiến tới sát mép vật cản rồi dừng lại, buộc người chơi chủ động điều hướng mở đường vòng.

> **[!IMPORTANT] Lưu ý khi cấu hình trong Unity Editor:**
> * Trên GameObject `PathfindingSystem` (`PathfindingGrid`), phải gán đầy đủ các Tilemap mặt đất đi được (`Ground_Base`, `Ground_Higher`) vào mảng **Walkable Ground Tilemaps** để vùng nước không có nền đất tự động được nhận diện là vật cản.
> * Các biến `unitSpacing` (trong `RTSUnitManager`, khuyên dùng `0.3`) và `separationRadius` (trong `UnitController`, khuyên dùng `0.25`) được serialize trên Inspector; cần kiểm tra trực tiếp trên Prefab nếu cập nhật giá trị mặc định trong code.