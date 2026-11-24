using System;
using UnityEngine;

namespace TuberPrototype
{
    /// <summary>
    /// Orquestra os 4 desafios estrategicos (Video Viral, Vibe do Estudio,
    /// Patrocinio/Loja e Otimizacao de Renderizacao).
    /// Regra de Ouro ajustada: nenhuma recompensa e cancelada, mas escolhas
    /// matematicamente inferiores sofrem penalidade configuravel de 15% na recompensa.
    /// </summary>
    public class TuberMathGameplayController : MonoBehaviour
    {
        [Header("Referencias de Dominio")]
        [SerializeField] private TuberProgressionSystem progressionSystem;
        [SerializeField] private TuberIncubationManager incubationManager;
        [SerializeField] private StudioVibeSystem studioVibeSystem;
        [SerializeField] private IsometricRoomGrid roomGrid;

        [Header("Balanceamento de Bonus e Penalidade")]
        [Tooltip("Reducao aplicada ao valor da recompensa quando o jogador escolhe a opcao matematicamente pior (0.15 = -15%).")]
        [SerializeField, Range(0f, 0.5f)] private float suboptimalRewardPenalty = 0.15f;
        [SerializeField] private float viralVideoMultiplier = 2.0f;
        [SerializeField] private int optimalSponsorBonusBux = 2;
        [SerializeField] private float optimalRenderBonusPercent = 0.10f;
        [SerializeField] private float sponsorPopupIntervalSeconds = 45f;

        private VideoChallengePair activeVideoChallenge;
        private SponsorChallengePair activeSponsorChallenge;
        private ShopPromotionPair activeShopPromotion;
        private RenderOptimizationHand activeRenderHand;

        private double lastCompletedVideoViews = 600;
        private float sponsorTimer;

        public event Action<VideoChallengePair> OnVideoChallengeGenerated;
        public event Action<VideoProposal, bool, int> OnVideoProposalChosen;
        public event Action<SponsorChallengePair> OnSponsorPopupOpened;
        public event Action<SponsorOffer, int, bool> OnSponsorResolved;
        public event Action<ShopPromotionPair> OnShopPromotionGenerated;
        public event Action<RenderOptimizationHand> OnRenderHandGenerated;
        public event Action<RenderReductionCard, float, bool> OnRenderCardApplied;
        public event Action<string> OnMathFeedback;

        public VideoChallengePair ActiveVideoChallenge => activeVideoChallenge;
        public SponsorChallengePair ActiveSponsorChallenge => activeSponsorChallenge;
        public ShopPromotionPair ActiveShopPromotion => activeShopPromotion;
        public RenderOptimizationHand ActiveRenderHand => activeRenderHand;
        public double LastCompletedVideoViews => lastCompletedVideoViews;
        public float SuboptimalRewardPenalty => suboptimalRewardPenalty;

        private void Awake()
        {
            if (progressionSystem == null) progressionSystem = FindSceneObject<TuberProgressionSystem>();
            if (incubationManager == null) incubationManager = FindSceneObject<TuberIncubationManager>();
            if (studioVibeSystem == null) studioVibeSystem = FindSceneObject<StudioVibeSystem>();
            if (roomGrid == null) roomGrid = FindSceneObject<IsometricRoomGrid>();
        }

        private void OnEnable()
        {
            if (progressionSystem != null)
            {
                progressionSystem.OnVideoCompleted += HandleVideoCompleted;
            }
        }

        private void OnDisable()
        {
            if (progressionSystem != null)
            {
                progressionSystem.OnVideoCompleted -= HandleVideoCompleted;
            }
        }

        private void Update()
        {
            TickSponsorEagleTimer(Time.deltaTime);
        }

        private void HandleVideoCompleted(ActiveVideoData video, double earnedViews)
        {
            if (earnedViews > 0)
            {
                lastCompletedVideoViews = earnedViews;
            }
        }

        #region 1. Criacao de Videos e Algoritmo (Porcentagem -> Selo Viral ou -15%)

        public VideoChallengePair RequestNewVideoProposals()
        {
            activeVideoChallenge = FriendlyMathGenerator.GenerateVideoChallenge(GetPlayerLevel());
            OnVideoChallengeGenerated?.Invoke(activeVideoChallenge);
            return activeVideoChallenge;
        }

