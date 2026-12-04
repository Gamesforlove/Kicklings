using System.Collections;
using System.Collections.Generic;
using UnityEngine;

//Possibly implement way to make array item name match the file name of whatever background gets dragged into the slot
[System.Serializable]
public class CutsceneBackgroundDefinition
{
    public string backgroundName;
    public Sprite backgroundSprite;

    public CutsceneBackgroundDefinition(string newBackgroundName, Sprite newBackgroundSprite)
    {
        backgroundName = newBackgroundName;
        backgroundSprite = newBackgroundSprite;
    }

}

[CreateAssetMenu(fileName = "CutsceneBackgrounds", menuName = "Scriptable Objects/CutsceneBackgrounds")]
public class CutsceneBackgrounds : ScriptableObject
{
   // public Sprite[] allBackgrounds;
    public List<Sprite> allBackgrounds;
}