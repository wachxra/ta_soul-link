using System.Linq;
using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;
using System.Collections;

public class PlayerFormSwitcher : MonoBehaviour
{
    [Header("Prefabs")]
    public GameObject spiritPrefab;

    [Header("Settings")]
    public KeyCode switchKey = KeyCode.F;
    public float spiritRadius = 5f;
    public float boxMoveSpeed = 5f;

    [Header("Camera")]
    public CameraFollowPlayer cameraFollow;

    [Header("Spirit Scene")]
    public SpiritSceneManager spiritScene;

    [Header("Spirit Spawn Benchmark")]
    [SerializeField] private BenchmarkSceneSelector benchmarkSelector;
    private readonly List<GameObject> benchmarkSpirits = new List<GameObject>();
    private GameObject benchmarkStaging;
    [SerializeField, Min(0.1f)] private float benchmarkSpiritSpacing = 0.8f;
    [SerializeField, Min(1)] private int benchmarkSpiritColumns = 10;
    private static readonly ProfilerMarker SpawnMarker = new ProfilerMarker("Benchmark.Spirit.Instantiate");
    private static readonly ProfilerMarker DestroyMarker = new ProfilerMarker("Benchmark.Spirit.DestroyRequest");

    [Header("Final Optimization")]
    [SerializeField] private bool reuseSpirit = true;
    private GameObject pooledSpirit;
    private readonly List<GameObject> pooledBenchmarkSpirits = new List<GameObject>();
    private static readonly ProfilerMarker ReuseMarker = new ProfilerMarker("SoulLink.Spirit.Reuse");
    private GameObject spiritInstance;
    private bool isInSpirit = false;

    private Animator hostAnimator;

    private UIManager ui;

    void Start()
    {
        string family = GameplaySceneRoute.Family(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
        if (family == "Before_" || family == "Final_")
        {
            reuseSpirit = family == "Final_";
        }
        if (benchmarkSelector == null) benchmarkSelector = FindAnyObjectByType<BenchmarkSceneSelector>();
        ui = FindAnyObjectByType<UIManager>();
        hostAnimator = GetComponent<Animator>();

        Collider2D playerCol = GetComponent<Collider2D>();
        Collider2D[] boxCols = GameObject.FindGameObjectsWithTag("Box")
                                       .Select(b => b.GetComponent<Collider2D>())
                                       .ToArray();

        foreach (var boxCol in boxCols)
        {
            if (boxCol != null)
                Physics2D.IgnoreCollision(playerCol, boxCol, true);
        }

        if (reuseSpirit && spiritPrefab != null)
        {
            pooledSpirit = Instantiate(spiritPrefab, transform.position, Quaternion.identity);
            pooledSpirit.SetActive(false);
        }
        UpdateAllDoorsVisual(false);

        if (spiritScene != null)
            spiritScene.SetSpiritMode(false);
    }

    private void Update()
    {
        if (PauseMenuManager.GameIsPaused || (benchmarkSelector != null && benchmarkSelector.IsEnteringWorkloadLevel)) return;

        if (Input.GetKeyDown(switchKey))
        {
            if (!isInSpirit)
                BecomeSpirit();
            else
                ReturnToBody();
        }
    }

    private void BecomeSpirit()
    {
        ui?.SetForm(true);

        hostAnimator?.SetBool("isSpiritMode", true);

        if (spiritPrefab == null) return;

        AudioManager.Instance?.PlaySFX("spiritOn");
        AudioManager.Instance?.StopLoopSFX("walking");

        if (reuseSpirit)
        {
            using (ReuseMarker.Auto())
            {
                if (pooledSpirit == null) pooledSpirit = Instantiate(spiritPrefab, transform.position, Quaternion.identity);
                spiritInstance = pooledSpirit;
                spiritInstance.GetComponent<SpiritController>().ResetForReuse(transform.position);
                spiritInstance.SetActive(true);
            }
        }
        else
        {
            using (SpawnMarker.Auto()) spiritInstance = Instantiate(spiritPrefab, transform.position, Quaternion.identity);
        }
        SpawnBenchmarkSpirits();

        SpiritController spiritCtrl = spiritInstance.GetComponent<SpiritController>();
        spiritCtrl.hostBody = this.transform;
        spiritCtrl.maxRadius = spiritRadius;
        spiritCtrl.cameraFollow = cameraFollow;

        spiritCtrl.SetBoxMoveSpeed(boxMoveSpeed);

        if (spiritScene != null)
        {
            spiritScene.spirit = spiritInstance.transform;
            spiritScene.hostBody = this.transform;
            spiritScene.SetSpiritMode(true);
        }

        isInSpirit = true;

        GetComponent<PlayerController>().enabled = false;
        GetComponent<Rigidbody2D>().linearVelocity = Vector2.zero;

        if (cameraFollow != null)
            cameraFollow.player = spiritInstance.transform;

        UpdateAllDoorsVisual(true);

        AudioManager.Instance?.PlayLoopSFX("spiritHaunting");
    }


    public void ReturnToBody()
    {
        ui?.SetForm(false);
        hostAnimator?.SetBool("isSpiritMode", false);

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance?.StopLoopSFX("boxMoving");
            AudioManager.Instance.StopLoopSFX("spiritHaunting");
            AudioManager.Instance.PlaySFX("spiritOff");
        }

        if (spiritInstance != null)
        {
            SpiritController spiritCtrl = spiritInstance.GetComponent<SpiritController>();
            if (spiritCtrl != null)
            {
                spiritCtrl.ReleasePossessedBox();
            }

            if (spiritInstance == pooledSpirit) { using (ReuseMarker.Auto()) spiritInstance.SetActive(false); }
            else { using (DestroyMarker.Auto()) Destroy(spiritInstance); }
            spiritInstance = null;
        }

        ClearBenchmarkSpirits();
        isInSpirit = false;

        PlayerController playerCtrl = GetComponent<PlayerController>();
        playerCtrl.enabled = false;

        if (cameraFollow != null)
            cameraFollow.player = this.transform;

        UpdateAllDoorsVisual(false);

        if (spiritScene != null)
        {
            spiritScene.SetSpiritMode(false);
            spiritScene.spirit = null;
        }

        StartCoroutine(EnableMovementAfterAnimation());
    }

