using UnityEngine;

public class BenchmarkSettings : MonoBehaviour
{
    private void Awake()
    {
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = -1;
        Application.runInBackground = true;

        Screen.SetResolution(
            1920,
            1080,
            FullScreenMode.Windowed
        );
    }
}