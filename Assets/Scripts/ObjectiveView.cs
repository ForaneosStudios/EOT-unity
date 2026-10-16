using TMPro;
using UnityEngine;

public class ObjectiveView : MonoBehaviour
{
    [SerializeField] private LevelGoal levelGoal;
    [SerializeField] private TMP_Text objectiveText;
    [SerializeField] private string currentObjective = "Objetivo: llega al final del camino";
    [SerializeField] private string completedObjective = "Objetivo cumplido";

    private void Awake()
    {
        if (levelGoal == null || objectiveText == null)
        {
            Debug.LogError($"{name}: ObjectiveView is missing a reference.", this);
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

    private void Start()
    {
        if (objectiveText != null)
        {
            objectiveText.text = currentObjective;
        }
    }

    private void HandleGoalReached()
    {
        if (objectiveText != null)
        {
            objectiveText.text = completedObjective;
        }
    }
}