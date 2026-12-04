using System;
using UnityEditor;
using UnityEngine;

internal static class CutsceneSequenceOperations
{
    internal const string ActionsPropertyName = "cutsceneSequence";

    internal static SerializedProperty GetActionsProperty(SerializedObject sequenceSerializedObject)
    {
        if (sequenceSerializedObject == null)
            throw new ArgumentNullException(nameof(sequenceSerializedObject));

        var actions = sequenceSerializedObject.FindProperty(ActionsPropertyName);
        if (actions == null)
            throw new InvalidOperationException(
                $"{sequenceSerializedObject.targetObject.name} does not contain an {ActionsPropertyName} property.");

        return actions;
    }

    internal static int AddAction(
        SerializedObject sequenceSerializedObject,
        TempCutsceneData.CutsceneAction type)
    {
        sequenceSerializedObject.Update();
        var actions = GetActionsProperty(sequenceSerializedObject);
        RecordUndo(sequenceSerializedObject, $"Add {GetActionTypeLabel(type)} Action");

        var newIndex = actions.arraySize;
        actions.InsertArrayElementAtIndex(newIndex);
        ResetAction(actions.GetArrayElementAtIndex(newIndex), type);
        Apply(sequenceSerializedObject);
        return newIndex;
    }

    internal static int DuplicateAction(SerializedObject sequenceSerializedObject, int sourceIndex)
    {
        sequenceSerializedObject.Update();
        var actions = GetActionsProperty(sequenceSerializedObject);
        ValidateIndex(actions, sourceIndex);
        RecordUndo(sequenceSerializedObject, "Duplicate Cutscene Action");

        var destinationIndex = sourceIndex + 1;
        actions.InsertArrayElementAtIndex(destinationIndex);
        CopyAction(
            actions.GetArrayElementAtIndex(sourceIndex),
            actions.GetArrayElementAtIndex(destinationIndex));
        Apply(sequenceSerializedObject);
        return destinationIndex;
    }

    internal static int DeleteAction(SerializedObject sequenceSerializedObject, int index)
    {
        sequenceSerializedObject.Update();
        var actions = GetActionsProperty(sequenceSerializedObject);
        ValidateIndex(actions, index);
        RecordUndo(sequenceSerializedObject, "Delete Cutscene Action");

        actions.DeleteArrayElementAtIndex(index);
        Apply(sequenceSerializedObject);
        return actions.arraySize > 0 ? Mathf.Min(index, actions.arraySize - 1) : -1;
    }

    internal static void ClearActions(SerializedObject sequenceSerializedObject)
    {
        sequenceSerializedObject.Update();
        var actions = GetActionsProperty(sequenceSerializedObject);
        if (actions.arraySize == 0)
            return;

        RecordUndo(sequenceSerializedObject, "Clear Cutscene Actions");
        actions.arraySize = 0;
        Apply(sequenceSerializedObject);
    }

