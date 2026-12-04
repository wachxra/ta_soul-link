using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.Profiling;

public class BenchmarkSceneSelector : MonoBehaviour
{
    public enum WorkloadGroupMode
    {
        DisableGameObject,
        Light2D,
        OneWaySideCollision,
        GhostDoor,
        SpiritSceneManager,
        CustomComponent
    }

    [Serializable]
    public class WorkloadGroup
    {
        public GameObject root;

        public WorkloadGroupMode mode =
            WorkloadGroupMode.DisableGameObject;

        public string customComponentName;
    }

    public enum BenchmarkType
    {
        Final = 0,
        Ass07 = 1
    }

    [Header("Benchmark Mode")]
    [SerializeField] private BenchmarkType benchmarkType = BenchmarkType.Final;
    private bool finalGameplayMode => benchmarkType == BenchmarkType.Final;

    [Header("Final Scenes")]
    [SerializeField] private string beforeLevel01 = "Before_Level01";
    [SerializeField] private string beforeLevel02 = "Before_Level02";
    [SerializeField] private string finalLevel01 = "Final_Level01";
    [SerializeField] private string finalLevel02 = "Final_Level02";

    [Header("Benchmark Scenes")]
    [SerializeField] private string sceneA = "SceneA";
    [SerializeField] private string sceneB = "SceneB";
    [SerializeField] private string sceneC = "SceneC";
    [SerializeField] private string sceneD = "SceneD";
    [SerializeField] private string normalScene = "NormalScene";

    [Header("Resolution Settings")]
    [SerializeField] private int normalWidth = 1920;
    [SerializeField] private int normalHeight = 1080;
    [SerializeField] private int reducedWidth = 1280;
    [SerializeField] private int reducedHeight = 720;

    [Header("Performance Settings")]
    [SerializeField] private bool disableVSync = true;
    [SerializeField] private bool unlimitedFPS = true;

    [Header("Workload GameObjects")]
    [SerializeField]
    private GameObject[] workloadGameObjects =
        new GameObject[0];

    [Header("Workload Components")]
    [SerializeField]
    private Behaviour[] workloadComponents =
        new Behaviour[0];

    [Header("Automatic Workload Groups")]
    [SerializeField]
    private WorkloadGroup[] workloadGroups =
        new WorkloadGroup[0];

    [Header("Scalable Workload")]
    [SerializeField] private GameObject[] workloadLevels = new GameObject[0];
    [SerializeField, Min(0)] private int startingWorkloadLevel = 0;
    [SerializeField] private bool useDynamicWorkload = false;
    [SerializeField] private GameObject dynamicWorkloadTemplate;
    [SerializeField] private Transform dynamicWorkloadParent;
    [SerializeField] private Vector3 dynamicWorkloadOffset = new Vector3(10f, 0f, 0f);
    [SerializeField, Min(0)] private int dynamicMaxLevel = 0;
    private readonly List<GameObject> dynamicInstances = new List<GameObject>();
    [Header("Spirit Spawn Benchmark (Scene C)")]
    [SerializeField] private bool useSpiritSpawnBenchmark = false;
    public bool SpiritSpawnBenchmarkActive => !finalGameplayMode && useSpiritSpawnBenchmark && SceneManager.GetActiveScene().name == sceneC;
    public int SpiritSpawnCount => Mathf.Max(1, currentWorkloadLevel);
    public bool IsEnteringWorkloadLevel => enteringWorkloadLevel;
    private int currentWorkloadLevel;
    private bool enteringWorkloadLevel;
    private string workloadLevelInput = "";
    private string workloadInputError = "";
    private bool focusWorkloadInput;

    [Header("Benchmark HUD")]
    [SerializeField] private bool showHUD = true;

    [SerializeField, Min(0.1f)]
    private float refreshInterval = 0.5f;

    [SerializeField, Min(10)]
    private int fontSize = 15;

    [SerializeField]
    private Vector2 hudPosition = new Vector2(10f, 10f);

    [SerializeField, Min(250f)]
    private float hudWidth = 380f;

    [Header("Workload Level HUD")]
    [SerializeField] private bool showWorkloadLevelHUD = true;
    [SerializeField, Min(10)] private int workloadLevelFontSize = 24;
    [SerializeField] private Vector2 workloadLevelMargin = new Vector2(12f, 12f);
    private GUIStyle workloadLevelStyle;

    private bool reducedWorkload;

    private readonly List<GameObject> targetObjects =
        new List<GameObject>();

    private readonly List<Behaviour> targetComponents =
        new List<Behaviour>();

    private readonly Dictionary<GameObject, bool>
        originalObjectStates =
        new Dictionary<GameObject, bool>();

    private readonly Dictionary<Behaviour, bool>
        originalComponentStates =
        new Dictionary<Behaviour, bool>();

    private float elapsedTime;
    private int frameCount;

    private float fps;
    private float frameTime;
    private float maxFrameTime;
    private float minFrameTime = float.PositiveInfinity;
    private double totalMeasuredSeconds;
    private long measuredFrames;
    private bool skipNextPerformanceSample;

