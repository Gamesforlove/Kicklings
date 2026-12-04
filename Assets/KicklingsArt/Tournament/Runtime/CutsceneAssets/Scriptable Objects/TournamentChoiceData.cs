using System.Collections;
using System.Collections.Generic;
using UnityEngine;

//Holding values for customizing the tournament intro cutscene for now -- FEEL FREE TO DELETE IF NOT NEEDED

[CreateAssetMenu(fileName = "SpecialVariableContainer", menuName = "Scriptable Objects/SpecialVariableContainer")]
public class TournamentChoiceData : ScriptableObject
{
    //For use in Tournament Mode tutorial intro cutscene
    public string playerCountry;
    public bool gameIsChampionship = false;
    public string numberOfTeams;
    public string numberOfPointsToWin;
}