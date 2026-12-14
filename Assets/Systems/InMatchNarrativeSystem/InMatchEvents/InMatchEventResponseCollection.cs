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

        private Dictionary<(InMatchEventName, EventRespondentRole), List<EventResponse>> _lookup;

        private void OnEnable() => BuildLookup();
        private void OnValidate() => BuildLookup();

        public bool TryGetRandomResponse(InMatchEventName eventName, EventRespondentRole role, out EventResponse response)
        {
            if (_lookup == null) BuildLookup();

            if (_lookup.TryGetValue((eventName, role), out List<EventResponse> list) && list.Count > 0)
            {
                response = list[UnityEngine.Random.Range(0, list.Count)];
                return true;
            }

            response = null;
            return false;
        }

        private void BuildLookup()
        {
            _lookup = new Dictionary<(InMatchEventName, EventRespondentRole), List<EventResponse>>();

            foreach (EventResponse r in eventResponses)
            {
                if (r == null) continue;

                var key = (r.Event, r.Role);
                if (!_lookup.TryGetValue(key, out List<EventResponse> list))
                {
                    list = new List<EventResponse>();
                    _lookup[key] = list;
                }
                list.Add(r);
            }
        }
    }
    public enum InMatchEventName
    {
        Goal,
        PlayerScored,
        OpponentScored,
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
