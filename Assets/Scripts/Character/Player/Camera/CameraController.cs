using System.Collections.Generic;
using UnityEngine;
using Unity.Cinemachine;

[DefaultExecutionOrder(-50)]
[RequireComponent(typeof(CinemachineCamera))]
public class CameraController : MonoBehaviour
{
    public enum CameraState { Default, Fighting }

    [Header("1. Debug & Gizmos")]
    [SerializeField] private CameraState currentState = CameraState.Default;
    [SerializeField] private bool alwaysDrawGizmos = true;
    [SerializeField] private bool drawDeadzoneGizmos = true;
    [SerializeField] private bool drawCombatGizmos = true;

    [Header("2. References (Auto-Found if Empty)")]
    [SerializeField] private Player player;
    [SerializeField] private PlayerInputHandler inputHandler;
    [SerializeField] private Rigidbody2D playerRb;

    [Header("3. Base Framing & Zoom")]
    [Range(0.6f, 1.2f)][SerializeField] private float absorbZoomMultiplier = 0.78f;
    [SerializeField] private Vector2 baseFramingOffset = new Vector2(0f, 1.15f);
    [Range(2f, 30f)][SerializeField] private float defaultCameraDistance = 10f;
    [Range(1f, 2f)][SerializeField] private float combatZoomMultiplier = 1.28f;
    [Range(0.05f, 3f)][SerializeField] private float zoomOutTime = 0.45f;
    [Range(0.1f, 4f)][SerializeField] private float zoomInTime = 1.4f;

    [Header("4. Vertical Deadzone & Anti-Bounce Landing")]
    [Tooltip("Height above anchor the player can jump before the camera glides upward.")]
    [Range(0.5f, 7f)][SerializeField] private float verticalDeadzoneUp = 3.8f;
    [Tooltip("Depth below anchor the player can drop before the camera glides downward.")]
    [Range(0.2f, 5f)][SerializeField] private float verticalDeadzoneDown = 1.2f;
    [Tooltip("Smooth time when gliding upward during high climbs / double jumps.")]
    [Range(0.05f, 0.8f)][SerializeField] private float airAscendSmoothTime = 0.22f;
    [Tooltip("Smooth time when settling onto ground after landing.")]
    [Range(0.05f, 1f)][SerializeField] private float platformSnapSmoothTime = 0.28f;
    [SerializeField] private float fallVelocityThreshold = -11f;
    [Range(0f, 0.5f)][SerializeField] private float fallLookAheadDelay = 0.12f;
    [Range(-5f, 0f)][SerializeField] private float fallLookAheadY = -1.8f;
    [Range(0.02f, 0.5f)][SerializeField] private float fallCatchUpSmoothTime = 0.11f;
    [Range(0.05f, 0.6f)][SerializeField] private float fallRecoverySmoothTime = 0.26f;

    [Header("5. Pro Horizontal Framing & Look-Ahead")]
    [Tooltip("Absorbs micro-steps without nudging the camera.")]
    [Range(0f, 2f)][SerializeField] private float horizontalDeadzone = 0.35f;
    [Tooltip("Subtle forward camera lead distance so turning feels grounded, not dizzying.")]
    [Range(0f, 4f)][SerializeField] private float lookAheadDistanceX = 1.35f;
    [Tooltip("Fraction of look-ahead retained when stopping so the ground doesn't slide backward.")]
    [Range(0f, 1f)][SerializeField] private float idleLookAheadRatio = 0.85f;
    [Tooltip("Expected horizontal run speed used to scale velocity look-ahead.")]
    [SerializeField] private float referenceRunSpeed = 8f;
    [Tooltip("Smooth time for look-ahead transitions while running or turning.")]
    [Range(0.1f, 1.5f)][SerializeField] private float lookAheadMoveSmoothTime = 0.42f;
    [Tooltip("Smooth time for look-ahead easing when stopping.")]
    [Range(0.1f, 1.5f)][SerializeField] private float lookAheadStopSmoothTime = 0.45f;
    [Tooltip("Delay before committing look-ahead on quick directional taps.")]
    [Range(0f, 0.5f)][SerializeField] private float turnCommitDelay = 0.14f;

