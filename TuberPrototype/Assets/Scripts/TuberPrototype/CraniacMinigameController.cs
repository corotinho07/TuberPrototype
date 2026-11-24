using System;
using System.Collections.Generic;
using UnityEngine;

namespace TuberPrototype
{
    /// <summary>
    /// Maquina de estados do minigame Craniac: cobranca da partida, spawner de esferas,
    /// controle da garra fisica (Aiming -> Dropping -> Grabbing -> Retracting -> ResolvingReward)
    /// e entrega de premios ao TuberProgressionSystem.
    /// </summary>
    public class CraniacMinigameController : MonoBehaviour
    {
        [Header("Referencias")]
        [SerializeField] private TuberProgressionSystem progressionSystem;
        [SerializeField] private Transform clawTransform;
        [SerializeField] private Transform clawTip;
        [SerializeField] private CraniacPrizeBall prizeBallPrefab;
        [SerializeField] private Transform ballsContainer;

        [Header("Economia da Partida")]
        [SerializeField] private double entryCostViews = 300;
        [SerializeField] private int ballsPerSession = 10;

        [Header("Limites e Velocidade da Garra")]
        [SerializeField] private float minX = -3.5f;
        [SerializeField] private float maxX = 3.5f;
        [SerializeField] private float clawHomeY = 3.0f;
        [SerializeField] private float dropBottomY = -2.2f;
        [SerializeField] private float horizontalSpeed = 3.2f;
        [SerializeField] private float dropSpeed = 5.5f;
        [SerializeField] private float retractSpeed = 3.0f;

        [Header("Captura e Fisica")]
        [SerializeField] private float grabRadius = 0.75f;
        [SerializeField] private float grabPauseDuration = 0.35f;
        [SerializeField] private LayerMask prizeBallLayer = ~0;
        [SerializeField, Range(0f, 0.8f)] private float slipChancePerSecond = 0.12f;

        [Header("Area de Spawn das Esferas")]
        [SerializeField] private Vector2 spawnAreaCenter = new Vector2(0f, -1.0f);
        [SerializeField] private Vector2 spawnAreaSize = new Vector2(6.0f, 1.8f);

        private readonly List<CraniacPrizeBall> activeBalls = new List<CraniacPrizeBall>();
        private readonly List<CraniacPrizeBall> capturedBalls = new List<CraniacPrizeBall>();

        private CraniacState currentState = CraniacState.Idle;
        private int horizontalDirection = 1;
        private float stateTimer;

        public event Action<CraniacState> OnStateChanged;
        public event Action<List<CraniacPrizeBall>> OnCraniacRoundCompleted;
        public event Action<string> OnCraniacAlert;

        public CraniacState CurrentState => currentState;

        private void Awake()
        {
            if (progressionSystem == null) progressionSystem = FindSceneObject<TuberProgressionSystem>();
            if (clawTransform == null) clawTransform = transform;
            if (clawTip == null) clawTip = clawTransform;
            if (ballsContainer == null) ballsContainer = transform;
        }

        private void Update()
        {
            switch (currentState)
            {
                case CraniacState.Aiming:
                    TickAiming();
                    break;
                case CraniacState.Dropping:
                    TickDropping();
                    break;
                case CraniacState.Grabbing:
                    TickGrabbing();
                    break;
                case CraniacState.Retracting:
                    TickRetracting();
                    break;
            }
        }

        #region Comandos Publicos (UI / Input)

        public bool StartSession()
        {
            if (currentState != CraniacState.Idle)
            {
                OnCraniacAlert?.Invoke("Ja existe uma partida de Craniac em andamento.");
                return false;
            }

            if (progressionSystem != null && !progressionSystem.TrySpendCurrency(CurrencyType.Views, entryCostViews))
            {
                OnCraniacAlert?.Invoke($"Views insuficientes ({entryCostViews:0} necessarias para jogar Craniac).");
                return false;
            }

            ResetClawPosition();
            SpawnPrizeBalls();
            SetState(CraniacState.Aiming);
            return true;
        }

