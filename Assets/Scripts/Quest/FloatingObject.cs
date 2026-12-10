using UnityEngine;

/// <summary>Bobs and rocks gently on the water surface, like a washed-out crate.</summary>
public class FloatingObject : MonoBehaviour
{
    [SerializeField, Min(0f)] private float bobHeight = 0.12f;
    [SerializeField, Min(0f)] private float bobSpeed = 1.1f;
    [SerializeField, Min(0f)] private float rockAngle = 4f;

    private Vector3 restPosition;
    private Quaternion restRotation;
    private float phase;

    private void Start()
    {
        restPosition = transform.position;
        restRotation = transform.rotation;
        phase = Random.value * 10f;
    }

    private void Update()
    {
        float t = Time.time * bobSpeed + phase;
        transform.position = restPosition + Vector3.up * (Mathf.Sin(t) * bobHeight);
        transform.rotation = restRotation * Quaternion.Euler(
            Mathf.Sin(t * 0.8f) * rockAngle, 0f, Mathf.Cos(t * 0.6f) * rockAngle);
    }
}
