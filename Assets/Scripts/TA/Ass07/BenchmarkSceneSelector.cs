using UnityEngine;
using UnityEngine.SceneManagement;

public class BenchmarkSceneSelector : MonoBehaviour
{
    [Header("Benchmark Scenes")]
    [SerializeField] private string sceneA = "SceneA";
    [SerializeField] private string sceneB = "SceneB";
    [SerializeField] private string sceneC = "SceneC";
    [SerializeField] private string sceneD = "SceneD";
    [SerializeField] private string normalScene = "NormalScene";

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.F1))
            LoadScene(sceneA);

        else if (Input.GetKeyDown(KeyCode.F2))
            LoadScene(sceneB);

        else if (Input.GetKeyDown(KeyCode.F3))
            LoadScene(sceneC);

        else if (Input.GetKeyDown(KeyCode.F4))
            LoadScene(sceneD);

        else if (Input.GetKeyDown(KeyCode.F10))
            LoadScene(normalScene);

        else if (Input.GetKeyDown(KeyCode.F5))
            LoadScene(SceneManager.GetActiveScene().name);
    }

    private void LoadScene(string sceneName)
    {
        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError(
                "Scene not found: " + sceneName
            );
            return;
        }

        Time.timeScale = 1f;
        SceneManager.LoadScene(sceneName);
    }
}