using UnityEngine;
using UnityEngine.Tilemaps;
using TinyTactics.FogOfWar;

namespace TinyTactics.Pathfinding
{
    /// <summary>
    /// Quản lý dữ liệu hệ thống lưới 2D, sinh tọa độ thế giới và nhận diện vật cản.
    /// </summary>
    public class PathfindingGrid : MonoBehaviour
    {
        public static PathfindingGrid Instance { get; private set; }

        [Header("Grid Configuration")]
        [SerializeField] private int gridWidth = 100;
        [SerializeField] private int gridHeight = 100;
        [SerializeField] private float cellSize = 1f;
        [SerializeField] private Vector3 originPosition = Vector3.zero;

        [Header("Obstacle & Terrain Detection")]
        [SerializeField] private LayerMask obstacleLayerMask;

        [Tooltip("Kéo các Tilemap mặt đất đi được vào đây (vd: Ground_Base, Ground_Higher, Bridge). Ô không có tile nào thuộc danh sách này sẽ bị khóa như vùng nước.")]
        [SerializeField] private Tilemap[] walkableGroundTilemaps;

        private PathNode[,] gridArray;

        public int GridWidth => gridWidth;
        public int GridHeight => gridHeight;
        public float CellSize => cellSize;
        public Vector3 OriginPosition => originPosition;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            else
            {
                Destroy(gameObject);
                return;
            }

            InitializeGrid();
        }

        private void InitializeGrid()
        {
            gridArray = new PathNode[gridWidth, gridHeight];

            for (int x = 0; x < gridWidth; x++)
            {
                for (int y = 0; y < gridHeight; y++)
                {
                    Vector3 worldPos = GetWorldPosition(x, y) + new Vector3(cellSize / 2f, cellSize / 2f, 0f);
                    bool isWalkable = EvaluateCellWalkable(worldPos);

                    gridArray[x, y] = new PathNode(x, y, worldPos, isWalkable);
                }
            }
        }

        /// <summary>
        /// Đánh giá một ô tại worldPos có đi được hay không:
        /// 1. Nếu có cấu hình walkableGroundTilemaps: bắt buộc ô phải có tile nền đất/cầu (loại bỏ vùng nước hở).
        /// 2. Không bị đè bởi collider thuộc obstacleLayerMask (vách đá, viền map, cây, mỏ, công trình).
        /// </summary>
        private bool EvaluateCellWalkable(Vector3 worldPos)
        {
            if (HasConfiguredGroundTilemaps() && !HasWalkableGroundTileAt(worldPos))
            {
                return false;
            }

            bool isObstacle = Physics2D.OverlapBox(
                worldPos,
                new Vector2(cellSize * 0.9f, cellSize * 0.9f),
                0f,
                obstacleLayerMask
            );

            return !isObstacle;
        }

        private bool HasConfiguredGroundTilemaps()
        {
            if (walkableGroundTilemaps == null || walkableGroundTilemaps.Length == 0)
                return false;

            for (int i = 0; i < walkableGroundTilemaps.Length; i++)
            {
                if (walkableGroundTilemaps[i] != null)
                    return true;
            }

            return false;
        }

        private bool HasWalkableGroundTileAt(Vector3 worldPos)
        {
            for (int i = 0; i < walkableGroundTilemaps.Length; i++)
            {
                Tilemap tilemap = walkableGroundTilemaps[i];
                if (tilemap == null)
                    continue;

                Vector3Int cellPos = tilemap.WorldToCell(worldPos);
                if (tilemap.HasTile(cellPos))
                {
                    return true;
                }
            }

            return false;
        }

        public Vector3 GetWorldPosition(int x, int y)
        {
            return new Vector3(x, y, 0f) * cellSize + originPosition;
        }

        public void GetGridCoordinates(Vector3 worldPosition, out int x, out int y)
        {
            x = Mathf.FloorToInt((worldPosition.x - originPosition.x) / cellSize);
            y = Mathf.FloorToInt((worldPosition.y - originPosition.y) / cellSize);
        }

        public PathNode GetNode(int x, int y)
        {
            if (x >= 0 && y >= 0 && x < gridWidth && y < gridHeight)
            {
                return gridArray[x, y];
            }
            return null;
        }

