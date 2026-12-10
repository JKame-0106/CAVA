using UnityEngine;

/// <summary>
/// Estante de botellas de vino interactuable ("vineras / estantes donde están las botellas").
/// Al pulsar E / X dentro de su BoxCollider compacto, dispara la animación de recoger botella en RightHand_Socket
/// y luego la animación de soltarla con física realista hacia el suelo.
/// </summary>
public class CavaEstanteBotellasInteractuable : MonoBehaviour, ICavaInteractuable
{
    [Header("Botella a recoger")]
    [Tooltip("Opcional: sobrescribe el prefab PF_BotellaVino por defecto del jugador.")]
    public GameObject prefabBotellaOpcional;

    [Header("Texto en pantalla")]
    public string textoInteraccion = "Tomar botella de vino";

    private Collider triggerCollider;

    void Awake()
    {
        triggerCollider = GetComponent<Collider>();
    }

    public GameObject ObtenerPrefabBotella(GameObject fallback)
    {
        return prefabBotellaOpcional != null ? prefabBotellaOpcional : fallback;
    }

    /// <summary>
    /// Devuelve el punto más cercano del estante al jugador para girar hacia las botellas con naturalidad.
    /// </summary>
    public Vector3 ObtenerPuntoMirada(Vector3 posicionJugador)
    {
        if (triggerCollider != null)
        {
            return triggerCollider.ClosestPoint(posicionJugador);
        }
        return transform.position;
    }

    public string ObtenerTextoInteraccion()
    {
        return textoInteraccion;
    }

    public void Interactuar(GameObject quienInteractua)
    {
        if (quienInteractua == null) return;
        CavaPlayerAcciones acciones = quienInteractua.GetComponent<CavaPlayerAcciones>();
        if (acciones == null) return;

        acciones.IniciarRecogerYSoltarBotella(this);
    }
}
