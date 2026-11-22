using UnityEngine;

public sealed class InfernalDoorLinkData : MonoBehaviour
{
    public DoorPassage incomingDoor;
    public DoorPassage exitDoor;
    public Transform previousDestination;
    public GameObject presentationRoot;
    public CanvasGroup fade;
    public CanvasGroup exitHint;
    public RectTransform exitHintRect;
    public Transform exitHintAnchor;
}
