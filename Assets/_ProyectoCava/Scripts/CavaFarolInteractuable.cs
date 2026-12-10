using UnityEngine;

/// <summary>
/// Permite encender y apagar un farol (PF_FAROL) al interactuar con E / X.
/// Gestiona la Point Light interna con un parpadeo muy sutil opcional tipo llama.
/// </summary>
public class CavaFarolInteractuable : MonoBehaviour, ICavaInteractuable
{
    [Header("Luz del farol")]
    [Tooltip("Point Light ubicada dentro del cristal hueco del farol.")]
    public Light luzInterna;

    public bool encendido = true;
    public float intensidadBase = 1.6f;
    public float rangoLuz = 8.5f;

    [Header("Efecto sutil de llama")]
    public bool parpadeoSutil = true;
    public float amplitudParpadeo = 0.08f;
    public float velocidadParpadeo = 5.5f;

    private float semillaParpadeo;

    void Awake()
    {
        semillaParpadeo = Random.Range(0f, 100f);
        if (luzInterna == null)
        {
            luzInterna = GetComponentInChildren<Light>(true);
        }
        AplicarEstadoLuz();
    }

    void Update()
    {
        if (luzInterna == null) return;

        if (!encendido)
        {
            if (luzInterna.enabled) luzInterna.enabled = false;
            return;
        }

        if (!luzInterna.enabled) luzInterna.enabled = true;

        if (parpadeoSutil)
        {
            float ruido = Mathf.PerlinNoise(Time.time * velocidadParpadeo, semillaParpadeo) - 0.5f;
            luzInterna.intensity = Mathf.Max(0.1f, intensidadBase + ruido * 2f * amplitudParpadeo);
        }
        else
        {
            luzInterna.intensity = intensidadBase;
        }
    }

    private void AplicarEstadoLuz()
    {
        if (luzInterna == null) return;
        luzInterna.enabled = encendido;
        luzInterna.intensity = intensidadBase;
        luzInterna.range = rangoLuz;
    }

    public string ObtenerTextoInteraccion()
    {
        return encendido ? "Apagar farol" : "Encender farol";
    }

    public void Interactuar(GameObject quienInteractua)
    {
        encendido = !encendido;
        AplicarEstadoLuz();
    }
}
