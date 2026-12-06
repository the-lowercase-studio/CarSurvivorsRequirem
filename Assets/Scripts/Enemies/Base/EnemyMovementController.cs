using Assets.Scripts.Enemies.Constants;
using Assets.Scripts.Navigation.Constants;
using Assets.Scripts.Navigation.FlowFieldSystem;
using Assets.Scripts.Navigation.GridSystem;
using Assets.Scripts.LayerMasks;
using Assets.Scripts.Skills.PlayerSkills.Drone;
using Reflex.Attributes;
using UnityEngine;
using NavigationGrid = Assets.Scripts.Navigation.GridSystem.Grid;

namespace Assets.Scripts.Enemies.Base
{
    [RequireComponent(typeof(Enemy), typeof(FlowFieldMovementController))]
    public class EnemyMovementController : MonoBehaviour, IMovementController
    {
        [Inject] private readonly IGridManager _gridManager = null;

        private readonly Vector3 _obstacleCheckOffset = new(0, 0.5f, 0);

        private Enemy _enemy;
        private IFlowFieldMovementController _flowFieldMovementController;

        private float _lastGroundedY;
        private float _verticalVelocity;

        private bool _isMovingToPositionUnrelatedToGrid;
        private Vector3 _currentMovementPositionUnrelatedToGrid;
        private Vector3 _lastPos;
        private Vector3 _currentVelocity;

        private bool _isKnockbackActive;
        private bool _isPursuitSuppressed;
        private bool _isMovementStopped;
        private Vector3 _knockbackStartPos;
        private Vector3 _knockbackTargetPos;
        private float _knockbackDuration;
        private float _knockbackElapsed;
        private bool _needsKnockbackRecovery;
        private Vector3? _knockbackRecoveryTarget;

        private float _movementDelayAfterAttack = 0.2f;
        private float _currentMovementDelayAfterAttack;
        private float _movementSpeedMultiplier = 1f;
        private float _teleportAllowedUnfrozenTime;
        private IDroneAggroTarget _droneAggroTarget;

        public bool CanBeTeleported
        {
            get
            {
                return isActiveAndEnabled && !_isMovementStopped && !_isKnockbackActive && !_needsKnockbackRecovery
                    && _verticalVelocity <= 0f && IsOnGround() && (_enemy == null || (!_enemy.IsFrozen && !_enemy.IsMaterializing))
                    && GetCurrentUnfrozenTime() >= _teleportAllowedUnfrozenTime;
            }
        }

        private void Awake()
        {
            _enemy = GetComponent<Enemy>();
            _flowFieldMovementController = GetComponent<IFlowFieldMovementController>();
        }

        private void OnEnable()
        {
            _enemy.EnemyAnimator.OnAttackAnimationEnd += EnemyAnimator_OnAttackAnimationEnd;

            _lastGroundedY = transform.position.y;
            _verticalVelocity = 0f;
            _currentVelocity = Vector3.zero;

            _currentMovementDelayAfterAttack = 0;
            _movementSpeedMultiplier = 1f;
            _isKnockbackActive = false;
            _isPursuitSuppressed = false;
            _isMovementStopped = false;
            RefreshTeleportGracePeriod();
        }

        private void OnDisable()
        {
            _enemy.EnemyAnimator.OnAttackAnimationEnd -= EnemyAnimator_OnAttackAnimationEnd;

            _isKnockbackActive = false;
            ClearKnockbackRecovery();
            _isMovingToPositionUnrelatedToGrid = false;
            _verticalVelocity = 0f;
            _currentVelocity = Vector3.zero;
            _movementSpeedMultiplier = 1f;
            _isPursuitSuppressed = false;
            _isMovementStopped = false;
            _teleportAllowedUnfrozenTime = 0f;
            _droneAggroTarget = null;
        }

        private void FixedUpdate()
        {
            if (_enemy != null && (_enemy.IsFrozen || _enemy.IsMaterializing))
            {
                _currentVelocity = Vector3.zero;
                return;
            }

            MovementHandler();
        }

        private void OnDrawGizmos()
        {
            Vector3 origin = transform.position + (Vector3.up * EnemyMovementConstants.GROUND_CHECK_ORIGIN_Y);
            Vector3 endPos = origin + (Vector3.down * EnemyMovementConstants.GROUND_CHECK_DISTANCE);
            if (IsOnGround())
            {
                Debug.DrawLine(origin, endPos, Color.green);
            }
            else
            {
                Debug.DrawLine(origin, endPos, Color.red);
            }
        }

