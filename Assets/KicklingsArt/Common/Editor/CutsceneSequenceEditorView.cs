using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

internal sealed class CutsceneSequenceEditorView : VisualElement
{
    private readonly DialogueSequence sequenceAsset;
    private readonly CutsceneBuilder cutsceneBuilder;
    private readonly SerializedObject sequenceSerializedObject;
    private readonly SerializedProperty actionsProperty;
    private readonly List<string> knownActionSummaries = new List<string>();
    private readonly CutsceneActionIMGUI actionInspector;

    private ListView actionList;
    private VisualElement actionDetails;
    private Label actionCountLabel;
    private Button duplicateActionButton;
    private Button deleteActionButton;
    private Button clearActionsButton;

    private int selectedActionIndex = -1;
    private int knownActionCount = -1;
    private int knownSelectedActionType = -1;

    internal CutsceneSequenceEditorView(
        DialogueSequence sequenceAsset,
        CutsceneBuilder cutsceneBuilder)
    {
        this.sequenceAsset = sequenceAsset;
        this.cutsceneBuilder = cutsceneBuilder;

        sequenceSerializedObject = new SerializedObject(sequenceAsset);
        actionsProperty = CutsceneSequenceOperations.GetActionsProperty(sequenceSerializedObject);
        actionInspector = new CutsceneActionIMGUI(
            sequenceAsset,
            sequenceSerializedObject,
            cutsceneBuilder,
            () => schedule.Execute(() => RefreshActionSummariesIfChanged(true)));

        Build();
    }

    private void Build()
    {
        var sequenceBox = CutsceneEditorUi.CreateSectionBox();
        Add(sequenceBox);

        var sequenceHeader = new VisualElement();
        sequenceHeader.style.flexDirection = FlexDirection.Row;
        sequenceHeader.style.alignItems = Align.Center;

        actionCountLabel = new Label();
        actionCountLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
        actionCountLabel.style.flexGrow = 1;
        sequenceHeader.Add(actionCountLabel);

        var addActionButton = new Button { text = "Add Action \u25BE" };
        addActionButton.clicked += () => ShowAddActionMenu(addActionButton);
        sequenceHeader.Add(addActionButton);

        duplicateActionButton = CutsceneEditorUi.CreateToolbarButton(
            "Duplicate",
            DuplicateSelectedAction);
        deleteActionButton = CutsceneEditorUi.CreateToolbarButton(
            "Delete",
            DeleteSelectedAction);
        sequenceHeader.Add(duplicateActionButton);
        sequenceHeader.Add(deleteActionButton);
        sequenceBox.Add(sequenceHeader);

        actionList = new ListView
        {
            makeItem = MakeActionListItem,
            bindItem = BindActionListItem,
            unbindItem = UnbindActionListItem,
            reorderable = true,
            reorderMode = ListViewReorderMode.Animated,
            showAddRemoveFooter = false,
            showBoundCollectionSize = false,
            showAlternatingRowBackgrounds = AlternatingRowBackground.ContentOnly,
            showBorder = true,
            selectionType = SelectionType.Single,
            virtualizationMethod = CollectionVirtualizationMethod.FixedHeight,
            fixedItemHeight = 30
        };
        actionList.style.marginTop = 5;
        actionList.BindProperty(actionsProperty);
        actionList.selectedIndicesChanged += OnSelectedActionChanged;
        actionList.itemIndexChanged += OnActionIndexChanged;
        sequenceBox.Add(actionList);

        var listFooter = new VisualElement();
        listFooter.style.flexDirection = FlexDirection.Row;
        listFooter.style.justifyContent = Justify.FlexEnd;
        listFooter.style.marginTop = 4;

        var addNewActionButton = new Button { text = "Add New Action \u25BE" };
        addNewActionButton.clicked += () => ShowAddActionMenu(addNewActionButton);
        listFooter.Add(addNewActionButton);

        clearActionsButton = new Button(ClearAllActions) { text = "Clear All Actions" };
        clearActionsButton.style.marginLeft = 3;
        listFooter.Add(clearActionsButton);
        sequenceBox.Add(listFooter);

        actionDetails = new VisualElement();
        actionDetails.style.marginTop = 10;
        Add(actionDetails);

        knownActionCount = actionsProperty.arraySize;
        selectedActionIndex = knownActionCount > 0 ? 0 : -1;
        RefreshSequenceView(true);
    }

    private VisualElement MakeActionListItem()
    {
        var row = new VisualElement();
        row.style.flexDirection = FlexDirection.Row;
        row.style.alignItems = Align.Center;
        row.style.paddingLeft = 6;
        row.style.paddingRight = 6;

        var label = new Label { name = "action-summary" };
        label.style.flexGrow = 1;
        label.style.whiteSpace = WhiteSpace.NoWrap;
        label.style.overflow = Overflow.Hidden;
        label.style.textOverflow = TextOverflow.Ellipsis;
        row.Add(label);
        return row;
    }

    private void BindActionListItem(VisualElement element, int index)
    {
        var label = element.Q<Label>("action-summary");
        if (label == null)
            return;

        label.text = CutsceneSequenceOperations.GetActionSummary(actionsProperty, index);
        label.tooltip = label.text;
    }

    private static void UnbindActionListItem(VisualElement element, int index)
    {
        var label = element.Q<Label>("action-summary");
        if (label == null)
            return;

        label.text = string.Empty;
        label.tooltip = string.Empty;
    }

    private void RebuildSelectedAction()
    {
        actionDetails.Unbind();
        actionDetails.Clear();

        if (actionsProperty.arraySize == 0)
        {
            knownSelectedActionType = -1;
            actionDetails.Add(new HelpBox(
                "Add an action to begin authoring the cutscene.",
                HelpBoxMessageType.Info));
            return;
        }

        selectedActionIndex = Mathf.Clamp(selectedActionIndex, 0, actionsProperty.arraySize - 1);
        var action = actionsProperty.GetArrayElementAtIndex(selectedActionIndex);
        var typeProperty = action.FindPropertyRelative("cutsceneAction");
        knownSelectedActionType = typeProperty.enumValueIndex;

        actionDetails.Add(CutsceneEditorUi.CreateSectionTitle(
            $"Selected Action {selectedActionIndex + 1:00}"));
        var selectedIndex = selectedActionIndex;
        var inspector = new IMGUIContainer(() => actionInspector.Draw(selectedIndex));
        inspector.style.marginTop = 2;
        actionDetails.Add(inspector);
    }

