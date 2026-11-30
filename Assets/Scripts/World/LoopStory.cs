using UnityEngine;

// The loop the story is about. The player has woken up here many times before;
// every game is the next attempt. The intro counts it, the notes are signed by
// the player's past attempts, and the ending sends them back to the start.
//
// Text can use these tokens, filled in by Format():
//   {n}   this attempt          {p}   the previous attempt
//   {p2}  two attempts ago      {p3}  three ago      {p7} seven ago
public static class LoopStory
{
    const string RunsKey = "otherside.runs";
    // The first time anyone plays, they're already on their thirteenth attempt.
    const int AttemptsBeforeFirstRun = 12;

    // Times this player has started the game on this machine (1 = first time).
    public static int Runs => Mathf.Max(1, PlayerPrefs.GetInt(RunsKey, 1));
    public static int Attempt => AttemptsBeforeFirstRun + Runs;

    // Called once per game, by the intro.
    public static void BeginRun()
    {
        PlayerPrefs.SetInt(RunsKey, PlayerPrefs.GetInt(RunsKey, 0) + 1);
        PlayerPrefs.Save();
    }

    public static string Format(string text)
    {
        int n = Attempt;
        return text
            .Replace("{n}", n.ToString())
            .Replace("{p}", (n - 1).ToString())
            .Replace("{p2}", (n - 2).ToString())
            .Replace("{p3}", (n - 3).ToString())
            .Replace("{p7}", (n - 7).ToString());
    }
}