    [Header("6. Vertical Peek (Look Up / Down)")]
    [SerializeField] private bool enableVerticalPeek = true;
    [Range(0f, 5f)][SerializeField] private float peekDistanceUp = 2.5f;
    [Range(0f, 5f)][SerializeField] private float peekDistanceDown = 3f;
    [Range(0.1f, 1.5f)][SerializeField] private float peekHoldDelay = 0.35f;
    [Range(0.05f, 1f)][SerializeField] private float peekSmoothTime = 0.25f;

    [Header("7. Combat Framing & Weighted Midpoint")]
    [SerializeField] private bool enableCombatMidpoint = true;
    [SerializeField] private LayerMask enemyLayer;
    [Range(2f, 25f)][SerializeField] private float combatDetectionRadius = 9f;
    [Range(0f, 0.5f)][SerializeField] private float enemyWeight = 0.15f;
    [SerializeField] private Vector2 maxCombatOffset = new Vector2(1.6f, 0.8f);
    [Range(0.1f, 2f)][SerializeField] private float combatOffsetSmoothTime = 0.65f;
    [Range(0f, 5f)][SerializeField] private float combatExitDelay = 1.5f;

    private CinemachineCamera cinemachineCamera;
    private CinemachinePositionComposer positionComposer;
    private Transform followProxy;

    private ContactFilter2D enemyFilter;
    private readonly List<Collider2D> enemyHits = new List<Collider2D>(16);

    private float anchorX;
    private float anchorY;
    private float anchorYVelocity;
    private float lastGroundedY;
    private float fallTriggerTimer;

    private float currentLookAheadX;
    private float lookAheadXVelocity;
    private float currentPeekY;
    private float peekYVelocity;
    private float peekHoldTimer;
    private float currentFallOffsetY;
    private float fallOffsetVelocity;

    private int committedDirectionX = 1;
    private int pendingDirectionX = 1;
    private float turnTimer;

    private Vector2 currentCombatOffset;
    private Vector2 combatOffsetVelocity;
    private float lastCombatTime;
    private Transform closestEnemy;

    private float zoomVelocity;
    private bool isAbsorbZoomActive;

    private void Awake()
    {
        cinemachineCamera = GetComponent<CinemachineCamera>();
        positionComposer = GetComponent<CinemachinePositionComposer>();

        enemyFilter = new ContactFilter2D();
        enemyFilter.SetLayerMask(enemyLayer);
        enemyFilter.useLayerMask = true;
        enemyFilter.useTriggers = true;
    }

    private void Start()
    {
        ResolvePlayerReferences();

        if (positionComposer != null)
        {
            positionComposer.CameraDistance = defaultCameraDistance;
            positionComposer.Damping = Vector3.zero;
            positionComposer.TargetOffset = Vector3.zero;
        }

        CreateFollowProxy();
        SnapToPlayerImmediate();
    }

    private void OnDestroy()
    {
        isAbsorbZoomActive = false;
        if (followProxy != null)
        {
            Destroy(followProxy.gameObject);
        }
    }

    private void LateUpdate()
    {
        if (player == null || cinemachineCamera == null || followProxy == null) return;

        UpdateCombatState();
        UpdateCameraZoom();
        UpdateHorizontalAnchorAndLookAhead();
        UpdateVerticalAnchor();
        UpdateVerticalPeek();
        UpdateCombatOffset();
        UpdateFollowProxyPosition();
    }

