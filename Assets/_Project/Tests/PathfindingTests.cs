using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using TinyTactics.Pathfinding;

namespace TinyTactics.Tests
{
    public class PathfindingTests
    {
        private GameObject _gridObject;
        private PathfindingGrid _grid;
        private Pathfinding.Pathfinding _pathfinding;

        [SetUp]
        public void SetUp()
        {
            _gridObject = new GameObject("TestPathfindingGrid");
            _gridObject.SetActive(false);

            _grid = _gridObject.AddComponent<PathfindingGrid>();
            SetPrivateField(_grid, "gridWidth", 10);
            SetPrivateField(_grid, "gridHeight", 10);
            SetPrivateField(_grid, "cellSize", 1f);
            SetPrivateField(_grid, "originPosition", Vector3.zero);
            SetPrivateField(_grid, "obstacleLayerMask", (LayerMask)0);

            _gridObject.SetActive(true);
            _pathfinding = new Pathfinding.Pathfinding();
        }

        [TearDown]
        public void TearDown()
        {
            if (_gridObject != null)
            {
                Object.DestroyImmediate(_gridObject);
            }
        }

        [Test]
        public void FindPath_OnEmptyGrid_ReturnsValidPathToTarget()
        {
            Vector3 start = new Vector3(0.5f, 0.5f, 0f);
            Vector3 target = new Vector3(5.5f, 5.5f, 0f);

            List<Vector3> path = _pathfinding.FindPath(start, target);

            Assert.IsNotNull(path);
            Assert.Greater(path.Count, 1);
            Assert.AreEqual(new Vector3(5.5f, 5.5f, 0f), path[path.Count - 1]);
        }

        [Test]
        public void FindPath_WithObstacleWall_NavigatesAroundBlockedCells()
        {
            // Tạo bức tường dọc tại cột x = 3 từ y = 0 đến y = 6
            for (int y = 0; y <= 6; y++)
            {
                _grid.UpdateNodeWalkable(new Vector3(3.5f, y + 0.5f, 0f), false);
            }

            Vector3 start = new Vector3(1.5f, 2.5f, 0f);
            Vector3 target = new Vector3(5.5f, 2.5f, 0f);

            List<Vector3> path = _pathfinding.FindPath(start, target);

            Assert.IsNotNull(path);
            Assert.Greater(path.Count, 2);

            for (int i = 0; i < path.Count; i++)
            {
                PathNode node = _grid.GetNodeFromWorldPosition(path[i]);
                Assert.IsNotNull(node);
                Assert.IsTrue(node.isWalkable, $"Waypoint tại ({node.x}, {node.y}) không được đi qua ô vật cản.");
            }
        }

        [Test]
        public void FindPath_WhenCompletelySeparatedByWall_ReturnsNull()
        {
            // Chặn toàn bộ cột x = 4 từ đáy (y = 0) lên đỉnh (y = 9) để cô lập hoàn toàn hai nửa bản đồ
            for (int y = 0; y < 10; y++)
            {
                _grid.UpdateNodeWalkable(new Vector3(4.5f, y + 0.5f, 0f), false);
            }

            Vector3 start = new Vector3(1.5f, 5.5f, 0f);
            Vector3 unreachableTarget = new Vector3(7.5f, 5.5f, 0f);

            List<Vector3> path = _pathfinding.FindPath(start, unreachableTarget);

            Assert.IsNull(path);
        }

        [Test]
        public void FindPath_WhenTargetCellIsObstacle_PicksNearestWalkableNeighbor()
        {
            Vector3 blockedTarget = new Vector3(5.5f, 5.5f, 0f);
            _grid.UpdateNodeWalkable(blockedTarget, false);

            List<Vector3> path = _pathfinding.FindPath(new Vector3(1.5f, 5.5f, 0f), blockedTarget);

            Assert.IsNotNull(path);
            Assert.Greater(path.Count, 0);

            PathNode finalNode = _grid.GetNodeFromWorldPosition(path[path.Count - 1]);
            Assert.IsNotNull(finalNode);
            Assert.IsTrue(finalNode.isWalkable);
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, $"Không tìm thấy field '{fieldName}'.");
            field.SetValue(target, value);
        }
    }
}