    private void BuildDialogueDetails(VisualElement container, SerializedProperty action)
    {
        BuildTargetActorPicker(container, action);

        var presentationMode = (TempCutsceneData.DialoguePresentationMode)action
            .FindPropertyRelative("dialoguePresentationMode")
            .enumValueIndex;
        if (presentationMode == TempCutsceneData.DialoguePresentationMode.LegacyStoredValues)
            BuildLegacyDialoguePresentation(container, action);
        else
            BuildActorDataDialoguePresentation(container, action);

        container.Add(CutsceneEditorUi.CreateBoundPropertyField(
            action.FindPropertyRelative("dialogueAnimations"),
            "Dialogue Animations"));
        container.Add(new HelpBox(
            "Actors animate in parallel. Constant flip-only clips set facing without interrupting animation. Other clips for the same actor play in list order, one cycle each before the next clip. Facing persists until replaced or the cutscene ends. Queues restart on the next dialogue line.",
            HelpBoxMessageType.Info));
        container.Add(CutsceneEditorUi.CreateBoundPropertyField(
            action.FindPropertyRelative("dialogueGroup"),
            "Dialogue Lines"));
        BuildSoundEffectDetails(container, action);
    }

    private void BuildTargetActorPicker(VisualElement container, SerializedProperty action)
    {
        var targetActorProperty = action.FindPropertyRelative("targetActor");
        var currentActor = targetActorProperty.objectReferenceValue as ActorData;
        var sceneActors = CutsceneActorDiscovery.FindActorsInBuilderScene(
            cutsceneBuilder);
        var currentActorIsInScene = currentActor == null || sceneActors.Contains(currentActor);
        var actorLabels = BuildActorLabels(sceneActors);

        if (!currentActorIsInScene)
        {
            container.Add(new HelpBox(
                "The existing Target Actor Data reference is not present in this scene. It has been preserved for backward compatibility. Choose a scene actor below to replace it, or keep the existing reference.",
                HelpBoxMessageType.Warning));

            var existingActorField = new ObjectField("Existing Target Actor Data")
            {
                objectType = typeof(ActorData),
                allowSceneObjects = false,
                value = currentActor
            };
            existingActorField.SetEnabled(false);
            container.Add(existingActorField);

            var replacementLabels = new List<string> { "Keep Existing Reference", "None" };
            replacementLabels.AddRange(actorLabels);
            var replacementActors = new List<ActorData> { currentActor, null };
            replacementActors.AddRange(sceneActors);

            var replacementField = new DropdownField(
                "Replace Target Actor",
                replacementLabels,
                0);
            replacementField.RegisterValueChangedCallback(_ =>
            {
                if (replacementField.index <= 0)
                    return;

                SetTargetActor(targetActorProperty, replacementActors[replacementField.index]);
            });
            container.Add(replacementField);
            return;
        }

        var labels = new List<string> { "None" };
        labels.AddRange(actorLabels);
        var actors = new List<ActorData> { null };
        actors.AddRange(sceneActors);
        var selectedIndex = currentActor == null
            ? 0
            : sceneActors.IndexOf(currentActor) + 1;

        var targetActorField = new DropdownField(
            "Target Actor Data",
            labels,
            Mathf.Max(0, selectedIndex));
        targetActorField.RegisterValueChangedCallback(_ =>
            SetTargetActor(targetActorProperty, actors[targetActorField.index]));
        container.Add(targetActorField);
    }

    private void BuildLegacyDialoguePresentation(
        VisualElement container,
        SerializedProperty action)
    {
        container.Add(new HelpBox(
            "Legacy dialogue presentation: this action continues to use its stored Speaker Name and Nameplate Color exactly as authored, along with the textbox's default voice settings. ActorData changes do not alter it.",
            HelpBoxMessageType.Info));
        container.Add(CutsceneEditorUi.CreateBoundPropertyField(
            action.FindPropertyRelative("speakerName"),
            "Stored Speaker Name"));
        container.Add(CutsceneEditorUi.CreateBoundPropertyField(
            action.FindPropertyRelative("nameplateColor"),
            "Stored Nameplate Color"));

        var buttonRow = new VisualElement();
        buttonRow.style.flexDirection = FlexDirection.Row;
        buttonRow.style.justifyContent = Justify.FlexEnd;
        buttonRow.style.marginBottom = 3;

        var copyActorValuesButton = new Button(() => ApplyActorDefaults(action))
        {
            text = "Copy Actor Values into Legacy Fields"
        };
        copyActorValuesButton.SetEnabled(
            action.FindPropertyRelative("targetActor").objectReferenceValue != null);
        buttonRow.Add(copyActorValuesButton);

        var upgradeButton = new Button(() => UpgradeLegacyDialoguePresentation(action))
        {
            text = "Upgrade to ActorData Defaults..."
        };
        upgradeButton.style.marginLeft = 3;
        buttonRow.Add(upgradeButton);
        container.Add(buttonRow);
    }