        public float GetCurrentMovementSpeed()
        {
            if (_isMovingToPositionUnrelatedToGrid)
            {
                float distance = Vector3.Distance(transform.position, _lastPos);
                if (distance < 0.001f)
                {
                    return 0f;
                }

                return distance / Time.fixedDeltaTime;
            }

            if (_currentVelocity.magnitude < FlowFieldConstants.MIN_MOVEMENT_SPEED_THRESHOLD)
            {
                return 0f;
            }

            return _currentVelocity.magnitude;
        }

        public void MoveToPositionInTimeIgnoringSpeed(Vector3 pos, float time)
        {
            if (_isMovementStopped || (_enemy != null && _enemy.IsMaterializing))
            {
                return;
            }

            _currentVelocity = Vector3.zero;

            Vector3 startPos = transform.position;
            Vector3 direction = pos - startPos;
            float distance = direction.magnitude;
            float adjustedTime = time;

            if (distance > 0.001f)
            {
                direction.Normalize();
                Vector3 origin = startPos + _obstacleCheckOffset;

                if (Physics.SphereCast(origin, EnemyMovementConstants.OBSTACLE_CHECK_RADIUS, direction, out RaycastHit hitInfo, distance, TerrainLayers.Impassable))
                {
                    float safeDistance = Mathf.Max(0f, hitInfo.distance - EnemyMovementConstants.OBSTACLE_SAFETY_BUFFER);
                    adjustedTime = time * (safeDistance / distance);
                    pos = startPos + (direction * safeDistance);
                }
            }

            _knockbackStartPos = startPos;
            _knockbackTargetPos = pos;
            _knockbackDuration = Mathf.Max(0.001f, adjustedTime);
            _knockbackElapsed = 0f;
            ClearKnockbackRecovery();
            _isKnockbackActive = true;
            _isMovingToPositionUnrelatedToGrid = true;
        }

        public void SetMovementSpeedMultiplier(float multiplier)
        {
            _movementSpeedMultiplier = Mathf.Max(0f, multiplier);
        }

        public void SetDroneTarget(IDroneAggroTarget target)
        {
            _droneAggroTarget = target;
        }

        public void ClearDroneTarget()
        {
            _droneAggroTarget = null;
        }

        public void ResetAfterRelocation()
        {
            _droneAggroTarget = null;
            _verticalVelocity = 0f;
            _currentVelocity = Vector3.zero;
            _movementSpeedMultiplier = 1f;
            _isKnockbackActive = false;
            ClearKnockbackRecovery();
            _isMovingToPositionUnrelatedToGrid = false;
            _knockbackStartPos = transform.position;
            _knockbackTargetPos = transform.position;
            _knockbackElapsed = 0f;
            _knockbackDuration = 0f;
            _currentMovementPositionUnrelatedToGrid = transform.position;
            _lastPos = transform.position;
            _lastGroundedY = transform.position.y;
            RefreshTeleportGracePeriod();
            _flowFieldMovementController.ResetAfterRelocation();
        }

        public void SetPursuitSuppressed(bool isSuppressed)
        {
            _isPursuitSuppressed = isSuppressed;
            _currentVelocity = Vector3.zero;
        }

        public void StopMovement()
        {
            _isMovementStopped = true;
            _isKnockbackActive = false;
            ClearKnockbackRecovery();
            _isMovingToPositionUnrelatedToGrid = false;
            _verticalVelocity = 0f;
            _currentVelocity = Vector3.zero;
        }

        public bool IsOnGround()
        {
            Vector3 origin = transform.position + (Vector3.up * EnemyMovementConstants.GROUND_CHECK_ORIGIN_Y);

            return Physics.Raycast(
                origin,
                Vector3.down,
                out _,
                EnemyMovementConstants.GROUND_CHECK_DISTANCE,
                TerrainLayers.Walkable, QueryTriggerInteraction.Ignore);
        }

