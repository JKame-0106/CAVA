using UnityEngine;

/// <summary>
/// Interfaz común para objetos con los que el jugador puede interactuar (puerta doble, faroles, sillas, estantes de botellas, etc.).
/// </summary>
public interface ICavaInteractuable
{
    string ObtenerTextoInteraccion();
    void Interactuar(GameObject quienInteractua);
}

/// <summary>
/// Detecta objetos interactuables cerca del jugador, muestra un aviso limpio en pantalla
/// y ejecuta la interacción con tecla E (PC) o botón X / Cuadrado (Gamepad).
/// Coordina también la salida de animaciones de sentado (CavaPlayerAcciones).
/// </summary>
public class CavaInteractor : MonoBehaviour
{
    [Header("Detección")]
    [Tooltip("Distancia máxima en metros para detectar triggers interactuables cercanos.")]
    public float radioInteraccion = 1.75f;

    [Tooltip("Altura desde los pies del jugador desde donde se busca el objeto cercano.")]
    public float alturaDeteccion = 1.15f;

    [Header("Controles")]
    public KeyCode teclaPC = KeyCode.E;

    private ICavaInteractuable actual;
    private CavaPlayerAcciones accionesJugador;
    private GUIStyle estiloCaja;
    private GUIStyle estiloTexto;
    private Texture2D texturaFondo;

    void Awake()
    {
        accionesJugador = GetComponent<CavaPlayerAcciones>();
    }

    void Update()
    {
        if (CavaMenuController.EstaBloqueadoPorMenu)
        {
            actual = null;
            return;
        }

        bool pulsarInteractuar =
            Input.GetKeyDown(teclaPC) ||
            Input.GetKeyDown(KeyCode.JoystickButton0) ||
            Input.GetKeyDown(KeyCode.JoystickButton1) ||
            Input.GetKeyDown(KeyCode.JoystickButton2);

        // Si el jugador está ejecutando una animación bloqueante (recogiendo botella o sentándose)
        if (accionesJugador != null && accionesJugador.EstaEnAnimacionAccion)
        {
            actual = null;
            return;
        }

        // Si el jugador está sentado en una silla, priorizar "Levantarse" con E / X o movimiento
        if (accionesJugador != null && accionesJugador.EstaSentado)
        {
            actual = accionesJugador.SillaActual;
            if (pulsarInteractuar)
            {
                accionesJugador.SolicitarLevantarse();
            }
            return;
        }

        BuscarInteractuableMasCercano();

        if (actual == null)
            return;

        if (pulsarInteractuar)
        {
            actual.Interactuar(gameObject);
        }
    }

    private void BuscarInteractuableMasCercano()
    {
        actual = null;
        Vector3 origen = transform.position + Vector3.up * alturaDeteccion;
        Collider[] cercanos = Physics.OverlapSphere(origen, radioInteraccion, ~0, QueryTriggerInteraction.Collide);

        Transform cam = Camera.main != null ? Camera.main.transform : transform;
        float mejorPuntaje = float.MaxValue;

        for (int i = 0; i < cercanos.Length; i++)
        {
            Collider col = cercanos[i];
            if (col == null || !col.enabled) continue;

            ICavaInteractuable interactuable = col.GetComponentInParent<ICavaInteractuable>();
            if (interactuable == null) continue;

            // Ignorar interactuables que no estén listos (texto vacío)
            if (string.IsNullOrEmpty(interactuable.ObtenerTextoInteraccion())) continue;

            // Solo interactuar con triggers si el objeto tiene triggers, evitando que mallas sólidas grandes disparen el prompt de lejos
            Vector3 puntoMasCercano = col.ClosestPoint(origen);
            float dist = Vector3.Distance(origen, puntoMasCercano);
            Vector3 delta = puntoMasCercano - origen;
            float alineacion = delta.sqrMagnitude > 0.0001f ? Vector3.Dot(cam.forward, delta.normalized) : 1f;

            // Priorizar triggers dedicados y objetos frente a la cámara
            float bonusTrigger = col.isTrigger ? -0.20f : 0.15f;
            float puntaje = dist - alineacion * 0.55f + bonusTrigger;
            if (puntaje < mejorPuntaje)
            {
                mejorPuntaje = puntaje;
                actual = interactuable;
            }
        }
    }

    void OnGUI()
    {
        if (actual == null || CavaMenuController.EstaBloqueadoPorMenu)
            return;

        string mensaje = actual.ObtenerTextoInteraccion();
        if (string.IsNullOrEmpty(mensaje))
            return;

        InicializarEstilos();

        string textoCompleto = $"[E / X]  {mensaje}";
        GUIContent contenido = new GUIContent(textoCompleto);
        Vector2 tam = estiloTexto.CalcSize(contenido);
        float ancho = Mathf.Max(260f, tam.x + 36f);
        float alto = 42f;
        Rect rect = new Rect((Screen.width - ancho) * 0.5f, Screen.height - 96f, ancho, alto);

        GUI.Box(rect, GUIContent.none, estiloCaja);
        GUI.Label(rect, contenido, estiloTexto);
    }

    private void InicializarEstilos()
    {
        if (texturaFondo == null)
        {
            texturaFondo = new Texture2D(1, 1);
            texturaFondo.SetPixel(0, 0, new Color(0.06f, 0.06f, 0.08f, 0.82f));
            texturaFondo.Apply();
        }

        if (estiloCaja == null)
        {
            estiloCaja = new GUIStyle(GUI.skin.box);
            estiloCaja.normal.background = texturaFondo;
        }

        if (estiloTexto == null)
        {
            estiloTexto = new GUIStyle(GUI.skin.label);
            estiloTexto.fontSize = 16;
            estiloTexto.fontStyle = FontStyle.Bold;
            estiloTexto.alignment = TextAnchor.MiddleCenter;
            estiloTexto.normal.textColor = new Color(0.98f, 0.94f, 0.85f, 1f);
        }
    }

    void OnDestroy()
    {
        if (texturaFondo != null)
        {
            Destroy(texturaFondo);
        }
    }
}
