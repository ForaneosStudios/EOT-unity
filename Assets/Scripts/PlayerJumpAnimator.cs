
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Collider2D))]
public class PlayerJumpAnimator : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] private Animator animator;

    [Header("Deteccion del suelo")]
    [SerializeField] private LayerMask groundLayer;

    [Header("Animacion")]
    [SerializeField] private float minimumRiseSpeed = 0.2f;

    private Rigidbody2D rb;
    private Collider2D bodyCollider;

    private bool isJumping;

    private static readonly int IsJumpingID =
        Animator.StringToHash("IsJumping");

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();

        bodyCollider = GetComponent<Collider2D>();

        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>();
        }

        if (animator == null)
        {
            Debug.LogError(
                "No se encontro el Animator del personaje."
            );

            enabled = false;
            return;
        }
    }

    private void OnEnable()
    {
        // Evitar que el salto comience activado.
        isJumping = false;
    }

    private void Start()
    {
        // Iniciar siempre sin la animacion de salto.
        animator.SetBool(IsJumpingID, false);
    }

    private void Update()
    {
        // Detectar contacto con el suelo.
        bool isGrounded =
            bodyCollider.IsTouchingLayers(groundLayer);

        // Obtener la velocidad vertical del personaje.
        float verticalSpeed = rb.linearVelocity.y;

        if (!isJumping)
        {
            // Activar el salto solamente cuando
            // el personaje realmente esta subiendo
            // y ya se separo del suelo.

            if (!isGrounded &&
                verticalSpeed > minimumRiseSpeed)
            {
                isJumping = true;
            }
        }
        else
        {
            // Desactivar el salto al aterrizar.
            if (isGrounded && verticalSpeed <= 0.05f)
            {
                isJumping = false;
            }
        }

        // Actualizar el Animator.
        animator.SetBool(
            IsJumpingID,
            isJumping
        );
    }

    private void OnDisable()
    {
        // Reiniciar la animacion si el script
        // se desactiva.

        isJumping = false;

        if (animator != null)
        {
            animator.SetBool(
                IsJumpingID,
                false
            );
        }
    }
}