        private bool HandleVerticalPositionAndGrounding()
        {
            Vector3 origin = transform.position + (Vector3.up * EnemyMovementConstants.GROUND_CHECK_ORIGIN_Y);

            bool isGrounded = Physics.Raycast(
                origin,
                Vector3.down,
                out RaycastHit hitInfo,
                EnemyMovementConstants.GROUND_CHECK_DISTANCE,
                TerrainLayers.Walkable, QueryTriggerInteraction.Ignore);

            if (isGrounded)
            {
                _verticalVelocity = 0f;
                _lastGroundedY = hitInfo.point.y;
                float targetY = hitInfo.point.y;
                float newY = Mathf.MoveTowards(transform.position.y, targetY, EnemyMovementConstants.GROUND_SNAP_LERP_SPEED * Time.fixedDeltaTime);

                Vector3 currentPosition = transform.position;
                currentPosition.y = newY;
                transform.position = currentPosition;

                return true;
            }

            _verticalVelocity += EnemyMovementConstants.FALL_GRAVITY * Time.fixedDeltaTime;
            transform.position += Vector3.down * (_verticalVelocity * Time.fixedDeltaTime);

            if (transform.position.y < EnemyMovementConstants.FALL_DEATH_Y_THRESHOLD)
            {
                _enemy.TakeFullHpDamage();
            }

            return false;
        }

        private void MovementHandler()
        {
            if (_isMovementStopped)
            {
                return;
            }

            bool isGrounded = HandleVerticalPositionAndGrounding();

            if (_isMovementStopped)
            {
                return;
            }

            if (!_isKnockbackActive && !isGrounded && transform.position.y < _lastGroundedY - EnemyMovementConstants.FALL_SUPPRESSION_Y_OFFSET)
            {
                return;
            }

            _lastPos = transform.position;

            if (_isKnockbackActive)
            {
                _knockbackElapsed += Time.fixedDeltaTime;
                float t = Mathf.Clamp01(_knockbackElapsed / _knockbackDuration);
                float easedT = Mathf.Sin(t * Mathf.PI * 0.5f);
                Vector3 knockbackPosition = Vector3.Lerp(_knockbackStartPos, _knockbackTargetPos, easedT);
                knockbackPosition.y = transform.position.y;
                transform.position = knockbackPosition;

                if (t >= 1f)
                {
                    _isKnockbackActive = false;
                    _isMovingToPositionUnrelatedToGrid = false;
                    _currentVelocity = Vector3.zero;
                    _needsKnockbackRecovery = true;
                }

                return;
            }

            bool canMoveOnGrid = !_enemy.EnemyAnimator.IsPlayingAttackAnimation
                && !_isPursuitSuppressed
                && _currentMovementDelayAfterAttack <= 0;

            if (canMoveOnGrid)
            {
                if (_needsKnockbackRecovery && HandleKnockbackRecovery(isGrounded))
                {
                    return;
                }

                if (_isMovingToPositionUnrelatedToGrid)
                {
                    Vector3? movement = MoveToPosition(_currentMovementPositionUnrelatedToGrid);
                    if (movement.HasValue)
                    {
                        RotateTowardsMovementDirection(movement.Value - _lastPos);
                    }
                }
                else
                {
                    Vector3 desiredDirection;
                    bool isChasingDrone = false;

                    if (_droneAggroTarget != null)
                    {
                        if (_droneAggroTarget.IsTargetable)
                        {
                            Vector3 toDrone = _droneAggroTarget.WorldPosition - transform.position;
                            toDrone.y = 0f;
                            desiredDirection = toDrone.sqrMagnitude > 0.0001f ? toDrone.normalized : Vector3.zero;
                            isChasingDrone = true;
                        }
                        else
                        {
                            _enemy.ClearDroneAggro(_droneAggroTarget);
                            desiredDirection = _flowFieldMovementController.CalculateDesiredMovementDirection();
                        }
                    }
                    else
                    {
                        desiredDirection = _flowFieldMovementController.CalculateDesiredMovementDirection();
                    }

                    float effectiveSpeed = _enemy.Config.MovementSpeed * _movementSpeedMultiplier;
                    Vector3 targetVelocity = desiredDirection * effectiveSpeed;

                    float effectiveAcceleration = _enemy.Config.Acceleration > 0f
                        ? _enemy.Config.Acceleration
                        : effectiveSpeed * EnemyMovementConstants.DEFAULT_ACCELERATION_SPEED_MULTIPLIER;

                    _currentVelocity = Vector3.MoveTowards(_currentVelocity, targetVelocity, effectiveAcceleration * Time.fixedDeltaTime);
                    Vector3 proposed = transform.position + _currentVelocity * Time.fixedDeltaTime;

                    if (isChasingDrone && _currentVelocity.sqrMagnitude > 0.0001f)
                    {
                        Vector3 stepDelta = proposed - transform.position;
                        float stepDist = stepDelta.magnitude;
                        if (stepDist > 0.0001f && Physics.SphereCast(
                            transform.position + _obstacleCheckOffset,
                            EnemyMovementConstants.OBSTACLE_CHECK_RADIUS,
                            stepDelta / stepDist,
                            out _,
                            stepDist + EnemyMovementConstants.OBSTACLE_SAFETY_BUFFER,
                            TerrainLayers.Impassable,
                            QueryTriggerInteraction.Ignore))
                        {
                            proposed = transform.position;
                            _currentVelocity = Vector3.zero;
                        }
                    }

                    if (isGrounded && GroundSupportQuery.IsWithinWorldBounds(_gridManager.WorldGrid, transform.position)
                        && GroundSupportQuery.IsWithinWorldBounds(_gridManager.WorldGrid, proposed)
                        && !_flowFieldMovementController.IsValidVoluntaryStep(transform.position, proposed))
                    {
                        Vector3 flowStep = transform.position + _flowFieldMovementController.GetFlowDirection()
                            * (effectiveSpeed * Time.fixedDeltaTime);
                        proposed = _flowFieldMovementController.IsValidVoluntaryStep(transform.position, flowStep)
                            ? flowStep : transform.position;
                        _currentVelocity = (proposed - transform.position) / Time.fixedDeltaTime;
                    }
                    transform.position = proposed;

                    if (_currentVelocity.sqrMagnitude > EnemyMovementConstants.MIN_VELOCITY_FOR_ROTATION_SQR)
                    {
                        RotateTowardsMovementDirection(_currentVelocity);
                    }
                }
            }
            else
            {
                _currentVelocity = Vector3.zero;

                if (_currentMovementDelayAfterAttack > 0)
                {
                    _currentMovementDelayAfterAttack -= Time.fixedDeltaTime;
                }
            }
        }