    private double cpuFrameTime = -1;
    private double cpuMainThreadTime = -1;
    private double cpuRenderThreadTime = -1;
    private double gpuFrameTime = -1;

    private long drawCalls = -1;
    private long batches = -1;
    private long setPassCalls = -1;
    private long triangles = -1;
    private long vertices = -1;

    private long gcAllocated = -1;
    private long gcUsedMemory = -1;

    private double physics2DTime = -1;

    private readonly FrameTiming[] frameTimings =
        new FrameTiming[1];

    private ProfilerRecorder drawCallsRecorder;
    private ProfilerRecorder batchesRecorder;
    private ProfilerRecorder setPassRecorder;
    private ProfilerRecorder trianglesRecorder;
    private ProfilerRecorder verticesRecorder;

    private ProfilerRecorder gcAllocatedRecorder;
    private ProfilerRecorder gcUsedMemoryRecorder;

    private ProfilerRecorder physics2DRecorder;

    private GUIStyle hudStyle;
    private Texture2D hudBackground;

    private string hudText = "";

    private readonly StringBuilder textBuilder =
        new StringBuilder(2048);

    private void Awake()
    {
        if (disableVSync)
            QualitySettings.vSyncCount = 0;

        if (unlimitedFPS)
            Application.targetFrameRate = -1;

        if (!finalGameplayMode) InitializeWorkloadLevels();
        SetResolution(normalWidth, normalHeight);
    }

    private void Start()
    {
        if (!finalGameplayMode)
        {
            CollectWorkloadTargets();
            RefreshBenchmarkVisuals();
        }

        StartProfilerRecorders();

        UpdateHUDText();
    }

    private void Update()
    {
        HandleInput();

        FrameTimingManager.CaptureFrameTimings();

        UpdatePerformance();
    }

    private void HandleInput()
    {
        if (finalGameplayMode)
        {
            if (Input.GetKeyDown(KeyCode.F1)) LoadScene(beforeLevel01);
            else if (Input.GetKeyDown(KeyCode.F2)) LoadScene(beforeLevel02);
            else if (Input.GetKeyDown(KeyCode.F3)) LoadScene(finalLevel01);
            else if (Input.GetKeyDown(KeyCode.F4)) LoadScene(finalLevel02);
            else if (Input.GetKeyDown(KeyCode.F5)) LoadScene(SceneManager.GetActiveScene().name);
            else if (Input.GetKeyDown(KeyCode.F6)) SetResolution(normalWidth, normalHeight);
            else if (Input.GetKeyDown(KeyCode.F7)) SetResolution(reducedWidth, reducedHeight);
            else if (Input.GetKeyDown(KeyCode.F9)) { showHUD = !showHUD; if (showHUD) UpdateHUDText(); }
            else if (Input.GetKeyDown(KeyCode.F11)) ResetPerformance();
            return;
        }
        if (enteringWorkloadLevel) return;
        if (Input.GetKeyDown(KeyCode.Period) || Input.GetKeyDown(KeyCode.KeypadPeriod))
        {
            enteringWorkloadLevel = true;
            workloadLevelInput = currentWorkloadLevel.ToString();
            workloadInputError = "";
            focusWorkloadInput = true;
            return;
        }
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

        else if (Input.GetKeyDown(KeyCode.F6))
            SetResolution(normalWidth, normalHeight);

        else if (Input.GetKeyDown(KeyCode.F7))
            SetResolution(reducedWidth, reducedHeight);

        else if (Input.GetKeyDown(KeyCode.F8))
            ToggleWorkload();

        else if (Input.GetKeyDown(KeyCode.F9))
        {
            showHUD = !showHUD;

            if (showHUD)
                UpdateHUDText();
        }

        else if (Input.GetKeyDown(KeyCode.F10))
            LoadScene(normalScene);

        else if (Input.GetKeyDown(KeyCode.F11))
        {
            ResetPerformance();
        }
        else if (Input.GetKeyDown(KeyCode.Minus) || Input.GetKeyDown(KeyCode.KeypadMinus))
            ChangeWorkloadLevel(-1);
        else if (Input.GetKeyDown(KeyCode.Equals) || Input.GetKeyDown(KeyCode.Plus) || Input.GetKeyDown(KeyCode.KeypadPlus))
            ChangeWorkloadLevel(1);
    }

    private void SetWorkloadLevel(int target)
    {
        if (SpiritSpawnBenchmarkActive)
        {
            currentWorkloadLevel = Mathf.Clamp(target, 1, dynamicMaxLevel > 0 ? dynamicMaxLevel : int.MaxValue);
            ResetPerformance();
            UpdateHUDText();
            return;
        }
        if (target == currentWorkloadLevel) return;
        if (reducedWorkload) RestoreWorkload();
        if (useDynamicWorkload)
        {
            while (dynamicInstances.Count < target)
                if (!AddDynamicLevel()) break;
            while (dynamicInstances.Count > target)
            {
                int last = dynamicInstances.Count - 1;
                GameObject instance = dynamicInstances[last];
                dynamicInstances.RemoveAt(last);
                if (instance != null) { instance.SetActive(false); Destroy(instance); }
            }
            currentWorkloadLevel = dynamicInstances.Count;
        }
        else
        {
            currentWorkloadLevel = Mathf.Clamp(target, 0, workloadLevels.Length);
            ApplyWorkloadLevel();
        }
        CollectWorkloadTargets();
        RefreshBenchmarkVisuals();
        ResetPerformance();
    }