        public PathNode GetNodeFromWorldPosition(Vector3 worldPosition)
        {
            GetGridCoordinates(worldPosition, out int x, out int y);
            return GetNode(x, y);
        }

        public Vector3 ClampToGridWorldPosition(Vector3 rawWorldPos)
        {
            float halfCell = cellSize * 0.5f;
            float minX = originPosition.x + halfCell;
            float maxX = originPosition.x + (gridWidth - 0.5f) * cellSize;
            float minY = originPosition.y + halfCell;
            float maxY = originPosition.y + (gridHeight - 0.5f) * cellSize;

            return new Vector3(
                Mathf.Clamp(rawWorldPos.x, minX, maxX),
                Mathf.Clamp(rawWorldPos.y, minY, maxY),
                rawWorldPos.z
            );
        }

        public Vector3 ClampToGridWorldPosition(Vector3 startWorldPos, Vector3 rawTargetPos)
        {
            float halfCell = cellSize * 0.5f;
            float minX = originPosition.x + halfCell;
            float maxX = originPosition.x + (gridWidth - 0.5f) * cellSize;
            float minY = originPosition.y + halfCell;
            float maxY = originPosition.y + (gridHeight - 0.5f) * cellSize;

            if (rawTargetPos.x >= minX && rawTargetPos.x <= maxX &&
                rawTargetPos.y >= minY && rawTargetPos.y <= maxY)
            {
                return rawTargetPos;
            }

            float sx = Mathf.Clamp(startWorldPos.x, minX, maxX);
            float sy = Mathf.Clamp(startWorldPos.y, minY, maxY);
            float dx = rawTargetPos.x - sx;
            float dy = rawTargetPos.y - sy;

            float t = 1f;
            if (dx > 0.0001f)
                t = Mathf.Min(t, (maxX - sx) / dx);
            else if (dx < -0.0001f)
                t = Mathf.Min(t, (minX - sx) / dx);

            if (dy > 0.0001f)
                t = Mathf.Min(t, (maxY - sy) / dy);
            else if (dy < -0.0001f)
                t = Mathf.Min(t, (minY - sy) / dy);

            t = Mathf.Clamp01(t);

            return new Vector3(
                Mathf.Clamp(sx + dx * t, minX, maxX),
                Mathf.Clamp(sy + dy * t, minY, maxY),
                rawTargetPos.z
            );
        }

        public PathNode FindWalkableNodeBeforeObstacle(Vector3 startWorldPos, Vector3 blockedTargetPos, bool respectFogOfWar)
        {
            Vector2 start = startWorldPos;
            Vector2 end = blockedTargetPos;
            float totalDist = Vector2.Distance(start, end);

            if (totalDist <= 0.001f)
            {
                return GetNodeFromWorldPosition(startWorldPos);
            }

            float step = Mathf.Max(0.1f, cellSize * 0.4f);
            int steps = Mathf.CeilToInt(totalDist / step);

            for (int i = 1; i <= steps; i++)
            {
                float t = 1f - (float)i / steps;
                Vector3 samplePos = Vector2.Lerp(start, end, t);
                PathNode node = GetNodeFromWorldPosition(samplePos);

                if (node != null && IsNodeWalkableWithFog(node, respectFogOfWar))
                {
                    return node;
                }
            }

            return GetNodeFromWorldPosition(startWorldPos);
        }

        public bool IsNodeWalkableWithFog(PathNode node, bool respectFogOfWar)
        {
            if (node == null)
            {
                return false;
            }

            if (respectFogOfWar &&
                FogOfWarManager.Instance != null &&
                FogOfWarManager.Instance.IsInitialized)
            {
                if (!FogOfWarManager.Instance.IsPositionExplored(node.worldPosition))
                {
                    return true;
                }
            }

            return node.isWalkable;
        }

        public void UpdateNodeWalkable(Vector3 worldPosition, bool isWalkable)
        {
            PathNode node = GetNodeFromWorldPosition(worldPosition);
            if (node != null)
            {
                node.isWalkable = isWalkable;
            }
        }

