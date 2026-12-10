using UnityEngine;

/// <summary>
/// Silla o banca interactuable con anclaje exacto (SitAnchor) para la animación de sentarse en 2 fases:
/// 1) SitDown (transición hacia el asiento) -> 2) SittingLoop (sentado en bucle hasta pulsar E / movimiento).
/// </summary>
public class CavaSillaInteractuable : MonoBehaviour, ICavaInteractuable
{
    [Header("Anclajes de Sentado")]
    [Tooltip("Transform exacto donde se apoya la base del personaje al sentarse (su eje +Z indica hacia dónde mira).")]
    public Transform sitAnchor;

    [Tooltip("Transform frente a la silla donde el personaje regresa suavemente al levantarse.")]
    public Transform standAnchor;

    [Header("Texto en pantalla")]
    public string textoSentarse = "Sentarse";
    public string textoLevantarse = "Levantarse";

    private CavaPlayerAcciones jugadorSentado;

    public Transform ObtenerSitAnchor()
    {
        return sitAnchor != null ? sitAnchor : transform;
    }

    public Transform ObtenerStandAnchor()
    {
        return standAnchor != null ? standAnchor : null;
    }

    public string ObtenerTextoInteraccion()
    {
        if (jugadorSentado != null && jugadorSentado.EstaSentado && jugadorSentado.SillaActual == this)
        {
            return textoLevantarse;
        }
        return textoSentarse;
    }

    public void Interactuar(GameObject quienInteractua)
    {
        if (quienInteractua == null) return;
        CavaPlayerAcciones acciones = quienInteractua.GetComponent<CavaPlayerAcciones>();
        if (acciones == null) return;

        if (acciones.EstaSentado && acciones.SillaActual == this)
        {
            acciones.SolicitarLevantarse();
            jugadorSentado = null;
        }
        else if (!acciones.EstaSentado)
        {
            jugadorSentado = acciones;
            acciones.IniciarSentarse(this);
        }
    }
}
