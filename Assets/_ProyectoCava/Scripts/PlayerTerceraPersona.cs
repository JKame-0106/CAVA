using UnityEngine;

/// <summary>
/// Controlador en tercera persona fluido y realista para la Cava de Vinos (SIN SALTO).
/// - Usa gravedad pegada al suelo para subir y bajar escaleras sin flotar.
/// - Alimenta el Blend Tree 2D Freeform Directional (MoveX, MoveZ, Speed) del Animator
///   con suavizado (dampTime) para arrancar, frenar, desplazarse lateralmente y girar sin saltos bruscos.
/// - Permite bloquear limpiamente el movimiento durante animaciones interactivas (sentarse / recoger botella).
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerTerceraPersona : MonoBehaviour
{
    [Header("Velocidades (calibradas al paso Mixamo sin deslizamiento)")]
    [Tooltip("Velocidad al caminar en m/s.")]
    public float velocidadCaminar = 1.65f;

    [Tooltip("Velocidad al caminar rápido (Shift) en m/s.")]
    public float velocidadRapida = 2.35f;

    [Tooltip("Suavizado del giro del cuerpo alineado con la cámara.")]
    public float suavizadoGiro = 10f;

    [Header("Gravedad en suelo (sin mecánica de salto)")]
    public float gravedad = -20f;

    [Tooltip("Mantiene al jugador pegado a los escalones al bajar la escalera.")]
    public float fuerzaPegadoSuelo = -4.5f;

    [Header("Animación (Blend Tree 2D)")]
    [Tooltip("Animator del personaje hijo (si se deja vacío, se busca automáticamente).")]
    public Animator animator;

    [Tooltip("Tiempo de amortiguación (segundos) para suavizar MoveX, MoveZ y Speed.")]
    public float dampLocomocion = 0.14f;

    [Tooltip("Multiplicador de velocidad del Animator al mantener Shift.")]
    public float multiplicadorAnimRapida = 1.28f;

    [Header("Referencia de cámara")]
    [Tooltip("Arrastra aquí la Main Camera (si lo dejas vacío la busca sola).")]
    public Transform camara;

    private static readonly int HashMoveX = Animator.StringToHash("MoveX");
    private static readonly int HashMoveZ = Animator.StringToHash("MoveZ");
    private static readonly int HashSpeed = Animator.StringToHash("Speed");
    private static readonly int HashIsMoving = Animator.StringToHash("IsMoving");
    private static readonly int HashAnimSpeed = Animator.StringToHash("LocomotionSpeed");

    private CharacterController controller;
    private Vector3 velocidadVertical;
    private bool movimientoBloqueado;
    private Vector3 velocidadHorizontalActual;

    public bool MovimientoBloqueado => movimientoBloqueado;
    public CharacterController Controller => controller;

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>(true);
        }
    }

    void Start()
    {
        if (camara == null && Camera.main != null)
        {
            camara = Camera.main.transform;
        }
        if (animator != null)
        {
            animator.applyRootMotion = false;
        }
    }

    /// <summary>
    /// Activa o desactiva el control de locomoción durante interacciones (sentarse, recoger botella).
    /// </summary>
    public void EstablecerBloqueoMovimiento(bool bloqueado)
    {
        movimientoBloqueado = bloqueado;
        if (bloqueado)
        {
            velocidadHorizontalActual = Vector3.zero;
            velocidadVertical = Vector3.zero;
            if (animator != null)
            {
                animator.SetFloat(HashMoveX, 0f);
                animator.SetFloat(HashMoveZ, 0f);
                animator.SetFloat(HashSpeed, 0f);
                animator.SetBool(HashIsMoving, false);
                animator.SetFloat(HashAnimSpeed, 1f);
            }
        }
    }

    /// <summary>
    /// Permite consultar si el jugador está pulsando alguna dirección de movimiento (útil para levantarse de una silla).
    /// </summary>
    public bool HayEntradaMovimiento()
    {
        float h = Input.GetAxisRaw("Horizontal");
        float v = Input.GetAxisRaw("Vertical");
        return (h * h + v * v) > 0.12f;
    }

    void Update()
    {
        if (camara == null && Camera.main != null)
        {
            camara = Camera.main.transform;
        }

        if (movimientoBloqueado || CavaMenuController.EstaBloqueadoPorMenu || controller == null || !controller.enabled)
        {
            return;
        }

        // 1. Leer entrada de teclado (WASD / Flechas) y Stick Izquierdo (SIN SALTO, con deadzone limpia anti-drift)
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        float horizontal = Input.GetAxis("Horizontal");
        float vertical = Input.GetAxis("Vertical");
        Vector3 entrada = new Vector3(horizontal, 0f, vertical);
        float magnitud = Mathf.Clamp01(entrada.magnitude);

        if (magnitud < 0.16f)
        {
            entrada = Vector3.zero;
            magnitud = 0f;
        }
        else if (entrada.sqrMagnitude > 1f)
        {
            entrada.Normalize();
        }

        // 2. Caminar rápido con Shift / L3 (soporta mandos genéricos XInput y DirectInput)
        bool rapido =
            Input.GetKey(KeyCode.LeftShift) ||
            Input.GetKey(KeyCode.RightShift) ||
            Input.GetButton("Fire3") ||
            Input.GetKey(KeyCode.JoystickButton8) ||
            Input.GetKey(KeyCode.JoystickButton10);

        // Al caminar hacia atrás o lateralmente reducimos ligeramente la velocidad para mantener realismo sin deslizar pies
        float factorDireccion = 1f;
        if (entrada.z < -0.1f) factorDireccion = 0.82f;
        else if (Mathf.Abs(entrada.x) > 0.5f && Mathf.Abs(entrada.z) < 0.35f) factorDireccion = 0.88f;

        float velocidadObjetivo = (rapido ? velocidadRapida : velocidadCaminar) * factorDireccion;

        // 3. Dirección de movimiento alineada con la cámara para que el Blend Tree 2D use Forward/Backward/Strafe con fluidez
        Vector3 adelanteCam = Vector3.forward;
        Vector3 derechaCam = Vector3.right;
        if (camara != null)
        {
            adelanteCam = camara.forward;
            derechaCam = camara.right;
            adelanteCam.y = 0f;
            derechaCam.y = 0f;
            if (adelanteCam.sqrMagnitude > 0.0001f) adelanteCam.Normalize();
            if (derechaCam.sqrMagnitude > 0.0001f) derechaCam.Normalize();
        }

        Vector3 direccionMundo = adelanteCam * entrada.z + derechaCam * entrada.x;
        if (direccionMundo.sqrMagnitude > 1f) direccionMundo.Normalize();

        // Alinear suavemente el personaje hacia la dirección horizontal de la cámara al moverse
        if (magnitud > 0.01f && adelanteCam.sqrMagnitude > 0.0001f)
        {
            Quaternion rotacionObjetivo = Quaternion.LookRotation(adelanteCam, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, rotacionObjetivo, suavizadoGiro * dt);
        }

        // Aceleración/desaceleración suave del desplazamiento horizontal para cero tirones
        Vector3 velHorizObjetivo = direccionMundo * velocidadObjetivo;
        float tasaAcel = magnitud > 0.01f ? 10f : 12f;
        velocidadHorizontalActual = Vector3.MoveTowards(
            velocidadHorizontalActual,
            velHorizObjetivo,
            tasaAcel * dt);

        // 4. Gravedad estrictamente en suelo (NUNCA salta, baja escaleras suavemente sin despegarse)
        if (controller.isGrounded && velocidadVertical.y < 0f)
        {
            velocidadVertical.y = fuerzaPegadoSuelo;
        }
        else
        {
            velocidadVertical.y += gravedad * dt;
            if (velocidadVertical.y < -25f) velocidadVertical.y = -25f;
        }

        // 5. Aplicar movimiento
        Vector3 desplazamiento = velocidadHorizontalActual + velocidadVertical;
        controller.Move(desplazamiento * dt);

        // 6. Actualizar parámetros suavizados del Blend Tree 2D en espacio local del personaje
        if (animator != null)
        {
            Vector3 velLocal = transform.InverseTransformDirection(velocidadHorizontalActual);
            float refVel = Mathf.Max(0.1f, velocidadCaminar);
            float moveX = Mathf.Clamp(velLocal.x / refVel, -1f, 1f);
            float moveZ = Mathf.Clamp(velLocal.z / refVel, -1f, 1f);
            float speedNorm = Mathf.Clamp01(new Vector2(moveX, moveZ).magnitude);

            animator.SetFloat(HashMoveX, moveX, dampLocomocion, dt);
            animator.SetFloat(HashMoveZ, moveZ, dampLocomocion, dt);
            animator.SetFloat(HashSpeed, speedNorm, dampLocomocion, dt);
            animator.SetBool(HashIsMoving, speedNorm > 0.06f);

            float targetAnimSpeed = (rapido && speedNorm > 0.25f) ? multiplicadorAnimRapida : 1f;
            animator.SetFloat(HashAnimSpeed, targetAnimSpeed, 0.12f, dt);
        }
    }
}