        public void RefreshObstacleNodes(Bounds changedBounds)
        {
            if (gridArray == null)
                return;

            Vector3 padding = new Vector3(cellSize, cellSize, 0f);

            GetGridCoordinates(changedBounds.min - padding, out int minX, out int minY);
            GetGridCoordinates(changedBounds.max + padding, out int maxX, out int maxY);

            minX = Mathf.Clamp(minX, 0, gridWidth - 1);
            maxX = Mathf.Clamp(maxX, 0, gridWidth - 1);
            minY = Mathf.Clamp(minY, 0, gridHeight - 1);
            maxY = Mathf.Clamp(maxY, 0, gridHeight - 1);

            float halfCell = cellSize * 0.45f;

            for (int x = minX; x <= maxX; x++)
            {
                for (int y = minY; y <= maxY; y++)
                {
                    PathNode node = gridArray[x, y];
                    if (node == null)
                        continue;

                    bool overlapsX =
                        changedBounds.max.x >= node.worldPosition.x - halfCell &&
                        changedBounds.min.x <= node.worldPosition.x + halfCell;

                    bool overlapsY =
                        changedBounds.max.y >= node.worldPosition.y - halfCell &&
                        changedBounds.min.y <= node.worldPosition.y + halfCell;

                    if (!overlapsX || !overlapsY)
                        continue;

                    node.isWalkable = EvaluateCellWalkable(node.worldPosition);
                }
            }
        }

        public PathNode GetNearestWalkableNode(PathNode targetNode, int maxSearchRadius = 15)
        {
            return GetNearestWalkableNodeWithFog(targetNode, targetNode != null ? targetNode.worldPosition : Vector3.zero, false, maxSearchRadius);
        }

        public PathNode GetNearestWalkableNodeWithFog(PathNode targetNode, Vector3 preferredOrigin, bool respectFogOfWar, int maxSearchRadius = 40)
        {
            if (targetNode == null)
            {
                return null;
            }

            if (IsNodeWalkableWithFog(targetNode, respectFogOfWar))
            {
                return targetNode;
            }

            for (int r = 1; r <= maxSearchRadius; r++)
            {
                PathNode bestCandidate = null;
                float bestDistSqr = float.MaxValue;

                for (int x = -r; x <= r; x++)
                {
                    for (int y = -r; y <= r; y++)
                    {
                        if (Mathf.Abs(x) == r || Mathf.Abs(y) == r)
                        {
                            PathNode neighbor = GetNode(targetNode.x + x, targetNode.y + y);
                            if (neighbor != null && IsNodeWalkableWithFog(neighbor, respectFogOfWar))
                            {
                                float distSqr = (neighbor.worldPosition - preferredOrigin).sqrMagnitude;
                                if (distSqr < bestDistSqr)
                                {
                                    bestDistSqr = distSqr;
                                    bestCandidate = neighbor;
                                }
                            }
                        }
                    }
                }

                if (bestCandidate != null)
                {
                    return bestCandidate;
                }
            }

            return null;
        }

        private void OnDrawGizmos()
        {
            if (gridArray != null)
            {
                for (int x = 0; x < gridWidth; x++)
                {
                    for (int y = 0; y < gridHeight; y++)
                    {
                        PathNode node = gridArray[x, y];
                        if (node != null && !node.isWalkable)
                        {
                            Gizmos.color = new Color(1f, 0f, 0f, 0.6f);
                            Gizmos.DrawCube(node.worldPosition, new Vector3(cellSize, cellSize, 0.1f) * 0.9f);
                        }
                    }
                }

                Gizmos.color = Color.white;
                Vector3 boundsSize = new Vector3(gridWidth * cellSize, gridHeight * cellSize, 0f);
                Vector3 center = originPosition + boundsSize / 2f;
                Gizmos.DrawWireCube(center, boundsSize);
            }
            else
            {
                Gizmos.color = Color.cyan;
                Vector3 boundsSize = new Vector3(gridWidth * cellSize, gridHeight * cellSize, 0f);
                Vector3 center = originPosition + boundsSize / 2f;
                Gizmos.DrawWireCube(center, boundsSize);
            }
        }
    }
}