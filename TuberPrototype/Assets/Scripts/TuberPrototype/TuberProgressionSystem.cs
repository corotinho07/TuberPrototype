using System;
using System.Collections.Generic;
using UnityEngine;

namespace TuberPrototype
{
    /// <summary>
    /// Nucleo de regras de negocio: economia, producao de conteudo, conversao de inscritos,
    /// boosts temporarios, emissao de bolhas, validacao anti-cheat e serializacao de save.
    /// </summary>
    public class TuberProgressionSystem : MonoBehaviour
    {
        private const string ChecksumSalt = "TUBER_PROTO_V1_SALT";

        [Header("Referencias")]
        [SerializeField] private IsometricRoomGrid roomGrid;
        [SerializeField] private TuberIncubationManager incubationManager;

        [Header("Estado em Memoria (BaseGameData)")]
        [SerializeField] private BaseGameState gameState = new BaseGameState();

        [Header("Balanceamento de Progressao")]
        [SerializeField] private double baseViewsPerSecond = 25.0;
        [SerializeField] private double baseSubConversionRate = 0.08;
        [SerializeField] private float trendBonusMultiplier = 1.5f;
        [SerializeField] private double baseXpPerLevel = 100.0;
        [SerializeField] private double xpGrowthFactor = 1.35;

        [Header("Bolhas e Integridade")]
        [SerializeField] private float bubbleSpawnInterval = 12f;
        [SerializeField] private long maxClockRollbackSeconds = 60;

        private readonly List<ActiveBoostData> activeBoosts = new List<ActiveBoostData>();
        private ActiveVideoData activeVideo = new ActiveVideoData();
        private ContentCategory currentTrendingCategory;
        private float bubbleTimer;
        private bool timeTamperingDetected;

        public event Action<BaseGameState> OnStateChanged;
        public event Action<ActiveVideoData, float> OnVideoProgressUpdated;
        public event Action<ActiveVideoData, double> OnVideoCompleted;
        public event Action<int> OnLevelUp;
        public event Action<CurrencyType, double> OnBubbleSpawned;
        public event Action<string> OnSystemAlert;

        public BaseGameState GameState => gameState;
        public ContentCategory CurrentTrendingCategory => currentTrendingCategory;
        public ActiveVideoData ActiveVideo => activeVideo;
        public bool IsVideoRunning => activeVideo != null && activeVideo.isRunning;

        private void Awake()
        {
            if (roomGrid == null) roomGrid = FindSceneObject<IsometricRoomGrid>();
            if (incubationManager == null) incubationManager = FindSceneObject<TuberIncubationManager>();

            currentTrendingCategory = PickRandomCategory();
            gameState.lastUtcTimestamp = GetCurrentUnixTime();
            gameState.stateChecksum = ComputeStateHash(gameState);
        }

        private void Update()
        {
            if (!ValidateTimeIntegrity()) return;

            float dt = Time.deltaTime;
            TickBoosts(dt);
            TickVideoProduction(dt);
            TickBubbleEmitter(dt);
        }

        #region Producao de Conteudo e Conversao

        public bool StartVideoProduction(string title, ContentCategory category, float durationSeconds = 10f)
        {
            if (IsVideoRunning)
            {
                OnSystemAlert?.Invoke("Ja existe um video em producao.");
                return false;
            }

            activeVideo = new ActiveVideoData
            {
                title = string.IsNullOrWhiteSpace(title) ? $"Video de {category}" : title,
                category = category,
                durationSeconds = Mathf.Max(1f, durationSeconds),
                elapsedSeconds = 0f,
                accumulatedViews = 0.0,
                useFixedTargetViews = false,
                targetFinalViews = 0.0,
                isViral = false,
                hadSuboptimalPenalty = false,
                isRunning = true
            };

            OnVideoProgressUpdated?.Invoke(activeVideo, 0f);
            return true;
        }

