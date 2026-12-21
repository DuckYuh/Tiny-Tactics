using System.Collections.Generic;
using UnityEngine;
using TinyTactics.FogOfWar;

namespace TinyTactics.Pathfinding
{
    /// <summary>
    /// Pure C# Service xử lý thuật toán tìm đường A* 8 hướng trên Grid 2D.
    /// - Click vào ô đi được (sáng/xám): tìm đường vòng đầy đủ (qua cầu, hẻm núi...).
    /// - Click vào ô không đi được (sáng/xám) hoặc vùng tối: tiến thẳng tới sát mép vật cản phía trước và dừng đứng nhìn.
    /// </summary>
    public class Pathfinding
    {
        private const int MOVE_STRAIGHT_COST = 10;
        private const int MOVE_DIAGONAL_COST = 14;
        private const int MAX_LOCAL_DETOUR_COST = 25;
        private const float MAX_LATERAL_DEVIATION_CELLS = 2.2f;

        private static int globalRunId = 0;

        public List<Vector3> FindPath(Vector3 startWorldPos, Vector3 targetWorldPos)
        {
            return FindPath(startWorldPos, targetWorldPos, false);
        }

        public List<Vector3> FindPath(Vector3 startWorldPos, Vector3 targetWorldPos, bool respectFogOfWar)
        {
            PathfindingGrid grid = PathfindingGrid.Instance;
            if (grid == null)
            {
                return null;
            }

            Vector3 clampedTargetPos = grid.ClampToGridWorldPosition(startWorldPos, targetWorldPos);

            PathNode startNode = grid.GetNodeFromWorldPosition(startWorldPos);
            PathNode rawTargetNode = grid.GetNodeFromWorldPosition(clampedTargetPos);

            if (startNode == null || rawTargetNode == null)
            {
                return null;
            }

            bool wasRawTargetBlocked = !grid.IsNodeWalkableWithFog(rawTargetNode, respectFogOfWar);
            PathNode targetNode = rawTargetNode;

            if (wasRawTargetBlocked)
            {
                // Dò ngược trên tia từ điểm click về phía đơn vị để lấy đúng mép bờ nước/vách núi phía trước
                targetNode = grid.FindWalkableNodeBeforeObstacle(startWorldPos, clampedTargetPos, respectFogOfWar);
                if (targetNode == null)
                {
                    return null;
                }
            }

            if (startNode == targetNode)
            {
                return new List<Vector3>();
            }

            globalRunId++;
            int currentRunId = globalRunId;

            List<PathNode> openList = new List<PathNode> { startNode };
            HashSet<PathNode> closedSet = new HashSet<PathNode>();

            startNode.ResetIfNewRun(currentRunId);
            startNode.gCost = 0;
            startNode.hCost = CalculateDistanceCost(startNode, targetNode);

            PathNode closestNodeToTarget = startNode;
            int lowestHCost = startNode.hCost;

            bool isTargetUnexplored = respectFogOfWar &&
                                      FogOfWarManager.Instance != null &&
                                      FogOfWarManager.Instance.IsInitialized &&
                                      !FogOfWarManager.Instance.IsPositionExplored(rawTargetNode.worldPosition);

            // Chỉ giới hạn đường vòng khi đích nằm trong sương mù chưa mở hoặc người chơi click thẳng vào vật cản
            bool limitDetour = isTargetUnexplored || wasRawTargetBlocked;
            int maxAllowedFCost = limitDetour
                ? startNode.hCost + MAX_LOCAL_DETOUR_COST
                : int.MaxValue;

            float maxLateralWorldDist = MAX_LATERAL_DEVIATION_CELLS * grid.CellSize;
            Vector2 lineStart = startNode.worldPosition;
            Vector2 lineEnd = targetNode.worldPosition;

            while (openList.Count > 0)
            {
                PathNode currentNode = GetLowestFCostNode(openList);

                if (currentNode == targetNode)
                {
                    return RetracePath(startNode, targetNode);
                }

                if (currentNode.hCost < lowestHCost)
                {
                    lowestHCost = currentNode.hCost;
                    closestNodeToTarget = currentNode;
                }

                openList.Remove(currentNode);
                closedSet.Add(currentNode);

                foreach (PathNode neighborNode in GetNeighborList(grid, currentNode))
                {
                    if (closedSet.Contains(neighborNode))
                    {
                        continue;
                    }

                    if (!grid.IsNodeWalkableWithFog(neighborNode, respectFogOfWar))
                    {
                        closedSet.Add(neighborNode);
                        continue;
                    }

                    if (IsDiagonal(currentNode, neighborNode))
                    {
                        if (!CanMoveDiagonally(grid, currentNode, neighborNode, respectFogOfWar))
                        {
                            continue;
                        }
                    }

                    if (limitDetour)
                    {
                        float lateralDist = DistanceToSegment(neighborNode.worldPosition, lineStart, lineEnd);
                        if (lateralDist > maxLateralWorldDist)
                        {
                            continue;
                        }
                    }

                    neighborNode.ResetIfNewRun(currentRunId);

                    int tentativeGCost = currentNode.gCost + CalculateDistanceCost(currentNode, neighborNode);
                    int neighborHCost = CalculateDistanceCost(neighborNode, targetNode);

                    if (tentativeGCost + neighborHCost > maxAllowedFCost)
                    {
                        continue;
                    }

                    if (tentativeGCost < neighborNode.gCost)
                    {
                        neighborNode.parent = currentNode;
                        neighborNode.gCost = tentativeGCost;
                        neighborNode.hCost = neighborHCost;

                        if (!openList.Contains(neighborNode))
                        {
                            openList.Add(neighborNode);
                        }
                    }
                }
            }

            if (closestNodeToTarget != null && closestNodeToTarget != startNode)
            {
                return RetracePath(startNode, closestNodeToTarget);
            }

            return null;
        }

