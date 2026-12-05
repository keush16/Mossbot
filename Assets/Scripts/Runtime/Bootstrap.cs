using UnityEngine;

namespace MossBot
{
    /// <summary>The only object in Main.unity. Builds the whole game at runtime.</summary>
    public class Bootstrap : MonoBehaviour
    {
        void Awake()
        {
            Application.targetFrameRate = 120;
            QualitySettings.vSyncCount = 1;
            // never start in exclusive fullscreen ("won't open" last time): default to a 1600×900 window
            if (!PlayerPrefs.HasKey("moss_window_init"))
            {
                PlayerPrefs.SetInt("moss_window_init", 1);
                Screen.SetResolution(1600, 900, FullScreenMode.Windowed);
            }
            Game.Create();
        }
    }
}
