using System.Collections;
using TMPro;
using UnityEngine;

namespace InMatchNarrativeSystem
{
    public class BubbleController : MonoBehaviour
    {
        public EventRespondentRole Role { get; private set; } = EventRespondentRole.Player;
        [SerializeField] private Transform _spawnPoint;
        [SerializeField] private GameObject _bubblePrefab;
        [SerializeField] private TextMeshProUGUI _bubbleText;
        [SerializeField] private GameObject _bubble;
        private Transform _mainCanvas;

        [Header("Fade")]
        [SerializeField] private float _fadeDuration = 1f;
        private WaitForSeconds _waitForSecondsFade;

        public void Initialize(EventRespondentRole role, Transform mainCanvas, Transform spawnPoint = null)
        {
            Role = role;
            _mainCanvas = mainCanvas;
            if (spawnPoint != null) _spawnPoint = spawnPoint;
            PreloadBubble();
            _bubbleText = _bubble.GetComponentInChildren<TextMeshProUGUI>();
            _waitForSecondsFade = new WaitForSeconds(_fadeDuration);
        }
        public Coroutine EnableAndFadeOut(EventResponse response)
        {
            return StartCoroutine(EnableAndFadeOutRoutine(response));
        }

        private IEnumerator EnableAndFadeOutRoutine(EventResponse response)
        {
            _bubbleText.text = response.LineText;
            _bubble.transform.position = _spawnPoint.position;
            _bubble.gameObject.SetActive(true);
            yield return _waitForSecondsFade;
            _bubble.gameObject.SetActive(false);
        }
        private void PreloadBubble()
        {
            _bubble = Instantiate(_bubblePrefab, _spawnPoint.position, Quaternion.identity, _mainCanvas);
            _bubble.SetActive(false);
        }
    }
}