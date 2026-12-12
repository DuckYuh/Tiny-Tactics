using UnityEngine;
using TinyTactics.Economy;
using TinyTactics.Buildings;
using TinyTactics.Combat;
using TinyTactics.Core;
using TinyTactics.Factions;
using System;
using TinyTactics.Animation;

namespace TinyTactics.Units
{
    public enum WorkerState
    {
        Idle,
        MovingToResource,
        Harvesting,
        ReturningToCastle,
        Depositing,
        MovingToBuild,
        Building
    }

    [RequireComponent(typeof(UnitController))]
    public class WorkerFSM : MonoBehaviour, IPoolable
    {
        [Header("References")]
        private UnitController unitController;

        [Header("Worker Settings")]
        [Tooltip("Sức chứa tài nguyên tối đa trong túi")]
        [SerializeField] private int backpackCapacity = 10;

        [Tooltip("Khoảng cách từ chân nông dân tới mép ngoài của cây/mỏ/Lâu đài (nên để 0.45)")]
        [SerializeField] private float interactionRange = 0.45f;

        [Tooltip("Bán kính tìm kiếm tài nguyên mới nếu tài nguyên cũ cạn kiệt")]
        [SerializeField] private float scanRadius = 15f;

        [Header("Runtime Info - Read Only")]
        [SerializeField] private WorkerState currentState = WorkerState.Idle;
        [SerializeField] private ResourceType heldType;
        [SerializeField] private int heldAmount = 0;

        private ResourceDeposit targetResource;
        private CastleDepositArea targetCastle;
        private float gatherTimer = 0f;

        public static event Action<ResourceType, Vector3> OnAnyResourceHarvested;

        private UnitAnimationController unitAnimation;
        private FactionVisual factionVisual;
        private HealthSystem healthSystem;
        private UnitFaction unitFaction;

        public WorkerState CurrentState => currentState;
        public ResourceType CurrentResourceType => heldType;
        public ResourceDeposit TargetResource => targetResource;

        public Faction WorkerFaction
        {
            get
            {
                if (unitFaction != null)
                    return unitFaction.TeamFaction;

                if (healthSystem != null)
                    return healthSystem.TeamFaction;

                if (factionVisual != null &&
                    !string.IsNullOrWhiteSpace(factionVisual.FactionId))
                {
                    return FactionUtility.FromString(factionVisual.FactionId);
                }

                return Faction.Blue;
            }
        }

        private void Awake()
        {
            unitController = GetComponent<UnitController>();
            unitAnimation = GetComponent<UnitAnimationController>();
            factionVisual = GetComponent<FactionVisual>();
            healthSystem = GetComponent<HealthSystem>();
            unitFaction = GetComponent<UnitFaction>();
        }

        private void Update()
        {
            switch (currentState)
            {
                case WorkerState.Idle:
                    HandleIdleState();
                    break;
                case WorkerState.MovingToResource:
                    HandleMovingToResourceState();
                    break;
                case WorkerState.Harvesting:
                    HandleHarvestingState();
                    break;
                case WorkerState.ReturningToCastle:
                    HandleReturningToCastleState();
                    break;
                case WorkerState.Depositing:
                    HandleDepositingState();
                    break;
                case WorkerState.MovingToBuild:
                    break;
                case WorkerState.Building:
                    break;
            }
        }

        private int GetHarvestAnimationType(ResourceType type)
        {
            switch (type)
            {
                case ResourceType.Wood:
                    return 1;
                case ResourceType.Gold:
                    return 2;
                case ResourceType.Meat:
                    return 3;
                default:
                    return 0;
            }
        }

        public void AssignToResource(ResourceDeposit resource)
        {
            if (resource == null) return;

            if (heldAmount > 0 && heldType != resource.resourceType)
            {
                heldAmount = 0;
            }

            targetResource = resource;
            targetCastle = null;
            gatherTimer = 0f;
            heldType = targetResource.resourceType;

            if (currentState == WorkerState.MovingToResource)
            {
                unitController.MoveTo(GetApproachPoint(targetResource));
            }
            else
            {
                ChangeState(WorkerState.MovingToResource);
            }
        }

        public void CancelCurrentTask(bool stopMovement = false)
        {
            targetResource = null;
            targetCastle = null;
            gatherTimer = 0f;
            currentState = WorkerState.Idle;

            if (unitAnimation != null)
            {
                unitAnimation.StopHarvest();
            }

            if (stopMovement && unitController != null)
            {
                unitController.Stop();
            }
        }