        public bool ChooseVideoProposal(bool chooseOptionA, float productionDurationSeconds = 8f)
        {
            if (activeVideoChallenge == null)
            {
                RequestNewVideoProposals();
            }

            if (progressionSystem == null || progressionSystem.IsVideoRunning)
            {
                OnMathFeedback?.Invoke("Aguarde o video atual terminar antes de iniciar outro.");
                return false;
            }

            VideoProposal chosen = chooseOptionA ? activeVideoChallenge.optionA : activeVideoChallenge.optionB;
            bool isOptimal = activeVideoChallenge.IsOptionOptimal(chosen);

            float studioMultiplier = studioVibeSystem != null ? studioVibeSystem.CurrentStatus.activeMultiplier : 1.0f;
            float roomCategoryBonus = roomGrid != null ? 1f + roomGrid.GetCategorySynergyBonus(chosen.category) : 1f;
            double baseReward = chosen.ExpectedViews;

            double adjustedReward = isOptimal
                ? baseReward * viralVideoMultiplier
                : ApplySuboptimalPenalty(baseReward);

            int finalTargetViews = Mathf.Max(1, Mathf.RoundToInt((float)(adjustedReward * studioMultiplier * roomCategoryBonus)));

            bool started = progressionSystem.StartVideoProductionWithTarget(
                chosen.title,
                chosen.category,
                productionDurationSeconds,
                finalTargetViews,
                isViral: isOptimal,
                hadSuboptimalPenalty: !isOptimal
            );

            if (!started) return false;

            int penaltyPct = Mathf.RoundToInt(suboptimalRewardPenalty * 100f);
            string feedback = isOptimal
                ? $"Selo VIDEO VIRAL! Melhor escolha ({chosen.ExpectedViews:N0} x {viralVideoMultiplier:0.#} -> {finalTargetViews:N0} views)."
                : $"Video em gravacao, mas a outra opcao rendia mais: penalidade de -{penaltyPct}% aplicada ({finalTargetViews:N0} views).";

            OnVideoProposalChosen?.Invoke(chosen, isOptimal, finalTargetViews);
            OnMathFeedback?.Invoke(feedback);

            activeVideoChallenge = null;
            return true;
        }

        #endregion

        #region 3. Contratos de Patrocinio ("Sponsor Eagle") e Promocoes da Loja

        private void TickSponsorEagleTimer(float deltaTime)
        {
            if (activeSponsorChallenge != null) return;

            sponsorTimer += deltaTime;
            if (sponsorTimer >= sponsorPopupIntervalSeconds)
            {
                sponsorTimer = 0f;
                TriggerSponsorChallenge();
            }
        }

        public SponsorChallengePair TriggerSponsorChallenge()
        {
            double subs = progressionSystem != null ? progressionSystem.GameState.subscribers : 100;
            activeSponsorChallenge = FriendlyMathGenerator.GenerateSponsorChallenge(GetPlayerLevel(), subs, lastCompletedVideoViews);
            OnSponsorPopupOpened?.Invoke(activeSponsorChallenge);
            return activeSponsorChallenge;
        }

        public void ChooseSponsorOffer(bool chooseOfferA)
        {
            if (activeSponsorChallenge == null || progressionSystem == null) return;

            SponsorOffer chosen = chooseOfferA ? activeSponsorChallenge.offerA : activeSponsorChallenge.offerB;
            bool isOptimal = activeSponsorChallenge.IsOfferOptimal(chosen);

            int finalPayout = isOptimal
                ? chosen.calculatedPayoutViews
                : Mathf.Max(1, Mathf.RoundToInt((float)ApplySuboptimalPenalty(chosen.calculatedPayoutViews)));

            progressionSystem.AddCurrency(CurrencyType.Views, finalPayout);

            int penaltyPct = Mathf.RoundToInt(suboptimalRewardPenalty * 100f);
            if (isOptimal)
            {
                progressionSystem.AddCurrency(CurrencyType.Bux, optimalSponsorBonusBux);
                OnMathFeedback?.Invoke($"Otima negociacao! +{finalPayout:N0} Views e +{optimalSponsorBonusBux} BUX.");
            }
            else
            {
                OnMathFeedback?.Invoke($"Contrato fechado com taxa de -{penaltyPct}% (havia oferta melhor): +{finalPayout:N0} Views recebidas.");
            }

            OnSponsorResolved?.Invoke(chosen, finalPayout, isOptimal);
            activeSponsorChallenge = null;
        }

        public ShopPromotionPair GenerateShopPromotionForItem(string itemId)
        {
            int basePrice = 200;
            if (roomGrid != null && roomGrid.TryGetItemDefinition(itemId, out RoomItemDefinition def))
            {
                basePrice = Mathf.Max(100, Mathf.RoundToInt((float)def.viewsCost));
            }

            activeShopPromotion = FriendlyMathGenerator.GenerateShopPromotion(itemId, basePrice, GetPlayerLevel());
            OnShopPromotionGenerated?.Invoke(activeShopPromotion);
            return activeShopPromotion;
        }

