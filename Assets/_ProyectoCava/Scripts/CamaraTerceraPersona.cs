using UnityEngine;

/// <summary>
/// Cámara orbital en tercera persona para PC (Ratón + Rueda + J/L)
/// y cualquier mando genérico (XInput/Xbox, PlayStation DirectInput y USB genéricos).
/// Incluye protección automática anti-gatillos (evita que gatillos L2/R2 en reposo a -1.0
/// giren la cámara sola) y protección anti-salto del ratón al bloquear el cursor.
/// </summary>
public class CamaraTerceraPersona : MonoBehaviour
{
    [Header("Objetivo a seguir")]
    [Tooltip("Arrastra aquí el hijo 'PuntoCamara' dentro de tu Player.")]
    public Transform objetivo;

    [Header("Distancia y zoom")]
    public float distancia = 3.0f;
    public float distanciaMin = 1.6f;
    public float distanciaMax = 4.6f;
    public float velocidadZoom = 2.0f;

    [Header("Sensibilidad")]
    public float sensibilidadRatonX = 2.4f;
    public float sensibilidadRatonY = 2.0f;
    public float sensibilidadMandoX = 125f;
    public float sensibilidadMandoY = 95f;
    [Range(0.10f, 0.45f)]
    public float zonaMuertaStick = 0.22f;
    public float anguloMinVertical = -22f;
    public float anguloMaxVertical = 62f;

    [Header("Cursor (PC)")]
    [Tooltip("Bloquea el cursor al dar Play si no hay menú inicial.")]
    public bool bloquearCursorAlIniciar = true;

    [Header("Colisión contra paredes y techos")]
    public float radioCamara = 0.22f;
    public float margenPared = 0.12f;
    public float suavizadoDistancia = 16f;

    [Header("Orientación inicial")]
    [Tooltip("Si está activo, la cámara empieza mirando exactamente hacia donde mira el Player.")]
    public bool usarOrientacionDelJugadorAlIniciar = true;
    public float giroInicialY = 0f;
    public float inclinacionInicialX = 16f;

    private struct EjeSeguro
    {
        public string nombre;
        public bool existe;
        public bool calibradoEnCentro;
        public float valorReposoDetectado;

        public EjeSeguro(string n)
        {
            nombre = n;
            existe = true;
            calibradoEnCentro = false;
            valorReposoDetectado = 0f;
        }

        public float LeerSeguro(float deadzone)
        {
            if (!existe) return 0f;

            float raw;
            try { raw = Input.GetAxisRaw(nombre); }
            catch
            {
                existe = false;
                return 0f;
            }

            // Protección anti-gatillo: en mandos DirectInput/PS/genéricos los gatillos L2/R2
            // descansan en -1.0 o +1.0. Nunca aceptamos un eje como stick hasta verlo centrado cerca de 0.
            if (!calibradoEnCentro)
            {
                if (Mathf.Abs(raw) < 0.22f)
                {
                    calibradoEnCentro = true;
                    valorReposoDetectado = raw;
                }
                else
                {
                    return 0f;
                }
            }

            // Si un eje se queda clavado en -1 o +1 inmediatamente tras conectar un mando, lo ignoramos
            float abs = Mathf.Abs(raw);
            if (abs <= deadzone) return 0f;

            float norm = (abs - deadzone) / Mathf.Max(0.01f, 1f - deadzone);
            // Curva cuadrática suave: movimientos pequeños precisos, giro completo fluido
            float suave = norm * norm;
            return Mathf.Sign(raw) * Mathf.Clamp01(suave);
        }

        public void ReiniciarCalibracion()
        {
            calibradoEnCentro = false;
        }
    }

    private EjeSeguro ejeXInputX = new EjeSeguro("RightStickX");
    private EjeSeguro ejeXInputY = new EjeSeguro("RightStickY");
    private EjeSeguro ejeDirectX = new EjeSeguro("RightStickX_Alt");
    private EjeSeguro ejeDirectY = new EjeSeguro("RightStickY_Alt");

    private float yaw;
    private float pitch;
    private float distanciaActual;
    private bool camaraBloqueada;
    private int ignorarFramesRaton;
    private int mascaraColision;

    private bool esMandoDirectInputPS;
    private float temporizadorRevisionMando;
    private string firmaMandosAnterior = "";

