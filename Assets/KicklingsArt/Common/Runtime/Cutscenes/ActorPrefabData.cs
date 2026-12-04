using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[ExecuteAlways]
public class ActorPrefabData : MonoBehaviour
{
    public ActorData actorData;
    private Sprite currentSpriteRenderer;
    private RuntimeAnimatorController currentAnimatorController;
    private string currentName;

    void OnValidate()
    {
        if (actorData == null)
            return;

        if (gameObject.TryGetComponent<Animator>(out Animator currentAnimatorController))
            currentAnimatorController.runtimeAnimatorController = actorData.actorAnimatorController;

        if (gameObject.TryGetComponent<SpriteRenderer>(out SpriteRenderer currentSpriteRenderer))
            currentSpriteRenderer.sprite = actorData.actorSprite;

        gameObject.name = actorData.actorName;
        //Debug.Log(currentSpriteRenderer);
        //Debug.Log(currentAnimatorController);
    }
}
