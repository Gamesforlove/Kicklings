using UnityEngine;
using UnityEngine.UI;

public class SkipButton : MonoBehaviour
{
    public GameObject button;
    public static SkipButton Instance;
    private Button buttonComponent;

    void Awake()
    {
        Instance = this;
        if (button != null)
            buttonComponent = button.GetComponent<Button>() ??
                button.GetComponentInChildren<Button>(true);
    }

    public void HideButton()
    {
        button?.SetActive(false);
    }

    public void SetInteractable(bool interactable)
    {
        if (buttonComponent == null && button != null)
            buttonComponent = button.GetComponent<Button>() ??
                button.GetComponentInChildren<Button>(true);

        if (buttonComponent != null)
            buttonComponent.interactable = interactable;
    }
}