    private void ConfirmWorkloadInput()
    {
        int target;
        int maximum = (SpiritSpawnBenchmarkActive || useDynamicWorkload) ? (dynamicMaxLevel > 0 ? dynamicMaxLevel : int.MaxValue) : workloadLevels.Length;
        if (!int.TryParse(workloadLevelInput, out target) || target < (SpiritSpawnBenchmarkActive ? 1 : 0) || target > maximum)
        {
            workloadInputError = "Enter a whole number from " + (SpiritSpawnBenchmarkActive ? 1 : 0) + " to " + maximum;
            return;
        }
        if (!SpiritSpawnBenchmarkActive && useDynamicWorkload && target > currentWorkloadLevel && dynamicWorkloadTemplate == null)
        {
            workloadInputError = "Assign a Dynamic Workload Template first.";
            return;
        }
        enteringWorkloadLevel = false;
        SetWorkloadLevel(target);
    }

    private void DrawWorkloadInput()
    {
        if (!enteringWorkloadLevel) return;
        float width = Mathf.Min(420f, Screen.width - 20f);
        Rect rect = new Rect((Screen.width - width) / 2f, (Screen.height - 180f) / 2f, width, 180f);
        GUI.Box(rect, "SET WORKLOAD LEVEL");
        GUI.Label(new Rect(rect.x + 15, rect.y + 30, width - 30, 25), SpiritSpawnBenchmarkActive ? "Total spirits per F switch (including player):" : "Total additional workload groups:");
        GUI.SetNextControlName("BenchmarkWorkloadInput");
        workloadLevelInput = GUI.TextField(new Rect(rect.x + 15, rect.y + 58, width - 30, 28), workloadLevelInput, 10);
        if (focusWorkloadInput && Event.current.type == EventType.Repaint)
        {
            GUI.FocusControl("BenchmarkWorkloadInput");
            focusWorkloadInput = false;
        }
        bool confirm = GUI.Button(new Rect(rect.x + 15, rect.y + 95, (width - 40) / 2, 30), "Apply (Enter)");
        bool cancel = GUI.Button(new Rect(rect.x + width / 2 + 5, rect.y + 95, (width - 40) / 2, 30), "Cancel (Esc)");
        Event e = Event.current;
        if (e.type == EventType.KeyDown)
        {
            if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) { confirm = true; e.Use(); }
            else if (e.keyCode == KeyCode.Escape) { cancel = true; e.Use(); }
        }
        GUI.Label(new Rect(rect.x + 15, rect.y + 132, width - 30, 40), workloadInputError);
        if (cancel) enteringWorkloadLevel = false;
        else if (confirm) ConfirmWorkloadInput();
    }

    private void InitializeWorkloadLevels()
    {
        if (SpiritSpawnBenchmarkActive)
        {
            foreach (GameObject root in workloadLevels)
                if (root != null && !transform.IsChildOf(root.transform)) root.SetActive(false);
            currentWorkloadLevel = Mathf.Clamp(startingWorkloadLevel, 1, dynamicMaxLevel > 0 ? dynamicMaxLevel : int.MaxValue);
            return;
        }
        if (useDynamicWorkload)
        {
            foreach (GameObject root in workloadLevels)
                if (root != null && !transform.IsChildOf(root.transform)) root.SetActive(false);
            currentWorkloadLevel = 0;
            int start = dynamicMaxLevel > 0 ? Mathf.Min(startingWorkloadLevel, dynamicMaxLevel) : startingWorkloadLevel;
            for (int i = 0; i < start; i++) if (!AddDynamicLevel()) break;
            return;
        }
        var validLevels = new List<GameObject>();
        var seen = new HashSet<GameObject>();
        foreach (GameObject root in workloadLevels)
        {
            if (root == null || transform.IsChildOf(root.transform) || !seen.Add(root))
            {
                Debug.LogWarning("Benchmark: invalid or duplicate workload level.");
                continue;
            }
            validLevels.Add(root);
        }
        workloadLevels = validLevels.ToArray();
        currentWorkloadLevel = Mathf.Clamp(startingWorkloadLevel, 0, workloadLevels.Length);
        ApplyWorkloadLevel();
    }

    private void ChangeWorkloadLevel(int step)
    {
        if (SpiritSpawnBenchmarkActive)
        {
            if (step > 0 && currentWorkloadLevel == int.MaxValue) return;
            SetWorkloadLevel(currentWorkloadLevel + step);
            return;
        }
        if (useDynamicWorkload)
        {
            if (step < 0 && dynamicInstances.Count == 0) return;
            if (step > 0 && dynamicMaxLevel > 0 && currentWorkloadLevel >= dynamicMaxLevel) return;
            if (reducedWorkload) RestoreWorkload();
            if (step > 0) { if (!AddDynamicLevel()) return; }
            else
            {
                int last = dynamicInstances.Count - 1;
                GameObject instance = dynamicInstances[last];
                dynamicInstances.RemoveAt(last);
                if (instance != null) { instance.SetActive(false); Destroy(instance); }
                currentWorkloadLevel = dynamicInstances.Count;
            }
            CollectWorkloadTargets();
            RefreshBenchmarkVisuals();
            ResetPerformance();
            return;
        }
        if (workloadLevels.Length == 0)
        {
            Debug.LogWarning("Benchmark: assign Workload Levels in Inspector for this scene.");
            return;
        }
        int next = Mathf.Clamp(currentWorkloadLevel + step, 0, workloadLevels.Length);
        if (next == currentWorkloadLevel)
        {
            Debug.Log("Benchmark: workload level limit reached: " + currentWorkloadLevel);
            return;
        }

        if (reducedWorkload)
            RestoreWorkload();

        currentWorkloadLevel = next;
        ApplyWorkloadLevel();
        CollectWorkloadTargets();
        RefreshBenchmarkVisuals();
        ResetPerformance();
        Debug.Log($"Benchmark Workload Level: {currentWorkloadLevel}/{workloadLevels.Length}");
    }

    private bool AddDynamicLevel()
    {
        if (dynamicWorkloadTemplate == null || transform.IsChildOf(dynamicWorkloadTemplate.transform) ||
            (dynamicWorkloadParent != null && !dynamicWorkloadParent.gameObject.activeInHierarchy))
        {
            Debug.LogWarning("Benchmark: assign a valid template and active parent.");
            return false;
        }
        int level = dynamicInstances.Count + 1;
        GameObject instance = Instantiate(dynamicWorkloadTemplate,
            dynamicWorkloadTemplate.transform.position + dynamicWorkloadOffset * level,
            dynamicWorkloadTemplate.transform.rotation, dynamicWorkloadParent);
        instance.name = "Dynamic_Workload_" + level;
        instance.SetActive(true);
        dynamicInstances.Add(instance);
        currentWorkloadLevel = dynamicInstances.Count;
        return true;
    }

    private void RefreshBenchmarkVisuals()
    {
        if (SceneManager.GetActiveScene().name != sceneA) return;
        foreach (SpiritSceneManager manager in FindObjectsByType<SpiritSceneManager>(FindObjectsSortMode.None))
            manager.RefreshSceneObjects();
    }

    private void ApplyWorkloadLevel()
    {
        for (int i = 0; i < workloadLevels.Length; i++)
        {
            GameObject target = workloadLevels[i];
            if (target == null || transform.IsChildOf(target.transform))
                continue;

            bool active = i < currentWorkloadLevel;
            if (target.activeSelf != active)
                target.SetActive(active);
            if (active && !target.activeInHierarchy)
                Debug.LogWarning("Benchmark: parent is inactive for " + target.name);
        }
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

    private void SetResolution(int width, int height)
    {
        Screen.SetResolution(
            width,
            height,
            FullScreenMode.Windowed
        );

        ResetPerformance();
    }

    private void CollectWorkloadTargets()
    {
        targetObjects.Clear();
        targetComponents.Clear();

        HashSet<GameObject> uniqueObjects =
            new HashSet<GameObject>();

        HashSet<Behaviour> uniqueComponents =
            new HashSet<Behaviour>();

        foreach (GameObject target in workloadGameObjects)
        {
            AddWorkloadObject(
                target,
                uniqueObjects
            );
        }

        foreach (Behaviour component in workloadComponents)
        {
            AddWorkloadComponent(
                component,
                uniqueComponents
            );
        }

        foreach (WorkloadGroup group in workloadGroups)
        {
            if (group == null || group.root == null)
                continue;

            if (group.mode ==
                WorkloadGroupMode.DisableGameObject)
            {
                AddWorkloadObject(
                    group.root,
                    uniqueObjects
                );

                continue;
            }

            string componentName =
                GetGroupComponentName(group);

            if (string.IsNullOrEmpty(componentName))
                continue;

            Behaviour[] children =
                group.root.GetComponentsInChildren<Behaviour>(
                    true
                );

            foreach (Behaviour child in children)
            {
                if (child == null)
                    continue;

                Type type = child.GetType();

                if (type.Name == componentName ||
                    type.FullName == componentName)
                {
                    AddWorkloadComponent(
                        child,
                        uniqueComponents
                    );
                }
            }
        }

        Debug.Log(
            "Benchmark Targets | GameObjects: " +
            targetObjects.Count +
            " | Components: " +
            targetComponents.Count
        );
    }

    private string GetGroupComponentName(
        WorkloadGroup group)
    {
        switch (group.mode)
        {
            case WorkloadGroupMode.Light2D:
                return "Light2D";

            case WorkloadGroupMode.OneWaySideCollision:
                return "OneWaySideCollision";

            case WorkloadGroupMode.GhostDoor:
                return "GhostDoor";

            case WorkloadGroupMode.SpiritSceneManager:
                return "SpiritSceneManager";

            case WorkloadGroupMode.CustomComponent:
                return group.customComponentName;

            default:
                return "";
        }
    }

    private void AddWorkloadObject(
        GameObject target,
        HashSet<GameObject> uniqueObjects)
    {
        if (target == null)
            return;

        if (transform.IsChildOf(target.transform))
        {
            Debug.LogWarning(
                "Cannot disable BenchmarkManager " +
                "or its parent: " + target.name
            );

            return;
        }

        if (uniqueObjects.Add(target))
            targetObjects.Add(target);
    }

    private void AddWorkloadComponent(
        Behaviour component,
        HashSet<Behaviour> uniqueComponents)
    {
        if (component == null || component == this)
            return;

        if (uniqueComponents.Add(component))
            targetComponents.Add(component);
    }

    private void ToggleWorkload()
    {
        if (targetObjects.Count == 0 &&
            targetComponents.Count == 0)
        {
            Debug.LogWarning(
                "No workload targets assigned."
            );

            return;
        }

        if (!reducedWorkload)
        {
            ReduceWorkload();
        }
        else
        {
            RestoreWorkload();
        }

        ResetPerformance();

        Debug.Log(
            "Benchmark Workload: " +
            (reducedWorkload ? "REDUCED" : "NORMAL")
        );
    }

    private void ReduceWorkload()
    {
        originalObjectStates.Clear();
        originalComponentStates.Clear();

        foreach (GameObject target in targetObjects)
        {
            if (target == null)
                continue;

            originalObjectStates[target] =
                target.activeSelf;
        }

        foreach (Behaviour component in targetComponents)
        {
            if (component == null)
                continue;

            originalComponentStates[component] =
                component.enabled;
        }

        foreach (Behaviour component in targetComponents)
        {
            if (component != null)
                component.enabled = false;
        }

        foreach (GameObject target in targetObjects)
        {
            if (target != null)
                target.SetActive(false);
        }

        reducedWorkload = true;
    }

    private void RestoreWorkload()
    {
        foreach (var entry in originalComponentStates)
        {
            if (entry.Key != null)
                entry.Key.enabled = entry.Value;
        }

        foreach (var entry in originalObjectStates)
        {
            if (entry.Key != null)
                entry.Key.SetActive(entry.Value);
        }

        originalObjectStates.Clear();
        originalComponentStates.Clear();

        reducedWorkload = false;
    }

    private void StartProfilerRecorders()
    {
        drawCallsRecorder = CreateRecorder(
            ProfilerCategory.Render,
            "Draw Calls Count"
        );

        batchesRecorder = CreateRecorder(
            ProfilerCategory.Render,
            "Batches Count"
        );

        setPassRecorder = CreateRecorder(
            ProfilerCategory.Render,
            "SetPass Calls Count"
        );

        trianglesRecorder = CreateRecorder(
            ProfilerCategory.Render,
            "Triangles Count"
        );

        verticesRecorder = CreateRecorder(
            ProfilerCategory.Render,
            "Vertices Count"
        );

        gcAllocatedRecorder = CreateRecorder(
            ProfilerCategory.Memory,
            "GC Allocated In Frame"
        );

        gcUsedMemoryRecorder = CreateRecorder(
            ProfilerCategory.Memory,
            "GC Used Memory"
        );

        physics2DRecorder = CreateRecorder(
            ProfilerCategory.Physics,
            "Physics2D.Simulate"
        );
    }

    private ProfilerRecorder CreateRecorder(
        ProfilerCategory category,
        string statName)
    {
        try
        {
            return ProfilerRecorder.StartNew(
                category,
                statName,
                1
            );
        }
        catch
        {
            return default;
        }
    }

    private long ReadRecorder(
        ProfilerRecorder recorder)
    {
        if (!recorder.Valid || recorder.Count == 0)
            return -1;

        return recorder.LastValue;
    }

    private void UpdateFrameTimings()
    {
        cpuFrameTime = -1;
        cpuMainThreadTime = -1;
        cpuRenderThreadTime = -1;
        gpuFrameTime = -1;

        uint count =
            FrameTimingManager.GetLatestTimings(
                1,
                frameTimings
            );

        if (count == 0)
            return;

        FrameTiming timing = frameTimings[0];

        cpuFrameTime =
            ValidateTiming(timing.cpuFrameTime);

        cpuMainThreadTime =
            ValidateTiming(timing.cpuMainThreadFrameTime);

        cpuRenderThreadTime =
            ValidateTiming(timing.cpuRenderThreadFrameTime);

        gpuFrameTime =
            ValidateTiming(timing.gpuFrameTime);
    }

    private double ValidateTiming(double value)
    {
        if (value <= 0 ||
            double.IsNaN(value) ||
            double.IsInfinity(value))
        {
            return -1;
        }

        return value;
    }

    private void UpdateProfilerStats()
    {
        drawCalls = ReadRecorder(drawCallsRecorder);
        batches = ReadRecorder(batchesRecorder);
        setPassCalls = ReadRecorder(setPassRecorder);

        triangles = ReadRecorder(trianglesRecorder);
        vertices = ReadRecorder(verticesRecorder);

        gcAllocated = ReadRecorder(gcAllocatedRecorder);
        gcUsedMemory = ReadRecorder(gcUsedMemoryRecorder);

        long physicsValue =
            ReadRecorder(physics2DRecorder);

        physics2DTime =
            physicsValue >= 0
            ? physicsValue / 1000000.0
            : -1;
    }

    private void UpdatePerformance()
    {
        if (skipNextPerformanceSample)
        {
            skipNextPerformanceSample = false;
            return;
        }

        float delta = Time.unscaledDeltaTime;

        if (delta <= 0f)
            return;

        elapsedTime += delta;
        frameCount++;

        float currentFrameTime = delta * 1000f;
        totalMeasuredSeconds += delta;
        measuredFrames++;
        minFrameTime = Mathf.Min(minFrameTime, currentFrameTime);

        if (currentFrameTime > maxFrameTime)
            maxFrameTime = currentFrameTime;

        if (elapsedTime <
            Mathf.Max(0.1f, refreshInterval))
        {
            return;
        }

        fps = frameCount / elapsedTime;

        frameTime =
            elapsedTime / frameCount * 1000f;

        elapsedTime = 0f;
        frameCount = 0;

        if (showHUD)
        {
            UpdateFrameTimings();
            UpdateProfilerStats();
            UpdateHUDText();
        }
    }

    private void ResetPerformance()
    {
        elapsedTime = 0f;
        frameCount = 0;

        fps = 0f;
        frameTime = 0f;
        maxFrameTime = 0f;
        minFrameTime = float.PositiveInfinity;
        totalMeasuredSeconds = 0.0;
        measuredFrames = 0;
        skipNextPerformanceSample = true;

        cpuFrameTime = -1;
        cpuMainThreadTime = -1;
        cpuRenderThreadTime = -1;
        gpuFrameTime = -1;

        if (showHUD)
            UpdateHUDText();
    }

    private string FormatTime(double value)
    {
        return value >= 0
            ? value.ToString("F2") + " ms"
            : "N/A";
    }

    private string FormatCount(long value)
    {
        return value >= 0
            ? value.ToString("N0")
            : "N/A";
    }

    private string FormatMemory(long bytes)
    {
        if (bytes < 0)
            return "N/A";

        if (bytes >= 1073741824)
        {
            return
                (bytes / 1073741824.0).ToString("F2")
                + " GB";
        }

        if (bytes >= 1048576)
        {
            return
                (bytes / 1048576.0).ToString("F2")
                + " MB";
        }

        if (bytes >= 1024)
        {
            return
                (bytes / 1024.0).ToString("F2")
                + " KB";
        }

        return bytes + " B";
    }

    private string GetFPSColor()
    {
        if (fps >= 60f)
            return "#86EFAC";

        if (fps >= 30f)
            return "#FACC15";

        return "#F87171";
    }

    private void AppendStat(
        string label,
        string value)
    {
        textBuilder.Append(label);
        textBuilder.Append(": ");
        textBuilder.AppendLine(value);
    }

    private void UpdateHUDText()
    {
        textBuilder.Clear();

        string workloadStatus;

        if (targetObjects.Count == 0 &&
            targetComponents.Count == 0)
        {
            workloadStatus = "N/A";
        }
        else
        {
            workloadStatus =
                reducedWorkload
                ? "<color=#FACC15>REDUCED</color>"
                : "<color=#86EFAC>NORMAL</color>";
        }

        textBuilder.AppendLine(
            "<b>BENCHMARK MONITOR</b>"
        );

        AppendStat("Benchmark Type", benchmarkType.ToString());

        AppendStat(
            "Scene",
            SceneManager.GetActiveScene().name
        );

        AppendStat(
            "Resolution",
            Screen.width + " x " + Screen.height
        );

        if (!finalGameplayMode)
        {
            AppendStat(
                "Workload",
                workloadStatus
            );

            AppendStat("Dynamic Workload", ToggleStatus(useDynamicWorkload && !SpiritSpawnBenchmarkActive));
            if (SpiritSpawnBenchmarkActive) AppendStat("Spirit Spawn Mode", "ON (next F switch)");
            AppendStat("VSync", ToggleStatus(QualitySettings.vSyncCount > 0));
            AppendStat("FPS Limit", Application.targetFrameRate > 0
                ? Application.targetFrameRate.ToString() : "OFF (Unlimited request)");

            AppendStat(
                "Targets",
                targetObjects.Count + " Objects / " +
                targetComponents.Count + " Components"
            );

            textBuilder.AppendLine();

            textBuilder.AppendLine("<color=#8AB4F8><b>WORKLOAD LEVEL</b></color>");
            string maximumLevel = (SpiritSpawnBenchmarkActive || useDynamicWorkload)
                ? (dynamicMaxLevel == 0 ? "Unlimited" : dynamicMaxLevel.ToString())
                : workloadLevels.Length.ToString();
            textBuilder.AppendLine("<size=" + Mathf.Max(fontSize + 8, 24) + "><color=#FACC15><b>" +
                currentWorkloadLevel + " / " + maximumLevel + "</b></color></size>");
            textBuilder.AppendLine();

        }
        else
        {
            AppendStat("VSync", ToggleStatus(QualitySettings.vSyncCount > 0));
            AppendStat("FPS Limit", Application.targetFrameRate.ToString());
        }

        textBuilder.AppendLine(
            "<color=#8AB4F8><b>PERFORMANCE</b></color>"
        );

        AppendStat(
            "FPS",
            "<color=" + GetFPSColor() + ">" +
            fps.ToString("F1") +
            "</color>"
        );

        AppendStat("Average FPS", measuredFrames > 0
            ? (measuredFrames / totalMeasuredSeconds).ToString("F2") : "N/A");
        AppendStat("Max FPS", measuredFrames > 0
            ? (1000.0 / minFrameTime).ToString("F2") : "N/A");
        AppendStat("Min FPS", measuredFrames > 0
            ? (1000.0 / maxFrameTime).ToString("F2") : "N/A");

        AppendStat(
            "Frame Time",
            FormatTime(frameTime)
        );

        AppendStat(
            "Max Frame Time",
            FormatTime(measuredFrames > 0 ? maxFrameTime : -1)
        );

        textBuilder.AppendLine();

        AppendStat("Average Frame Time", FormatTime(measuredFrames > 0
            ? totalMeasuredSeconds * 1000.0 / measuredFrames : -1));
        AppendStat("Min Frame Time", FormatTime(measuredFrames > 0 ? minFrameTime : -1));
        AppendStat("Measurement Time", totalMeasuredSeconds.ToString("F1") + " s");
        textBuilder.AppendLine();

        textBuilder.AppendLine(
            "<color=#8AB4F8><b>CPU / GPU TIMING</b></color>"
        );

        AppendStat(
            "CPU Frame",
            FormatTime(cpuFrameTime)
        );

        AppendStat(
            "CPU Main Thread (Game)",
            FormatTime(cpuMainThreadTime)
        );

        AppendStat(
            "CPU Render Thread (Draw)",
            FormatTime(cpuRenderThreadTime)
        );

        AppendStat(
            "GPU Frame",
            FormatTime(gpuFrameTime)
        );

        textBuilder.AppendLine();

        textBuilder.AppendLine(
            "<color=#8AB4F8><b>RENDERING</b></color>"
        );

        AppendStat(
            "Draw Calls",
            FormatCount(drawCalls)
        );

        AppendStat(
            "Batches",
            FormatCount(batches)
        );

        AppendStat(
            "SetPass Calls",
            FormatCount(setPassCalls)
        );

        AppendStat(
            "Triangles",
            FormatCount(triangles)
        );

        AppendStat(
            "Vertices",
            FormatCount(vertices)
        );

        textBuilder.AppendLine();

        textBuilder.AppendLine(
            "<color=#8AB4F8><b>MEMORY / PHYSICS</b></color>"
        );

        AppendStat(
            "GC Alloc / Frame",
            FormatMemory(gcAllocated)
        );

        AppendStat(
            "GC Used Memory",
            FormatMemory(gcUsedMemory)
        );

        AppendStat(
            "Physics 2D Simulate",
            FormatTime(physics2DTime)
        );

        textBuilder.AppendLine();

        textBuilder.AppendLine(
            "<color=#8AB4F8><b>CONTROLS</b></color>"
        );

        if (finalGameplayMode)
        {
            textBuilder.AppendLine("F1: " + beforeLevel01);
            textBuilder.AppendLine("F2: " + beforeLevel02);
            textBuilder.AppendLine("F3: " + finalLevel01);
            textBuilder.AppendLine("F4: " + finalLevel02);
            textBuilder.AppendLine("F5: Reload Current Scene");
            textBuilder.AppendLine($"F6: Resolution {normalWidth} x {normalHeight}");
            textBuilder.AppendLine($"F7: Resolution {reducedWidth} x {reducedHeight}");
            textBuilder.AppendLine("F9: Performance HUD");
            textBuilder.AppendLine("F11: Reset Performance Statistics");
            textBuilder.AppendLine("Game HUD: Always ON");
        }
        else
        {
            textBuilder.AppendLine("F1: Scene A (" + sceneA + ")");
            textBuilder.AppendLine("F2: Scene B (" + sceneB + ")");
            textBuilder.AppendLine("F3: Scene C (" + sceneC + ")");
            textBuilder.AppendLine("F4: Scene D (" + sceneD + ")");
            textBuilder.AppendLine("F5: Reset Current Scene");
            textBuilder.AppendLine($"F6: Resolution {normalWidth} x {normalHeight}");
            textBuilder.AppendLine($"F7: Resolution {reducedWidth} x {reducedHeight}");
            textBuilder.AppendLine("F8: Reduce Workload [" +
                (targetObjects.Count == 0 && targetComponents.Count == 0
                    ? "N/A" : ToggleStatus(reducedWorkload)) + "]");
            textBuilder.AppendLine("F9: Benchmark HUD [" + ToggleStatus(showHUD) + "]");
            textBuilder.AppendLine("F10: Normal Scene (" + normalScene + ")");
            textBuilder.AppendLine("F11: Reset Performance Statistics");
            textBuilder.AppendLine("-: Decrease Workload Level");
            textBuilder.AppendLine("+: Increase Workload Level");
            textBuilder.AppendLine(".: Set Workload Level");
            if (SpiritSpawnBenchmarkActive) textBuilder.AppendLine("F: Spawn / Destroy configured spirits");

        }
        hudText = textBuilder.ToString();
    }

    private string ToggleStatus(bool enabled)
    {
        return enabled ? "<color=#86EFAC>ON</color>" : "<color=#F87171>OFF</color>";
    }

    private void InitializeHUD()
    {
        if (hudStyle == null)
        {
            hudStyle = new GUIStyle(GUI.skin.label);

            hudStyle.fontSize = fontSize;
            hudStyle.richText = true;
            hudStyle.wordWrap = false;

            hudStyle.normal.textColor =
                Color.white;

            hudStyle.alignment =
                TextAnchor.UpperLeft;
        }

        if (hudBackground == null)
        {
            hudBackground =
                new Texture2D(
                    1,
                    1,
                    TextureFormat.RGBA32,
                    false
                );

            hudBackground.SetPixel(
                0,
                0,
                new Color(0f, 0f, 0f, 0.85f)
            );

            hudBackground.Apply();
        }
    }

    private void OnGUI()
    {
        if (!showHUD)
        {
            DrawWorkloadInput();
            return;
        }

        InitializeHUD();
        DrawWorkloadLevelHUD();

        float scale = Mathf.Clamp(
            Screen.height / 1080f,
            0.5f,
            2f
        );

        Matrix4x4 previousMatrix = GUI.matrix;

        GUI.matrix = Matrix4x4.Scale(
            new Vector3(scale, scale, 1f)
        );

        GUIContent content =
            new GUIContent(hudText);

        float height =
            hudStyle.CalcHeight(
                content,
                hudWidth - 24f
            ) + 24f;

        float fit = Mathf.Min(scale,
            Screen.height / (height + Mathf.Max(0f, hudPosition.y) + 10f),
            Screen.width / (hudWidth + Mathf.Max(0f, hudPosition.x) + 10f));
        GUI.matrix = Matrix4x4.Scale(new Vector3(fit, fit, 1f));

        Rect backgroundRect = new Rect(
            hudPosition.x,
            hudPosition.y,
            hudWidth,
            height
        );

        GUI.DrawTexture(
            backgroundRect,
            hudBackground
        );

        GUI.Label(
            new Rect(
                hudPosition.x + 12f,
                hudPosition.y + 12f,
                hudWidth - 24f,
                height - 24f
            ),
            content,
            hudStyle
        );

        GUI.matrix = previousMatrix;
        DrawWorkloadInput();
    }

    private void DrawWorkloadLevelHUD()
    {
        if (finalGameplayMode || !showWorkloadLevelHUD) return;
        if (workloadLevelStyle == null)
        {
            workloadLevelStyle = new GUIStyle(GUI.skin.label);
            workloadLevelStyle.alignment = TextAnchor.MiddleCenter;
            workloadLevelStyle.fontStyle = FontStyle.Bold;
            workloadLevelStyle.normal.textColor = Color.white;
        }
        float scale = Mathf.Clamp(Screen.height / 1080f, 0.5f, 2f);
        workloadLevelStyle.fontSize = Mathf.RoundToInt(workloadLevelFontSize * scale);
        string maximum = (SpiritSpawnBenchmarkActive || useDynamicWorkload)
            ? (dynamicMaxLevel > 0 ? dynamicMaxLevel.ToString() : "Unlimited")
            : workloadLevels.Length.ToString();
        GUIContent label = new GUIContent("Workload Level: " + currentWorkloadLevel + " / " + maximum);
        Vector2 size = workloadLevelStyle.CalcSize(label);
        float width = size.x + 24f * scale;
        float height = size.y + 16f * scale;
        Rect rect = new Rect(Mathf.Max(0f, Screen.width - width - workloadLevelMargin.x * scale),
            Mathf.Max(0f, workloadLevelMargin.y * scale), width, height);
        GUI.DrawTexture(rect, hudBackground);
        GUI.Label(rect, label, workloadLevelStyle);
    }

    private void OnDestroy()
    {
        DisposeRecorder(ref drawCallsRecorder);
        DisposeRecorder(ref batchesRecorder);
        DisposeRecorder(ref setPassRecorder);
        DisposeRecorder(ref trianglesRecorder);
        DisposeRecorder(ref verticesRecorder);

        DisposeRecorder(ref gcAllocatedRecorder);
        DisposeRecorder(ref gcUsedMemoryRecorder);

        DisposeRecorder(ref physics2DRecorder);

        if (hudBackground != null)
            Destroy(hudBackground);
    }

    private void DisposeRecorder(
        ref ProfilerRecorder recorder)
    {
        if (recorder.Valid)
            recorder.Dispose();

        recorder = default;
    }
}