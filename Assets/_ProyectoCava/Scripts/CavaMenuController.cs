using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Controla el menú de Inicio y el menú de Pausa/Salir de la Cava de Vinos.
/// Compatible con Teclado/Ratón y con cualquier mando genérico (Xbox, PlayStation, USB genérico):
/// - Inicio: bloquea al jugador y libera el cursor hasta pulsar "Iniciar" (clic, Enter/Espacio o botón de confirmar del mando).
/// - Pausa: se abre/cierra con Escape o Start/Options del mando (JoystickButton7 / JoystickButton9).
/// - Botones: Continuar y Salir (cierra compilado y detiene Play Mode en Unity Editor).
/// </summary>
public class CavaMenuController : MonoBehaviour
{
    public static CavaMenuController Instancia { get; private set; }
    public static bool EstaBloqueadoPorMenu => Instancia != null && (Instancia.enPantallaInicio || Instancia.enPausa);

    [Header("Paneles UI")]
    public GameObject panelInicio;
    public GameObject panelPausa;

    [Header("Botones")]
    public Button botonIniciar;
    public Button botonContinuar;
    public Button botonSalir;

    [Header("Referencias del jugador (se buscan solas si se dejan vacías)")]
    public PlayerTerceraPersona player;
    public CamaraTerceraPersona camara;

    private bool enPantallaInicio = true;
    private bool enPausa;
    private int indicePausa; // 0 = Continuar, 1 = Salir
    private float cooldownNav;
    private float cooldownTogglePausa;
    private bool dpadYCalibrado;

    void Awake()
    {
        if (Instancia != null && Instancia != this)
        {
            Destroy(gameObject);
            return;
        }
        Instancia = this;
    }

    void Start()
    {
        if (player == null) player = FindFirstObjectByType<PlayerTerceraPersona>();
        if (camara == null) camara = FindFirstObjectByType<CamaraTerceraPersona>();

        if (botonIniciar != null)
        {
            botonIniciar.onClick.RemoveAllListeners();
            botonIniciar.onClick.AddListener(IniciarJuego);
        }
        if (botonContinuar != null)
        {
            botonContinuar.onClick.RemoveAllListeners();
            botonContinuar.onClick.AddListener(ReanudarJuego);
        }
        if (botonSalir != null)
        {
            botonSalir.onClick.RemoveAllListeners();
            botonSalir.onClick.AddListener(SalirDelJuego);
        }

        MostrarPantallaInicio();
    }

    void Update()
    {
        if (cooldownNav > 0f)
            cooldownNav -= Time.unscaledDeltaTime;
        if (cooldownTogglePausa > 0f)
            cooldownTogglePausa -= Time.unscaledDeltaTime;

        if (enPantallaInicio)
        {
            MantenerCursorLibre();
            AsegurarSeleccionUI(botonIniciar);

            if (cooldownTogglePausa <= 0f && (PulsarConfirmarGenerico() || PulsarPausaGenerico()))
            {
                cooldownTogglePausa = 0.25f;
                IniciarJuego();
            }
            return;
        }

        if (cooldownTogglePausa <= 0f && PulsarPausaGenerico())
        {
            cooldownTogglePausa = 0.25f;
            if (enPausa) ReanudarJuego();
            else AbrirPausa();
            return;
        }

        if (enPausa)
        {
            MantenerCursorLibre();
            ProcesarNavegacionPausa();
        }
    }

    public void MostrarPantallaInicio()
    {
        enPantallaInicio = true;
        enPausa = false;
        Time.timeScale = 1f;

        if (panelInicio != null) panelInicio.SetActive(true);
        if (panelPausa != null) panelPausa.SetActive(false);

        AplicarBloqueoControl(true);
        MantenerCursorLibre();
        AsegurarSeleccionUI(botonIniciar);
    }

    public void IniciarJuego()
    {
        if (!enPantallaInicio) return;

        enPantallaInicio = false;
        enPausa = false;
        Time.timeScale = 1f;

        if (panelInicio != null) panelInicio.SetActive(false);
        if (panelPausa != null) panelPausa.SetActive(false);

        AplicarBloqueoControl(false);
        BloquearCursorJuego();
    }

