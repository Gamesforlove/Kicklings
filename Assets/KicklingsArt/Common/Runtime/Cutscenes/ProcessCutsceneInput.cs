using UnityEngine;
using System.Collections;

public class ProcessCutsceneInput : MonoBehaviour
{
    private Coroutine inputLoop;

    private void OnEnable()
    {
        inputLoop = StartCoroutine(ProcessInputs());
    }

    private void OnDisable()
    {
        if (inputLoop != null)
            StopCoroutine(inputLoop);
        inputLoop = null;
    }

    public float initialDelay;
    public TextboxTextAnimation textAnimation;
    IEnumerator ProcessInputs()
    {
        if (initialDelay > 0f)
            yield return new WaitForSeconds(initialDelay);

        while(true)
        {
            yield return new WaitUntil(() =>
                Input.anyKeyDown && textAnimation != null && textAnimation.CanReceiveInput);
            textAnimation.ReceivedInputCallback();

            const float cooldown = 0.3f;
            yield return new WaitForSeconds(cooldown);
        }
    }
}
