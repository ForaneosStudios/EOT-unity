using System.Collections.Generic;
using UnityEngine;

public sealed class InfernalTimidNpc2D : MonoBehaviour
{
    public Rigidbody2D player;
    public Health health;
    public InfernalStealthUI2D ui;
    public Transform visual;
    public Animator playerAnimator;
    public string talkIdleState = "Base Layer.MVP_Idle";
    public MonoBehaviour[] controls;
    public float talkRadius = 3.5f;
    public bool speakAutomaticallyOnce = true;
    [TextArea(2, 5)] public string[] dialogue = {
        "N-no hagas ruido... Él escucha incluso detrás de las piedras.",
        "Cuando el ojo se cierre, avanza. Si corres, saltas o usas dash, lo despertarás antes.",
        "Cuando lo abra, quédate completamente detrás de una roca. No intentes ganarle corriendo... siempre estará mirándote.",
        "Los escalones rotos llevan arriba. Espera entre los refugios. Yo... yo no puedo ir contigo."
    };
    private bool spoken, locked;
    private float talkAvailableAt;
    private readonly List<MonoBehaviour> previous = new List<MonoBehaviour>();
    private readonly List<bool> enabledBefore = new List<bool>();
    private RigidbodyConstraints2D constraints;
    private Vector3 visualOrigin;
    private void Awake()
    {
        if (visual != null) visualOrigin = visual.localPosition;
        if (playerAnimator == null && player != null) playerAnimator = player.GetComponentInChildren<Animator>();
    }
    private void OnEnable() { if (health != null) health.OnHealthChanged += HealthChanged; }
    private void OnDisable()
    {
        if (health != null) health.OnHealthChanged -= HealthChanged;
        if (ui != null && locked) ui.CloseDialogue();
        Release();
    }
    private void HealthChanged(int current, int max)
    {
        if (current <= 0 && locked)
        { if (ui != null) ui.CloseDialogue(); Release(); }
    }
    private void Update()
    {
        if (visual != null)
        {
            visual.localPosition = visualOrigin + Vector3.right * Mathf.Sin(Time.time * 17f) * .014f;
            visual.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 1.8f) * .8f);
        }
        if (player == null || health == null || health.IsDead || ui == null || !ui.isActiveAndEnabled || Time.timeScale <= 0f) return;
        bool near = Vector2.Distance(player.position, transform.position) <= talkRadius;
        ui.SetTalkHint(near && !locked);
        if (locked || ui.IsDialogueOpen || !near || Time.unscaledTime < talkAvailableAt || dialogue == null || dialogue.Length == 0) return;
        var move = player.GetComponent<PlayerMovement>();
        if (move != null && (!move.isActiveAndEnabled || !move.IsGrounded)) return;
        if (!(speakAutomaticallyOnce && !spoken) && !InfernalStealthUI2D.PressedTalk()) return;
        spoken = true; Lock(); ui.OpenDialogue(dialogue, Release);
    }
    private void Lock()
    {
        locked = true;
        foreach (var soul in player.GetComponentsInChildren<PlayerSoulAbsorption>(true))
            if (soul.enabled) { previous.Add(soul); enabledBefore.Add(true); soul.enabled = false; }
        // End dash before taking movement snapshots.
        var dash = player.GetComponent<PlayerDash>();
        if (dash != null) { previous.Add(dash); enabledBefore.Add(dash.enabled); dash.enabled = false; }
        if (controls != null)
            foreach (var c in controls)
                if (c != null && !previous.Contains(c))
                { previous.Add(c); enabledBefore.Add(c.enabled); c.enabled = false; }
        SetTalkingPose();
        constraints = player.constraints; player.linearVelocity = Vector2.zero; player.constraints = RigidbodyConstraints2D.FreezeAll;
    }
    private void SetTalkingPose()
    {
        if (playerAnimator == null || !playerAnimator.isActiveAndEnabled || playerAnimator.runtimeAnimatorController == null) return;
        foreach (var parameter in playerAnimator.parameters)
        {
            if (parameter.type == AnimatorControllerParameterType.Bool &&
                (parameter.name == "Walking" || parameter.name == "MVP_Running" || parameter.name == "IsJumping"))
                playerAnimator.SetBool(parameter.nameHash, false);
            else if (parameter.type == AnimatorControllerParameterType.Trigger &&
                (parameter.name == "Dash" || parameter.name == "MVP_Attack_01" || parameter.name == "MVP_Attack_02" || parameter.name == "MVP_Special"))
                playerAnimator.ResetTrigger(parameter.nameHash);
        }
        if (!string.IsNullOrWhiteSpace(talkIdleState))
        {
            int idle = Animator.StringToHash(talkIdleState);
            if (playerAnimator.HasState(0, idle))
            { playerAnimator.Play(idle, 0, 0f); playerAnimator.Update(0f); }
        }
    }
    private void Release()
    {
        if (!locked) return;
        locked = false;
        talkAvailableAt = Time.unscaledTime + .35f;
        if (player != null) { player.constraints = constraints; player.linearVelocity = Vector2.zero; }
        for (int i = 0; i < previous.Count; i++) if (previous[i] != null) previous[i].enabled = enabledBefore[i];
        previous.Clear(); enabledBefore.Clear();
    }
}
