using UnityEngine;

public class EnemyClawAnimation : MonoBehaviour
{
    private EnemyPatrol patrol;

    private void Awake()
    {
        patrol = GetComponentInParent<EnemyPatrol>();
    }

    public void OnClawImpact()
    {
        if (patrol != null)
            patrol.ApplyClawHit();
    }

    public void OnBiteLaunch()
    {
        if (patrol != null)
            patrol.BeginBiteLunge();
    }

    public void OnBiteImpact()
    {
        if (patrol != null)
            patrol.ApplyBiteHit();
    }
}
