using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Panel UI ligero de subtítulos e investigación del detective en la parte inferior de la pantalla.
/// Muestra pensamientos en español con aparición y desvanecimiento suaves (CanvasGroup).
/// </summary>
public class CavaSubtitulosUI : MonoBehaviour
{
    public static CavaSubtitulosUI Instancia { get; private set; }

    [Header("Referencias UI")]
    public CanvasGroup canvasGroup;
    public Text textoSubtitulo;

    [Header("Tiempos de transición")]
    public float duracionFadeIn = 0.28f;
    public float duracionVisiblePorDefecto = 4.6f;
    public float duracionFadeOut = 0.55f;

    private Coroutine rutinaActual;

    void Awake()
    {
        if (Instancia != null && Instancia != this)
        {
            Destroy(gameObject);
            return;
        }
        Instancia = this;

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;
        }
    }

    public void MostrarMensaje(string mensaje, float duracionVisible = -1f)
    {
        if (string.IsNullOrEmpty(mensaje)) return;
        if (textoSubtitulo != null) textoSubtitulo.text = mensaje;

        float hold = duracionVisible > 0f ? duracionVisible : duracionVisiblePorDefecto;
        if (rutinaActual != null) StopCoroutine(rutinaActual);
        rutinaActual = StartCoroutine(RutinaMostrar(hold));
    }

    private IEnumerator RutinaMostrar(float holdSeconds)
    {
        if (canvasGroup == null) yield break;

        // Fade in
        float startAlpha = canvasGroup.alpha;
        float t = 0f;
        float fadeIn = Mathf.Max(0.05f, duracionFadeIn);
        while (t < fadeIn)
        {
            t += Time.deltaTime;
            canvasGroup.alpha = Mathf.Lerp(startAlpha, 1f, Mathf.Clamp01(t / fadeIn));
            yield return null;
        }
        canvasGroup.alpha = 1f;

        // Mantener visible
        yield return new WaitForSeconds(holdSeconds);

        // Fade out suave
        t = 0f;
        float fadeOut = Mathf.Max(0.05f, duracionFadeOut);
        while (t < fadeOut)
        {
            t += Time.deltaTime;
            canvasGroup.alpha = Mathf.Lerp(1f, 0f, Mathf.Clamp01(t / fadeOut));
            yield return null;
        }
        canvasGroup.alpha = 0f;
        rutinaActual = null;
    }

    void OnDestroy()
    {
        if (Instancia == this) Instancia = null;
    }
}
