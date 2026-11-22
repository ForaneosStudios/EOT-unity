using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class ColiseumPlayerLock2D : MonoBehaviour
{
    public Rigidbody2D player;
    public Health health;
    public Animator animator;
    private readonly List<MonoBehaviour> controls = new List<MonoBehaviour>();
    private readonly List<bool> states = new List<bool>();
    private RigidbodyConstraints2D constraints;
    public bool IsLocked { get; private set; }
    private void OnEnable() { if (health != null) health.OnHealthChanged += Changed; }
    private void Changed(int current, int maximum) { if (current <= 0) Release(); }
    private void Remember(MonoBehaviour c)
    {
        if (c == null || controls.Contains(c)) return;
        controls.Add(c); states.Add(c.enabled); c.enabled = false;
    }
    public void Acquire()
    {
        if (IsLocked || player == null || (health != null && health.IsDead)) return;
        // Ability cancellation can re-enable movement. Snapshot movement last.
        foreach (var c in player.GetComponentsInChildren<PlayerSoulAbsorption>(true)) Remember(c);
        foreach (var c in player.GetComponentsInChildren<PlayerParalysisCast>(true)) Remember(c);
        foreach (var c in player.GetComponentsInChildren<PlayerDash>(true)) Remember(c);
        foreach (var c in player.GetComponentsInChildren<PlayerAttack>(true)) Remember(c);
        foreach (var c in player.GetComponentsInChildren<PlayerMovement>(true)) Remember(c);
        constraints = player.constraints; IsLocked = true;
        player.linearVelocity = Vector2.zero; player.constraints = RigidbodyConstraints2D.FreezeAll;
        if (animator == null) return;
        foreach (var p in animator.parameters)
        {
            if (p.type == AnimatorControllerParameterType.Trigger) animator.ResetTrigger(p.nameHash);
            if (p.type == AnimatorControllerParameterType.Bool && (p.name == "Walking" || p.name == "MVP_Running" || p.name == "IsJumping")) animator.SetBool(p.nameHash, false);
        }
        int idle = Animator.StringToHash("Base Layer.MVP_Idle");
        if (animator.HasState(0, idle)) animator.Play(idle, 0, 0f);
    }
    public void Release()
    {
        if (!IsLocked) return;
        IsLocked = false;
        if (player != null) { player.constraints = constraints; player.linearVelocity = Vector2.zero; }
        for (int i = 0; i < controls.Count; i++) if (controls[i] != null) controls[i].enabled = states[i];
        controls.Clear(); states.Clear();
    }
    private void OnDisable() { if (health != null) health.OnHealthChanged -= Changed; Release(); }
}
