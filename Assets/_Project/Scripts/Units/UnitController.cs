using System.Collections.Generic;
using UnityEngine;
using TinyTactics.Pathfinding;
using TinyTactics.Animation;
using TinyTactics.Core;
using TinyTactics.FogOfWar;
using TinyTactics.Combat;
using TinyTactics.Factions;

namespace TinyTactics.Units
{
    /// <summary>
    /// Component điều khiển hành vi di chuyển và né nhau (Separation) của từng đơn vị lính.
    /// Tự động tính lại đường đi khi Fog of War mở ra làm lộ vật cản mới trên tuyến đường.
    /// </summary>
    [RequireComponent(typeof(CircleCollider2D))]
    public class UnitController : MonoBehaviour, IPoolable
    {
        [Header("Movement Settings")]
        [Tooltip("Tốc độ di chuyển cơ sở của đơn vị")]
        [SerializeField] private float moveSpeed = 3.5f;

        [Tooltip("Khoảng cách tối thiểu để xác nhận đã chạm mốc Waypoint")]
        [SerializeField] private float waypointTolerance = 0.15f;

        [Header("Separation Settings (Tránh đè nhau)")]
        [Tooltip("Bán kính phát hiện các đồng minh xung quanh để kích hoạt lực tách")]
        [SerializeField] private float separationRadius = 0.6f;

        [Tooltip("Độ mạnh của lực đẩy tách nhau")]
        [SerializeField] private float separationStrength = 2.5f;

        [Tooltip("LayerMask định danh các đơn vị lính đồng minh")]
        [SerializeField] private LayerMask unitLayerMask;

        private List<Vector3> currentPath;
        private int currentWaypointIndex = 0;
        private bool isMoving = false;
        private Vector3 currentDestination;
        private float lastRepathTime = -1f;

        private Pathfinding.Pathfinding pathfindingService;

        private UnitAnimationController unitAnimation;
        private SpriteRenderer spriteRenderer;
        private HealthSystem healthSystem;
        private UnitFaction unitFaction;
        private FactionVisual factionVisual;

        public bool IsMoving => isMoving;

        public void SetMoveSpeed(float speed)
        {
            if (speed > 0f)
            {
                moveSpeed = speed;
            }
        }

        public void FacePosition(Vector3 targetPosition)
        {
            if (spriteRenderer == null)
                return;

            float deltaX = targetPosition.x - transform.position.x;
            if (Mathf.Abs(deltaX) > 0.01f)
            {
                spriteRenderer.flipX = deltaX < 0f;
            }
        }

        private void Awake()
        {
            pathfindingService = new Pathfinding.Pathfinding();

            unitAnimation = GetComponent<UnitAnimationController>();
            spriteRenderer = GetComponent<SpriteRenderer>();
            healthSystem = GetComponent<HealthSystem>();
            unitFaction = GetComponent<UnitFaction>();
            factionVisual = GetComponent<FactionVisual>();
        }

        private void OnEnable()
        {
            FogOfWarManager.OnFogUpdated += HandleFogUpdated;
        }

        private void OnDisable()
        {
            FogOfWarManager.OnFogUpdated -= HandleFogUpdated;
        }

        private void Update()
        {
            HandleMovement();

            if (unitAnimation != null)
            {
                unitAnimation.SetMoving(isMoving);
            }
        }

        private bool ShouldRespectFogOfWar()
        {
            FogOfWarManager fogManager = FogOfWarManager.Instance;
            if (fogManager == null || !fogManager.IsInitialized)
            {
                return false;
            }

            Faction selfFaction = Faction.Blue;
            if (unitFaction != null)
            {
                selfFaction = unitFaction.TeamFaction;
            }
            else if (healthSystem != null)
            {
                selfFaction = healthSystem.TeamFaction;
            }
            else if (factionVisual != null && !string.IsNullOrWhiteSpace(factionVisual.FactionId))
            {
                selfFaction = FactionUtility.FromString(factionVisual.FactionId);
            }

            return selfFaction == fogManager.LocalPlayerFaction;
        }