        private void ChangeState(WorkerState newState)
        {
            if (currentState == newState)
                return;

            currentState = newState;

            if (newState != WorkerState.Harvesting &&
                unitAnimation != null)
            {
                unitAnimation.StopHarvest();
            }

            switch (currentState)
            {
                case WorkerState.MovingToResource:
                    if (targetResource != null)
                    {
                        unitController.MoveTo(GetApproachPoint(targetResource));
                    }
                    break;

                case WorkerState.ReturningToCastle:
                    FindNearestCastle();

                    if (targetCastle != null)
                    {
                        unitController.MoveTo(GetApproachPoint(targetCastle));
                    }
                    else
                    {
                        Debug.LogWarning("Không tìm thấy Castle! Pawn sẽ đứng yên.");
                        ChangeState(WorkerState.Idle);
                    }
                    break;

                case WorkerState.Idle:
                    unitController.Stop();
                    break;

                case WorkerState.Harvesting:
                    unitController.Stop();

                    if (targetResource != null)
                    {
                        unitController.FacePosition(targetResource.transform.position);
                    }

                    if (unitAnimation != null &&
                        targetResource != null)
                    {
                        int animationType = GetHarvestAnimationType(targetResource.resourceType);
                        unitAnimation.SetHarvestType(animationType);
                    }
                    break;

                case WorkerState.Depositing:
                    unitController.Stop();
                    if (targetCastle != null)
                    {
                        unitController.FacePosition(targetCastle.transform.position);
                    }
                    break;

                case WorkerState.MovingToBuild:
                case WorkerState.Building:
                    break;
            }
        }

        private void HandleIdleState()
        {
        }

        private void HandleMovingToResourceState()
        {
            if (targetResource == null)
            {
                FindAlternativeResource();
                return;
            }

            float distance = GetSurfaceDistance(targetResource);

            if (distance <= interactionRange)
            {
                gatherTimer = 0f;
                ChangeState(WorkerState.Harvesting);
            }
            else if (!unitController.IsMoving)
            {
                unitController.MoveTo(GetApproachPoint(targetResource));
            }
        }

        private void HandleHarvestingState()
        {
            if (targetResource == null)
            {
                if (heldAmount > 0)
                {
                    ChangeState(WorkerState.ReturningToCastle);
                }
                else
                {
                    FindAlternativeResource();
                }
                return;
            }

            unitController.FacePosition(targetResource.transform.position);

            float distance = GetSurfaceDistance(targetResource);
            if (distance > interactionRange + 0.15f)
            {
                ChangeState(WorkerState.MovingToResource);
                return;
            }

            gatherTimer += Time.deltaTime;
            if (gatherTimer >= targetResource.gatherTimePerCycle)
            {
                gatherTimer = 0f;

                int amountToRequest = Mathf.Min(targetResource.amountPerCycle, backpackCapacity - heldAmount);

                if (targetResource.Harvest(amountToRequest, out int harvested, transform.position))
                {
                    if (harvested > 0)
                    {
                        heldAmount += harvested;

                        OnAnyResourceHarvested?.Invoke(
                            heldType,
                            transform.position
                        );
                    }

                    if (heldAmount >= backpackCapacity)
                    {
                        ChangeState(WorkerState.ReturningToCastle);
                    }
                }
                else
                {
                    if (heldAmount > 0)
                        ChangeState(WorkerState.ReturningToCastle);
                    else
                        FindAlternativeResource();
                }
            }
        }

        private void HandleReturningToCastleState()
        {
            if (targetCastle == null)
            {
                FindNearestCastle();
                if (targetCastle == null)
                {
                    ChangeState(WorkerState.Idle);
                    return;
                }
                unitController.MoveTo(GetApproachPoint(targetCastle));
            }

            float distance = GetSurfaceDistance(targetCastle);
            if (distance <= interactionRange)
            {
                unitController.Stop();
                ChangeState(WorkerState.Depositing);
            }
        }

        private void HandleDepositingState()
        {
            if (ResourceManager.Instance != null && heldAmount > 0)
            {
                ResourceManager.Instance.AddResource(WorkerFaction, heldType, heldAmount);
                heldAmount = 0;
            }

            if (targetResource != null)
            {
                ChangeState(WorkerState.MovingToResource);
            }
            else
            {
                FindAlternativeResource();
            }
        }