    private void BuildActorDataDialoguePresentation(
        VisualElement container,
        SerializedProperty action)
    {
        var actor = action.FindPropertyRelative("targetActor").objectReferenceValue as ActorData;
        container.Add(new HelpBox(
            actor != null
                ? "Speaker Name, Nameplate Color, Actor Voice, and Actor Voice Pitch inherit from Target Actor Data unless their individual override is enabled."
                : "No Target Actor Data is selected, so the stored fallback speaker and voice settings are used.",
            actor != null ? HelpBoxMessageType.Info : HelpBoxMessageType.Warning));

        var overrideNameProperty = action.FindPropertyRelative("overrideSpeakerName");
        var overrideNameField = CutsceneEditorUi.CreateBoundPropertyField(
            overrideNameProperty,
            "Override Speaker Name");
        overrideNameField.RegisterCallback<SerializedPropertyChangeEvent>(_ =>
            ScheduleSelectedActionRebuild());
        container.Add(overrideNameField);

        if (actor == null || overrideNameProperty.boolValue)
        {
            container.Add(CutsceneEditorUi.CreateBoundPropertyField(
                action.FindPropertyRelative("speakerName"),
                actor == null ? "Fallback Speaker Name" : "Speaker Name Override"));
        }
        else
        {
            var inheritedName = new TextField("Inherited Speaker Name")
            {
                value = actor.actorName
            };
            inheritedName.SetEnabled(false);
            container.Add(inheritedName);
        }

        var overrideColorProperty = action.FindPropertyRelative("overrideNameplateColor");
        var overrideColorField = CutsceneEditorUi.CreateBoundPropertyField(
            overrideColorProperty,
            "Override Nameplate Color");
        overrideColorField.RegisterCallback<SerializedPropertyChangeEvent>(_ =>
            ScheduleSelectedActionRebuild());
        container.Add(overrideColorField);

        if (actor == null || overrideColorProperty.boolValue)
        {
            container.Add(CutsceneEditorUi.CreateBoundPropertyField(
                action.FindPropertyRelative("nameplateColor"),
                actor == null ? "Fallback Nameplate Color" : "Nameplate Color Override"));
        }
        else
        {
            var inheritedColor = new ColorField("Inherited Nameplate Color")
            {
                value = actor.actorThemeColor
            };
            inheritedColor.SetEnabled(false);
            container.Add(inheritedColor);
        }

        var overrideVoiceProperty = action.FindPropertyRelative("overrideActorVoice");
        var overrideVoiceField = CutsceneEditorUi.CreateBoundPropertyField(
            overrideVoiceProperty,
            "Override Actor Voice");
        overrideVoiceField.RegisterCallback<SerializedPropertyChangeEvent>(_ =>
            ScheduleSelectedActionRebuild());
        container.Add(overrideVoiceField);

        if (actor == null || overrideVoiceProperty.boolValue)
        {
            container.Add(CutsceneEditorUi.CreateBoundPropertyField(
                action.FindPropertyRelative("actorVoice"),
                actor == null ? "Fallback Actor Voice" : "Actor Voice Override"));
        }
        else
        {
            var inheritedVoice = new ObjectField("Inherited Actor Voice")
            {
                objectType = typeof(AudioClip),
                allowSceneObjects = false,
                value = actor.actorVoice
            };
            inheritedVoice.SetEnabled(false);
            container.Add(inheritedVoice);
        }

        var overridePitchProperty = action.FindPropertyRelative("overrideActorVoicePitch");
        var overridePitchField = CutsceneEditorUi.CreateBoundPropertyField(
            overridePitchProperty,
            "Override Actor Voice Pitch");
        overridePitchField.RegisterCallback<SerializedPropertyChangeEvent>(_ =>
            ScheduleSelectedActionRebuild());
        container.Add(overridePitchField);

        if (actor == null || overridePitchProperty.boolValue)
        {
            container.Add(CutsceneEditorUi.CreateBoundPropertyField(
                action.FindPropertyRelative("actorVoicePitch"),
                actor == null ? "Fallback Actor Voice Pitch" : "Actor Voice Pitch Override"));
        }
        else
        {
            var inheritedPitch = new FloatField("Inherited Actor Voice Pitch")
            {
                value = actor.actorVoicePitch
            };
            inheritedPitch.SetEnabled(false);
            container.Add(inheritedPitch);
        }
    }

    private void BuildActorAnimationDetails(VisualElement container, SerializedProperty action)
    {
        container.Add(new HelpBox(
            "The runtime broadcasts this clip array to every AnimationHandler. Each actor plays the first compatible clip in its Animator Controller, and the action waits only for animations that actually start.",
            HelpBoxMessageType.Info));
        container.Add(CutsceneEditorUi.CreateBoundPropertyField(
            action.FindPropertyRelative("animationClips"),
            "Actor Animation Clips"));
        BuildSoundEffectDetails(container, action);
    }

    private void BuildSoundEffectDetails(
        VisualElement container,
        SerializedProperty action)
    {
        container.Add(CutsceneEditorUi.CreateSectionTitle("Sound Effect"));
        var playSoundProperty = action.FindPropertyRelative("playSoundEffect");
        var playSoundField = CutsceneEditorUi.CreateBoundPropertyField(
            playSoundProperty,
            "Play Sound Effect");
        playSoundField.RegisterCallback<SerializedPropertyChangeEvent>(_ =>
            ScheduleSelectedActionRebuild());
        container.Add(playSoundField);

        if (!playSoundProperty.boolValue)
            return;

        container.Add(new HelpBox(
            "This one-shot sound starts after the configured delay and does not block the cutscene action from completing.",
            HelpBoxMessageType.Info));
        container.Add(CutsceneEditorUi.CreateBoundPropertyField(
            action.FindPropertyRelative("soundEffect"),
            "Audio Clip"));
        container.Add(CutsceneEditorUi.CreateBoundPropertyField(
            action.FindPropertyRelative("soundEffectDelay"),
            "Delay (Seconds)"));
        container.Add(CutsceneEditorUi.CreateBoundPropertyField(
            action.FindPropertyRelative("soundEffectVolume"),
            "Volume"));
    }

    private void BuildScreenEffectDetails(VisualElement container, SerializedProperty action)
    {
        var settingsMode = (TempCutsceneData.FadeSettingsMode)action
            .FindPropertyRelative("fadeSettingsMode")
            .enumValueIndex;

        if (settingsMode == TempCutsceneData.FadeSettingsMode.LegacySpeed)
        {
            BuildLegacyScreenEffectDetails(container, action);
            return;
        }

        container.Add(new HelpBox(
            "Fade In and Fade Out use black over 0.5 seconds by default. Enable Override Fade Settings only when this action needs a different color or duration.",
            HelpBoxMessageType.Info));

        var effectProperty = action.FindPropertyRelative("screenEffect");
        var effectField = CutsceneEditorUi.CreateBoundPropertyField(
            effectProperty,
            "Screen Effect");
        effectField.RegisterCallback<SerializedPropertyChangeEvent>(_ =>
            ScheduleSelectedActionRebuild());
        container.Add(effectField);

        var overrideProperty = action.FindPropertyRelative("overrideFadeSettings");
        var overrideField = CutsceneEditorUi.CreateBoundPropertyField(
            overrideProperty,
            "Override Fade Settings");
        overrideField.RegisterCallback<SerializedPropertyChangeEvent>(_ =>
            ScheduleSelectedActionRebuild());
        container.Add(overrideField);

        if (overrideProperty.boolValue)
        {
            container.Add(CutsceneEditorUi.CreateBoundPropertyField(
                action.FindPropertyRelative("overlayColor"),
                "Overlay Color"));
            container.Add(CutsceneEditorUi.CreateBoundPropertyField(
                action.FindPropertyRelative("fadeDuration"),
                "Fade Duration (Seconds)"));
        }
        else
        {
            container.Add(new HelpBox(
                "Resolved settings: black, 0.5 seconds.",
                HelpBoxMessageType.None));
        }

        var effect = (TempCutsceneData.ScreenEffect)effectProperty.enumValueIndex;
        if (effect == TempCutsceneData.ScreenEffect.FadeCustom)
        {
            container.Add(CutsceneEditorUi.CreateBoundPropertyField(
                action.FindPropertyRelative("targetAlpha"),
                "Target Alpha"));
        }
        else if (effect == TempCutsceneData.ScreenEffect.Confetti)
        {
            container.Add(new HelpBox(
                "Confetti does not yet have a dedicated runtime implementation. Its stored target alpha is preserved.",
                HelpBoxMessageType.Warning));
        }
    }

