using UnityEngine;
using UnityEngine.SceneManagement;
using System.Linq;

public class PersistentObjectsManager : MonoBehaviour
{
    [Header("Objects (Not Reset)")]
    public GameObject[] persistentObjects;

    [Header("Scenes (Not Reset)")]
    public string[] allowedScenes = { "Level01", "Level02" };

    private static bool isInitialized = false;
    private static string dataFamily;
    public static void PrepareFamily(string scene)
    {
        string family = GameplaySceneRoute.Family(scene);
        if (family == null) return;
        if (dataFamily != null && dataFamily != family) persistentPlayerData = null;
        dataFamily = family;
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        isInitialized = false;
        dataFamily = null;
        persistentPlayerData = null;
    }

    public static PlayerData persistentPlayerData;

    public class PlayerData
    {
        public int currentLife;
        public int shardCount;
        public int totalShardsCollected;
    }

    private bool ownsPersistence;

    private void Awake()
    {
        string currentScene = SceneManager.GetActiveScene().name;

        if (GameplaySceneRoute.IsGameplay(currentScene) || allowedScenes.Contains(currentScene))
        {
            if (!isInitialized)
            {
                foreach (GameObject obj in persistentObjects)
                    if (obj != null) DontDestroyOnLoad(obj);

                DontDestroyOnLoad(gameObject);
                isInitialized = true;
                ownsPersistence = true;

                SceneManager.sceneLoaded += OnSceneLoaded;
            }
            else
            {
                // Keep the original persistent objects; discard scene duplicates.
                foreach (GameObject obj in persistentObjects)
                    if (obj != null && obj.scene == gameObject.scene) Destroy(obj);
                Destroy(gameObject);
            }
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (ownsPersistence) isInitialized = false;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        foreach (GameObject obj in persistentObjects)
        {
            if (obj == null) continue;

            var uiManager = obj.GetComponent<UIManager>();
            if (uiManager != null)
            {
                var player = GameObject.FindGameObjectWithTag("Player");
                if (player != null)
                    uiManager.SendMessage("Start", SendMessageOptions.DontRequireReceiver);
            }

            var spiritScene = obj.GetComponent<SpiritSceneManager>();
            if (spiritScene != null)
            {
                var camera = Camera.main;
                if (camera != null)
                    spiritScene.mainCamera = camera;

                var player = GameObject.FindGameObjectWithTag("Player");
                if (player != null)
                    spiritScene.hostBody = player.transform;

                var spiritObj = GameObject.FindWithTag("Spirit");
                if (spiritObj != null)
                    spiritScene.spirit = spiritObj.transform;

                spiritScene.RefreshSceneObjects();
            }

            var pauseMenu = obj.GetComponent<PauseMenuManager>();
            if (pauseMenu != null)
            {
                if (pauseMenu.pauseMenuUI == null)
                    pauseMenu.pauseMenuUI = obj.transform.Find("PauseMenuUI")?.gameObject;

                if (pauseMenu.settingsPanel == null)
                    pauseMenu.settingsPanel = obj.transform.Find("SettingsPanel")?.gameObject;

                if (AudioManager.Instance != null)
                    AudioManager.Instance.RegisterUI(
                        pauseMenu.bgSliderSettings,
                        pauseMenu.sfxSliderSettings,
                        pauseMenu.bgToggleSettings,
                        pauseMenu.sfxToggleSettings,
                        pauseMenu.bgToggleLabelSettings,
                        pauseMenu.sfxToggleLabelSettings
                    );
            }
        }
    }

    public static void ResetPersistentObjects()
    {
        persistentPlayerData = new PlayerData
        {
            currentLife = 5,
            shardCount = 0,
            totalShardsCollected = 0
        };
    }
}