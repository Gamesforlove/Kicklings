using System.Collections;
using UnityEngine;

namespace InMatchNarrativeSystem
{
    public class BubbleController : MonoBehaviour
    {
        [SerializeField] private EventRespondentRole _role = EventRespondentRole.Player;

        [Header("Fade")]
        [SerializeField] private float _fadeDuration = 1f;

        public void Initialize(EventRespondentRole role)
        {
            _role = role;
        }
        public Coroutine EnableAndFadeOut(EventResponse response)
        {
            return StartCoroutine(EnableAndFadeOutRoutine(response));
        }

        private IEnumerator EnableAndFadeOutRoutine(EventResponse response)
        {
            yield break;
        }
    }
}