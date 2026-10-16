using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public class Knockable : MonoBehaviour
{
    [SerializeField] private float stunDuration = 0.2f;

    // While stunned, movement scripts must not overwrite the velocity
    public bool IsStunned => stunTimer > 0f;

    private Rigidbody2D rb;
    private float stunTimer;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
    }

    private void FixedUpdate()
    {
        if (stunTimer > 0f)
        {
            stunTimer -= Time.fixedDeltaTime;
        }
    }

    public void Knockback(float directionX, float horizontalForce, float verticalForce)
    {
        float direction = directionX >= 0f ? 1f : -1f;
        rb.linearVelocity = new Vector2(direction * horizontalForce, verticalForce);
        stunTimer = stunDuration;
    }
}