    private void BuildLegacyScreenEffectDetails(
        VisualElement container,
        SerializedProperty action)
    {
        container.Add(new HelpBox(
            "Legacy fade: this action keeps its stored color, alpha-units-per-second speed, and target alpha exactly as authored. It is not changed merely by opening this inspector.",
            HelpBoxMessageType.Info));
        container.Add(CutsceneEditorUi.CreateBoundPropertyField(
            action.FindPropertyRelative("screenEffect"),
            "Stored Screen Effect"));
        container.Add(CutsceneEditorUi.CreateBoundPropertyField(
            action.FindPropertyRelative("overlayColor"),
            "Overlay Color"));
        container.Add(CutsceneEditorUi.CreateBoundPropertyField(
            action.FindPropertyRelative("fadeSpeed"),
            "Fade Speed (Alpha Per Second)"));
        container.Add(CutsceneEditorUi.CreateBoundPropertyField(
            action.FindPropertyRelative("targetAlpha"),
            "Target Alpha"));

        var upgradeButton = new Button(() => UpgradeLegacyFadeAction(action))
        {
            text = "Upgrade to Duration-Based Fade..."
        };
        upgradeButton.style.marginTop = 5;
        container.Add(upgradeButton);
    }

    private void UpgradeLegacyFadeAction(SerializedProperty action)
    {
        if (!EditorUtility.DisplayDialog(
                "Upgrade Fade Action",
                "This changes the selected action from speed-based timing to duration-based timing. Its current color will be preserved as an override, but the duration will start at 0.5 seconds because a legacy speed cannot be converted without knowing the runtime starting alpha. Fade In and Fade Out will also begin resolving their semantic target alpha.",
                "Upgrade",
                "Cancel"))
            return;

        Undo.RecordObject(sequenceAsset, "Upgrade Cutscene Fade Action");
        action.FindPropertyRelative("fadeSettingsMode").enumValueIndex =
            (int)TempCutsceneData.FadeSettingsMode.PresetDuration;
        action.FindPropertyRelative("overrideFadeSettings").boolValue = true;
        action.FindPropertyRelative("fadeDuration").floatValue =
            TempCutsceneData.DefaultFadeDuration;
        sequenceSerializedObject.ApplyModifiedProperties();
        EditorUtility.SetDirty(sequenceAsset);
        RefreshSequenceView(true);
    }

    private static List<string> BuildActorLabels(IReadOnlyList<ActorData> actors)
    {
        var actorNameCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var actor in actors)
        {
            var actorName = GetActorDisplayName(actor);
            actorNameCounts.TryGetValue(actorName, out var count);
            actorNameCounts[actorName] = count + 1;
        }

        var labels = new List<string>(actors.Count);
        foreach (var actor in actors)
        {
            var actorName = GetActorDisplayName(actor);
            if (actorNameCounts[actorName] == 1)
            {
                labels.Add(actorName);
                continue;
            }

            var assetPath = AssetDatabase.GetAssetPath(actor);
            labels.Add($"{actorName} ({(string.IsNullOrEmpty(assetPath) ? actor.name : assetPath)})");
        }

