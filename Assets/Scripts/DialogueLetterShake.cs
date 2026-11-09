
using TMPro;
using UnityEngine;

[RequireComponent(typeof(TextMeshProUGUI))]
public class DialogueLetterShake : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private CanvasGroup dialoguePanel;

    [Header("Shouting Effect")]
    [SerializeField, Range(0f, 5f)]
    private float shakeIntensity = 1.5f;

    [SerializeField]
    private float shakeSpeed = 22f;

    private TextMeshProUGUI dialogueText;

    private void Awake()
    {
        dialogueText = GetComponent<TextMeshProUGUI>();

        if (dialoguePanel == null)
            dialoguePanel = GetComponentInParent<CanvasGroup>();
    }

    private void LateUpdate()
    {
        // Do not animate while the dialogue is hidden.
        if (dialoguePanel != null &&
            dialoguePanel.alpha <= 0.01f)
            return;

        if (dialogueText.maxVisibleCharacters <= 0)
            return;

        // Rebuild the original letter positions.
        dialogueText.ForceMeshUpdate();

        TMP_TextInfo textInfo = dialogueText.textInfo;

        int visibleCount = Mathf.Min(
            textInfo.characterCount,
            dialogueText.maxVisibleCharacters
        );

        float time = Time.unscaledTime * shakeSpeed;

        for (int i = 0; i < visibleCount; i++)
        {
            TMP_CharacterInfo character =
                textInfo.characterInfo[i];

            if (!character.isVisible)
                continue;

            int materialIndex =
                character.materialReferenceIndex;

            int vertexIndex = character.vertexIndex;

            Vector3[] vertices =
                textInfo.meshInfo[materialIndex].vertices;

            float offsetX = Mathf.Sin(
                time + i * 2.17f
            ) * shakeIntensity;

            float offsetY = Mathf.Cos(
                time * 1.19f + i * 1.81f
            ) * shakeIntensity;

            Vector3 offset = new Vector3(
                offsetX, offsetY, 0f
            );

            for (int j = 0; j < 4; j++)
            {
                vertices[vertexIndex + j] += offset;
            }
        }

        dialogueText.UpdateVertexData(
            TMP_VertexDataUpdateFlags.Vertices
        );
    }

    private void OnDisable()
    {
        if (dialogueText != null)
            dialogueText.ForceMeshUpdate();
    }
}
