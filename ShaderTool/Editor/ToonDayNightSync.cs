using UnityEditor;
using UnityEngine;

// Jour / nuit : garde ce qui a été changé à la main sur le soleil, l'ambiance ou les reflets en plein jour
// (ou en pleine nuit), voir ToonDayNight.KeepManualChanges. Vérifié 4 fois par seconde, en mode édition seulement.
[InitializeOnLoad]
public static class ToonDayNightSync
{
    private static double nextCheck;

    static ToonDayNightSync()
    {
        EditorApplication.update += Check;
    }

    private static void Check()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.timeSinceStartup < nextCheck) return;
        nextCheck = EditorApplication.timeSinceStartup + 0.25;
        foreach (var dayNight in Object.FindObjectsByType<ToonDayNight>(FindObjectsSortMode.None))
            if (dayNight.isActiveAndEnabled)
                dayNight.KeepManualChanges();
    }
}