        return labels;
    }

    private static string GetActorDisplayName(ActorData actor)
    {
        return !string.IsNullOrWhiteSpace(actor.actorName)
            ? actor.actorName
            : actor.name;
    }

    private void SetTargetActor(SerializedProperty targetActorProperty, ActorData actor)
    {
        if (targetActorProperty.objectReferenceValue == actor)
            return;

        Undo.RecordObject(sequenceAsset, "Change Cutscene Target Actor");
        targetActorProperty.objectReferenceValue = actor;
        sequenceSerializedObject.ApplyModifiedProperties();
        EditorUtility.SetDirty(sequenceAsset);
        RefreshSequenceView(true);
    }

    private void UpgradeLegacyDialoguePresentation(SerializedProperty action)
    {
        if (!EditorUtility.DisplayDialog(
                "Upgrade Dialogue Presentation",
                "This makes the selected action inherit its speaker name, nameplate color, voice clip, and voice pitch from Target Actor Data. Its stored values remain available as fallbacks and can be enabled as individual overrides.",
                "Upgrade",
                "Cancel"))
            return;

        Undo.RecordObject(sequenceAsset, "Upgrade Cutscene Dialogue Presentation");
        action.FindPropertyRelative("dialoguePresentationMode").enumValueIndex =
            (int)TempCutsceneData.DialoguePresentationMode.ActorDataDefaults;
        action.FindPropertyRelative("overrideSpeakerName").boolValue = false;
        action.FindPropertyRelative("overrideNameplateColor").boolValue = false;
        action.FindPropertyRelative("overrideActorVoice").boolValue = false;
        action.FindPropertyRelative("overrideActorVoicePitch").boolValue = false;
        sequenceSerializedObject.ApplyModifiedProperties();
        EditorUtility.SetDirty(sequenceAsset);
        RefreshSequenceView(true);
    }

    private void ScheduleSelectedActionRebuild()
    {
        schedule.Execute(() =>
        {
            sequenceSerializedObject.UpdateIfRequiredOrScript();
            RebuildSelectedAction();
            RefreshActionSummariesIfChanged();
        });
    }

    private void ApplyActorDefaults(SerializedProperty action)
    {
        var actor = action.FindPropertyRelative("targetActor").objectReferenceValue as ActorData;
        if (actor == null)
            return;

        Undo.RecordObject(sequenceAsset, "Copy Cutscene Actor Values");
        action.FindPropertyRelative("speakerName").stringValue = actor.actorName;
        action.FindPropertyRelative("nameplateColor").colorValue = actor.actorThemeColor;
        action.FindPropertyRelative("actorVoice").objectReferenceValue = actor.actorVoice;
        action.FindPropertyRelative("actorVoicePitch").floatValue = actor.actorVoicePitch;
        sequenceSerializedObject.ApplyModifiedProperties();
        EditorUtility.SetDirty(sequenceAsset);
        RefreshActionSummariesIfChanged();
    }

    private void OnSelectedActionChanged(IEnumerable<int> indices)
    {
        var nextIndex = -1;
        foreach (var index in indices)
        {
            nextIndex = index;
            break;
        }

        if (nextIndex < 0 || nextIndex == selectedActionIndex)
            return;

        selectedActionIndex = nextIndex;
        RebuildSelectedAction();
        UpdateToolbarState();
    }

    private void OnActionIndexChanged(int sourceIndex, int destinationIndex)
    {
        selectedActionIndex = destinationIndex;
        actionList.schedule.Execute(() =>
        {
            sequenceSerializedObject.UpdateIfRequiredOrScript();
            actionList.RefreshItems();
            actionList.selectedIndex = selectedActionIndex;
            RebuildSelectedAction();
        });
    }

    private void OnSequenceSerializedObjectChanged(SerializedObject changedObject)
    {
        if (changedObject == null)
            return;

        var actionCountChanged = knownActionCount != actionsProperty.arraySize;
        var selectedTypeChanged = false;

        if (selectedActionIndex >= 0 && selectedActionIndex < actionsProperty.arraySize)
        {
            var currentType = actionsProperty
                .GetArrayElementAtIndex(selectedActionIndex)
                .FindPropertyRelative("cutsceneAction")
                .enumValueIndex;
            selectedTypeChanged = currentType != knownSelectedActionType;
        }

        knownActionCount = actionsProperty.arraySize;
        RefreshActionSummariesIfChanged();
        UpdateListHeight();
        UpdateToolbarState();

        if (!actionCountChanged && !selectedTypeChanged)
            return;

        selectedActionIndex = knownActionCount > 0
            ? Mathf.Clamp(selectedActionIndex, 0, knownActionCount - 1)
            : -1;
        RebuildSelectedAction();
    }

    private void RefreshActionSummariesIfChanged(bool force = false)
    {
        var summariesChanged = force || knownActionSummaries.Count != actionsProperty.arraySize;
        var currentSummaries = new List<string>(actionsProperty.arraySize);

        for (var index = 0; index < actionsProperty.arraySize; index++)
        {
            var summary = CutsceneSequenceOperations.GetActionSummary(actionsProperty, index);
            currentSummaries.Add(summary);

            if (!summariesChanged && knownActionSummaries[index] != summary)
                summariesChanged = true;
        }

        if (!summariesChanged)
            return;

        knownActionSummaries.Clear();
        knownActionSummaries.AddRange(currentSummaries);
        actionList.RefreshItems();
    }

    private void ShowAddActionMenu(Button button)
    {
        var menu = new GenericDropdownMenu();
        menu.AddItem("Show Dialogue", false,
            _ => AddAction(TempCutsceneData.CutsceneAction.ShowDialogue), null);
        menu.AddItem("Play Actor Animation", false,
            _ => AddAction(TempCutsceneData.CutsceneAction.PlayActorAnimation), null);
        menu.AddItem("Play Screen Effect", false,
            _ => AddAction(TempCutsceneData.CutsceneAction.PlayScreenEffect), null);
        menu.AddItem("Change Music", false,
            _ => AddAction(TempCutsceneData.CutsceneAction.ChangeMusic), null);
        menu.DropDown(button.worldBound, button, true, false);
    }

    private void AddAction(TempCutsceneData.CutsceneAction type)
    {
        selectedActionIndex = CutsceneSequenceOperations.AddAction(
            sequenceSerializedObject,
            type);
        RefreshSequenceView(true);
    }

    private void DuplicateSelectedAction()
    {
        if (!HasValidSelection())
            return;

        selectedActionIndex = CutsceneSequenceOperations.DuplicateAction(
            sequenceSerializedObject,
            selectedActionIndex);
        RefreshSequenceView(true);
    }

    private void DeleteSelectedAction()
    {
        if (!HasValidSelection())
            return;

        selectedActionIndex = CutsceneSequenceOperations.DeleteAction(
            sequenceSerializedObject,
            selectedActionIndex);
        RefreshSequenceView(true);
    }

    private void ClearAllActions()
    {
        if (actionsProperty.arraySize == 0)
            return;

        if (!EditorUtility.DisplayDialog(
                "Clear Cutscene Sequence",
                $"Remove all {actionsProperty.arraySize} actions from {sequenceAsset.name}? This operation can be undone.",
                "Clear All",
                "Cancel"))
            return;

        CutsceneSequenceOperations.ClearActions(sequenceSerializedObject);
        selectedActionIndex = -1;
        RefreshSequenceView(true);
    }

    private void RefreshSequenceView(bool selectCurrentAction)
    {
        sequenceSerializedObject.UpdateIfRequiredOrScript();
        knownActionCount = actionsProperty.arraySize;
        RefreshActionSummariesIfChanged(true);
        UpdateListHeight();
        UpdateToolbarState();
        RebuildSelectedAction();

        if (!selectCurrentAction || selectedActionIndex < 0)
            return;

        actionList.schedule.Execute(() =>
        {
            if (selectedActionIndex < actionsProperty.arraySize)
                actionList.selectedIndex = selectedActionIndex;
        });
    }

    private void UpdateListHeight()
    {
        var rowCount = Mathf.Max(1, actionsProperty.arraySize);
        actionList.style.height = Mathf.Clamp(rowCount * 30 + 2, 62, 332);
    }

    private void UpdateToolbarState()
    {
        var actionCount = actionsProperty.arraySize;
        var noun = actionCount == 1 ? "action" : "actions";
        actionCountLabel.text = $"Sequence — {actionCount} {noun}";
        var hasSelection = HasValidSelection();
        duplicateActionButton.SetEnabled(hasSelection);
        deleteActionButton.SetEnabled(hasSelection);
        clearActionsButton.SetEnabled(actionCount > 0);
    }

    private bool HasValidSelection()
    {
        return selectedActionIndex >= 0 && selectedActionIndex < actionsProperty.arraySize;
    }

}

internal static class CutsceneEditorUi
{
    internal static PropertyField CreateBoundPropertyField(
        SerializedProperty property,
        string label)
    {
        var field = new PropertyField(property, label);
        field.BindProperty(property);
        return field;
    }

    internal static Button CreateToolbarButton(string text, System.Action clicked)
    {
        var button = new Button(clicked) { text = text };
        button.style.marginLeft = 3;
        return button;
    }

    internal static Label CreateSectionTitle(string text)
    {
        var label = new Label(text);
        label.style.unityFontStyleAndWeight = FontStyle.Bold;
        label.style.marginTop = 8;
        label.style.marginBottom = 3;
        return label;
    }

    internal static Box CreateSectionBox()
    {
        var box = new Box();
        box.style.paddingTop = 5;
        box.style.paddingBottom = 5;
        box.style.paddingLeft = 5;
        box.style.paddingRight = 5;
        return box;
    }
}

internal sealed class CutsceneActionIMGUI
{
    private readonly DialogueSequence sequenceAsset;
    private readonly SerializedObject sequenceSerializedObject;
    private readonly CutsceneBuilder cutsceneBuilder;
    private readonly System.Action changed;

