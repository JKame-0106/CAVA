using System.Collections;
using UnityEngine;

/// <summary>
/// Controla las acciones animadas fluidas del jugador en la Cava de Vinos:
/// 1. Sentarse en 2 fases (SitDown -> SittingLoop en bucle -> Levantarse suavemente al pulsar E / movimiento).
/// 2. Recoger una botella desde un estante de vinos en RightHand_Socket -> soltarla con física realista (Rigidbody + Collider).
/// </summary>
[RequireComponent(typeof(PlayerTerceraPersona))]
public class CavaPlayerAcciones : MonoBehaviour
{
    [Header("Referencias del Personaje")]
    public Animator animator;
    public Transform rightHandSocket;

    [Header("Botella por defecto")]
    [Tooltip("Prefab de botella de vino (PF_BotellaVino) que se instancia en RightHand_Socket al recogerla.")]
    public GameObject prefabBotellaVino;

    [Header("Ajustes de Sentarse (2 Fases)")]
    [Tooltip("Tiempo de alineación suave hacia el SitAnchor de la silla.")]
    public float duracionAlineacionSilla = 0.35f;

    [Tooltip("Tiempo de transición suave al levantarse hacia el StandAnchor.")]
    public float duracionLevantarse = 0.32f;

    [Header("Ajustes de Recoger y Soltar Botella")]
    [Tooltip("Tiempo normalizado (0..1) dentro de PickUpBottle en el que la botella se acopla a RightHand_Socket.")]
    [Range(0.15f, 0.80f)]
    public float momentoAgarreNormalizado = 0.42f;

    [Tooltip("Tiempo normalizado (0..1) dentro de DropBottle (soltar) en el que la botella se suelta con física.")]
    [Range(0.15f, 0.85f)]
    public float momentoSoltarNormalizado = 0.50f;

    [Tooltip("Offset local de la botella dentro de RightHand_Socket.")]
    public Vector3 offsetBotellaMano = new Vector3(0.02f, 0.04f, 0.03f);

    [Tooltip("Rotación local (Euler) de la botella dentro de RightHand_Socket.")]
    public Vector3 rotacionBotellaMano = new Vector3(0f, 0f, -12f);

    private static readonly int HashIsSitting = Animator.StringToHash("IsSitting");
    private static readonly int HashSitDown = Animator.StringToHash("SitDown");
    private static readonly int HashPickUpBottle = Animator.StringToHash("PickUpBottle");
    private static readonly int HashInspectTrigger = Animator.StringToHash("InspectTrigger");
    private static readonly int HashIsInspecting = Animator.StringToHash("IsInspecting");

    private static readonly int StatePickUp = Animator.StringToHash("PickUpBottle");
    private static readonly int StateDrop = Animator.StringToHash("DropBottle");
    private static readonly int StateInspectStandUp = Animator.StringToHash("InspectStandUp");

    private PlayerTerceraPersona movimiento;
    private CharacterController controller;
    private CavaSillaInteractuable sillaActual;
    private GameObject botellaEnMano;
    private Coroutine rutinaActiva;

    private bool estaSentado;
    private bool estaEnAnimacionAccion;
    private float tiempoPermitirLevantarseConMovimiento;

    public bool EstaSentado => estaSentado;
    public bool EstaEnAnimacionAccion => estaEnAnimacionAccion;
    public CavaSillaInteractuable SillaActual => sillaActual;

