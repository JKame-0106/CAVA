using UnityEngine;

/// <summary>
/// Pista interactuable de investigación (cadáver o muro con rastros de sangre).
/// Al pulsar E / X reproduce la animación de agacharse e inspeccionar y muestra pensamientos del detective en español.
/// </summary>
public class CavaPistaInteractuable : MonoBehaviour, ICavaInteractuable
{
    [Header("Interacción")]
    public string textoPrompt = "Inspeccionar pista";

    [Tooltip("Duración (segundos) que el personaje permanece inspeccionando antes de levantarse.")]
    public float duracionInspeccion = 3.2f;

    [Tooltip("Duración (segundos) que permanece visible el subtítulo en pantalla.")]
    public float duracionSubtitulo = 5.0f;

    [Header("Diálogos de Investigación (Español)")]
    [TextArea(2, 4)]
    public string[] mensajesInvestigacion = new string[]
    {
        "Rastros de sangre... ¿Cuánto habrá perdido de sangre la víctima?"
    };

    [Tooltip("Si hay varios mensajes, los alterna sin repetir el anterior.")]
    public bool seleccionAleatoria = true;

    private int ultimoIndice = -1;
    private Collider triggerCollider;

    void Awake()
    {
        triggerCollider = GetComponent<Collider>();
    }

    public Vector3 ObtenerPuntoMirada(Vector3 posicionJugador)
    {
        if (triggerCollider != null)
            return triggerCollider.ClosestPoint(posicionJugador);
        return transform.position;
    }

    public string ObtenerSiguienteMensaje()
    {
        if (mensajesInvestigacion == null || mensajesInvestigacion.Length == 0)
            return string.Empty;

        if (mensajesInvestigacion.Length == 1)
            return mensajesInvestigacion[0];

        int idx;
        if (seleccionAleatoria)
        {
            idx = Random.Range(0, mensajesInvestigacion.Length);
            if (idx == ultimoIndice)
                idx = (idx + 1) % mensajesInvestigacion.Length;
        }
        else
        {
            idx = (ultimoIndice + 1) % mensajesInvestigacion.Length;
        }

        ultimoIndice = idx;
        return mensajesInvestigacion[idx];
    }

    public string ObtenerTextoInteraccion()
    {
        return textoPrompt;
    }

    public void Interactuar(GameObject quienInteractua)
    {
        if (quienInteractua == null) return;
        CavaPlayerAcciones acciones = quienInteractua.GetComponent<CavaPlayerAcciones>();
        if (acciones != null)
        {
            acciones.IniciarInspeccionPista(this);
        }
        else if (CavaSubtitulosUI.Instancia != null)
        {
            CavaSubtitulosUI.Instancia.MostrarMensaje(ObtenerSiguienteMensaje(), duracionSubtitulo);
        }
    }
}
