using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class AnimationHandler : MonoBehaviour
{
    public static int totalClipsPlayedCount = 0;

    // Retained for source compatibility with scene-side scripts.
    public static event Action PlayAnimationFinished;
    public static event Action<int, AnimationHandler, AnimationClip> AnimationStarted;
    public static event Action<int, AnimationHandler, AnimationClip> AnimationQueued;
    public static event Action<int, AnimationHandler> AnimationClipPlayed;

    [SerializeField] private Animator animator;
    [SerializeField, HideInInspector] private RuntimeAnimatorController mappedController;
    [SerializeField, HideInInspector] private List<CutsceneAnimationStateBinding> animationStates =
        new List<CutsceneAnimationStateBinding>();

#if UNITY_EDITOR
    public static Func<RuntimeAnimatorController, List<CutsceneAnimationStateBinding>> EditorStateResolver;

    public void RefreshAnimationStateBindings()
    {
        // Bake even a currently redundant handler: it may become the playback owner
        // if a wired peer is disabled later in the scene.
        var target = animator != null ? animator : GetComponent<Animator>();
        if (target == null || EditorStateResolver == null)
            return;
        mappedController = target.runtimeAnimatorController;
        animationStates = EditorStateResolver(mappedController);
    }
#endif

    private readonly HashSet<AnimationClip> comparisonHashSet = new HashSet<AnimationClip>();
    private Coroutine activeAnimationCoroutine;
    private int activeExecutionToken;
    private CutsceneBuilder blockingBuilder;
    private Coroutine dialogueAnimationCoroutine;
    private int dialogueExecutionToken;
    private CutsceneBuilder dialogueBuilder;

    private readonly struct Playback
    {
        public Playback(AnimationClip clip, int stateHash, int layer, CutsceneAnimationStateBinding binding = null)
        {
            Clip = clip;
            StateHash = stateHash;
            Layer = layer;
            Facing = binding?.facing;
            FacingOnly = binding != null && binding.facingOnly && Facing != null && Facing.Count > 0;
        }
        public AnimationClip Clip { get; }
        public int StateHash { get; }
        public int Layer { get; }
        public List<CutsceneSpriteFacingSetting> Facing { get; }
        public bool FacingOnly { get; }
    }

    public IEnumerator PlayFullAnimationClip(string clipName)
    {
        var token = activeExecutionToken;
        var target = GetPlaybackAnimator();
        if (target == null || target.runtimeAnimatorController == null)
            yield break;
        var clips = target.runtimeAnimatorController.animationClips;
        foreach (var clip in clips)
        {
            if (clip == null || clip.name != clipName)
                continue;
            var matches = GetMatchingAnimations(target, new[] { clip });
            if (matches.Count == 0)
                yield break;
            var playback = matches[0];
            PlayPlayback(target, playback, CutsceneBuilder.ActiveInstance);
            if (playback.FacingOnly)
                yield return null;
            else
                yield return WaitForCycle(target, playback, token, false);
            CompleteActiveAnimation(token);
            yield break;
        }
    }

    private void OnEnable()
    {
        CutsceneBuilder.ExecutePlayActorAnimation += PlayAnimation;
        TextboxTextAnimation.DialogueAnimationsRequested += PlayDialogueAnimation;
        TextboxTextAnimation.TextboxClosed += HandleDialogueClosed;
    }

    private void OnDisable()
    {
        CutsceneBuilder.ExecutePlayActorAnimation -= PlayAnimation;
        TextboxTextAnimation.DialogueAnimationsRequested -= PlayDialogueAnimation;
        TextboxTextAnimation.TextboxClosed -= HandleDialogueClosed;
        CancelDialogueAnimations();
        if (activeAnimationCoroutine != null)
            StopCoroutine(activeAnimationCoroutine);
        if (activeExecutionToken != 0)
            CompleteActiveAnimation(activeExecutionToken);
    }

    private void PlayAnimation(CutsceneAnimationRequest request)
    {
        CancelDialogueAnimations();
        if (activeAnimationCoroutine != null)
            StopCoroutine(activeAnimationCoroutine);
        if (activeExecutionToken != 0)
            CompleteActiveAnimation(activeExecutionToken);

        var target = GetPlaybackAnimator();
        var clips = GetMatchingAnimations(target, request.Clips);
        if (clips.Count == 0)
            return;
        activeExecutionToken = request.ExecutionToken;
        blockingBuilder = CutsceneBuilder.ActiveInstance;
        // Register the entire queue before dispatch ends. Completion is once per handler,
        // while diagnostics can account for every accepted clip, including later ones.
        foreach (var playback in clips)
            AnimationQueued?.Invoke(request.ExecutionToken, this, playback.Clip);
        activeAnimationCoroutine = StartCoroutine(PlayBlockingQueue(target, clips, request.ExecutionToken));
    }

    private IEnumerator PlayBlockingQueue(Animator target, List<Playback> clips, int token)
    {
        var waitedForMotion = false;
        foreach (var playback in clips)
        {
            if (!CanContinue(target, token, false))
                break;
            totalClipsPlayedCount++;
            PlayPlayback(target, playback, blockingBuilder);
            AnimationStarted?.Invoke(token, this, playback.Clip);
            if (playback.FacingOnly)
                continue;
            waitedForMotion = true;
            yield return WaitForCycle(target, playback, token, false);
        }
        if (!waitedForMotion)
            yield return null;
        CompleteActiveAnimation(token);
    }

    private void CompleteActiveAnimation(int token)
    {
        if (activeExecutionToken != token)
            return;
        activeExecutionToken = 0;
        activeAnimationCoroutine = null;
        blockingBuilder = null;
        AnimationClipPlayed?.Invoke(token, this);
    }

    private void PlayDialogueAnimation(int token, AnimationClip[] requested)
    {
        CancelDialogueAnimations();
        var target = GetPlaybackAnimator();
        var clips = GetMatchingAnimations(target, requested);
        if (clips.Count == 0)
            return;
        dialogueExecutionToken = token;
        dialogueBuilder = CutsceneBuilder.ActiveInstance;
        var index = 0;
        while (index < clips.Count && clips[index].FacingOnly)
        {
            PlayPlayback(target, clips[index], dialogueBuilder);
            index++;
        }
        if (index == clips.Count)
            return;
        PlayPlayback(target, clips[index], dialogueBuilder);
        if (index < clips.Count - 1)
            dialogueAnimationCoroutine = StartCoroutine(PlayDialogueQueue(target, clips, index, token));
    }

    private IEnumerator PlayDialogueQueue(Animator target, List<Playback> clips, int index, int token)
    {
        while (index < clips.Count - 1)
        {
            yield return WaitForCycle(target, clips[index], token, true);
            if (!CanContinue(target, token, true))
                break;
            index++;
            while (index < clips.Count && clips[index].FacingOnly)
            {
                PlayPlayback(target, clips[index], dialogueBuilder);
                index++;
            }
            if (index == clips.Count)
                break;
            PlayPlayback(target, clips[index], dialogueBuilder);
        }
        dialogueAnimationCoroutine = null;
    }

    private void PlayPlayback(Animator target, Playback playback, CutsceneBuilder owner)
    {
        if (playback.Facing != null)
            foreach (var setting in playback.Facing)
            {
                var rendererObject = string.IsNullOrEmpty(setting.rendererPath)
                    ? target.gameObject : target.transform.Find(setting.rendererPath)?.gameObject;
                var sprite = rendererObject != null ? rendererObject.GetComponent<SpriteRenderer>() : null;
                if (sprite == null)
                {
                    if (playback.FacingOnly)
                        Debug.LogWarning($"Facing clip '{playback.Clip.name}' could not find its SpriteRenderer at '{setting.rendererPath}'.", this);
                    continue;
                }
                var facing = sprite.GetComponent<CutsceneSpriteFacingOverride>();
                if (playback.FacingOnly)
                {
                    if (facing == null)
                        facing = sprite.gameObject.AddComponent<CutsceneSpriteFacingOverride>();
                    facing.Apply(setting, owner);
                }
                else
                {
                    // An authored motion that animates an axis takes ownership of it.
                    facing?.Release(setting.setFlipX, setting.setFlipY);
                }
            }
        if (!playback.FacingOnly)
            target.Play(playback.StateHash, playback.Layer, 0f);
    }

    private IEnumerator WaitForCycle(Animator target, Playback playback, int token, bool dialogue)
    {
        // Even a zero-duration facing/pose clip gets a frame to apply.
        yield return null;
        while (playback.Clip.length > 0f && CanContinue(target, token, dialogue))
        {
            var state = target.GetCurrentAnimatorStateInfo(playback.Layer);
            if (state.fullPathHash != playback.StateHash || state.normalizedTime >= 1f)
                break;
            yield return null;
        }
    }

    private bool CanContinue(Animator target, int token, bool dialogue)
    {
        if (target == null || !target.isActiveAndEnabled)
            return false;
        if (dialogue)
            return dialogueExecutionToken == token && dialogueBuilder != null &&
                dialogueBuilder.CanAcceptDialogueInput(token);
        return activeExecutionToken == token &&
            (blockingBuilder == null || blockingBuilder.IsActorAnimationActive(token));
    }

    private List<Playback> GetMatchingAnimations(Animator target, AnimationClip[] requested)
    {
        var result = new List<Playback>();
        if (target == null || target.runtimeAnimatorController == null || requested == null)
            return result;
#if UNITY_EDITOR
        RefreshAnimationStateBindings();
#endif
        comparisonHashSet.Clear();
        comparisonHashSet.UnionWith(target.runtimeAnimatorController.animationClips);
        foreach (var clip in requested)
        {
            if (clip == null || !comparisonHashSet.Contains(clip))
                continue;
            if (TryResolveState(target, clip, out var playback))
                result.Add(playback);
            else
                Debug.LogWarning($"No playable Animator state was found for cutscene clip '{clip.name}'.", this);
        }
        return result;
    }

    private bool TryResolveState(Animator target, AnimationClip clip, out Playback playback)
    {
        if (mappedController == target.runtimeAnimatorController && animationStates != null)
        {
            foreach (var binding in animationStates)
            {
                if (binding == null || binding.clip != clip)
                    continue;
                if (binding.facingOnly && binding.facing != null && binding.facing.Count > 0)
                {
                    playback = new Playback(clip, 0, binding.layer, binding);
                    return true;
                }
                var hash = Animator.StringToHash(binding.statePath);
                if (target.HasState(binding.layer, hash))
                {
                    playback = new Playback(clip, hash, binding.layer, binding);
                    return true;
                }
            }
            // A populated map identifies clips by reference, not by a potentially duplicate name.
            playback = default;
            return false;
        }

        // Compatibility for controllers assigned dynamically without a baked mapping.
        var fallbackHash = Animator.StringToHash(target.GetLayerName(0) + "." + clip.name);
        playback = new Playback(clip, fallbackHash, 0);
        return target.HasState(0, fallbackHash);
    }

    private void HandleDialogueClosed(int token)
    {
        if (dialogueExecutionToken == token)
            CancelDialogueAnimations();
    }

    private void CancelDialogueAnimations()
    {
        dialogueExecutionToken = 0;
        dialogueBuilder = null;
        if (dialogueAnimationCoroutine != null)
            StopCoroutine(dialogueAnimationCoroutine);
        dialogueAnimationCoroutine = null;
    }

    private Animator GetPlaybackAnimator()
    {
        if (animator != null)
            return animator;
        var local = GetComponent<Animator>();
        if (local == null)
            return null;
        var handlers = GetComponents<AnimationHandler>();
        foreach (var handler in handlers)
            if (handler != this && handler.isActiveAndEnabled && handler.animator == local)
                return null;
        foreach (var handler in handlers)
        {
            if (handler == this)
                return local;
            if (handler.isActiveAndEnabled && handler.animator == null)
                return null;
        }
        return local;
    }
}
