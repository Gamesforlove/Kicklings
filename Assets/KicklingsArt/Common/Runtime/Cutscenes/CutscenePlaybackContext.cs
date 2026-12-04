using System;
using System.Collections.Generic;
using UnityEngine;

// Mode-specific policy and text formatting for the shared cutscene player.
// Without a context, registered text formatters still apply and the skip button stays hidden.
public abstract class CutscenePlaybackContext : MonoBehaviour
{
    private static readonly List<Func<string, string>> textFormatters =
        new List<Func<string, string>>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetTextFormatters() => textFormatters.Clear();

    public static void RegisterTextFormatter(Func<string, string> formatter)
    {
        if (formatter == null || textFormatters.Contains(formatter))
            return;
        textFormatters.Add(formatter);
    }

    public static string FormatText(string text)
    {
        foreach (var formatter in textFormatters)
            text = formatter(text);
        return text;
    }

    public virtual bool CanSkipCutscene => false;

    public virtual string FormatDialogue(string text) => text;

    public virtual void OnCutsceneFinished() { }
}
