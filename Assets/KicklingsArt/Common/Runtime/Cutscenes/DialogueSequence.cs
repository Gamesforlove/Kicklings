using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class TempCutsceneData
{
    public const float DefaultFadeDuration = 0.5f;

    // Append new action types so existing sequence assets keep their serialized action values.
    public enum CutsceneAction { ShowDialogue = 0, PlayActorAnimation = 1, PlayScreenEffect = 2, ChangeMusic = 3 }
    public CutsceneAction cutsceneAction;

    //---Variables for ShowDialogue function---
    // Existing actions deserialize to LegacyStoredValues because it is the zero value.
    public enum DialoguePresentationMode { LegacyStoredValues = 0, ActorDataDefaults = 1 }
    public DialoguePresentationMode dialoguePresentationMode;
    public string speakerName;
    public ActorData targetActor;
    public Color nameplateColor; //CHANGE THIS LATER--main color should be taken from actordata color, but should also be overrideable
    public bool overrideSpeakerName;
    public bool overrideNameplateColor;
    public AudioClip actorVoice;
    public float actorVoicePitch = 1f;
    public bool overrideActorVoice;
    public bool overrideActorVoicePitch;
    public AnimationClip[] dialogueAnimations;
    [TextArea(2, 6)] public List<string> dialogueGroup = new List<string>();

    //---Variables for PlayAnimation function---
    public AnimationClip[] animationClips;

    //---Optional sound effect attached to ShowDialogue or PlayActorAnimation---
    public bool playSoundEffect;
    public AudioClip soundEffect;
    [Min(0f)] public float soundEffectDelay = 0f;
    [Range(0f, 1f)] public float soundEffectVolume = 1f;

    //---Variables for ChangeMusic function---
    public enum MusicTransitionPreset
    {
        ImmediateSwitch = 0,
        FadeInNewMusic = 1,
        Crossfade = 2,
        SlowCrossfade = 3,
        FadeOutCurrentMusicOnly = 4,
        Custom = 5
    }
    public MusicTransitionPreset musicTransitionPreset;
    public AudioClip musicClip;
    [Range(0f, 1f)] public float musicVolume = 0.15f;
    public bool musicLoop = true;
    [Min(0f)] public float musicDelay = 0f;
    public bool musicWaitForCompletion;
    // Used only by Custom. A stop-only request ignores any stored clip and fade-in value.
    public bool musicStopCurrentOnly;
    [Min(0f)] public float musicFadeInDuration = DefaultFadeDuration;
    [Min(0f)] public float musicFadeOutDuration = DefaultFadeDuration;

    //---Variables for PlayScreenEffect function---
    public enum ScreenEffect { FadeIn, FadeOut, FadeCustom, Confetti }
    public ScreenEffect screenEffect;

    // Existing actions deserialize to LegacySpeed because it is the zero value. Never reorder these
    // values: this compatibility mode lets old and newly-authored actions coexist in one sequence.
    public enum FadeSettingsMode { LegacySpeed = 0, PresetDuration = 1 }
    public FadeSettingsMode fadeSettingsMode;

    // Legacy fade fields. Existing actions continue to execute these values exactly as authored.
    public Color overlayColor;
    public float fadeSpeed = 0f;
    public float targetAlpha = 0f;

    // Duration-based fade fields used only by actions authored in PresetDuration mode.
    public bool overrideFadeSettings;
    [Min(0f)] public float fadeDuration = DefaultFadeDuration;

    //Confetti
    //put variables here
}

[CreateAssetMenu(fileName = "DialogueSequence", menuName = "Scriptable Objects/DialogueSequence")]
public class DialogueSequence : ScriptableObject
{
    public List<TempCutsceneData> cutsceneSequence = new List<TempCutsceneData>();
}

public readonly struct CutsceneMusicFadeSettings
{
    public CutsceneMusicFadeSettings(bool stopCurrentOnly, float fadeInDuration, float fadeOutDuration)
    {
        StopCurrentOnly = stopCurrentOnly;
        FadeInDuration = stopCurrentOnly ? 0f : Mathf.Max(0f, fadeInDuration);
        FadeOutDuration = Mathf.Max(0f, fadeOutDuration);
    }

    public bool StopCurrentOnly { get; }
    public float FadeInDuration { get; }
    public float FadeOutDuration { get; }
}

public readonly struct CutsceneMusicRequest
{
    public CutsceneMusicRequest(
        CutsceneMusicFadeSettings fades,
        AudioClip clip,
        float volume,
        bool loop,
        float delay,
        bool waitForCompletion)
    {
        Fades = fades;
        Clip = fades.StopCurrentOnly ? null : clip;
        Volume = Mathf.Clamp01(volume);
        Loop = loop;
        Delay = Mathf.Max(0f, delay);
        WaitForCompletion = waitForCompletion;
    }

    public CutsceneMusicFadeSettings Fades { get; }
    public AudioClip Clip { get; }
    public float Volume { get; }
    public bool Loop { get; }
    public float Delay { get; }
    public bool WaitForCompletion { get; }
    public bool IsValid => Fades.StopCurrentOnly || Clip != null;
}

