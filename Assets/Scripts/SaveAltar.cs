using System.Collections.Generic;
using TMPro;
using UnityEngine;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[DisallowMultipleComponent]
public sealed class SaveAltar : MonoBehaviour
{
    [SerializeField] private Transform respawnPoint;
    [SerializeField] private TMP_Text prompt;
    [SerializeField] private UnityEngine.UI.Image promptFrame;
    [SerializeField, Min(0f)] private float promptGap = 0.15f;
    [SerializeField, Min(0.1f)] private float interactionRadius = 2f;

    [Header("Successful Save Sound")]
    [SerializeField] private AudioClip saveSound;
    [SerializeField, Range(0f, 1f)] private float saveSoundVolume = .6f;
    private AudioSource saveVoice;

    private static readonly List<SaveAltar> activeAltars = new List<SaveAltar>();

    private PlayerRespawn player;
    private PlayerMovement movement;
    private PlayerSoulAbsorption absorption;
    private Knockable knockable;
    private string feedback;
    private float feedbackUntil;

    private void OnEnable()
    {
        activeAltars.Add(this);
        SetPrompt(null);
    }

    private void OnDisable()
    {
        activeAltars.Remove(this);
        if (saveVoice != null) saveVoice.Stop();
        SetPrompt(null);
    }

    private void Start()
    {
        player = FindFirstObjectByType<PlayerRespawn>();
        if (player == null)
        {
            Debug.LogWarning("SaveAltar: no se encontró el PlayerRespawn del jugador.", this);
            return;
        }

        movement = player.GetComponent<PlayerMovement>();
        absorption = player.GetComponentInChildren<PlayerSoulAbsorption>(true);
        knockable = player.GetComponent<Knockable>();

        if (respawnPoint == null || prompt == null)
            Debug.LogWarning("SaveAltar: asigna Respawn Point y Prompt en el Inspector.", this);
    }

    // Resolve E after the soul interaction has handled its Update.
    private void LateUpdate()
    {
        if (player == null || player.IsDead || Time.timeScale <= 0f
            || (movement != null && !movement.isActiveAndEnabled)
            || (knockable != null && knockable.IsStunned)
            || (absorption != null && absorption.IsInteractionActive)
            || !IsNearestAltar())
        {
            SetPrompt(null);
            return;
        }

        if (SavePressed())
        {
            Vector2 position = respawnPoint.position;
            bool saved = AltarSave.TryWrite(
                gameObject.scene.path, position, movement != null && movement.DoubleJumpUnlocked);
            if (saved)
            {
                player.SetCheckpoint(position);
                PlaySaveSound();
            }

            feedback = saved ? "Partida guardada" : "No se pudo guardar";
            feedbackUntil = Time.unscaledTime + 2f;
        }

        SetPrompt(Time.unscaledTime < feedbackUntil ? feedback : "[E] Guardar");
    }

    private void PlaySaveSound()
    {
        AudioClip clip = saveSound != null ? saveSound : Resources.Load<AudioClip>("CombatPolish/AltarSave");
        if (clip == null) return;
        if (saveVoice == null)
        {
            var voice = new GameObject("AltarSaveVoice"); voice.transform.SetParent(transform, false);
            saveVoice = voice.AddComponent<AudioSource>();
            saveVoice.playOnAwake = false; saveVoice.spatialBlend = 0f; saveVoice.loop = false;
        }
        saveVoice.Stop(); saveVoice.clip = clip; saveVoice.volume = saveSoundVolume; saveVoice.Play();
    }

    private bool IsNearestAltar()
    {
        if (respawnPoint == null)
            return false;

        Vector2 playerPosition = player.transform.position;
        float distance = ((Vector2)transform.position - playerPosition).sqrMagnitude;
        if (distance > interactionRadius * interactionRadius)
            return false;

        bool passedThisAltar = false;
        foreach (SaveAltar altar in activeAltars)
        {
            if (altar == this)
            {
                passedThisAltar = true;
                continue;
            }

            if (altar == null || altar.player != player || altar.respawnPoint == null)
                continue;

            float otherDistance = ((Vector2)altar.transform.position - playerPosition).sqrMagnitude;
            if (otherDistance <= altar.interactionRadius * altar.interactionRadius
                && (otherDistance < distance
                    || (otherDistance == distance && !passedThisAltar)))
                return false;
        }

        return true;
    }

    private void SetPrompt(string text)
    {
        bool visible = prompt != null && text != null;
        if (promptFrame != null)
            promptFrame.enabled = visible;

        if (prompt == null)
            return;

        if (visible && !prompt.enabled)
            PositionPromptAboveAltar();

        if (visible && prompt.text != text)
            prompt.text = text;
        prompt.enabled = visible;
    }

    private void PositionPromptAboveAltar()
    {
        Canvas canvas = prompt.GetComponentInParent<Canvas>(true);
        if (canvas == null || canvas.renderMode != RenderMode.WorldSpace
            || canvas.gameObject == gameObject || !canvas.transform.IsChildOf(transform)
            || !TryGetComponent(out SpriteRenderer altarSprite) || altarSprite.sprite == null)
            return;

        RectTransform promptRect = promptFrame != null && promptFrame.transform.IsChildOf(canvas.transform)
            ? promptFrame.rectTransform : prompt.rectTransform;
        Rect rect = promptRect.rect;
        Vector3 bottomCenter = promptRect.TransformPoint(new Vector3(rect.center.x, rect.yMin, 0f));
        Bounds bounds = altarSprite.bounds;
        canvas.transform.position += new Vector3(
            bounds.center.x - bottomCenter.x,
            bounds.max.y + promptGap - bottomCenter.y,
            0f);
    }

    private static bool SavePressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null)
            return Keyboard.current.eKey.wasPressedThisFrame;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.E);
#else
        return false;
#endif
    }
}
