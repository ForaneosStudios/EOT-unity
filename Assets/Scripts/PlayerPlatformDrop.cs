using System.Collections.Generic;
using UnityEngine;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody2D))]
public sealed class PlayerPlatformDrop : MonoBehaviour
{
    private const float TopTolerance = 0.15f;
    private const float Clearance = 0.02f;

    private readonly List<Collider2D> contacts = new();
    private readonly List<Collider2D> playerColliders = new();
    private readonly List<(Collider2D player, Collider2D platform)> ignoredPairs = new();
    private Rigidbody2D body;
    private bool dropRequested;

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
    }

    private void Update()
    {
#if ENABLE_INPUT_SYSTEM
        bool pressed = Keyboard.current?.sKey.wasPressedThisFrame == true;
#else
        bool pressed = Input.GetKeyDown(KeyCode.S);
#endif
        dropRequested |= pressed && Time.timeScale > 0f;
    }

    private void FixedUpdate()
    {
        RestoreClearedPairs();

        if (!dropRequested)
            return;

        dropRequested = false;
        if (body.linearVelocity.y > 0.1f)
            return;

        body.GetContacts(contacts);
        GetComponentsInChildren(false, playerColliders);
        bool startedDrop = false;

        foreach (Collider2D platform in contacts)
        {
            if (!platform.usedByEffector ||
                !platform.TryGetComponent(out PlatformEffector2D effector) ||
                !effector.isActiveAndEnabled || !effector.useOneWay ||
                !HasPlayerColliderOnTop(platform))
                continue;

            foreach (Collider2D player in playerColliders)
            {
                if (!IsSolidPlayerCollider(player) ||
                    Physics2D.GetIgnoreCollision(player, platform))
                    continue;

                Physics2D.IgnoreCollision(player, platform, true);
                ignoredPairs.Add((player, platform));
                startedDrop = true;
            }
        }

        if (startedDrop)
        {
            Vector2 velocity = body.linearVelocity;
            velocity.y = Mathf.Min(velocity.y, -2f);
            body.linearVelocity = velocity;
        }
    }

    private bool HasPlayerColliderOnTop(Collider2D platform)
    {
        float surfaceY = platform.bounds.max.y;
        foreach (Collider2D player in playerColliders)
        {
            if (IsSolidPlayerCollider(player) && player.IsTouching(platform) &&
                Mathf.Abs(player.bounds.min.y - surfaceY) <= TopTolerance)
                return true;
        }

        return false;
    }

    private bool IsSolidPlayerCollider(Collider2D player)
    {
        return player.isActiveAndEnabled && !player.isTrigger &&
               player.attachedRigidbody == body;
    }

    private void RestoreClearedPairs()
    {
        for (int i = ignoredPairs.Count - 1; i >= 0; i--)
        {
            var (player, platform) = ignoredPairs[i];
            if (player && platform && player.isActiveAndEnabled && platform.isActiveAndEnabled)
            {
                Bounds playerBounds = player.bounds;
                Bounds platformBounds = platform.bounds;
                bool pastPlatform = playerBounds.max.y < platformBounds.min.y - Clearance ||
                                    playerBounds.max.x < platformBounds.min.x ||
                                    playerBounds.min.x > platformBounds.max.x ||
                                    playerBounds.min.y > platformBounds.max.y + TopTolerance;
                if (!pastPlatform)
                    continue;

                Physics2D.IgnoreCollision(player, platform, false);
            }

            ignoredPairs.RemoveAt(i);
        }
    }

    private void OnDisable()
    {
        foreach (var (player, platform) in ignoredPairs)
        {
            if (player && platform && player.isActiveAndEnabled && platform.isActiveAndEnabled)
                Physics2D.IgnoreCollision(player, platform, false);
        }

        ignoredPairs.Clear();
        dropRequested = false;
    }
}