    public void SnapToPlayerImmediate()
    {
        if (player == null) return;

        Vector3 pPos = player.transform.position;
        anchorX = pPos.x;
        anchorY = pPos.y;
        lastGroundedY = pPos.y;
        fallTriggerTimer = 0f;

        committedDirectionX = player.FacingDirection != 0 ? player.FacingDirection : 1;
        pendingDirectionX = committedDirectionX;
        currentLookAheadX = committedDirectionX * lookAheadDistanceX * idleLookAheadRatio;
        currentPeekY = 0f;
        currentFallOffsetY = 0f;
        currentCombatOffset = Vector2.zero;

        anchorYVelocity = 0f;
        lookAheadXVelocity = 0f;
        peekYVelocity = 0f;
        fallOffsetVelocity = 0f;
        combatOffsetVelocity = Vector2.zero;

        if (followProxy != null)
        {
            followProxy.position = new Vector3(
                anchorX + baseFramingOffset.x + currentLookAheadX,
                anchorY + baseFramingOffset.y,
                pPos.z
            );
        }
    }

    private void ResolvePlayerReferences()
    {
        if (player == null) player = FindAnyObjectByType<Player>();
        if (player == null) return;

        if (inputHandler == null)
            inputHandler = player.InputHandler != null ? player.InputHandler : player.GetComponent<PlayerInputHandler>();

        if (playerRb == null)
            playerRb = player.RB != null ? player.RB : player.GetComponent<Rigidbody2D>();

        if (playerRb != null && playerRb.interpolation == RigidbodyInterpolation2D.None)
        {
            playerRb.interpolation = RigidbodyInterpolation2D.Interpolate;
        }
    }

    private void CreateFollowProxy()
    {
        GameObject proxyObj = new GameObject("CameraFollowProxy");
        followProxy = proxyObj.transform;
        if (cinemachineCamera != null)
        {
            cinemachineCamera.Follow = followProxy;
        }
    }

    private void UpdateCombatState()
    {
        enemyFilter.SetLayerMask(enemyLayer);
        int hitCount = Physics2D.OverlapCircle(player.transform.position, combatDetectionRadius, enemyFilter, enemyHits);

        if (hitCount > 0)
        {
            currentState = CameraState.Fighting;
            lastCombatTime = Time.time;

            Vector3 pPos = player.transform.position;
            float minDistSqr = float.MaxValue;
            Transform nearest = null;
            bool currentStillInRange = false;
            float currentDistSqr = float.MaxValue;

            for (int i = 0; i < hitCount; i++)
            {
                Collider2D hit = enemyHits[i];
                if (hit == null) continue;

                float distSqr = (hit.transform.position - pPos).sqrMagnitude;
                if (hit.transform == closestEnemy)
                {
                    currentStillInRange = true;
                    currentDistSqr = distSqr;
                }

                if (distSqr < minDistSqr)
                {
                    minDistSqr = distSqr;
                    nearest = hit.transform;
                }
            }

            if (currentStillInRange && nearest != closestEnemy)
            {
                if (minDistSqr < currentDistSqr * 0.6f)
                {
                    closestEnemy = nearest;
                }
            }
            else
            {
                closestEnemy = nearest;
            }
        }
        else
        {
            closestEnemy = null;
            if (currentState == CameraState.Fighting && Time.time >= lastCombatTime + combatExitDelay)
            {
                currentState = CameraState.Default;
            }
        }
    }

    private void UpdateCameraZoom()
    {
        if (positionComposer == null) return;

        float baseDist = (currentState == CameraState.Fighting)
            ? defaultCameraDistance * combatZoomMultiplier
            : defaultCameraDistance;

        float targetDistance = isAbsorbZoomActive
            ? baseDist * absorbZoomMultiplier
            : baseDist;

        float smoothTime = isAbsorbZoomActive
            ? 0.16f
            : ((currentState == CameraState.Fighting) ? zoomOutTime : zoomInTime);

        positionComposer.CameraDistance = Mathf.SmoothDamp(
            positionComposer.CameraDistance,
            targetDistance,
            ref zoomVelocity,
            smoothTime
        );
    }

