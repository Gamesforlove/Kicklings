using System.Text.RegularExpressions;

public static class TournamentCutsceneContext
{
    public static string Country { get; set; }
    public static int NumPoints { get; set; }
    public static int NumTeams { get; set; }

    public static string AddTournamentDataToText(string text)
    {
        if (string.IsNullOrEmpty(text))
            return text;

        foreach (Match match in Regex.Matches(text, @"\[(.+?)\]"))
        {
            if (match.Value == "[playerCountry]")
                text = text.Replace("[playerCountry]", Country);
            else if (match.Value == "[numberOfTeams]")
                text = text.Replace("[numberOfTeams]", NumTeams.ToString());
            else if (match.Value == "[numberOfPointsToWin]")
                text = text.Replace("[numberOfPointsToWin]", NumPoints.ToString());
            else if (match.Value == "[gameIsChampionship]")
                text = text.Replace("[gameIsChampionship]", "tournament");
        }

        return text;
    }
}