        public bool StartVideoProductionWithTarget(
            string title,
            ContentCategory category,
            float durationSeconds,
            double targetFinalViews,
            bool isViral,
            bool hadSuboptimalPenalty)
        {
            if (IsVideoRunning)
            {
                OnSystemAlert?.Invoke("Ja existe um video em producao.");
                return false;
            }

            double boostMultiplier = GetActiveBoostsMultiplier();
            double petMultiplier = incubationManager != null
                ? 1.0 + incubationManager.GetTotalPetBonusForCategory(category)
                : 1.0;

            double adjustedTarget = Math.Max(1.0, Math.Floor(targetFinalViews * boostMultiplier * petMultiplier));

            activeVideo = new ActiveVideoData
            {
                title = string.IsNullOrWhiteSpace(title) ? $"Video de {category}" : title,
                category = category,
                durationSeconds = Mathf.Max(1f, durationSeconds),
                elapsedSeconds = 0f,
                accumulatedViews = 0.0,
                useFixedTargetViews = true,
                targetFinalViews = adjustedTarget,
                isViral = isViral,
                hadSuboptimalPenalty = hadSuboptimalPenalty,
                isRunning = true
            };

            OnVideoProgressUpdated?.Invoke(activeVideo, 0f);
            return true;
        }

        private void TickVideoProduction(float deltaTime)
        {
            if (!IsVideoRunning) return;

            activeVideo.elapsedSeconds += deltaTime;

            if (activeVideo.useFixedTargetViews)
            {
                activeVideo.accumulatedViews = activeVideo.targetFinalViews * activeVideo.NormalizedProgress;
            }
            else
            {
                double viewsPerSecond = baseViewsPerSecond * CalculateEffectiveMultiplier(activeVideo.category);
                activeVideo.accumulatedViews += viewsPerSecond * deltaTime;
            }

            OnVideoProgressUpdated?.Invoke(activeVideo, activeVideo.NormalizedProgress);

            if (activeVideo.elapsedSeconds >= activeVideo.durationSeconds)
            {
                CompleteActiveVideo();
            }
        }

        private void CompleteActiveVideo()
        {
            activeVideo.isRunning = false;

            double earnedViews = activeVideo.useFixedTargetViews
                ? activeVideo.targetFinalViews
                : Math.Floor(activeVideo.accumulatedViews);

            double earnedSubs = ConvertViewsToSubscribers(earnedViews);
            double earnedXp = Math.Max(10.0, earnedViews * 0.25);

            AddCurrency(CurrencyType.Views, earnedViews);
            AddCurrency(CurrencyType.Subscribers, earnedSubs);
            AddExperience(earnedXp);

            currentTrendingCategory = PickRandomCategory();
            OnVideoProgressUpdated?.Invoke(activeVideo, 1f);
            OnVideoCompleted?.Invoke(activeVideo, earnedViews);
            OnStateChanged?.Invoke(gameState);
        }

        public double CalculateEffectiveMultiplier(ContentCategory category)
        {
            double multiplier = 1.0;

            if (category == currentTrendingCategory)
            {
                multiplier *= trendBonusMultiplier;
            }

            if (roomGrid != null)
            {
                float synergy = roomGrid.GetCategorySynergyBonus(category);
                multiplier *= (1.0 + synergy);
            }

            if (incubationManager != null)
            {
                float petBonus = incubationManager.GetTotalPetBonusForCategory(category);
                multiplier *= (1.0 + petBonus);
            }

            multiplier *= GetActiveBoostsMultiplier();
            return multiplier;
        }

        public double GetActiveBoostsMultiplier()
        {
            double total = 1.0;
            for (int i = 0; i < activeBoosts.Count; i++)
            {
                total *= activeBoosts[i].multiplier;
            }
            return total;
        }

        public double ConvertViewsToSubscribers(double earnedViews)
        {
            double levelFactor = 1.0 + (gameState.playerLevel - 1) * 0.05;
            return Math.Floor(earnedViews * baseSubConversionRate * levelFactor);
        }

        public double GetRequiredXpForLevel(int level)
        {
            return Math.Floor(baseXpPerLevel * Math.Pow(xpGrowthFactor, Mathf.Max(0, level - 1)));
        }