    void Awake()
    {
        movimiento = GetComponent<PlayerTerceraPersona>();
        controller = GetComponent<CharacterController>();
        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>(true);
        }
        if (rightHandSocket == null)
        {
            rightHandSocket = BuscarRightHandSocket();
        }
    }

    void Update()
    {
        // Si el jugador está sentado y pulsa WASD / Stick tras terminar la entrada, levantarse suavemente
        if (estaSentado && !estaEnAnimacionAccion && Time.time >= tiempoPermitirLevantarseConMovimiento)
        {
            if (movimiento != null && movimiento.HayEntradaMovimiento())
            {
                SolicitarLevantarse();
            }
        }
    }

    public void IniciarSentarse(CavaSillaInteractuable silla)
    {
        if (silla == null || estaEnAnimacionAccion) return;
        if (estaSentado)
        {
            SolicitarLevantarse();
            return;
        }

        if (rutinaActiva != null) StopCoroutine(rutinaActiva);
        rutinaActiva = StartCoroutine(RutinaSentarse(silla));
    }

    public void SolicitarLevantarse()
    {
        if (!estaSentado || estaEnAnimacionAccion) return;

        if (rutinaActiva != null) StopCoroutine(rutinaActiva);
        rutinaActiva = StartCoroutine(RutinaLevantarse());
    }

    public void IniciarRecogerYSoltarBotella(CavaEstanteBotellasInteractuable estante)
    {
        if (estante == null || estaEnAnimacionAccion || estaSentado) return;

        if (rutinaActiva != null) StopCoroutine(rutinaActiva);
        rutinaActiva = StartCoroutine(RutinaRecogerYSoltarBotella(estante));
    }

    public void IniciarInspeccionPista(CavaPistaInteractuable pista)
    {
        if (pista == null || estaEnAnimacionAccion || estaSentado) return;

        if (rutinaActiva != null) StopCoroutine(rutinaActiva);
        rutinaActiva = StartCoroutine(RutinaInspeccionarPista(pista));
    }

    private IEnumerator RutinaInspeccionarPista(CavaPistaInteractuable pista)
    {
        estaEnAnimacionAccion = true;
        movimiento.EstablecerBloqueoMovimiento(true);

        // 1. Girar suavemente hacia la pista (cadáver o muro con sangre)
        Vector3 puntoPista = pista.ObtenerPuntoMirada(transform.position);
        Vector3 dir = puntoPista - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.001f)
        {
            Quaternion rotInicio = transform.rotation;
            Quaternion rotObjetivo = Quaternion.LookRotation(dir.normalized, Vector3.up);
            float tRot = 0f;
            const float durRot = 0.22f;
            while (tRot < durRot)
            {
                tRot += Time.deltaTime;
                transform.rotation = Quaternion.Slerp(rotInicio, rotObjetivo, Mathf.SmoothStep(0f, 1f, tRot / durRot));
                yield return null;
            }
            transform.rotation = rotObjetivo;
        }

        // 2. Disparar secuencia fluida: Standing To Crouched -> Kneeling Inspecting
        if (animator != null)
        {
            animator.SetBool(HashIsInspecting, true);
            animator.ResetTrigger(HashInspectTrigger);
            animator.SetTrigger(HashInspectTrigger);
        }

        // Mostrar el pensamiento del detective justo al agacharse
        yield return new WaitForSeconds(0.45f);
        string linea = pista.ObtenerSiguienteMensaje();
        if (CavaSubtitulosUI.Instancia != null && !string.IsNullOrEmpty(linea))
        {
            CavaSubtitulosUI.Instancia.MostrarMensaje(linea, pista.duracionSubtitulo);
        }

        float tiempoRestante = Mathf.Max(1.2f, pista.duracionInspeccion - 0.45f);
        yield return new WaitForSeconds(tiempoRestante);

        // 3. Levantarse suavemente: Crouched To Standing -> Idle
        if (animator != null)
        {
            animator.SetBool(HashIsInspecting, false);
        }

        float timeout = 0f;
        while (timeout < 1.35f)
        {
            timeout += Time.deltaTime;
            if (animator != null)
            {
                AnimatorStateInfo st = animator.GetCurrentAnimatorStateInfo(0);
                if (timeout > 0.35f && st.shortNameHash != StateInspectStandUp && !animator.IsInTransition(0))
                {
                    break;
                }
            }
            yield return null;
        }

        estaEnAnimacionAccion = false;
        movimiento.EstablecerBloqueoMovimiento(false);
        rutinaActiva = null;
    }

    private IEnumerator RutinaSentarse(CavaSillaInteractuable silla)
    {
        estaEnAnimacionAccion = true;
        sillaActual = silla;
        movimiento.EstablecerBloqueoMovimiento(true);

        if (controller != null) controller.enabled = false;

        Transform anchor = silla.ObtenerSitAnchor();
        Vector3 posInicio = transform.position;
        Quaternion rotInicio = transform.rotation;
        Vector3 posDestino = anchor.position;
        Quaternion rotDestino = Quaternion.Euler(0f, anchor.eulerAngles.y, 0f);

        // Disparar fase 1 (SitDown) mientras alineamos suavemente el cuerpo sobre SitAnchor
        if (animator != null)
        {
            animator.SetBool(HashIsSitting, true);
            animator.ResetTrigger(HashSitDown);
            animator.SetTrigger(HashSitDown);
        }

        float t = 0f;
        float dur = Mathf.Max(0.1f, duracionAlineacionSilla);
        while (t < dur)
        {
            t += Time.deltaTime;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / dur));
            transform.position = Vector3.Lerp(posInicio, posDestino, k);
            transform.rotation = Quaternion.Slerp(rotInicio, rotDestino, k);
            yield return null;
        }

        transform.position = posDestino;
        transform.rotation = rotDestino;

        // Dar margen a la transición SitDown -> SittingLoop antes de habilitar salida por WASD
        estaSentado = true;
        estaEnAnimacionAccion = false;
        tiempoPermitirLevantarseConMovimiento = Time.time + 0.85f;
        rutinaActiva = null;
    }

    private IEnumerator RutinaLevantarse()
    {
        estaEnAnimacionAccion = true;

        if (animator != null)
        {
            animator.SetBool(HashIsSitting, false);
        }

        Vector3 posInicio = transform.position;
        Quaternion rotInicio = transform.rotation;
        Vector3 posSalida = posInicio + transform.forward * 0.55f;
        if (sillaActual != null)
        {
            Transform stand = sillaActual.ObtenerStandAnchor();
            if (stand != null)
            {
                posSalida = stand.position;
            }
        }

        float t = 0f;
        float dur = Mathf.Max(0.15f, duracionLevantarse);
        while (t < dur)
        {
            t += Time.deltaTime;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / dur));
            transform.position = Vector3.Lerp(posInicio, posSalida, k);
            transform.rotation = rotInicio;
            yield return null;
        }

        transform.position = posSalida;

        if (controller != null) controller.enabled = true;
        estaSentado = false;
        sillaActual = null;
        estaEnAnimacionAccion = false;
        movimiento.EstablecerBloqueoMovimiento(false);
        rutinaActiva = null;
    }

    private IEnumerator RutinaRecogerYSoltarBotella(CavaEstanteBotellasInteractuable estante)
    {
        estaEnAnimacionAccion = true;
        movimiento.EstablecerBloqueoMovimiento(true);

        if (rightHandSocket == null)
        {
            rightHandSocket = BuscarRightHandSocket();
        }

        // 1. Girar suavemente hacia el estante de botellas
        Vector3 puntoEstante = estante.ObtenerPuntoMirada(transform.position);
        Vector3 dirHaciaEstante = puntoEstante - transform.position;
        dirHaciaEstante.y = 0f;

        if (dirHaciaEstante.sqrMagnitude > 0.001f)
        {
            Quaternion rotInicio = transform.rotation;
            Quaternion rotObjetivo = Quaternion.LookRotation(dirHaciaEstante.normalized, Vector3.up);
            float tRot = 0f;
            const float durRot = 0.22f;
            while (tRot < durRot)
            {
                tRot += Time.deltaTime;
                transform.rotation = Quaternion.Slerp(rotInicio, rotObjetivo, Mathf.SmoothStep(0f, 1f, tRot / durRot));
                yield return null;
            }
            transform.rotation = rotObjetivo;
        }

        // 2. Disparar Picking Up Object (el Animator hace la transición automática a DropBottle -> Idle)
        if (animator != null)
        {
            animator.ResetTrigger(HashPickUpBottle);
            animator.SetTrigger(HashPickUpBottle);
        }

        // Esperar entrada al estado PickUpBottle y acoplar botella en el frame de agarre exacto
        bool botellaAcoplada = false;
        float timeout = 0f;
        while (!botellaAcoplada && timeout < 3.0f)
        {
            timeout += Time.deltaTime;
            if (animator != null)
            {
                AnimatorStateInfo st = animator.GetCurrentAnimatorStateInfo(0);
                if (st.shortNameHash == StatePickUp && st.normalizedTime >= momentoAgarreNormalizado)
                {
                    AcoplarBotellaEnMano(estante.ObtenerPrefabBotella(prefabBotellaVino));
                    botellaAcoplada = true;
                }
            }
            else if (timeout >= 0.45f)
            {
                AcoplarBotellaEnMano(estante.ObtenerPrefabBotella(prefabBotellaVino));
                botellaAcoplada = true;
            }
            yield return null;
        }

        if (!botellaAcoplada)
        {
            AcoplarBotellaEnMano(estante.ObtenerPrefabBotella(prefabBotellaVino));
        }

        // 3. Esperar a que el Animator pase automáticamente a DropBottle (soltar) y soltar la botella con física
        bool botellaSoltada = false;
        timeout = 0f;
        while (!botellaSoltada && timeout < 4.5f)
        {
            timeout += Time.deltaTime;
            if (animator != null)
            {
                AnimatorStateInfo st = animator.GetCurrentAnimatorStateInfo(0);
                if (st.shortNameHash == StateDrop && st.normalizedTime >= momentoSoltarNormalizado)
                {
                    SoltarBotellaConFisica();
                    botellaSoltada = true;
                }
            }
            else if (timeout >= 1.1f)
            {
                SoltarBotellaConFisica();
                botellaSoltada = true;
            }
            yield return null;
        }

        if (!botellaSoltada)
        {
            SoltarBotellaConFisica();
        }

        // 4. Esperar a que DropBottle termine de mezclarse limpiamente de regreso a Idle
        timeout = 0f;
        while (timeout < 2.2f)
        {
            timeout += Time.deltaTime;
            if (animator != null)
            {
                AnimatorStateInfo st = animator.GetCurrentAnimatorStateInfo(0);
                if (st.shortNameHash != StateDrop && st.shortNameHash != StatePickUp && !animator.IsInTransition(0))
                {
                    break;
                }
            }
            else if (timeout >= 0.4f)
            {
                break;
            }
            yield return null;
        }

        estaEnAnimacionAccion = false;
        movimiento.EstablecerBloqueoMovimiento(false);
        rutinaActiva = null;
    }

    private void AcoplarBotellaEnMano(GameObject prefab)
    {
        if (prefab == null) return;
        if (botellaEnMano != null) Destroy(botellaEnMano);

        Transform parentSocket = rightHandSocket != null ? rightHandSocket : transform;
        botellaEnMano = Instantiate(prefab, parentSocket);
        botellaEnMano.name = "Botella_EnMano_Dinamica";
        botellaEnMano.transform.localPosition = offsetBotellaMano;
        botellaEnMano.transform.localRotation = Quaternion.Euler(rotacionBotellaMano);

        // Mientras está en la mano no debe tener física ni chocar con el jugador
        foreach (Collider c in botellaEnMano.GetComponentsInChildren<Collider>(true))
        {
            c.enabled = false;
        }
        Rigidbody rbExist = botellaEnMano.GetComponent<Rigidbody>();
        if (rbExist != null)
        {
            rbExist.isKinematic = true;
        }
    }

    private void SoltarBotellaConFisica()
    {
        if (botellaEnMano == null) return;

        GameObject botella = botellaEnMano;
        botellaEnMano = null;

        botella.transform.SetParent(null, true);
        botella.name = "Botella_Soltada_Suelo";

        // Asegurar un Collider limpio ajustado a la botella
        Collider col = botella.GetComponentInChildren<Collider>(true);
        if (col == null)
        {
            CapsuleCollider cap = botella.AddComponent<CapsuleCollider>();
            Renderer r = botella.GetComponentInChildren<Renderer>();
            if (r != null)
            {
                Vector3 localSize = botella.transform.InverseTransformVector(r.bounds.size);
                cap.height = Mathf.Clamp(Mathf.Abs(localSize.y), 0.22f, 0.36f);
                cap.radius = Mathf.Clamp(Mathf.Max(Mathf.Abs(localSize.x), Mathf.Abs(localSize.z)) * 0.45f, 0.032f, 0.055f);
                cap.center = botella.transform.InverseTransformPoint(r.bounds.center);
            }
            else
            {
                cap.height = 0.30f;
                cap.radius = 0.042f;
                cap.center = new Vector3(0f, 0.15f, 0f);
            }
            col = cap;
        }
        else
        {
            col.enabled = true;
        }

        // Evitar que la botella recién soltada empuje el CharacterController del jugador
        if (controller != null && col != null)
        {
            Physics.IgnoreCollision(col, controller, true);
        }

        Rigidbody rb = botella.GetComponent<Rigidbody>();
        if (rb == null) rb = botella.AddComponent<Rigidbody>();
        rb.mass = 0.85f;
        rb.linearDamping = 0.35f;
        rb.angularDamping = 0.5f;
        rb.isKinematic = false;
        rb.useGravity = true;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;

        // Pequeño impulso natural hacia adelante y abajo al abrir la mano
        rb.linearVelocity = transform.forward * 0.35f + Vector3.down * 0.25f;
        rb.angularVelocity = Random.insideUnitSphere * 1.4f;
    }

    private Transform BuscarRightHandSocket()
    {
        Transform[] hijos = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < hijos.Length; i++)
        {
            if (hijos[i].name == "RightHand_Socket") return hijos[i];
        }
        if (animator != null && animator.isHuman)
        {
            Transform rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (rightHand != null)
            {
                GameObject socketGo = new GameObject("RightHand_Socket");
                socketGo.transform.SetParent(rightHand, false);
                socketGo.transform.localPosition = new Vector3(0f, 0.07f, 0.03f);
                socketGo.transform.localRotation = Quaternion.identity;
                return socketGo.transform;
            }
        }
        return null;
    }
}
