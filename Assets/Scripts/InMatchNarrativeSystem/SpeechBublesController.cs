using EventBusSystem;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace InMatchNarrativeSystem
{
    public class SpeechBublesController : MonoBehaviour
    {
        [SerializeField] private GameObject _bubblePrefab;
        [SerializeField] private InMatchEventResponseCollection _eventsCollection;
        [SerializeField] private Canvas _mainCanvas;
        [SerializeField] private short _preloadAmount;
        [SerializeField] private short _maxBubblesAmount = 6;
        [SerializeField] private short _minBubblesAmount = 3;

/*        [SerializeField] private List<BubbleController> _crowd;
        [SerializeField] private List<BubbleController> _players;
        [SerializeField] private List<BubbleController> _opponents;*/
        [SerializeField] private List<BubbleController> _allBubbles;

        private bool isShowingBubbles = false;

        public void Initialize(List<GameObject> players)
        {
            foreach (var player in players)
            {
                if (player.TryGetComponent(out BubbleController bubbleController))
                {
                    _allBubbles.Add(bubbleController);
                }
                else
                {
                    #if UNITY_EDITOR
                        Debug.LogError("Can't get BubbleController component on player");                    
                    #endif
                }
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
            PreloadBubblePrefabs();
        }
        public void PreloadBubblePrefabs()
        {
            for (int i = 0; i < _preloadAmount; i++)
            {
                Instantiate(_bubblePrefab, _mainCanvas.transform.position, Quaternion.identity, _mainCanvas.transform);
            }
        }
        private void OnEnable()
        {
            EventBus<GoalEvent>.OnEvent += ThrowSpeechBubbles;
            EventBus<OutEvent>.OnEvent += ThrowSpeechBubbles;
        }
        private void OnDisable()
        {
            EventBus<GoalEvent>.OnEvent -= ThrowSpeechBubbles;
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

            StartCoroutine(ThrowSpeechBubblesRoutine());
        }
        private IEnumerator ThrowSpeechBubblesRoutine()
        {
            isShowingBubbles = true;
            int bubbleCount = Random.Range(_minBubblesAmount, _maxBubblesAmount + 1);
            try
            {
                List<Coroutine> activeRoutines = new List<Coroutine>(bubbleCount);

                //choose random distinct from list

                foreach (BubbleController bubble in _allBubbles)
                {
                    if (bubble == null) continue;
                    EventResponse response = _eventsCollection.Responses[0]; //find coresponding response
                    activeRoutines.Add(bubble.EnableAndFadeOut(response));
                }

                foreach (Coroutine routine in activeRoutines) // waiting for all corutines to complete
                {
                    if (routine != null)
                    {
                        yield return routine;
                    }
                }
            }
            finally
            {
                isShowingBubbles = false;
            }
        }
    }
}
