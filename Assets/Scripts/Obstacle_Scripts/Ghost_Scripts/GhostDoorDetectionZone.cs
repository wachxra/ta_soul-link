using UnityEngine;
using System.Collections.Generic;
using Unity.Profiling;

public class GhostDoorDetectionZone : MonoBehaviour
{
    private CircleCollider2D zone;
    private readonly Dictionary<Collider2D, Target> targets = new Dictionary<Collider2D, Target>();
    private readonly List<Collider2D> invalid = new List<Collider2D>();
    private static readonly ProfilerMarker TriggerMarker = new ProfilerMarker("SoulLink.GhostDoor.TriggerEvents");
    private int mask;
    private float lastRadius = -1f;
    private Vector3 lastScale;
    public int TargetVersion { get; private set; }
    public bool HasTargets => targets.Count != 0;

    private sealed class Target
    {
        public PlayerHealth player;
        public SpiritController spirit;
        public Transform host;
        public PlayerHealth hostHealth;
        public PlayerFormSwitcher switcher;
    }

    private void Awake()
    {
        zone = gameObject.AddComponent<CircleCollider2D>();
        zone.isTrigger = true;
        var body = gameObject.AddComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Kinematic;
        body.useFullKinematicContacts = true;
    }

    public void Configure(float radius, LayerMask layers)
    {
        Vector3 scale = transform.lossyScale;
        if (lastRadius == radius && mask == layers.value && lastScale == scale) return;
        lastRadius = radius;
        lastScale = scale;
        mask = layers.value;
        if (zone.includeLayers.value != mask) zone.includeLayers = layers;
        float maxScale = Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y));
        float localRadius = Mathf.Max(0.0001f, radius / Mathf.Max(maxScale, 0.0001f));
        if (zone.radius != localRadius) zone.radius = localRadius;
        TargetVersion++;
    }

    private bool IsEligible(Collider2D other) => other != null && other.enabled && other.gameObject.activeInHierarchy && (mask & (1 << other.gameObject.layer)) != 0;
    private void Register(Collider2D other)
    {
        using (TriggerMarker.Auto())
        {
            if (!IsEligible(other) || targets.ContainsKey(other)) return;
            var player = other.GetComponent<PlayerHealth>();
            var spirit = other.GetComponent<SpiritController>();
            if (player == null && spirit == null) return;
            targets.Add(other, new Target { player = player, spirit = spirit });
            TargetVersion++;
        }
    }
    private void OnTriggerEnter2D(Collider2D other) => Register(other);
    private void OnTriggerStay2D(Collider2D other) => Register(other);
    private void OnTriggerExit2D(Collider2D other)
    {
        using (TriggerMarker.Auto()) if (targets.Remove(other)) TargetVersion++;
    }
    private void OnDisable() { targets.Clear(); TargetVersion++; }

    public void CopyTargets(List<Collider2D> result)
    {
        result.Clear();
        invalid.Clear();
        foreach (var pair in targets)
        {
            if (IsEligible(pair.Key)) result.Add(pair.Key);
            else invalid.Add(pair.Key);
        }
        foreach (var target in invalid) if (targets.Remove(target)) TargetVersion++;
        invalid.Clear();
    }
    public PlayerHealth GetPlayer(Collider2D hit) => targets.TryGetValue(hit, out var target) ? target.player : null;
    public SpiritController GetSpirit(Collider2D hit) => targets.TryGetValue(hit, out var target) ? target.spirit : null;
    private Target RefreshHost(Collider2D hit, Transform host)
    {
        if (!targets.TryGetValue(hit, out var target)) return null;
        if (target.host != host)
        {
            target.host = host;
            target.hostHealth = host != null ? host.GetComponent<PlayerHealth>() : null;
            target.switcher = host != null ? host.GetComponent<PlayerFormSwitcher>() : null;
        }
        return target;
    }
    public PlayerHealth GetHostHealth(Collider2D hit, Transform host) => RefreshHost(hit, host)?.hostHealth;
    public PlayerFormSwitcher GetSwitcher(Collider2D hit, Transform host) => RefreshHost(hit, host)?.switcher;
}