        private float GetSurfaceDistance(Component target)
        {
            if (target == null) return float.MaxValue;

            Vector3 closestPoint = GetClosestSurfacePoint(target);
            return Vector2.Distance(transform.position, closestPoint);
        }

        private Vector3 GetClosestSurfacePoint(Component target)
        {
            Collider2D[] colliders = target.GetComponentsInChildren<Collider2D>(false);
            Vector3 bestPoint = target.transform.position;
            float bestDistSqr = float.MaxValue;
            bool foundSolid = false;

            for (int i = 0; i < colliders.Length; i++)
            {
                Collider2D col = colliders[i];
                if (col == null || !col.enabled || col.isTrigger) continue;

                Vector2 pt = col.ClosestPoint(transform.position);
                float dSqr = ((Vector2)transform.position - pt).sqrMagnitude;
                if (dSqr < bestDistSqr)
                {
                    bestDistSqr = dSqr;
                    bestPoint = pt;
                    foundSolid = true;
                }
            }

            if (foundSolid)
                return bestPoint;

            for (int i = 0; i < colliders.Length; i++)
            {
                Collider2D col = colliders[i];
                if (col == null || !col.enabled) continue;

                Vector2 pt = col.ClosestPoint(transform.position);
                float dSqr = ((Vector2)transform.position - pt).sqrMagnitude;
                if (dSqr < bestDistSqr)
                {
                    bestDistSqr = dSqr;
                    bestPoint = pt;
                }
            }

            return bestPoint;
        }

        /// <summary>
        /// Đứng cách mép ngoài của vật cản đúng 0.22f (vừa khít bán kính chân nhân vật) để vung rìu/cuốc chạm sát cây/mỏ.
        /// </summary>
        private Vector3 GetApproachPoint(Component target)
        {
            Vector3 surfacePoint = GetClosestSurfacePoint(target);
            Vector2 dirFromTarget = (Vector2)transform.position - (Vector2)surfacePoint;

            if (dirFromTarget.sqrMagnitude < 0.0001f)
            {
                dirFromTarget = Vector2.down;
            }
            else
            {
                dirFromTarget.Normalize();
            }

            float standOffset = Mathf.Min(0.22f, interactionRange * 0.5f);
            return surfacePoint + (Vector3)(dirFromTarget * standOffset);
        }

        private void FindNearestCastle()
        {
            CastleDepositArea[] castles = FindObjectsOfType<CastleDepositArea>();
            Faction selfFaction = WorkerFaction;
            float nearestDist = float.MaxValue;
            CastleDepositArea nearest = null;

            foreach (var c in castles)
            {
                if (c == null)
                    continue;

                CastleBuilding castleBuilding = c.GetComponent<CastleBuilding>();
                if (castleBuilding != null)
                {
                    if (castleBuilding.IsDestroyed || castleBuilding.TeamFaction != selfFaction)
                        continue;
                }

                float d = GetSurfaceDistance(c);
                if (d < nearestDist)
                {
                    nearestDist = d;
                    nearest = c;
                }
            }
            targetCastle = nearest;
        }

        private void FindAlternativeResource()
        {
            ResourceDeposit[] deposits = FindObjectsOfType<ResourceDeposit>();
            float nearestDist = float.MaxValue;
            ResourceDeposit nearest = null;

            foreach (var d in deposits)
            {
                if (d.resourceType == heldType && d.currentAmount > 0)
                {
                    float dist = GetSurfaceDistance(d);
                    if (dist <= scanRadius && dist < nearestDist)
                    {
                        nearestDist = dist;
                        nearest = d;
                    }
                }
            }

            if (nearest != null)
            {
                targetResource = nearest;
                ChangeState(WorkerState.MovingToResource);
            }
            else
            {
                ChangeState(WorkerState.Idle);
            }
        }

        public void OnSpawnFromPool()
        {
            enabled = true;
            currentState = WorkerState.Idle;
            heldAmount = 0;
            gatherTimer = 0f;
            targetResource = null;
            targetCastle = null;

            if (unitAnimation != null)
            {
                unitAnimation.StopHarvest();
            }
        }

        public void OnReturnToPool()
        {
            targetResource = null;
            targetCastle = null;
            heldAmount = 0;
            gatherTimer = 0f;
            currentState = WorkerState.Idle;

            if (unitAnimation != null)
            {
                unitAnimation.StopHarvest();
            }
        }
    }
}