using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed class CutsceneExecutionTracker
{
    private int nextToken;

    public int ActiveToken { get; private set; }
    public bool HasActiveAction { get; private set; }
    public TempCutsceneData.CutsceneAction ActiveAction { get; private set; }
    public bool IsActorAnimationPlaying =>
        IsCurrent(ActiveToken, TempCutsceneData.CutsceneAction.PlayActorAnimation);

    public int Begin(TempCutsceneData.CutsceneAction action)
    {
        ActiveToken = GetNextToken();
        ActiveAction = action;
        HasActiveAction = true;
        return ActiveToken;
    }

    public bool IsCurrent(int token, TempCutsceneData.CutsceneAction action)
    {
        return HasActiveAction && ActiveToken == token && ActiveAction == action;
    }

    public bool IsActive(int token)
    {
        return HasActiveAction && ActiveToken == token;
    }

    public bool CanAcceptDialogueInput(int token)
    {
        return IsCurrent(token, TempCutsceneData.CutsceneAction.ShowDialogue);
    }

    public bool TryComplete(int token, TempCutsceneData.CutsceneAction action)
    {
        if (!IsCurrent(token, action))
            return false;

        HasActiveAction = false;
        return true;
    }

    public void Invalidate()
    {
        ActiveToken = GetNextToken();
        HasActiveAction = false;
    }

    private int GetNextToken()
    {
        unchecked
        {
            nextToken++;
            if (nextToken == 0)
                nextToken++;
        }

        return nextToken;
    }
}

public readonly struct CutsceneAnimationRequest
{
    public CutsceneAnimationRequest(int executionToken, AnimationClip[] clips)
    {
        ExecutionToken = executionToken;
        Clips = clips ?? Array.Empty<AnimationClip>();
    }

    public int ExecutionToken { get; }
    public AnimationClip[] Clips { get; }
}

public class CutsceneBuilder : MonoBehaviour
{
    #region Inspector / Reference Variables

    [SerializeField] private BackgroundPrefabData cutsceneBackgrounds;
    [SerializeField] private List<GameObject> cutsceneActors = new List<GameObject>();
    [SerializeField] private GameObject dialogueTextbox;
    [SerializeField] private DialogueSequence dialogue;
    [SerializeField] private AudioSource soundEffectsSource;
    [SerializeField] private CutscenePlaybackContext playbackContext;

    #endregion

    #region Cutscene Action State

    public static CutsceneBuilder ActiveInstance { get; private set; }

    public static event Action<
        int,
        List<string>,
        string,
        AnimationClip[],
        Color,
        CutsceneDialogueVoice> ExecuteDialogue;
    public static event Action<int, CutsceneFadeRequest> ExecutePlayScreenEffect;
    public static event Action<CutsceneAnimationRequest> ExecutePlayActorAnimation;
    public event Action CutsceneStarted;
    public event Action CutsceneEnded;

    // Retained for source compatibility with older scene-side debugging code.
    public static int continuousAnimationCount = 0;

    private readonly CutsceneExecutionTracker executionTracker = new CutsceneExecutionTracker();
    private readonly HashSet<AnimationHandler> startedAnimationHandlers =
        new HashSet<AnimationHandler>();
    private readonly HashSet<AnimationHandler> completedAnimationHandlers =
        new HashSet<AnimationHandler>();
    private readonly HashSet<AnimationClip> startedAnimationClips =
        new HashSet<AnimationClip>();

    private List<TempCutsceneData> cutsceneSequence;
    private int cutsceneSequenceIndex;
    private bool isDispatchingAnimationRequest;
    private bool sequenceFinished;

    public bool IsActorAnimationPlaying => executionTracker.IsActorAnimationPlaying;
    public bool IsSequenceFinished => sequenceFinished;

    public string FormatDialogue(string text)
    {
        text = CutscenePlaybackContext.FormatText(text);
        return playbackContext != null ? playbackContext.FormatDialogue(text) : text;
    }