    internal CutsceneActionIMGUI(
        DialogueSequence sequenceAsset,
        SerializedObject sequenceSerializedObject,
        CutsceneBuilder cutsceneBuilder,
        System.Action changed)
    {
        this.sequenceAsset = sequenceAsset;
        this.sequenceSerializedObject = sequenceSerializedObject;
        this.cutsceneBuilder = cutsceneBuilder;
        this.changed = changed;
    }

    internal void Draw(int selectedActionIndex)
    {
        sequenceSerializedObject.UpdateIfRequiredOrScript();
        var actions = CutsceneSequenceOperations.GetActionsProperty(
            sequenceSerializedObject);
        if (selectedActionIndex < 0 || selectedActionIndex >= actions.arraySize)
            return;

        var action = actions.GetArrayElementAtIndex(selectedActionIndex);
        var typeProperty = action.FindPropertyRelative("cutsceneAction");
        var type = (TempCutsceneData.CutsceneAction)typeProperty.enumValueIndex;

        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            EditorGUILayout.PropertyField(typeProperty, new GUIContent("Action Type"));
            switch (type)
            {
                case TempCutsceneData.CutsceneAction.ShowDialogue:
                    DrawDialogue(action);
                    break;
                case TempCutsceneData.CutsceneAction.PlayActorAnimation:
                    DrawActorAnimation(action);
                    break;
                case TempCutsceneData.CutsceneAction.PlayScreenEffect:
                    DrawScreenEffect(action);
                    break;
                case TempCutsceneData.CutsceneAction.ChangeMusic:
                    DrawMusic(action);
                    break;
            }
        }

        if (!sequenceSerializedObject.ApplyModifiedProperties())
            return;