    public void EstablecerBloqueoCamara(bool bloquear)
    {
        camaraBloqueada = bloquear;
        if (!bloquear)
        {
            // Evitar cualquier salto brusco del ratón al volver del menú
            ignorarFramesRaton = 3;
        }
    }

    void Start()
    {
        int capaIgnorar = LayerMask.NameToLayer("Ignore Raycast");
        mascaraColision = capaIgnorar >= 0 ? ~(1 << capaIgnorar) : Physics.DefaultRaycastLayers;

        if (objetivo == null)
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                Transform pivote = player.transform.Find("PuntoCamara");
                objetivo = pivote != null ? pivote : player.transform;
            }
        }

        yaw = (usarOrientacionDelJugadorAlIniciar && objetivo != null)
            ? objetivo.root.eulerAngles.y
            : giroInicialY;
        pitch = inclinacionInicialX;
        distanciaActual = distancia;

        DetectarTipoMando();

        if (bloquearCursorAlIniciar && CavaMenuController.Instancia == null)
        {
            CambiarBloqueoCursor(true);
        }
    }

    void Update()
    {
        // Re-detectar si el usuario conecta o cambia de mando en caliente cada 1.5s
        temporizadorRevisionMando -= Time.unscaledDeltaTime;
        if (temporizadorRevisionMando <= 0f)
        {
            temporizadorRevisionMando = 1.5f;
            DetectarTipoMando();
        }

        if (camaraBloqueada || CavaMenuController.EstaBloqueadoPorMenu)
            return;

        bool menuGestionaEscape = CavaMenuController.Instancia != null;
        if ((!menuGestionaEscape && Input.GetKeyDown(KeyCode.Escape)) || Input.GetKeyDown(KeyCode.Tab))
        {
            CambiarBloqueoCursor(Cursor.lockState != CursorLockMode.Locked);
        }
        else if (Cursor.lockState != CursorLockMode.Locked && Input.GetMouseButtonDown(0))
        {
            CambiarBloqueoCursor(true);
        }
    }

    void LateUpdate()
    {
        if (objetivo == null)
            return;

        float dt = Mathf.Min(Time.deltaTime, 0.05f);

        if (!camaraBloqueada && !CavaMenuController.EstaBloqueadoPorMenu)
        {
            // 1. Giro con ratón en PC (con anti-salto al re-bloquear cursor)
            if (ignorarFramesRaton > 0)
            {
                ignorarFramesRaton--;
            }
            else if (Cursor.lockState == CursorLockMode.Locked || Input.GetMouseButton(1))
            {
                float mx = Mathf.Clamp(Input.GetAxis("Mouse X"), -10f, 10f);
                float my = Mathf.Clamp(Input.GetAxis("Mouse Y"), -10f, 10f);
                yaw += mx * sensibilidadRatonX;
                pitch -= my * sensibilidadRatonY;
            }

            // 2. Giro con Stick Derecho seguro (auto-detecta PlayStation DirectInput vs Xbox/XInput/Genérico
            //    y bloquea cualquier eje atascado de gatillos L2/R2 en -1.0 para que JAMÁS gire sola la cámara)
            LeerStickDerechoSeguro(out float gpX, out float gpY);
            if (Mathf.Abs(gpX) > 0.001f) yaw += gpX * sensibilidadMandoX * dt;
            if (Mathf.Abs(gpY) > 0.001f) pitch += gpY * sensibilidadMandoY * dt;

            // Respaldo de giro horizontal universal: LB / RB (L1 / R1) en mando o J / L en teclado
            float giroExtra = 0f;
            if (Input.GetKey(KeyCode.J) || Input.GetKey(KeyCode.JoystickButton4)) giroExtra -= 1f;
            if (Input.GetKey(KeyCode.L) || Input.GetKey(KeyCode.JoystickButton5)) giroExtra += 1f;
            if (Mathf.Abs(giroExtra) > 0.01f)
            {
                yaw += giroExtra * sensibilidadMandoX * 0.72f * dt;
            }

            // 3. Zoom con rueda del ratón
            float rueda = Input.GetAxis("Mouse ScrollWheel");
            if (Mathf.Abs(rueda) > 0.001f)
            {
                distancia = Mathf.Clamp(distancia - rueda * velocidadZoom, distanciaMin, distanciaMax);
            }
        }

        pitch = Mathf.Clamp(pitch, anguloMinVertical, anguloMaxVertical);

        // 4. Posición de cámara + evitación de paredes y techos
        Quaternion rotacion = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 pivotePos = objetivo.position;
        Vector3 direccionAtras = rotacion * Vector3.back;

        float distanciaDeseada = distancia;
        RaycastHit[] impactos = Physics.SphereCastAll(pivotePos, radioCamara, direccionAtras, distancia, mascaraColision, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < impactos.Length; i++)
        {
            Collider col = impactos[i].collider;
            if (col == null) continue;
            if (col.transform == objetivo || col.transform.IsChildOf(objetivo.root) || col.CompareTag("Player"))
                continue;

            float distLibre = Mathf.Max(0.45f, impactos[i].distance - margenPared);
            if (distLibre < distanciaDeseada)
                distanciaDeseada = distLibre;
        }

        if (distanciaDeseada < distanciaActual)
            distanciaActual = distanciaDeseada;
        else
            distanciaActual = Mathf.Lerp(distanciaActual, distanciaDeseada, suavizadoDistancia * dt);

        transform.position = pivotePos + direccionAtras * distanciaActual;
        transform.rotation = rotacion;
    }

    private void LeerStickDerechoSeguro(out float outX, out float outY)
    {
        outX = 0f;
        outY = 0f;

        if (esMandoDirectInputPS)
        {
            // En DualShock 4 / DualSense USB DirectInput en Windows:
            // Ejes 3 y 6 (RightStickX_Alt / RightStickY_Alt) son el Stick Derecho.
            // Ejes 4 y 5 son los gatillos L2 y R2 (que descansan en -1.0 -> NO leerlos!).
            outX = ejeDirectX.LeerSeguro(zonaMuertaStick);
            outY = ejeDirectY.LeerSeguro(zonaMuertaStick);
        }
        else
        {
            // En Xbox / XInput / DS4Windows / Steam Input / Genéricos XInput:
            // Ejes 4 y 5 (RightStickX / RightStickY) son el Stick Derecho.
            // Eje 3 es LT/RT -> solo usamos Alt si el par XInput NO calibró en centro (ej. mando DirectInput sin nombre Sony).
            float x1 = ejeXInputX.LeerSeguro(zonaMuertaStick);
            float y1 = ejeXInputY.LeerSeguro(zonaMuertaStick);

            if (ejeXInputX.calibradoEnCentro && ejeXInputY.calibradoEnCentro)
            {
                outX = x1;
                outY = y1;
            }
            else
            {
                // Respaldo seguro para mandos USB DirectInput genéricos sin marca
                outX = ejeDirectX.LeerSeguro(zonaMuertaStick);
                outY = ejeDirectY.LeerSeguro(zonaMuertaStick);
            }
        }
    }

    private void DetectarTipoMando()
    {
        string[] nombres = Input.GetJoystickNames();
        string firma = nombres != null ? string.Join("|", nombres) : "";
        if (firma == firmaMandosAnterior)
            return;

        firmaMandosAnterior = firma;
        esMandoDirectInputPS = false;

        if (nombres != null)
        {
            for (int i = 0; i < nombres.Length; i++)
            {
                if (string.IsNullOrEmpty(nombres[i])) continue;
                string lower = nombres[i].ToLowerInvariant();
                if (lower.Contains("wireless controller") ||
                    lower.Contains("dualsense") ||
                    lower.Contains("dualshock") ||
                    lower.Contains("playstation") ||
                    lower.Contains("sony") ||
                    lower.Contains("ps4") ||
                    lower.Contains("ps5"))
                {
                    esMandoDirectInputPS = true;
                    break;
                }
            }
        }

        // Recalibrar los ejes al cambiar/conectar un mando para garantizar cero deriva inicial
        ejeXInputX.ReiniciarCalibracion();
        ejeXInputY.ReiniciarCalibracion();
        ejeDirectX.ReiniciarCalibracion();
        ejeDirectY.ReiniciarCalibracion();
    }

    private void CambiarBloqueoCursor(bool bloquear)
    {
        Cursor.lockState = bloquear ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !bloquear;
        if (bloquear)
        {
            ignorarFramesRaton = 3;
        }
    }
}
