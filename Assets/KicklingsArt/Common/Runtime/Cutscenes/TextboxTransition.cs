using System.Collections;
using UnityEngine;

public class TextboxTransition : MonoBehaviour
{
    [SerializeField] private AnimationCurve scaleUpCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    [SerializeField] private AnimationCurve scaleDownCurve = AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);

    private int transitionVersion;

    // Transitions are started by TextboxTextAnimation, so stopping coroutines on this
    // component alone would not cancel them. Superseded versions must never write scale.
    public void CancelTransition()
    {
        unchecked { transitionVersion++; }
    }

    private void OnDisable()
    {
        CancelTransition();
    }

    public IEnumerator ScaleUp(float duration, float scale)
    {
        return AnimateScale(duration, scale, scaleUpCurve);
    }

    public IEnumerator ScaleDown(float duration, float scale, GameObject targetObject)
    {
        return AnimateScale(duration, scale, scaleDownCurve);
    }

    private IEnumerator AnimateScale(float duration, float scale, AnimationCurve curve)
    {
        CancelTransition();
        var version = transitionVersion;
        var startScale = transform.localScale;
        var endScale = Vector3.one * scale;
        var elapsed = 0f;
        var curveStart = curve != null ? curve.Evaluate(0f) : 0f;
        var curveRange = curve != null ? curve.Evaluate(1f) - curveStart : 0f;

        while (elapsed < duration)
        {
            if (version != transitionVersion || !isActiveAndEnabled)
                yield break;

            var progress = elapsed / duration;
            // Scenes use rising close curves; the default close curve falls from 1 to 0.
            // Normalize either direction so a replacement always begins at its current scale.
            var t = curve != null && !Mathf.Approximately(curveRange, 0f)
                ? (curve.Evaluate(progress) - curveStart) / curveRange
                : progress;
            transform.localScale = Vector3.Lerp(startScale, endScale, t);
            elapsed += Time.deltaTime;
            yield return null;
        }

        if (version == transitionVersion && isActiveAndEnabled)
            transform.localScale = endScale;
    }
}
