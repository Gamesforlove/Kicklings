using System.Collections;
using CommonDataTypes;
using EventBusSystem;
using Scene_Management;
using UnityEngine;

namespace Gameplay.Managers
{
    public class ScoringChallengeManager : MonoBehaviour
    {
        [Header("Systems (all required)")]
        [SerializeField] UiManager _uiManager;
        [SerializeField] PlayersManager _playersManager;
        [SerializeField] BallLauncher _ballLauncher;
        [SerializeField] GoalsManager _goalsManager;

        [Header("Optional")]
        [SerializeField] MinigameCompletionUI minigameCompletionUI;

        [Header("Challenge Settings")]
        [SerializeField] int _scoreTarget = 10;
        [SerializeField] float _challengeDuration = 60f;

        int _score;
        float _timeRemaining;
        bool _challengeActive;
        bool _playerSpawned;

        public static ScoringChallengeManager Instance { get; private set; }
        public bool ChallengeDone { get; private set; }

        void Awake() => Instance = this;

        void OnEnable()
        {
            EventBus<GoalEvent>.OnEvent += OnGoalEvent;
            EventBus<OutEvent>.OnEvent += OnOutEvent;
        }

        void OnDisable()
        {
            EventBus<GoalEvent>.OnEvent -= OnGoalEvent;
            EventBus<OutEvent>.OnEvent -= OnOutEvent;
        }
        
        void OnDestroy()
        {
            TimeScaleManager.SetDefaultTimeScale();
        }

        void Start()
        {
            if (!ValidateReferences()) return;
            if (MatchFlow.Match == null)
            {
                Debug.LogError(
                    $"{nameof(ScoringChallengeManager)}: MatchFlow.Match is null. This scene expects to be " +
                    "entered from the game flow, which creates the match; it does not create one itself.", this);
                return;
            }

            StartChallenge();
        }

        // Reports every missing reference at once instead of failing silently later.
        bool ValidateReferences()
        {
            bool ok = true;
            ok &= Require(_uiManager, nameof(_uiManager));
            ok &= Require(_playersManager, nameof(_playersManager));
            ok &= Require(_ballLauncher, nameof(_ballLauncher));
            ok &= Require(_goalsManager, nameof(_goalsManager));
            return ok;
        }

        bool Require(Object reference, string fieldName)
        {
            if (reference != null) return true;
            Debug.LogError($"{nameof(ScoringChallengeManager)}: '{fieldName}' is not assigned.", this);
            return false;
        }

        public void StartChallenge()
        {
            if (!_playerSpawned)
            {
                _playersManager.SpawnSinglePlayer();
                _playerSpawned = true;
            }
            else
            {
                // Retry: the player already exists and has fully initialized, so reset it.
                _playersManager.ResetPlayers();
            }

            _score = 0;
            _timeRemaining = _challengeDuration;
            _challengeActive = true;
            ChallengeDone = false;

            _uiManager.ChangeChallengeScore(_score, _scoreTarget);
            _uiManager.InitializeChallengeTimer(_challengeDuration);
            _uiManager.UpdateTimer(_timeRemaining);

            _goalsManager.SetCollidersEnabled(true);
            _ballLauncher.autoLaunch = true;

            TimeScaleManager.SetGameplayTimeScale();
        }

        void Update()
        {
            if (!_challengeActive) return;

            _timeRemaining -= Time.deltaTime;
            _uiManager.UpdateTimer(Mathf.Max(_timeRemaining, 0f));

            if (_timeRemaining <= 0f)
                EndChallenge(won: false);
        }

        #region OnGoal
        void OnGoalEvent(GoalEvent payload)
        {
            if (!_challengeActive) return;

            _score++;
            _uiManager.ChangeChallengeScore(_score, _scoreTarget);

            if (_score >= _scoreTarget)
            {
                EndChallenge(won: true);
                return;
            }

            _goalsManager.SetCollidersEnabled(false);
            StartCoroutine(OnGoalEventRoutine(payload));
        }

        IEnumerator OnGoalEventRoutine(GoalEvent payload)
        {
            TimeScaleManager.SlowMotion();
            yield return StartCoroutine(_uiManager.ShowGoalNotification(payload));
            TimeScaleManager.SetGameplayTimeScale();
            _playersManager.ResetPlayers();
            _ballLauncher.DespawnAllBall();
            _goalsManager.SetCollidersEnabled(true);
        }
        #endregion

        #region OnOut
        void OnOutEvent(OutEvent payload)
        {
            if (!_challengeActive) return;
            StartCoroutine(OnOutEventRoutine(payload));
        }

        IEnumerator OnOutEventRoutine(OutEvent payload)
        {
            TimeScaleManager.SlowMotion();
            yield return StartCoroutine(_uiManager.ShowOutNotification(payload));
            TimeScaleManager.SetGameplayTimeScale();
        }
        #endregion

        void EndChallenge(bool won)
        {
            if (!_challengeActive) return; 

            _challengeActive = false;
            ChallengeDone = true;


            StopAllCoroutines();

            _ballLauncher.autoLaunch = false;
            _goalsManager.SetCollidersEnabled(false);

            TimeScaleManager.PauseGame();
            _uiManager.ShowChallengeResult(won, _score, _scoreTarget);

            if (minigameCompletionUI != null)
                minigameCompletionUI.ShowCompletionGoal(_score);
        }

        public void ExitToMenu()
        {
            TimeScaleManager.SetDefaultTimeScale();
            EventBus<OnLoadScene>.Raise(new OnLoadScene(SceneName.MainMenu));
        }
    }
}