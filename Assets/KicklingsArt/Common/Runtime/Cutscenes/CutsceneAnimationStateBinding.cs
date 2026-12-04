using System;
using System.Collections.Generic;
using UnityEngine;

// Serialized by the editor so player builds do not need AnimatorController editor APIs.
[Serializable]
public sealed class CutsceneAnimationStateBinding
{
    public AnimationClip clip;
    public string statePath;
    public int layer;
    public bool facingOnly;
    public List<CutsceneSpriteFacingSetting> facing = new List<CutsceneSpriteFacingSetting>();

    public CutsceneAnimationStateBinding(AnimationClip clip, string statePath, int layer)
    {
        this.clip = clip;
        this.statePath = statePath;
        this.layer = layer;
    }
}

[Serializable]
public sealed class CutsceneSpriteFacingSetting
{
    public string rendererPath;
    public bool setFlipX;
    public bool flipX;
    public bool setFlipY;
    public bool flipY;
}