    internal static string GetActionSummary(SerializedProperty actions, int index)
    {
        if (actions == null || index < 0 || index >= actions.arraySize)
            return $"{index + 1:00}  Invalid action";

        var action = actions.GetArrayElementAtIndex(index);
        var typeProperty = action.FindPropertyRelative("cutsceneAction");
        var type = (TempCutsceneData.CutsceneAction)typeProperty.enumValueIndex;

        switch (type)
        {
            case TempCutsceneData.CutsceneAction.ShowDialogue:
            {
                var speaker = GetDialogueSpeakerName(action);
                if (string.IsNullOrWhiteSpace(speaker))
                    speaker = "No speaker";

                var dialogue = action.FindPropertyRelative("dialogueGroup");
                var firstLine = dialogue.arraySize > 0
                    ? dialogue.GetArrayElementAtIndex(0).stringValue
                    : "No dialogue lines";
                firstLine = CollapseWhitespace(firstLine);
                if (firstLine.Length > 48)
                    firstLine = firstLine.Substring(0, 45) + "...";

                return $"{index + 1:00}  Dialogue — {speaker}: \"{firstLine}\"";
            }

            case TempCutsceneData.CutsceneAction.PlayActorAnimation:
            {
                var clips = action.FindPropertyRelative("animationClips");
                var noun = clips.arraySize == 1 ? "clip" : "clips";
                return $"{index + 1:00}  Actor Animation — {clips.arraySize} {noun}";
            }

            case TempCutsceneData.CutsceneAction.ChangeMusic:
            {
                var fades = GetMusicFadeSettings(action);
                var delay = Mathf.Max(0f, action.FindPropertyRelative("musicDelay").floatValue);
                var wait = action.FindPropertyRelative("musicWaitForCompletion").boolValue
                    ? ", wait for fades"
                    : string.Empty;
                if (fades.StopCurrentOnly)
                    return $"{index + 1:00}  Music — Stop, fade out {fades.FadeOutDuration:0.##}s, delay {delay:0.##}s{wait}";

                var clip = action.FindPropertyRelative("musicClip").objectReferenceValue;
                var clipName = clip != null ? clip.name : "No audio clip";
                var volume = Mathf.Clamp01(action.FindPropertyRelative("musicVolume").floatValue);
                return $"{index + 1:00}  Music — {clipName}, volume {volume:0.##}, in {fades.FadeInDuration:0.##}s / out {fades.FadeOutDuration:0.##}s, delay {delay:0.##}s{wait}";
            }

            case TempCutsceneData.CutsceneAction.PlayScreenEffect:
            {
                var effect = action.FindPropertyRelative("screenEffect");
                var effectName = effect.enumValueIndex >= 0 && effect.enumValueIndex < effect.enumDisplayNames.Length
                    ? effect.enumDisplayNames[effect.enumValueIndex]
                    : "Unknown";
                var settingsMode = (TempCutsceneData.FadeSettingsMode)action
                    .FindPropertyRelative("fadeSettingsMode")
                    .enumValueIndex;

                if (settingsMode == TempCutsceneData.FadeSettingsMode.LegacySpeed)
                {
                    var legacyAlpha = action.FindPropertyRelative("targetAlpha").floatValue;
                    var legacySpeed = action.FindPropertyRelative("fadeSpeed").floatValue;
                    return $"{index + 1:00}  Screen Effect — {effectName}, alpha {legacyAlpha:0.##} at speed {legacySpeed:0.##}";
                }

                var overrideSettings = action
                    .FindPropertyRelative("overrideFadeSettings")
                    .boolValue;
                var duration = overrideSettings
                    ? Mathf.Max(0f, action.FindPropertyRelative("fadeDuration").floatValue)
                    : TempCutsceneData.DefaultFadeDuration;
                var alpha = GetDurationFadeTargetAlpha(action, effect.enumValueIndex);
                return $"{index + 1:00}  Screen Effect — {effectName}, alpha {alpha:0.##} over {duration:0.##}s";
            }

            default:
                return $"{index + 1:00}  Unsupported action";
        }
    }

    internal static string GetActionTypeLabel(TempCutsceneData.CutsceneAction type)
    {
        switch (type)
        {
            case TempCutsceneData.CutsceneAction.ShowDialogue:
                return "Dialogue";
            case TempCutsceneData.CutsceneAction.PlayActorAnimation:
                return "Actor Animation";
            case TempCutsceneData.CutsceneAction.PlayScreenEffect:
                return "Screen Effect";
            case TempCutsceneData.CutsceneAction.ChangeMusic:
                return "Music";
            default:
                return "Cutscene";
        }
    }

    internal static CutsceneMusicFadeSettings GetMusicFadeSettings(SerializedProperty action)
    {
        return CutsceneMusicResolver.ResolveFades(
            (TempCutsceneData.MusicTransitionPreset)action
                .FindPropertyRelative("musicTransitionPreset").enumValueIndex,
            action.FindPropertyRelative("musicStopCurrentOnly").boolValue,
            action.FindPropertyRelative("musicFadeInDuration").floatValue,
            action.FindPropertyRelative("musicFadeOutDuration").floatValue);
    }