        public void TriggerDrop()
        {
            if (currentState != CraniacState.Aiming) return;
            SetState(CraniacState.Dropping);
        }

        #endregion

        #region Maquina de Estados

        private void TickAiming()
        {
            Vector3 pos = clawTransform.position;
            pos.x += horizontalDirection * horizontalSpeed * Time.deltaTime;

            if (pos.x >= maxX)
            {
                pos.x = maxX;
                horizontalDirection = -1;
            }
            else if (pos.x <= minX)
            {
                pos.x = minX;
                horizontalDirection = 1;
            }

            clawTransform.position = pos;

            if (Input.GetKeyDown(KeyCode.Space))
            {
                TriggerDrop();
            }
        }

        private void TickDropping()
        {
            Vector3 pos = clawTransform.position;
            pos.y -= dropSpeed * Time.deltaTime;
            clawTransform.position = pos;

            bool touchedBall = Physics2D.OverlapCircle(clawTip.position, grabRadius * 0.55f, prizeBallLayer) != null;

            if (pos.y <= dropBottomY || touchedBall)
            {
                stateTimer = grabPauseDuration;
                SetState(CraniacState.Grabbing);
            }
        }

        private void TickGrabbing()
        {
            stateTimer -= Time.deltaTime;
            if (stateTimer > 0f) return;

            capturedBalls.Clear();
            Collider2D[] hits = Physics2D.OverlapCircleAll(clawTip.position, grabRadius, prizeBallLayer);

            for (int i = 0; i < hits.Length; i++)
            {
                CraniacPrizeBall ball = hits[i].GetComponent<CraniacPrizeBall>();
                if (ball != null && !ball.IsGrabbed)
                {
                    ball.AttachToClaw(clawTip);
                    capturedBalls.Add(ball);
                }
            }

            SetState(CraniacState.Retracting);
        }

        private void TickRetracting()
        {
            Vector3 pos = clawTransform.position;
            pos.y += retractSpeed * Time.deltaTime;
            clawTransform.position = pos;

            for (int i = capturedBalls.Count - 1; i >= 0; i--)
            {
                if (UnityEngine.Random.value < slipChancePerSecond * Time.deltaTime)
                {
                    CraniacPrizeBall slipped = capturedBalls[i];
                    capturedBalls.RemoveAt(i);
                    slipped.ReleaseFromClaw(new Vector2(UnityEngine.Random.Range(-1f, 1f), -0.5f));
                }
            }

            if (pos.y >= clawHomeY)
            {
                pos.y = clawHomeY;
                clawTransform.position = pos;
                ResolveCapturedRewards();
            }
        }

        private void ResolveCapturedRewards()
        {
            SetState(CraniacState.ResolvingReward);

            if (capturedBalls.Count == 0)
            {
                OnCraniacAlert?.Invoke("Quase! Nenhuma esfera capturada desta vez.");
            }
            else
            {
                for (int i = 0; i < capturedBalls.Count; i++)
                {
                    GrantBallReward(capturedBalls[i]);
                }
            }

            OnCraniacRoundCompleted?.Invoke(new List<CraniacPrizeBall>(capturedBalls));

            for (int i = 0; i < capturedBalls.Count; i++)
            {
                if (capturedBalls[i] != null)
                {
                    activeBalls.Remove(capturedBalls[i]);
                    Destroy(capturedBalls[i].gameObject);
                }
            }

            capturedBalls.Clear();
            SetState(CraniacState.Idle);
        }