    public bool IsActorAnimationActive(int executionToken)
    {
        return executionTracker.IsCurrent(executionToken, TempCutsceneData.CutsceneAction.PlayActorAnimation);
    }

    public bool CanAcceptDialogueInput(int executionToken)
    {
        return executionTracker.CanAcceptDialogueInput(executionToken);
    }

    #endregion

    #region Executing Cutscene Actions

    public void InitiateCutsceneAction()
    {
        if (sequenceFinished || executionTracker.HasActiveAction)
            return;

        if (cutsceneSequence == null || cutsceneSequence.Count == 0)
            return;

        if (cutsceneSequenceIndex >= cutsceneSequence.Count)
        {
            FinishSequence();
            return;
        }
        CutsceneStarted?.Invoke();
        CancelPendingActionSound();
        ResetAnimationTracking();

        var action = cutsceneSequence[cutsceneSequenceIndex];
        cutsceneSequenceIndex++;
        var executionToken = executionTracker.Begin(action.cutsceneAction);
        RefreshSkipButtonState();
        if (action.cutsceneAction == TempCutsceneData.CutsceneAction.ShowDialogue &&
            (action.dialogueGroup == null || action.dialogueGroup.Count == 0))
        {
            Debug.LogWarning("Show Dialogue has no dialogue lines. The cutscene will continue.", this);
            StartCoroutine(CompleteActionNextFrame(executionToken, action.cutsceneAction));
            return;
        }
        StartActionSound(action, executionToken);

        switch (action.cutsceneAction)
        {
            case TempCutsceneData.CutsceneAction.ShowDialogue:
            {
                var presentation = CutsceneDialoguePresentationResolver.Resolve(action);
                ExecuteDialogue?.Invoke(
                    executionToken,
                    action.dialogueGroup,
                    presentation.SpeakerName,
                    action.dialogueAnimations,
                    presentation.NameplateColor,
                    presentation.Voice);
                break;
            }

            case TempCutsceneData.CutsceneAction.PlayActorAnimation:
                DispatchActorAnimations(action.animationClips, executionToken);
                break;

            case TempCutsceneData.CutsceneAction.PlayScreenEffect:
                ExecutePlayScreenEffect?.Invoke(
                    executionToken,
                    CutsceneFadeResolver.Resolve(action));
                break;

            case TempCutsceneData.CutsceneAction.ChangeMusic:
                StartMusicAction(action, executionToken);
                break;

            default:
                StartCoroutine(CompleteActionNextFrame(executionToken, action.cutsceneAction));
                break;
        }
    }

    public void SkipCutscene()
    {
        if (IsActorAnimationPlaying || sequenceFinished || cutsceneSequence == null)
            return;

        CancelPendingActionSound();
        CancelMusic();
        StopAllCoroutines();
        executionTracker.Invalidate();
        ResetAnimationTracking();
        cutsceneSequenceIndex = cutsceneSequence.Count;
        FinishSequence(true);
        FadeCutsceneScript.FadeForSkipScene(cutsceneSequenceIndex);
    }

    private void HandleDialogueClosed(int executionToken)
    {
        CompleteAction(executionToken, TempCutsceneData.CutsceneAction.ShowDialogue);
    }

    private void HandleScreenEffectFinished(int executionToken)
    {
        CompleteAction(executionToken, TempCutsceneData.CutsceneAction.PlayScreenEffect);
    }

    private void HandleAnimationStarted(
        int executionToken,
        AnimationHandler handler,
        AnimationClip clip)
    {
        if (!executionTracker.IsCurrent(
                executionToken,
                TempCutsceneData.CutsceneAction.PlayActorAnimation) ||
            handler == null ||
            clip == null)
            return;

        startedAnimationClips.Add(clip);
        startedAnimationHandlers.Add(handler);
        continuousAnimationCount = startedAnimationHandlers.Count;
    }