    private static void ResetAction(SerializedProperty action, TempCutsceneData.CutsceneAction type)
    {
        action.FindPropertyRelative("cutsceneAction").enumValueIndex = (int)type;
        action.FindPropertyRelative("dialoguePresentationMode").enumValueIndex =
            (int)TempCutsceneData.DialoguePresentationMode.ActorDataDefaults;
        action.FindPropertyRelative("speakerName").stringValue = string.Empty;
        action.FindPropertyRelative("targetActor").objectReferenceValue = null;
        action.FindPropertyRelative("nameplateColor").colorValue = Color.white;
        action.FindPropertyRelative("overrideSpeakerName").boolValue = false;
        action.FindPropertyRelative("overrideNameplateColor").boolValue = false;
        action.FindPropertyRelative("actorVoice").objectReferenceValue = null;
        action.FindPropertyRelative("actorVoicePitch").floatValue = 1f;
        action.FindPropertyRelative("overrideActorVoice").boolValue = false;
        action.FindPropertyRelative("overrideActorVoicePitch").boolValue = false;
        action.FindPropertyRelative("dialogueAnimations").arraySize = 0;
        var dialogue = action.FindPropertyRelative("dialogueGroup");
        dialogue.arraySize = type == TempCutsceneData.CutsceneAction.ShowDialogue ? 1 : 0;
        if (dialogue.arraySize > 0)
            dialogue.GetArrayElementAtIndex(0).stringValue = "New dialogue line";
        action.FindPropertyRelative("animationClips").arraySize = 0;
        action.FindPropertyRelative("playSoundEffect").boolValue = false;
        action.FindPropertyRelative("soundEffect").objectReferenceValue = null;
        action.FindPropertyRelative("soundEffectDelay").floatValue = 0f;
        action.FindPropertyRelative("soundEffectVolume").floatValue = 1f;
        action.FindPropertyRelative("musicTransitionPreset").enumValueIndex =
            (int)TempCutsceneData.MusicTransitionPreset.ImmediateSwitch;
        action.FindPropertyRelative("musicClip").objectReferenceValue = null;
        action.FindPropertyRelative("musicVolume").floatValue = 0.15f;
        action.FindPropertyRelative("musicLoop").boolValue = true;
        action.FindPropertyRelative("musicDelay").floatValue = 0f;
        action.FindPropertyRelative("musicWaitForCompletion").boolValue = false;
        action.FindPropertyRelative("musicStopCurrentOnly").boolValue = false;
        action.FindPropertyRelative("musicFadeInDuration").floatValue = TempCutsceneData.DefaultFadeDuration;
        action.FindPropertyRelative("musicFadeOutDuration").floatValue = TempCutsceneData.DefaultFadeDuration;
        action.FindPropertyRelative("screenEffect").enumValueIndex =
            (int)TempCutsceneData.ScreenEffect.FadeCustom;
        action.FindPropertyRelative("fadeSettingsMode").enumValueIndex =
            (int)TempCutsceneData.FadeSettingsMode.PresetDuration;
        action.FindPropertyRelative("overlayColor").colorValue = Color.black;
        action.FindPropertyRelative("fadeSpeed").floatValue = 0.5f;
        action.FindPropertyRelative("targetAlpha").floatValue = 1f;
        action.FindPropertyRelative("overrideFadeSettings").boolValue = false;
        action.FindPropertyRelative("fadeDuration").floatValue =
            TempCutsceneData.DefaultFadeDuration;
    }

    private static void CopyAction(SerializedProperty source, SerializedProperty destination)
    {
        destination.FindPropertyRelative("cutsceneAction").enumValueIndex =
            source.FindPropertyRelative("cutsceneAction").enumValueIndex;
        destination.FindPropertyRelative("dialoguePresentationMode").enumValueIndex =
            source.FindPropertyRelative("dialoguePresentationMode").enumValueIndex;
        destination.FindPropertyRelative("speakerName").stringValue =
            source.FindPropertyRelative("speakerName").stringValue;
        destination.FindPropertyRelative("targetActor").objectReferenceValue =
            source.FindPropertyRelative("targetActor").objectReferenceValue;
        destination.FindPropertyRelative("nameplateColor").colorValue =
            source.FindPropertyRelative("nameplateColor").colorValue;
        destination.FindPropertyRelative("overrideSpeakerName").boolValue =
            source.FindPropertyRelative("overrideSpeakerName").boolValue;
        destination.FindPropertyRelative("overrideNameplateColor").boolValue =
            source.FindPropertyRelative("overrideNameplateColor").boolValue;
        destination.FindPropertyRelative("actorVoice").objectReferenceValue =
            source.FindPropertyRelative("actorVoice").objectReferenceValue;
        destination.FindPropertyRelative("actorVoicePitch").floatValue =
            source.FindPropertyRelative("actorVoicePitch").floatValue;
        destination.FindPropertyRelative("overrideActorVoice").boolValue =
            source.FindPropertyRelative("overrideActorVoice").boolValue;
        destination.FindPropertyRelative("overrideActorVoicePitch").boolValue =
            source.FindPropertyRelative("overrideActorVoicePitch").boolValue;
        CopyObjectReferenceArray(
            source.FindPropertyRelative("dialogueAnimations"),
            destination.FindPropertyRelative("dialogueAnimations"));
        CopyStringArray(
            source.FindPropertyRelative("dialogueGroup"),
            destination.FindPropertyRelative("dialogueGroup"));
        CopyObjectReferenceArray(
            source.FindPropertyRelative("animationClips"),
            destination.FindPropertyRelative("animationClips"));
        destination.FindPropertyRelative("playSoundEffect").boolValue =
            source.FindPropertyRelative("playSoundEffect").boolValue;
        destination.FindPropertyRelative("soundEffect").objectReferenceValue =
            source.FindPropertyRelative("soundEffect").objectReferenceValue;
        destination.FindPropertyRelative("soundEffectDelay").floatValue =
            source.FindPropertyRelative("soundEffectDelay").floatValue;
        destination.FindPropertyRelative("soundEffectVolume").floatValue =
            source.FindPropertyRelative("soundEffectVolume").floatValue;
        destination.FindPropertyRelative("musicTransitionPreset").enumValueIndex =
            source.FindPropertyRelative("musicTransitionPreset").enumValueIndex;
        destination.FindPropertyRelative("musicClip").objectReferenceValue =
            source.FindPropertyRelative("musicClip").objectReferenceValue;
        destination.FindPropertyRelative("musicVolume").floatValue =
            source.FindPropertyRelative("musicVolume").floatValue;
        destination.FindPropertyRelative("musicLoop").boolValue =
            source.FindPropertyRelative("musicLoop").boolValue;
        destination.FindPropertyRelative("musicDelay").floatValue =
            source.FindPropertyRelative("musicDelay").floatValue;
        destination.FindPropertyRelative("musicWaitForCompletion").boolValue =
            source.FindPropertyRelative("musicWaitForCompletion").boolValue;
        destination.FindPropertyRelative("musicStopCurrentOnly").boolValue =
            source.FindPropertyRelative("musicStopCurrentOnly").boolValue;
        destination.FindPropertyRelative("musicFadeInDuration").floatValue =
            source.FindPropertyRelative("musicFadeInDuration").floatValue;
        destination.FindPropertyRelative("musicFadeOutDuration").floatValue =
            source.FindPropertyRelative("musicFadeOutDuration").floatValue;
        destination.FindPropertyRelative("screenEffect").enumValueIndex =
            source.FindPropertyRelative("screenEffect").enumValueIndex;
        destination.FindPropertyRelative("fadeSettingsMode").enumValueIndex =
            source.FindPropertyRelative("fadeSettingsMode").enumValueIndex;
        destination.FindPropertyRelative("overlayColor").colorValue =
            source.FindPropertyRelative("overlayColor").colorValue;
        destination.FindPropertyRelative("fadeSpeed").floatValue =
            source.FindPropertyRelative("fadeSpeed").floatValue;
        destination.FindPropertyRelative("targetAlpha").floatValue =
            source.FindPropertyRelative("targetAlpha").floatValue;
        destination.FindPropertyRelative("overrideFadeSettings").boolValue =
            source.FindPropertyRelative("overrideFadeSettings").boolValue;
        destination.FindPropertyRelative("fadeDuration").floatValue =
            source.FindPropertyRelative("fadeDuration").floatValue;
    }

