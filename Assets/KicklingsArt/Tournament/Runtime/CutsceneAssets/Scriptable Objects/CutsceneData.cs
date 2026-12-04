using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "CutsceneData", menuName = "Scriptable Objects/CutsceneData")]
public class CutsceneData : ScriptableObject
{

    [System.Serializable]
    public class CutsceneComponents
    {
        [SerializeField] private Sprite background;
        //[SerializeField] private SpriteRenderer m_spriteRenderer;

        //public float m_AirPressure = 21.5f;
        //public int ProfileDepth = 4;
    }

    public class CutsceneSequence
    {
        public int Test = 8;

    }

    public CutsceneComponents cutsceneComponents;


}
