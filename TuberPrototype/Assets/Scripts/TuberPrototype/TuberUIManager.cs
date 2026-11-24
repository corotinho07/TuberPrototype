using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TuberPrototype
{
    /// <summary>
    /// Camada de visualizacao desacoplada: conecta HUD principal, grade isometrica,
    /// incubacao/entregas, Craniac e os 4 paineis de desafios matematicos.
    /// </summary>
    public class TuberUIManager : MonoBehaviour
    {
        private const string CoreSaveKey = "TUBER_SAVE_SLOT_0";
        private const string Module4SaveKey = "TUBER_MODULE4_SLOT_0";

        [Header("Referencias de Dominio")]
        [SerializeField] private TuberProgressionSystem progressionSystem;
        [SerializeField] private IsometricRoomGrid roomGrid;
        [SerializeField] private StudioVibeSystem studioVibeSystem;
        [SerializeField] private TuberIncubationManager incubationManager;
        [SerializeField] private TuberMathGameplayController mathController;
        [SerializeField] private CraniacMinigameController craniacController;
        [SerializeField] private Camera mainCamera;

        [Header("HUD de Moedas e Progressao")]
        [SerializeField] private TMP_Text viewsText;
        [SerializeField] private TMP_Text subscribersText;
        [SerializeField] private TMP_Text buxText;
        [SerializeField] private TMP_Text brainsText;
        [SerializeField] private TMP_Text levelText;
        [SerializeField] private TMP_Text trendingCategoryText;
        [SerializeField] private TMP_Text lastVideoProfitText;
        [SerializeField] private TMP_Text studioVibeStatusText;

        [Header("Producao de Video")]
        [SerializeField] private Slider videoProgressSlider;
        [SerializeField] private TMP_Text videoStatusText;
        [SerializeField] private Button startVideoButton;

        [Header("Painel 1 - Propostas de Video (Porcentagem)")]
        [SerializeField] private GameObject videoChallengePanel;
        [SerializeField] private TMP_Text videoOptionAText;
        [SerializeField] private TMP_Text videoOptionBText;

        [Header("Painel 3A - Patrocinio / Sponsor Eagle")]
        [SerializeField] private GameObject sponsorPopupPanel;
        [SerializeField] private TMP_Text sponsorOfferAText;
        [SerializeField] private TMP_Text sponsorOfferBText;

        [Header("Painel 3B - Promocao da Loja")]
        [SerializeField] private GameObject shopPromotionPanel;
        [SerializeField] private TMP_Text shopBundleOfferText;
        [SerializeField] private TMP_Text shopSingleOfferText;

        [Header("Painel 4 - Otimizacao de Renderizacao (3 Cartas)")]
        [SerializeField] private GameObject renderOptimizationPanel;
        [SerializeField] private TMP_Text renderRemainingTimeText;
        [SerializeField] private TMP_Text[] renderCardLabels = new TMP_Text[3];

        [Header("Bolha Interativa")]
        [SerializeField] private Button bubbleRewardButton;
        [SerializeField] private TMP_Text bubbleRewardLabel;

        [Header("Modo de Posicionamento no Quarto")]
        [SerializeField] private string selectedItemIdForPlacement = "desk_gaming";
        [SerializeField] private bool isPlacementModeActive;
        [SerializeField] private bool rotatePlacement;

        [Header("Alertas e Feedback Matematico")]
        [SerializeField] private TMP_Text alertToastText;

        private CurrencyType pendingBubbleType;
        private double pendingBubbleAmount;

        private void Awake()
        {
            if (mainCamera == null) mainCamera = Camera.main;
            if (progressionSystem == null) progressionSystem = FindSceneObject<TuberProgressionSystem>();
            if (roomGrid == null) roomGrid = FindSceneObject<IsometricRoomGrid>();
            if (studioVibeSystem == null) studioVibeSystem = FindSceneObject<StudioVibeSystem>();
            if (incubationManager == null) incubationManager = FindSceneObject<TuberIncubationManager>();
            if (mathController == null) mathController = FindSceneObject<TuberMathGameplayController>();
            if (craniacController == null) craniacController = FindSceneObject<CraniacMinigameController>();

            SetPanelActive(videoChallengePanel, false);
            SetPanelActive(sponsorPopupPanel, false);
            SetPanelActive(shopPromotionPanel, false);
            SetPanelActive(renderOptimizationPanel, false);

            if (bubbleRewardButton != null)
            {
                bubbleRewardButton.gameObject.SetActive(false);
            }
        }

        private void OnEnable()
        {
            if (progressionSystem != null)
            {
                progressionSystem.OnStateChanged += HandleStateChanged;
                progressionSystem.OnVideoProgressUpdated += HandleVideoProgressUpdated;
                progressionSystem.OnLevelUp += HandleLevelUp;
                progressionSystem.OnBubbleSpawned += HandleBubbleSpawned;
                progressionSystem.OnSystemAlert += HandleSystemAlert;
            }

            if (roomGrid != null)
            {
                roomGrid.OnRoomLayoutChanged += HandleRoomLayoutChanged;
            }

            if (studioVibeSystem != null)
            {
                studioVibeSystem.OnStudioVibeUpdated += HandleStudioVibeUpdated;
            }

            if (incubationManager != null)
            {
                incubationManager.OnIncubationAlert += HandleSystemAlert;
            }

            if (craniacController != null)
            {
                craniacController.OnCraniacAlert += HandleSystemAlert;
            }

            if (mathController != null)
            {
                mathController.OnVideoChallengeGenerated += HandleVideoChallengeGenerated;
                mathController.OnSponsorPopupOpened += HandleSponsorPopupOpened;
                mathController.OnShopPromotionGenerated += HandleShopPromotionGenerated;
                mathController.OnRenderHandGenerated += HandleRenderHandGenerated;
                mathController.OnMathFeedback += HandleSystemAlert;
            }
        }

        private void OnDisable()
        {
            if (progressionSystem != null)
            {
                progressionSystem.OnStateChanged -= HandleStateChanged;
                progressionSystem.OnVideoProgressUpdated -= HandleVideoProgressUpdated;
                progressionSystem.OnLevelUp -= HandleLevelUp;
                progressionSystem.OnBubbleSpawned -= HandleBubbleSpawned;
                progressionSystem.OnSystemAlert -= HandleSystemAlert;
            }

            if (roomGrid != null)
            {
                roomGrid.OnRoomLayoutChanged -= HandleRoomLayoutChanged;
            }

            if (studioVibeSystem != null)
            {
                studioVibeSystem.OnStudioVibeUpdated -= HandleStudioVibeUpdated;
            }

            if (incubationManager != null)
            {
                incubationManager.OnIncubationAlert -= HandleSystemAlert;
            }

            if (craniacController != null)
            {
                craniacController.OnCraniacAlert -= HandleSystemAlert;
            }

            if (mathController != null)
            {
                mathController.OnVideoChallengeGenerated -= HandleVideoChallengeGenerated;
                mathController.OnSponsorPopupOpened -= HandleSponsorPopupOpened;
                mathController.OnShopPromotionGenerated -= HandleShopPromotionGenerated;
                mathController.OnRenderHandGenerated -= HandleRenderHandGenerated;
                mathController.OnMathFeedback -= HandleSystemAlert;
            }
        }

        private void Start()
        {
            if (progressionSystem != null)
            {
                HandleStateChanged(progressionSystem.GameState);
                HandleVideoProgressUpdated(progressionSystem.ActiveVideo, 0f);
            }

            if (studioVibeSystem != null)
            {
                HandleStudioVibeUpdated(studioVibeSystem.CurrentStatus);
            }
        }

        private void Update()
        {
            if (!isPlacementModeActive || !Input.GetMouseButtonDown(0)) return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

            TryPlaceAtPointer();
        }

        #region Acoes de Botoes - Core, Quarto e Save

        public void OnClickOpenVideoProposals()
        {
            if (mathController != null)
            {
                mathController.RequestNewVideoProposals();
            }
            else if (progressionSystem != null)
            {
                ContentCategory trending = progressionSystem.CurrentTrendingCategory;
                progressionSystem.StartVideoProduction($"Top {trending} Viral", trending, 8f);
            }
        }

        public void OnClickChooseVideoOptionA()
        {
            if (mathController != null && mathController.ChooseVideoProposal(true))
            {
                SetPanelActive(videoChallengePanel, false);
            }
        }

        public void OnClickChooseVideoOptionB()
        {
            if (mathController != null && mathController.ChooseVideoProposal(false))
            {
                SetPanelActive(videoChallengePanel, false);
            }
        }

        public void OnClickTriggerSponsorPopup()
        {
            mathController?.TriggerSponsorChallenge();
        }

        public void OnClickChooseSponsorA()
        {
            mathController?.ChooseSponsorOffer(true);
            SetPanelActive(sponsorPopupPanel, false);
        }

        public void OnClickChooseSponsorB()
        {
            mathController?.ChooseSponsorOffer(false);
            SetPanelActive(sponsorPopupPanel, false);
        }

        public void OnClickOpenShopPromotion(string itemId)
        {
            string targetId = string.IsNullOrEmpty(itemId) ? selectedItemIdForPlacement : itemId;
            mathController?.GenerateShopPromotionForItem(targetId);
        }

        public void OnClickBuyShopBundle()
        {
            if (mathController != null && mathController.PurchaseShopDeal(true))
            {
                SetPanelActive(shopPromotionPanel, false);
            }
        }

        public void OnClickBuyShopSingle()
        {
            if (mathController != null && mathController.PurchaseShopDeal(false))
            {
                SetPanelActive(shopPromotionPanel, false);
            }
        }

        public void OnClickQueueSample60MinDelivery()
        {
            if (incubationManager == null) return;
            if (incubationManager.QueueItemDelivery(selectedItemIdForPlacement, 3600f, 100))
            {
                OnClickOpenRenderOptimization();
            }
        }

        public void OnClickOpenRenderOptimization()
        {
            if (incubationManager == null || mathController == null) return;

            string activeOrderId = incubationManager.GetFirstActiveDeliveryOrderId();
            if (string.IsNullOrEmpty(activeOrderId))
            {
                HandleSystemAlert("Nenhuma entrega ativa. Encomende um item primeiro.");
                return;
            }

            mathController.OpenRenderOptimization(activeOrderId);
        }

        public void OnClickSelectRenderCard(int cardIndex)
        {
            if (mathController == null) return;

            mathController.ApplyRenderOptimizationCard(cardIndex);
            if (mathController.ActiveRenderHand == null)
            {
                SetPanelActive(renderOptimizationPanel, false);
            }
        }

        public void OnClickStartCommonEgg()
        {
            incubationManager?.StartEggIncubation(EggRarity.Common, 180f, 0);
        }

        public void OnClickStartCraniac()
        {
            craniacController?.StartSession();
        }

        public void OnClickDropCraniacClaw()
        {
            craniacController?.TriggerDrop();
        }

        public void OnClickActivateDoubleBoost()
        {
            progressionSystem?.ActivateBoost("boost_clickbait_2x", 2.0f, 30f, 10);
        }

        public void OnClickCollectBubble()
        {
            if (progressionSystem == null) return;

            progressionSystem.CollectBubbleReward(pendingBubbleType, pendingBubbleAmount);
            if (bubbleRewardButton != null)
            {
                bubbleRewardButton.gameObject.SetActive(false);
            }
        }

        public void TogglePlacementMode(string itemId)
        {
            if (!string.IsNullOrEmpty(itemId))
            {
                selectedItemIdForPlacement = itemId;
            }

            isPlacementModeActive = !isPlacementModeActive;
            HandleSystemAlert(isPlacementModeActive
                ? $"Modo Posicionar ativo ({selectedItemIdForPlacement}). Clique na grade."
                : "Modo Posicionar desativado.");
        }

        public void ToggleItemRotation()
        {
            rotatePlacement = !rotatePlacement;
            HandleSystemAlert($"Rotacao do item: {(rotatePlacement ? "90" : "0")} graus");
        }

        public void OnClickSaveToPlayerPrefs()
        {
            if (progressionSystem != null)
            {
                PlayerPrefs.SetString(CoreSaveKey, progressionSystem.ExportSaveJson());
            }

            if (incubationManager != null)
            {
                PlayerPrefs.SetString(Module4SaveKey, incubationManager.ExportModule4Json());
            }

            PlayerPrefs.Save();
            HandleSystemAlert("Progresso completo salvo localmente.");
        }

        public void OnClickLoadFromPlayerPrefs()
        {
            bool loadedCore = false;
            if (progressionSystem != null)
            {
                string coreJson = PlayerPrefs.GetString(CoreSaveKey, string.Empty);
                loadedCore = progressionSystem.LoadSaveJson(coreJson);
            }

            if (incubationManager != null)
            {
                string mod4Json = PlayerPrefs.GetString(Module4SaveKey, string.Empty);
                incubationManager.LoadModule4Json(mod4Json);
            }

            if (loadedCore)
            {
                studioVibeSystem?.EvaluateStudioVibe();
                HandleSystemAlert("Save carregado com sucesso.");
            }
        }

        #endregion

        #region Handlers de Eventos

        private void HandleStateChanged(BaseGameState state)
        {
            if (state == null) return;

            if (viewsText != null) viewsText.text = $"Views: {FormatCompactNumber(state.views)}";
            if (subscribersText != null) subscribersText.text = $"Inscritos: {FormatCompactNumber(state.subscribers)}";
            if (buxText != null) buxText.text = $"BUX: {state.bux}";
            if (brainsText != null) brainsText.text = $"Brains: {state.brains}";

            if (levelText != null && progressionSystem != null)
            {
                double reqXp = progressionSystem.GetRequiredXpForLevel(state.playerLevel);
                levelText.text = $"Nivel {state.playerLevel} ({Mathf.FloorToInt((float)state.currentXp)}/{Mathf.FloorToInt((float)reqXp)} XP)";
            }

            if (trendingCategoryText != null && progressionSystem != null)
            {
                ContentCategory trend = progressionSystem.CurrentTrendingCategory;
                float synergy = roomGrid != null ? roomGrid.GetCategorySynergyBonus(trend) * 100f : 0f;
                trendingCategoryText.text = $"Tendencia: {trend} (+{synergy:0}% sinergia)";
            }

            if (lastVideoProfitText != null && mathController != null)
            {
                lastVideoProfitText.text = $"Ultimo Video: {FormatCompactNumber(mathController.LastCompletedVideoViews)} views";
            }
        }

        private void HandleStudioVibeUpdated(StudioVibeStatus status)
        {
            if (studioVibeStatusText == null) return;

            if (!status.isUnlocked || status.requirement == null)
            {
                studioVibeStatusText.text = "Vibe do Estudio: desbloqueia no Nivel 2";
                return;
            }

            string badge = status.isExactProportionMet
                ? $"ATIVO ({status.activeMultiplier:0.##}x)"
                : "Inativo";

            studioVibeStatusText.text =
                $"{status.requirement.GetRequirementDescription()} | Atual: {status.currentCountA}:{status.currentCountB} [{badge}]";
        }

        private void HandleVideoChallengeGenerated(VideoChallengePair pair)
        {
            if (pair == null) return;

            if (videoOptionAText != null && pair.optionA != null)
                videoOptionAText.text = pair.optionA.GetDisplayDescription();

            if (videoOptionBText != null && pair.optionB != null)
                videoOptionBText.text = pair.optionB.GetDisplayDescription();

            SetPanelActive(videoChallengePanel, true);
        }

        private void HandleSponsorPopupOpened(SponsorChallengePair pair)
        {
            if (pair == null) return;

            if (sponsorOfferAText != null && pair.offerA != null)
                sponsorOfferAText.text = pair.offerA.GetDisplayDescription();

            if (sponsorOfferBText != null && pair.offerB != null)
                sponsorOfferBText.text = pair.offerB.GetDisplayDescription();

            SetPanelActive(sponsorPopupPanel, true);
        }

        private void HandleShopPromotionGenerated(ShopPromotionPair pair)
        {
            if (pair == null) return;

            if (shopBundleOfferText != null && pair.bundleOffer != null)
                shopBundleOfferText.text = pair.bundleOffer.GetDisplayDescription();

            if (shopSingleOfferText != null && pair.singleItemOffer != null)
                shopSingleOfferText.text = pair.singleItemOffer.GetDisplayDescription();

            SetPanelActive(shopPromotionPanel, true);
        }

        private void HandleRenderHandGenerated(RenderOptimizationHand hand)
        {
            if (hand == null)
            {
                SetPanelActive(renderOptimizationPanel, false);
                return;
            }

            if (renderRemainingTimeText != null)
            {
                renderRemainingTimeText.text = $"Tempo restante da entrega: {hand.currentRemainingMinutes:0.#} min";
            }

            for (int i = 0; i < renderCardLabels.Length; i++)
            {
                if (renderCardLabels[i] == null) continue;
                renderCardLabels[i].text = i < hand.cards.Count ? hand.cards[i].GetDisplayLabel() : "-";
            }

            SetPanelActive(renderOptimizationPanel, true);
        }

        private void HandleVideoProgressUpdated(ActiveVideoData video, float normalizedProgress)
        {
            if (videoProgressSlider != null)
            {
                videoProgressSlider.value = normalizedProgress;
            }

            bool running = video != null && video.isRunning;
            if (startVideoButton != null)
            {
                startVideoButton.interactable = !running;
            }

            if (videoStatusText != null)
            {
                if (running)
                {
                    string tag = video.isViral ? " [VIRAL 2x]" : (video.hadSuboptimalPenalty ? " [-15%]" : "");
                    videoStatusText.text = $"{video.title}{tag} - {FormatCompactNumber(video.accumulatedViews)} views";
                }
                else
                {
                    videoStatusText.text = "Pronto para escolher novo video";
                }
            }
        }

        private void HandleLevelUp(int newLevel)
        {
            HandleSystemAlert($"Parabens! Canal alcancou o Nivel {newLevel} (+2 Brains).");
        }

        private void HandleBubbleSpawned(CurrencyType rewardType, double amount)
        {
            pendingBubbleType = rewardType;
            pendingBubbleAmount = amount;

            if (bubbleRewardLabel != null)
            {
                bubbleRewardLabel.text = $"+{FormatCompactNumber(amount)} {rewardType}";
            }

            if (bubbleRewardButton != null)
            {
                bubbleRewardButton.gameObject.SetActive(true);
            }
        }

        private void HandleRoomLayoutChanged()
        {
            if (progressionSystem != null)
            {
                HandleStateChanged(progressionSystem.GameState);
            }
        }

        private void HandleSystemAlert(string message)
        {
            if (alertToastText != null)
            {
                alertToastText.text = message;
            }
            Debug.Log($"[TuberPrototype] {message}");
        }

        #endregion

        private void TryPlaceAtPointer()
        {
            if (mainCamera == null || roomGrid == null || progressionSystem == null) return;

            Vector3 mouseScreen = Input.mousePosition;
            mouseScreen.z = Mathf.Abs(mainCamera.transform.position.z);
            Vector3 worldPos = mainCamera.ScreenToWorldPoint(mouseScreen);
            worldPos.z = 0f;

            Vector2Int gridPos = roomGrid.WorldToGrid(worldPos);
            bool placed = progressionSystem.TryBuyAndPlaceRoomItem(selectedItemIdForPlacement, gridPos, rotatePlacement);

            if (placed)
            {
                isPlacementModeActive = false;
            }
        }

        private static void SetPanelActive(GameObject panel, bool active)
        {
            if (panel != null) panel.SetActive(active);
        }

        private static string FormatCompactNumber(double value)
        {
            if (value >= 1_000_000_000_000) return $"{value / 1_000_000_000_000:0.##}T";
            if (value >= 1_000_000_000) return $"{value / 1_000_000_000:0.##}B";
            if (value >= 1_000_000) return $"{value / 1_000_000:0.##}M";
            if (value >= 1_000) return $"{value / 1_000:0.##}K";
            return $"{Math.Floor(value):0}";
        }

        private static T FindSceneObject<T>() where T : UnityEngine.Object
        {
#if UNITY_2022_2_OR_NEWER
            return FindFirstObjectByType<T>();
#else
            return FindObjectOfType<T>();
#endif
        }
    }
}
