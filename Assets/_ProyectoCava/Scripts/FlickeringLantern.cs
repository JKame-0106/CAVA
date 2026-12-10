using UnityEngine;

/// <summary>
/// Controla una farola interior con fallo eléctrico realista (parpadeos irregulares, bajones de voltaje
/// y micro-apagones aleatorios). Sincroniza la Point Light interna con la emisión del cristal (Farol_Cristales).
/// Las farolas con este componente NO tienen interacción manual para encender/apagar.
/// </summary>
public class FlickeringLantern : MonoBehaviour
{
    [Header("Referencias")]
    public Light luzInterna;
    public Renderer rendererCristal;

    [Header("Intensidad base y rango")]
    public float intensidadNormal = 2.6f;
    public float rangoLuz = 11.5f;
    public Color colorLuz = new Color(1.00f, 0.596f, 0.220f, 1f); // #FF9838 ámbar cálido

    [Header("Comportamiento de fallo eléctrico")]
    [Tooltip("Tiempo mínimo/máximo en estado estable antes de una ráfaga de fallo.")]
    public float intervaloEstableMin = 1.6f;
    public float intervaloEstableMax = 5.2f;

    [Tooltip("Duración mínima/máxima de una ráfaga de parpadeo eléctrico.")]
    public float duracionRafagaMin = 0.25f;
    public float duracionRafagaMax = 1.15f;

    [Tooltip("Probabilidad de que una ráfaga incluya un micro-apagón completo.")]
    [Range(0f, 1f)]
    public float probabilidadApagon = 0.45f;

    [Header("Emisión del cristal")]
    public Color colorEmisionBase = new Color(1.6f, 0.92f, 0.32f, 1f);

    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
    private MaterialPropertyBlock mpb;

    private float temporizadorEstado;
    private bool enRafagaFallo;
    private float temporizadorPaso;
    private float factorObjetivo = 1f;
    private float factorActual = 1f;
    private float semillaRuido;

    void Awake()
    {
        semillaRuido = Random.Range(0f, 500f);
        mpb = new MaterialPropertyBlock();

        if (luzInterna == null)
        {
            luzInterna = GetComponentInChildren<Light>(true);
        }

        if (rendererCristal == null)
        {
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            {
                if (r.gameObject.name.ToLowerInvariant().Contains("cristal"))
                {
                    rendererCristal = r;
                    break;
                }
            }
        }

        if (luzInterna != null)
        {
            luzInterna.color = colorLuz;
            luzInterna.range = rangoLuz;
            luzInterna.enabled = true;
        }

        temporizadorEstado = Random.Range(0.4f, intervaloEstableMax);
        enRafagaFallo = false;
    }

    void Update()
    {
        if (luzInterna == null) return;

        temporizadorEstado -= Time.deltaTime;
        if (temporizadorEstado <= 0f)
        {
            enRafagaFallo = !enRafagaFallo;
            if (enRafagaFallo)
            {
                temporizadorEstado = Random.Range(duracionRafagaMin, duracionRafagaMax);
                temporizadorPaso = 0f;
            }
            else
            {
                temporizadorEstado = Random.Range(intervaloEstableMin, intervaloEstableMax);
                factorObjetivo = 1f;
            }
        }

        if (enRafagaFallo)
        {
            temporizadorPaso -= Time.deltaTime;
            if (temporizadorPaso <= 0f)
            {
                temporizadorPaso = Random.Range(0.035f, 0.14f);
                float roll = Random.value;
                if (roll < probabilidadApagon * 0.65f)
                {
                    factorObjetivo = 0.0f; // micro-apagón
                }
                else if (roll < 0.78f)
                {
                    factorObjetivo = Random.Range(0.12f, 0.42f); // bajón fuerte de voltaje
                }
                else
                {
                    factorObjetivo = Random.Range(0.88f, 1.18f); // chispazo breve
                }
            }
            factorActual = Mathf.MoveTowards(factorActual, factorObjetivo, Time.deltaTime * 28f);
        }
        else
        {
            // Pequeña vibración eléctrica sutil incluso en estado "estable"
            float ruido = (Mathf.PerlinNoise(Time.time * 9.5f, semillaRuido) - 0.5f) * 0.14f;
            factorActual = Mathf.Lerp(factorActual, Mathf.Clamp(1f + ruido, 0.85f, 1.08f), Time.deltaTime * 14f);
        }

        float intensidad = Mathf.Max(0f, intensidadNormal * factorActual);
        luzInterna.enabled = intensidad > 0.02f;
        luzInterna.intensity = intensidad;
        luzInterna.range = rangoLuz;
        luzInterna.color = colorLuz;

        if (rendererCristal != null)
        {
            rendererCristal.GetPropertyBlock(mpb);
            mpb.SetColor(EmissionColorId, colorEmisionBase * Mathf.Clamp01(factorActual));
            rendererCristal.SetPropertyBlock(mpb);
        }
    }
}