    private void HandleAnimationCompleted(int executionToken, AnimationHandler handler)
    {
        if (!executionTracker.IsCurrent(
                executionToken,
                TempCutsceneData.CutsceneAction.PlayActorAnimation) ||
            handler == null ||
            !startedAnimationHandlers.Contains(handler) ||
            !completedAnimationHandlers.Add(handler))
            return;

        if (isDispatchingAnimationRequest ||
            completedAnimationHandlers.Count < startedAnimationHandlers.Count)
            return;

        CompleteAction(executionToken, TempCutsceneData.CutsceneAction.PlayActorAnimation);
    }

    private void DispatchActorAnimations(AnimationClip[] clips, int executionToken)
    {
        var safeClips = clips ?? Array.Empty<AnimationClip>();
        isDispatchingAnimationRequest = true;
        ExecutePlayActorAnimation?.Invoke(new CutsceneAnimationRequest(
            executionToken,
            safeClips));
        isDispatchingAnimationRequest = false;

        LogUnmatchedAnimationClips(safeClips);

        if (startedAnimationHandlers.Count == 0)
        {
            StartCoroutine(CompleteActionNextFrame(
                executionToken,
                TempCutsceneData.CutsceneAction.PlayActorAnimation));
            return;
        }

        if (completedAnimationHandlers.Count == startedAnimationHandlers.Count)
        {
            CompleteAction(
                executionToken,
                TempCutsceneData.CutsceneAction.PlayActorAnimation);
        }
    }

    private void LogUnmatchedAnimationClips(AnimationClip[] clips)
    {
        var unmatchedNames = new List<string>();
        var seenClips = new HashSet<AnimationClip>();
        foreach (var clip in clips)
        {
            if (clip == null || !seenClips.Add(clip) || startedAnimationClips.Contains(clip))
                continue;

            unmatchedNames.Add(clip.name);
        }

        if (unmatchedNames.Count > 0)
        {
            Debug.LogWarning(
                $"Play Actor Animation could not find an active AnimationHandler with a compatible Animator Controller for: {string.Join(", ", unmatchedNames)}.",
                this);
        }
        else if (startedAnimationHandlers.Count == 0)
        {
            Debug.LogWarning(
                "Play Actor Animation did not contain a valid clip that an active AnimationHandler could play. The cutscene will continue.",
                this);
        }
    }

    private IEnumerator CompleteActionNextFrame(
        int executionToken,
        TempCutsceneData.CutsceneAction action)
    {
        yield return null;
        CompleteAction(executionToken, action);
    }

    private void CompleteAction(
        int executionToken,
        TempCutsceneData.CutsceneAction action)
    {
        if (!executionTracker.TryComplete(executionToken, action))
            return;

        CancelPendingActionSound();
        ResetAnimationTracking();
        RefreshSkipButtonState();
        InitiateCutsceneAction();
    }

    private void ResetAnimationTracking()
    {
        continuousAnimationCount = 0;
        startedAnimationHandlers.Clear();
        completedAnimationHandlers.Clear();
        startedAnimationClips.Clear();
        isDispatchingAnimationRequest = false;
    }

    private void FinishSequence(bool skipped = false)
    {
        if (sequenceFinished)
            return;

        sequenceFinished = true;
        CancelPendingActionSound();
        executionTracker.Invalidate();
        ResetAnimationTracking();
        RefreshSkipButtonState();

        CancelMusic();
        musicTransitionCoroutine = StartCoroutine(TransitionMusic(
            new CutsceneMusicRequest(
                new CutsceneMusicFadeSettings(true, 0f, CutsceneMusicResolver.StopFadeDuration),
                null, 0f, false, 0f, false),
            0));
        if (TournamentCutsceneState.Instance != null)
            TournamentCutsceneState.Instance.CutsceneFinished = true;
        if (!skipped)
            playbackContext?.OnCutsceneFinished();
        CutsceneEnded?.Invoke();
    }

    #endregion

    #region Sound Effects

    private Coroutine actionSoundCoroutine;
    private int actionSoundExecutionToken;
    private AudioSource runtimeSoundEffectsSource;
    private bool warnedAboutBgmAsSoundEffectsSource;

