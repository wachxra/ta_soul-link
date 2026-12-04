using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections.Generic;
using Unity.Profiling;

[RequireComponent(typeof(SpriteRenderer))]
public class GhostDoor : MonoBehaviour
{
    [Header("Door Settings")]
    public Sprite eyesOpenSprite;
    public Sprite eyesClosedSprite;

    [Header("Door Actual State (Damage applies if open)")]
    public bool isDoorActuallyOpen = true;

    [Header("Visuals")]
    public bool playerSeesOpen = true;
    public bool spiritSeesOpen = true;

    [Header("Scene Settings")]
    public string gameOverSceneName = "GameOver_Scene";

    [Header("Detection Settings")]
    public LayerMask obstacleLayer;
    public LayerMask detectLayer;
    public float detectRange = 3f;

    [Header("Final Optimization")]
    public bool useTriggerDetection = true;
    private GhostDoorDetectionZone detectionZone;
    private readonly List<Collider2D> candidates = new List<Collider2D>();
    private static readonly ProfilerMarker DetectionMarker = new ProfilerMarker("SoulLink.GhostDoor.Detection");
    private SpriteRenderer sr;
    private HashSet<PlayerHealth> damagedThisFrame = new HashSet<PlayerHealth>();

    private void Awake()
    {
        string family = GameplaySceneRoute.Family(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
        if (family == "Before_" || family == "Final_")
        {
            useTriggerDetection = family == "Final_";
        }
        sr = GetComponent<SpriteRenderer>();
        UpdateDoorVisualForViewer(false);
    }

    private void Update()
    {
        damagedThisFrame.Clear();
        using (DetectionMarker.Auto())
        {
            if (useTriggerDetection)
            {
                if (detectionZone == null) CreateDetectionZone();
                detectionZone.Configure(detectRange, detectLayer);
                if (!isDoorActuallyOpen) return;
                detectionZone.CopyTargets(candidates);
                HandlePlayerDetection(candidates);
            }
            else if (isDoorActuallyOpen)
                HandlePlayerDetection(Physics2D.OverlapCircleAll(transform.position, detectRange, detectLayer));
        }
    }

    private void CreateDetectionZone()
    {
        var zone = new GameObject("Ghost Detection Zone");
        zone.layer = gameObject.layer;
        zone.transform.SetParent(transform, false);
        detectionZone = zone.AddComponent<GhostDoorDetectionZone>();
        detectionZone.Configure(detectRange, detectLayer);
    }

    private void HandlePlayerDetection(IList<Collider2D> hits)
    {
        for (int i = 0; i < hits.Count; i++)
        {
            var hit = hits[i];
            if (hit == null || !hit.enabled || !hit.gameObject.activeInHierarchy) continue;
            if (useTriggerDetection && ((detectLayer.value & (1 << hit.gameObject.layer)) == 0 ||
                ((Vector2)hit.ClosestPoint(transform.position) - (Vector2)transform.position).sqrMagnitude > detectRange * detectRange)) continue;
            PlayerHealth health = hit.GetComponent<PlayerHealth>();

            if (health == null)
            {
                SpiritController spirit = hit.GetComponent<SpiritController>();
                if (spirit != null && spirit.hostBody != null)
                    health = spirit.hostBody.GetComponent<PlayerHealth>();
            }

            if (health != null && !damagedThisFrame.Contains(health))
            {
                Vector2 dir = (hit.transform.position - transform.position).normalized;
                float distance = Vector2.Distance(transform.position, hit.transform.position);
                RaycastHit2D rayHit = Physics2D.Raycast(transform.position, dir, distance, obstacleLayer);
                if (rayHit.collider != null) continue;

                ResetAllBoxes();

                string damageSource = "Player";
                SpiritController spiritCtrl = hit.GetComponent<SpiritController>();
                if (spiritCtrl != null && spiritCtrl.hostBody != null)
                    damageSource = "Spirit";

                health.TakeDamage(1, damageSource);

                damagedThisFrame.Add(health);

                if (health.currentLife > 0)
                {
                    PlayerHealth directPlayer = hit.GetComponent<PlayerHealth>();

                    if (directPlayer != null)
                    {
                        hit.transform.position = health.startPosition;
                    }
                    else
                    {
                        SpiritController spirit = hit.GetComponent<SpiritController>();
                        if (spirit != null && spirit.hostBody != null)
                        {
                            spirit.hostBody.position = health.startPosition;

                            PlayerFormSwitcher switcher = spirit.hostBody.GetComponent<PlayerFormSwitcher>();
                            if (switcher != null)
                            {
                                switcher.SendMessage("ReturnToBody", SendMessageOptions.DontRequireReceiver);
                            }

                            Destroy(spirit.gameObject);
                        }
                    }
                }

                if (health.currentLife <= 0)
                {
                    if (AudioManager.Instance != null)
                    {
                        AudioManager.Instance.StopLoopSFX("spiritHaunting");
                        AudioManager.Instance.StopLoopSFX("walking");
                        AudioManager.Instance?.StopLoopSFX("boxMoving");
                    }

                    SceneManager.LoadScene(gameOverSceneName);
                    return;
                }
            }
        }
    }

    public void UpdateDoorVisualForViewer(bool isSpirit)
    {
        if (sr == null) return;

        if (isSpirit)
            sr.sprite = spiritSeesOpen ? eyesOpenSprite : eyesClosedSprite;
        else
            sr.sprite = playerSeesOpen ? eyesOpenSprite : eyesClosedSprite;
    }

    private void ResetAllBoxes()
    {
        if (useTriggerDetection) BoxReset.ResetRegisteredBoxes();
        else
        {
            BoxReset[] boxes = GameObject.FindObjectsByType<BoxReset>(FindObjectsSortMode.None);
            foreach (var box in boxes) box.ResetPosition();
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, detectRange);
    }

    public bool IsActuallyOpen()
    {
        return isDoorActuallyOpen;
    }
}