using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public class IsometricYSort : MonoBehaviour
{
    [SerializeField] private int offset = 0;
    private SpriteRenderer sr;

    private void Awake() => sr = GetComponent<SpriteRenderer>();

    private void LateUpdate()
    {
        sr.sortingOrder = Mathf.RoundToInt(-transform.position.y * 100f) + offset;
    }
}