    public void AbrirPausa()
    {
        if (enPantallaInicio) return;

        enPausa = true;
        indicePausa = 0;
        Time.timeScale = 0f;

        if (panelPausa != null) panelPausa.SetActive(true);
        AplicarBloqueoControl(true);
        MantenerCursorLibre();
        AsegurarSeleccionUI(botonContinuar);
    }

    public void ReanudarJuego()
    {
        enPausa = false;
        Time.timeScale = 1f;

        if (panelPausa != null) panelPausa.SetActive(false);
        AplicarBloqueoControl(false);
        BloquearCursorJuego();
    }

    public void SalirDelJuego()
    {
        Time.timeScale = 1f;
        Application.Quit();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }

    private void ProcesarNavegacionPausa()
    {
        float navV = 0f;
        if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W)) navV = 1f;
        else if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)) navV = -1f;
        else if (cooldownNav <= 0f)
        {
            float stickV = Input.GetAxisRaw("Vertical");
            float dpadV = LeerEjeSeguro("DPadY");
            float combinado = Mathf.Abs(dpadV) > 0.4f ? dpadV : stickV;
            if (combinado > 0.55f) { navV = 1f; cooldownNav = 0.22f; }
            else if (combinado < -0.55f) { navV = -1f; cooldownNav = 0.22f; }
        }

        if (navV > 0.1f)
        {
            indicePausa = (indicePausa + 1) % 2;
            AsegurarSeleccionUI(indicePausa == 0 ? botonContinuar : botonSalir);
        }
        else if (navV < -0.1f)
        {
            indicePausa = (indicePausa + 1) % 2;
            AsegurarSeleccionUI(indicePausa == 0 ? botonContinuar : botonSalir);
        }

        // Sincronizar índice si el usuario movió el ratón o el EventSystem seleccionó otro botón
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null)
        {
            if (botonContinuar != null && EventSystem.current.currentSelectedGameObject == botonContinuar.gameObject)
                indicePausa = 0;
            else if (botonSalir != null && EventSystem.current.currentSelectedGameObject == botonSalir.gameObject)
                indicePausa = 1;
        }
        else
        {
            AsegurarSeleccionUI(indicePausa == 0 ? botonContinuar : botonSalir);
        }

        if (PulsarConfirmarGenerico())
        {
            if (indicePausa == 0) ReanudarJuego();
            else SalirDelJuego();
        }
    }

    private void AplicarBloqueoControl(bool bloquear)
    {
        if (player != null)
            player.EstablecerBloqueoMovimiento(bloquear);
        if (camara != null)
            camara.EstablecerBloqueoCamara(bloquear);
    }

    private void MantenerCursorLibre()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void BloquearCursorJuego()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void AsegurarSeleccionUI(Button boton)
    {
        if (boton == null || EventSystem.current == null) return;
        if (EventSystem.current.currentSelectedGameObject != boton.gameObject)
        {
            EventSystem.current.SetSelectedGameObject(boton.gameObject);
        }
    }

    private static bool PulsarConfirmarGenerico()
    {
        return Input.GetKeyDown(KeyCode.Return) ||
               Input.GetKeyDown(KeyCode.KeypadEnter) ||
               Input.GetKeyDown(KeyCode.Space) ||
               Input.GetKeyDown(KeyCode.JoystickButton0) || // Xbox A / Genérico Sur / PS Cuadrado
               Input.GetKeyDown(KeyCode.JoystickButton1);   // PS Equis (Cross) / Genérico Confirmar
    }

    private static bool PulsarPausaGenerico()
    {
        return Input.GetKeyDown(KeyCode.Escape) ||
               Input.GetKeyDown(KeyCode.JoystickButton7) || // Xbox Start / Genérico Start
               Input.GetKeyDown(KeyCode.JoystickButton9);   // PlayStation Options / Genérico Start
    }

    private float LeerEjeSeguro(string nombreEje)
    {
        try
        {
            float raw = Input.GetAxisRaw(nombreEje);
            if (!dpadYCalibrado)
            {
                if (Mathf.Abs(raw) < 0.25f) dpadYCalibrado = true;
                else return 0f;
            }
            return raw;
        }
        catch { return 0f; }
    }

    void OnDestroy()
    {
        Time.timeScale = 1f;
        if (Instancia == this) Instancia = null;
    }
}
