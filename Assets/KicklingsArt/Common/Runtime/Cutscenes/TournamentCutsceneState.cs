using UnityEngine;

// Shared by campaign and tournament scenes; retain the existing component name for compatibility.
public class TournamentCutsceneState : MonoBehaviour
{
    public static TournamentCutsceneState Instance;
    void Awake() => Instance = this;
    void Start() => CutsceneStarted = true;
    public bool CutsceneStarted { get; private set; }
    public bool CutsceneFinished { get; set; }
}
