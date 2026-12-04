using UnityEngine;

// A facing command must survive an Animator state's Write Defaults without
// interrupting the sprite animation running on that Animator.
[DisallowMultipleComponent]
public sealed class CutsceneSpriteFacingOverride : MonoBehaviour
{
    private SpriteRenderer sprite;
    private bool holdX;
    private bool holdY;
    private bool flipX;
    private bool flipY;
    private CutsceneBuilder owner;
    private bool hasOwner;

    public void Apply(CutsceneSpriteFacingSetting setting, CutsceneBuilder builder)
    {
        if (hasOwner && owner != builder)
            holdX = holdY = false;
        owner = builder;
        hasOwner = builder != null;
        if (setting.setFlipX) { holdX = true; flipX = setting.flipX; }
        if (setting.setFlipY) { holdY = true; flipY = setting.flipY; }
        ApplyFacing();
    }

    public void Release(bool x, bool y)
    {
        if (x) holdX = false;
        if (y) holdY = false;
    }

    private void LateUpdate()
    {
        if (hasOwner && (owner == null || !owner.isActiveAndEnabled || owner.IsSequenceFinished))
        {
            holdX = holdY = false;
            owner = null;
            hasOwner = false;
            return;
        }
        ApplyFacing();
    }

    private void ApplyFacing()
    {
        if (sprite == null)
            sprite = GetComponent<SpriteRenderer>();
        if (sprite == null)
            return;
        if (holdX) sprite.flipX = flipX;
        if (holdY) sprite.flipY = flipY;
    }
}