        public void MoveTo(Vector3 destination)
        {
            if (pathfindingService == null)
            {
                pathfindingService = new Pathfinding.Pathfinding();
            }

            currentDestination = destination;
            bool respectFog = ShouldRespectFogOfWar();

            List<Vector3> rawPath = pathfindingService.FindPath(transform.position, destination, respectFog);

            if (rawPath != null && rawPath.Count > 0)
            {
                PathfindingGrid grid = PathfindingGrid.Instance;
                Vector3 clampedDestination = grid != null ? grid.ClampToGridWorldPosition(destination) : destination;

                PathNode destNode = grid != null
                    ? grid.GetNodeFromWorldPosition(clampedDestination)
                    : null;

                if (destNode != null &&
                    grid.IsNodeWalkableWithFog(destNode, respectFog) &&
                    Vector2.Distance(rawPath[rawPath.Count - 1], clampedDestination) <= grid.CellSize * 1.5f)
                {
                    rawPath[rawPath.Count - 1] = new Vector3(clampedDestination.x, clampedDestination.y, transform.position.z);
                }

                currentPath = SmoothPath(rawPath);
                currentWaypointIndex = 0;
                isMoving = true;
            }
            else
            {
                Stop();
            }
        }

        private void HandleFogUpdated()
        {
            if (!isMoving || currentPath == null || currentWaypointIndex >= currentPath.Count)
            {
                return;
            }

            if (!ShouldRespectFogOfWar())
            {
                return;
            }

            if (Time.time - lastRepathTime < 0.15f)
            {
                return;
            }

            PathfindingGrid grid = PathfindingGrid.Instance;
            FogOfWarManager fogManager = FogOfWarManager.Instance;
            if (grid == null || fogManager == null || !fogManager.IsInitialized)
            {
                return;
            }

            float stepDistance = Mathf.Max(0.1f, grid.CellSize * 0.5f);
            Vector3 segmentStart = transform.position;

            for (int i = currentWaypointIndex; i < currentPath.Count; i++)
            {
                Vector3 segmentEnd = currentPath[i];
                float segmentLength = Vector2.Distance(segmentStart, segmentEnd);
                int steps = Mathf.Max(1, Mathf.CeilToInt(segmentLength / stepDistance));

                for (int s = 1; s <= steps; s++)
                {
                    float t = (float)s / steps;
                    Vector3 samplePoint = Vector3.Lerp(segmentStart, segmentEnd, t);

                    if (!fogManager.IsPositionExplored(samplePoint))
                    {
                        continue;
                    }

                    PathNode node = grid.GetNodeFromWorldPosition(samplePoint);
                    if (node != null && !node.isWalkable)
                    {
                        lastRepathTime = Time.time;
                        MoveTo(currentDestination);
                        return;
                    }
                }

                segmentStart = segmentEnd;
            }
        }

        private List<Vector3> SmoothPath(List<Vector3> path)
        {
            if (path == null || path.Count <= 2)
            {
                return path;
            }

            List<Vector3> smoothed = new List<Vector3>();
            smoothed.Add(path[0]);

            for (int i = 1; i < path.Count - 1; i++)
            {
                Vector2 dirPrev = ((Vector2)(path[i] - smoothed[smoothed.Count - 1])).normalized;
                Vector2 dirNext = ((Vector2)(path[i + 1] - path[i])).normalized;

                if (Vector2.Dot(dirPrev, dirNext) < 0.999f)
                {
                    smoothed.Add(path[i]);
                }
            }

            smoothed.Add(path[path.Count - 1]);
            return smoothed;
        }

