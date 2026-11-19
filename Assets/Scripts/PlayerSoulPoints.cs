using UnityEngine;

public sealed class PlayerSoulPoints : MonoBehaviour
{
    [SerializeField, Min(0)] private int points;

    public int Points => points;

    // Connect from PlayerSoulAbsorption through Dynamic int.
    public void AddPoints(int amount)
    {
        if (amount <= 0)
            return;

        points += Mathf.Min(amount, int.MaxValue - points);
    }

    // Called by the upgrade menu after checking the upgrade is available.
    public bool TrySpendPoints(int cost)
    {
        if (cost < 0 || points < cost)
            return false;

        points -= cost;
        return true;
    }
}
