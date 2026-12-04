using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "ActorData", menuName = "Scriptable Objects/ActorData")]
public class ActorData : ScriptableObject
{
    [field: SerializeField] public string actorName { private set; get; }
    [field: SerializeField] public Sprite actorSprite { private set; get; }
    [field: SerializeField] public RuntimeAnimatorController actorAnimatorController { private set; get; }

    [field: SerializeField] public Color actorThemeColor { private set; get; }
    [field: SerializeField] public AudioClip actorVoice { private set; get; }
    [field: SerializeField] public float actorVoicePitch { private set; get; }

    /*
    [SerializeField] private Color actorSkinColor;
    [SerializeField] private Color actorHairColor;
    [SerializeField] private Color actorShirtColor;
    [SerializeField] private Color actorPantsColor;
    [SerializeField] private Color actorShoesColor;
    [SerializeField] private Color actorAccessoryColor;
    */
}
