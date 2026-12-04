using System;
using System.Collections.Generic;
using UnityEngine;


namespace InMatchNarrativeSystem
{
    [CreateAssetMenu(fileName = "InMatchEventResponseCollection", menuName = "Scriptable Objects/InMatchEventResponseCollection")]
    public class InMatchEventResponseCollection : ScriptableObject
    {
        [SerializeField] private List<EventResponse> eventResponses = new List<EventResponse>();
        public IReadOnlyList<EventResponse> Responses => eventResponses;
    }
    public enum InMatchEventName
    {
        Goal,
        Beam,
        Out,
        EndIn30,
        EndIn10,
    }
    public enum EventRespondentRole
    {
        Player,
        Opponent,
        Crowd
    }
    [Serializable]
    public class EventResponse
    {
        [field:SerializeField] public EventRespondentRole Role {  get; private set; }
        [field:SerializeField] public InMatchEventName Event {  get; private set; }
        [field:SerializeField] public string LineText {  get; private set; }
    } 
}