    private void UpdateHorizontalAnchorAndLookAhead()
    {
        float playerX = player.transform.position.x;
        float halfDeadzoneX = horizontalDeadzone * 0.5f;

        if (playerX > anchorX + halfDeadzoneX)
        {
            anchorX = playerX - halfDeadzoneX;
        }
        else if (playerX < anchorX - halfDeadzoneX)
        {
            anchorX = playerX + halfDeadzoneX;
        }

        float vx = playerRb != null ? playerRb.linearVelocity.x : 0f;
        bool isMoving = Mathf.Abs(vx) > 0.25f;
        int desiredDir = committedDirectionX;

        if (isMoving)
        {
            desiredDir = vx > 0f ? 1 : -1;
        }
        else if (player.FacingDirection != 0)
        {
            desiredDir = player.FacingDirection;
        }

        if (desiredDir != committedDirectionX)
        {
            if (desiredDir != pendingDirectionX)
            {
                pendingDirectionX = desiredDir;
                turnTimer = 0f;
            }

            turnTimer += Time.deltaTime;
            if (turnTimer >= turnCommitDelay)
            {
                committedDirectionX = pendingDirectionX;
            }
        }
        else
        {
            pendingDirectionX = committedDirectionX;
            turnTimer = 0f;
        }

        float speedRatio = referenceRunSpeed > 0.01f
            ? Mathf.Clamp01(Mathf.Abs(vx) / referenceRunSpeed)
            : 1f;

        float leadFactor = Mathf.Lerp(idleLookAheadRatio, 1f, speedRatio);
        float targetLookAheadX = committedDirectionX * lookAheadDistanceX * leadFactor;

        if (currentState == CameraState.Fighting && enableCombatMidpoint)
        {
            targetLookAheadX *= 0.4f;
        }

        float activeSmoothTime = isMoving ? lookAheadMoveSmoothTime : lookAheadStopSmoothTime;

        currentLookAheadX = Mathf.SmoothDamp(
            currentLookAheadX,
            targetLookAheadX,
            ref lookAheadXVelocity,
            activeSmoothTime
        );
    }

    private void UpdateVerticalAnchor()
    {
        float playerY = player.transform.position.y;
        bool isGrounded = player.CheckIfGrounded();

        if (isGrounded)
        {
            lastGroundedY = playerY;
            anchorY = Mathf.SmoothDamp(anchorY, playerY, ref anchorYVelocity, platformSnapSmoothTime);
            return;
        }

        float upperBound = anchorY + verticalDeadzoneUp;
        float lowerBound = anchorY - verticalDeadzoneDown;

        if (playerY > upperBound)
        {
            float targetY = playerY - verticalDeadzoneUp;
            anchorY = Mathf.SmoothDamp(anchorY, targetY, ref anchorYVelocity, airAscendSmoothTime);
        }
        else if (playerY < lowerBound)
        {
            float targetY = playerY + verticalDeadzoneDown;
            anchorY = Mathf.SmoothDamp(anchorY, targetY, ref anchorYVelocity, fallCatchUpSmoothTime);
        }
        else
        {
            anchorYVelocity = 0f;
        }
    }

    private void UpdateVerticalPeek()
    {
        float targetPeekY = 0f;

        if (enableVerticalPeek && currentState == CameraState.Default && inputHandler != null && player.CheckIfGrounded())
        {
            Vector2 move = inputHandler.RawMovementInput;
            bool isStandingStill = Mathf.Abs(move.x) < 0.1f;

            if (isStandingStill && Mathf.Abs(move.y) > 0.5f)
            {
                peekHoldTimer += Time.deltaTime;
                if (peekHoldTimer >= peekHoldDelay)
                {
                    targetPeekY = move.y > 0f ? peekDistanceUp : -peekDistanceDown;
                }
            }
            else
            {
                peekHoldTimer = 0f;
            }
        }
        else
        {
            peekHoldTimer = 0f;
        }

        currentPeekY = Mathf.SmoothDamp(currentPeekY, targetPeekY, ref peekYVelocity, peekSmoothTime);
    }

