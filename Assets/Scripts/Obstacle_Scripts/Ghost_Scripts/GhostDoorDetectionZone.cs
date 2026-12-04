using UnityEngine;
using System.Collections.Generic;

public class GhostDoorDetectionZone : MonoBehaviour
{
    private CircleCollider2D zone;
    private readonly HashSet<Collider2D> targets = new HashSet<Collider2D>();
    private int mask;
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
        mask = layers.value;
        if (zone.includeLayers.value != mask) zone.includeLayers = layers;
        float scale = Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.y));
        float localRadius = Mathf.Max(0.0001f, radius / Mathf.Max(scale, 0.0001f));
        if (zone.radius != localRadius) zone.radius = localRadius;
    }
    private void OnTriggerEnter2D(Collider2D other) { targets.Add(other); }
    private void OnTriggerStay2D(Collider2D other) { targets.Add(other); }
    private void OnTriggerExit2D(Collider2D other) { targets.Remove(other); }
    private void OnDisable() { targets.Clear(); }
    public void CopyTargets(List<Collider2D> result)
    {
        targets.RemoveWhere(IsInvalid);
        result.Clear();
        foreach (var target in targets)
            if ((mask & (1 << target.gameObject.layer)) != 0) result.Add(target);
    }
    private static bool IsInvalid(Collider2D target) => target == null || !target.enabled || !target.gameObject.activeInHierarchy;
}
