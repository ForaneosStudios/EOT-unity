
using System.Collections;
using UnityEngine;

[RequireComponent(typeof(CanvasGroup))]
public class MenuFadeIn : MonoBehaviour
{
    [Header("Transicion de entrada")]
    [SerializeField] private float fadeInDuration = 0.8f;

    private CanvasGroup canvasGroup;

    private void Awake()
    {
        canvasGroup = GetComponent<CanvasGroup>();

        // Comenzar con pantalla negra.
        canvasGroup.alpha = 1f;
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;
    }

    private IEnumerator Start()
    {
        float elapsed = 0f;
        float duration = Mathf.Max(
            0.01f, fadeInDuration
        );

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;

            float progress = Mathf.Clamp01(
                elapsed / duration
            );

            // Aparicion suave del menu.
            float smooth = Mathf.SmoothStep(
                0f, 1f, progress
            );

            canvasGroup.alpha = 1f - smooth;

            yield return null;
        }

        canvasGroup.alpha = 0f;

        // Quitar la pantalla negra.
        gameObject.SetActive(false);
    }
}