    private void UpdateCombatOffset()
    {
        Vector2 targetOffset = Vector2.zero;

        if (enableCombatMidpoint && currentState == CameraState.Fighting && closestEnemy != null)
        {
            Vector3 toEnemy = closestEnemy.position - player.transform.position;
            targetOffset.x = Mathf.Clamp(toEnemy.x * enemyWeight, -maxCombatOffset.x, maxCombatOffset.x);
            targetOffset.y = Mathf.Clamp(toEnemy.y * enemyWeight, -maxCombatOffset.y, maxCombatOffset.y);
        }

        currentCombatOffset = Vector2.SmoothDamp(currentCombatOffset, targetOffset, ref combatOffsetVelocity, combatOffsetSmoothTime);
    }

    private void UpdateFollowProxyPosition()
    {
        Vector3 pPos = player.transform.position;
        float vy = playerRb != null ? playerRb.linearVelocity.y : 0f;
        bool isGrounded = player.CheckIfGrounded();
        bool isBelowLastGround = pPos.y < (lastGroundedY - 0.6f);

        if (!isGrounded && vy < fallVelocityThreshold && isBelowLastGround)
        {
            fallTriggerTimer += Time.deltaTime;
        }
        else
        {
            fallTriggerTimer = 0f;
        }

        bool shouldLookDown = fallTriggerTimer >= fallLookAheadDelay;
        float targetFallOffset = shouldLookDown ? fallLookAheadY : 0f;
        float fallSmooth = shouldLookDown ? fallCatchUpSmoothTime : fallRecoverySmoothTime;

        currentFallOffsetY = Mathf.SmoothDamp(
            currentFallOffsetY,
            targetFallOffset,
            ref fallOffsetVelocity,
            fallSmooth
        );

        float targetX = anchorX + baseFramingOffset.x + currentLookAheadX + currentCombatOffset.x;
        float targetY = anchorY + baseFramingOffset.y + currentPeekY + currentFallOffsetY + currentCombatOffset.y;

        followProxy.position = new Vector3(targetX, targetY, pPos.z);
    }

    public void SetAbsorbZoom(bool active)
    {
        isAbsorbZoomActive = active;
    }

    private void OnDrawGizmos()
    {
        if (alwaysDrawGizmos) DrawCameraGizmos();
    }

    private void OnDrawGizmosSelected()
    {
        if (!alwaysDrawGizmos) DrawCameraGizmos();
    }

    private void DrawCameraGizmos()
    {
        Transform centerTransform = player != null ? player.transform : transform;
        Vector3 pPos = centerTransform.position;
        float refX = Application.isPlaying ? anchorX : pPos.x;
        float refY = Application.isPlaying ? anchorY : pPos.y;

        if (drawDeadzoneGizmos)
        {
            float boxWidth = Mathf.Max(0.2f, horizontalDeadzone);
            float boxHeight = verticalDeadzoneUp + verticalDeadzoneDown;
            Vector3 boxCenter = new Vector3(refX, refY + (verticalDeadzoneUp - verticalDeadzoneDown) * 0.5f, pPos.z);

            Gizmos.color = new Color(0f, 0.9f, 1f, 0.85f);
            Gizmos.DrawWireCube(boxCenter, new Vector3(boxWidth, boxHeight, 0f));

            Gizmos.color = Color.green;
            Gizmos.DrawLine(new Vector3(refX - boxWidth * 0.5f, refY, pPos.z), new Vector3(refX + boxWidth * 0.5f, refY, pPos.z));

            if (Application.isPlaying && followProxy != null)
            {
                Gizmos.color = Color.magenta;
                Gizmos.DrawWireSphere(followProxy.position, 0.25f);
                Gizmos.DrawLine(pPos, followProxy.position);
            }
        }

        if (drawCombatGizmos)
        {
            Gizmos.color = currentState == CameraState.Fighting ? new Color(1f, 0.4f, 0f, 0.7f) : new Color(1f, 0.92f, 0.016f, 0.45f);
            Gizmos.DrawWireSphere(pPos, combatDetectionRadius);

            if (Application.isPlaying && closestEnemy != null)
            {
                Gizmos.color = Color.red;
                Gizmos.DrawLine(pPos, closestEnemy.position);
                Gizmos.DrawWireSphere(closestEnemy.position, 0.35f);
            }
        }
    }
}