    private void StartActionSound(TempCutsceneData action, int executionToken)
    {
        var request = CutsceneSoundEffectResolver.Resolve(action);
        if (!request.ShouldPlay)
            return;

        actionSoundExecutionToken = executionToken;
        actionSoundCoroutine = StartCoroutine(PlayActionSound(executionToken, request));
    }

    private IEnumerator PlayActionSound(
        int executionToken,
        CutsceneSoundEffectRequest request)
    {
        if (request.Delay > 0f)
            yield return new WaitForSeconds(request.Delay);

        if (!executionTracker.IsActive(executionToken))
        {
            if (actionSoundExecutionToken == executionToken)
                actionSoundCoroutine = null;
            yield break;
        }

        var source = GetSoundEffectsSource();
        if (source != null)
            source.PlayOneShot(request.Clip, request.Volume);

        yield return null;
        if (actionSoundExecutionToken == executionToken)
            actionSoundCoroutine = null;
    }

    private AudioSource GetSoundEffectsSource()
    {
        if (soundEffectsSource != null && !musicSources.Contains(soundEffectsSource))
            return soundEffectsSource;

        if (soundEffectsSource != null && musicSources.Contains(soundEffectsSource) &&
            !warnedAboutBgmAsSoundEffectsSource)
        {
            warnedAboutBgmAsSoundEffectsSource = true;
            Debug.LogWarning(
                "The configured cutscene SFX AudioSource is also the BGM source. A separate runtime-only source will be used instead.",
                this);
        }

        if (runtimeSoundEffectsSource != null)
            return runtimeSoundEffectsSource;

        var soundObject = new GameObject("Cutscene SFX (Runtime)");
        soundObject.transform.SetParent(transform, false);
        runtimeSoundEffectsSource = soundObject.AddComponent<AudioSource>();
        runtimeSoundEffectsSource.playOnAwake = false;
        runtimeSoundEffectsSource.loop = false;
        return runtimeSoundEffectsSource;
    }

    private void CancelPendingActionSound()
    {
        if (actionSoundCoroutine != null)
            StopCoroutine(actionSoundCoroutine);

        actionSoundCoroutine = null;
        actionSoundExecutionToken = 0;
    }

    #endregion

    #region Background Music

    private readonly List<AudioSource> musicSources = new List<AudioSource>();
    private Coroutine pendingMusicCoroutine;
    private Coroutine musicTransitionCoroutine;

    private void StartMusicAction(TempCutsceneData action, int executionToken)
    {
        var request = CutsceneMusicResolver.Resolve(action);
        if (!request.IsValid)
        {
            Debug.LogWarning(
                "Change Music requires an Audio Clip unless it is configured to stop current music only. The current music will continue.",
                this);
            StartCoroutine(CompleteActionNextFrame(
                executionToken,
                TempCutsceneData.CutsceneAction.ChangeMusic));
            return;
        }

        CancelPendingMusic();
        pendingMusicCoroutine = StartCoroutine(ExecuteMusicRequest(request, executionToken));
        if (!request.WaitForCompletion)
        {
            StartCoroutine(CompleteActionNextFrame(
                executionToken,
                TempCutsceneData.CutsceneAction.ChangeMusic));
        }
    }

    private IEnumerator ExecuteMusicRequest(CutsceneMusicRequest request, int executionToken)
    {
        // Yield before completing so the coroutine handle is assigned even for an immediate switch.
        yield return null;
        if (request.Delay > 0f)
            yield return new WaitForSeconds(request.Delay);

        pendingMusicCoroutine = null;
        CancelMusicTransition();
        musicTransitionCoroutine = StartCoroutine(TransitionMusic(request, executionToken));
    }

