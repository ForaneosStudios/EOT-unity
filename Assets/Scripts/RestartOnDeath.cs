using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// Script temporal

[RequireComponent(typeof(Health))]
public class RestartOnDeath : MonoBehaviour
{
    [SerializeField] private float restartDelay = 1f;
    [SerializeField] private Behaviour[] disableOnDeath;

    private Health health;

    private void Awake()
    {
        health = GetComponent<Health>();
    }

    private void OnEnable()
    {
        health.OnDeath += HandleDeath;
    }

    private void OnDisable()
    {
        health.OnDeath -= HandleDeath;
    }

    private void HandleDeath()
    {
        // Stop player input so the character can't move while dead
        foreach (Behaviour component in disableOnDeath)
        {
            if (component != null)
            {
                component.enabled = false;
            }
        }

        StartCoroutine(RestartAfterDelay());
    }

    private IEnumerator RestartAfterDelay()
    {
        yield return new WaitForSeconds(restartDelay);
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }
}