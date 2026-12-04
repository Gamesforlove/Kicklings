using UnityEngine;
using UnityEditor;
using UnityEditorInternal;
using Invictus.Art.Campaign;

[CustomEditor(typeof(CutsceneManager))]
//DO NOT REMOVE FROM THE EDITOR FOLDER
public class CutsceneManagerEditor : UnityEditor.Editor
{
    SerializedProperty charactersProp;
    SerializedProperty dialogBoxProp;
    SerializedProperty doneIconProp;
    SerializedProperty arrowProp;
    SerializedProperty arrowIsUIProp;
    SerializedProperty arrowYOffsetProp;
    SerializedProperty arrowWorldYProp;
    SerializedProperty tmpTextProp;
    SerializedProperty cpsProp;
    SerializedProperty sequenceProp;
    ReorderableList sequenceList;


    private void OnEnable()
    {
        charactersProp = serializedObject.FindProperty("characters");
        dialogBoxProp = serializedObject.FindProperty("dialogBox");
        doneIconProp = serializedObject.FindProperty("doneIcon");
        arrowProp = serializedObject.FindProperty("arrowUI");
        arrowIsUIProp = serializedObject.FindProperty("arrowIsUI");
        arrowYOffsetProp = serializedObject.FindProperty("arrowYOffset");
        arrowWorldYProp = serializedObject.FindProperty("arrowWorldY");
        tmpTextProp = serializedObject.FindProperty("tmpText");
        cpsProp = serializedObject.FindProperty("charsPerSecond");
        sequenceProp = serializedObject.FindProperty("sequence");

        sequenceList = new ReorderableList(serializedObject, sequenceProp, true, true, true, true);
        sequenceList.drawHeaderCallback = (Rect rect) =>
        {
            EditorGUI.LabelField(rect, "Sequence (drag to reorder)");
        };

        sequenceList.elementHeightCallback = (int index) =>
        {
            var element = sequenceProp.GetArrayElementAtIndex(index);
            var typeProp = element.FindPropertyRelative("type");
            var t = (CutsceneAction.ActionType)typeProp.enumValueIndex;
            float baseHeight = EditorGUIUtility.singleLineHeight * 2f + 8f;
            if (t == CutsceneAction.ActionType.Dialogue)
                baseHeight += 60f;
            else if (t == CutsceneAction.ActionType.Move)
                baseHeight += EditorGUIUtility.singleLineHeight * 2f + 4f;
            else if (t == CutsceneAction.ActionType.ChangeSprite)
                baseHeight += EditorGUIUtility.singleLineHeight + 4f;
            else if (t == CutsceneAction.ActionType.Wait)
                baseHeight += EditorGUIUtility.singleLineHeight + 4f;
            else if (t == CutsceneAction.ActionType.PlayAnimation || t == CutsceneAction.ActionType.StopAnimation)
                baseHeight += EditorGUIUtility.singleLineHeight + 4f;
            else if (t == CutsceneAction.ActionType.Flip)
                baseHeight += EditorGUIUtility.singleLineHeight * 2f + 4f;
            else if (t == CutsceneAction.ActionType.Scale)
                baseHeight += EditorGUIUtility.singleLineHeight * 2f + 4f;
            return baseHeight;
        };

        sequenceList.drawElementCallback = (Rect rect, int index, bool isActive, bool isFocused) =>
        {
            var element = sequenceProp.GetArrayElementAtIndex(index);
            var typeProp = element.FindPropertyRelative("type");
            var t = (CutsceneAction.ActionType)typeProp.enumValueIndex;

            float y = rect.y + 2;
            float line = EditorGUIUtility.singleLineHeight + 2;

            EditorGUI.PropertyField(new Rect(rect.x, y, rect.width, line),
                typeProp, new GUIContent($"Action {index}"));
            y += line;
            EditorGUI.PropertyField(new Rect(rect.x, y, rect.width, line),
                element.FindPropertyRelative("characterIndex"), new GUIContent("Character Index"));
            y += line;

            switch (t)
            {
                case CutsceneAction.ActionType.Dialogue:
                    EditorGUI.PropertyField(
                        new Rect(rect.x, y, rect.width, 60f),
                        element.FindPropertyRelative("dialogueText"),
                        new GUIContent("Dialogue Text")
                    );
                    y += 60f;
                    break;
                case CutsceneAction.ActionType.Move:
                    EditorGUI.PropertyField(
                        new Rect(rect.x, y, rect.width, line),
                        element.FindPropertyRelative("moveTarget"), new GUIContent("Move Target")
                    );
                    y += line;
                    EditorGUI.PropertyField(
                        new Rect(rect.x, y, rect.width, line),
                        element.FindPropertyRelative("moveDuration"), new GUIContent("Move Duration")
                    );
                    y += line;
                    break;
                case CutsceneAction.ActionType.ChangeSprite:
                    EditorGUI.PropertyField(
                        new Rect(rect.x, y, rect.width, line),
                        element.FindPropertyRelative("newSprite"), new GUIContent("New Sprite")
                    );
                    y += line;
                    break;
                case CutsceneAction.ActionType.Wait:
                    EditorGUI.PropertyField(
                        new Rect(rect.x, y, rect.width, line),
                        element.FindPropertyRelative("waitSeconds"), new GUIContent("Wait Seconds")
                    );
                    y += line;
                    break;
                case CutsceneAction.ActionType.PlayAnimation:
                    EditorGUI.PropertyField(
                        new Rect(rect.x, y, rect.width, line),
                        element.FindPropertyRelative("animationName"),
                        new GUIContent("Animation Name")
                    );
                    y += line;
                    break;

                case CutsceneAction.ActionType.StopAnimation:
                    EditorGUI.PropertyField(
                        new Rect(rect.x, y, rect.width, line),
                        element.FindPropertyRelative("animationName"),
                        new GUIContent("Animation Name (optional)")
                    );
                    y += line;
                    break;
                case CutsceneAction.ActionType.Flip:
                    EditorGUI.PropertyField(
                        new Rect(rect.x, y, rect.width, line),
                        element.FindPropertyRelative("flipX"),
                        new GUIContent("Flip X")
                    );
                    y += line;

                    EditorGUI.PropertyField(
                        new Rect(rect.x, y, rect.width, line),
                        element.FindPropertyRelative("flipY"),
                        new GUIContent("Flip Y")
                    );
                    y += line;
                    break;
                case CutsceneAction.ActionType.Scale:
                    EditorGUI.PropertyField(
                        new Rect(rect.x, y, rect.width, line),
                        element.FindPropertyRelative("targetScale"),
                        new GUIContent("Target Scale")
                    );
                    y += line;

                    EditorGUI.PropertyField(
                        new Rect(rect.x, y, rect.width, line),
                        element.FindPropertyRelative("scaleDuration"),
                        new GUIContent("Scale Duration")
                    );
                    y += line;
                    break;
            }
        };

    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        EditorGUILayout.PropertyField(charactersProp, new GUIContent("Characters"));
        EditorGUILayout.PropertyField(dialogBoxProp, new GUIContent("Dialog Box (UI root)"));
        EditorGUILayout.PropertyField(doneIconProp, new GUIContent("Done Icon (show when line finished)"));
        EditorGUILayout.PropertyField(arrowProp, new GUIContent("Arrow (UI or world)"));
        EditorGUILayout.PropertyField(arrowIsUIProp, new GUIContent("Arrow is UI"));
        if (arrowIsUIProp.boolValue)
            EditorGUILayout.PropertyField(arrowYOffsetProp, new GUIContent("Arrow Y Offset (screen)"));
        else
            EditorGUILayout.PropertyField(arrowWorldYProp, new GUIContent("Arrow World Y"));

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Text Components", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(tmpTextProp, new GUIContent("TMP Text (optional)"));
        EditorGUILayout.PropertyField(cpsProp, new GUIContent("Chars Per Second"));

        EditorGUILayout.Space();

        // Utility buttons
        if (GUILayout.Button("Add Dialogue Line"))
        {
            var manager = (CutsceneManager)target;
            Undo.RecordObject(manager, "Add Dialogue Line");
            manager.AddDialogueLine("New dialogue line", 0);
            EditorUtility.SetDirty(manager);
        }

        if (GUILayout.Button("Play Cutscene (Enter Play Mode and hit this)"))
        {
            if (Application.isPlaying)
            {
                var manager = (CutsceneManager)target;
                manager.PlayCutscene();
            }
            else
            {
#if UNITY_EDITOR
                Debug.LogWarning("Cutscene play only works in Play Mode.");
#endif
            }
        }

        EditorGUILayout.Space();

        // Draw the reorderable sequence list
        sequenceList.DoLayoutList();

        serializedObject.ApplyModifiedProperties();
    }

}
