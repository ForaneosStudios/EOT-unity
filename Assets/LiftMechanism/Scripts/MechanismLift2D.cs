using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public sealed class MechanismLift2D : MonoBehaviour
{
    [Header("Platform and stops")]
    [SerializeField] private Collider2D deckCollider;
    [SerializeField] private Transform bottomPoint;
    [SerializeField] private Transform topPoint;
    [SerializeField, Min(0.1f)] private float moveSpeed = 2f;
    [SerializeField] private bool startAtTop;
    [SerializeField] private bool startsUnlocked;

    [Header("Passenger")]
    [SerializeField] private Rigidbody2D player;
    [SerializeField] private Collider2D playerCollider;
    [SerializeField] private LiftControlLock2D controlLock;
    [SerializeField, Min(0.02f)] private float feetTolerance = 0.22f;
    [SerializeField, Min(0f)] private float horizontalInset = 0.08f;
    [SerializeField, Min(0f)] private float maxBoardingVerticalSpeed = 0.6f;

    private Rigidbody2D body;
    private Vector2 passengerOffset;
    private Vector2 goal;
    private bool withPassenger;
    private bool arriving;
    private bool goalIsTop;
    private bool ready;
    private Vector2 waitingPosition;
    private readonly RaycastHit2D[] obstructionHits = new RaycastHit2D[32];
    public bool IsMoving { get; private set; }
    public bool IsUnlocked { get; private set; }
    public bool AtTop { get; private set; }

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Kinematic;
        body.gravityScale = 0f;
        body.constraints = RigidbodyConstraints2D.FreezeRotation;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        IsUnlocked = startsUnlocked;
        if (deckCollider == null || bottomPoint == null || topPoint == null ||
            player == null || playerCollider == null || controlLock == null)
        {
            Debug.LogError("MechanismLift2D: complete all references in Inspector.", this);
            return;
        }
        if (deckCollider.isTrigger || deckCollider.attachedRigidbody != body ||
            playerCollider.attachedRigidbody != player)
        {
            Debug.LogError("MechanismLift2D: Deck must be solid and belong to the lift Rigidbody2D; Player Collider must belong to Player.", this);
            return;
        }
        if (bottomPoint.IsChildOf(transform) || topPoint.IsChildOf(transform) ||
            Mathf.Abs(bottomPoint.position.x - topPoint.position.x) > 0.02f ||
            topPoint.position.y <= bottomPoint.position.y)
        {
            Debug.LogError("MechanismLift2D: stops must be outside the moving platform, share X, and Top must be above Bottom.", this);
            return;
        }
        AtTop = startAtTop;
        body.position = AtTop ? (Vector2)topPoint.position : (Vector2)bottomPoint.position;
        ready = true;
    }

    public void Unlock() { IsUnlocked = true; }

    public bool IsPlayerOnDeck()
    {
        if (!ready || IsMoving || playerCollider == null || !playerCollider.enabled ||
            !deckCollider.enabled || Mathf.Abs(player.linearVelocity.y) > maxBoardingVerticalSpeed)
            return false;
        Bounds deck = deckCollider.bounds;
        Bounds passenger = playerCollider.bounds;
        float gap = passenger.min.y - deck.max.y;
        return passenger.center.x >= deck.min.x + horizontalInset &&
               passenger.center.x <= deck.max.x - horizontalInset &&
               gap >= -feetTolerance && gap <= feetTolerance;
    }

    public bool TryRide()
    {
        if (!ready || !IsUnlocked || IsMoving || !IsPlayerOnDeck()) return false;
        if (!controlLock.TryAcquire(this)) return false;
        passengerOffset = player.position - body.position;
        BeginMove(!AtTop, true);
        return true;
    }

    // Calls the empty platform to a landing; never moves it away from a passenger.
    public bool TryCall(bool toTop)
    {
        if (!ready || !IsUnlocked || IsMoving || AtTop == toTop ||
            controlLock.IsHeld || IsPlayerOnDeck()) return false;
        if (!controlLock.TryAcquire(this)) return false;
        waitingPosition = player.position;
        BeginMove(toTop, false);
        return true;
    }

    private void BeginMove(bool toTop, bool carryPlayer)
    {
        goalIsTop = toTop;
        goal = new Vector2(body.position.x, toTop ? topPoint.position.y : bottomPoint.position.y);
        withPassenger = carryPlayer;
        arriving = false;
        IsMoving = true;
    }

    private void FixedUpdate()
    {
        if (!IsMoving) return;
        if (player == null || controlLock == null || !controlLock.IsHeld)
        {
            StopTravel();
            return;
        }
        // Finish one physics tick AFTER scheduling the last movement.
        if (arriving)
        {
            AtTop = goalIsTop;
            StopTravel();
            return;
        }
        Vector2 next = Vector2.MoveTowards(body.position, goal, moveSpeed * Time.fixedDeltaTime);
        // Stop an empty descending platform before it crosses the waiting player.
        Vector2 delta = next - body.position;
        if (!withPassenger && delta.y < 0f)
        {
            ContactFilter2D filter = new ContactFilter2D();
            filter.useTriggers = false;
            int hits = deckCollider.Cast(Vector2.down, filter, obstructionHits, -delta.y + .05f);
            for (int i = 0; i < hits; i++)
            {
                var hit = obstructionHits[i].collider;
                if (hit != null && hit.attachedRigidbody == player)
                { StopTravel(); return; }
            }
            if (playerCollider.bounds.Intersects(deckCollider.bounds) &&
                playerCollider.bounds.center.y < deckCollider.bounds.center.y)
            { StopTravel(); return; }
        }
        body.MovePosition(next);
        if (withPassenger) player.MovePosition(next + passengerOffset);
        else player.MovePosition(waitingPosition);
        arriving = (next - goal).sqrMagnitude < 0.000001f;
    }

    private void StopTravel()
    {
        if (controlLock != null) controlLock.Release(this);
        withPassenger = false;
        arriving = false;
        IsMoving = false;
    }

    private void OnDisable() { StopTravel(); }

    private void OnDrawGizmosSelected()
    {
        if (bottomPoint == null || topPoint == null) return;
        Gizmos.color = new Color(0.9f, 0.6f, 0.15f);
        Gizmos.DrawLine(bottomPoint.position, topPoint.position);
        Gizmos.DrawWireSphere(bottomPoint.position, 0.18f);
        Gizmos.DrawWireSphere(topPoint.position, 0.18f);
    }
}