        private void AddExperience(double xpAmount)
        {
            if (xpAmount <= 0) return;

            gameState.currentXp += xpAmount;
            bool leveledUp = false;

            while (gameState.currentXp >= GetRequiredXpForLevel(gameState.playerLevel))
            {
                gameState.currentXp -= GetRequiredXpForLevel(gameState.playerLevel);
                gameState.playerLevel++;
                gameState.brains += 2;
                leveledUp = true;
            }

            RefreshChecksum();

            if (leveledUp)
            {
                OnLevelUp?.Invoke(gameState.playerLevel);
            }
        }

        #endregion

        #region Boosts, Bolhas e Compra de Itens do Quarto

        public bool ActivateBoost(string boostId, float multiplier, float durationSeconds, int buxCost)
        {
            if (!TrySpendCurrency(CurrencyType.Bux, buxCost))
            {
                OnSystemAlert?.Invoke("BUX insuficiente para ativar o boost.");
                return false;
            }

            activeBoosts.Add(new ActiveBoostData
            {
                boostId = boostId,
                multiplier = Mathf.Max(1.1f, multiplier),
                remainingSeconds = Mathf.Max(1f, durationSeconds)
            });

            OnSystemAlert?.Invoke($"Boost {multiplier:0.0}x ativado por {durationSeconds:0}s!");
            return true;
        }

        private void TickBoosts(float deltaTime)
        {
            for (int i = activeBoosts.Count - 1; i >= 0; i--)
            {
                activeBoosts[i].remainingSeconds -= deltaTime;
                if (activeBoosts[i].remainingSeconds <= 0f)
                {
                    activeBoosts.RemoveAt(i);
                }
            }
        }

        private void TickBubbleEmitter(float deltaTime)
        {
            bubbleTimer += deltaTime;
            if (bubbleTimer < bubbleSpawnInterval) return;

            bubbleTimer = 0f;
            bool grantBux = UnityEngine.Random.value < 0.25f;

            if (grantBux)
            {
                OnBubbleSpawned?.Invoke(CurrencyType.Bux, 3);
            }
            else
            {
                double bonusViews = Math.Floor(baseViewsPerSecond * 6.0 * gameState.playerLevel);
                OnBubbleSpawned?.Invoke(CurrencyType.Views, bonusViews);
            }
        }

        public void CollectBubbleReward(CurrencyType rewardType, double amount)
        {
            AddCurrency(rewardType, amount);
            OnSystemAlert?.Invoke($"Bolha coletada: +{amount:0} {rewardType}");
        }

        public bool TryBuyAndPlaceRoomItem(string itemId, Vector2Int gridPos, bool rotated)
        {
            if (roomGrid == null)
            {
                OnSystemAlert?.Invoke("IsometricRoomGrid nao encontrado na cena.");
                return false;
            }

            if (!roomGrid.TryGetItemDefinition(itemId, out RoomItemDefinition def))
            {
                OnSystemAlert?.Invoke($"Item '{itemId}' nao existe no catalogo.");
                return false;
            }

            if (!roomGrid.CanPlaceItem(def, gridPos, rotated))
            {
                OnSystemAlert?.Invoke("Posicao invalida ou ocupada no quarto.");
                return false;
            }

            if (!HasEnoughCurrency(CurrencyType.Views, def.viewsCost) ||
                !HasEnoughCurrency(CurrencyType.Bux, def.buxCost))
            {
                OnSystemAlert?.Invoke("Saldo insuficiente para comprar este item.");
                return false;
            }

            if (def.viewsCost > 0) TrySpendCurrency(CurrencyType.Views, def.viewsCost);
            if (def.buxCost > 0) TrySpendCurrency(CurrencyType.Bux, def.buxCost);

            if (roomGrid.TryPlaceItem(itemId, gridPos, rotated, out _))
            {
                gameState.roomItems = roomGrid.ExportRoomLayout();
                RefreshChecksum();
                OnStateChanged?.Invoke(gameState);
                return true;
            }

            return false;
        }

        #endregion

        #region Economia, Anti-Cheat e Persistencia

        public bool HasEnoughCurrency(CurrencyType type, double amount)
        {
            if (amount <= 0) return true;
            return type switch
            {
                CurrencyType.Views => gameState.views >= amount,
                CurrencyType.Subscribers => gameState.subscribers >= amount,
                CurrencyType.Bux => gameState.bux >= amount,
                CurrencyType.Brains => gameState.brains >= amount,
                _ => false
            };
        }