        private bool HandleKnockbackRecovery(bool isGrounded)
        {
            if (!isGrounded)
            {
                // While falling after knockback, do not steer back toward land.
                _knockbackRecoveryTarget = null;
                _currentVelocity = Vector3.zero;
                return true;
            }

            NavigationGrid grid = _gridManager.WorldGrid;
            Vector3 position = transform.position;
            if (!GroundSupportQuery.IsWithinWorldBounds(grid, position))
            {
                ClearKnockbackRecovery();
                return false;
            }

            Cell currentCell = WorldPosToCellConverter.GetCellFromGridByWorldPos(grid, position);
            if (currentCell.Cost < FlowFieldConstants.IMPASSABLE_COST)
            {
                ClearKnockbackRecovery();
                return false;
            }

            float speed = _enemy.Config.MovementSpeed * _movementSpeedMultiplier;
            if (speed <= 0f)
            {
                return true;
            }

            if (!_knockbackRecoveryTarget.HasValue
                || WorldPosToCellConverter.GetCellFromGridByWorldPos(grid, _knockbackRecoveryTarget.Value).Cost
                    >= FlowFieldConstants.IMPASSABLE_COST)
            {
                _knockbackRecoveryTarget = FindKnockbackRecoveryTarget(grid, currentCell, position);
            }

            if (!_knockbackRecoveryTarget.HasValue)
            {
                ClearKnockbackRecovery();
                _currentVelocity = Vector3.zero;
                return true;
            }

            Vector3 target = _knockbackRecoveryTarget.Value;
            target.y = position.y;
            Vector3 next = Vector3.MoveTowards(position, target, speed * Time.fixedDeltaTime);
            if (!HasClearSupportedRecoveryPath(position, next, grid.CellSize))
            {
                _knockbackRecoveryTarget = null;
                _currentVelocity = Vector3.zero;
                return true;
            }

            transform.position = next;
            _currentVelocity = (next - position) / Time.fixedDeltaTime;
            RotateTowardsMovementDirection(_currentVelocity);
            return true;
        }

