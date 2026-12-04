using UnityEngine;
using System.Collections.Generic;
using UnityEngine.Tilemaps;
using Unity.Profiling;
using UnityEngine.Rendering.Universal;

public class SpiritSceneManager : MonoBehaviour
{
    [Header("Spirit Mode Settings")]
    [Range(0f, 1f)] public float minDarknessAmount = 0.2f;
    [Range(0f, 1f)] public float maxDarknessAmount = 1f;

    [Header("Glow Settings")]
    public Color glowColor = Color.cyan;
    [Range(0.5f, 10f)] public float glowIntensity = 2f;

    [Header("Camera Settings")]
    public Camera mainCamera;
    public Color humanBgColor = Color.white;
    public Color spiritBgColor = Color.black;

    [Header("References")]
    public Transform hostBody;
    public Transform spirit;
    public float maxDistance = 30f;

    [Header("Smooth Settings")]
    public float colorTransitionSpeed = 5f;

    [Header("Final Optimization")]
    [SerializeField] private bool optimizeVisualUpdates = true;
    [SerializeField] private bool prewarmGlowLights = true;
    [Header("Camera Visual Culling (Final)")]
    [SerializeField] private bool useCameraCulling = true;
    [SerializeField, Min(0f)] private float cameraPadding = 3f;
    [SerializeField, Min(1f)] private float chunkSize = 10f;
    [SerializeField] private int totalDarkRenderers;
    [SerializeField] private int updatedDarkRenderers;
    private readonly Dictionary<Vector2Int, List<SpriteRenderer>> darkChunks = new Dictionary<Vector2Int, List<SpriteRenderer>>();
    private readonly List<SpriteRenderer> dynamicDarkSprites = new List<SpriteRenderer>();
    private HashSet<SpriteRenderer> previousVisible = new HashSet<SpriteRenderer>();
    private HashSet<SpriteRenderer> currentVisible = new HashSet<SpriteRenderer>();
    private readonly HashSet<TilemapRenderer> previousTiles = new HashSet<TilemapRenderer>();
    private bool firstCullFrame = true;
    private bool firstTileFrame = true;
    private float indexedChunkSize = 10f;
    private static readonly ProfilerMarker CullMarker = new ProfilerMarker("SoulLink.Spirit.CameraCulling");
    private readonly List<SpriteRenderer> darkSprites = new List<SpriteRenderer>();
    private readonly List<SpriteRenderer> restoreSprites = new List<SpriteRenderer>();
    private readonly List<SpriteRenderer> glowSprites = new List<SpriteRenderer>();
    private readonly Dictionary<TilemapRenderer, Material> tileMaterials = new Dictionary<TilemapRenderer, Material>();
    private static readonly ProfilerMarker VisualMarker = new ProfilerMarker("SoulLink.Spirit.VisualUpdate");
    private SpriteRenderer[] allSprites;
    private Dictionary<SpriteRenderer, Color> originalColors = new Dictionary<SpriteRenderer, Color>();
    private bool isSpirit = false;

    private TilemapRenderer[] allTilemaps;
    private Dictionary<TilemapRenderer, Color> originalTilemapColors = new Dictionary<TilemapRenderer, Color>();

    private Light2D[] allLights;

