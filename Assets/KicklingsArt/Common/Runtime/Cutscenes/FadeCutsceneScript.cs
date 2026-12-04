using System;
using UnityEngine.UI;
using UnityEngine;

public class FadeCutsceneScript : MonoBehaviour
{
    [SerializeField] private CanvasGroup screenOverlay;
    [SerializeField] private Image screenImage;

    private bool isFading = false;
    private CutsceneFadeProgress fadeProgress;
    private int activeExecutionToken;

    public static event Action<int> PlayScreenEffectFinished;

    private void OnEnable()
    {
        CutsceneBuilder.ExecutePlayScreenEffect += PlayScreenEffect;
    }

    private void OnDisable()
    {
        CutsceneBuilder.ExecutePlayScreenEffect -= PlayScreenEffect;
        isFading = false;
        activeExecutionToken = 0;
    }

    public static FadeCutsceneScript Instance;
    void Awake() => Instance = this;
    public static void FadeForSkipScene(int _)
    {
        Instance?.PlayScreenEffect(
            -1,
            CutsceneFadeResolver.CreateLegacy(
                Color.black,
                0.5f,
                1.0f));
    }

    private void PlayScreenEffect(int executionToken, CutsceneFadeRequest request)
    {
        activeExecutionToken = executionToken;
        screenImage.color = request.OverlayColor;
        fadeProgress = new CutsceneFadeProgress(request, screenOverlay.alpha);
        isFading = true;
    }

    private void Update()
    {
        if (!isFading)
            return;

        var completedThisFrame = fadeProgress.Advance(Time.deltaTime);
        screenOverlay.alpha = fadeProgress.CurrentAlpha;

        if (!completedThisFrame)
            return;

        isFading = false;
        var completedExecutionToken = activeExecutionToken;
        activeExecutionToken = 0;
        PlayScreenEffectFinished?.Invoke(completedExecutionToken);
    }
}