        private void GrantBallReward(CraniacPrizeBall ball)
        {
            if (progressionSystem == null || ball == null) return;

            switch (ball.BallType)
            {
                case CraniacBallType.ViewsBubble:
                    progressionSystem.AddCurrency(CurrencyType.Views, ball.RewardAmount);
                    OnCraniacAlert?.Invoke($"Craniac: +{ball.RewardAmount:0} Views!");
                    break;

                case CraniacBallType.BuxBubble:
                    progressionSystem.AddCurrency(CurrencyType.Bux, ball.RewardAmount);
                    OnCraniacAlert?.Invoke($"Craniac: +{ball.RewardAmount:0} BUX!");
                    break;

                case CraniacBallType.BrainsBubble:
                    progressionSystem.AddCurrency(CurrencyType.Brains, ball.RewardAmount);
                    OnCraniacAlert?.Invoke($"Craniac: +{ball.RewardAmount:0} Brains!");
                    break;

                case CraniacBallType.RareCrate:
                    progressionSystem.AddCurrency(CurrencyType.Bux, ball.RewardAmount);
                    progressionSystem.AddCurrency(CurrencyType.Subscribers, ball.RewardAmount * 5);
                    OnCraniacAlert?.Invoke($"Premio Raro Craniac! +{ball.RewardAmount:0} BUX e bonus de inscritos!");
                    break;
            }
        }

        #endregion

        #region Spawner e Utilitarios

        private void SpawnPrizeBalls()
        {
            ClearAllBalls();

            for (int i = 0; i < ballsPerSession; i++)
            {
                Vector3 spawnPos = new Vector3(
                    spawnAreaCenter.x + UnityEngine.Random.Range(-spawnAreaSize.x * 0.5f, spawnAreaSize.x * 0.5f),
                    spawnAreaCenter.y + UnityEngine.Random.Range(-spawnAreaSize.y * 0.5f, spawnAreaSize.y * 0.5f),
                    0f
                );

                CraniacPrizeBall ball = CreateBallInstance(spawnPos);
                ConfigureRandomBallReward(ball);
                activeBalls.Add(ball);
            }
        }

        private CraniacPrizeBall CreateBallInstance(Vector3 position)
        {
            if (prizeBallPrefab != null)
            {
                return Instantiate(prizeBallPrefab, position, Quaternion.identity, ballsContainer);
            }

            GameObject go = new GameObject("CraniacBall");
            go.transform.SetParent(ballsContainer);
            go.transform.position = position;

            CircleCollider2D col = go.AddComponent<CircleCollider2D>();
            col.radius = 0.35f;

            Rigidbody2D rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 1.2f;

            return go.AddComponent<CraniacPrizeBall>();
        }

        private void ConfigureRandomBallReward(CraniacPrizeBall ball)
        {
            float roll = UnityEngine.Random.value;

            if (roll < 0.55f)
            {
                ball.Configure(CraniacBallType.ViewsBubble, 250, new Color(0.25f, 0.75f, 1f));
            }
            else if (roll < 0.80f)
            {
                ball.Configure(CraniacBallType.BrainsBubble, 2, new Color(1f, 0.55f, 0.75f));
            }
            else if (roll < 0.94f)
            {
                ball.Configure(CraniacBallType.BuxBubble, 5, new Color(0.3f, 0.95f, 0.45f));
            }
            else
            {
                ball.Configure(CraniacBallType.RareCrate, 15, new Color(1f, 0.82f, 0.15f));
            }
        }

        private void ClearAllBalls()
        {
            for (int i = 0; i < activeBalls.Count; i++)
            {
                if (activeBalls[i] != null) Destroy(activeBalls[i].gameObject);
            }
            activeBalls.Clear();
            capturedBalls.Clear();
        }

        private void ResetClawPosition()
        {
            clawTransform.position = new Vector3(0f, clawHomeY, clawTransform.position.z);
            horizontalDirection = 1;
        }

        private void SetState(CraniacState nextState)
        {
            currentState = nextState;
            OnStateChanged?.Invoke(currentState);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(spawnAreaCenter, spawnAreaSize);

            if (clawTip != null)
            {
                Gizmos.color = Color.green;
                Gizmos.DrawWireSphere(clawTip.position, grabRadius);
            }
        }

        private static T FindSceneObject<T>() where T : UnityEngine.Object
        {
#if UNITY_2022_2_OR_NEWER
            return FindFirstObjectByType<T>();
#else
            return FindObjectOfType<T>();
#endif
        }

        #endregion
    }
}