        private void HandleMovement()
        {
            if (!isMoving || currentPath == null || currentWaypointIndex >= currentPath.Count)
            {
                isMoving = false;
                return;
            }

            Vector3 targetWaypoint = currentPath[currentWaypointIndex];
            targetWaypoint.z = transform.position.z;

            float distanceToWaypoint = Vector2.Distance(transform.position, targetWaypoint);
            if (distanceToWaypoint <= waypointTolerance)
            {
                currentWaypointIndex++;
                if (currentWaypointIndex >= currentPath.Count)
                {
                    isMoving = false;
                    currentPath = null;
                    return;
                }
                targetWaypoint = currentPath[currentWaypointIndex];
                targetWaypoint.z = transform.position.z;
            }

            Vector3 dirTowardsWaypoint = (targetWaypoint - transform.position).normalized;
            Vector3 separationForce = CalculateSeparation();
            Vector3 movementVector = dirTowardsWaypoint * moveSpeed + separationForce;
            Vector3 deltaMove = movementVector * Time.deltaTime;

            transform.position = ResolveWalkableStep(transform.position, deltaMove);

            if (spriteRenderer != null && Mathf.Abs(movementVector.x) > 0.01f)
            {
                spriteRenderer.flipX = movementVector.x < 0f;
            }
        }

        private Vector3 ResolveWalkableStep(Vector3 currentPos, Vector3 deltaMove)
        {
            PathfindingGrid grid = PathfindingGrid.Instance;
            FogOfWarManager fogManager = FogOfWarManager.Instance;

            if (grid == null || fogManager == null || !fogManager.IsInitialized || !ShouldRespectFogOfWar())
            {
                return currentPos + deltaMove;
            }

            Vector3 candidate = currentPos + deltaMove;
            if (IsStepWalkable(grid, fogManager, candidate))
            {
                return candidate;
            }

            Vector3 candidateX = new Vector3(currentPos.x + deltaMove.x, currentPos.y, currentPos.z);
            if (IsStepWalkable(grid, fogManager, candidateX))
            {
                return candidateX;
            }

            Vector3 candidateY = new Vector3(currentPos.x, currentPos.y + deltaMove.y, currentPos.z);
            if (IsStepWalkable(grid, fogManager, candidateY))
            {
                return candidateY;
            }

            return currentPos;
        }

        private bool IsStepWalkable(PathfindingGrid grid, FogOfWarManager fogManager, Vector3 worldPos)
        {
            if (!fogManager.IsPositionExplored(worldPos))
            {
                return true;
            }

            PathNode node = grid.GetNodeFromWorldPosition(worldPos);
            return node != null && node.isWalkable;
        }

        private Vector3 CalculateSeparation()
        {
            Collider2D[] colliders = Physics2D.OverlapCircleAll(transform.position, separationRadius, unitLayerMask);
            if (colliders == null || colliders.Length <= 1)
            {
                return Vector3.zero;
            }

            Vector2 totalPushForce = Vector2.zero;
            int neighborCount = 0;

            foreach (Collider2D col in colliders)
            {
                if (col.gameObject == gameObject)
                {
                    continue;
                }

                Vector2 diff = (Vector2)transform.position - (Vector2)col.transform.position;
                float distance = diff.magnitude;

                if (distance < separationRadius && distance > 0.001f)
                {
                    float factor = (separationRadius - distance) / separationRadius;
                    totalPushForce += diff.normalized * factor;
                    neighborCount++;
                }
                else if (distance <= 0.001f)
                {
                    totalPushForce += Random.insideUnitCircle.normalized;
                    neighborCount++;
                }
            }

            if (neighborCount > 0)
            {
                Vector2 avgPush = (totalPushForce / neighborCount) * separationStrength;
                return new Vector3(avgPush.x, avgPush.y, 0f);
            }

            return Vector3.zero;
        }

        public void Stop()
        {
            isMoving = false;
            currentPath = null;
            currentWaypointIndex = 0;

            if (unitAnimation != null)
            {
                unitAnimation.SetMoving(false);
            }
        }

        public void StopMovement()
        {
            Stop();
        }

        public void OnSpawnFromPool()
        {
            enabled = true;
            Stop();

            if (spriteRenderer != null)
            {
                spriteRenderer.flipX = false;
            }
        }

        public void OnReturnToPool()
        {
            Stop();
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, separationRadius);

            if (currentPath != null && currentPath.Count > 0)
            {
                Gizmos.color = Color.green;
                for (int i = currentWaypointIndex; i < currentPath.Count - 1; i++)
                {
                    Gizmos.DrawLine(currentPath[i], currentPath[i + 1]);
                }
            }
        }
    }
}