    private IEnumerator TransitionMusic(CutsceneMusicRequest request, int executionToken)
    {
        // Snapshot every audible source, including an interrupted crossfade. A new request fades
        // them from their current volumes rather than cutting off the older track or resetting it.
        var outgoingSources = new List<AudioSource>();
        var outgoingVolumes = new List<float>();
        foreach (var source in musicSources)
        {
            if (source == null || !source.isPlaying)
                continue;

            outgoingSources.Add(source);
            outgoingVolumes.Add(source.volume);
        }

        var fadeOutDuration = request.Fades.FadeOutDuration;
        if (fadeOutDuration <= 0f)
        {
            foreach (var source in outgoingSources)
                StopMusicSource(source);
            outgoingSources.Clear();
            outgoingVolumes.Clear();
        }

        AudioSource incomingSource = null;
        if (!request.Fades.StopCurrentOnly)
        {
            incomingSource = GetAvailableMusicSource();
            incomingSource.clip = request.Clip;
            incomingSource.loop = request.Loop;
            incomingSource.volume = request.Fades.FadeInDuration > 0f ? 0f : request.Volume;
            incomingSource.Play();
        }

        var fadeInDuration = request.Fades.FadeInDuration;
        var totalDuration = Mathf.Max(
            outgoingSources.Count > 0 ? fadeOutDuration : 0f,
            incomingSource != null ? fadeInDuration : 0f);
        var elapsed = 0f;
        while (elapsed < totalDuration)
        {
            yield return null;
            elapsed = Mathf.Min(totalDuration, elapsed + Time.deltaTime);

            for (var index = 0; index < outgoingSources.Count; index++)
            {
                var source = outgoingSources[index];
                if (source == null || !source.isPlaying)
                    continue;

                source.volume = Mathf.Lerp(
                    outgoingVolumes[index], 0f, Mathf.Clamp01(elapsed / fadeOutDuration));
                if (elapsed >= fadeOutDuration)
                    StopMusicSource(source);
            }

            if (incomingSource != null)
            {
                incomingSource.volume = fadeInDuration <= 0f
                    ? request.Volume
                    : Mathf.Lerp(0f, request.Volume, Mathf.Clamp01(elapsed / fadeInDuration));
            }
        }

        ReleaseUnusedMusicSources();
        // Also keep immediate transitions from completing the action inside StartCoroutine.
        yield return null;
        musicTransitionCoroutine = null;
        if (request.WaitForCompletion)
            CompleteAction(executionToken, TempCutsceneData.CutsceneAction.ChangeMusic);
    }

    private AudioSource GetAvailableMusicSource()
    {
        foreach (var source in musicSources)
        {
            if (source != null && !source.isPlaying)
                return source;
        }

        var musicObject = new GameObject("Cutscene Music (Runtime)");
        musicObject.transform.SetParent(transform, false);
        var newSource = musicObject.AddComponent<AudioSource>();
        newSource.playOnAwake = false;
        newSource.spatialBlend = 0f;
        var template = bgm != null ? bgm : (musicSources.Count > 0 ? musicSources[0] : null);
        if (template != null)
        {
            newSource.outputAudioMixerGroup = template.outputAudioMixerGroup;
            newSource.pitch = template.pitch;
            newSource.mute = template.mute;
            newSource.priority = template.priority;
            newSource.panStereo = template.panStereo;
            newSource.spatialBlend = template.spatialBlend;
            newSource.spatialize = template.spatialize;
            newSource.spatializePostEffects = template.spatializePostEffects;
            newSource.rolloffMode = template.rolloffMode;
            newSource.minDistance = template.minDistance;
            newSource.maxDistance = template.maxDistance;
            newSource.dopplerLevel = template.dopplerLevel;
            newSource.reverbZoneMix = template.reverbZoneMix;
            newSource.bypassEffects = template.bypassEffects;
            newSource.bypassListenerEffects = template.bypassListenerEffects;
            newSource.bypassReverbZones = template.bypassReverbZones;
            newSource.ignoreListenerPause = template.ignoreListenerPause;
            newSource.ignoreListenerVolume = template.ignoreListenerVolume;
        }

        musicSources.Add(newSource);
        return newSource;
    }

