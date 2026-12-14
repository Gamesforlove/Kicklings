using EventBusSystem;
using Gameplay.CharacterComponents.Cpu;
using Gameplay.CharacterComponents.Player;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace InMatchNarrativeSystem
{
    public class SpeechBubblesController : MonoBehaviour
    {
        [SerializeField] private InMatchEventResponseCollection _eventsCollection;
        [SerializeField] private Canvas _mainCanvas;
        [SerializeField] private short _maxBubblesAmount = 6;
        [SerializeField] private short _minBubblesAmount = 3;
        [SerializeField] private float _maxWaitBetweenBubbles = 0.5f;
        [SerializeField] private float _minWaitBetweenBubbles = 0.2f;

        [SerializeField] private List<Transform> _crowd;
        /*   [SerializeField] private List<BubbleController> _players;
        [SerializeField] private List<BubbleController> _opponents;*/
        [SerializeField] private List<BubbleController> _allBubbles = new List<BubbleController>();

        private readonly List<BubbleController> _bubblePool = new List<BubbleController>();

        private bool isShowingBubbles = false;

        public void Initialize(List<GameObject> players)
        {
            foreach (var player in players)
            {
                if (player.TryGetComponent(out BubbleController bubbleController))
                {
                    if (player.TryGetComponent(out Player _))
                        bubbleController.Initialize(EventRespondentRole.Player, _mainCanvas.transform);
                    else if(player.TryGetComponent(out Cpu _))
                        bubbleController.Initialize(EventRespondentRole.Opponent, _mainCanvas.transform);
                    else
                        bubbleController.Initialize(EventRespondentRole.Crowd, _mainCanvas.transform);

                    _allBubbles.Add(bubbleController);
                }
                else
                {
                    #if UNITY_EDITOR
                        Debug.LogError("Can't get BubbleController component on player");                    
                    #endif
                }
            }
            foreach (var crowdPlace in _crowd)
            {
                if (crowdPlace.TryGetComponent(out BubbleController bubbleController))
                {
                    bubbleController.Initialize(EventRespondentRole.Crowd, _mainCanvas.transform);

                    _allBubbles.Add(bubbleController);
                }
                else
                {
                    #if UNITY_EDITOR
                        Debug.LogError("Can't get BubbleController component on crowd");                    
                    #endif
                }
            }

            if (_maxBubblesAmount > _allBubbles.Count)
            {
                _maxBubblesAmount = (short)_allBubbles.Count;
                #if UNITY_EDITOR
                    Debug.LogError("_maxBubblesAmount is more than _allBubbles.Count; _maxBubblesAmount set to _allBubbles.Count");
                #endif
            }
            /*            foreach (GameObject player in players)
                        {
                            if (player.TryGetComponent(out Player _))
                            {
                                _players.Add(player.GetComponent<BubbleController>());
                            }
                            else
                            {
                                _opponents.Add(player.GetComponent<BubbleController>());
                            }
                        }*/
        }
        private void OnEnable()
        {
            //EventBus<GoalEvent>.OnEvent += ThrowSpeechBubbles;
            EventBus<PlayerScored>.OnEvent += ThrowSpeechBubbles;
            EventBus<OpponentScored>.OnEvent += ThrowSpeechBubbles;
            EventBus<OutEvent>.OnEvent += ThrowSpeechBubbles;
        }
        private void OnDisable()
        {
            //EventBus<GoalEvent>.OnEvent -= ThrowSpeechBubbles;
            EventBus<PlayerScored>.OnEvent -= ThrowSpeechBubbles;
            EventBus<OpponentScored>.OnEvent -= ThrowSpeechBubbles;
            EventBus<OutEvent>.OnEvent -= ThrowSpeechBubbles;
        }
        private void SubscribeToEvent<T>() where T : IEvent
        {
            EventBus<T>.OnEvent += ThrowSpeechBubbles;
            //incomplete
        }
        private void UnsubscribeToEvent<T>() where T : IEvent
        {
            EventBus<T>.OnEvent -= ThrowSpeechBubbles;
            //incomplete
        }
        private void ThrowSpeechBubbles<T>(T evt) where T : IEvent
        {
            if (isShowingBubbles)
            {
                return;
            }
            if (!InMatchEventMapper.EventNameMap.TryGetValue(typeof(T), out InMatchEventName eventName))
            {
                //logError
                return;
            }

            StartCoroutine(ThrowSpeechBubblesRoutine(eventName));
        }
        private IEnumerator ThrowSpeechBubblesRoutine(InMatchEventName eventName)
        {
            isShowingBubbles = true;
            try
            {
                int bubbleCount = Mathf.Min(
                    Random.Range(_minBubblesAmount, _maxBubblesAmount + 1),
                    _allBubbles.Count);

                _bubblePool.Clear();
                _bubblePool.AddRange(_allBubbles);

                List<Coroutine> activeRoutines = new List<Coroutine>(bubbleCount);

                for (int i = 0; i < bubbleCount; i++)
                {
                    int j = Random.Range(i, _bubblePool.Count);
                    (_bubblePool[i], _bubblePool[j]) = (_bubblePool[j], _bubblePool[i]);

                    BubbleController bubble = _bubblePool[i];
                    if (bubble == null) continue;

                    _eventsCollection.TryGetRandomResponse(eventName, bubble.Role, out EventResponse response);
                    activeRoutines.Add(bubble.EnableAndFadeOut(response));
                    yield return new WaitForSecondsRealtime(Random.Range(_minWaitBetweenBubbles, _maxWaitBetweenBubbles));
                }

                foreach (Coroutine routine in activeRoutines)
                {
                    if (routine != null)
                        yield return routine;
                }
            }
            finally
            {
                isShowingBubbles = false;
            }
        }
    }
}
