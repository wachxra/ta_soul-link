using UnityEngine;
using UnityEngine.SceneManagement;

public class BenchmarkSceneSelector : MonoBehaviour
{
    [Header("Benchmark Scenes")]
    [SerializeField] private string sceneA = "A";
    [SerializeField] private string sceneB = "B";
    [SerializeField] private string sceneC = "C";
    [SerializeField] private string sceneD = "D";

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