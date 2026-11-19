using System.Collections.Generic;
using UnityEngine;

public sealed class WallContactDebug : MonoBehaviour
{
    private readonly HashSet<Collider2D> reported = new();

    private void OnCollisionStay2D(Collision2D collision)
    {
        for (int i = 0; i < collision.contactCount; i++)
        {
            Vector2 normal = collision.GetContact(i).normal;
            if (Mathf.Abs(normal.x) < 0.7f)
                continue;

            Collider2D hit = collision.collider;
            if (reported.Add(hit))
                Debug.Log($"Choque lateral con: {hit.name}", hit.gameObject);

            break;
        }
    }
}