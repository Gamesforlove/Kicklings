using UnityEngine;
#if UNITY_EDITOR
using CommonDataTypes;
using Scene_Management;
#endif

namespace Gameplay.Testing
{
    /// <summary>
    /// Editor-only helper for running a minigame scene on its own. If no match exists
    /// (nothing came through the game flow), it creates one so systems that read
    /// MatchFlow.Match during spawning don't hit null. If a match already exists it does
    /// nothing, so it never overwrites the real flow's match.
    ///
    /// Put it on its own GameObject and give that GameObject the built-in "EditorOnly" tag so
    /// Unity strips the whole object from builds. The logic is also compiled out of non-editor
    /// builds, so nothing here can run in a shipped game even if the object slips through.
    /// ScoringChallengeManager knows nothing about this component.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-1000)] 
    public class MinigameTestMatchBootstrap : MonoBehaviour
    {
#if UNITY_EDITOR
        [Tooltip("On: matches how a minigame is entered from the campaign (kid prefab sprite is protected). " +
                 "Off: simulates entering from a non-campaign match, to check whether the sprite gets overwritten.")]
        [SerializeField] bool _isCampaignMatch = true;

        void Awake()
        {
            if (MatchFlow.Match != null) return;

            MatchSettings settings = new MatchSettings.Builder()
                .WithIsCampaignMatch(_isCampaignMatch)
                .Build();

            MatchFlow.GetCampaignMatch(settings); 

            Debug.Log($"[MinigameTestMatchBootstrap] No match existed, created a test match " +
                      $"(IsCampaignMatch = {_isCampaignMatch}).", this);
        }
#endif
    }
}