        EditorUtility.SetDirty(sequenceAsset);
        changed?.Invoke();
    }

    private void DrawDialogue(SerializedProperty action)
    {
        DrawTargetActor(action);
        var mode = (TempCutsceneData.DialoguePresentationMode)action
            .FindPropertyRelative("dialoguePresentationMode")
            .enumValueIndex;
        if (mode == TempCutsceneData.DialoguePresentationMode.LegacyStoredValues)
            DrawLegacyDialogue(action);
        else
            DrawActorDefaultsDialogue(action);

        EditorGUILayout.PropertyField(
            action.FindPropertyRelative("dialogueAnimations"),
            new GUIContent("Dialogue Animations"),
            true);
        EditorGUILayout.HelpBox(
            "Actors animate in parallel. Constant flip-only clips set facing without interrupting animation. Other clips for the same actor play in list order, one cycle each before the next clip. Facing persists until replaced or the cutscene ends. Queues restart on the next dialogue line.",
            MessageType.Info);
        EditorGUILayout.PropertyField(
            action.FindPropertyRelative("dialogueGroup"),
            new GUIContent("Dialogue Lines"),
            true);
        DrawSoundEffect(action);
    }

    private void DrawTargetActor(SerializedProperty action)
    {
        var targetProperty = action.FindPropertyRelative("targetActor");
        var currentActor = targetProperty.objectReferenceValue as ActorData;
        var sceneActors = CutsceneActorDiscovery.FindActorsInBuilderScene(
            cutsceneBuilder);
        var actorLabels = BuildActorLabels(sceneActors);
        var currentActorIsInScene = currentActor == null || sceneActors.Contains(currentActor);

        if (!currentActorIsInScene)
        {
            EditorGUILayout.HelpBox(
                "The existing Target Actor Data reference is not present in this scene. It remains unchanged until you explicitly replace or clear it.",
                MessageType.Warning);
            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.ObjectField(
                    "Existing Target Actor Data",
                    currentActor,
                    typeof(ActorData),
                    false);
            }

            var labels = new List<string> { "Keep Existing Reference", "None" };
            labels.AddRange(actorLabels);
            var actors = new List<ActorData> { currentActor, null };
            actors.AddRange(sceneActors);
            var replacementIndex = EditorGUILayout.Popup(
                "Replace Target Actor",
                0,
                labels.ToArray());
            if (replacementIndex > 0)
                SetTargetActor(targetProperty, actors[replacementIndex]);
            return;
        }

        var targetLabels = new List<string> { "None" };
        targetLabels.AddRange(actorLabels);
        var targetActors = new List<ActorData> { null };
        targetActors.AddRange(sceneActors);
        var selectedIndex = currentActor == null
            ? 0
            : sceneActors.IndexOf(currentActor) + 1;
        var nextIndex = EditorGUILayout.Popup(
            "Target Actor Data",
            Mathf.Max(0, selectedIndex),
            targetLabels.ToArray());
        if (nextIndex != selectedIndex)
            SetTargetActor(targetProperty, targetActors[nextIndex]);
    }

    private void DrawLegacyDialogue(SerializedProperty action)
    {
        EditorGUILayout.HelpBox(
            "Legacy dialogue presentation: this action continues to use its stored Speaker Name and Nameplate Color exactly as authored, along with the textbox's default voice settings. ActorData changes do not alter it.",
            MessageType.Info);
        EditorGUILayout.PropertyField(
            action.FindPropertyRelative("speakerName"),
            new GUIContent("Stored Speaker Name"));
        EditorGUILayout.PropertyField(
            action.FindPropertyRelative("nameplateColor"),
            new GUIContent("Stored Nameplate Color"));

        using (new EditorGUILayout.HorizontalScope())
        {
            GUILayout.FlexibleSpace();
            var actor = action.FindPropertyRelative("targetActor").objectReferenceValue as ActorData;
            using (new EditorGUI.DisabledScope(actor == null))
            {
                if (GUILayout.Button("Copy Actor Values into Legacy Fields"))
                    CopyActorValues(action, actor);
            }

            if (GUILayout.Button("Upgrade to ActorData Defaults..."))
                UpgradeLegacyDialogue(action);
        }
    }

    private static void DrawActorDefaultsDialogue(SerializedProperty action)
    {
        var actor = action.FindPropertyRelative("targetActor").objectReferenceValue as ActorData;
        EditorGUILayout.HelpBox(
            actor != null
                ? "Speaker Name, Nameplate Color, Actor Voice, and Actor Voice Pitch inherit from Target Actor Data unless their individual override is enabled."
                : "No Target Actor Data is selected, so the stored fallback speaker and voice settings are used.",
            actor != null ? MessageType.Info : MessageType.Warning);

        var overrideName = action.FindPropertyRelative("overrideSpeakerName");
        EditorGUILayout.PropertyField(overrideName, new GUIContent("Override Speaker Name"));
        if (actor == null || overrideName.boolValue)
        {
            EditorGUILayout.PropertyField(
                action.FindPropertyRelative("speakerName"),
                new GUIContent(actor == null ? "Fallback Speaker Name" : "Speaker Name Override"));
        }
        else
        {
            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.TextField("Inherited Speaker Name", actor.actorName);
        }

        var overrideColor = action.FindPropertyRelative("overrideNameplateColor");
        EditorGUILayout.PropertyField(overrideColor, new GUIContent("Override Nameplate Color"));
        if (actor == null || overrideColor.boolValue)
        {
            EditorGUILayout.PropertyField(
                action.FindPropertyRelative("nameplateColor"),
                new GUIContent(actor == null ? "Fallback Nameplate Color" : "Nameplate Color Override"));
        }
        else
        {
            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.ColorField("Inherited Nameplate Color", actor.actorThemeColor);
        }

        var overrideVoice = action.FindPropertyRelative("overrideActorVoice");
        EditorGUILayout.PropertyField(overrideVoice, new GUIContent("Override Actor Voice"));
        if (actor == null || overrideVoice.boolValue)
        {
            EditorGUILayout.PropertyField(
                action.FindPropertyRelative("actorVoice"),
                new GUIContent(actor == null ? "Fallback Actor Voice" : "Actor Voice Override"));
        }
        else
        {
            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.ObjectField(
                    "Inherited Actor Voice",
                    actor.actorVoice,
                    typeof(AudioClip),
                    false);
        }

        var overridePitch = action.FindPropertyRelative("overrideActorVoicePitch");
        EditorGUILayout.PropertyField(
            overridePitch,
            new GUIContent("Override Actor Voice Pitch"));
        if (actor == null || overridePitch.boolValue)
        {
            EditorGUILayout.PropertyField(
                action.FindPropertyRelative("actorVoicePitch"),
                new GUIContent(
                    actor == null
                        ? "Fallback Actor Voice Pitch"
                        : "Actor Voice Pitch Override"));
        }
        else
        {
            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.FloatField(
                    "Inherited Actor Voice Pitch",
                    actor.actorVoicePitch);
        }
    }

    private void DrawActorAnimation(SerializedProperty action)
    {
        EditorGUILayout.HelpBox(
            "Each active AnimationHandler plays the first compatible clip in this array. The action waits only for animations that actually start.",
            MessageType.Info);
        EditorGUILayout.PropertyField(
            action.FindPropertyRelative("animationClips"),
            new GUIContent("Actor Animation Clips"),
            true);
        DrawSoundEffect(action);
    }

    private static void DrawSoundEffect(SerializedProperty action)
    {
        EditorGUILayout.Space(4f);
        EditorGUILayout.LabelField("Sound Effect", EditorStyles.boldLabel);
        var enabled = action.FindPropertyRelative("playSoundEffect");
        EditorGUILayout.PropertyField(enabled, new GUIContent("Play Sound Effect"));
        if (!enabled.boolValue)
            return;

        EditorGUILayout.HelpBox(
            "This one-shot starts after the configured delay and does not block the cutscene action.",
            MessageType.Info);
        EditorGUILayout.PropertyField(
            action.FindPropertyRelative("soundEffect"),
            new GUIContent("Audio Clip"));
        EditorGUILayout.PropertyField(
            action.FindPropertyRelative("soundEffectDelay"),
            new GUIContent("Delay (Seconds)"));
        EditorGUILayout.PropertyField(
            action.FindPropertyRelative("soundEffectVolume"),
            new GUIContent("Volume"));
    }

    private static void DrawMusic(SerializedProperty action)
    {
        var presetProperty = action.FindPropertyRelative("musicTransitionPreset");
        EditorGUILayout.PropertyField(presetProperty, new GUIContent("Transition Preset"));
        var preset = (TempCutsceneData.MusicTransitionPreset)presetProperty.enumValueIndex;
        if (preset == TempCutsceneData.MusicTransitionPreset.Custom)
        {
            EditorGUILayout.PropertyField(
                action.FindPropertyRelative("musicStopCurrentOnly"),
                new GUIContent("Stop Current Music Only"));
        }

        var fades = CutsceneSequenceOperations.GetMusicFadeSettings(action);
        if (!fades.StopCurrentOnly)
        {
            var clipProperty = action.FindPropertyRelative("musicClip");
            EditorGUILayout.PropertyField(clipProperty, new GUIContent("Audio Clip"));
            EditorGUILayout.PropertyField(
                action.FindPropertyRelative("musicVolume"),
                new GUIContent("Volume"));
            EditorGUILayout.PropertyField(
                action.FindPropertyRelative("musicLoop"),
                new GUIContent("Loop"));
            if (clipProperty.objectReferenceValue == null)
            {
                EditorGUILayout.HelpBox(
                    "Assign an Audio Clip to play new music. An action without a clip leaves the current music playing.",
                    MessageType.Warning);
            }
        }

        if (preset == TempCutsceneData.MusicTransitionPreset.Custom)
        {
            if (!fades.StopCurrentOnly)
            {
                EditorGUILayout.PropertyField(
                    action.FindPropertyRelative("musicFadeInDuration"),
                    new GUIContent("Fade In (Seconds)"));
            }
            EditorGUILayout.PropertyField(
                action.FindPropertyRelative("musicFadeOutDuration"),
                new GUIContent("Fade Out (Seconds)"));
            EditorGUILayout.HelpBox(
                fades.StopCurrentOnly
                    ? "Fades current music to silence. Set Fade Out to 0 for an immediate stop."
                    : "Fade In and Fade Out run at the same time. Set either duration to 0 for that side of the change to happen immediately.",
                MessageType.Info);
        }
        else
        {
            EditorGUILayout.HelpBox(
                fades.StopCurrentOnly
                    ? $"Fades current music to silence over {fades.FadeOutDuration:0.##} seconds. No new track is started."
                    : $"Current music fades out over {fades.FadeOutDuration:0.##} seconds; new music fades in over {fades.FadeInDuration:0.##} seconds. A duration of 0 means an immediate change.",
                MessageType.Info);
        }

        EditorGUILayout.PropertyField(
            action.FindPropertyRelative("musicDelay"),
            new GUIContent("Delay (Seconds)", "Current music continues during this delay. 0 applies the change without an authored delay."));
        var waitProperty = action.FindPropertyRelative("musicWaitForCompletion");
        EditorGUILayout.PropertyField(waitProperty, new GUIContent("Wait For Completion"));
        EditorGUILayout.HelpBox(
            waitProperty.boolValue
                ? "The next action waits for the delay and fades to finish, rather than for the song to end."
                : "The delay and fades run during following actions. Pending music changes are cancelled when the cutscene ends or is skipped.",
            MessageType.Info);
    }

    private void DrawScreenEffect(SerializedProperty action)
    {
        var mode = (TempCutsceneData.FadeSettingsMode)action
            .FindPropertyRelative("fadeSettingsMode")
            .enumValueIndex;
        if (mode == TempCutsceneData.FadeSettingsMode.LegacySpeed)
        {
            DrawLegacyFade(action);
            return;
        }

        EditorGUILayout.HelpBox(
            "Fade In and Fade Out use black over 0.5 seconds by default. Enable Override Fade Settings only when this action needs a different color or duration.",
            MessageType.Info);
        var effect = action.FindPropertyRelative("screenEffect");
        EditorGUILayout.PropertyField(effect, new GUIContent("Screen Effect"));
        var overrideSettings = action.FindPropertyRelative("overrideFadeSettings");
        EditorGUILayout.PropertyField(overrideSettings, new GUIContent("Override Fade Settings"));
        if (overrideSettings.boolValue)
        {
            EditorGUILayout.PropertyField(
                action.FindPropertyRelative("overlayColor"),
                new GUIContent("Overlay Color"));
            EditorGUILayout.PropertyField(
                action.FindPropertyRelative("fadeDuration"),
                new GUIContent("Fade Duration (Seconds)"));
        }
        else
        {
            EditorGUILayout.HelpBox("Resolved settings: black, 0.5 seconds.", MessageType.None);
        }

        var screenEffect = (TempCutsceneData.ScreenEffect)effect.enumValueIndex;
        if (screenEffect == TempCutsceneData.ScreenEffect.FadeCustom)
        {
            EditorGUILayout.PropertyField(
                action.FindPropertyRelative("targetAlpha"),
                new GUIContent("Target Alpha"));
        }
        else if (screenEffect == TempCutsceneData.ScreenEffect.Confetti)
        {
            EditorGUILayout.HelpBox(
                "Confetti does not yet have a dedicated runtime implementation. Its stored target alpha is preserved.",
                MessageType.Warning);
        }
    }

    private void DrawLegacyFade(SerializedProperty action)
    {
        EditorGUILayout.HelpBox(
            "Legacy fade: this action keeps its stored color, alpha-units-per-second speed, and target alpha exactly as authored.",
            MessageType.Info);
        EditorGUILayout.PropertyField(
            action.FindPropertyRelative("screenEffect"),
            new GUIContent("Stored Screen Effect"));
        EditorGUILayout.PropertyField(
            action.FindPropertyRelative("overlayColor"),
            new GUIContent("Overlay Color"));
        EditorGUILayout.PropertyField(
            action.FindPropertyRelative("fadeSpeed"),
            new GUIContent("Fade Speed (Alpha Per Second)"));
        EditorGUILayout.PropertyField(
            action.FindPropertyRelative("targetAlpha"),
            new GUIContent("Target Alpha"));

        if (GUILayout.Button("Upgrade to Duration-Based Fade..."))
            UpgradeLegacyFade(action);
    }

    private void SetTargetActor(SerializedProperty property, ActorData actor)
    {
        if (property.objectReferenceValue == actor)
            return;

        Undo.RecordObject(sequenceAsset, "Change Cutscene Target Actor");
        property.objectReferenceValue = actor;
    }

    private void CopyActorValues(SerializedProperty action, ActorData actor)
    {
        if (actor == null)
            return;

        Undo.RecordObject(sequenceAsset, "Copy Cutscene Actor Values");
        action.FindPropertyRelative("speakerName").stringValue = actor.actorName;
        action.FindPropertyRelative("nameplateColor").colorValue = actor.actorThemeColor;
        action.FindPropertyRelative("actorVoice").objectReferenceValue = actor.actorVoice;
        action.FindPropertyRelative("actorVoicePitch").floatValue = actor.actorVoicePitch;
    }

    private void UpgradeLegacyDialogue(SerializedProperty action)
    {
        if (!EditorUtility.DisplayDialog(
                "Upgrade Dialogue Presentation",
                "This makes the selected action inherit its speaker name, nameplate color, voice clip, and voice pitch from Target Actor Data. Stored values remain available as fallbacks and overrides.",
                "Upgrade",
                "Cancel"))
            return;

        Undo.RecordObject(sequenceAsset, "Upgrade Cutscene Dialogue Presentation");
        action.FindPropertyRelative("dialoguePresentationMode").enumValueIndex =
            (int)TempCutsceneData.DialoguePresentationMode.ActorDataDefaults;
        action.FindPropertyRelative("overrideSpeakerName").boolValue = false;
        action.FindPropertyRelative("overrideNameplateColor").boolValue = false;
        action.FindPropertyRelative("overrideActorVoice").boolValue = false;
        action.FindPropertyRelative("overrideActorVoicePitch").boolValue = false;
    }

    private void UpgradeLegacyFade(SerializedProperty action)
    {
        if (!EditorUtility.DisplayDialog(
                "Upgrade Fade Action",
                "This changes the selected action from speed-based timing to duration-based timing. Its current color is preserved as an override, and duration starts at 0.5 seconds.",
                "Upgrade",
                "Cancel"))
            return;

        Undo.RecordObject(sequenceAsset, "Upgrade Cutscene Fade Action");
        action.FindPropertyRelative("fadeSettingsMode").enumValueIndex =
            (int)TempCutsceneData.FadeSettingsMode.PresetDuration;
        action.FindPropertyRelative("overrideFadeSettings").boolValue = true;
        action.FindPropertyRelative("fadeDuration").floatValue =
            TempCutsceneData.DefaultFadeDuration;
    }

    private static List<string> BuildActorLabels(IReadOnlyList<ActorData> actors)
    {
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var actor in actors)
        {
            var name = GetActorDisplayName(actor);
            counts.TryGetValue(name, out var count);
            counts[name] = count + 1;
        }

        var labels = new List<string>(actors.Count);
        foreach (var actor in actors)
        {
            var name = GetActorDisplayName(actor);
            if (counts[name] == 1)
            {
                labels.Add(name);
                continue;
            }

            var path = AssetDatabase.GetAssetPath(actor);
            labels.Add($"{name} ({(string.IsNullOrEmpty(path) ? actor.name : path)})");
        }

        return labels;
    }

    private static string GetActorDisplayName(ActorData actor)
    {
        return !string.IsNullOrWhiteSpace(actor.actorName)
            ? actor.actorName
            : actor.name;
    }
}
