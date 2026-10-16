using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public class VictoryPanel : MonoBehaviour
{
    [SerializeField] private LevelGoal levelGoal;
    [SerializeField] private GameObject panelRoot;
    [SerializeField] private TMP_Text summaryText;

    [Header("Summary Sources")]
    [SerializeField] private PlayerSouls playerSouls;
    [SerializeField] private AttemptCounter attemptCounter;

    private void Awake()
    {
        if (levelGoal == null || panelRoot == null)
        {
            Debug.LogError($"{name}: VictoryPanel is missing a reference.", this);
        }

        if (panelRoot != null)
        {
            panelRoot.SetActive(false);
        }
    }

    private void OnEnable()
    {
        if (levelGoal != null)
        {
            levelGoal.OnGoalReached += HandleGoalReached;
        }
    }

    private void OnDisable()
    {
        if (levelGoal != null)
        {
            levelGoal.OnGoalReached -= HandleGoalReached;
        }
    }

    private void HandleGoalReached()
    {
        if (summaryText != null)
        {
            int souls = playerSouls != null ? playerSouls.CurrentSouls : 0;
            int attempts = attemptCounter != null ? attemptCounter.CurrentAttempt : 1;
            summaryText.text = $"Almas: {souls}\nIntentos: {attempts}";
        }

        panelRoot.SetActive(true);

        // Freeze gameplay; UI buttons keep working with time scale 0
        Time.timeScale = 0f;
    }

    // Called by the restart button's OnClick
    public void RestartChapter()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }
}