        private float DistanceToSegment(Vector2 point, Vector2 segStart, Vector2 segEnd)
        {
            Vector2 seg = segEnd - segStart;
            float segLengthSqr = seg.sqrMagnitude;
            if (segLengthSqr < 0.0001f)
            {
                return Vector2.Distance(point, segStart);
            }

            float t = Mathf.Clamp01(Vector2.Dot(point - segStart, seg) / segLengthSqr);
            Vector2 projection = segStart + t * seg;
            return Vector2.Distance(point, projection);
        }

        private List<Vector3> RetracePath(PathNode startNode, PathNode endNode)
        {
            List<Vector3> path = new List<Vector3>();
            PathNode currentNode = endNode;

            while (currentNode != startNode && currentNode != null)
            {
                path.Add(currentNode.worldPosition);
                currentNode = currentNode.parent;
            }

            path.Reverse();
            return path;
        }

        private int CalculateDistanceCost(PathNode a, PathNode b)
        {
            int xDistance = Mathf.Abs(a.x - b.x);
            int yDistance = Mathf.Abs(a.y - b.y);
            int remaining = Mathf.Abs(xDistance - yDistance);
            return MOVE_DIAGONAL_COST * Mathf.Min(xDistance, yDistance) + MOVE_STRAIGHT_COST * remaining;
        }

        private PathNode GetLowestFCostNode(List<PathNode> pathNodeList)
        {
            PathNode lowestFCostNode = pathNodeList[0];
            for (int i = 1; i < pathNodeList.Count; i++)
            {
                PathNode candidate = pathNodeList[i];
                if (candidate.fCost < lowestFCostNode.fCost ||
                   (candidate.fCost == lowestFCostNode.fCost && candidate.hCost < lowestFCostNode.hCost))
                {
                    lowestFCostNode = candidate;
                }
            }
            return lowestFCostNode;
        }

        private List<PathNode> GetNeighborList(PathfindingGrid grid, PathNode currentNode)
        {
            List<PathNode> neighborList = new List<PathNode>(8);

            for (int x = -1; x <= 1; x++)
            {
                for (int y = -1; y <= 1; y++)
                {
                    if (x == 0 && y == 0)
                    {
                        continue;
                    }

                    PathNode neighbor = grid.GetNode(currentNode.x + x, currentNode.y + y);
                    if (neighbor != null)
                    {
                        neighborList.Add(neighbor);
                    }
                }
            }

            return neighborList;
        }

        private bool IsDiagonal(PathNode a, PathNode b)
        {
            return a.x != b.x && a.y != b.y;
        }

        private bool CanMoveDiagonally(PathfindingGrid grid, PathNode currentNode, PathNode targetNeighbor, bool respectFogOfWar)
        {
            PathNode horizontalNode = grid.GetNode(targetNeighbor.x, currentNode.y);
            PathNode verticalNode = grid.GetNode(currentNode.x, targetNeighbor.y);

            return grid.IsNodeWalkableWithFog(horizontalNode, respectFogOfWar) &&
                   grid.IsNodeWalkableWithFog(verticalNode, respectFogOfWar);
        }
    }
}