    private void ReleaseUnusedMusicSources()
    {
        // Normal crossfades reuse two sources. Rapid interruptions can need extra sources briefly;
        // release those after their fades, retaining the scene source and one runtime spare.
        var keptSpare = false;
        for (var index = musicSources.Count - 1; index >= 0; index--)
        {
            var source = musicSources[index];
            if (source == null)
            {
                musicSources.RemoveAt(index);
                continue;
            }

            if (source == bgm || source.isPlaying)
                continue;
            if (!keptSpare)
            {
                keptSpare = true;
                continue;
            }

            musicSources.RemoveAt(index);
            Destroy(source.gameObject);
        }
    }

    private static void StopMusicSource(AudioSource source)
    {
        if (source == null)
            return;

        source.Stop();
        source.volume = 0f;
    }

    private void CancelPendingMusic()
    {
        if (pendingMusicCoroutine != null)
            StopCoroutine(pendingMusicCoroutine);
        pendingMusicCoroutine = null;
    }

    private void CancelMusicTransition()
    {
        if (musicTransitionCoroutine != null)
            StopCoroutine(musicTransitionCoroutine);
        musicTransitionCoroutine = null;
    }

    private void CancelMusic()
    {
        CancelPendingMusic();
        CancelMusicTransition();
    }

    private IEnumerator StartInitialMusic()
    {
        yield return new WaitForSeconds(0.1f);
        yield return TransitionMusic(
            new CutsceneMusicRequest(
                new CutsceneMusicFadeSettings(false, 0.5f, 0f),
                bgm.clip, 0.15f, bgm.loop, 0f, false),
            0);
    }

    // Retained for source compatibility with scene-side audio scripts.
    public IEnumerator FadeOutAudio(AudioSource audioSource)
    {
        if (audioSource == null)
            yield break;

        const float fadeAudioDuration = 0.8f;
        var startVolume = audioSource.volume;
        while (audioSource.volume > 0)
        {
            audioSource.volume -= startVolume * Time.deltaTime / fadeAudioDuration;
            yield return null;
        }
        audioSource.Stop();
        audioSource.volume = startVolume;
    }

    #endregion

    #region Unity Lifecycle

    private AudioSource bgm;
    private bool canSkipCutscene;

    private void Awake()
    {
        ActiveInstance = this;
        cutsceneSequence = dialogue != null ? dialogue.cutsceneSequence : null;
        bgm = GetComponent<AudioSource>();
        if (bgm != null)
        {
            musicSources.Add(bgm);
            if (bgm.clip != null)
                musicTransitionCoroutine = StartCoroutine(StartInitialMusic());
        }
    }

    private void Start()
    {
        canSkipCutscene = playbackContext != null && playbackContext.CanSkipCutscene;
        RefreshSkipButtonState();
        InitiateCutsceneAction();
    }

    private void OnEnable()
    {
        ActiveInstance = this;
        TextboxTextAnimation.TextboxClosed += HandleDialogueClosed;
        FadeCutsceneScript.PlayScreenEffectFinished += HandleScreenEffectFinished;
        AnimationHandler.AnimationStarted += HandleAnimationStarted;
        AnimationHandler.AnimationQueued += HandleAnimationStarted;
        AnimationHandler.AnimationClipPlayed += HandleAnimationCompleted;
    }

    private void OnDisable()
    {
        TextboxTextAnimation.TextboxClosed -= HandleDialogueClosed;
        FadeCutsceneScript.PlayScreenEffectFinished -= HandleScreenEffectFinished;
        AnimationHandler.AnimationStarted -= HandleAnimationStarted;
        AnimationHandler.AnimationQueued -= HandleAnimationStarted;
        AnimationHandler.AnimationClipPlayed -= HandleAnimationCompleted;
        CancelPendingActionSound();
        CancelMusic();
        foreach (var source in musicSources)
            StopMusicSource(source);
        ReleaseUnusedMusicSources();
        executionTracker.Invalidate();
        ResetAnimationTracking();

        if (ActiveInstance == this)
            ActiveInstance = null;
    }

    private void RefreshSkipButtonState()
    {
        if (!canSkipCutscene)
        {
            SkipButton.Instance?.HideButton();
            return;
        }

        SkipButton.Instance?.SetInteractable(!IsActorAnimationPlaying && !sequenceFinished);
    }

    #endregion
}
