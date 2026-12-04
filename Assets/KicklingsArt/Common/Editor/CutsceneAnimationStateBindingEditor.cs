using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class CutsceneAnimationStateBindingEditor
{
    static CutsceneAnimationStateBindingEditor()
    {
        AnimationHandler.EditorStateResolver = Collect;
    }

    public static List<CutsceneAnimationStateBinding> Collect(RuntimeAnimatorController controller)
    {
        if (controller is AnimatorOverrideController overrides)
        {
            var bindings = Collect(overrides.runtimeAnimatorController);
            var replacements = new List<KeyValuePair<AnimationClip, AnimationClip>>();
            overrides.GetOverrides(replacements);
            foreach (var binding in bindings)
                foreach (var replacement in replacements)
                    if (binding.clip == replacement.Key && replacement.Value != null)
                    {
                        binding.clip = replacement.Value;
                        CaptureFacing(binding);
                        break;
                    }
            return bindings;
        }

        var result = new List<CutsceneAnimationStateBinding>();
        if (!(controller is AnimatorController animatorController))
            return result;

        var layers = animatorController.layers;
        for (var layer = 0; layer < layers.Length; layer++)
            CollectStates(layers[layer].stateMachine, layers[layer].name + ".", layer, result);
        return result;
    }

    private static void CollectStates(AnimatorStateMachine machine, string prefix, int layer,
        List<CutsceneAnimationStateBinding> result)
    {
        if (machine == null)
            return;
        foreach (var child in machine.states)
            CollectMotion(child.state.motion, prefix + child.state.name, layer, result);
        foreach (var child in machine.stateMachines)
            CollectStates(child.stateMachine, prefix + child.stateMachine.name + ".", layer, result);
    }

    private static void CollectMotion(Motion motion, string path, int layer,
        List<CutsceneAnimationStateBinding> result)
    {
        if (motion is AnimationClip clip)
        {
            var binding = new CutsceneAnimationStateBinding(clip, path, layer);
            CaptureFacing(binding);
            result.Add(binding);
        }
        else if (motion is BlendTree tree)
            foreach (var child in tree.children)
                CollectMotion(child.motion, path, layer, result);
    }

    private static void CaptureFacing(CutsceneAnimationStateBinding binding)
    {
        binding.facing.Clear();
        var curves = AnimationUtility.GetCurveBindings(binding.clip);
        var facingOnly = curves.Length > 0 &&
            AnimationUtility.GetObjectReferenceCurveBindings(binding.clip).Length == 0 &&
            AnimationUtility.GetAnimationEvents(binding.clip).Length == 0;
        var settings = new Dictionary<string, CutsceneSpriteFacingSetting>();
        foreach (var curveBinding in curves)
        {
            var isX = curveBinding.propertyName == "m_FlipX";
            var isY = curveBinding.propertyName == "m_FlipY";
            if (curveBinding.type != typeof(SpriteRenderer) || (!isX && !isY))
            {
                facingOnly = false;
                continue;
            }
            var curve = AnimationUtility.GetEditorCurve(binding.clip, curveBinding);
            if (curve == null || curve.keys.Length == 0)
            {
                facingOnly = false;
                continue;
            }
            var value = curve.Evaluate(0f) >= 0.5f;
            foreach (var key in curve.keys)
                if ((key.value >= 0.5f) != value)
                    facingOnly = false;
            if (!settings.TryGetValue(curveBinding.path, out var setting))
            {
                setting = new CutsceneSpriteFacingSetting { rendererPath = curveBinding.path };
                settings.Add(curveBinding.path, setting);
            }
            if (isX) { setting.setFlipX = true; setting.flipX = value; }
            if (isY) { setting.setFlipY = true; setting.flipY = value; }
        }
        binding.facing.AddRange(settings.Values);
        binding.facingOnly = facingOnly && binding.facing.Count > 0;
    }
}

// Build-time scene copies receive the mapping without changing authored scene files.
public sealed class CutsceneAnimationStateBuildProcessor : IProcessSceneWithReport
{
    public int callbackOrder => 0;

    public void OnProcessScene(Scene scene, BuildReport report)
    {
        CutsceneAnimationStateBindingEditor.Collect(null); // Ensure the resolver is registered.
        foreach (var root in scene.GetRootGameObjects())
            foreach (var handler in root.GetComponentsInChildren<AnimationHandler>(true))
                handler.RefreshAnimationStateBindings();
    }
}