        public bool PurchaseShopDeal(bool buyBundleOffer)
        {
            if (activeShopPromotion == null || progressionSystem == null) return false;

            ShopDealOption chosen = buyBundleOffer ? activeShopPromotion.bundleOffer : activeShopPromotion.singleItemOffer;
            bool isBestUnitValue = activeShopPromotion.HasBestUnitValue(chosen);

            int rawDiscountSavings = chosen.GrossTotal - chosen.FinalTotalCost;
            int effectiveSavings = isBestUnitValue
                ? rawDiscountSavings
                : Mathf.FloorToInt((float)ApplySuboptimalPenalty(rawDiscountSavings));

            int finalCostToPay = Mathf.Max(1, chosen.GrossTotal - effectiveSavings);

            if (!progressionSystem.TrySpendCurrency(CurrencyType.Views, finalCostToPay))
            {
                OnMathFeedback?.Invoke($"Views insuficientes ({finalCostToPay:N0} necessarias).");
                return false;
            }

            int penaltyPct = Mathf.RoundToInt(suboptimalRewardPenalty * 100f);
            if (isBestUnitValue)
            {
                progressionSystem.AddCurrency(CurrencyType.Brains, 1);
                OnMathFeedback?.Invoke($"Compra inteligente! {chosen.quantity}x {chosen.itemId} por {finalCostToPay:N0} Views (+1 Brain).");
            }
            else
            {
                OnMathFeedback?.Invoke($"Comprado {chosen.quantity}x {chosen.itemId} por {finalCostToPay:N0} Views (desconto reduzido em -{penaltyPct}%).");
            }

            activeShopPromotion = null;
            return true;
        }

        #endregion

        #region 4. Otimizacao de Renderizacao / Entregas (Razao e Porcentagem Sucessiva)

        public RenderOptimizationHand OpenRenderOptimization(string orderId)
        {
            DeliveryOrderData order = FindActiveDelivery(orderId);
            if (order == null || order.isCompleted)
            {
                OnMathFeedback?.Invoke("Nenhuma entrega ativa encontrada para otimizar.");
                return null;
            }

            long nowUtc = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            float remainingMinutes = order.GetRemainingSeconds(nowUtc) / 60f;

            activeRenderHand = FriendlyMathGenerator.GenerateRenderHand(orderId, remainingMinutes, GetPlayerLevel());
            OnRenderHandGenerated?.Invoke(activeRenderHand);
            return activeRenderHand;
        }

        public bool ApplyRenderOptimizationCard(int cardIndex)
        {
            if (activeRenderHand == null || cardIndex < 0 || cardIndex >= activeRenderHand.cards.Count)
            {
                return false;
            }

            DeliveryOrderData order = FindActiveDelivery(activeRenderHand.orderId);
            if (order == null || order.isCompleted) return false;

            RenderReductionCard chosen = activeRenderHand.cards[cardIndex];
            bool isOptimal = activeRenderHand.IsCardOptimal(chosen);

            float rawMinutesCut = chosen.CalculateMinutesReduced(activeRenderHand.currentRemainingMinutes);
            float effectiveMinutesCut = isOptimal
                ? rawMinutesCut * (1f + optimalRenderBonusPercent)
                : ApplySuboptimalPenalty(rawMinutesCut);

            order.bonusSkippedSeconds += effectiveMinutesCut * 60f;

            long nowUtc = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            float newRemainingMinutes = order.GetRemainingSeconds(nowUtc) / 60f;

            int penaltyPct = Mathf.RoundToInt(suboptimalRewardPenalty * 100f);
            string feedback = isOptimal
                ? $"Otimizacao perfeita! Reduziu {effectiveMinutesCut:0.#} min (+{optimalRenderBonusPercent * 100f:0}% eficiencia). Restam {newRemainingMinutes:0.#} min."
                : $"Carta subotima (-{penaltyPct}% de eficiencia): reduziu {effectiveMinutesCut:0.#} min. Restam {newRemainingMinutes:0.#} min.";

            OnRenderCardApplied?.Invoke(chosen, effectiveMinutesCut, isOptimal);
            OnMathFeedback?.Invoke(feedback);

            if (newRemainingMinutes > 1f)
            {
                activeRenderHand = FriendlyMathGenerator.GenerateRenderHand(order.orderId, newRemainingMinutes, GetPlayerLevel());
                OnRenderHandGenerated?.Invoke(activeRenderHand);
            }
            else
            {
                order.isCompleted = true;
                activeRenderHand = null;
            }

            return true;
        }

        #endregion

        #region Helpers de Penalidade e Consulta

        private double ApplySuboptimalPenalty(double rewardValue)
        {
            if (rewardValue <= 0.0) return 0.0;
            return Math.Max(1.0, Math.Floor(rewardValue * (1.0 - suboptimalRewardPenalty)));
        }

        private float ApplySuboptimalPenalty(float rewardValue)
        {
            if (rewardValue <= 0f) return 0f;
            return Mathf.Max(0.5f, rewardValue * (1f - suboptimalRewardPenalty));
        }

        private DeliveryOrderData FindActiveDelivery(string orderId)
        {
            if (incubationManager == null) return null;

            var queue = incubationManager.DeliveryQueue;
            for (int i = 0; i < queue.Count; i++)
            {
                if (queue[i].orderId == orderId) return queue[i];
            }
            return null;
        }

        private int GetPlayerLevel() =>
            progressionSystem != null ? progressionSystem.GameState.playerLevel : 1;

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
