using UnityEngine;

public class PlayedTournamentCutsceneBefore : CutscenePlaybackContext
{
    public static PlayedTournamentCutsceneBefore Instance;
    public bool FirstTimePlaying { get; private set; }
    public override bool CanSkipCutscene => !FirstTimePlaying;

    public override string FormatDialogue(string text)
    {
        return TournamentCutsceneContext.AddTournamentDataToText(text);
    }

    private void Awake()
    {
        Instance = this;
        FirstTimePlaying = PlayerPrefs.GetString("PlayedTournamentCutsceneBefore", "false") != "true";
    }

    public override void OnCutsceneFinished()
    {
        if (!FirstTimePlaying)
            return;

        PlayerPrefs.SetString("PlayedTournamentCutsceneBefore", "true");
        PlayerPrefs.Save();
        FirstTimePlaying = false;
    }
}
