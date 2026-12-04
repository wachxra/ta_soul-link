using UnityEngine;
using System.Collections.Generic;

public class BoxReset : MonoBehaviour
{
    private Vector3 startPosition;
    private static readonly HashSet<BoxReset> activeBoxes = new HashSet<BoxReset>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ClearRegistry() => activeBoxes.Clear();
    private void OnEnable()
    {
        if (GameplaySceneRoute.Family(gameObject.scene.name) != "Before_") activeBoxes.Add(this);
    }
    private void OnDisable() => activeBoxes.Remove(this);
    public static void ResetRegisteredBoxes()
    {
        foreach (var box in activeBoxes)
            if (box != null && box.isActiveAndEnabled) box.ResetPosition();
    }

    private void Start()
    {
        startPosition = transform.position;
    }

    public void ResetPosition()
    {
        transform.position = startPosition;

        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
        }
    }
}