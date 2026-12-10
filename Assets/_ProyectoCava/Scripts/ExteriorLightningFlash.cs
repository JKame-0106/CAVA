using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Efecto puramente visual de relámpago de tormenta (SIN audio) para la Cava de Vinos:
/// - Dispara un pulso doble realista blanco-azulado frío cada ~30 segundos (aleatorio entre 26s y 34s).
/// - Ilumina el patio lluvioso exterior, hace brillar brevemente el Skybox visible por los tragaluces,
///   pulsa la Directional Light principal (proyectando haces reales con sombras por los tragaluces)
///   y barre luz fría hacia el interior de cada sala a través de SpotLights sincronizadas en los tragaluces.
/// - Usa una instancia runtime del Skybox para no modificar el material en disco al salir de Play Mode.
/// </summary>
public class ExteriorLightningFlash : MonoBehaviour
{
    [Header("Luces del Relámpago (patio exterior)")]
    [Tooltip("Luz principal enfocada sobre el patio y entrada exterior.")]
    public Light luzPrincipal;

    [Tooltip("Luz secundaria opcional de relleno atmosférico exterior (corto alcance).")]
    public Light luzRellenoExterior;

    [Header("Entrada de Relámpago por Tragaluces hacia el Interior")]
    [Tooltip("Directional Light principal (luna) que recibe un pulso breve blanco-azulado para proyectar haces reales por los tragaluces.")]
    public Light luzDireccionalPrincipal;

    [Tooltip("SpotLights ubicadas en los tragaluces apuntando hacia el interior de las salas (apagadas en reposo).")]
    public List<Light> lucesTragalucesInterior = new List<Light>();

    [Tooltip("Intensidad pico de cada SpotLight de tragaluz cuando cae un relámpago.")]
    public float intensidadPicoTragaluz = 32f;

    [Tooltip("Pico extra de intensidad en la Directional Light durante el relámpago.")]
    public float extraIntensidadDireccional = 3.2f;

    [Tooltip("Activa destello breve en la exposición del Skybox para que el cielo tras los tragaluces brille al caer el rayo.")]
    public bool destellarSkybox = true;
    public float extraExposicionSkybox = 1.65f;

    [Header("Frecuencia del Relámpago")]
    public float intervaloMinSegundos = 26f;
    public float intervaloMaxSegundos = 34f;

    [Tooltip("Espera inicial antes del primer destello al iniciar la escena.")]
    public float retrasoInicialMin = 7f;
    public float retrasoInicialMax = 12f;

    [Header("Pulso Doble Visual")]
    public Color colorRelampago = new Color(0.76f, 0.88f, 1.00f, 1f);
    public float intensidadPicoPrincipal = 180f;
    public float intensidadPicoRelleno = 28f;

    public float duracionPrimerPulso = 0.12f;
    public float duracionCaidaIntermedia = 0.08f;
    public float duracionSegundoPulso = 0.20f;
    public float duracionDesvanecimiento = 0.28f;

    private Coroutine rutinaTormenta;
    private float baseDirIntensity;
    private Color baseDirColor;
    private bool tieneDirBase;

    private Material skyboxOriginal;
    private Material skyboxRuntime;
    private float baseSkyboxExposure = 0.88f;

    void Awake()
    {
        if (luzPrincipal == null)
        {
            luzPrincipal = GetComponent<Light>();
        }

        if (luzDireccionalPrincipal == null)
        {
            luzDireccionalPrincipal = RenderSettings.sun;
        }

        if (luzDireccionalPrincipal != null)
        {
            baseDirIntensity = luzDireccionalPrincipal.intensity;
            baseDirColor = luzDireccionalPrincipal.color;
            tieneDirBase = true;
        }

        if (destellarSkybox && RenderSettings.skybox != null && RenderSettings.skybox.HasProperty("_Exposure"))
        {
            skyboxOriginal = RenderSettings.skybox;
            baseSkyboxExposure = skyboxOriginal.GetFloat("_Exposure");
            skyboxRuntime = new Material(skyboxOriginal);
            RenderSettings.skybox = skyboxRuntime;
        }

        ConfigurarLuz(luzPrincipal);
        ConfigurarLuz(luzRellenoExterior);

        if (lucesTragalucesInterior != null)
        {
            for (int i = 0; i < lucesTragalucesInterior.Count; i++)
            {
                ConfigurarLuz(lucesTragalucesInterior[i]);
            }
        }

        AplicarIntensidad(0f);
    }