    private void SpawnBenchmarkSpirits()
    {
        if (benchmarkSelector == null || !benchmarkSelector.SpiritSpawnBenchmarkActive) return;
        int count = benchmarkSelector.SpiritSpawnCount - 1;
        if (count <= 0) return;
        if (benchmarkStaging == null)
        {
            benchmarkStaging = new GameObject("Benchmark Spirit Instances");
            benchmarkStaging.SetActive(false);
        }
        benchmarkStaging.SetActive(false);
        using (SpawnMarker.Auto())
        {
            for (int i = 0; i < count; i++)
            {
                int columns = Mathf.Max(1, benchmarkSpiritColumns);
                int column = i % columns;
                int row = i / columns;
                Vector3 offset = new Vector3((column - (columns - 1) * 0.5f) * benchmarkSpiritSpacing,
                    (row + 1) * benchmarkSpiritSpacing, 0f);
                if (reuseSpirit && i < pooledBenchmarkSpirits.Count && pooledBenchmarkSpirits[i] != null)
                {
                    GameObject cached = pooledBenchmarkSpirits[i];
                    cached.transform.SetPositionAndRotation(transform.position + offset, Quaternion.identity);
                    cached.SetActive(true);
                    benchmarkSpirits.Add(cached);
                    continue;
                }
                GameObject clone = Instantiate(spiritPrefab, transform.position + offset, Quaternion.identity, benchmarkStaging.transform);
                foreach (MonoBehaviour behaviour in clone.GetComponentsInChildren<MonoBehaviour>(true))
                    behaviour.enabled = false;
                foreach (Collider2D collider in clone.GetComponentsInChildren<Collider2D>(true))
                    collider.enabled = false;
                foreach (Rigidbody2D body in clone.GetComponentsInChildren<Rigidbody2D>(true))
                    body.simulated = false;
                foreach (Transform child in clone.GetComponentsInChildren<Transform>(true))
                    child.gameObject.tag = "Untagged";
                clone.SetActive(true);
                benchmarkSpirits.Add(clone);
                if (reuseSpirit) pooledBenchmarkSpirits.Add(clone);
            }
            benchmarkStaging.SetActive(true);
        }
    }

    private void ClearBenchmarkSpirits()
    {
        using (DestroyMarker.Auto())
        {
            foreach (GameObject clone in benchmarkSpirits)
                if (clone != null) { clone.SetActive(false); if (!pooledBenchmarkSpirits.Contains(clone)) Destroy(clone); }
            benchmarkSpirits.Clear();
        }
    }

    private void OnDestroy()
    {
        if (benchmarkStaging != null) Destroy(benchmarkStaging);
        if (pooledSpirit != null) Destroy(pooledSpirit);
        if (spiritInstance != null && spiritInstance != pooledSpirit) Destroy(spiritInstance);
    }

    private IEnumerator EnableMovementAfterAnimation()
    {
        yield return new WaitForSeconds(0.25f);

        GetComponent<PlayerController>().enabled = true;
    }

    private void UpdateAllDoorsVisual(bool isSpirit)
    {
        GhostDoor[] doors = GameObject.FindObjectsByType<GhostDoor>(FindObjectsSortMode.None);
        foreach (var door in doors)
            door.UpdateDoorVisualForViewer(isSpirit);
    }
}