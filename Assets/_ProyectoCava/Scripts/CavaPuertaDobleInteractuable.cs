using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Controla la apertura y cierre suave de las dos hojas de PF_puerta (Puerta_Izquierda y Puerta_Derecha)
/// rotando sobre sus bisagras. Mantiene colliders sólidos activos (Is Trigger = false) mientras la puerta
/// está cerrada para bloquear físicamente al Player, y los desactiva al abrir para dar paso libre.
/// </summary>
public class CavaPuertaDobleInteractuable : MonoBehaviour, ICavaInteractuable
{
    [Header("Hojas de la puerta (se buscan automáticamente si están vacías)")]
    public Transform hojaIzquierda;
    public Transform hojaDerecha;

    [Header("Colisionadores sólidos (Is Trigger = false)")]
    [Tooltip("Colliders físicos de las hojas que bloquean al Player cuando la puerta está cerrada.")]
    public Collider[] colisionadoresSolidos;

    [Header("Movimiento")]
    [Tooltip("Ángulo de apertura de cada hoja en grados.")]
    public float anguloApertura = 92f;

    [Tooltip("Velocidad de rotación suave.")]
    public float velocidadRotacion = 4.5f;

    [Tooltip("Invierte el sentido de giro si las hojas abren hacia afuera en lugar de hacia adentro.")]
    public bool invertirSentidoApertura = false;

    [Header("Estado")]
    public bool estaAbierta = false;

    private Quaternion rotCerradaIzq;
    private Quaternion rotCerradaDer;
    private bool inicializada;

    void Awake()
    {
        BuscarHojasSiFaltan();
        GuardarEstadoInicial();
        AplicarEstadoColisionSolida();
    }

    private void BuscarHojasSiFaltan()
    {
        Transform[] hijos = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < hijos.Length; i++)
        {
            string nombre = hijos[i].name.ToLowerInvariant();
            if (hojaIzquierda == null && (nombre.Contains("izquierda") || nombre.Contains("left")))
            {
                hojaIzquierda = hijos[i];
            }
            else if (hojaDerecha == null && (nombre.Contains("derecha") || nombre.Contains("right")))
            {
                hojaDerecha = hijos[i];
            }
        }
    }

    private void GuardarEstadoInicial()
    {
        if (inicializada) return;
        if (hojaIzquierda != null) rotCerradaIzq = hojaIzquierda.localRotation;
        if (hojaDerecha != null) rotCerradaDer = hojaDerecha.localRotation;

        // Si no se asignaron en el Inspector, recolectar todos los colliders sólidos (no-trigger) de ambas hojas
        if (colisionadoresSolidos == null || colisionadoresSolidos.Length == 0)
        {
            var lista = new List<Collider>();
            if (hojaIzquierda != null)
            {
                foreach (Collider c in hojaIzquierda.GetComponentsInChildren<Collider>(true))
                    if (c != null && !c.isTrigger) lista.Add(c);
            }
            if (hojaDerecha != null)
            {
                foreach (Collider c in hojaDerecha.GetComponentsInChildren<Collider>(true))
                    if (c != null && !c.isTrigger) lista.Add(c);
            }
            colisionadoresSolidos = lista.ToArray();
        }

        inicializada = true;
    }

    private void AplicarEstadoColisionSolida()
    {
        if (colisionadoresSolidos == null) return;
        for (int i = 0; i < colisionadoresSolidos.Length; i++)
        {
            if (colisionadoresSolidos[i] != null && !colisionadoresSolidos[i].isTrigger)
            {
                colisionadoresSolidos[i].enabled = !estaAbierta;
            }
        }
    }

    void Update()
    {
        if (!inicializada) return;

        float signo = invertirSentidoApertura ? -1f : 1f;
        float ang = estaAbierta ? anguloApertura * signo : 0f;

        if (hojaIzquierda != null)
        {
            Quaternion objetivoIzq = rotCerradaIzq * Quaternion.Euler(0f, ang, 0f);
            hojaIzquierda.localRotation = Quaternion.Slerp(hojaIzquierda.localRotation, objetivoIzq, velocidadRotacion * Time.deltaTime);
        }

        if (hojaDerecha != null)
        {
            Quaternion objetivoDer = rotCerradaDer * Quaternion.Euler(0f, -ang, 0f);
            hojaDerecha.localRotation = Quaternion.Slerp(hojaDerecha.localRotation, objetivoDer, velocidadRotacion * Time.deltaTime);
        }
    }

    public string ObtenerTextoInteraccion()
    {
        return estaAbierta ? "Cerrar puerta doble" : "Abrir puerta doble";
    }

    public void Interactuar(GameObject quienInteractua)
    {
        estaAbierta = !estaAbierta;
        AplicarEstadoColisionSolida();
    }
}