    void OnEnable()
    {
        if (rutinaTormenta != null) StopCoroutine(rutinaTormenta);
        rutinaTormenta = StartCoroutine(BucleTormenta());
    }

    void OnDisable()
    {
        if (rutinaTormenta != null)
        {
            StopCoroutine(rutinaTormenta);
            rutinaTormenta = null;
        }
        AplicarIntensidad(0f);
    }

    void OnDestroy()
    {
        AplicarIntensidad(0f);
        if (skyboxOriginal != null && RenderSettings.skybox == skyboxRuntime)
        {
            RenderSettings.skybox = skyboxOriginal;
        }
        if (skyboxRuntime != null)
        {
            Destroy(skyboxRuntime);
            skyboxRuntime = null;
        }
    }

    private void ConfigurarLuz(Light l)
    {
        if (l == null) return;
        l.color = colorRelampago;
        l.intensity = 0f;
        l.enabled = false;
    }

    private IEnumerator BucleTormenta()
    {
        float espera = Random.Range(retrasoInicialMin, retrasoInicialMax);
        while (true)
        {
            yield return new WaitForSeconds(espera);
            yield return StartCoroutine(EjecutarPulsoDoble());
            espera = Random.Range(intervaloMinSegundos, intervaloMaxSegundos);
        }
    }

    private IEnumerator EjecutarPulsoDoble()
    {
        // 1. Primer destello rápido e intenso (0.12s)
        yield return StartCoroutine(AnimarIntensidad(0f, 1.0f, duracionPrimerPulso * 0.35f));
        yield return StartCoroutine(AnimarIntensidad(1.0f, 0.70f, duracionPrimerPulso * 0.65f));

        // 2. Breve caída intermedia
        yield return StartCoroutine(AnimarIntensidad(0.70f, 0.14f, duracionCaidaIntermedia));

        // 3. Segundo destello ligeramente más amplio (0.20s)
        yield return StartCoroutine(AnimarIntensidad(0.14f, 0.90f, duracionSegundoPulso * 0.35f));
        yield return StartCoroutine(AnimarIntensidad(0.90f, 0.48f, duracionSegundoPulso * 0.65f));

        // 4. Retorno suave a 0
        yield return StartCoroutine(AnimarIntensidad(0.48f, 0f, duracionDesvanecimiento));
        AplicarIntensidad(0f);
    }

    private IEnumerator AnimarIntensidad(float desde, float hasta, float duracion)
    {
        float dur = Mathf.Max(0.01f, duracion);
        float t = 0f;
        while (t < dur)
        {
            t += Time.deltaTime;
            float factor = Mathf.Lerp(desde, hasta, Mathf.Clamp01(t / dur));
            AplicarIntensidad(factor);
            yield return null;
        }
        AplicarIntensidad(hasta);
    }

    private void AplicarIntensidad(float factorNormalizado)
    {
        float f = Mathf.Clamp01(factorNormalizado);
        bool encendida = f > 0.002f;

        if (luzPrincipal != null)
        {
            luzPrincipal.enabled = encendida;
            luzPrincipal.intensity = intensidadPicoPrincipal * f;
        }

        if (luzRellenoExterior != null)
        {
            luzRellenoExterior.enabled = encendida;
            luzRellenoExterior.intensity = intensidadPicoRelleno * f;
        }

        if (lucesTragalucesInterior != null)
        {
            for (int i = 0; i < lucesTragalucesInterior.Count; i++)
            {
                Light l = lucesTragalucesInterior[i];
                if (l == null) continue;
                l.enabled = encendida;
                l.intensity = intensidadPicoTragaluz * f;
            }
        }

        if (tieneDirBase && luzDireccionalPrincipal != null)
        {
            luzDireccionalPrincipal.intensity = baseDirIntensity + extraIntensidadDireccional * f;
            luzDireccionalPrincipal.color = Color.Lerp(baseDirColor, colorRelampago, f * 0.85f);
        }

        if (skyboxRuntime != null && skyboxRuntime.HasProperty("_Exposure"))
        {
            skyboxRuntime.SetFloat("_Exposure", baseSkyboxExposure + extraExposicionSkybox * f);
        }
    }
}
