using UnityEngine;

namespace TuberPrototype
{
    /// <summary>
    /// Componente de cada esfera de premio dentro da maquina Craniac.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D))]
    public class CraniacPrizeBall : MonoBehaviour
    {
        [SerializeField] private CraniacBallType ballType = CraniacBallType.ViewsBubble;
        [SerializeField] private double rewardAmount = 250;

        private Rigidbody2D rb;
        private CircleCollider2D col;
        private bool isGrabbed;

        public CraniacBallType BallType => ballType;
        public double RewardAmount => rewardAmount;
        public bool IsGrabbed => isGrabbed;

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            col = GetComponent<CircleCollider2D>();
        }

        public void Configure(CraniacBallType type, double amount, Color tint)
        {
            ballType = type;
            rewardAmount = amount;

            SpriteRenderer sr = GetComponentInChildren<SpriteRenderer>();
            if (sr != null)
            {
                sr.color = tint;
            }
        }

        public void AttachToClaw(Transform clawAnchor)
        {
            isGrabbed = true;
            if (rb != null)
            {
#if UNITY_6000_0_OR_NEWER
                rb.linearVelocity = Vector2.zero;
#else
                rb.velocity = Vector2.zero;
#endif
                rb.angularVelocity = 0f;
                rb.bodyType = RigidbodyType2D.Kinematic;
            }

            if (col != null)
            {
                col.enabled = false;
            }

            transform.SetParent(clawAnchor, true);
        }

        public void ReleaseFromClaw(Vector2 releaseImpulse)
        {
            isGrabbed = false;
            transform.SetParent(null, true);

            if (col != null)
            {
                col.enabled = true;
            }

            if (rb != null)
            {
                rb.bodyType = RigidbodyType2D.Dynamic;
                rb.AddForce(releaseImpulse, ForceMode2D.Impulse);
            }
        }
    }
}