    private static void CopyObjectReferenceArray(SerializedProperty source, SerializedProperty destination)
    {
        destination.arraySize = source.arraySize;
        for (var index = 0; index < source.arraySize; index++)
        {
            destination.GetArrayElementAtIndex(index).objectReferenceValue =
                source.GetArrayElementAtIndex(index).objectReferenceValue;
        }
    }

    private static void CopyStringArray(SerializedProperty source, SerializedProperty destination)
    {
        destination.arraySize = source.arraySize;
        for (var index = 0; index < source.arraySize; index++)
        {
            destination.GetArrayElementAtIndex(index).stringValue =
                source.GetArrayElementAtIndex(index).stringValue;
        }
    }

    private static void ValidateIndex(SerializedProperty actions, int index)
    {
        if (index < 0 || index >= actions.arraySize)
            throw new ArgumentOutOfRangeException(nameof(index));
    }

    private static void RecordUndo(SerializedObject sequenceSerializedObject, string label)
    {
        Undo.RecordObject(sequenceSerializedObject.targetObject, label);
    }

    private static void Apply(SerializedObject sequenceSerializedObject)
    {
        sequenceSerializedObject.ApplyModifiedProperties();
        EditorUtility.SetDirty(sequenceSerializedObject.targetObject);
    }

    private static string CollapseWhitespace(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return "No dialogue lines";

        return string.Join(" ", value.Split(
            new[] { ' ', '\t', '\r', '\n' },
            StringSplitOptions.RemoveEmptyEntries));
    }

    private static float GetDurationFadeTargetAlpha(
        SerializedProperty action,
        int effectIndex)
    {
        switch ((TempCutsceneData.ScreenEffect)effectIndex)
        {
            case TempCutsceneData.ScreenEffect.FadeIn:
                return 0f;
            case TempCutsceneData.ScreenEffect.FadeOut:
                return 1f;
            default:
                return action.FindPropertyRelative("targetAlpha").floatValue;
        }
    }

    private static string GetDialogueSpeakerName(SerializedProperty action)
    {
        var presentationMode = (TempCutsceneData.DialoguePresentationMode)action
            .FindPropertyRelative("dialoguePresentationMode")
            .enumValueIndex;
        var storedName = action.FindPropertyRelative("speakerName").stringValue;

        if (presentationMode == TempCutsceneData.DialoguePresentationMode.LegacyStoredValues ||
            action.FindPropertyRelative("overrideSpeakerName").boolValue)
            return storedName;

        var actor = action.FindPropertyRelative("targetActor").objectReferenceValue as ActorData;
        return actor != null ? actor.actorName : storedName;
    }
}