        private Vector3? FindKnockbackRecoveryTarget(NavigationGrid grid, Cell currentCell, Vector3 position)
        {
            Vector3? target = null;
            float bestDistanceSquared = float.PositiveInfinity;
            foreach (GridDirection direction in GridDirection.CardinalDirections)
            {
                Vector2Int offset = direction.Vector;
                for (int distance = 1; distance <= EnemyMovementConstants.KNOCKBACK_RECOVERY_MAX_CELLS; distance++)
                {
                    Vector2Int index = currentCell.WorldGridPos + offset * distance;
                    if (index.x < 0 || index.x >= grid.Width || index.y < 0 || index.y >= grid.Height)
                    {
                        break;
                    }

                    Cell candidate = grid.Cells[index.x, index.y];
                    if (candidate.Cost >= FlowFieldConstants.IMPASSABLE_COST)
                    {
                        continue;
                    }

                    // Keep the lateral coordinate so this route crosses only the intended row or column.
                    Vector3 candidatePosition = position + Vector3.Scale(candidate.WorldPos - position,
                        new Vector3(Mathf.Abs(offset.x), 0f, Mathf.Abs(offset.y)));
                    float distanceSquared = (candidatePosition - position).sqrMagnitude;
                    if (distanceSquared < bestDistanceSquared && HasClearSupportedRecoveryPath(position, candidatePosition, grid.CellSize))
                    {
                        target = candidatePosition;
                        bestDistanceSquared = distanceSquared;
                    }
                    break;
                }
            }
            return target;
        }

        private bool HasClearSupportedRecoveryPath(Vector3 from, Vector3 to, float cellSize)
        {
            Vector3 delta = to - from;
            float distance = delta.magnitude;
            if (distance == 0f)
            {
                return true;
            }

            Vector3 origin = from + _obstacleCheckOffset;
            float radius = EnemyMovementConstants.OBSTACLE_CHECK_RADIUS;
            if (Physics.CheckSphere(origin, radius, TerrainLayers.Impassable, QueryTriggerInteraction.Ignore)
                || Physics.SphereCast(origin, radius, delta / distance, out _, distance,
                    TerrainLayers.Impassable, QueryTriggerInteraction.Ignore))
            {
                return false;
            }

            int samples = Mathf.CeilToInt(distance / Mathf.Min(radius, cellSize * 0.25f));
            Vector3 previousGround = from;
            for (int sample = 1; sample <= samples; sample++)
            {
                Vector3 point = Vector3.Lerp(from, to, (float)sample / samples);
                point.y = previousGround.y;
                if (!GroundSupportQuery.TryGetSupportedPosition(point, out Vector3 ground)
                    || Mathf.Abs(ground.y - previousGround.y) > EnemyMovementConstants.KNOCKBACK_RECOVERY_MAX_GROUND_HEIGHT_CHANGE)
                {
                    return false;
                }
                previousGround = ground;
            }
            return true;
        }

        private void ClearKnockbackRecovery()
        {
            _needsKnockbackRecovery = false;
            _knockbackRecoveryTarget = null;
        }

        private void EnemyAnimator_OnAttackAnimationEnd(object sender, System.EventArgs e)
        {
            _currentMovementDelayAfterAttack = _movementDelayAfterAttack;
        }

        private Vector3? MoveToPosition(Vector3 pos)
        {
            bool isOnPosition = Vector3.Distance(transform.position, pos) <= EnemyMovementConstants.MOVING_TO_POSITION_ACCURACY;

            if (_isMovingToPositionUnrelatedToGrid && !isOnPosition)
            {
                return Move(pos);
            }
            else if (isOnPosition)
            {
                _isMovingToPositionUnrelatedToGrid = false;
                return null;
            }
            else
            {
                _currentMovementPositionUnrelatedToGrid = pos;
                _isMovingToPositionUnrelatedToGrid = true;
                return Move(pos);
            }
        }

        private Vector3 Move(Vector3 pos)
        {
            float effectiveSpeed = _enemy.Config.MovementSpeed * _movementSpeedMultiplier;
            Vector3 movement = Vector3.Lerp(transform.position, pos, effectiveSpeed * Time.fixedDeltaTime);
            transform.position = movement;
            return movement;
        }

        private void RotateTowardsMovementDirection(Vector3 direction)
        {
            if (direction.sqrMagnitude > EnemyMovementConstants.MIN_VELOCITY_FOR_ROTATION_SQR)
            {
                Quaternion targetRotation = Quaternion.LookRotation(direction.normalized);
                transform.rotation = Quaternion.Slerp(
                    transform.rotation,
                    targetRotation,
                    _enemy.Config.RotationSpeed * Time.fixedDeltaTime
                );
            }
        }

        private void RefreshTeleportGracePeriod()
        {
            _teleportAllowedUnfrozenTime = GetCurrentUnfrozenTime() + EnemyMovementConstants.POST_RELOCATION_TELEPORT_GRACE_SECONDS;
        }

        private float GetCurrentUnfrozenTime()
        {
            return _enemy != null ? _enemy.UnfrozenTime : Time.time;
        }
    }
}
