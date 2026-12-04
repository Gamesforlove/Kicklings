using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

[CustomEditor(typeof(CutsceneBuilder))]
public class CutsceneBuilderEditor : Editor
{
    private SerializedProperty cutsceneBackgroundsProperty;
    private SerializedProperty cutsceneActorsProperty;
    private SerializedProperty dialogueTextboxProperty;
    private SerializedProperty dialogueSequenceProperty;
    private SerializedProperty soundEffectsSourceProperty;
    private SerializedProperty playbackContextProperty;
    private VisualElement sequenceHost;

    public override VisualElement CreateInspectorGUI()
    {
        serializedObject.Update();

        cutsceneBackgroundsProperty = serializedObject.FindProperty("cutsceneBackgrounds");
        cutsceneActorsProperty = serializedObject.FindProperty("cutsceneActors");
        dialogueTextboxProperty = serializedObject.FindProperty("dialogueTextbox");
        dialogueSequenceProperty = serializedObject.FindProperty("dialogue");
        soundEffectsSourceProperty = serializedObject.FindProperty("soundEffectsSource");
        playbackContextProperty = serializedObject.FindProperty("playbackContext");

        var root = new VisualElement();
        root.style.paddingBottom = 8;
        root.Add(CutsceneEditorUi.CreateSectionTitle("Cutscene Data"));

        var dataBox = CutsceneEditorUi.CreateSectionBox();
        var sequenceField = new ObjectField("Sequence Asset")
        {
            objectType = typeof(DialogueSequence),
            allowSceneObjects = false
        };
        sequenceField.BindProperty(dialogueSequenceProperty);
        sequenceField.RegisterValueChangedCallback(_ =>
            root.schedule.Execute(RebuildSequenceAssetView));
        dataBox.Add(sequenceField);
        root.Add(dataBox);

        var sceneWiring = new Foldout
        {
            text = "Scene Wiring",
            value = false
        };
        sceneWiring.style.marginTop = 8;
        sceneWiring.Add(CutsceneEditorUi.CreateBoundPropertyField(
            playbackContextProperty,
            "Playback Context (Optional)"));
        sceneWiring.Add(CutsceneEditorUi.CreateBoundPropertyField(
            cutsceneBackgroundsProperty,
            "Cutscene Backgrounds"));
        var cutsceneActorsField = CutsceneEditorUi.CreateBoundPropertyField(
            cutsceneActorsProperty,
            "Cutscene Actors");
        cutsceneActorsField.RegisterCallback<SerializedPropertyChangeEvent>(_ =>
            root.schedule.Execute(RebuildSequenceAssetView));
        sceneWiring.Add(cutsceneActorsField);
        sceneWiring.Add(CutsceneEditorUi.CreateBoundPropertyField(
            dialogueTextboxProperty,
            "Dialogue Textbox"));
        sceneWiring.Add(CutsceneEditorUi.CreateBoundPropertyField(
            soundEffectsSourceProperty,
            "Sound Effects Source (Optional)"));
        sceneWiring.Add(new HelpBox(
            "The AudioSource on this GameObject supplies the starting background track. Use Change Music actions to replace or fade out music during the sequence.",
            HelpBoxMessageType.Info));
        var refreshActorChoicesButton = new Button(RebuildSequenceAssetView)
        {
            text = "Refresh Scene Actor Choices"
        };
        refreshActorChoicesButton.style.marginTop = 4;
        sceneWiring.Add(refreshActorChoicesButton);
        root.Add(sceneWiring);

        root.Add(CutsceneEditorUi.CreateSectionTitle("Cutscene Sequence"));
        sequenceHost = new VisualElement();
        root.Add(sequenceHost);

        RebuildSequenceAssetView();
        return root;
    }

    private void RebuildSequenceAssetView()
    {
        if (sequenceHost == null)
            return;

        sequenceHost.Unbind();
        sequenceHost.Clear();

        serializedObject.UpdateIfRequiredOrScript();
        var currentSequence = dialogueSequenceProperty.objectReferenceValue as DialogueSequence;
        if (currentSequence == null)
        {
            sequenceHost.Add(new HelpBox(
                "Assign a DialogueSequence asset to author the cutscene.",
                HelpBoxMessageType.Info));

            var createButton = new Button(CreateAndAssignSequenceAsset)
            {
                text = "Create and Assign Sequence Asset"
            };
            createButton.style.marginTop = 4;
            sequenceHost.Add(createButton);
            return;
        }

        sequenceHost.Add(CreateAssetToolbar(currentSequence));
        sequenceHost.Add(new CutsceneSequenceEditorView(
            currentSequence,
            target as CutsceneBuilder));
    }

