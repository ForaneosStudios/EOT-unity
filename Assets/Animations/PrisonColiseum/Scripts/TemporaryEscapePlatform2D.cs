using UnityEngine;

// Stable class/meta: upgrades the previous line/spike trap in existing scenes.
public sealed class TemporaryEscapePlatform2D : MonoBehaviour
{
    public PrisonColiseum2D arena;
    public float standSeconds = 2.5f, returnSeconds = 3f;
    public float warningSeconds = 1f;
    public int damage = 1;
    public AudioClip warningSound, strikeSound, impactSound;
    public Sprite[] gunFrames, fireFrames, impactFrames;
    public LayerMask projectileCollisionMask;
    [Header("Ceiling Launcher Pattern")]
    [Range(1, 3)] public int launcherCount = 3;
    [Min(1f)] public float launcherSpacing = 2.4f;
    [Min(.5f)] public float launcherWidth = 2.2f;
    private Collider2D surface;
    private SpriteRenderer gun;
    private SpriteRenderer[] sideGuns;
    private AudioSource sound;
    private float exposure, clock;
    private Vector3 gunHome;
    private enum Phase { Idle, Emerging, Charge, Recoil, Retract, Cooldown }
    private Phase phase;
    private void Awake()
    {
        surface = GetComponent<Collider2D>();
        if (arena == null) arena = GetComponentInParent<PrisonColiseum2D>();
        var drawing = GetComponentInChildren<SpriteRenderer>();
        var g = new GameObject("InfernalCeilingLauncher"); g.transform.SetParent(transform, false);
        gun = g.AddComponent<SpriteRenderer>(); gun.sortingOrder = 42;
        if (drawing != null) gun.sortingLayerID = drawing.sortingLayerID;
        gun.enabled = false;
        sideGuns = new SpriteRenderer[Mathf.Clamp(launcherCount, 1, 3) - 1];
        for (int i = 0; i < sideGuns.Length; i++)
        {
            var extra = new GameObject(i == 0 ? "CeilingLauncher_Left" : "CeilingLauncher_Right");
            extra.transform.SetParent(transform, false);
            sideGuns[i] = extra.AddComponent<SpriteRenderer>();
            sideGuns[i].sortingLayerID = gun.sortingLayerID; sideGuns[i].sortingOrder = gun.sortingOrder;
            sideGuns[i].enabled = false;
        }
        sound = gameObject.AddComponent<AudioSource>(); sound.playOnAwake = false; sound.spatialBlend = 0f;
    }
    private void Update()
    {
        if (arena != null && arena.IsDeathPresentationHeld) return;
        if (arena == null || !arena.IsFighting || arena.playerHealth == null || arena.playerHealth.IsDead)
        { Cancel(); return; }
        if (Time.timeScale <= 0f) return;
        if (gunFrames == null || gunFrames.Length < 4 || fireFrames == null || fireFrames.Length == 0 || impactFrames == null || impactFrames.Length == 0) return;
        float dt = Time.deltaTime;
        if (phase == Phase.Idle)
        {
            bool onTop = false;
            if (surface != null && surface.enabled && arena.playerCollider != null)
            {
                Bounds player = arena.playerCollider.bounds, top = surface.bounds;
                onTop = player.max.x > top.min.x && player.min.x < top.max.x
                    && player.min.y >= top.max.y - .2f && player.min.y <= top.max.y + .25f;
            }
            exposure = onTop ? exposure + dt : Mathf.Max(0f, exposure - dt * .5f);
            if (exposure >= Mathf.Max(.5f, standSeconds))
            {
                // Lock position once. There is no crosshair or line on the floor.
                gunHome = new Vector3(arena.player.position.x, arena.playerCollider.bounds.max.y + 3.5f, 0f);
                phase = Phase.Emerging; clock = .35f; exposure = 0f;
                gun.color = Color.white; gun.enabled = true; SetGunFrame(0);
                if (arena.visibility != null && arena.visibility.unlitMaterial != null)
                {
                    ColiseumSpriteMaterial2D.Bind(gun, arena.visibility.unlitMaterial);
                    foreach (var side in sideGuns) ColiseumSpriteMaterial2D.Bind(side, arena.visibility.unlitMaterial);
                }
                gun.transform.position = gunHome + Vector3.up * 1.2f;
            }
            return;
        }
        clock -= dt;
        if (phase == Phase.Emerging)
        {
            gun.transform.position = Vector3.Lerp(gunHome + Vector3.up * 1.2f, gunHome, Mathf.Clamp01(1f - clock / .35f));
            if (clock <= 0f)
            {
                phase = Phase.Charge; clock = Mathf.Max(.5f, warningSeconds);
                if (warningSound != null) sound.PlayOneShot(warningSound, .4f);
            }
        }
        else if (phase == Phase.Charge)
        {
            SetGunFrame(Mathf.Min(2, Mathf.FloorToInt((1f - clock / Mathf.Max(.5f, warningSeconds)) * 3f)));
            if (clock <= 0f)
            {
                SetGunFrame(3); Fire(); phase = Phase.Recoil; clock = .25f;
            }
        }
        else if (phase == Phase.Recoil)
        {
            gun.transform.position = gunHome + Vector3.up * (.15f * Mathf.Sin(Mathf.Clamp01(1f - clock / .25f) * Mathf.PI));
            if (clock <= 0f) { phase = Phase.Retract; clock = .35f; }
        }
        else if (phase == Phase.Retract)
        {
            float t = Mathf.Clamp01(1f - clock / .35f);
            gun.transform.position = gunHome + Vector3.up * (1.2f * t); gun.color = new Color(1f, 1f, 1f, 1f - t);
            if (clock <= 0f) { gun.enabled = false; phase = Phase.Cooldown; clock = Mathf.Max(.5f, returnSeconds); }
        }
        else if (clock <= 0f) { phase = Phase.Idle; exposure = 0f; }
    }
    private void SetGunFrame(int index)
    {
        Sprite frame = gunFrames[Mathf.Clamp(index, 0, gunFrames.Length - 1)];
        if (frame == null) return;
        gun.sprite = frame;
        float scale = Mathf.Max(.5f, launcherWidth) / Mathf.Max(.01f, frame.bounds.size.x);
        Vector3 parentScale = transform.lossyScale;
        gun.transform.localScale = new Vector3(scale / Mathf.Max(.001f, Mathf.Abs(parentScale.x)),
            scale / Mathf.Max(.001f, Mathf.Abs(parentScale.y)), 1f);
    }
    private void LateUpdate()
    {
        if (gun == null || sideGuns == null) return;
        for (int i = 0; i < sideGuns.Length; i++)
        {
            var side = sideGuns[i]; if (side == null) continue;
            side.sprite = gun.sprite; side.color = gun.color; side.enabled = gun.enabled;
            side.transform.localScale = gun.transform.localScale;
            side.transform.position = gun.transform.position + Vector3.right * (i == 0 ? -launcherSpacing : launcherSpacing);
        }
    }
    private void Fire()
    {
        int count = sideGuns != null ? sideGuns.Length + 1 : 1;
        float muzzleY = gun.bounds.min.y - .05f;
        for (int i = 0; i < count; i++)
        {
            float offset = i == 0 ? 0f : i == 1 ? -launcherSpacing : launcherSpacing;
            var shotObject = new GameObject("InfernalTrapFireball_" + i);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(shotObject, gameObject.scene);
            if (arena.projectileContainer != null) shotObject.transform.SetParent(arena.projectileContainer, true);
            shotObject.transform.position = new Vector3(gunHome.x + offset, muzzleY, gunHome.z);
            var shot = shotObject.AddComponent<CeilingFireball2D>();
            shot.Initialize(arena, fireFrames, impactFrames, gun.sharedMaterial, gun.sortingLayerID, damage, projectileCollisionMask, impactSound);
        }
        if (strikeSound != null) sound.PlayOneShot(strikeSound, .5f);
    }
    private void Cancel()
    {
        exposure = clock = 0f; phase = Phase.Idle;
        if (gun != null) gun.enabled = false;
        if (sideGuns != null) foreach (var side in sideGuns) if (side != null) side.enabled = false;
        if (sound != null) sound.Stop();
    }
    private void OnDisable() { Cancel(); }
    private void OnDestroy()
    {
        if (gun != null) Destroy(gun.gameObject);
        if (sideGuns != null) foreach (var side in sideGuns) if (side != null) Destroy(side.gameObject);
        if (sound != null) Destroy(sound);
    }
}