public static class CutsceneMusicResolver
{
    public const float CrossfadeDuration = 0.5f;
    public const float SlowCrossfadeDuration = 1.5f;
    public const float StopFadeDuration = 0.8f;

    public static CutsceneMusicRequest Resolve(TempCutsceneData action)
    {
        if (action == null)
            throw new System.ArgumentNullException(nameof(action));

        return new CutsceneMusicRequest(
            ResolveFades(
                action.musicTransitionPreset,
                action.musicStopCurrentOnly,
                action.musicFadeInDuration,
                action.musicFadeOutDuration),
            action.musicClip,
            action.musicVolume,
            action.musicLoop,
            action.musicDelay,
            action.musicWaitForCompletion);
    }

    public static CutsceneMusicFadeSettings ResolveFades(
        TempCutsceneData.MusicTransitionPreset preset,
        bool customStopCurrentOnly,
        float customFadeInDuration,
        float customFadeOutDuration)
    {
        switch (preset)
        {
            case TempCutsceneData.MusicTransitionPreset.FadeInNewMusic:
                return new CutsceneMusicFadeSettings(false, CrossfadeDuration, 0f);
            case TempCutsceneData.MusicTransitionPreset.Crossfade:
                return new CutsceneMusicFadeSettings(false, CrossfadeDuration, CrossfadeDuration);
            case TempCutsceneData.MusicTransitionPreset.SlowCrossfade:
                return new CutsceneMusicFadeSettings(false, SlowCrossfadeDuration, SlowCrossfadeDuration);
            case TempCutsceneData.MusicTransitionPreset.FadeOutCurrentMusicOnly:
                return new CutsceneMusicFadeSettings(true, 0f, StopFadeDuration);
            case TempCutsceneData.MusicTransitionPreset.Custom:
                return new CutsceneMusicFadeSettings(
                    customStopCurrentOnly,
                    customFadeInDuration,
                    customFadeOutDuration);
            default:
                return new CutsceneMusicFadeSettings(false, 0f, 0f);
        }
    }
}

public readonly struct CutsceneDialoguePresentation
{
    public CutsceneDialoguePresentation(
        string speakerName,
        Color nameplateColor,
        CutsceneDialogueVoice voice)
    {
        SpeakerName = speakerName;
        NameplateColor = nameplateColor;
        Voice = voice;
    }

    public string SpeakerName { get; }
    public Color NameplateColor { get; }
    public CutsceneDialogueVoice Voice { get; }
}

public readonly struct CutsceneDialogueVoice
{
    public CutsceneDialogueVoice(bool useTextboxDefaults, AudioClip clip, float pitch)
    {
        UseTextboxDefaults = useTextboxDefaults;
        Clip = clip;
        Pitch = pitch;
    }

    public bool UseTextboxDefaults { get; }
    public AudioClip Clip { get; }
    public float Pitch { get; }
}

public static class CutsceneDialoguePresentationResolver
{
    public static CutsceneDialoguePresentation Resolve(TempCutsceneData action)
    {
        if (action == null)
            throw new System.ArgumentNullException(nameof(action));

        if (action.dialoguePresentationMode ==
            TempCutsceneData.DialoguePresentationMode.LegacyStoredValues)
        {
            return new CutsceneDialoguePresentation(
                action.speakerName,
                action.nameplateColor,
                new CutsceneDialogueVoice(true, null, 0f));
        }

        var actor = action.targetActor;
        if (actor == null)
        {
            return new CutsceneDialoguePresentation(
                action.speakerName,
                action.nameplateColor,
                new CutsceneDialogueVoice(
                    false,
                    action.actorVoice,
                    action.actorVoicePitch));
        }

        return new CutsceneDialoguePresentation(
            action.overrideSpeakerName ? action.speakerName : actor.actorName,
            action.overrideNameplateColor ? action.nameplateColor : actor.actorThemeColor,
            new CutsceneDialogueVoice(
                false,
                action.overrideActorVoice ? action.actorVoice : actor.actorVoice,
                action.overrideActorVoicePitch
                    ? action.actorVoicePitch
                    : actor.actorVoicePitch));
    }
}

public readonly struct CutsceneSoundEffectRequest
{
    public CutsceneSoundEffectRequest(
        bool shouldPlay,
        AudioClip clip,
        float delay,
        float volume)
    {
        ShouldPlay = shouldPlay;
        Clip = clip;
        Delay = delay;
        Volume = volume;
    }

    public bool ShouldPlay { get; }
    public AudioClip Clip { get; }
    public float Delay { get; }
    public float Volume { get; }
}