    private VisualElement CreateAssetToolbar(DialogueSequence currentSequence)
    {
        var toolbar = new VisualElement();
        toolbar.style.flexDirection = FlexDirection.Row;
        toolbar.style.alignItems = Align.Center;
        toolbar.style.marginBottom = 4;

        var spacer = new VisualElement();
        spacer.style.flexGrow = 1;
        toolbar.Add(spacer);

        toolbar.Add(CutsceneEditorUi.CreateToolbarButton(
            "Ping",
            () => EditorGUIUtility.PingObject(currentSequence)));
        toolbar.Add(CutsceneEditorUi.CreateToolbarButton(
            "Open",
            () => AssetDatabase.OpenAsset(currentSequence)));
        toolbar.Add(CutsceneEditorUi.CreateToolbarButton(
            "Duplicate & Assign",
            () => DuplicateAndAssignSequenceAsset(currentSequence)));
        return toolbar;
    }

    private void CreateAndAssignSequenceAsset()
    {
        var path = EditorUtility.SaveFilePanelInProject(
            "Create Cutscene Sequence",
            "DialogueSequence",
            "asset",
            "Choose where to save the new cutscene sequence asset.");
        if (string.IsNullOrEmpty(path))
            return;

        var newSequence = ScriptableObject.CreateInstance<DialogueSequence>();
        AssetDatabase.CreateAsset(newSequence, path);
        AssetDatabase.SaveAssets();
        AssignSequenceAsset(newSequence, "Assign Cutscene Sequence");
        EditorGUIUtility.PingObject(newSequence);
    }

    private void DuplicateAndAssignSequenceAsset(DialogueSequence currentSequence)
    {
        var sourcePath = AssetDatabase.GetAssetPath(currentSequence);
        if (string.IsNullOrEmpty(sourcePath))
            return;

        var directory = Path.GetDirectoryName(sourcePath)?.Replace('\\', '/');
        var fileName = Path.GetFileNameWithoutExtension(sourcePath);
        var proposedPath = string.IsNullOrEmpty(directory)
            ? $"Assets/{fileName}_Copy.asset"
            : $"{directory}/{fileName}_Copy.asset";
        var destinationPath = AssetDatabase.GenerateUniqueAssetPath(proposedPath);

        if (!AssetDatabase.CopyAsset(sourcePath, destinationPath))
        {
            EditorUtility.DisplayDialog(
                "Duplicate Cutscene Sequence",
                "Unity could not duplicate the selected DialogueSequence asset.",
                "OK");
            return;
        }

        AssetDatabase.ImportAsset(destinationPath);
        var duplicate = AssetDatabase.LoadAssetAtPath<DialogueSequence>(destinationPath);
        if (duplicate == null)
            return;

        AssignSequenceAsset(duplicate, "Duplicate and Assign Cutscene Sequence");
        EditorGUIUtility.PingObject(duplicate);
    }

    private void AssignSequenceAsset(DialogueSequence asset, string undoLabel)
    {
        Undo.RecordObject(target, undoLabel);
        serializedObject.Update();
        dialogueSequenceProperty.objectReferenceValue = asset;
        serializedObject.ApplyModifiedProperties();
        EditorUtility.SetDirty(target);
        RebuildSequenceAssetView();
    }
}

internal static class CutsceneActorDiscovery
{
    internal static List<ActorData> FindActorsInBuilderScene(CutsceneBuilder builder)
    {
        var actors = new List<ActorData>();
        if (builder == null)
            return actors;

        var scene = builder.gameObject.scene;
        if (!scene.IsValid() || !scene.isLoaded)
            return actors;

        var seenActors = new HashSet<ActorData>();
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var actorPrefabData in root.GetComponentsInChildren<ActorPrefabData>(true))
            {
                var actor = actorPrefabData.actorData;
                if (actor != null && seenActors.Add(actor))
                    actors.Add(actor);
            }
        }

        actors.Sort(CompareActors);
        return actors;
    }

    private static int CompareActors(ActorData left, ActorData right)
    {
        var nameComparison = string.Compare(
            left.actorName,
            right.actorName,
            StringComparison.OrdinalIgnoreCase);
        if (nameComparison != 0)
            return nameComparison;

        var assetNameComparison = string.Compare(
            left.name,
            right.name,
            StringComparison.OrdinalIgnoreCase);
        if (assetNameComparison != 0)
            return assetNameComparison;

        return left.GetInstanceID().CompareTo(right.GetInstanceID());
    }
}