    void Awake()
    {
        string family = GameplaySceneRoute.Family(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
        if (family == "Before_" || family == "Final_")
        {
            optimizeVisualUpdates = family == "Final_";
            prewarmGlowLights = optimizeVisualUpdates;
        }
        RefreshSceneObjects();
    }

    void Start()
    {
        if (mainCamera != null)
            mainCamera.backgroundColor = humanBgColor;
    }

    void Update()
    {
        if (isSpirit && spirit != null && hostBody != null)
            using (VisualMarker.Auto())
            {
                float distance = Vector3.Distance(spirit.position, hostBody.position);
                float t = Mathf.Clamp01(distance / maxDistance);

                float currentMinDarkness = Mathf.Lerp(minDarknessAmount, maxDarknessAmount, t);

                float darkness = Mathf.Lerp(currentMinDarkness, maxDarknessAmount, t);

                if (mainCamera != null)
                {
                    Color targetBg = Color.Lerp(humanBgColor, spiritBgColor, darkness);
                    mainCamera.backgroundColor = Color.Lerp(mainCamera.backgroundColor, targetBg, colorTransitionSpeed * Time.deltaTime);
                }

                if (optimizeVisualUpdates)
                {
                    float gray = (1f - darkness) * 0.5f;
                    float step = colorTransitionSpeed * Time.deltaTime;
                    Bounds cameraBounds = default(Bounds);
                    bool cull = useCameraCulling && TryGetCameraBounds(out cameraBounds);
                    if (cull)
                    {
                        using (CullMarker.Auto()) UpdateVisibleDarkSprites(cameraBounds, gray, step);
                    }
                    else
                    {
                        updatedDarkRenderers = 0;
                        previousVisible.Clear();
                        firstCullFrame = true;
                        foreach (var sr in darkSprites)
                        {
                            if (sr == null) continue;
                            ApplyDarkColor(sr, gray, step);
                            updatedDarkRenderers++;
                        }
                    }
                    foreach (var sr in restoreSprites)
                    {
                        if (sr == null) continue;
                        Color old = sr.color;
                        Color original = originalColors[sr];
                        Vector3 next = Vector3.MoveTowards(new Vector3(old.r, old.g, old.b), new Vector3(original.r, original.g, original.b), step);
                        Color result = new Color(next.x, next.y, next.z, old.a);
                        if (!old.Equals(result)) sr.color = result;
                    }
                    foreach (var pair in tileMaterials)
                    {
                        if (pair.Key == null || pair.Value == null) continue;
                        if (cull && !IntersectsXY(pair.Key.bounds, cameraBounds))
                        {
                            previousTiles.Remove(pair.Key);
                            continue;
                        }
                        bool entering = cull && previousTiles.Add(pair.Key) && !firstTileFrame;
                        Color old = pair.Value.color;
                        Color next = Color.Lerp(old, new Color(gray, gray, gray, old.a), entering ? 1f : step);
                        if (!old.Equals(next)) pair.Value.color = next;
                    }
                    firstTileFrame = !cull;
                    if (!cull) previousTiles.Clear();
                    return;
                }

                foreach (var sr in allSprites)
                {
                    if (sr == null) continue;

                    int layer = sr.gameObject.layer;

                    if (layer == LayerMask.NameToLayer("Box") || layer == LayerMask.NameToLayer("Lever"))
                    {
                        continue;
                    }
                    else if (layer == LayerMask.NameToLayer("BG"))
                    {
                        continue;
                    }
                    else if (layer == LayerMask.NameToLayer("Shard") || layer == LayerMask.NameToLayer("GhostDoor"))
                    {
                        Color original = originalColors.ContainsKey(sr) ? originalColors[sr] : Color.white;
                        Vector3 currentVec = new Vector3(sr.color.r, sr.color.g, sr.color.b);
                        Vector3 targetVec = new Vector3(original.r, original.g, original.b);
                        Vector3 newVec = Vector3.MoveTowards(currentVec, targetVec, colorTransitionSpeed * Time.deltaTime);
                        sr.color = new Color(newVec.x, newVec.y, newVec.z, sr.color.a);
                    }
                    else
                    {
                        Color original = originalColors.ContainsKey(sr) ? originalColors[sr] : sr.color;
                        float gray = (1f - darkness) * 0.5f;
                        Color target = new Color(gray, gray, gray, original.a);
                        sr.color = Color.Lerp(sr.color, target, colorTransitionSpeed * Time.deltaTime);
                    }
                }

                foreach (var tm in allTilemaps)
                {
                    if (tm == null) continue;

                    float gray = (1f - darkness) * 0.5f;
                    Color target = new Color(gray, gray, gray, tm.material.color.a);
                    tm.material.color = Color.Lerp(tm.material.color, target, colorTransitionSpeed * Time.deltaTime);
                }
            }
    }

    private void BuildDarkChunks()
    {
        indexedChunkSize = Mathf.Max(1f, chunkSize);
        totalDarkRenderers = darkSprites.Count;
        foreach (var sr in darkSprites)
        {
            if (sr == null) continue;
            Bounds b = sr.bounds;
            Vector2Int lo = Cell(b.min), hi = Cell(b.max);
            if (!sr.gameObject.isStatic || (long)(hi.x - lo.x + 1) * (hi.y - lo.y + 1) > 64)
            {
                dynamicDarkSprites.Add(sr);
                continue;
            }
            for (int x = lo.x; x <= hi.x; x++)
                for (int y = lo.y; y <= hi.y; y++)
                {
                    var key = new Vector2Int(x, y);
                    if (!darkChunks.TryGetValue(key, out var list))
                        darkChunks.Add(key, list = new List<SpriteRenderer>());
                    list.Add(sr);
                }
        }
    }

    private Vector2Int Cell(Vector3 p) => new Vector2Int(Mathf.FloorToInt(p.x / indexedChunkSize), Mathf.FloorToInt(p.y / indexedChunkSize));

    private bool TryGetCameraBounds(out Bounds bounds)
    {
        bounds = default(Bounds);
        if (mainCamera == null || !mainCamera.orthographic ||
            Mathf.Abs(Vector3.Dot(mainCamera.transform.forward, Vector3.forward)) < 0.9999f) return false;
        float h = mainCamera.orthographicSize;
        float w = h * mainCamera.aspect;
        Vector3 r = mainCamera.transform.right, u = mainCamera.transform.up;
        float pad = Mathf.Max(0f, cameraPadding);
        bounds = new Bounds(mainCamera.transform.position, new Vector3(
            2f * (Mathf.Abs(r.x) * w + Mathf.Abs(u.x) * h + pad),
            2f * (Mathf.Abs(r.y) * w + Mathf.Abs(u.y) * h + pad), 1f));
        return true;
    }

    private static bool IntersectsXY(Bounds a, Bounds b) =>
        a.min.x <= b.max.x && a.max.x >= b.min.x && a.min.y <= b.max.y && a.max.y >= b.min.y;

    private void ApplyDarkColor(SpriteRenderer sr, float gray, float step)
    {
        Color old = sr.color;
        Color target = new Color(gray, gray, gray, originalColors[sr].a);
        Color next = Color.Lerp(old, target, step);
        if (!old.Equals(next)) sr.color = next;
    }

    private void VisitDarkSprite(SpriteRenderer sr, Bounds view, float gray, float step)
    {
        if (sr == null || !IntersectsXY(sr.bounds, view) || !currentVisible.Add(sr)) return;
        ApplyDarkColor(sr, gray, !firstCullFrame && !previousVisible.Contains(sr) ? 1f : step);
        updatedDarkRenderers++;
    }

    private void UpdateVisibleDarkSprites(Bounds view, float gray, float step)
    {
        currentVisible.Clear();
        updatedDarkRenderers = 0;
        Vector2Int lo = Cell(view.min), hi = Cell(view.max);
        if ((long)(hi.x - lo.x + 1) * (hi.y - lo.y + 1) > 4096)
        {
            foreach (var sr in darkSprites) VisitDarkSprite(sr, view, gray, step);
        }
        else
        {
            for (int x = lo.x; x <= hi.x; x++)
                for (int y = lo.y; y <= hi.y; y++)
                    if (darkChunks.TryGetValue(new Vector2Int(x, y), out var list))
                        foreach (var sr in list) VisitDarkSprite(sr, view, gray, step);
            foreach (var sr in dynamicDarkSprites) VisitDarkSprite(sr, view, gray, step);
        }
        var swap = previousVisible; previousVisible = currentVisible; currentVisible = swap;
        firstCullFrame = false;
    }

    public void SetSpiritMode(bool active)
    {
        isSpirit = active;
        previousVisible.Clear(); currentVisible.Clear(); previousTiles.Clear();
        firstCullFrame = firstTileFrame = true;
        updatedDarkRenderers = 0;

        if (active)
        {
            if (allLights != null)
            {
                foreach (var light in allLights)
                {
                    if (light == null) continue;
                    if (light.gameObject.layer == LayerMask.NameToLayer("Light"))
                        light.enabled = false;
                }
            }

            if (mainCamera != null)
                mainCamera.backgroundColor = spiritBgColor;

            EnableGlowForBoxesAndLevers();
        }
        else
        {
            DisableGlowForBoxesAndLevers();

            if (allLights != null)
            {
                foreach (var light in allLights)
                {
                    if (light == null) continue;
                    if (light.gameObject.layer == LayerMask.NameToLayer("Light"))
                        light.enabled = true;
                }
            }

            if (allSprites != null)
            {
                foreach (var sr in allSprites)
                {
                    if (sr == null) continue;
                    if (originalColors.ContainsKey(sr))
                        sr.color = originalColors[sr];
                }
            }

            if (allTilemaps != null)
            {
                foreach (var tm in allTilemaps)
                {
                    if (tm == null) continue;
                    if (originalTilemapColors.ContainsKey(tm))
                        tm.material.color = originalTilemapColors[tm];
                }
            }

            if (mainCamera != null)
                mainCamera.backgroundColor = humanBgColor;
        }
    }

    private void EnableGlowForBoxesAndLevers()
    {
        foreach (var sr in optimizeVisualUpdates ? (IEnumerable<SpriteRenderer>)glowSprites : allSprites)
        {
            if (sr == null) continue;

            int layer = sr.gameObject.layer;
            if (layer == LayerMask.NameToLayer("Box") || layer == LayerMask.NameToLayer("Lever"))
            {
                Light2D light = sr.GetComponent<Light2D>();
                if (light == null)
                    light = sr.gameObject.AddComponent<Light2D>();

                light.lightType = Light2D.LightType.Point;
                light.color = glowColor;
                light.intensity = glowIntensity;
                light.pointLightOuterRadius = 5f;
                light.enabled = true;

                sr.color = glowColor;
            }
        }
    }

    private void DisableGlowForBoxesAndLevers()
    {
        foreach (var sr in optimizeVisualUpdates ? (IEnumerable<SpriteRenderer>)glowSprites : allSprites)
        {
            if (sr == null) continue;

            int layer = sr.gameObject.layer;
            if (layer == LayerMask.NameToLayer("Box") || layer == LayerMask.NameToLayer("Lever"))
            {
                Light2D light = sr.GetComponent<Light2D>();
                if (light != null)
                    light.enabled = false;

                if (originalColors.ContainsKey(sr))
                    sr.color = originalColors[sr];
            }
        }
    }

    public void RefreshSceneObjects()
    {
        allSprites = GameObject.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None);
        if (!isSpirit) originalColors.Clear();
        foreach (var sr in allSprites)
            if (sr != null && !originalColors.ContainsKey(sr))
                originalColors[sr] = sr.color;

        allTilemaps = GameObject.FindObjectsByType<TilemapRenderer>(FindObjectsSortMode.None);
        if (!isSpirit) originalTilemapColors.Clear();
        foreach (var tm in allTilemaps)
            if (tm != null && !originalTilemapColors.ContainsKey(tm))
                originalTilemapColors[tm] = tm.material.color;

        darkSprites.Clear(); restoreSprites.Clear(); glowSprites.Clear(); tileMaterials.Clear();
        darkChunks.Clear(); dynamicDarkSprites.Clear();
        previousVisible.Clear(); currentVisible.Clear(); previousTiles.Clear();
        firstCullFrame = firstTileFrame = true;
        totalDarkRenderers = updatedDarkRenderers = 0;
        if (!optimizeVisualUpdates)
        {
            allLights = GameObject.FindObjectsByType<Light2D>(FindObjectsSortMode.None);
            return;
        }
        int box = LayerMask.NameToLayer("Box"), lever = LayerMask.NameToLayer("Lever"), bg = LayerMask.NameToLayer("BG");
        int shard = LayerMask.NameToLayer("Shard"), door = LayerMask.NameToLayer("GhostDoor");
        foreach (var sr in allSprites)
        {
            if (sr == null) continue;
            int layer = sr.gameObject.layer;
            if (layer == box || layer == lever)
            {
                glowSprites.Add(sr);
                if (optimizeVisualUpdates && prewarmGlowLights && !isSpirit && sr.GetComponent<Light2D>() == null)
                {
                    var light = sr.gameObject.AddComponent<Light2D>();
                    light.enabled = false;
                }
            }
            else if (layer == shard || layer == door) restoreSprites.Add(sr);
            else if (layer != bg) darkSprites.Add(sr);
        }
        BuildDarkChunks();
        foreach (var tm in allTilemaps) if (tm != null) tileMaterials[tm] = tm.material;
        allLights = GameObject.FindObjectsByType<Light2D>(FindObjectsSortMode.None);
    }
}