public static class CutsceneSoundEffectResolver
{
    public static CutsceneSoundEffectRequest Resolve(TempCutsceneData action)
    {
        if (action == null)
            throw new System.ArgumentNullException(nameof(action));

        var isSupportedAction =
            action.cutsceneAction == TempCutsceneData.CutsceneAction.ShowDialogue ||
            action.cutsceneAction == TempCutsceneData.CutsceneAction.PlayActorAnimation;
        var shouldPlay = isSupportedAction && action.playSoundEffect && action.soundEffect != null;

        return new CutsceneSoundEffectRequest(
            shouldPlay,
            action.soundEffect,
            Mathf.Max(0f, action.soundEffectDelay),
            Mathf.Clamp01(action.soundEffectVolume));
    }
}

public readonly struct CutsceneFadeRequest
{
    public CutsceneFadeRequest(
        TempCutsceneData.FadeSettingsMode settingsMode,
        Color overlayColor,
        float timingValue,
        float targetAlpha)
    {
        SettingsMode = settingsMode;
        OverlayColor = overlayColor;
        TimingValue = timingValue;
        TargetAlpha = targetAlpha;
    }

    public TempCutsceneData.FadeSettingsMode SettingsMode { get; }
    public Color OverlayColor { get; }
    public float TimingValue { get; }
    public float TargetAlpha { get; }
    public bool UsesDuration => SettingsMode == TempCutsceneData.FadeSettingsMode.PresetDuration;
}

public static class CutsceneFadeResolver
{
    public static CutsceneFadeRequest Resolve(TempCutsceneData action)
    {
        if (action == null)
            throw new System.ArgumentNullException(nameof(action));

        if (action.fadeSettingsMode == TempCutsceneData.FadeSettingsMode.LegacySpeed)
        {
            return new CutsceneFadeRequest(
                TempCutsceneData.FadeSettingsMode.LegacySpeed,
                action.overlayColor,
                action.fadeSpeed,
                action.targetAlpha);
        }

        var color = action.overrideFadeSettings ? action.overlayColor : Color.black;
        var duration = action.overrideFadeSettings
            ? Mathf.Max(0f, action.fadeDuration)
            : TempCutsceneData.DefaultFadeDuration;

        float targetAlpha;
        switch (action.screenEffect)
        {
            case TempCutsceneData.ScreenEffect.FadeIn:
                targetAlpha = 0f;
                break;
            case TempCutsceneData.ScreenEffect.FadeOut:
                targetAlpha = 1f;
                break;
            default:
                targetAlpha = action.targetAlpha;
                break;
        }

        return new CutsceneFadeRequest(
            TempCutsceneData.FadeSettingsMode.PresetDuration,
            color,
            duration,
            targetAlpha);
    }

    public static CutsceneFadeRequest CreateLegacy(Color color, float speed, float targetAlpha)
    {
        return new CutsceneFadeRequest(
            TempCutsceneData.FadeSettingsMode.LegacySpeed,
            color,
            speed,
            targetAlpha);
    }
}

public struct CutsceneFadeProgress
{
    private readonly CutsceneFadeRequest request;
    private readonly float startingAlpha;
    private float elapsed;

    public CutsceneFadeProgress(CutsceneFadeRequest request, float startingAlpha)
    {
        this.request = request;
        this.startingAlpha = startingAlpha;
        elapsed = 0f;
        CurrentAlpha = startingAlpha;
        IsComplete = false;
    }

    public float CurrentAlpha { get; private set; }
    public bool IsComplete { get; private set; }

    // Returns true only on the update that completes the fade.
    public bool Advance(float deltaTime)
    {
        if (IsComplete)
            return false;

        if (!request.UsesDuration)
        {
            CurrentAlpha = Mathf.MoveTowards(
                CurrentAlpha,
                request.TargetAlpha,
                request.TimingValue * deltaTime);

            if (CurrentAlpha != request.TargetAlpha)
                return false;
        }
        else
        {
            var duration = request.TimingValue;
            if (duration <= 0f || startingAlpha == request.TargetAlpha)
            {
                CurrentAlpha = request.TargetAlpha;
            }
            else
            {
                elapsed += Mathf.Max(0f, deltaTime);
                CurrentAlpha = Mathf.Lerp(
                    startingAlpha,
                    request.TargetAlpha,
                    Mathf.Clamp01(elapsed / duration));

                if (elapsed < duration)
                    return false;

                CurrentAlpha = request.TargetAlpha;
            }
        }

        IsComplete = true;
        return true;
    }
}