        public bool TrySpendCurrency(CurrencyType type, double amount)
        {
            if (amount <= 0) return true;
            if (!VerifyStateIntegrity()) return false;
            if (!HasEnoughCurrency(type, amount)) return false;

            switch (type)
            {
                case CurrencyType.Views: gameState.views -= amount; break;
                case CurrencyType.Subscribers: gameState.subscribers -= amount; break;
                case CurrencyType.Bux: gameState.bux -= (int)Math.Ceiling(amount); break;
                case CurrencyType.Brains: gameState.brains -= (int)Math.Ceiling(amount); break;
            }

            RefreshChecksum();
            OnStateChanged?.Invoke(gameState);
            return true;
        }

        public void AddCurrency(CurrencyType type, double amount)
        {
            if (amount <= 0) return;
            if (!VerifyStateIntegrity()) return;

            switch (type)
            {
                case CurrencyType.Views: gameState.views += amount; break;
                case CurrencyType.Subscribers: gameState.subscribers += amount; break;
                case CurrencyType.Bux: gameState.bux += (int)Math.Floor(amount); break;
                case CurrencyType.Brains: gameState.brains += (int)Math.Floor(amount); break;
            }

            RefreshChecksum();
            OnStateChanged?.Invoke(gameState);
        }

        private bool ValidateTimeIntegrity()
        {
            long now = GetCurrentUnixTime();
            if (now < gameState.lastUtcTimestamp - maxClockRollbackSeconds)
            {
                if (!timeTamperingDetected)
                {
                    timeTamperingDetected = true;
                    OnSystemAlert?.Invoke("Inconsistencia de relogio detectada (AntiCheat).");
                }
                return false;
            }

            timeTamperingDetected = false;
            if (now > gameState.lastUtcTimestamp)
            {
                gameState.lastUtcTimestamp = now;
            }
            return true;
        }

        private bool VerifyStateIntegrity()
        {
            string expected = ComputeStateHash(gameState);
            if (!string.IsNullOrEmpty(gameState.stateChecksum) && gameState.stateChecksum != expected)
            {
                OnSystemAlert?.Invoke("Adulteracao de dados em memoria detectada (AntiCheat).");
                return false;
            }
            return true;
        }

        private void RefreshChecksum()
        {
            gameState.lastUtcTimestamp = GetCurrentUnixTime();
            gameState.stateChecksum = ComputeStateHash(gameState);
        }

        private static string ComputeStateHash(BaseGameState state)
        {
            string payload = $"{ChecksumSalt}|{Math.Floor(state.views)}|{Math.Floor(state.subscribers)}|{state.bux}|{state.brains}|{state.playerLevel}";
            unchecked
            {
                uint hash = 2166136261;
                for (int i = 0; i < payload.Length; i++)
                {
                    hash ^= payload[i];
                    hash *= 16777619;
                }
                return hash.ToString("X8");
            }
        }

        public string ExportSaveJson()
        {
            if (roomGrid != null)
            {
                gameState.roomItems = roomGrid.ExportRoomLayout();
            }

            RefreshChecksum();
            return JsonUtility.ToJson(gameState, true);
        }

        public bool LoadSaveJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return false;

            BaseGameState loaded = JsonUtility.FromJson<BaseGameState>(json);
            if (loaded == null) return false;

            string expectedHash = ComputeStateHash(loaded);
            if (loaded.stateChecksum != expectedHash)
            {
                OnSystemAlert?.Invoke("Save rejeitado: checksum invalido.");
                return false;
            }

            gameState = loaded;
            roomGrid?.RestoreRoomLayout(gameState.roomItems);
            OnStateChanged?.Invoke(gameState);
            return true;
        }

        private static long GetCurrentUnixTime() => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        private static ContentCategory PickRandomCategory()
        {
            Array values = Enum.GetValues(typeof(ContentCategory));
            return (ContentCategory)values.GetValue(UnityEngine.Random.Range(0, values.Length));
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
